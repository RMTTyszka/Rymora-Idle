@tool
extends HFlowContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

## One part of an effect: its kind and the values that kind needs.

signal edited
signal removed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const Options = preload("res://addons/rymora_content_editor/option_choices.gd")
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
## The checkboxes of each kind: key and label. A box is unchecked by default and checking it takes that away from the bearer.
const FLAGS := {
	"Restriction": [["cannotAttack", "Can't attack"], ["cannotCastSpells", "Can't cast spells"], ["cannotUseTechniques", "Can't use techniques"], ["cannotHealOverTime", "Can't heal over time"], ["cannotBeDirectHealed", "Can't be directly healed"]],
}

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
	Options.fill(_kind, KINDS, str(Files.field(original, "kind", "")))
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
	return _source.is_empty() and Options.value(_kind).is_empty()


## The empty part has nothing to remove.
func refresh_remove() -> void:
	_remove.visible = not is_blank()


## Returns {"error": "", "part": Dictionary} with the kind first, or {"error": message}.
func serialize() -> Dictionary:
	var kind := Options.value(_kind)
	if kind.is_empty():
		return {"error": "Select the kind of every part."}
	var part := {"kind": kind}
	for key in _source:
		if str(key).nocasecmp_to("kind") != 0 and not _is_field(kind, str(key)):
			part[key] = _source[key]
	if CHOICES.has(kind):
		var choice: Array = CHOICES[kind]
		if Options.value(_choice).is_empty():
			return {"error": "Select the %s of every %s." % [choice[1].to_lower(), choice[2]]}
		part[choice[0]] = Options.value(_choice)
	if _is_over_time(kind):
		if Options.value(_mode).is_empty():
			return {"error": "Select the amount type of every part."}
		part["mode"] = Options.value(_mode)
	for field in NUMBERS[kind]:
		var number := Files.number(_inputs[field[0]].text)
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
	var kind := Options.value(_kind)
	if kind.is_empty():
		return
	if CHOICES.has(kind):
		var choice: Array = CHOICES[kind]
		_choice = SearchablePicker.option()
		Options.fill(_choice, _choice_options(kind), str(Files.field(original, choice[0], "")))
		_choice.item_selected.connect(func(_index: int) -> void: edited.emit())
		_add_labelled(choice[1], _choice)
	if _is_over_time(kind):
		_mode = OptionButton.new()
		Options.fill(_mode, OVER_TIME_MODES, str(Files.field(original, "mode", "")))
		_mode.item_selected.connect(func(_index: int) -> void: edited.emit())
		_add_labelled("Amount type", _mode)
	for field in NUMBERS[kind]:
		var input := LineEdit.new()
		input.custom_minimum_size.x = 90
		input.text = Files.number_text(Files.field(original, field[0]))
		input.text_changed.connect(func(_text: String) -> void: edited.emit())
		_add_labelled(field[1], input)
		_inputs[field[0]] = input
	for flag in FLAGS.get(kind, []):
		var box := CheckBox.new()
		box.text = flag[1]
		box.button_pressed = bool(Files.field(original, flag[0], false))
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
	return "percent" if Options.value(_mode) == "PercentOfMaxLife" else "positive"


static func _accepts(number: float, rule: String) -> bool:
	if is_nan(number):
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
