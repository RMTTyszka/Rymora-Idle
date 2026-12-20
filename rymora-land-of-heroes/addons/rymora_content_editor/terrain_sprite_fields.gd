@tool
extends "res://addons/rymora_content_editor/list_section_fields.gd"

## The sprites linked to a terrain. The game draws one of them on each tile of the terrain. Choosing several files
## at once fills one row per file.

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


## Shows the sprite paths a terrain has now; anything but a list starts an empty one.
func show_sprites(paths: Variant) -> void:
	var entries: Array = []
	if paths is Array:
		for path in paths:
			entries.append({"path": str(path)})
	display(entries)


## Returns {"error": "", "paths": Array} with one path per filled row, or {"error": message}.
func sprite_paths() -> Dictionary:
	var result := serialize()
	return result if not result.error.is_empty() else {"error": "", "paths": result.values}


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
			chosen.append_array(paths)
		elif not row.is_blank():
			chosen.append(row.path)
	show_sprites(chosen)
	edited.emit()
