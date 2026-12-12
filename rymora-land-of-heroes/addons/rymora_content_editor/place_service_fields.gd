@tool
extends VBoxContainer

## Edits services registered directly in a place. Subclasses add their own fields to each row.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")

var _title: String
var _entry_label: String
var _empty_text: String
var _load_error := ""
var _entries: Array[Dictionary] = []
var _list := VBoxContainer.new()
var _empty := Label.new()


func _init(title: String, entry_label: String, empty_text: String) -> void:
	_title = title
	_entry_label = entry_label
	_empty_text = empty_text


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	var heading := HBoxContainer.new()
	add_child(heading)
	var title := Label.new()
	title.text = _title
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	heading.add_child(title)
	var add := Button.new()
	add.text = "Add %s" % _entry_label.to_lower()
	add.pressed.connect(func() -> void:
		_add_entry({})
		edited.emit()
	)
	heading.add_child(add)
	_empty.text = _empty_text
	add_child(_empty)
	_list.add_theme_constant_override("separation", 6)
	add_child(_list)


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
	_refresh_empty()


## Returns {"error": String, "entries": Array}; entries keep any extra fields they were loaded with.
func serialize() -> Dictionary:
	if not _load_error.is_empty():
		return {"error": _load_error}
	var result: Array = []
	for index in _entries.size():
		var entry := _entries[index]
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


func _add_entry(original: Dictionary) -> void:
	var row := HBoxContainer.new()
	_list.add_child(row)
	var name_input := LineEdit.new()
	name_input.placeholder_text = "Name"
	var original_name: Variant = original.get(_field_key(original, "name"))
	name_input.text = original_name if original_name is String else ""
	name_input.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_input.text_changed.connect(func(_value: String) -> void: edited.emit())
	row.add_child(name_input)
	var entry := {"row": row, "source": original, "name_input": name_input,
		"id": str(original.get(_field_key(original, "id"), Files.new_guid()))}
	_add_details(row, original, entry)
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(func() -> void: _remove_entry(entry))
	row.add_child(remove)
	_entries.append(entry)
	_refresh_empty()


func _remove_entry(entry: Dictionary) -> void:
	_entries.erase(entry)
	_list.remove_child(entry.row)
	entry.row.queue_free()
	_refresh_empty()
	edited.emit()


## Adds the subclass fields to a row and keeps their controls in entry.
func _add_details(_row: HBoxContainer, _original: Dictionary, _entry: Dictionary) -> void:
	pass


## Writes the subclass fields into record. Returns an error message, or an empty string.
func _write_details(_entry: Dictionary, _record: Dictionary) -> String:
	return ""


func _refresh_empty() -> void:
	_empty.visible = _entries.is_empty()


static func _field_key(record: Dictionary, key: String) -> String:
	for existing in record:
		if str(existing).nocasecmp_to(key) == 0:
			return existing
	return key
