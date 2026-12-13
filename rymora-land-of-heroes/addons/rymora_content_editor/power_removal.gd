@tool
extends RefCounted

## Removes a power from the catalog together with everything that refers to it: master techniques, monster
## learned powers and strategy rules, and encounter strategy overrides. A strategy value can reference the power too.

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CATALOGS := {
	"powers": "res://assets/data/content/powers.json",
	"creatures": "res://assets/data/content/creatures.json",
	"encounters": "res://assets/data/content/encounters.json",
	"places": "res://assets/data/world/places.json",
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
	var counts := {"techniques": 0, "powers": 0, "rules": 0}
	for plan in [
		_plan(catalogs.places, func(places: Array) -> void: _clean_places(places, power_id, counts)),
		_plan(catalogs.creatures, func(creatures: Array) -> void: _clean_creatures(creatures, power_id, legacy_behavior, counts)),
		_plan(catalogs.encounters, func(encounters: Array) -> void: _clean_encounters(encounters, power_id, legacy_behavior, counts)),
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


static func _clean_places(places: Array, power_id: String, counts: Dictionary) -> void:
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
		_clean_strategy(creature, power_id, legacy_behavior, counts)


static func _clean_encounters(encounters: Array, power_id: String, legacy_behavior: String, counts: Dictionary) -> void:
	for encounter in encounters:
		if encounter is not Dictionary or _field(encounter, "monsters", null) is not Array:
			continue
		for monster in _field(encounter, "monsters", []):
			if monster is Dictionary:
				_clean_strategy(monster, power_id, legacy_behavior, counts)


## A rule without a power id uses the default power of its effect, so the default power takes those rules with it.
static func _clean_strategy(owner: Dictionary, power_id: String, legacy_behavior: String, counts: Dictionary) -> void:
	var strategy: Variant = _field(owner, "strategy", null)
	if strategy is not Array:
		return
	var before: int = strategy.size()
	strategy.assign(strategy.filter(func(rule: Variant) -> bool: return not _uses_power(rule, power_id, legacy_behavior)))
	counts.rules += before - strategy.size()
	if strategy.is_empty() and before > 0:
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
