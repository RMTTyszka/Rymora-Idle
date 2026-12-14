@tool
extends VBoxContainer

## One searchable field per encounter of the list, each with the chance it has. Regions, places and terrains use it.

signal changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EncounterChances = preload("res://addons/rymora_content_editor/encounter_chances.gd")
const EntryPicker = preload("res://addons/rymora_content_editor/entry_picker.gd")
const ENCOUNTERS := "res://assets/data/content/encounters.json"
const PLACEHOLDER := "Select an encounter"

var _add := Button.new()
var _rows := VBoxContainer.new()
var _empty := Label.new()
var _entries: Dictionary = {}
# One id per row; a row nobody has filled yet holds an empty id and is left out when saving.
var _added: Array = []
var _chance_values := {}


func _ready() -> void:
	add_theme_constant_override("separation", 6)
	_empty.text = "No encounters added."
	add_child(_empty)
	_rows.add_theme_constant_override("separation", 4)
	add_child(_rows)
	_add.text = "Add encounter"
	_add.pressed.connect(_add_row)
	add_child(_add)
	reload_catalog()


## Reads the encounter catalog. Returns an error text, empty on success.
func reload_catalog() -> String:
	var catalog := Files.read_array(ENCOUNTERS)
	if not catalog.ok:
		return catalog.error
	_entries.clear()
	for encounter in catalog.data:
		var id := str(encounter.get("id", ""))
		if not id.is_empty():
			_entries[id.to_lower()] = {"id": id, "name": str(encounter.get("name", id))}
	_render()
	return ""


## Shows the encounters and chances a record has now; null values start a record without any.
func show_encounters(ids: Variant, chances: Variant) -> void:
	_chance_values.clear()
	if chances is Dictionary:
		for id in chances:
			_chance_values[str(id)] = str(chances[id])
	_added = ids.duplicate() if ids is Array else []
	_render()


func selected_ids() -> Array:
	return _added.filter(func(id: Variant) -> bool: return not str(id).is_empty())


## The added encounters and their chances ready to save: {ok, error, ids, chances}.
func validated() -> Dictionary:
	var ids := selected_ids()
	var validation := EncounterChances.validate(ids, _chance_values)
	if not validation.ok:
		return validation
	for id in ids:
		if not _entries.has(str(id).to_lower()):
			return {"ok": false, "error": "Encounter %s is no longer in the catalog. Reload and adjust the selection." % id}
	return {"ok": true, "ids": ids, "chances": validation.chances}


## Writes the validated encounters into a record, leaving out whatever is empty.
static func store(record: Dictionary, validation: Dictionary) -> void:
	if validation.ids.is_empty():
		record.erase("encounterIds")
	else:
		record["encounterIds"] = validation.ids
	if validation.chances.is_empty():
		record.erase("encounterChances")
	else:
		record["encounterChances"] = validation.chances


func _render() -> void:
	for child in _rows.get_children():
		_rows.remove_child(child)
		child.queue_free()
	var taken := {}
	for id in _added:
		taken[str(id).to_lower()] = true
	for index in _added.size():
		_rows.add_child(_build_row(index, taken))
	_empty.visible = _added.is_empty()


func _build_row(index: int, taken: Dictionary) -> HBoxContainer:
	var id := str(_added[index])
	var row := HBoxContainer.new()
	var picker := EntryPicker.create()
	EntryPicker.fill(picker, _entries, taken, id, PLACEHOLDER)
	picker.item_selected.connect(func(_selected: int) -> void: _replace(index, EntryPicker.value(picker)))
	row.add_child(picker)
	var input := LineEdit.new()
	input.custom_minimum_size.x = 105
	input.placeholder_text = "Automatic"
	input.editable = not id.is_empty()
	input.text = str(_chance_values.get(id, ""))
	input.text_changed.connect(func(value: String) -> void:
		_chance_values[id] = value
		changed.emit()
	)
	row.add_child(input)
	var percent := Label.new()
	percent.text = "%"
	row.add_child(percent)
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(_remove.bind(index))
	row.add_child(remove)
	return row


func _add_row() -> void:
	_added.append("")
	_render()
	changed.emit()


func _replace(index: int, id: String) -> void:
	var previous := str(_added[index])
	if previous == id:
		return
	_added[index] = id
	if _chance_values.has(previous):
		_chance_values[id] = _chance_values[previous]
		_chance_values.erase(previous)
	# The field that was just used is rebuilt once its own signal has finished.
	_render.call_deferred()
	changed.emit()


func _remove(index: int) -> void:
	_chance_values.erase(str(_added[index]))
	_added.remove_at(index)
	_render()
	changed.emit()
