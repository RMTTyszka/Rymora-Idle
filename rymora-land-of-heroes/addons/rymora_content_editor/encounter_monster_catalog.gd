@tool
extends RefCounted

## The monsters an encounter can bring: the creatures with a main-hand weapon, and the powers each one has learned.

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MonsterFields = preload("res://addons/rymora_content_editor/monster_template_fields.gd")
const PowerFields = preload("res://addons/rymora_content_editor/monster_power_fields.gd")
const RankFields = preload("res://addons/rymora_content_editor/monster_rank_fields.gd")
const CREATURES := "res://assets/data/content/creatures.json"
const RACES := "res://assets/data/content/races.json"

## Display name of each selectable monster by id.
var names := {}
var _creatures := {}
var _races := {}


## Reads the catalogs again. Returns an error text, empty on success.
func reload() -> String:
	names.clear()
	_creatures.clear()
	_races.clear()
	var weapons := Files.read_array(MonsterFields.WEAPONS_PATH)
	var creatures := Files.read_array(CREATURES)
	var races := Files.read_array(RACES)
	for result in [weapons, creatures, races]:
		if not result.ok:
			return result.error
	for race in races.data:
		if race is Dictionary:
			_races[str(Files.field(race, "id")).to_lower()] = race
	var main_weapons := MonsterFields.main_hand_weapons(weapons.data)
	for creature in creatures.data:
		if not creature is Dictionary:
			continue
		var id := _creature_id(creature)
		var display_name := str(Files.field(creature, "name"))
		_creatures[id] = creature
		if not display_name.strip_edges().is_empty() and MonsterFields.has_main_hand(creature, main_weapons):
			names[id] = display_name
	return ""


## The slots the monster takes up in an encounter; a monster that is not in the catalog takes one.
func slots_of(id: String) -> int:
	var creature: Variant = _creatures.get(id)
	return RankFields.slots_of(creature) if creature is Dictionary else 1


func has_monster(id: String) -> bool:
	for known in names:
		if known.nocasecmp_to(id) == 0:
			return true
	return false


## A list the monster keeps in the catalog, such as its learned powers or its own strategy; empty when it has none.
func monster_list(id: String, key: String) -> Array:
	var creature: Variant = _creatures.get(id)
	var value: Variant = Files.field(creature, key) if creature is Dictionary else null
	return value if value is Array else []


## The powers the monster can use in a strategy: the ones it learned plus its own and its race's exclusive powers.
## Returns {ids: Array, exclusive: Array}.
func usable_powers(id: String) -> Dictionary:
	var creature: Dictionary = _creatures.get(id, {})
	var exclusive := _exclusive_powers(creature) + _exclusive_powers(_races.get(str(Files.field(creature, "race")).to_lower(), {}))
	return {"ids": monster_list(id, "powerIds") + PowerFields.exclusive_ids(exclusive), "exclusive": exclusive}


static func _creature_id(creature: Dictionary) -> String:
	var id: Variant = Files.field(creature, "id")
	return str(id) if id != null else str(Files.field(creature, "name"))


static func _exclusive_powers(record: Dictionary) -> Array:
	var value: Variant = Files.field(record, "exclusivePowers")
	return value if value is Array else []
