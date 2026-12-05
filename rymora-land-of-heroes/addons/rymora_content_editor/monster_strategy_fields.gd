@tool
extends VBoxContainer

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const POWERS_PATH := "res://assets/data/content/powers.json"
const CONDITIONS := {"Always": "Sempre", "LifeAtMost": "Vida de até", "LifeAtLeast": "Vida a partir de"}
const HEAL_TARGETS := {"Self": "Próprio monstro", "Allies": "Aliados"}
const ATTACK_TARGETS := {"Enemies": "Inimigos"}

var _powers: Dictionary = {}
var _power_behaviors: Dictionary = {}
var _default_powers: Dictionary = {}
var _power_error := ""
var _rules: Array[Dictionary] = []
var _rule_list := VBoxContainer.new()
var _load_error := ""


func _ready() -> void:
	var heading := HBoxContainer.new()
	add_child(heading)
	var label := Label.new()
	label.text = "Estratégia"
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	heading.add_child(label)
	_button(heading, "Adicionar regra", func() -> void:
		_add_rule({})
		edited.emit()
	)
	add_child(_rule_list)


func load_rules(value: Variant) -> void:
	reload_powers()
	for row in _rules:
		_rule_list.remove_child(row.panel)
		row.panel.queue_free()
	_rules.clear()
	_load_error = ""
	if value == null:
		return
	if value is not Array:
		_load_error = "A estratégia precisa ser uma lista de regras."
		return
	for rule in value:
		_add_rule(rule if rule is Dictionary else {"invalid": true})


func serialize() -> Dictionary:
	if not _load_error.is_empty():
		return {"error": _load_error}
	if not _power_error.is_empty():
		return {"error": _power_error}
	var result: Array = []
	for index in _rules.size():
		var row := _rules[index]
		var power := _option_value(row.power)
		var target := _option_value(row.target)
		var condition := _option_value(row.condition)
		if not _powers.has(power) or not CONDITIONS.has(condition) or not _targets_for(power).has(target):
			return {"error": "Regra %d contém poder, alvo ou condição inválidos." % (index + 1)}
		row.life.apply()
		var rule: Dictionary = row.source.duplicate(true)
		rule.erase("invalid")
		var behavior: String = _power_behaviors[power]
		_set_field(rule, "power", behavior)
		rule.erase(_field_key(rule, "powerId"))
		if power != behavior:
			_set_field(rule, "powerId", power)
		_set_field(rule, "target", target)
		_set_field(rule, "condition", condition)
		_set_field(rule, "lifePercent", int(row.life.value))
		result.append(rule)
	return {"error": "", "rules": result}


func _add_rule(original: Dictionary) -> void:
	var panel := PanelContainer.new()
	var fields := HFlowContainer.new()
	fields.add_theme_constant_override("h_separation", 8)
	fields.add_theme_constant_override("v_separation", 6)
	panel.add_child(fields)
	_rule_list.add_child(panel)
	var power := OptionButton.new()
	var target := OptionButton.new()
	var condition := OptionButton.new()
	var life := SpinBox.new()
	life.max_value = 100
	life.step = 1
	life.suffix = "%"
	life.custom_minimum_size.x = 90
	var saved_power := str(_field(original, "powerId", _field(original, "power", "Heal")))
	if not _powers.has(saved_power):
		saved_power = str(_default_powers.get(saved_power, saved_power))
	var saved_target := str(_field(original, "target", "Self"))
	var saved_condition := str(_field(original, "condition", "LifeAtMost"))
	var saved_life: Variant = _field(original, "lifePercent", 50)
	_fill(power, _powers, saved_power)
	_fill(target, _targets_for(_option_value(power)), _canonical_target(saved_target))
	_fill(condition, CONDITIONS, saved_condition)
	if (saved_life is int or saved_life is float) and saved_life >= 0 and saved_life <= 100 and float(saved_life) == floorf(float(saved_life)):
		life.value = saved_life
	else:
		condition.select(-1)
	if original.has("invalid"):
		power.select(-1)
	var life_field := _field_control(fields, "Vida", life)
	life_field.visible = _option_value(condition) != "Always"
	_field_control(fields, "Poder", power)
	_field_control(fields, "Alvo", target)
	_field_control(fields, "Condição", condition)
	fields.move_child(life_field, fields.get_child_count() - 1)
	var up := _button(fields, "Subir", func() -> void: _move_rule(panel, -1))
	var down := _button(fields, "Descer", func() -> void: _move_rule(panel, 1))
	_button(fields, "Remover", func() -> void: _remove_rule(panel))
	_rules.append({"panel": panel, "source": original, "power": power, "target": target,
		"condition": condition, "life": life, "up": up, "down": down})
	power.item_selected.connect(func(_index: int) -> void:
		_fill(target, _targets_for(_option_value(power)), "Self" if _power_behaviors.get(_option_value(power), "") == "Heal" else "Enemies")
		edited.emit()
	)
	target.item_selected.connect(func(_index: int) -> void: edited.emit())
	condition.item_selected.connect(func(_index: int) -> void:
		life_field.visible = _option_value(condition) != "Always"
		edited.emit()
	)
	life.value_changed.connect(func(_value: float) -> void: edited.emit())
	_refresh_buttons()


func _move_rule(panel: PanelContainer, offset: int) -> void:
	for index in _rules.size():
		if _rules[index].panel != panel:
			continue
		var destination := index + offset
		if destination < 0 or destination >= _rules.size():
			return
		var row := _rules.pop_at(index)
		_rules.insert(destination, row)
		_rule_list.move_child(panel, destination)
		_refresh_buttons()
		edited.emit()
		return


func _remove_rule(panel: PanelContainer) -> void:
	for index in _rules.size():
		if _rules[index].panel == panel:
			_rules.remove_at(index)
			break
	_rule_list.remove_child(panel)
	panel.queue_free()
	_refresh_buttons()
	edited.emit()


func _refresh_buttons() -> void:
	for index in _rules.size():
		_rules[index].up.disabled = index == 0
		_rules[index].down.disabled = index == _rules.size() - 1


func _targets_for(power: String) -> Dictionary:
	var behavior: String = _power_behaviors.get(power, "")
	return HEAL_TARGETS if behavior == "Heal" else ATTACK_TARGETS if behavior == "GoblinPunch" else {}


func reload_powers() -> void:
	var snapshot := Files.read_array(POWERS_PATH)
	_powers.clear()
	_power_behaviors.clear()
	_default_powers.clear()
	_power_error = snapshot.error
	if snapshot.ok:
		for entry in snapshot.data:
			if entry is not Dictionary:
				_power_error = "Catálogo de poderes inválido."
				break
			var id := str(_field(entry, "id", ""))
			var behavior := str(_field(entry, "behavior", ""))
			if id.is_empty() or _powers.has(id) or behavior not in ["Heal", "GoblinPunch"]:
				_power_error = "Catálogo de poderes inválido."
				break
			_powers[id] = str(_field(entry, "name", id))
			_power_behaviors[id] = behavior
			if bool(_field(entry, "isDefault", false)) or not _default_powers.has(behavior):
				_default_powers[behavior] = id
	for row in _rules:
		var selected := _option_value(row.power)
		var selected_target := _option_value(row.target)
		_fill(row.power, _powers, selected)
		_fill(row.target, _targets_for(_option_value(row.power)), selected_target)


static func _canonical_target(target: String) -> String:
	match target.to_lower():
		"lowestlifeally", "highestlifeally": return "Allies"
		"lowestlifeenemy", "highestlifeenemy": return "Enemies"
	return target


static func _fill(option: OptionButton, choices: Dictionary, selected: String) -> void:
	option.clear()
	for value in Files.keys_by_label(choices):
		option.add_item(choices[value])
		var index := option.item_count - 1
		option.set_item_metadata(index, value)
	option.select(-1)
	for index in option.item_count:
		var value: String = str(option.get_item_metadata(index))
		if str(value).nocasecmp_to(selected) == 0:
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
