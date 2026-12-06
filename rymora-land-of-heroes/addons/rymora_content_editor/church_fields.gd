@tool
extends "res://addons/rymora_content_editor/place_service_fields.gd"

## Edits the churches of a place and the god each of them is devoted to.

const GODS_PATH := "res://assets/data/content/gods.json"
const GOD_WIDTH := 180

var _gods: Dictionary = {}
var _gods_error := ""


func _init() -> void:
	super("Igrejas", "Igreja", "Nenhuma igreja neste lugar.")


func load_entries(value: Variant) -> void:
	_reload_gods()
	super(value)


func serialize() -> Dictionary:
	if not _gods_error.is_empty():
		return {"error": _gods_error}
	return super()


func _add_details(row: HBoxContainer, original: Dictionary, entry: Dictionary) -> void:
	var god := OptionButton.new()
	god.custom_minimum_size.x = GOD_WIDTH
	god.add_item("Sem deus")
	god.set_item_metadata(0, "")
	var selected := str(original.get(_field_key(original, "godId"), ""))
	for id in Files.keys_by_label(_gods):
		god.add_item(_gods[id])
		god.set_item_metadata(god.item_count - 1, id)
		if id.nocasecmp_to(selected) == 0:
			god.select(god.item_count - 1)
	if not selected.is_empty() and god.selected == 0:
		god.add_item("%s · Fora do catálogo" % selected)
		god.set_item_metadata(god.item_count - 1, selected)
		god.select(god.item_count - 1)
	god.item_selected.connect(func(_index: int) -> void: edited.emit())
	row.add_child(god)
	entry.god = god


func _write_details(entry: Dictionary, record: Dictionary) -> String:
	var god: OptionButton = entry.god
	var god_id := str(god.get_item_metadata(god.selected))
	var key := _field_key(record, "godId")
	if god_id.is_empty():
		record.erase(key)
		return ""
	if not _gods.has(god_id):
		return "escolha um deus do catálogo."
	record[key] = god_id
	return ""


func _reload_gods() -> void:
	_gods.clear()
	var snapshot := Files.read_array(GODS_PATH)
	_gods_error = snapshot.error if not snapshot.ok else ""
	for entry in snapshot.data:
		if entry is Dictionary and entry.get(_field_key(entry, "id")) is String:
			_gods[entry[_field_key(entry, "id")]] = str(entry.get(_field_key(entry, "name"), ""))
