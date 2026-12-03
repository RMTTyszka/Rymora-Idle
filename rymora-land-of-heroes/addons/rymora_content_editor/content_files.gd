@tool
extends RefCounted


static func read_array(path: String) -> Dictionary:
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		return _read_error("Não foi possível ler %s (%s)." % [path.get_file(), error_string(FileAccess.get_open_error())])
	var source := file.get_as_text()
	file.close()
	var json := JSON.new()
	if json.parse(source) != OK:
		return _read_error("JSON inválido em %s, linha %d: %s" % [path.get_file(), json.get_error_line(), json.get_error_message()])
	if not json.data is Array:
		return _read_error("%s precisa conter uma lista JSON." % path.get_file())
	return {"ok": true, "data": json.data, "error": "", "source": source}


static func save_array(path: String, entries: Array, expected_source: String) -> String:
	var current := read_array(path)
	if not current.ok:
		return current.error
	if current.source != expected_source:
		return _conflict_message(path)

	var source := JSON.stringify(_json_numbers(entries), "  ", false, true) + "\n"
	if "\r\n" in expected_source:
		source = source.replace("\n", "\r\n")
	var temp_path := "%s.%d.rymora-tmp" % [path, Time.get_ticks_usec()]
	var file := FileAccess.open(temp_path, FileAccess.WRITE)
	if file == null:
		return "Não foi possível preparar a gravação de %s (%s)." % [path.get_file(), error_string(FileAccess.get_open_error())]
	file.store_string(source)
	file.flush()
	var write_error := file.get_error()
	file.close()
	var temp_absolute := ProjectSettings.globalize_path(temp_path)
	if write_error != OK or FileAccess.get_file_as_string(temp_path) != source:
		DirAccess.remove_absolute(temp_absolute)
		return "A gravação temporária de %s falhou." % path.get_file()

	current = read_array(path)
	if not current.ok or current.source != expected_source:
		DirAccess.remove_absolute(temp_absolute)
		return _conflict_message(path)
	var replace_error := DirAccess.rename_absolute(temp_absolute, ProjectSettings.globalize_path(path))
	if replace_error != OK:
		DirAccess.remove_absolute(temp_absolute)
		return "Não foi possível atualizar %s (%s)." % [path.get_file(), error_string(replace_error)]
	return ""


static func _read_error(message: String) -> Dictionary:
	return {"ok": false, "data": [], "error": message, "source": ""}


static func _conflict_message(path: String) -> String:
	return "%s mudou no disco. Recarregue o catálogo antes de salvar." % path.get_file()


static func _json_numbers(value: Variant) -> Variant:
	# Godot lê números JSON como float. O carregador C# exige inteiros sem .0.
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
