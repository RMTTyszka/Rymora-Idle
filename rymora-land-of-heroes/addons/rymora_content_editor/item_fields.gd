@tool
extends VBoxContainer

## Item fields besides name, level and weight: the icon, the base price, what the item can be used for and, for a
## consumable, the life and Spirit Points using it restores at once, the effect it gives, how long that effect lasts and
## whether the item is an elixir. Any item can also name what crafting it takes, whether it shelters a Rest and the effect it gives as furniture.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const ConsumableFields = preload("res://addons/rymora_content_editor/consumable_fields.gd")
const CraftingFields = preload("res://addons/rymora_content_editor/item_crafting_fields.gd")
const ShelterFields = preload("res://addons/rymora_content_editor/item_shelter_fields.gd")
const FurnitureFields = preload("res://addons/rymora_content_editor/item_furniture_fields.gd")
const CoinField = preload("res://addons/rymora_content_editor/coin_field.gd")
const USES := {"ingredient": "Ingredient", "sellable": "Sellable", "consumable": "Consumable", "seed": "Seed"}

const ICON_SIZE := 64
const ICON_FILTERS := ["*.png, *.webp, *.svg, *.jpg, *.jpeg ; Images"]

var _icon_preview := TextureRect.new()
var _icon_name := Label.new()
var _icon_clear := Button.new()
var _icon_dialog := FileDialog.new()
var _icon_path := ""
var _price := CoinField.new()
var _uses: Dictionary = {}
var _consumable := ConsumableFields.new()
var _crafting := CraftingFields.new()
var _shelter := ShelterFields.new()
var _furniture := FurnitureFields.new()


func _init() -> void:
	add_theme_constant_override("separation", 8)
	_add_row("Icon", _build_icon_row())
	_price.edited.connect(func() -> void: edited.emit())
	_add_row("Base price", _price)
	var flags := HBoxContainer.new()
	flags.add_theme_constant_override("separation", 16)
	for key in Files.keys_by_label(USES):
		var check := CheckBox.new()
		check.text = USES[key]
		check.toggled.connect(func(_pressed: bool) -> void:
			_show_consumable_fields()
			edited.emit()
		)
		flags.add_child(check)
		_uses[key] = check
	_add_row("Uses", flags)
	_consumable.edited.connect(func() -> void: edited.emit())
	add_child(_consumable)
	_crafting.edited.connect(func() -> void: edited.emit())
	add_child(_crafting)
	_shelter.edited.connect(func() -> void: edited.emit())
	add_child(_shelter)
	_furniture.edited.connect(func() -> void: edited.emit())
	add_child(_furniture)


func display(record: Dictionary) -> void:
	var icon: Variant = record.get("icon")
	_show_icon(icon if icon is String else "")
	_price.set_copper(record.get("basePrice", 0))
	for key in _uses:
		_uses[key].set_pressed_no_signal(record.get(key, false) == true)
	_consumable.display(record)
	_crafting.display(record)
	_shelter.display(record)
	_furniture.display(record)
	_show_consumable_fields()


## Writes the fields into [param record] and returns an error text, or an empty text when they are valid.
func apply(record: Dictionary) -> String:
	var price := _price.copper()
	if not price.error.is_empty():
		return "Base price: %s" % price.error
	record["basePrice"] = price.copper
	if _icon_path.is_empty():
		record.erase("icon")
	else:
		record["icon"] = _icon_path
	for key in _uses:
		record[key] = _uses[key].button_pressed
	var error := _crafting.apply(record)
	if error.is_empty():
		error = _shelter.apply(record)
	if error.is_empty():
		error = _furniture.apply(record)
	if not error.is_empty():
		return error
	if not _uses.consumable.button_pressed:
		ConsumableFields.clear(record)
		return ""
	return _consumable.apply(record)


func _show_consumable_fields() -> void:
	_consumable.visible = _uses.consumable.button_pressed


func _build_icon_row() -> HBoxContainer:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	var frame := PanelContainer.new()
	frame.custom_minimum_size = Vector2(ICON_SIZE, ICON_SIZE)
	_icon_preview.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_icon_preview.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	frame.add_child(_icon_preview)
	row.add_child(frame)
	_icon_name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_icon_name.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	row.add_child(_icon_name)
	var choose := Button.new()
	choose.text = "Choose"
	choose.pressed.connect(func() -> void: _icon_dialog.popup_centered_ratio(0.6))
	row.add_child(choose)
	_icon_clear.text = "Clear"
	_icon_clear.pressed.connect(func() -> void: _change_icon(""))
	row.add_child(_icon_clear)
	_icon_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	_icon_dialog.access = FileDialog.ACCESS_RESOURCES
	_icon_dialog.filters = PackedStringArray(ICON_FILTERS)
	_icon_dialog.title = "Choose icon"
	_icon_dialog.file_selected.connect(_change_icon)
	row.add_child(_icon_dialog)
	return row


func _change_icon(path: String) -> void:
	if path == _icon_path:
		return
	_show_icon(path)
	edited.emit()


func _show_icon(path: String) -> void:
	_icon_path = path
	var exists := not path.is_empty() and ResourceLoader.exists(path)
	_icon_preview.texture = load(path) as Texture2D if exists else null
	if path.is_empty():
		_icon_name.text = "No icon"
	else:
		_icon_name.text = path.get_file() if exists else "%s (missing file)" % path.get_file()
	_icon_clear.disabled = path.is_empty()


func _add_row(title: String, control: Control, parent: Control = self) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
