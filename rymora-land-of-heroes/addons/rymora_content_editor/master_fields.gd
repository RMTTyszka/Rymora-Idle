@tool
extends VBoxContainer

## Edits the masters that live in one place and the techniques each of them teaches.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const POWERS_PATH := "res://assets/data/content/powers.json"
const KINDS := {"Power": "Poder", "Condition": "Condição", "LifePercent": "Valor"}
const CONDITIONS := {"Always": "Sempre", "LifeAtMost": "Vida de até", "LifeAtLeast": "Vida a partir de"}
const MAX_PRICE := 999999999
const MAX_TRAINING_SECONDS := 2592000
const KIND_WIDTH := 120
const ITEM_WIDTH := 180

var _powers: Dictionary = {}
var _power_error := ""
var _load_error := ""
var _masters: Array[Dictionary] = []
var _master_list := VBoxContainer.new()
var _empty := Label.new()


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	var heading := HBoxContainer.new()
	add_child(heading)
	var title := Label.new()
	title.text = "Mestres"
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	heading.add_child(title)
	_button(heading, "Adicionar mestre", func() -> void:
		_add_master({})
		edited.emit()
	)
	_empty.text = "Nenhum mestre neste lugar."
	add_child(_empty)
	_master_list.add_theme_constant_override("separation", 10)
	add_child(_master_list)


func load_masters(value: Variant) -> void:
	_reload_powers()
	for master in _masters:
		_master_list.remove_child(master.panel)
		master.panel.queue_free()
	_masters.clear()
	_load_error = ""
	if value != null and value is not Array:
		_load_error = "A lista de mestres é inválida."
	elif value != null:
		for master in value:
			_add_master(master if master is Dictionary else {})
	_refresh_empty()


func serialize() -> Dictionary:
	if not _load_error.is_empty():
		return {"error": _load_error}
	if not _power_error.is_empty() and _uses_powers():
		return {"error": _power_error}
	var result: Array = []
	for master_index in _masters.size():
		var master := _masters[master_index]
		var master_name: String = master.name_input.text.strip_edges()
		if master_name.is_empty():
			return {"error": "O mestre %d precisa de um nome." % (master_index + 1)}
		var techniques: Array = []
		for technique_index in master.techniques.size():
			var technique := _serialize_technique(master.techniques[technique_index])
			if technique.is_empty():
				return {"error": "A técnica %d de %s está incompleta." % [technique_index + 1, master_name]}
			techniques.append(technique)
		var entry: Dictionary = master.source.duplicate(true)
		_set_field(entry, "id", master.id)
		_set_field(entry, "name", master_name)
		_set_field(entry, "techniques", techniques)
		result.append(entry)
	return {"error": "", "masters": result}


func _add_master(original: Dictionary) -> void:
	var panel := PanelContainer.new()
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 6)
	panel.add_child(rows)
	_master_list.add_child(panel)
	var header := HBoxContainer.new()
	rows.add_child(header)
	var name_input := LineEdit.new()
	name_input.placeholder_text = "Nome do mestre"
	name_input.text = str(_field(original, "name", ""))
	name_input.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_input.text_changed.connect(func(_value: String) -> void: edited.emit())
	header.add_child(name_input)
	var technique_list := VBoxContainer.new()
	var master := {"panel": panel, "source": original, "name_input": name_input, "techniques": [] as Array[Dictionary],
		"list": technique_list, "id": str(_field(original, "id", Files.new_guid()))}
	_button(header, "Adicionar técnica", func() -> void:
		_add_technique(master, {})
		edited.emit()
	)
	_button(header, "Remover mestre", func() -> void: _remove_master(master))
	rows.add_child(technique_list)
	var techniques: Variant = _field(original, "techniques", [])
	if techniques is Array:
		for technique in techniques:
			_add_technique(master, technique if technique is Dictionary else {})
	_masters.append(master)
	_refresh_empty()


func _add_technique(master: Dictionary, original: Dictionary) -> void:
	var fields := HFlowContainer.new()
	fields.add_theme_constant_override("h_separation", 8)
	fields.add_theme_constant_override("v_separation", 6)
	master.list.add_child(fields)
	var kind := OptionButton.new()
	var power := OptionButton.new()
	var condition := OptionButton.new()
	var life := _spin(0, 100, "%", ITEM_WIDTH)
	var price := _spin(0, MAX_PRICE, "moedas", 140)
	var time := _spin(1, MAX_TRAINING_SECONDS, "s", 120)
	kind.custom_minimum_size.x = KIND_WIDTH
	power.custom_minimum_size.x = ITEM_WIDTH
	condition.custom_minimum_size.x = ITEM_WIDTH
	_fill(kind, KINDS, str(_field(original, "kind", "Condition")))
	_fill(power, _powers, str(_field(original, "powerId", "")))
	_fill(condition, CONDITIONS, str(_field(original, "condition", "Always")))
	life.value = _number(_field(original, "lifePercent", 50), 50)
	price.value = _number(_field(original, "price", 0), 0)
	time.value = _number(_field(original, "trainingSeconds", 60), 60)
	_field_control(fields, "Tipo", kind)
	var power_field := _field_control(fields, "Poder", power)
	var condition_field := _field_control(fields, "Condição", condition)
	var life_field := _field_control(fields, "Valor", life)
	_field_control(fields, "Preço", price)
	_field_control(fields, "Tempo de treino", time)
	var technique := {"row": fields, "source": original, "id": str(_field(original, "id", Files.new_guid())),
		"kind": kind, "power": power, "condition": condition, "life": life, "price": price, "time": time,
		"power_field": power_field, "condition_field": condition_field, "life_field": life_field}
	_button(fields, "Remover", func() -> void: _remove_technique(master, technique))
	master.techniques.append(technique)
	_sync_kind(technique)
	kind.item_selected.connect(func(_index: int) -> void:
		_sync_kind(technique)
		edited.emit()
	)
	for option in [power, condition]:
		option.item_selected.connect(func(_index: int) -> void: edited.emit())
	for spin in [life, price, time]:
		spin.value_changed.connect(func(_value: float) -> void: edited.emit())


func _serialize_technique(technique: Dictionary) -> Dictionary:
	var kind := _option_value(technique.kind)
	for spin in [technique.life, technique.price, technique.time]:
		spin.apply()
	var entry: Dictionary = technique.source.duplicate(true)
	for key in ["powerId", "condition", "lifePercent"]:
		entry.erase(_field_key(entry, key))
	match kind:
		"Power":
			var power := _option_value(technique.power)
			if not _powers.has(power):
				return {}
			_set_field(entry, "powerId", power)
		"Condition":
			var condition := _option_value(technique.condition)
			if not CONDITIONS.has(condition):
				return {}
			_set_field(entry, "condition", condition)
		"LifePercent":
			_set_field(entry, "lifePercent", int(technique.life.value))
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
	technique.life_field.visible = kind == "LifePercent"


func _remove_master(master: Dictionary) -> void:
	_masters.erase(master)
	_master_list.remove_child(master.panel)
	master.panel.queue_free()
	_refresh_empty()
	edited.emit()


func _remove_technique(master: Dictionary, technique: Dictionary) -> void:
	master.techniques.erase(technique)
	master.list.remove_child(technique.row)
	technique.row.queue_free()
	edited.emit()


func _refresh_empty() -> void:
	_empty.visible = _masters.is_empty()


func _uses_powers() -> bool:
	for master in _masters:
		for technique in master.techniques:
			if _option_value(technique.kind) == "Power":
				return true
	return false


func _reload_powers() -> void:
	var snapshot := Files.read_array(POWERS_PATH)
	_powers.clear()
	_power_error = snapshot.error
	if not snapshot.ok:
		return
	for entry in snapshot.data:
		var id := str(_field(entry, "id", "")) if entry is Dictionary else ""
		if id.is_empty() or _powers.has(id):
			_power_error = "Catálogo de poderes inválido."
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
