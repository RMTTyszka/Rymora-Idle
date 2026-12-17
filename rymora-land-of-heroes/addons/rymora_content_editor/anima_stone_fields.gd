@tool
extends VBoxContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

## Edits the Anima Stone a monster or race can drop: the power it teaches, the drop chance and the stones needed.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const LABEL_WIDTH := 135

var _enabled := CheckButton.new()
var _fields := VBoxContainer.new()
var _power := SearchablePicker.option()
var _chance := LineEdit.new()
var _quantity := LineEdit.new()
var _choices: Dictionary = {}
var _item_id := ""
var _power_id := ""


func _init() -> void:
	add_theme_constant_override("separation", 8)
	_enabled.text = "Drops an Anima Stone"
	_enabled.toggled.connect(func(enabled: bool) -> void:
		_fields.visible = enabled
		edited.emit()
	)
	add_child(_enabled)
	_power.fit_to_longest_item = false
	_power.item_selected.connect(func(index: int) -> void:
		_power_id = str(_power.get_item_metadata(index))
		edited.emit()
	)
	_chance.text_changed.connect(func(_text: String) -> void: edited.emit())
	_quantity.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_field("Power taught", _power)
	_add_field("Drop chance (%)", _chance)
	_add_field("Stones needed", _quantity)
	_fields.hide()
	add_child(_fields)


func set_caption(text: String) -> void:
	_enabled.text = text


## Sets the powers the stone can teach, as ids with their names.
func set_choices(choices: Dictionary) -> void:
	_choices = choices
	_power.clear()
	var selected := -1
	for id: String in Files.keys_by_label(choices):
		var index: int = _power.item_count
		_power.add_item(choices[id])
		_power.set_item_metadata(index, id)
		if id.nocasecmp_to(_power_id) == 0:
			selected = index
	_power.selected = selected
	_power.disabled = _power.item_count == 0


## Drops the stone when it teaches one of the removed powers.
func forget_powers(ids: Array) -> void:
	if ids.any(func(id: String) -> bool: return id.nocasecmp_to(_power_id) == 0):
		_power_id = ""
		_enabled.set_pressed_no_signal(false)
		_fields.hide()


func display(record: Dictionary) -> void:
	var stone: Variant = record.get(Files.field_key(record, "animaStone"), {})
	if stone is not Dictionary:
		stone = {}
	_enabled.set_pressed_no_signal(not stone.is_empty())
	_fields.visible = _enabled.button_pressed
	_item_id = str(stone.get(Files.field_key(stone, "itemId"), ""))
	_power_id = str(stone.get(Files.field_key(stone, "powerId"), ""))
	_chance.text = str(stone.get(Files.field_key(stone, "chance"), ""))
	var quantity: Variant = stone.get(Files.field_key(stone, "requiredQuantity"), "")
	_quantity.text = str(int(quantity)) if quantity is float and quantity == floorf(quantity) else str(quantity)
	set_choices(_choices)


func serialize() -> Dictionary:
	if not _enabled.button_pressed:
		return {"error": "", "animaStone": {}}
	var power_id := _choices.keys().filter(func(id: String) -> bool: return id.nocasecmp_to(_power_id) == 0)
	if power_id.is_empty():
		return {"error": "Select a power for the Anima Stone."}
	var chance := _chance.text.strip_edges().replace(",", ".")
	if not chance.is_valid_float() or not is_finite(chance.to_float()) or chance.to_float() <= 0 or chance.to_float() > 100:
		return {"error": "Enter an Anima Stone drop chance above 0 and up to 100."}
	var quantity := _quantity.text.strip_edges()
	if not quantity.is_valid_int() or quantity.to_int() < 1 or quantity.to_int() > 2147483647:
		return {"error": "Enter a positive whole number of Anima Stones needed."}
	if _item_id.is_empty():
		_item_id = Files.new_guid()
	return {"error": "", "animaStone": {
		"itemId": _item_id,
		"powerId": power_id[0],
		"chance": chance.to_float(),
		"requiredQuantity": quantity.to_int(),
	}}


func _add_field(title: String, field: Control) -> void:
	var row := HBoxContainer.new()
	var label := Label.new()
	label.text = title
	label.custom_minimum_size.x = LABEL_WIDTH
	row.add_child(label)
	field.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(field)
	_fields.add_child(row)
