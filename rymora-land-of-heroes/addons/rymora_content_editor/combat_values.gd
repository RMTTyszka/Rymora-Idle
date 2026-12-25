@tool
extends RefCounted

const CONFIG_PATH := "res://assets/data/game_config.json"
const ARCHETYPES_PATH := "res://assets/data/content/monster_archetypes.json"
const EFFECTS_PATH := "res://assets/data/content/effects.json"
const POWERS_PATH := "res://assets/data/content/powers.json"
## A passive power is never cast, so it is not a value of "Is casting".
const PASSIVE_BEHAVIOR := "Passive"
## Use item uses an item the creature carries; only heroes carry items, so monsters and races never get it.
const USE_ITEM_BEHAVIOR := "UseItem"
const ANY_POWER_KEY := "*"
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CONDITIONS := {
	"Always": "Always", "LifeAtMost": "Life at most", "LifeAtLeast": "Life at least",
	"ArmorIs": "Armor is", "WeaponSizeIs": "Weapon size is", "WeaponTypeIs": "Weapon type is",
	"HasEffect": "Has effect", "LacksEffect": "Lacks effect",
	"HighestAggro": "Highest aggro", "LowestAggro": "Lowest aggro", "ArchetypeIs": "Archetype is",
	"IsCasting": "Is casting", "IsChanneling": "Is channeling",
}
const CONDITION_VALUE_KINDS := {
	"LifeAtMost": "LifePercent", "LifeAtLeast": "LifePercent", "ArmorIs": "Armor",
	"WeaponSizeIs": "WeaponSize", "WeaponTypeIs": "WeaponType",
	"HasEffect": "Effect", "LacksEffect": "Effect", "ArchetypeIs": "Archetype",
	"IsCasting": "Power", "IsChanneling": "Power",
}
const KIND_LABELS := {
	"LifePercent": "Life", "Armor": "Armor", "WeaponSize": "Weapon size",
	"WeaponType": "Weapon type", "Effect": "Effect", "Archetype": "Archetype",
	"Power": "Power",
}
const NAMED_VALUES := {
	"Armor": ["Light", "Medium", "Heavy"],
	"WeaponSize": ["Light", "Medium", "Heavy"],
	"WeaponType": ["Smashing", "Piercing", "Cutting"],
}


static func value_kind(condition: String) -> String:
	return CONDITION_VALUE_KINDS.get(condition, "")


static func allows_target(condition: String, target: String) -> bool:
	match condition:
		"ArchetypeIs":
			return target == "Enemies"
		"HighestAggro", "LowestAggro":
			return target != "Self"
	return true


static func value_id(kind: String, key: String) -> String:
	return "%s:%s" % [kind, key]


## Every value a master can teach, as {"error": String, "values": Array of {kind, key, label}}.
static func load_values() -> Dictionary:
	var percents := _life_percents()
	var archetypes := Files.read_array(ARCHETYPES_PATH)
	var effects := Files.read_array(EFFECTS_PATH)
	var powers := Files.read_array(POWERS_PATH)
	if percents.is_empty() or not archetypes.ok or not effects.ok or not powers.ok:
		return {"error": "Combat values could not be loaded.", "values": []}
	var values: Array[Dictionary] = []
	for percent in percents:
		values.append(_value("LifePercent", str(percent), "%d%%" % percent))
	for kind in NAMED_VALUES:
		for key in NAMED_VALUES[kind]:
			values.append(_value(kind, key, key))
	values.append(_value("Power", ANY_POWER_KEY, "Any Power"))
	for catalog in [["Effect", effects.data], ["Archetype", archetypes.data], ["Power", powers.data]]:
		for entry in catalog[1]:
			if entry is not Dictionary or not entry.has("id") or not entry.has("name"):
				return {"error": "Combat values could not be loaded.", "values": []}
			if catalog[0] == "Power" and str(entry.get("behavior", "")) == PASSIVE_BEHAVIOR:
				continue
			values.append(_value(catalog[0], str(entry.id), str(entry.name)))
	return {"error": "", "values": values}


## Value choices for a picker, keyed by value id. An empty kind offers every value, labelled with its kind.
static func choices(values: Array, kind := "") -> Dictionary:
	var result := {}
	for value in values:
		if kind.is_empty():
			result[value_id(value.kind, value.key)] = value.label if value.kind == "Power" and value.key == ANY_POWER_KEY \
				else "%s %s" % [KIND_LABELS[value.kind], value.label]
		elif value.kind == kind:
			result[value_id(value.kind, value.key)] = value.label
	return result


static func _value(kind: String, key: String, label: String) -> Dictionary:
	return {"kind": kind, "key": key, "label": label}


static func _life_percents() -> Array:
	var config: Dictionary = Files.read_object(CONFIG_PATH)
	var strategy: Variant = config.data.get("combatStrategy") if config.ok else null
	var percents: Variant = strategy.get("lifePercents") if strategy is Dictionary else null
	if percents is not Array:
		return []
	var result: Array = []
	for percent in percents:
		if (percent is not int and percent is not float) or percent != floorf(percent) or percent < 0 or percent > 100 or result.has(int(percent)):
			return []
		result.append(int(percent))
	return result
