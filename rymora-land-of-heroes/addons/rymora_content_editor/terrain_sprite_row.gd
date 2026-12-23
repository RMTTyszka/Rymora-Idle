@tool
extends HBoxContainer

## One sprite: a preview, the file name, its scale and the buttons to choose another file or remove the sprite.
## It is stored as the plain path while the scale is 1, otherwise as {"path", "scale"}.

signal edited
signal removed
signal choose_requested

const PREVIEW_SIZE := 56
const PREVIEW_BACKGROUND := Color(0.84, 0.78, 0.63)
const MIN_SCALE := 0.25
const MAX_SCALE := 3.0
const SCALE_STEP := 0.05
const DEFAULT_SCALE := 1.0

var path := ""
var _preview := TextureRect.new()
var _file_name := Label.new()
var _scale := SpinBox.new()
var _remove := Button.new()


func _init(original: Dictionary) -> void:
	add_theme_constant_override("separation", 8)
	var frame := PanelContainer.new()
	frame.custom_minimum_size = Vector2(PREVIEW_SIZE, PREVIEW_SIZE)
	var background := StyleBoxFlat.new()
	background.bg_color = PREVIEW_BACKGROUND
	frame.add_theme_stylebox_override("panel", background)
	_preview.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_preview.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	frame.add_child(_preview)
	add_child(frame)
	_file_name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_file_name.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_file_name.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	add_child(_file_name)
	_scale.min_value = MIN_SCALE
	_scale.max_value = MAX_SCALE
	_scale.step = SCALE_STEP
	_scale.prefix = "x"
	_scale.custom_minimum_size.x = 100
	_scale.value_changed.connect(func(_value: float) -> void: edited.emit())
	add_child(_scale)
	var choose := Button.new()
	choose.text = "Choose"
	choose.pressed.connect(func() -> void: choose_requested.emit())
	add_child(choose)
	_remove.text = "Remove"
	_remove.pressed.connect(func() -> void: removed.emit())
	add_child(_remove)
	_show(str(original.get("path", "")))
	_scale.set_value_no_signal(clampf(float(original.get("scale", DEFAULT_SCALE)), MIN_SCALE, MAX_SCALE))


## Whether no sprite is chosen yet: the empty row at the end of the list.
func is_blank() -> bool:
	return path.is_empty()


## The empty row has nothing to remove or scale; those controls stay in place, unseen, so the buttons line up.
func refresh_remove() -> void:
	_remove.disabled = is_blank()
	_remove.modulate.a = 0.0 if is_blank() else 1.0
	_scale.editable = not is_blank()
	_scale.modulate.a = 0.0 if is_blank() else 1.0


## The sprite as the row's fields have it now: {"path": String, "scale": float}.
func entry() -> Dictionary:
	return {"path": path, "scale": snappedf(_scale.value, 0.01)}


## Returns {"error": "", "value": Variant} with the sprite as the content file stores it: the path while the scale is 1,
## otherwise {"path", "scale"}.
func serialize() -> Dictionary:
	if not FileAccess.file_exists(path):
		return {"error": "The sprite %s doesn't exist." % path.get_file(), "value": path}
	var stored := entry()
	return {"error": "", "value": path if is_equal_approx(stored.scale, DEFAULT_SCALE) else stored}


## Turns a stored sprite (a path or {"path", "scale"}) into the {"path", "scale"} entry rows are made from.
static func entry_of(stored: Variant) -> Dictionary:
	if stored is Dictionary:
		return {"path": str(stored.get("path", "")), "scale": float(stored.get("scale", DEFAULT_SCALE))}
	return {"path": str(stored), "scale": DEFAULT_SCALE}


func _show(new_path: String) -> void:
	path = new_path
	var exists := not path.is_empty() and ResourceLoader.exists(path)
	_preview.texture = load(path) as Texture2D if exists else null
	if path.is_empty():
		_file_name.text = "No sprite"
	else:
		_file_name.text = path.get_file() if exists else "%s (missing file)" % path.get_file()
