@tool
extends VBoxContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const PowerEditor = preload("res://addons/rymora_content_editor/power_editor.gd")

## Edits the powers a monster has learned: a power picker with Add, and one row per learned power with Remove.

signal edited
signal exclusive_removed(ids: Array)

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const POWERS_PATH := "res://assets/data/content/powers.json"

var _picker := SearchablePicker.option()
var _add := Button.new()
var _list := VBoxContainer.new()
var _empty := Label.new()
var _power_names: Dictionary = {}
var _exclusive: Array = []
var _learned: Array[String] = []
var _shared_section := VBoxContainer.new()
var _exclusive_count := Label.new()
var _editor: PowerEditor
var _window: Window
var _race_mode := false
var _anima_enabled := CheckButton.new()
var _anima_fields := VBoxContainer.new()
var _anima_power := SearchablePicker.option()
var _anima_chance := LineEdit.new()
var _anima_quantity := LineEdit.new()
var _anima_item_id := ""
var _anima_power_id := ""


func _init() -> void:
	add_theme_constant_override("separation", 8)
	var title := Label.new()
	title.text = "Powers"
	add_child(title)
	add_child(_shared_section)
	var picker_row := HBoxContainer.new()
	_picker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_picker.fit_to_longest_item = false
	picker_row.add_child(_picker)
	_add.text = "Add"
	_add.pressed.connect(_add_picked_power)
	picker_row.add_child(_add)
	_shared_section.add_child(picker_row)
	_empty.text = "No powers learned."
	_shared_section.add_child(_empty)
	_list.add_theme_constant_override("separation", 4)
	_shared_section.add_child(_list)
	var exclusive_row := HBoxContainer.new()
	_exclusive_count.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	exclusive_row.add_child(_exclusive_count)
	var edit_exclusive := Button.new()
	edit_exclusive.text = "Edit exclusive powers"
	edit_exclusive.pressed.connect(_open_exclusive_editor)
	exclusive_row.add_child(edit_exclusive)
	add_child(exclusive_row)
	_anima_enabled.text = "Drops an Anima Stone"
	_anima_enabled.toggled.connect(func(enabled: bool) -> void:
		_anima_fields.visible = enabled
		edited.emit()
	)
	add_child(_anima_enabled)
	_anima_power.fit_to_longest_item = false
	_anima_power.item_selected.connect(func(index: int) -> void:
		_anima_power_id = str(_anima_power.get_item_metadata(index))
		edited.emit()
	)
	_anima_chance.text_changed.connect(func(_text: String) -> void: edited.emit())
	_anima_quantity.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_anima_field("Power taught", _anima_power)
	_add_anima_field("Drop chance (%)", _anima_chance)
	_add_anima_field("Stones needed", _anima_quantity)
	_anima_fields.hide()
	add_child(_anima_fields)
	_update_exclusive_summary()


func configure_race() -> void:
	_race_mode = true
	_shared_section.hide()
	_anima_enabled.text = "Monsters of this race drop an Anima Stone"


func _open_exclusive_editor() -> void:
	if _editor == null:
		_window = Window.new()
		_window.title = "Exclusive powers"
		_window.transient = true
		_window.exclusive = true
		_window.min_size = Vector2i(620, 450)
		_window.hide()
		_editor = PowerEditor.new()
		_editor.configure_scoped()
		_editor.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		_editor.scoped_powers_changed.connect(_replace_exclusive)
		_window.add_child(_editor)
		_window.close_requested.connect(func() -> void: _editor.close_scoped(_window.hide))
		add_child(_window)
	_editor.display_scoped(_exclusive)
	_window.popup_centered_ratio(0.85)


func _replace_exclusive(records: Array) -> void:
	var previous := exclusive_ids(_exclusive)
	_exclusive = records.duplicate(true)
	var current := exclusive_ids(_exclusive)
	var removed := previous.filter(func(id: String) -> bool: return not current.has(id))
	if removed.any(func(id: String) -> bool: return id.nocasecmp_to(_anima_power_id) == 0):
		_anima_power_id = ""
		_anima_enabled.set_pressed_no_signal(false)
		_anima_fields.hide()
	_render()
	if not removed.is_empty():
		exclusive_removed.emit(removed)
	edited.emit()


func exclusive_powers() -> Array:
	return _exclusive.duplicate(true)


static func exclusive_ids(records: Array) -> Array[String]:
	var ids: Array[String] = []
	for record in records:
		if record is Dictionary:
			var id := str(record.get(Files.field_key(record, "id"), ""))
			if not id.is_empty():
				ids.append(id)
	return ids


func _update_exclusive_summary() -> void:
	var names: Array[String] = []
	for record in _exclusive:
		if record is Dictionary:
			names.append(str(record.get(Files.field_key(record, "name"), "")))
	_exclusive_count.text = "No exclusive powers" if names.is_empty() else ", ".join(names)


func _add_anima_field(title: String, field: Control) -> void:
	var row := HBoxContainer.new()
	var label := Label.new()
	label.text = title
	label.custom_minimum_size.x = 135
	row.add_child(label)
	field.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(field)
	_anima_fields.add_child(row)


## Reads the powers catalog again and returns its read error, or an empty text.
func reload_powers() -> String:
	var powers := Files.read_array(POWERS_PATH)
	_power_names.clear()
	for entry in powers.data:
		if entry is Dictionary and entry.get("id") is String and entry.get("name") is String:
			_power_names[entry.id.to_lower()] = {"id": entry.id, "name": entry.name}
	_render()
	return powers.error if not powers.ok else ""


func display(record: Dictionary) -> void:
	var exclusive: Variant = record.get(Files.field_key(record, "exclusivePowers"), [])
	_exclusive = exclusive.duplicate(true) if exclusive is Array else []
	_learned.clear()
	var ids: Variant = record.get(Files.field_key(record, "powerIds"), [])
	if not _race_mode and ids is Array:
		for id in ids:
			if id is String and not _is_learned(id):
				_learned.append(id)
	var stone: Variant = record.get(Files.field_key(record, "animaStone"), {})
	if stone is not Dictionary:
		stone = {}
	_anima_enabled.set_pressed_no_signal(not stone.is_empty())
	_anima_fields.visible = _anima_enabled.button_pressed
	_anima_item_id = str(stone.get(Files.field_key(stone, "itemId"), ""))
	_anima_power_id = str(stone.get(Files.field_key(stone, "powerId"), ""))
	_anima_chance.text = str(stone.get(Files.field_key(stone, "chance"), ""))
	var quantity: Variant = stone.get(Files.field_key(stone, "requiredQuantity"), "")
	_anima_quantity.text = str(int(quantity)) if quantity is float and quantity == floorf(quantity) else str(quantity)
	_render()


## The ids of the learned powers.
func learned_ids() -> Array[String]:
	var ids := _learned.duplicate()
	ids.append_array(exclusive_ids(_exclusive))
	return ids


func serialize() -> Dictionary:
	var ids: Array[String] = []
	for id in _learned:
		if not _power_names.has(id.to_lower()):
			return {"error": "Power %s is not in the powers catalog." % id}
		ids.append(_power_names[id.to_lower()].id)
	var stone := {}
	if _anima_enabled.button_pressed:
		var power_id := _anima_choices().keys().filter(func(id: String) -> bool: return id.nocasecmp_to(_anima_power_id) == 0)
		if power_id.is_empty():
			return {"error": "Select a power for the Anima Stone."}
		var chance := _anima_chance.text.strip_edges().replace(",", ".")
		if not chance.is_valid_float() or not is_finite(chance.to_float()) or chance.to_float() <= 0 or chance.to_float() > 100:
			return {"error": "Enter an Anima Stone drop chance above 0 and up to 100."}
		var quantity := _anima_quantity.text.strip_edges()
		if not quantity.is_valid_int() or quantity.to_int() < 1 or quantity.to_int() > 2147483647:
			return {"error": "Enter a positive whole number of Anima Stones needed."}
		stone = {
			"itemId": Files.new_guid() if _anima_item_id.is_empty() else _anima_item_id,
			"powerId": power_id[0],
			"chance": chance.to_float(),
			"requiredQuantity": quantity.to_int(),
		}
	return {"error": "", "powerIds": ids, "animaStone": stone, "exclusivePowers": exclusive_powers()}


func _render() -> void:
	_update_exclusive_summary()
	_render_picker()
	for child in _list.get_children():
		_list.remove_child(child)
		child.queue_free()
	_empty.visible = _learned.is_empty()
	var sorted := _learned.duplicate()
	sorted.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_power_label(a), _power_label(b)))
	for id in sorted:
		_add_row(id)
	var choices := _anima_choices()
	_anima_power.clear()
	var selected := -1
	for id: String in Files.keys_by_label(choices):
		var index: int = _anima_power.item_count
		_anima_power.add_item(choices[id])
		_anima_power.set_item_metadata(index, id)
		if id.nocasecmp_to(_anima_power_id) == 0:
			selected = index
	_anima_power.selected = selected
	_anima_power.disabled = _anima_power.item_count == 0


func _anima_choices() -> Dictionary:
	var choices := {}
	for id in _learned:
		if _power_names.has(id.to_lower()):
			choices[_power_names[id.to_lower()].id] = _power_label(id)
	for record in _exclusive:
		if record is Dictionary:
			var id := str(record.get(Files.field_key(record, "id"), ""))
			if not id.is_empty():
				choices[id] = str(record.get(Files.field_key(record, "name"), id))
	return choices


func _add_row(id: String) -> void:
	var row := HBoxContainer.new()
	var name := Label.new()
	name.text = _power_label(id) if _power_names.has(id.to_lower()) else "%s (missing power)" % id
	name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(name)
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(_remove_power.bind(id))
	row.add_child(remove)
	_list.add_child(row)


func _render_picker() -> void:
	_picker.clear()
	var available: Array = _power_names.keys().filter(func(key: String) -> bool: return not _is_learned(key))
	available.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_power_names[a].name, _power_names[b].name))
	for key: String in available:
		_picker.add_item(_power_names[key].name)
		_picker.set_item_metadata(_picker.item_count - 1, _power_names[key].id)
	if available.is_empty():
		_picker.add_item("No powers registered." if _power_names.is_empty() else "All powers added.")
		_picker.set_item_disabled(0, true)
	_picker.disabled = available.is_empty()
	_add.disabled = available.is_empty()


func _add_picked_power() -> void:
	if _picker.disabled or _picker.selected < 0:
		return
	_learned.append(str(_picker.get_item_metadata(_picker.selected)))
	_render()
	edited.emit()


func _remove_power(id: String) -> void:
	_learned = _learned.filter(func(learned: String) -> bool: return learned.nocasecmp_to(id) != 0)
	_render()
	edited.emit()


func _is_learned(id: String) -> bool:
	return _learned.any(func(learned: String) -> bool: return learned.nocasecmp_to(id) == 0)


func _power_label(id: String) -> String:
	var entry: Variant = _power_names.get(id.to_lower())
	return entry.name if entry is Dictionary else id
