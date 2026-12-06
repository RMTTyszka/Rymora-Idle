@tool
extends "res://addons/rymora_content_editor/place_service_fields.gd"

## Edits the churches of a place and the god each of them is devoted to.

const GOD := "god"
const GOD_WIDTH := 180


func _init() -> void:
	super("Igrejas", "Igreja", "Nenhuma igreja neste lugar.")


func _add_details(row: HBoxContainer, original: Dictionary, entry: Dictionary) -> void:
	var god := LineEdit.new()
	god.placeholder_text = "Deus"
	god.custom_minimum_size.x = GOD_WIDTH
	god.text = str(original.get(_field_key(original, GOD), ""))
	god.text_changed.connect(func(_value: String) -> void: edited.emit())
	row.add_child(god)
	entry.god = god


func _write_details(entry: Dictionary, record: Dictionary) -> String:
	var god: LineEdit = entry.god
	var god_name := god.text.strip_edges()
	var key := _field_key(record, GOD)
	if god_name.is_empty():
		record.erase(key)
	else:
		record[key] = god_name
	return ""
