extends SceneTree

const EffectEditor = preload("res://addons/rymora_content_editor/effect_editor.gd")
const PartFields = preload("res://addons/rymora_content_editor/effect_part_fields.gd")
const PowerEditor = preload("res://addons/rymora_content_editor/power_editor.gd")
var failed := false

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	_check_effects()
	_check_powers()
	quit(1 if failed else 0)

func _check_effects() -> void:
	var editor = EffectEditor.new()
	root.add_child(editor)
	editor._load({"ok": true, "source": "x", "data": [
		{"id": "slow", "name": "Slow", "nature": "Harmful", "tiers": [
			{"minimumDuration": 30, "parts": [{"kind": "PropertyModifier", "property": "AttackSpeed", "value": -10}]},
			{"minimumDuration": 60, "parts": [{"kind": "DamageOverTime", "mode": "PercentOfMaxLife", "amount": 1, "intervalSeconds": 5}, {"kind": "DamageOnAttack", "damage": 3}]}]},
		{"id": "bless", "name": "Bless", "nature": "Beneficial", "tiers": [{"minimumDuration": 20, "parts": []}]}]}, "")
	_check(editor._list.item_count == 1 and editor._categories.selected == "Beneficial", "The first category lists its effects")
	editor._select_category("Harmful")
	_check(editor._tiers.size() == 2 and editor._add_tier.visible, "A two-tier effect displays both tiers")
	var result: Dictionary = editor._tiers[1].serialize()
	_check(result.error.is_empty() and result.tier.parts.size() == 2 and result.tier.parts[0].kind == "DamageOverTime"
		and result.tier.parts[0].intervalSeconds == 5 and result.tier.minimumDuration == 60, "A tier serializes its parts")
	_check(result.tier.parts[0].mode == "PercentOfMaxLife" and result.tier.parts[0].amount == 1, "An over time part keeps its amount type and amount")
	_check(editor._tiers[0].serialize().tier.parts[0].value == -10, "A property modifier keeps its negative value")
	_check_over_time_parts()
	editor._add_tier.pressed.emit()
	_check(editor._tiers.size() == 3 and editor._tiers[2].serialize().tier == editor._tiers[1].serialize().tier, "A new tier copies the previous tier")
	editor._add_tier.pressed.emit()
	_check(editor._tiers.size() == 4 and not editor._add_tier.visible, "An effect has at most four tiers")
	editor._tiers[3]._duration.text = ""
	_check(editor._tiers[3].serialize().error == "Enter a minimum duration greater than zero for every tier.", "A new tier needs a minimum duration")
	editor._save_effect()
	_check(editor._status.text == "Enter a minimum duration greater than zero for every tier.", "Saving reports the invalid tier")
	editor._tiers[3].removed.emit()
	editor._add_tier.pressed.emit()
	_check(editor._tiers[3].serialize().tier == editor._tiers[2].serialize().tier, "A new tier copies the last tier left after a removal")
	editor._display(-1)
	_check(editor._tiers.size() == 1 and not editor._tiers[0]._remove.visible, "A new effect starts with one tier that cannot be removed")
	editor.queue_free()

func _check_over_time_parts() -> void:
	var fields = PartFields.new({"kind": "HealOverTime", "mode": "Fixed", "amount": 250, "intervalSeconds": 3})
	var fixed: Dictionary = fields.serialize()
	_check(fixed.error.is_empty() and fixed.part.kind == "HealOverTime" and fixed.part.mode == "Fixed" and fixed.part.amount == 250,
		"A fixed heal over time is not capped at one hundred")
	var percent: Dictionary = PartFields.new({"kind": "HealOverTime", "mode": "PercentOfMaxLife", "amount": 250, "intervalSeconds": 3}).serialize()
	_check(percent.error == "Check the amount of the parts.", "A percent heal over time is capped at one hundred")
	var untyped: Dictionary = PartFields.new({"kind": "DamageOverTime", "amount": 5, "intervalSeconds": 3}).serialize()
	_check(untyped.error == "Select the amount type of every part.", "An over time part needs its amount type")
	fields.free()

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
	_check(editor._test.visible and editor._resistance_row.visible and editor._value(editor._resistance) == "Military"
		and editor._value(editor._test_skill) == "Wrestling" and editor._value(editor._test_attribute) == "Strength", "A damaging technique shows its test and resistance")
	editor._display(-1)
	editor._select(editor._behavior, "ApplyEffects")
	editor._update_visibility()
	_check(not editor._values.visible and editor._test.visible and not editor._resistance_row.visible, "A beneficial effect power hides the damage values and the resistance")
	editor._save_power()
	_check(editor._status.text == "Enter the power's identifier and name.", "A nameless power is rejected")
	editor.queue_free()

func _check(condition: bool, message: String) -> void:
	if condition: return
	failed = true
	push_error("FAILED: " + message)
