@tool
extends VBoxContainer

## The sprite of a record (a place, a monster): one image. Shows the same row as a terrain sprite (preview, file name,
## scale, Choose and Remove) and stores it as the row does: the `res://` path, or {"path", "scale"} when scaled.

signal edited

const Row = preload("res://addons/rymora_content_editor/terrain_sprite_row.gd")
const SPRITE_FOLDER := "res://assets/art"
const FILTERS := ["*.png, *.webp, *.svg, *.jpg, *.jpeg ; Images"]

var _dialog := FileDialog.new()
var _row: Control


func _init() -> void:
	name = "Sprite"
	add_theme_constant_override("separation", 4)
	var title := Label.new()
	title.text = "Sprite"
	add_child(title)
	_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	_dialog.access = FileDialog.ACCESS_RESOURCES
	_dialog.filters = PackedStringArray(FILTERS)
	_dialog.title = "Choose sprite"
	_dialog.file_selected.connect(func(path: String) -> void: _show_row({"path": path, "scale": _row.entry().scale}, true))
	add_child(_dialog)
	_show_row({}, false)


## Shows the sprite a place has now (a path or {"path", "scale"}); anything else shows no sprite.
func load_sprite(stored: Variant) -> void:
	_show_row(Row.entry_of(stored) if stored is String or stored is Dictionary else {}, false)


## Returns {"error": "", "sprite": Variant}; the sprite is null when none is chosen, or {"error": message}.
func serialize() -> Dictionary:
	if _row.is_blank():
		return {"error": "", "sprite": null}
	var result: Dictionary = _row.serialize()
	return result if not result.error.is_empty() else {"error": "", "sprite": result.value}


func _show_row(entry: Dictionary, notify: bool) -> void:
	if _row != null:
		remove_child(_row)
		_row.queue_free()
	_row = Row.new(entry)
	_row.choose_requested.connect(_open_dialog)
	_row.edited.connect(edited.emit)
	_row.removed.connect(func() -> void: _show_row({}, true))
	_row.refresh_remove()
	add_child(_row)
	if notify:
		edited.emit()


func _open_dialog() -> void:
	_dialog.current_dir = _row.path.get_base_dir() if FileAccess.file_exists(_row.path) else SPRITE_FOLDER
	_dialog.popup_centered_ratio(0.6)
