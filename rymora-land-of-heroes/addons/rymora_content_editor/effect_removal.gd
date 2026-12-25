@tool
extends RefCounted

## Removes an effect from the catalog together with everything that refers to it: the effect lists of powers, the
## effect consumable items give, and the strategy rules and master techniques that use it as a Has effect / Lacks effect value. A power that only
## works through its effects (it applies effects, or it is passive) is removed with the last effect it had, together
## with everything that refers to it, because without an effect the game could not load it.

const PowerRemoval = preload("res://addons/rymora_content_editor/power_removal.gd")
const EFFECT_ONLY_BEHAVIORS := ["ApplyEffects", "Passive"]

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CATALOGS := {
	"effects": "res://assets/data/content/effects.json",
	"powers": "res://assets/data/content/powers.json",
	"items": "res://assets/data/content/items.json",
	"creatures": "res://assets/data/content/creatures.json",
	"places": "res://assets/data/world/places.json",
	"regions": "res://assets/data/world/regions.json",
	"terrain": "res://assets/data/world/terrain_tiles.json",
}


## Returns {"error": String, "summary": String}. Nothing is written unless every file can be written: the files
## that refer to the effect are saved first, so a failure never leaves a reference to an effect that is gone.
static func remove(effect_id: String, catalogs: Dictionary = CATALOGS) -> Dictionary:
	var effects := Files.read_array(catalogs.effects)
	if not effects.ok:
		return _failure(effects.error)
	if not effects.data.any(func(entry: Variant) -> bool: return _is(entry, effect_id)):
		return _failure("This effect is no longer in the catalog. Reload it.")
	var counts := {"powers": 0, "items": 0, "rules": 0, "techniques": 0, "removed_powers": 0}
	for power_id in _powers_left_without_effects(_read_powers(catalogs), effect_id):
		var removal := PowerRemoval.remove(power_id, catalogs)
		if not str(removal.error).is_empty():
			return _failure(removal.error)
		counts.removed_powers += 1
	var plans: Array[Dictionary] = []
	for plan in [
		_plan(catalogs.powers, func(powers: Array) -> void: _clean_powers(powers, effect_id, counts)),
		_plan(catalogs.items, func(items: Array) -> void: _clean_items(items, effect_id, counts)),
		_plan(catalogs.creatures, func(creatures: Array) -> void: _clean_creatures(creatures, effect_id, counts)),
		_plan(catalogs.places, func(places: Array) -> void: _clean_places(places, effect_id, counts)),
		_plan(catalogs.regions, func(regions: Array) -> void: _clean_owned_encounters(regions, effect_id, counts)),
		_plan(catalogs.terrain, func(terrain: Array) -> void: _clean_owned_encounters(terrain, effect_id, counts)),
	]:
		if not plan.error.is_empty():
			return _failure(plan.error)
		plans.append(plan)
	for plan in plans:
		if plan.changed:
			var error := Files.save_array(plan.path, plan.entries, plan.source)
			if not error.is_empty():
				return _failure(error)
	var remaining: Array = effects.data.filter(func(entry: Variant) -> bool: return not _is(entry, effect_id))
	var error := Files.save_array(catalogs.effects, remaining, effects.source)
	if not error.is_empty():
		return _failure(error)
	return {"error": "", "summary": _summary(counts)}


static func _read_powers(catalogs: Dictionary) -> Array:
	var powers := Files.read_array(catalogs.powers)
	return powers.data if powers.ok else []


## The powers that only work through effects and have no other effect than this one.
static func _powers_left_without_effects(powers: Array, effect_id: String) -> Array[String]:
	var ids: Array[String] = []
	for power in powers:
		if power is not Dictionary or str(_field(power, "behavior", "")) not in EFFECT_ONLY_BEHAVIORS:
			continue
		var applied: Variant = _field(power, "effects", [])
		if applied is not Array or applied.is_empty():
			continue
		if applied.all(func(entry: Variant) -> bool:
			return entry is Dictionary and str(_field(entry, "effectId", "")).nocasecmp_to(effect_id) == 0):
			ids.append(str(_field(power, "id", "")))
	return ids


static func _failure(message: String) -> Dictionary:
	return {"error": message, "summary": ""}


static func _plan(path: String, clean: Callable) -> Dictionary:
	var catalog := Files.read_array(path)
	if not catalog.ok:
		return {"error": catalog.error}
	var entries: Array = catalog.data.duplicate(true)
	clean.call(entries)
	return {"error": "", "path": path, "source": catalog.source, "entries": entries,
		"changed": JSON.stringify(entries) != JSON.stringify(catalog.data)}


static func _clean_powers(powers: Array, effect_id: String, counts: Dictionary) -> void:
	for power in powers:
		if power is not Dictionary or _field(power, "effects", null) is not Array:
			continue
		var applied: Array = _field(power, "effects", [])
		var before := applied.size()
		applied.assign(applied.filter(func(entry: Variant) -> bool:
			return entry is not Dictionary or str(_field(entry, "effectId", "")).nocasecmp_to(effect_id) != 0))
		if applied.size() < before:
			counts.powers += 1
			if applied.is_empty():
				power.erase(_field_key(power, "effects"))


## A consumable item that gave the effect gives none, so it loses its duration and stops being an elixir too.
static func _clean_items(items: Array, effect_id: String, counts: Dictionary) -> void:
	for item in items:
		if item is Dictionary and str(_field(item, "effect", "")).nocasecmp_to(effect_id) == 0:
			item.erase(_field_key(item, "effect"))
			item.erase(_field_key(item, "effectSeconds"))
			item.erase(_field_key(item, "elixir"))
			counts.items += 1


static func _clean_creatures(creatures: Array, effect_id: String, counts: Dictionary) -> void:
	for creature in creatures:
		if creature is Dictionary:
			_clean_strategy(creature, effect_id, counts)


## Regions, places and terrains each own the encounters they carry.
static func _clean_owned_encounters(owners: Array, effect_id: String, counts: Dictionary) -> void:
	for owner in owners:
		if owner is Dictionary:
			_clean_encounters(Files.owned_encounters(owner), effect_id, counts)


static func _clean_encounters(encounters: Array, effect_id: String, counts: Dictionary) -> void:
	for encounter in encounters:
		if encounter is not Dictionary or _field(encounter, "monsters", null) is not Array:
			continue
		for monster in _field(encounter, "monsters", []):
			if monster is Dictionary:
				_clean_strategy(monster, effect_id, counts)


static func _clean_strategy(owner: Dictionary, effect_id: String, counts: Dictionary) -> void:
	var strategy: Variant = _field(owner, "strategy", null)
	if strategy is not Array:
		return
	var before: int = strategy.size()
	strategy.assign(strategy.filter(func(rule: Variant) -> bool: return not _uses_effect(rule, effect_id)))
	counts.rules += before - strategy.size()
	if strategy.is_empty() and before > 0:
		owner.erase(_field_key(owner, "strategy"))


static func _clean_places(places: Array, effect_id: String, counts: Dictionary) -> void:
	_clean_owned_encounters(places, effect_id, counts)
	for place in places:
		if place is not Dictionary or _field(place, "masters", null) is not Array:
			continue
		for master in _field(place, "masters", []):
			if master is not Dictionary or _field(master, "techniques", null) is not Array:
				continue
			var techniques: Array = _field(master, "techniques", [])
			var before := techniques.size()
			techniques.assign(techniques.filter(func(technique: Variant) -> bool: return not _uses_effect(technique, effect_id)))
			counts.techniques += before - techniques.size()


static func _uses_effect(entry: Variant, effect_id: String) -> bool:
	if entry is not Dictionary:
		return false
	var value: Variant = _field(entry, "value", null)
	return value is Dictionary and str(_field(value, "kind", "")).nocasecmp_to("Effect") == 0 \
		and str(_field(value, "key", "")).nocasecmp_to(effect_id) == 0


static func _summary(counts: Dictionary) -> String:
	var parts: Array[String] = []
	if counts.powers > 0:
		parts.append("%d power %s" % [counts.powers, "link" if counts.powers == 1 else "links"])
	if counts.items > 0:
		parts.append("%d item %s" % [counts.items, "effect" if counts.items == 1 else "effects"])
	if counts.rules > 0:
		parts.append("%d strategy %s" % [counts.rules, "rule" if counts.rules == 1 else "rules"])
	if counts.techniques > 0:
		parts.append("%d master %s" % [counts.techniques, "technique" if counts.techniques == 1 else "techniques"])
	if counts.removed_powers > 0:
		parts.append("%d %s left with no effect" % [counts.removed_powers, "power" if counts.removed_powers == 1 else "powers"])
	return "" if parts.is_empty() else " Also removed: %s." % ", ".join(parts)


static func _is(record: Variant, effect_id: String) -> bool:
	return record is Dictionary and str(_field(record, "id", "")).nocasecmp_to(effect_id) == 0


static func _field_key(record: Dictionary, key: String) -> String:
	for existing in record:
		if str(existing).nocasecmp_to(key) == 0:
			return existing
	return key


static func _field(record: Dictionary, key: String, fallback: Variant) -> Variant:
	return record.get(_field_key(record, key), fallback)
