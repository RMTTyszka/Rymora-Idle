@tool
extends HFlowContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

## One part of an effect: its kind and the values that kind needs.

signal edited
signal removed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const StatBonusFields = preload("res://addons/rymora_content_editor/stat_bonus_fields.gd")
const DamageTypes = preload("res://addons/rymora_content_editor/damage_types.gd")
const KINDS := {"PropertyModifier": "Property modifier", "AttributeModifier": "Attribute modifier", "DamageOnAttack": "Damage on attack", "DamageOverTime": "Damage over time", "HealOverTime": "Heal over time", "Restriction": "Restriction"}
const OVER_TIME_MODES := {"PercentOfMaxLife": "Percent of maximum life", "Fixed": "Fixed value"}
## What a part chooses: the key it is stored under, its label and what the part is called in the error. Each kind lists its own options.
const CHOICES := {
	"PropertyModifier": ["property", "Property", "modifier"],
	"AttributeModifier": ["attribute", "Attribute", "modifier"],
	"DamageOnAttack": ["damageType", "Damage type", "part"],
	"DamageOverTime": ["damageType", "Damage type", "part"],
}
## The numbers of each kind, in display order: key, label and the rule the number follows.
const NUMBERS := {
	"PropertyModifier": [["value", "Value", "any"]],
	"AttributeModifier": [["value", "Value", "any"]],
	"DamageOnAttack": [["damage", "Damage", "positive"]],
	"DamageOverTime": [["amount", "Amount", "amount"], ["intervalSeconds", "Every (seconds)", "positive"]],
	"HealOverTime": [["amount", "Amount", "amount"], ["intervalSeconds", "Every (seconds)", "positive"]],
	"Restriction": [],
}
## The checkboxes of each kind: key and label. A box is checked when the creature can still do that, so a new part takes nothing away until one is unchecked.
const FLAGS := {
	"Restriction": [["canAttack", "Can attack"], ["canCastSpells", "Can cast spells"], ["canUseTechniques", "Can use techniques"], ["canHealOverTime", "Can heal over time"], ["canBeDirectHealed", "Can be directly healed"]],
}
const FLOAT_MAX := 3.4028234663852886e38

var _source: Dictionary
var _kind := OptionButton.new()
var _details := HFlowContainer.new()
var _choice: OptionButton
var _mode: OptionButton
var _inputs: Dictionary = {}
var _flags: Dictionary = {}
var _remove := Button.new()


func _init(original: Dictionary) -> void:
	_source = original
	add_theme_constant_override("h_separation", 8)
	_kind.item_selected.connect(func(_index: int) -> void:
		_build_details({})
		edited.emit()
	)
	_fill(_kind, KINDS, str(_read(original, "kind", "")))
	if original.has("invalid"):
		_kind.select(-1)
	add_child(_kind)
	_details.add_theme_constant_override("h_separation", 8)
	_details.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(_details)
	_build_details(original)
	_remove.text = "Remove"
	_remove.pressed.connect(func() -> void: removed.emit())
	add_child(_remove)
	refresh_remove()


## Whether no kind is chosen yet: the empty part at the end of the effect.
func is_blank() -> bool:
	return _source.is_empty() and _selected(_kind).is_empty()


## The empty part has nothing to remove.
func refresh_remove() -> void:
	_remove.visible = not is_blank()


## Returns {"error": "", "part": Dictionary} with the kind first, or {"error": message}.
func serialize() -> Dictionary:
	var kind := _selected(_kind)
	if kind.is_empty():
		return {"error": "Select the kind of every part."}
	var part := {"kind": kind}
	for key in _source:
		if str(key).nocasecmp_to("kind") != 0 and not _is_field(kind, str(key)):
			part[key] = _source[key]
	if CHOICES.has(kind):
		var choice: Array = CHOICES[kind]
		if _selected(_choice).is_empty():
			return {"error": "Select the %s of every %s." % [choice[1].to_lower(), choice[2]]}
		part[choice[0]] = _selected(_choice)
	if _is_over_time(kind):
		if _selected(_mode).is_empty():
			return {"error": "Select the amount type of every part."}
		part["mode"] = _selected(_mode)
	for field in NUMBERS[kind]:
		var number := _number(_inputs[field[0]].text)
		if not _accepts(number, _rule(field[2])):
			return {"error": "Check the %s of the parts." % field[1].to_lower()}
		part[field[0]] = number
	for flag in FLAGS.get(kind, []):
		part[flag[0]] = _flags[flag[0]].button_pressed
	return {"error": "", "part": part}


func _build_details(original: Dictionary) -> void:
	for child in _details.get_children():
		_details.remove_child(child)
		child.queue_free()
	_inputs.clear()
	_flags.clear()
	_choice = null
	_mode = null
	var kind := _selected(_kind)
	if kind.is_empty():
		return
	if CHOICES.has(kind):
		var choice: Array = CHOICES[kind]
		_choice = SearchablePicker.option()
		_fill(_choice, _choice_options(kind), str(_read(original, choice[0], "")))
		_choice.item_selected.connect(func(_index: int) -> void: edited.emit())
		_add_labelled(choice[1], _choice)
	if _is_over_time(kind):
		_mode = OptionButton.new()
		_fill(_mode, OVER_TIME_MODES, str(_read(original, "mode", "")))
		_mode.item_selected.connect(func(_index: int) -> void: edited.emit())
		_add_labelled("Amount type", _mode)
	for field in NUMBERS[kind]:
		var input := LineEdit.new()
		input.custom_minimum_size.x = 90
		var stored: Variant = _read(original, field[0], null)
		input.text = str(stored) if stored != null else ""
		input.text_changed.connect(func(_text: String) -> void: edited.emit())
		_add_labelled(field[1], input)
		_inputs[field[0]] = input
	for flag in FLAGS.get(kind, []):
		var box := CheckBox.new()
		box.text = flag[1]
		box.button_pressed = bool(_read(original, flag[0], true))
		box.toggled.connect(func(_pressed: bool) -> void: edited.emit())
		_details.add_child(box)
		_flags[flag[0]] = box


func _add_labelled(title: String, control: Control) -> void:
	var label := Label.new()
	label.text = title
	_details.add_child(label)
	_details.add_child(control)


func _is_field(kind: String, key: String) -> bool:
	return CHOICES.values().any(func(choice: Array) -> bool: return choice[0].nocasecmp_to(key) == 0) or FLAGS.get(kind, []).any(func(flag: Array) -> bool: return flag[0].nocasecmp_to(key) == 0) or (_is_over_time(kind) and key.nocasecmp_to("mode") == 0) or NUMBERS[kind].any(func(field: Array) -> bool: return field[0].nocasecmp_to(key) == 0)


static func _is_over_time(kind: String) -> bool:
	return kind == "DamageOverTime" or kind == "HealOverTime"


## The "amount" rule of an over time part follows its amount type: a percent is capped at 100, a fixed value is not.
func _rule(rule: String) -> String:
	if rule != "amount":
		return rule
	return "percent" if _selected(_mode) == "PercentOfMaxLife" else "positive"


static func _accepts(number: float, rule: String) -> bool:
	if not is_finite(number) or absf(number) > FLOAT_MAX:
		return false
	match rule:
		"positive": return number > 0
		"percent": return number > 0 and number <= 100
	return true


static func _choice_options(kind: String) -> Dictionary:
	if kind == "AttributeModifier":
		return StatBonusFields.ATTRIBUTES
	if kind == "DamageOnAttack" or kind == "DamageOverTime":
		return DamageTypes.ALL
	return StatBonusFields.bonus_properties()


static func _number(value: String) -> float:
	var input := value.strip_edges().replace(",", ".")
	return input.to_float() if input.is_valid_float() else NAN


static func _selected(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option != null and option.selected >= 0 else ""


static func _fill(option: OptionButton, options: Dictionary, selected: String) -> void:
	option.clear()
	for key in Files.keys_by_label(options):
		option.add_item(options[key])
		option.set_item_metadata(option.item_count - 1, key)
	option.select(-1)
	for index in option.item_count:
		if str(option.get_item_metadata(index)).nocasecmp_to(selected) == 0:
			option.select(index)
			return


static func _read(record: Dictionary, key: String, fallback: Variant) -> Variant:
	for existing in record:
		if str(existing).nocasecmp_to(key) == 0:
			return record[existing]
	return fallback
