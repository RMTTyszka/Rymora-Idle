@tool
extends RefCounted

## Removes a power from the catalog together with everything that refers to it: master techniques, monster
## learned powers and strategy rules, and encounter strategy overrides. A strategy value can reference the power too.

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const OWNER_CATALOGS := ["places", "regions", "terrain"]
const CATALOGS := {
	"powers": "res://assets/data/content/powers.json",
	"creatures": "res://assets/data/content/creatures.json",
	"places": "res://assets/data/world/places.json",
	"regions": "res://assets/data/world/regions.json",
	"terrain": "res://assets/data/world/terrain_tiles.json",
}


## Returns {"error": String, "summary": String}. Nothing is written unless every file can be written: the files
## that refer to the power are saved first, so a failure never leaves a reference to a power that is gone.
static func remove(power_id: String, catalogs: Dictionary = CATALOGS) -> Dictionary:
	var powers := Files.read_array(catalogs.powers)
	if not powers.ok:
		return _failure(powers.error)
	var power := _find(powers.data, power_id)
	if power.is_empty():
		return _failure("This power is no longer in the catalog. Reload it.")
	var legacy_behavior := str(_field(power, "behavior", "")) if bool(_field(power, "isDefault", false)) else ""
	var plans: Array[Dictionary] = []
	var counts := {"techniques": 0, "powers": 0, "rules": 0, "stones": 0}
	for plan in [
		_plan(catalogs.places, func(places: Array) -> void: _clean_places(places, power_id, legacy_behavior, counts)),
		_plan(catalogs.creatures, func(creatures: Array) -> void: _clean_creatures(creatures, power_id, legacy_behavior, counts)),
		_plan(catalogs.regions, func(regions: Array) -> void: _clean_owned_encounters(regions, power_id, legacy_behavior, counts)),
		_plan(catalogs.terrain, func(terrain: Array) -> void: _clean_owned_encounters(terrain, power_id, legacy_behavior, counts)),
	]:
		if not plan.error.is_empty():
			return _failure(plan.error)
		plans.append(plan)
	for plan in plans:
		if plan.changed:
			var error := Files.save_array(plan.path, plan.entries, plan.source)
			if not error.is_empty():
				return _failure(error)
	var remaining: Array = powers.data.filter(func(entry: Variant) -> bool: return not _is(entry, power_id))
	var error := Files.save_array(catalogs.powers, remaining, powers.source)
	if not error.is_empty():
		return _failure(error)
	return {"error": "", "summary": _summary(counts)}


## Removes scoped references while their definitions are still available on disk.
static func remove_scope_links(ids: Array, monster_id: String, catalogs: Dictionary = CATALOGS) -> String:
	if ids.is_empty():
		return ""
	var plans: Array[Dictionary] = []
	var counts := {"powers": 0, "rules": 0, "stones": 0}
	if monster_id.is_empty():
		plans.append(_plan(catalogs.creatures, func(creatures: Array) -> void:
			for id: String in ids:
				_clean_creatures(creatures, id, "", counts)
		))
	for owner_catalog: String in OWNER_CATALOGS:
		plans.append(_plan(catalogs[owner_catalog], func(owners: Array) -> void:
			for id: String in ids:
				_clean_owned_encounters(owners, id, "", counts, monster_id, true)
		))
	for plan in plans:
		if not plan.error.is_empty():
			return plan.error
	for plan in plans:
		if plan.changed:
			var error := Files.save_array(plan.path, plan.entries, plan.source)
			if not error.is_empty():
				return error
	return ""


static func validate_scoped_targets(powers: Dictionary, edited_monster_id: String, catalogs: Dictionary = CATALOGS) -> String:
	if powers.is_empty():
		return ""
	var creatures := Files.read_array(catalogs.creatures)
	if not creatures.ok:
		return creatures.error
	for monster in creatures.data:
		if monster is not Dictionary or _is(monster, edited_monster_id):
			continue
		var power := _non_self_power(monster, powers)
		if not power.is_empty():
			return "Change the target of %s to Self in the strategy of %s before saving." % [power, _field(monster, "name", "the monster")]
	for owner_catalog: String in OWNER_CATALOGS:
		var owners := Files.read_array(catalogs[owner_catalog])
		if not owners.ok:
			return owners.error
		for owner in owners.data:
			var error := _scoped_target_error(owner, powers)
			if not error.is_empty():
				return error
	return ""


static func _scoped_target_error(owner: Variant, powers: Dictionary) -> String:
	if owner is not Dictionary or _field(owner, "encounters", null) is not Array:
		return ""
	for encounter in _field(owner, "encounters", []):
		if encounter is not Dictionary or _field(encounter, "monsters", null) is not Array:
			continue
		for monster in _field(encounter, "monsters", []):
			if monster is not Dictionary:
				continue
			var power := _non_self_power(monster, powers)
			if not power.is_empty():
				return "Change the target of %s to Self in the encounter override for %s before saving." % [power, _field(encounter, "name", "the encounter")]
	return ""


static func _non_self_power(monster: Dictionary, powers: Dictionary) -> String:
	var rules: Variant = _field(monster, "strategy", [])
	if rules is Array:
		for rule in rules:
			if rule is Dictionary and str(_field(rule, "target", "Self")).nocasecmp_to("Self") != 0:
				var id := str(_field(rule, "powerId", "")).to_lower()
				if powers.has(id):
					return powers[id]
	return ""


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


static func _clean_places(places: Array, power_id: String, legacy_behavior: String, counts: Dictionary) -> void:
	_clean_owned_encounters(places, power_id, legacy_behavior, counts)
	for place in places:
		if place is not Dictionary or _field(place, "masters", null) is not Array:
			continue
		for master in _field(place, "masters", []):
			if master is not Dictionary or _field(master, "techniques", null) is not Array:
				continue
			var techniques: Array = _field(master, "techniques", [])
			var before := techniques.size()
			techniques.assign(techniques.filter(func(technique: Variant) -> bool:
				return technique is not Dictionary or (str(_field(technique, "powerId", "")).nocasecmp_to(power_id) != 0
					and not _uses_power_value(technique, power_id))))
			counts.techniques += before - techniques.size()


static func _clean_creatures(creatures: Array, power_id: String, legacy_behavior: String, counts: Dictionary) -> void:
	for creature in creatures:
		if creature is not Dictionary:
			continue
		var learned: Variant = _field(creature, "powerIds", null)
		if learned is Array:
			var before: int = learned.size()
			learned.assign(learned.filter(func(id: Variant) -> bool: return str(id).nocasecmp_to(power_id) != 0))
			counts.powers += before - learned.size()
			if learned.is_empty():
				creature.erase(_field_key(creature, "powerIds"))
		var stone: Variant = _field(creature, "animaStone", null)
		if stone is Dictionary and str(_field(stone, "powerId", "")).nocasecmp_to(power_id) == 0:
			creature.erase(_field_key(creature, "animaStone"))
			counts.stones += 1
		_clean_strategy(creature, power_id, legacy_behavior, counts)


## Regions, places and terrains each own the encounters they carry.
static func _clean_owned_encounters(owners: Array, power_id: String, legacy_behavior: String, counts: Dictionary,
		monster_id := "", preserve_override := false) -> void:
	for owner in owners:
		if owner is Dictionary and _field(owner, "encounters", null) is Array:
			_clean_encounters(_field(owner, "encounters", []), power_id, legacy_behavior, counts, monster_id, preserve_override)


static func _clean_encounters(encounters: Array, power_id: String, legacy_behavior: String, counts: Dictionary,
		monster_id := "", preserve_override := false) -> void:
	for encounter in encounters:
		if encounter is not Dictionary or _field(encounter, "monsters", null) is not Array:
			continue
		for monster in _field(encounter, "monsters", []):
			if monster is Dictionary and (monster_id.is_empty() or str(_field(monster, "creatureId", "")).nocasecmp_to(monster_id) == 0):
				_clean_strategy(monster, power_id, legacy_behavior, counts, preserve_override)


## A rule without a power id uses the default power of its effect, so the default power takes those rules with it.
static func _clean_strategy(owner: Dictionary, power_id: String, legacy_behavior: String, counts: Dictionary, preserve_empty := false) -> void:
	var strategy: Variant = _field(owner, "strategy", null)
	if strategy is not Array:
		return
	var before: int = strategy.size()
	strategy.assign(strategy.filter(func(rule: Variant) -> bool: return not _uses_power(rule, power_id, legacy_behavior)))
	counts.rules += before - strategy.size()
	if strategy.is_empty() and before > 0 and not preserve_empty:
		owner.erase(_field_key(owner, "strategy"))


static func _uses_power(rule: Variant, power_id: String, legacy_behavior: String) -> bool:
	if rule is not Dictionary:
		return false
	if _uses_power_value(rule, power_id):
		return true
	var rule_power := str(_field(rule, "powerId", ""))
	if not rule_power.is_empty():
		return rule_power.nocasecmp_to(power_id) == 0
	return not legacy_behavior.is_empty() and str(_field(rule, "power", "")).nocasecmp_to(legacy_behavior) == 0


static func _uses_power_value(entry: Dictionary, power_id: String) -> bool:
	var value: Variant = _field(entry, "value", null)
	return value is Dictionary and str(_field(value, "kind", "")).nocasecmp_to("Power") == 0 \
		and str(_field(value, "key", "")).nocasecmp_to(power_id) == 0


static func _summary(counts: Dictionary) -> String:
	var parts: Array[String] = []
	if counts.techniques > 0:
		parts.append("%d master %s" % [counts.techniques, "technique" if counts.techniques == 1 else "techniques"])
	if counts.powers > 0:
		parts.append("%d monster %s" % [counts.powers, "power" if counts.powers == 1 else "powers"])
	if counts.rules > 0:
		parts.append("%d strategy %s" % [counts.rules, "rule" if counts.rules == 1 else "rules"])
	if counts.stones > 0:
		parts.append("%d Anima %s" % [counts.stones, "Stone" if counts.stones == 1 else "Stones"])
	return "" if parts.is_empty() else " Also removed: %s." % ", ".join(parts)


static func _find(records: Array, power_id: String) -> Dictionary:
	for record in records:
		if _is(record, power_id):
			return record
	return {}


static func _is(record: Variant, power_id: String) -> bool:
	return record is Dictionary and str(_field(record, "id", "")).nocasecmp_to(power_id) == 0


static func _field_key(record: Dictionary, key: String) -> String:
	for existing in record:
		if str(existing).nocasecmp_to(key) == 0:
			return existing
	return key


static func _field(record: Dictionary, key: String, fallback: Variant) -> Variant:
	return record.get(_field_key(record, key), fallback)
