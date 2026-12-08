@tool
extends RefCounted

const CONFIG_PATH := "res://assets/data/game_config.json"
const ARCHETYPES_PATH := "res://assets/data/content/monster_archetypes.json"
const EFFECTS_PATH := "res://assets/data/content/effects.json"
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CONDITIONS := {
	"Always": "Always", "LifeAtMost": "Life at most", "LifeAtLeast": "Life at least",
	"ArmorIs": "Armor is", "WeaponSizeIs": "Weapon size is", "WeaponTypeIs": "Weapon type is",
	"HasEffect": "Has effect", "LacksEffect": "Lacks effect",
	"HighestAggro": "Highest aggro", "LowestAggro": "Lowest aggro", "ArchetypeIs": "Archetype is",
}
const CONDITION_VALUE_KINDS := {
	"LifeAtMost": "LifePercent", "LifeAtLeast": "LifePercent", "ArmorIs": "Armor",
	"WeaponSizeIs": "WeaponSize", "WeaponTypeIs": "WeaponType",
	"HasEffect": "Effect", "LacksEffect": "Effect", "ArchetypeIs": "Archetype",
}
const KIND_LABELS := {
	"LifePercent": "Life", "Armor": "Armor", "WeaponSize": "Weapon size",
	"WeaponType": "Weapon type", "Effect": "Effect", "Archetype": "Archetype",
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
	if percents.is_empty() or not archetypes.ok or not effects.ok:
		return {"error": "Combat values could not be loaded.", "values": []}
	var values: Array[Dictionary] = []
	for percent in percents:
		values.append(_value("LifePercent", str(percent), "%d%%" % percent))
	for kind in NAMED_VALUES:
		for key in NAMED_VALUES[kind]:
			values.append(_value(kind, key, key))
	for catalog in [["Effect", effects.data], ["Archetype", archetypes.data]]:
		for entry in catalog[1]:
			if entry is not Dictionary or not entry.has("id") or not entry.has("name"):
				return {"error": "Combat values could not be loaded.", "values": []}
			values.append(_value(catalog[0], str(entry.id), str(entry.name)))
	return {"error": "", "values": values}


## Value choices for a picker, keyed by value id. An empty kind offers every value, labelled with its kind.
static func choices(values: Array, kind := "") -> Dictionary:
	var result := {}
	for value in values:
		if kind.is_empty():
			result[value_id(value.kind, value.key)] = "%s %s" % [KIND_LABELS[value.kind], value.label]
		elif value.kind == kind:
			result[value_id(value.kind, value.key)] = value.label
	return result


static func _value(kind: String, key: String, label: String) -> Dictionary:
	return {"kind": kind, "key": key, "label": label}


static func _life_percents() -> Array:
	var file := FileAccess.open(CONFIG_PATH, FileAccess.READ)
	if file == null:
		return []
	var config: Variant = JSON.parse_string(file.get_as_text())
	var strategy: Variant = config.get("combatStrategy") if config is Dictionary else null
	var percents: Variant = strategy.get("lifePercents") if strategy is Dictionary else null
	if percents is not Array:
		return []
	var result: Array = []
	for percent in percents:
		if (percent is not int and percent is not float) or percent != floorf(percent) or percent < 0 or percent > 100 or result.has(int(percent)):
			return []
		result.append(int(percent))
	return result
