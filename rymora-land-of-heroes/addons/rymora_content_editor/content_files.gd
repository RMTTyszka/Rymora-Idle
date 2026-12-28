@tool
extends RefCounted

const FLOAT_MAX := 3.4028234663852886e38


static func new_guid() -> String:
	var bytes := Crypto.new().generate_random_bytes(16)
	bytes[6] = (bytes[6] & 0x0f) | 0x40
	bytes[8] = (bytes[8] & 0x3f) | 0x80
	var value := bytes.hex_encode()
	return "%s-%s-%s-%s-%s" % [value.substr(0, 8), value.substr(8, 4), value.substr(12, 4), value.substr(16, 4), value.substr(20, 12)]


static func field_key(record: Dictionary, key: String) -> String:
	if not record.has(key):
		for existing in record:
			if str(existing).nocasecmp_to(key) == 0:
				return existing
	return key


## The value stored under [param key], whatever the case of the stored key, or [param fallback] when the record has none.
static func field(record: Dictionary, key: String, fallback: Variant = null) -> Variant:
	return record.get(field_key(record, key), fallback)


static func set_field(record: Dictionary, key: String, value: Variant) -> void:
	record[field_key(record, key)] = value


static func erase_field(record: Dictionary, key: String) -> void:
	record.erase(field_key(record, key))


## Stores [param value] under [param key], or takes the key away when the value is an empty text, list or object.
static func store_or_erase(record: Dictionary, key: String, value: Variant) -> void:
	if value.is_empty():
		erase_field(record, key)
	else:
		set_field(record, key, value)


## Whether [param value] is a number the game can hold.
static func is_number(value: float) -> bool:
	return is_finite(value) and absf(value) <= FLOAT_MAX


## The number typed in a field, with a decimal comma or point, or NAN when it is not one the game can hold.
static func number(text: String) -> float:
	var input := text.strip_edges().replace(",", ".")
	return input.to_float() if input.is_valid_float() and is_number(input.to_float()) else NAN


## How a stored number is shown in a field: JSON numbers are read as floats, and a whole one shows no decimals.
static func number_text(value: Variant) -> String:
	if value is not int and value is not float:
		return ""
	return str(_json_numbers(value))


## Every encounter a region, place, terrain or tile owns, the encounters and bosses of a place's levels included.
static func owned_encounters(owner: Dictionary) -> Array:
	var encounters: Array = []
	var sources: Array = [owner]
	var levels: Variant = field(owner, "levels")
	if levels is Array:
		sources.append_array(levels.filter(func(level: Variant) -> bool: return level is Dictionary))
	for source: Dictionary in sources:
		var list: Variant = field(source, "encounters")
		if list is Array:
			encounters.append_array(list.filter(func(encounter: Variant) -> bool: return encounter is Dictionary))
		var boss: Variant = field(source, "boss")
		if boss is Dictionary:
			encounters.append(boss)
	return encounters


static func name_before(first: String, second: String) -> bool:
	var left := _sort_key(first)
	var right := _sort_key(second)
	var comparison := left.naturalnocasecmp_to(right)
	return first.naturalnocasecmp_to(second) < 0 if comparison == 0 else comparison < 0


static func keys_by_label(entries: Dictionary) -> Array:
	var keys := entries.keys()
	keys.sort_custom(func(a: Variant, b: Variant) -> bool: return name_before(str(entries[a]), str(entries[b])))
	return keys


static func _sort_key(value: String) -> String:
	var result := value.to_lower()
	for variants in ["áàâãäå", "éèêë", "íìîï", "óòôõö", "úùûü", "ç", "ñ"]:
		var replacement: String = {"á": "a", "é": "e", "í": "i", "ó": "o", "ú": "u", "ç": "c", "ñ": "n"}[variants.substr(0, 1)]
		for character in variants:
			result = result.replace(character, replacement)
	return result


const DATA_ROOT := "res://assets/data/"
const TERRAIN_TILES := "res://assets/data/world/terrain_tiles.json"

## Where the catalogs under [constant DATA_ROOT] are read and written. Checks point it to a temporary copy.
static var data_root := DATA_ROOT


## The file a catalog path really refers to.
static func resolve(path: String) -> String:
	return data_root + path.trim_prefix(DATA_ROOT) if path.begins_with(DATA_ROOT) else path


## Types of the terrains registered in the map, as the game loads them.
static func terrain_types() -> Array[String]:
	var types: Array[String] = []
	var catalog := read_array(TERRAIN_TILES)
	for entry in catalog.data if catalog.ok else []:
		if entry is Dictionary and entry.get("type") is String:
			types.append(entry.type)
	return types


static func read_array(path: String) -> Dictionary:
	var result := _read_json(path)
	if result.ok and result.data is not Array:
		return _read_error("%s must contain a JSON list." % path.get_file())
	return result


static func read_object(path: String) -> Dictionary:
	var result := _read_json(path)
	if result.ok and result.data is not Dictionary:
		return _read_error("%s must contain a JSON object." % path.get_file())
	return result


static func _read_json(path: String) -> Dictionary:
	var file := FileAccess.open(resolve(path), FileAccess.READ)
	if file == null:
		return _read_error("Couldn't read %s (%s)." % [path.get_file(), error_string(FileAccess.get_open_error())])
	var source := file.get_as_text()
	file.close()
	var json := JSON.new()
	if json.parse(source) != OK:
		return _read_error("Invalid JSON in %s, line %d: %s" % [path.get_file(), json.get_error_line(), json.get_error_message()])
	return {"ok": true, "data": json.data, "error": "", "source": source}


static func save_array(path: String, entries: Array, expected_source: String) -> String:
	return _save_json(path, entries, expected_source)


static func save_object(path: String, data: Dictionary, expected_source: String) -> String:
	return _save_json(path, data, expected_source)


static func compact_json(value: Variant) -> String:
	return JSON.stringify(_json_numbers(value))


static func _save_json(path: String, value: Variant, expected_source: String) -> String:
	var current := _read_json(path)
	if not current.ok:
		return current.error
	if current.source != expected_source:
		return _conflict_message(path)

	if typeof(current.data) != typeof(value):
		return "%s has an unexpected JSON type." % path.get_file()

	var source := _compact_empty_containers(JSON.stringify(_json_numbers(value), "  ", false, true)) + "\n"
	if "\r\n" in expected_source:
		source = source.replace("\n", "\r\n")
	var target := resolve(path)
	var temp_path := "%s.%d.rymora-tmp" % [target, Time.get_ticks_usec()]
	var file := FileAccess.open(temp_path, FileAccess.WRITE)
	if file == null:
		return "Couldn't prepare to write %s (%s)." % [path.get_file(), error_string(FileAccess.get_open_error())]
	file.store_string(source)
	file.flush()
	var write_error := file.get_error()
	file.close()
	var temp_absolute := ProjectSettings.globalize_path(temp_path)
	if write_error != OK or FileAccess.get_file_as_string(temp_path) != source:
		DirAccess.remove_absolute(temp_absolute)
		return "The temporary write of %s failed." % path.get_file()

	current = _read_json(path)
	if not current.ok or current.source != expected_source:
		DirAccess.remove_absolute(temp_absolute)
		return _conflict_message(path)
	var replace_error := DirAccess.rename_absolute(temp_absolute, ProjectSettings.globalize_path(target))
	if replace_error != OK:
		DirAccess.remove_absolute(temp_absolute)
		return "Couldn't update %s (%s)." % [path.get_file(), error_string(replace_error)]
	return ""


## Godot writes an empty object or list across several lines; the catalogs keep them as {} and [].
static func _compact_empty_containers(json: String) -> String:
	return RegEx.create_from_string("([\\[{])\\n\\s*\\n\\s*([\\]}])").sub(json, "$1$2", true)


static func _read_error(message: String) -> Dictionary:
	return {"ok": false, "data": [], "error": message, "source": ""}


static func _conflict_message(path: String) -> String:
	return "%s changed on disk. Reload the catalog before saving." % path.get_file()


static func _json_numbers(value: Variant) -> Variant:
	# Godot reads JSON numbers as floats. The C# loader requires integers without .0.
	if value is float and value == floorf(value) and absf(value) < 9007199254740992.0:
		return int(value)
	if value is Array:
		var result: Array = []
		for entry in value:
			result.append(_json_numbers(entry))
		return result
	if value is Dictionary:
		var result: Dictionary = {}
		for key in value:
			result[key] = _json_numbers(value[key])
		return result
	return value
