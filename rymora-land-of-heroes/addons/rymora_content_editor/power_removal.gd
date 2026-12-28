@tool
extends RefCounted

## Removes a power together with everything that refers to it: master techniques, the powers and strategy rules of
## monsters, Anima Stones and encounter strategy overrides. A strategy value can reference the power too.

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const Cleanup = preload("res://addons/rymora_content_editor/reference_cleanup.gd")


## Removes a power of the shared catalog. Returns {"error": String, "summary": String}. The files that refer to the power
## are saved first, so a failure never leaves a reference to a power that is gone.
static func remove(power_id: String, catalogs: Dictionary = Cleanup.CATALOGS) -> Dictionary:
	var powers := Files.read_array(catalogs.powers)
	if not powers.ok:
		return Cleanup.failure(powers.error)
	var matches: Array = powers.data.filter(_is.bind(power_id))
	if matches.is_empty():
		return Cleanup.failure("This power is no longer in the catalog. Reload it.")
	var counts := {"techniques": 0, "powers": 0, "rules": 0, "stones": 0}
	var plans := _link_plans([power_id], counts, catalogs, _default_behavior(matches[0]))
	var error := Cleanup.save(plans)
	if error.is_empty():
		error = Files.save_array(catalogs.powers, powers.data.filter(func(entry: Variant) -> bool: return not _is(entry, power_id)), powers.source)
	return Cleanup.failure(error) if not error.is_empty() else {"error": "", "summary": _summary(counts)}


## Removes powers written inside monster and race records, with the links to them. Returns an error text, empty on success.
static func remove_exclusive(ids: Array, catalogs: Dictionary = Cleanup.CATALOGS) -> String:
	var error := remove_scope_links(ids, "", catalogs)
	if not error.is_empty():
		return error
	var counts := {"stones": 0}
	var clean := func(owner: Dictionary) -> void:
		for id: String in ids:
			Cleanup.filter_list(owner, "exclusivePowers", func(power: Variant) -> bool: return not _is(power, id))
			_clean_stone(owner, id, counts)
	return Cleanup.save([Cleanup.plan(catalogs.creatures, clean), Cleanup.plan(catalogs.races, clean)])


## Removes the links to the exclusive powers [param ids] while their definitions are still on disk. With a
## [param monster_id] the powers are that monster's own, so only its encounter slots can refer to them.
static func remove_scope_links(ids: Array, monster_id: String, catalogs: Dictionary = Cleanup.CATALOGS) -> String:
	if ids.is_empty():
		return ""
	var counts := {"powers": 0, "rules": 0, "stones": 0}
	var plans: Array[Dictionary] = []
	if monster_id.is_empty():
		plans.append(_creature_plan(ids, counts, catalogs))
	for owner_catalog: String in Cleanup.ENCOUNTER_OWNERS:
		plans.append(Cleanup.plan(catalogs[owner_catalog], func(owner: Dictionary) -> void:
			for monster: Dictionary in Cleanup.encounter_monsters(owner):
				if monster_id.is_empty() or Cleanup.has_text(monster, "creatureId", monster_id):
					_clean_strategy(monster, ids, counts, "", true)
		))
	return Cleanup.save(plans)


static func validate_scoped_targets(powers: Dictionary, edited_monster_id: String, catalogs: Dictionary = Cleanup.CATALOGS) -> String:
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
			return "Change the target of %s to Self in the strategy of %s before saving." % [power, Files.field(monster, "name", "the monster")]
	for owner_catalog: String in Cleanup.ENCOUNTER_OWNERS:
		var owners := Files.read_array(catalogs[owner_catalog])
		if not owners.ok:
			return owners.error
		for owner in owners.data:
			var error := _scoped_target_error(owner, powers) if owner is Dictionary else ""
			if not error.is_empty():
				return error
	return ""


static func _scoped_target_error(owner: Dictionary, powers: Dictionary) -> String:
	for encounter: Dictionary in Files.owned_encounters(owner):
		for monster: Dictionary in Cleanup.records(encounter, "monsters"):
			var power := _non_self_power(monster, powers)
			if not power.is_empty():
				return "Change the target of %s to Self in the encounter override for %s before saving." % [power, Files.field(encounter, "name", "the encounter")]
	return ""


static func _non_self_power(monster: Dictionary, powers: Dictionary) -> String:
	for rule: Dictionary in Cleanup.records(monster, "strategy"):
		var id := str(Files.field(rule, "powerId", "")).to_lower()
		if powers.has(id) and str(Files.field(rule, "target", "Self")).nocasecmp_to("Self") != 0:
			return powers[id]
	return ""


static func _link_plans(ids: Array, counts: Dictionary, catalogs: Dictionary, default_behavior: String) -> Array[Dictionary]:
	var plans: Array[Dictionary] = [_creature_plan(ids, counts, catalogs, default_behavior)]
	for owner_catalog: String in Cleanup.ENCOUNTER_OWNERS:
		plans.append(Cleanup.plan(catalogs[owner_catalog], func(owner: Dictionary) -> void:
			for monster: Dictionary in Cleanup.encounter_monsters(owner):
				_clean_strategy(monster, ids, counts, default_behavior)
			for master: Dictionary in Cleanup.records(owner, "masters"):
				counts.techniques += Cleanup.filter_list(master, "techniques",
					func(technique: Variant) -> bool: return not _uses_power(technique, ids), true)
		))
	return plans


static func _creature_plan(ids: Array, counts: Dictionary, catalogs: Dictionary, default_behavior := "") -> Dictionary:
	return Cleanup.plan(catalogs.creatures, func(creature: Dictionary) -> void:
		counts.powers += Cleanup.filter_list(creature, "powerIds", func(learned: Variant) -> bool: return not _names(ids, str(learned)))
		for id: String in ids:
			_clean_stone(creature, id, counts)
		_clean_strategy(creature, ids, counts, default_behavior)
	)


static func _clean_stone(owner: Dictionary, power_id: String, counts: Dictionary) -> void:
	var stone: Variant = Files.field(owner, "animaStone")
	if stone is Dictionary and Cleanup.has_text(stone, "powerId", power_id):
		Files.erase_field(owner, "animaStone")
		counts.stones += 1


## A rule without a power id uses the default power of its behavior, so the default power takes those rules with it.
static func _clean_strategy(owner: Dictionary, ids: Array, counts: Dictionary, default_behavior := "", preserve_empty := false) -> void:
	counts.rules += Cleanup.filter_list(owner, "strategy",
		func(rule: Variant) -> bool: return not _uses_power(rule, ids, default_behavior), preserve_empty)


static func _uses_power(entry: Variant, ids: Array, default_behavior := "") -> bool:
	if entry is not Dictionary:
		return false
	if ids.any(func(id: String) -> bool: return Cleanup.uses_value(entry, "Power", id)):
		return true
	var power_id := str(Files.field(entry, "powerId", ""))
	if not power_id.is_empty():
		return _names(ids, power_id)
	return not default_behavior.is_empty() and Cleanup.has_text(entry, "power", default_behavior)


## The behavior whose rules use this power without naming it, empty when it is not a default power.
static func _default_behavior(power: Dictionary) -> String:
	return str(Files.field(power, "behavior", "")) if bool(Files.field(power, "isDefault", false)) else ""


static func _names(ids: Array, wanted: String) -> bool:
	return ids.any(func(id: String) -> bool: return id.nocasecmp_to(wanted) == 0)


static func _is(record: Variant, power_id: String) -> bool:
	return record is Dictionary and Cleanup.has_text(record, "id", power_id)


static func _summary(counts: Dictionary) -> String:
	return Cleanup.summary([
		[counts.techniques, "master technique", "master techniques"],
		[counts.powers, "monster power", "monster powers"],
		[counts.rules, "strategy rule", "strategy rules"],
		[counts.stones, "Anima Stone", "Anima Stones"],
	])
