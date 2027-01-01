@tool
extends RefCounted

## Removes an effect from the catalog together with everything that refers to it: the effect lists of powers, the effect
## consumable items give, the innate effects and damage reactions of monsters and races, and the strategy rules and master
## techniques that use it as a Has effect / Lacks effect value. A power that only works through its effects (it applies
## effects, or it is passive) is removed with the last effect it had, together with everything that refers to it, because
## without an effect the game could not load it.

const PowerRemoval = preload("res://addons/rymora_content_editor/power_removal.gd")
const Cleanup = preload("res://addons/rymora_content_editor/reference_cleanup.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EFFECT_ONLY_BEHAVIORS := ["ApplyEffects", "Passive"]


## Returns {"error": String, "summary": String}. The files that refer to the effect are saved first, so a failure never
## leaves a reference to an effect that is gone.
static func remove(effect_id: String, catalogs: Dictionary = Cleanup.CATALOGS) -> Dictionary:
	var effects := Files.read_array(catalogs.effects)
	if not effects.ok:
		return Cleanup.failure(effects.error)
	var remaining: Array = effects.data.filter(func(entry: Variant) -> bool: return entry is not Dictionary or not Cleanup.has_text(entry, "id", effect_id))
	if remaining.size() == effects.data.size():
		return Cleanup.failure("This effect is no longer in the catalog. Reload it.")
	var counts := {"powers": 0, "items": 0, "traits": 0, "rules": 0, "techniques": 0, "removed_powers": 0}
	var error := _remove_powers_left_without_effects(effect_id, counts, catalogs)
	if error.is_empty():
		error = Cleanup.save(_link_plans(effect_id, counts, catalogs))
	if error.is_empty():
		error = Files.save_array(catalogs.effects, remaining, effects.source)
	return Cleanup.failure(error) if not error.is_empty() else {"error": "", "summary": _summary(counts)}


static func _remove_powers_left_without_effects(effect_id: String, counts: Dictionary, catalogs: Dictionary) -> String:
	for id in _powers_left_without_effects(Files.read_array(catalogs.powers).data, effect_id):
		var removal := PowerRemoval.remove(id, catalogs)
		if not removal.error.is_empty():
			return removal.error
		counts.removed_powers += 1
	var exclusive: Array[String] = []
	for owner in Files.read_array(catalogs.creatures).data + Files.read_array(catalogs.races).data:
		if owner is Dictionary:
			exclusive.append_array(_powers_left_without_effects(Cleanup.records(owner, "exclusivePowers"), effect_id))
	counts.removed_powers += exclusive.size()
	return "" if exclusive.is_empty() else PowerRemoval.remove_exclusive(exclusive, catalogs)


## The powers that only work through effects and have no other effect than this one.
static func _powers_left_without_effects(powers: Array, effect_id: String) -> Array[String]:
	var ids: Array[String] = []
	for power in powers:
		if power is not Dictionary or str(Files.field(power, "behavior", "")) not in EFFECT_ONLY_BEHAVIORS:
			continue
		var applied := Cleanup.records(power, "effects")
		if not applied.is_empty() and applied.all(_applies.bind(effect_id)):
			ids.append(str(Files.field(power, "id", "")))
	return ids


static func _link_plans(effect_id: String, counts: Dictionary, catalogs: Dictionary) -> Array[Dictionary]:
	var clean_kind := func(kind: Dictionary) -> void:
		_clean_kind(kind, effect_id, counts)
	var plans: Array[Dictionary] = [
		Cleanup.plan(catalogs.powers, func(power: Dictionary) -> void: _clean_power(power, effect_id, counts)),
		Cleanup.plan(catalogs.items, func(item: Dictionary) -> void: _clean_item(item, effect_id, counts)),
		Cleanup.plan(catalogs.creatures, clean_kind),
		Cleanup.plan(catalogs.races, clean_kind),
	]
	for owner_catalog: String in Cleanup.ENCOUNTER_OWNERS:
		plans.append(Cleanup.plan(catalogs[owner_catalog], func(owner: Dictionary) -> void:
			for monster: Dictionary in Cleanup.encounter_monsters(owner):
				_clean_values(monster, "strategy", effect_id, counts, "rules")
			for master: Dictionary in Cleanup.records(owner, "masters"):
				_clean_values(master, "techniques", effect_id, counts, "techniques", true)
		))
	return plans


## A monster or a race: its innate effects, its damage reactions, its own powers and its strategy.
static func _clean_kind(kind: Dictionary, effect_id: String, counts: Dictionary) -> void:
	counts.traits += Cleanup.filter_list(kind, "innateEffects", func(source: Variant) -> bool: return not _applies(source, effect_id))
	counts.traits += Cleanup.filter_list(kind, "damageReactions", func(reaction: Variant) -> bool:
		return reaction is not Dictionary or not _applies(Files.field(reaction, "effect"), effect_id))
	for power: Dictionary in Cleanup.records(kind, "exclusivePowers"):
		_clean_power(power, effect_id, counts)
	_clean_values(kind, "strategy", effect_id, counts, "rules")


static func _clean_power(power: Dictionary, effect_id: String, counts: Dictionary) -> void:
	if Cleanup.filter_list(power, "effects", func(applied: Variant) -> bool: return not _applies(applied, effect_id)) > 0:
		counts.powers += 1


## A consumable item that gave the effect gives none, so it loses its duration and stops being an elixir too.
static func _clean_item(item: Dictionary, effect_id: String, counts: Dictionary) -> void:
	if Cleanup.has_text(item, "effect", effect_id):
		for key in ["effect", "effectSeconds", "elixir"]:
			Files.erase_field(item, key)
		counts.items += 1
	if Cleanup.has_text(item, "furnitureEffect", effect_id):
		for key in ["furnitureEffect", "furnitureSeconds"]:
			Files.erase_field(item, key)
		counts.items += 1


static func _clean_values(owner: Dictionary, key: String, effect_id: String, counts: Dictionary, counted: String, preserve_empty := false) -> void:
	counts[counted] += Cleanup.filter_list(owner, key, func(entry: Variant) -> bool:
		return entry is not Dictionary or not Cleanup.uses_value(entry, "Effect", effect_id), preserve_empty)


static func _applies(source: Variant, effect_id: String) -> bool:
	return source is Dictionary and Cleanup.has_text(source, "effectId", effect_id)


static func _summary(counts: Dictionary) -> String:
	return Cleanup.summary([
		[counts.powers, "power link", "power links"],
		[counts.items, "item effect", "item effects"],
		[counts.traits, "monster or race trait", "monster or race traits"],
		[counts.rules, "strategy rule", "strategy rules"],
		[counts.techniques, "master technique", "master techniques"],
		[counts.removed_powers, "power left with no effect", "powers left with no effect"],
	])
