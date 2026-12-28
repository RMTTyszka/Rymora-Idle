extends SceneTree

const Options = preload("res://addons/rymora_content_editor/option_choices.gd")
const Sandbox = preload("res://tools/check_sandbox.gd")

const EffectEditor = preload("res://addons/rymora_content_editor/effect_editor.gd")
const PartFields = preload("res://addons/rymora_content_editor/effect_part_fields.gd")
const PowerEditor = preload("res://addons/rymora_content_editor/power_editor.gd")
var failed := false

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	Sandbox.enter()
	_check_effects()
	_check_powers()
	Sandbox.leave()
	quit(1 if failed else 0)

func _check_effects() -> void:
	var editor = EffectEditor.new()
	root.add_child(editor)
	editor._load({"ok": true, "source": "x", "data": [
		{"id": "slow", "name": "Slow", "nature": "Harmful", "minimumDuration": 60, "parts": [
			{"kind": "DamageOverTime", "mode": "PercentOfMaxLife", "amount": 1, "intervalSeconds": 5, "damageType": "Fire"}, {"kind": "DamageOnAttack", "damage": 3, "damageType": "Poison"},
			{"kind": "PropertyModifier", "property": "AttackSpeed", "value": -10}]},
		{"id": "bless", "name": "Bless", "nature": "Beneficial", "minimumDuration": 20, "parts": []}]}, "")
	_check(editor._list.item_count == 2 and editor._list.get_item_text(0) == "Bless", "The catalog lists every effect, whatever its old nature")
	editor._display(0)
	var result: Dictionary = editor._content.serialize()
	_check(result.error.is_empty() and result.content.parts.size() == 3 and result.content.parts[0].kind == "DamageOverTime"
		and result.content.parts[0].intervalSeconds == 5 and result.content.minimumDuration == 60, "An effect serializes its duration and parts")
	_check(result.content.parts[0].mode == "PercentOfMaxLife" and result.content.parts[0].amount == 1, "An over time part keeps its amount type and amount")
	_check(result.content.parts[2].value == -10, "A property modifier keeps its negative value")
	_check_over_time_parts()
	_check_modifier_parts()
	editor._content._duration.text = ""
	_check(editor._content.serialize().error == "Enter a minimum duration greater than zero.", "An effect needs a minimum duration")
	editor._save_effect()
	_check(editor._status.text == "Enter a minimum duration greater than zero.", "Saving reports the invalid duration")
	editor._display(-1)
	_check(editor._content._rows.size() == 1 and editor._content._rows[0].is_blank() and editor._content._duration.text.is_empty(), "A new effect starts empty")
	editor.queue_free()

func _check_over_time_parts() -> void:
	var fields = PartFields.new({"kind": "HealOverTime", "mode": "Fixed", "amount": 250, "intervalSeconds": 3})
	var fixed: Dictionary = fields.serialize()
	_check(fixed.error.is_empty() and fixed.part.kind == "HealOverTime" and fixed.part.mode == "Fixed" and fixed.part.amount == 250,
		"A fixed heal over time is not capped at one hundred")
	var percent: Dictionary = PartFields.new({"kind": "HealOverTime", "mode": "PercentOfMaxLife", "amount": 250, "intervalSeconds": 3}).serialize()
	_check(percent.error == "Check the amount of the parts.", "A percent heal over time is capped at one hundred")
	var untyped: Dictionary = PartFields.new({"kind": "DamageOverTime", "amount": 5, "intervalSeconds": 3, "damageType": "Fire"}).serialize()
	_check(untyped.error == "Select the amount type of every part.", "An over time part needs its amount type")
	fields.free()

func _check_modifier_parts() -> void:
	var attribute = PartFields.new({"kind": "AttributeModifier", "attribute": "Wisdom", "value": -3})
	var kept: Dictionary = attribute.serialize()
	_check(kept.error.is_empty() and kept.part == {"kind": "AttributeModifier", "attribute": "Wisdom", "value": -3.0},
		"An attribute modifier keeps its attribute and its negative value")
	_check(attribute._choice.item_count == 6 and attribute._choice.get_item_text(0) == "Agility", "Every attribute can be modified")
	var unselected: Dictionary = PartFields.new({"kind": "AttributeModifier", "value": 2}).serialize()
	_check(unselected.error == "Select the attribute of every modifier.", "An attribute modifier needs its attribute")
	var property = PartFields.new({"kind": "PropertyModifier", "property": "Hit", "value": 2})
	_check(property._choice.item_count == 18 and property.serialize().error.is_empty(), "A property modifier offers the properties with a function")
	property._kind.select(property._kind.item_count - 1)
	for index in property._kind.item_count:
		if property._kind.get_item_metadata(index) == "AttributeModifier":
			property._kind.select(index)
			property._kind.item_selected.emit(index)
	_check(property.serialize().error == "Select the attribute of every modifier.", "Switching to an attribute modifier asks for the attribute")
	var restriction = PartFields.new({"kind": "Restriction", "cannotUseTechniques": true})
	var kept_restriction: Dictionary = restriction.serialize()
	_check(kept_restriction.error.is_empty() and kept_restriction.part == {"kind": "Restriction", "cannotAttack": false, "cannotCastSpells": false, "cannotUseTechniques": true, "cannotHealOverTime": false, "cannotBeDirectHealed": false},
		"A restriction keeps its checkboxes, and a box missing from the file is unchecked")
	_check(restriction._flags.size() == 5 and restriction._inputs.is_empty() and restriction._choice == null, "A restriction offers five checkboxes and no number")
	restriction.free()
	attribute.free()
	property.free()


func _check_powers() -> void:
	var editor = PowerEditor.new()
	root.add_child(editor)
	editor._load({"ok": true, "source": "x", "data": [
		{"id": "heal", "name": "Heal", "category": "Spell", "behavior": "Heal", "castingTime": 6, "minimum": 5, "maximum": 15, "terms": []},
		{"id": "punch", "name": "Punch", "category": "Technique", "behavior": "GoblinPunch", "castingTime": 6, "minimum": 1, "maximum": 2,
			"terms": [], "testSkill": "Wrestling", "testAttribute": "Strength", "resistance": "Military"}]}, "")
	editor._select_category("Spell")
	_check(editor._values.visible and not editor._test.visible, "A plain heal has no test")
	editor._select_category("Technique")
	_check(editor._test.visible and editor._resistance_row.visible and Options.value(editor._resistance) == "Military"
		and Options.value(editor._test_skill) == "Wrestling" and Options.value(editor._test_attribute) == "Strength", "A damaging technique shows its test and resistance")
	editor._display(-1)
	Options.select(editor._behavior, "ApplyEffects")
	editor._update_visibility()
	_check(not editor._values.visible and editor._test.visible and editor._resistance_row.visible and Options.value(editor._resistance).is_empty(),
		"A power that only applies effects hides the damage values and has no resistance until one is chosen")
	_check(editor._target_row.visible, "A power that applies effects can be aimed")
	editor._display(-1)
	Options.select(editor._behavior, "ApplyEffects")
	editor._effect_options.assign([{"id": "haste", "name": "Haste"}])
	editor._add_effect({"effectId": "haste"})
	editor._update_visibility()
	_check(editor._resistance_row.visible and Options.value(editor._resistance) == "" and editor._resistance.get_item_text(0) == "None",
		"A power with an effect offers no resistance by default")
	var resistances := []
	for index in editor._resistance.item_count: resistances.append(editor._resistance.get_item_text(index))
	_check(resistances == ["None", "Awareness", "Military training", "Reflexes", "Resist spells", "Vigor"], "Resist spells is one of the resistances")
	Options.select(editor._target, "Caster")
	editor._id.text = "boon"
	editor._name.text = "Boon"
	Options.select(editor._test_skill, "Healing")
	Options.select(editor._test_attribute, "Wisdom")
	var saved: Dictionary = editor._build_record()
	_check(saved.error.is_empty() and saved.record.target == "Caster" and not saved.record.has("resistance"),
		"A caster-only power without resistance saves its target and no resistance")
	Options.select(editor._target, "Free")
	Options.select(editor._resistance, "ResistSpells")
	saved = editor._build_record()
	_check(saved.error.is_empty() and not saved.record.has("target") and saved.record.resistance == "ResistSpells",
		"A free power saves no target and keeps its chosen resistance")
	Options.select(editor._behavior, "GoblinPunch")
	editor._update_visibility()
	Options.select(editor._resistance, "")
	_check(editor._build_record().error == "Select the resistance." and not editor._target_row.visible,
		"A damage power needs a resistance and cannot be caster-only")
	editor._display(-1)
	editor._save_power()
	_check(editor._status.text == "Enter the power's identifier and name.", "A nameless power is rejected")
	editor.queue_free()

func _check(condition: bool, message: String) -> void:
	if condition: return
	failed = true
	push_error("FAILED: " + message)
