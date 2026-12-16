@tool
extends VBoxContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

## Edits the masters that live in one place and the techniques each of them teaches.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CombatValues = preload("res://addons/rymora_content_editor/combat_values.gd")
const POWERS_PATH := "res://assets/data/content/powers.json"
const KINDS := {"Power": "Power", "Condition": "Condition", "Value": "Value"}
const MAX_PRICE := 999999999
const MAX_TRAINING_SECONDS := 2592000
const KIND_WIDTH := 120
const ITEM_WIDTH := 180

var _powers: Dictionary = {}
var _power_error := ""
var _value_error := ""
var _value_choices: Dictionary = {}
var _load_error := ""
var _masters: Array[Dictionary] = []
var _master_list := VBoxContainer.new()


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	var heading := HBoxContainer.new()
	add_child(heading)
	var title := Label.new()
	title.text = "Masters"
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	heading.add_child(title)
	_master_list.add_theme_constant_override("separation", 10)
	add_child(_master_list)


func load_masters(value: Variant) -> void:
	_reload_powers()
	_reload_values()
	for master in _masters:
		_master_list.remove_child(master.panel)
		master.panel.queue_free()
	_masters.clear()
	_load_error = ""
	if value != null and value is not Array:
		_load_error = "The master list is invalid."
	elif value != null:
		for master in value:
			_add_master(master if master is Dictionary else {})
	_ensure_blank_master()


## Reads the powers and values again and gives every technique field the current list, keeping what each one has chosen.
func refresh_catalogs() -> void:
	_reload_powers()
	_reload_values()
	for master in _masters:
		for technique in master.techniques:
			_fill(technique.power, _powers, _option_value(technique.power))
			_fill(technique.value, _value_choices, _option_value(technique.value))


## `other_places` are the saved places besides this one: a power can be taught by one master only.
func serialize(other_places: Array = []) -> Dictionary:
	if not _load_error.is_empty():
		return {"error": _load_error}
	if not _power_error.is_empty() and _uses_powers():
		return {"error": _power_error}
	if not _value_error.is_empty() and _uses_values():
		return {"error": _value_error}
	var result: Array = []
	for master_index in _masters.size():
		var master := _masters[master_index]
		if _master_is_blank(master):
			continue
		var master_name: String = master.name_input.text.strip_edges()
		var techniques: Array = []
		for technique_index in master.techniques.size():
			if _technique_is_blank(master.techniques[technique_index]):
				continue
			var technique := _serialize_technique(master.techniques[technique_index])
			if technique.is_empty():
				return {"error": "Power %d of %s is incomplete." % [technique_index + 1, _master_label(master_name, master_index)]}
			techniques.append(technique)
		var entry: Dictionary = master.source.duplicate(true)
		_set_field(entry, "id", master.id)
		if master_name.is_empty():
			entry.erase(_field_key(entry, "name"))
		else:
			_set_field(entry, "name", master_name)
		_set_field(entry, "techniques", techniques)
		result.append(entry)
	return {"error": _shared_power_error(result, other_places), "masters": result}


func _shared_power_error(masters: Array, other_places: Array) -> String:
	var teachers := {}
	for index in masters.size():
		var master: Dictionary = masters[index]
		var master_name := _master_label(_field(master, "name", ""), index)
		for power in _taught_powers(master):
			if teachers.has(power):
				return "%s is taught by %s and by %s." % [_powers.get(power, power), teachers[power], master_name]
			teachers[power] = master_name
	for place in other_places:
		var other_masters: Variant = _field(place, "masters", []) if place is Dictionary else []
		if other_masters is not Array:
			continue
		for index in other_masters.size():
			var master: Variant = other_masters[index]
			if master is not Dictionary:
				continue
			for power in _taught_powers(master):
				if teachers.has(power):
					return "%s is already taught by %s, at %s." % [
						_powers.get(power, power), _master_label(_field(master, "name", ""), index), _field(place, "name", "another place")]
	return ""


static func _master_label(value: Variant, index: int) -> String:
	var master_name: String = value.strip_edges() if value is String else ""
	return "Master %d" % (index + 1) if master_name.is_empty() else master_name


static func _taught_powers(master: Dictionary) -> Array:
	var powers := []
	var techniques: Variant = _field(master, "techniques", [])
	if techniques is not Array:
		return powers
	for technique in techniques:
		if technique is Dictionary and str(_field(technique, "kind", "")) == "Power":
			var power := str(_field(technique, "powerId", ""))
			if not power.is_empty() and not powers.has(power):
				powers.append(power)
	return powers


func _add_master(original: Dictionary) -> void:
	var panel := PanelContainer.new()
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 6)
	panel.add_child(rows)
	_master_list.add_child(panel)
	var header := HBoxContainer.new()
	rows.add_child(header)
	var name_input := LineEdit.new()
	name_input.placeholder_text = "Master name"
	var original_name: Variant = _field(original, "name", null)
	name_input.text = original_name if original_name is String else ""
	name_input.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_input.text_changed.connect(func(_value: String) -> void: _changed())
	header.add_child(name_input)
	var technique_list := VBoxContainer.new()
	var master := {"panel": panel, "source": original, "name_input": name_input, "techniques": [] as Array[Dictionary],
		"list": technique_list, "id": str(_field(original, "id", Files.new_guid()))}
	master["remove"] = _button(header, "Remove master", func() -> void: _remove_master(master))
	rows.add_child(technique_list)
	var techniques: Variant = _field(original, "techniques", [])
	if techniques is Array:
		for technique in techniques:
			_add_technique(master, technique if technique is Dictionary else {})
	_ensure_blank_technique(master)
	_masters.append(master)
	_refresh_remove_buttons()


func _add_technique(master: Dictionary, original: Dictionary) -> void:
	var fields := HFlowContainer.new()
	fields.add_theme_constant_override("h_separation", 8)
	fields.add_theme_constant_override("v_separation", 6)
	master.list.add_child(fields)
	var kind := OptionButton.new()
	var power := SearchablePicker.option()
	var condition := SearchablePicker.option()
	var value := SearchablePicker.option()
	var price := _spin(0, MAX_PRICE, "cobre", 140)
	var time := _spin(1, MAX_TRAINING_SECONDS, "s", 120)
	kind.custom_minimum_size.x = KIND_WIDTH
	power.custom_minimum_size.x = ITEM_WIDTH
	condition.custom_minimum_size.x = ITEM_WIDTH
	value.custom_minimum_size.x = ITEM_WIDTH
	_fill_kind(kind, str(_field(original, "kind", "Condition")) if not original.is_empty() else "")
	_fill(power, _powers, str(_field(original, "powerId", "")))
	_fill(condition, CombatValues.CONDITIONS, str(_field(original, "condition", "Always")))
	_fill(value, _value_choices, _saved_value_id(_field(original, "value", null)))
	price.value = _number(_field(original, "price", 0), 0)
	time.value = _number(_field(original, "trainingSeconds", 60), 60)
	_field_control(fields, "Type", kind)
	var power_field := _field_control(fields, "Power", power)
	var condition_field := _field_control(fields, "Condition", condition)
	var value_field := _field_control(fields, "Value", value)
	var price_field := _field_control(fields, "Price", price)
	var time_field := _field_control(fields, "Total time", time)
	var technique := {"row": fields, "source": original, "id": str(_field(original, "id", Files.new_guid())),
		"kind": kind, "power": power, "condition": condition, "value": value, "price": price, "time": time,
		"power_field": power_field, "condition_field": condition_field, "value_field": value_field,
		"price_field": price_field, "time_field": time_field}
	technique["remove"] = _button(fields, "Remove", func() -> void: _remove_technique(master, technique))
	master.techniques.append(technique)
	_sync_kind(technique)
	kind.item_selected.connect(func(_index: int) -> void:
		_sync_kind(technique)
		if _option_value(kind).is_empty() and master.techniques.back() != technique:
			_remove_technique(master, technique)
			return
		_changed()
	)
	for option in [power, condition, value]:
		option.item_selected.connect(func(_index: int) -> void: _changed())
	for spin in [price, time]:
		spin.value_changed.connect(func(_value: float) -> void: _changed())


func _serialize_technique(technique: Dictionary) -> Dictionary:
	var kind := _option_value(technique.kind)
	for spin in [technique.price, technique.time]:
		spin.apply()
	var entry: Dictionary = technique.source.duplicate(true)
	for key in ["powerId", "condition", "value"]:
		entry.erase(_field_key(entry, key))
	match kind:
		"Power":
			var power := _option_value(technique.power)
			if not _powers.has(power):
				return {}
			_set_field(entry, "powerId", power)
		"Condition":
			var condition := _option_value(technique.condition)
			if not CombatValues.CONDITIONS.has(condition):
				return {}
			_set_field(entry, "condition", condition)
		"Value":
			var value := _option_value(technique.value)
			if not _value_choices.has(value):
				return {}
			var separator := value.find(":")
			_set_field(entry, "value", {"kind": value.substr(0, separator), "key": value.substr(separator + 1)})
		_:
			return {}
	_set_field(entry, "id", technique.id)
	_set_field(entry, "kind", kind)
	_set_field(entry, "price", int(technique.price.value))
	_set_field(entry, "trainingSeconds", int(technique.time.value))
	return entry


func _sync_kind(technique: Dictionary) -> void:
	var kind := _option_value(technique.kind)
	technique.power_field.visible = kind == "Power"
	technique.condition_field.visible = kind == "Condition"
	technique.value_field.visible = kind == "Value"
	technique.price_field.visible = not kind.is_empty()
	technique.time_field.visible = not kind.is_empty()
	technique.remove.visible = not kind.is_empty()


func _remove_master(master: Dictionary) -> void:
	_masters.erase(master)
	_master_list.remove_child(master.panel)
	master.panel.queue_free()
	_ensure_blank_master()
	_changed()


func _remove_technique(master: Dictionary, technique: Dictionary) -> void:
	master.techniques.erase(technique)
	master.list.remove_child(technique.row)
	technique.row.queue_free()
	_ensure_blank_technique(master)
	_changed()


## Keeps one empty technique at the end of the master, ready to be used.
func _ensure_blank_technique(master: Dictionary) -> void:
	if master.techniques.is_empty() or not _technique_is_blank(master.techniques.back()):
		_add_technique(master, {})


## Keeps one empty master at the end of the list, ready to be used.
func _ensure_blank_master() -> void:
	if _masters.is_empty() or not _master_is_blank(_masters.back()):
		_add_master({})
	_refresh_remove_buttons()


func _master_is_blank(master: Dictionary) -> bool:
	return master.name_input.text.strip_edges().is_empty() and master.source.is_empty() \
		and master.techniques.all(_technique_is_blank)


## A new technique with no type chosen is the empty one at the end of the master.
func _technique_is_blank(technique: Dictionary) -> bool:
	return technique.source.is_empty() and _option_value(technique.kind).is_empty()


func _refresh_remove_buttons() -> void:
	for master in _masters:
		master.remove.visible = not _master_is_blank(master)


func _changed() -> void:
	for master in _masters:
		_ensure_blank_technique(master)
	_ensure_blank_master()
	edited.emit()


func _uses_powers() -> bool:
	for master in _masters:
		for technique in master.techniques:
			if _option_value(technique.kind) == "Power":
				return true
	return false


func _uses_values() -> bool:
	for master in _masters:
		for technique in master.techniques:
			if _option_value(technique.kind) == "Value":
				return true
	return false


func _reload_values() -> void:
	var snapshot := CombatValues.load_values()
	_value_error = snapshot.error
	_value_choices = CombatValues.choices(snapshot.values)


static func _saved_value_id(value: Variant) -> String:
	if value is not Dictionary:
		return ""
	return CombatValues.value_id(str(_field(value, "kind", "")), str(_field(value, "key", "")))


func _reload_powers() -> void:
	var snapshot := Files.read_array(POWERS_PATH)
	_powers.clear()
	_power_error = snapshot.error
	if not snapshot.ok:
		return
	for entry in snapshot.data:
		var id := str(_field(entry, "id", "")) if entry is Dictionary else ""
		if id.is_empty() or _powers.has(id):
			_power_error = "Invalid power catalog."
			return
		_powers[id] = str(_field(entry, "name", id))


static func _spin(minimum: float, maximum: float, suffix: String, width: float) -> SpinBox:
	var spin := SpinBox.new()
	spin.min_value = minimum
	spin.max_value = maximum
	spin.step = 1
	spin.suffix = suffix
	spin.custom_minimum_size.x = width
	return spin


static func _number(value: Variant, fallback: float) -> float:
	return float(value) if value is int or value is float else fallback


static func _fill(option: OptionButton, choices: Dictionary, selected: String) -> void:
	option.clear()
	for value in Files.keys_by_label(choices):
		option.add_item(choices[value])
		option.set_item_metadata(option.item_count - 1, value)
	option.select(-1)
	for index in option.item_count:
		if str(option.get_item_metadata(index)).nocasecmp_to(selected) == 0:
			option.select(index)
	if option.selected < 0 and option.item_count > 0:
		option.select(0)


static func _fill_kind(option: OptionButton, selected: String) -> void:
	option.clear()
	option.add_item("None")
	option.set_item_metadata(0, "")
	for kind in KINDS:
		option.add_item(KINDS[kind])
		option.set_item_metadata(option.item_count - 1, kind)
	option.select(0)
	for index in option.item_count:
		if str(option.get_item_metadata(index)).nocasecmp_to(selected) == 0:
			option.select(index)


static func _option_value(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option.selected >= 0 else ""


static func _field(record: Dictionary, key: String, fallback: Variant) -> Variant:
	return record.get(_field_key(record, key), fallback)


static func _set_field(record: Dictionary, key: String, value: Variant) -> void:
	record[_field_key(record, key)] = value


static func _field_key(record: Dictionary, key: String) -> String:
	for existing in record:
		if str(existing).nocasecmp_to(key) == 0:
			return existing
	return key


static func _field_control(parent: Control, title: String, control: Control) -> VBoxContainer:
	var group := VBoxContainer.new()
	var label := Label.new()
	label.text = title
	group.add_child(label)
	group.add_child(control)
	parent.add_child(group)
	return group


static func _button(parent: Control, title: String, action: Callable) -> Button:
	var button := Button.new()
	button.text = title
	button.pressed.connect(action)
	parent.add_child(button)
	return button
