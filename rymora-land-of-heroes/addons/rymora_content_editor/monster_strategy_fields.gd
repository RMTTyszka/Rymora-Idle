@tool
extends VBoxContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CombatValues = preload("res://addons/rymora_content_editor/combat_values.gd")
const POWERS_PATH := "res://assets/data/content/powers.json"
const HEAL_TARGETS := {"Self": "Self", "Allies": "Allies"}
const ATTACK_TARGETS := {"Enemies": "Enemies"}
const ANY_TARGETS := {"Self": "Self", "Allies": "Allies", "Enemies": "Enemies"}
const BEHAVIOR_TARGETS := {"Heal": HEAL_TARGETS, "GoblinPunch": ATTACK_TARGETS, "ApplyEffects": ANY_TARGETS, "Meditate": {"Self": "Self"}}

var _powers: Dictionary = {}
var _allowed_powers: Variant = null
var _exclusive_powers: Array = []
var _power_behaviors: Dictionary = {}
var _caster_only_powers: Dictionary = {}
var _default_powers: Dictionary = {}
var _power_error := ""
var _values: Array = []
var _rules: Array[Dictionary] = []
var _rule_list := VBoxContainer.new()
var _load_error := ""
var _title := Label.new()


func _ready() -> void:
	var heading := HBoxContainer.new()
	add_child(heading)
	_title.text = "Strategy"
	_title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	heading.add_child(_title)
	add_child(_rule_list)
	_ensure_blank_rule()


func set_title_visible(shown: bool) -> void:
	_title.visible = shown


func load_rules(value: Variant) -> void:
	reload_catalogs()
	for row in _rules:
		_rule_list.remove_child(row.panel)
		row.panel.queue_free()
	_rules.clear()
	_load_error = ""
	if value is not Array and value != null:
		_load_error = "The strategy must be a list of rules."
		return
	for rule in value if value is Array else []:
		_add_rule(rule if rule is Dictionary else {"invalid": true})
	_ensure_blank_rule()


## Limits the rules to these power ids, the powers the monster has learned. Without a limit every power can be used.
func restrict_powers(ids: Array, exclusive_powers: Array = []) -> void:
	_allowed_powers = ids.map(func(id: Variant) -> String: return str(id).to_lower())
	if _exclusive_powers != exclusive_powers:
		_exclusive_powers = exclusive_powers.duplicate(true)
		reload_catalogs()
		return
	_refill_power_options()


func forget_powers(ids: Array) -> void:
	var removed := ids.map(func(id: String) -> String: return id.to_lower())
	for row in _rules.duplicate():
		if removed.has(_option_value(row.power).to_lower()):
			_remove_rule(row.panel)


func serialize() -> Dictionary:
	if not _load_error.is_empty():
		return {"error": _load_error}
	if not _power_error.is_empty():
		return {"error": _power_error}
	var result: Array = []
	for index in _rules.size():
		var row := _rules[index]
		if _is_blank(row):
			continue
		var power := _option_value(row.power)
		var target := _option_value(row.target)
		var condition := _option_value(row.condition)
		var value := _option_value(row.value)
		var needs_value := not CombatValues.value_kind(condition).is_empty()
		if not _available_powers().has(power) or not CombatValues.CONDITIONS.has(condition) or not _targets_for(power).has(target) \
				or not CombatValues.allows_target(condition, target) or (needs_value and value.is_empty()):
			return {"error": "Rule %d has an invalid power, target, condition or value." % (index + 1)}
		var rule: Dictionary = row.source.duplicate(true)
		rule.erase("invalid")
		var behavior: String = _power_behaviors[power]
		_set_field(rule, "power", behavior)
		rule.erase(_field_key(rule, "powerId"))
		if power != behavior:
			_set_field(rule, "powerId", power)
		_set_field(rule, "target", target)
		_set_field(rule, "condition", condition)
		rule.erase(_field_key(rule, "lifePercent"))
		rule.erase(_field_key(rule, "value"))
		if needs_value:
			var separator := value.find(":")
			_set_field(rule, "value", {"kind": value.substr(0, separator), "key": value.substr(separator + 1)})
		result.append(rule)
	return {"error": "", "rules": result}


func _add_rule(original: Dictionary, blank := false) -> void:
	var panel := PanelContainer.new()
	var fields := HFlowContainer.new()
	fields.add_theme_constant_override("h_separation", 8)
	fields.add_theme_constant_override("v_separation", 6)
	panel.add_child(fields)
	_rule_list.add_child(panel)
	var power := SearchablePicker.option()
	var target := OptionButton.new()
	var condition := SearchablePicker.option()
	var value := SearchablePicker.option()
	value.custom_minimum_size.x = 174
	var saved_power := "" if blank else str(_field(original, "powerId", _field(original, "power", "Heal")))
	if not saved_power.is_empty() and not _powers.has(saved_power):
		saved_power = str(_default_powers.get(saved_power, saved_power))
	var saved_target := str(_field(original, "target", "Self"))
	var saved_condition := str(_field(original, "condition", "LifeAtMost"))
	_fill(power, _available_powers(), saved_power)
	_fill(target, _targets_for(_option_value(power)), _canonical_target(saved_target))
	_fill_conditions(condition, _option_value(target), saved_condition)
	_fill_values(value, _option_value(condition), _saved_value_id(original))
	if original.has("invalid"):
		power.select(-1)
	_field_control(fields, "Power", power)
	var target_field := _field_control(fields, "Target", target)
	var condition_field := _field_control(fields, "Condition", condition)
	var value_field := _field_control(fields, "Value", value)
	value_field.visible = not CombatValues.value_kind(_option_value(condition)).is_empty()
	var up := _button(fields, "Move up", func() -> void: _move_rule(panel, -1))
	var down := _button(fields, "Move down", func() -> void: _move_rule(panel, 1))
	var remove := _button(fields, "Remove", func() -> void: _remove_rule(panel))
	var row := {"panel": panel, "source": original, "power": power, "target": target,
		"condition": condition, "value": value, "up": up, "down": down, "remove": remove,
		"target_field": target_field, "condition_field": condition_field, "value_field": value_field}
	_rules.append(row)
	power.item_selected.connect(func(_index: int) -> void:
		_fill(target, _targets_for(_option_value(power)), _default_target(_option_value(power)))
		_refresh_conditions(condition, value, value_field, _option_value(target))
		_ensure_blank_rule()
		edited.emit()
	)
	target.item_selected.connect(func(_index: int) -> void:
		_refresh_conditions(condition, value, value_field, _option_value(target))
		edited.emit()
	)
	condition.item_selected.connect(func(_index: int) -> void:
		_refresh_values(condition, value, value_field)
		edited.emit()
	)
	value.item_selected.connect(func(_index: int) -> void: edited.emit())
	_refresh_buttons()


## A new rule without a power is the empty one at the end of the list.
func _is_blank(row: Dictionary) -> bool:
	return row.source.is_empty() and row.power.selected < 0


## Keeps one empty rule at the end of the strategy, ready to be used.
func _ensure_blank_rule() -> void:
	if _rules.is_empty() or not _is_blank(_rules.back()):
		_add_rule({}, true)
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
	_ensure_blank_rule()
	edited.emit()


func _refresh_buttons() -> void:
	for index in _rules.size():
		var row := _rules[index]
		var blank := _is_blank(row)
		row.up.disabled = index == 0
		row.down.disabled = index >= _rules.size() - 2
		for control in [row.up, row.down, row.remove, row.target_field, row.condition_field]:
			control.visible = not blank
		row.value_field.visible = not blank and not CombatValues.value_kind(_option_value(row.condition)).is_empty()


func _available_powers() -> Dictionary:
	if _allowed_powers == null:
		return _powers
	var available := {}
	for id in _powers:
		if _allowed_powers.has(str(id).to_lower()):
			available[id] = _powers[id]
	return available


func _refill_power_options() -> void:
	for row in _rules:
		var selected := _option_value(row.power)
		var selected_target := _option_value(row.target)
		_fill(row.power, _available_powers(), selected)
		_fill(row.target, _targets_for(_option_value(row.power)), selected_target)


func _targets_for(power: String) -> Dictionary:
	var targets: Dictionary = BEHAVIOR_TARGETS.get(_power_behaviors.get(power, ""), {})
	if not _caster_only_powers.has(power):
		return targets
	var caster := {}
	if targets.has("Self"): caster["Self"] = targets["Self"]
	return caster


func _default_target(power: String) -> String:
	return "Enemies" if _targets_for(power).has("Enemies") else "Self"


func _refresh_conditions(condition: OptionButton, value: OptionButton, value_field: Control, target: String) -> void:
	_fill_conditions(condition, target, _option_value(condition))
	_select_first_if_empty(condition)
	_refresh_values(condition, value, value_field)


func _refresh_values(condition: OptionButton, value: OptionButton, value_field: Control) -> void:
	_fill_values(value, _option_value(condition), _option_value(value))
	_select_first_if_empty(value)
	value_field.visible = not CombatValues.value_kind(_option_value(condition)).is_empty()


static func _select_first_if_empty(option: OptionButton) -> void:
	if option.selected < 0 and option.item_count > 0:
		option.select(0)


func _fill_conditions(option: OptionButton, target: String, selected: String) -> void:
	var choices := {}
	for condition in CombatValues.CONDITIONS:
		if CombatValues.allows_target(condition, target):
			choices[condition] = CombatValues.CONDITIONS[condition]
	_fill(option, choices, selected)


func _fill_values(option: OptionButton, condition: String, selected: String) -> void:
	_fill(option, CombatValues.choices(_values, CombatValues.value_kind(condition)), selected)


static func _saved_value_id(rule: Dictionary) -> String:
	var value: Variant = _field(rule, "value", null)
	if value is Dictionary:
		return CombatValues.value_id(str(_field(value, "kind", "")), str(_field(value, "key", "")))
	var life: Variant = _field(rule, "lifePercent", 50)
	if (life is int or life is float) and float(life) == floorf(float(life)):
		return CombatValues.value_id("LifePercent", str(int(life)))
	return ""


func reload_catalogs() -> void:
	var snapshot := Files.read_array(POWERS_PATH)
	_powers.clear()
	_power_behaviors.clear()
	_caster_only_powers.clear()
	_default_powers.clear()
	_power_error = snapshot.error
	var catalog := CombatValues.load_values()
	_values = catalog.values
	if not catalog.error.is_empty() and _power_error.is_empty():
		_power_error = catalog.error
	if snapshot.ok:
		for entry in snapshot.data + _exclusive_powers:
			if entry is not Dictionary:
				_power_error = "Invalid power catalog."
				break
			var id := str(_field(entry, "id", ""))
			var behavior := str(_field(entry, "behavior", ""))
			if behavior in [CombatValues.PASSIVE_BEHAVIOR, CombatValues.USE_ITEM_BEHAVIOR] and not id.is_empty():
				continue
			if id.is_empty() or _powers.has(id) or not BEHAVIOR_TARGETS.has(behavior):
				_power_error = "Invalid power catalog."
				break
			_powers[id] = str(_field(entry, "name", id))
			_power_behaviors[id] = behavior
			if str(_field(entry, "target", "Free")).nocasecmp_to("Caster") == 0:
				_caster_only_powers[id] = true
			if entry in snapshot.data and (bool(_field(entry, "isDefault", false)) or not _default_powers.has(behavior)):
				_default_powers[behavior] = id
	_refill_power_options()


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
