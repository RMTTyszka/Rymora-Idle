@tool
extends "res://addons/rymora_content_editor/list_section_fields.gd"

## The sprites linked to a terrain. The game draws one of them on each tile of the terrain. Choosing several files
## at once fills one row per file; the first keeps the scale of the row it replaces.

const Row = preload("res://addons/rymora_content_editor/terrain_sprite_row.gd")
const SPRITE_FOLDER := "res://assets/art/terrain"
const FILTERS := ["*.png, *.webp, *.svg, *.jpg, *.jpeg ; Images"]

var _dialog := FileDialog.new()
var _requester: Control


func _init() -> void:
	super("Sprites")
	_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILES
	_dialog.access = FileDialog.ACCESS_RESOURCES
	_dialog.filters = PackedStringArray(FILTERS)
	_dialog.title = "Choose sprites"
	_dialog.files_selected.connect(_on_files_selected)
	add_child(_dialog)


## Shows the sprites a terrain has now (paths or {"path", "scale"}); anything but a list starts an empty one.
func show_sprites(stored: Variant) -> void:
	var entries: Array = []
	if stored is Array:
		for sprite in stored:
			entries.append(Row.entry_of(sprite))
	display(entries)


## Returns {"error": "", "sprites": Array} with one stored sprite per filled row, or {"error": message}.
func stored_sprites() -> Dictionary:
	var result := serialize()
	return result if not result.error.is_empty() else {"error": "", "sprites": result.values}


func _create_row(original: Dictionary) -> Control:
	var row := Row.new(original)
	row.choose_requested.connect(_open_dialog.bind(row))
	return row


func _open_dialog(row: Control) -> void:
	_requester = row
	_dialog.current_dir = row.path.get_base_dir() if FileAccess.file_exists(row.path) else SPRITE_FOLDER
	_dialog.popup_centered_ratio(0.6)


func _on_files_selected(paths: PackedStringArray) -> void:
	var chosen: Array = []
	for row in _list.get_children():
		if row == _requester:
			for index in paths.size():
				var entry := Row.entry_of(paths[index])
				if index == 0 and not row.is_blank():
					entry.scale = row.entry().scale
				chosen.append(entry)
		elif not row.is_blank():
			chosen.append(row.entry())
	show_sprites(chosen)
	edited.emit()
