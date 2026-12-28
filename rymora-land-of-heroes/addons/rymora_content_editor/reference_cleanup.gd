@tool
extends RefCounted

## What removing a power and removing an effect share: every catalog that can refer to one is cleaned in memory first and
## written only when all of them could be read, so a failure never leaves half of the references behind.

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CATALOGS := {
	"effects": "res://assets/data/content/effects.json",
	"powers": "res://assets/data/content/powers.json",
	"items": "res://assets/data/content/items.json",
	"creatures": "res://assets/data/content/creatures.json",
	"races": "res://assets/data/content/races.json",
	"places": "res://assets/data/world/places.json",
	"regions": "res://assets/data/world/regions.json",
	"terrain": "res://assets/data/world/terrain_tiles.json",
	"tiles": "res://assets/data/world/tile_encounters.json",
}
## The catalogs whose records own encounters.
const ENCOUNTER_OWNERS := ["places", "regions", "terrain", "tiles"]


## Returns {"error": String, "summary": String} for a removal that stopped.
static func failure(message: String) -> Dictionary:
	return {"error": message, "summary": ""}


## Runs [param clean] on a copy of every record of a catalog. Returns the write [method save] does, or {"error": message}.
static func plan(path: String, clean: Callable) -> Dictionary:
	var catalog := Files.read_array(path)
	if not catalog.ok:
		return {"error": catalog.error}
	var entries: Array = catalog.data.duplicate(true)
	for entry in entries:
		if entry is Dictionary:
			clean.call(entry)
	return {"error": "", "path": path, "source": catalog.source, "entries": entries,
		"changed": JSON.stringify(entries) != JSON.stringify(catalog.data)}


## Writes the catalogs that changed, none of them when one could not be read. Returns an error text, empty on success.
static func save(plans: Array[Dictionary]) -> String:
	for planned in plans:
		if not planned.error.is_empty():
			return planned.error
	for planned in plans:
		if planned.changed:
			var error := Files.save_array(planned.path, planned.entries, planned.source)
			if not error.is_empty():
				return error
	return ""


## Keeps the entries of the list under [param key] that [param keeps] accepts and returns how many left. A list left
## empty goes away with them, unless [param preserve_empty] says that being empty means something.
static func filter_list(record: Dictionary, key: String, keeps: Callable, preserve_empty := false) -> int:
	var stored: Variant = Files.field(record, key)
	if stored is not Array:
		return 0
	var kept: Array = stored.filter(keeps)
	var removed: int = stored.size() - kept.size()
	if removed > 0 and kept.is_empty() and not preserve_empty:
		Files.erase_field(record, key)
	else:
		Files.set_field(record, key, kept)
	return removed


## The records of the list under [param key]; empty when there is no list.
static func records(owner: Dictionary, key: String) -> Array:
	var stored: Variant = Files.field(owner, key)
	return stored.filter(func(entry: Variant) -> bool: return entry is Dictionary) if stored is Array else []


## Every monster of the encounters [param owner] carries.
static func encounter_monsters(owner: Dictionary) -> Array:
	var monsters: Array = []
	for encounter: Dictionary in Files.owned_encounters(owner):
		monsters.append_array(records(encounter, "monsters"))
	return monsters


## Whether a strategy rule or a master technique has the value [param key] of [param kind], such as an effect or a power.
static func uses_value(entry: Dictionary, kind: String, key: String) -> bool:
	var value: Variant = Files.field(entry, "value")
	return value is Dictionary and has_text(value, "kind", kind) and has_text(value, "key", key)


## Whether the record stores [param text] under [param key], whatever its case.
static func has_text(record: Dictionary, key: String, text: String) -> bool:
	return str(Files.field(record, key, "")).nocasecmp_to(text) == 0


## " Also removed: 1 rule, 2 stones." from a list of [count, singular, plural], leaving out what was not touched.
static func summary(counted: Array) -> String:
	var parts := PackedStringArray()
	for entry: Array in counted:
		if entry[0] > 0:
			parts.append("%d %s" % [entry[0], entry[1] if entry[0] == 1 else entry[2]])
	return "" if parts.is_empty() else " Also removed: %s." % ", ".join(parts)
