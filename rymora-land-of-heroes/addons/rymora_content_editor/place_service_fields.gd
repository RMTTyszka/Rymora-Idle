@tool
extends VBoxContainer

## Edits services registered directly in a place. Subclasses add their own fields to each row. The list always ends
## with an empty row: it becomes an entry as soon as something is filled in, and an empty row is not saved.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")

var _title: String
var _entry_label: String
var _load_error := ""
var _entries: Array[Dictionary] = []
var _list := VBoxContainer.new()


func _init(title: String, entry_label: String) -> void:
	_title = title
	_entry_label = entry_label


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	var heading := HBoxContainer.new()
	add_child(heading)
	var title := Label.new()
	title.text = _title
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	heading.add_child(title)
	_list.add_theme_constant_override("separation", 6)
	add_child(_list)
	_ensure_blank_entry()


func load_entries(value: Variant) -> void:
	for entry in _entries:
		_list.remove_child(entry.row)
		entry.row.queue_free()
	_entries.clear()
	_load_error = ""
	if value != null and value is not Array:
		_load_error = "The %s list is invalid." % _title.to_lower()
	elif value != null:
		for entry in value:
			_add_entry(entry if entry is Dictionary else {})
	_ensure_blank_entry()


## Returns {"error": String, "entries": Array}; entries keep any extra fields they were loaded with.
func serialize() -> Dictionary:
	if not _load_error.is_empty():
		return {"error": _load_error}
	var result: Array = []
	for index in _entries.size():
		var entry := _entries[index]
		if not entry.used:
			continue
		var entry_name: String = entry.name_input.text.strip_edges()
		var record: Dictionary = entry.source.duplicate(true)
		record[_field_key(record, "id")] = entry.id
		var name_key := _field_key(record, "name")
		if entry_name.is_empty():
			record.erase(name_key)
		else:
			record[name_key] = entry_name
		var error := _write_details(entry, record)
		if not error.is_empty():
			var label := "%s %d" % [_entry_label, index + 1] if entry_name.is_empty() else entry_name
			return {"error": "%s: %s" % [label, error]}
		result.append(record)
	return {"error": "", "entries": result}


## [param used] is false for the empty row at the end of the list.
func _add_entry(original: Dictionary, used := true) -> void:
	var row := HBoxContainer.new()
	_list.add_child(row)
	var name_input := LineEdit.new()
	name_input.placeholder_text = "Name"
	var original_name: Variant = original.get(_field_key(original, "name"))
	name_input.text = original_name if original_name is String else ""
	name_input.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(name_input)
	var entry := {"row": row, "source": original, "name_input": name_input, "used": used,
		"id": str(original.get(_field_key(original, "id"), Files.new_guid()))}
	name_input.text_changed.connect(func(_value: String) -> void: _touch(entry))
	_add_details(row, original, entry)
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(func() -> void: _remove_entry(entry))
	remove.visible = used
	row.add_child(remove)
	entry["remove"] = remove
	_entries.append(entry)


## Marks the entry as filled in and keeps an empty row at the end of the list.
func _touch(entry: Dictionary) -> void:
	entry.used = true
	entry.remove.visible = true
	_ensure_blank_entry()
	edited.emit()


func _ensure_blank_entry() -> void:
	if _entries.is_empty() or _entries.back().used:
		_add_entry({}, false)


func _remove_entry(entry: Dictionary) -> void:
	_entries.erase(entry)
	_list.remove_child(entry.row)
	entry.row.queue_free()
	_ensure_blank_entry()
	edited.emit()


## Adds the subclass fields to a row and keeps their controls in entry.
func _add_details(_row: HBoxContainer, _original: Dictionary, _entry: Dictionary) -> void:
	pass


## Writes the subclass fields into record. Returns an error message, or an empty string.
func _write_details(_entry: Dictionary, _record: Dictionary) -> String:
	return ""


static func _field_key(record: Dictionary, key: String) -> String:
	for existing in record:
		if str(existing).nocasecmp_to(key) == 0:
			return existing
	return key
