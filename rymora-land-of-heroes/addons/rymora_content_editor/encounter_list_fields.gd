@tool
extends VBoxContainer

## Adds encounters from the catalog one by one, each with the chance it has. Regions, places and terrains use it.

signal changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EncounterChances = preload("res://addons/rymora_content_editor/encounter_chances.gd")
const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const ENCOUNTERS := "res://assets/data/content/encounters.json"

var _picker := SearchablePicker.option()
var _add := Button.new()
var _rows := VBoxContainer.new()
var _empty := Label.new()
var _encounters: Array = []
var _added: Array = []
var _chance_values := {}
var _loading := false


func _ready() -> void:
	add_theme_constant_override("separation", 6)
	var picker_row := HBoxContainer.new()
	_picker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_picker.fit_to_longest_item = false
	picker_row.add_child(_picker)
	_add.text = "Add"
	_add.pressed.connect(_add_picked)
	picker_row.add_child(_add)
	add_child(picker_row)
	_empty.text = "No encounters added."
	add_child(_empty)
	_rows.add_theme_constant_override("separation", 4)
	add_child(_rows)
	reload_catalog()


## Reads the encounter catalog. Returns an error text, empty on success.
func reload_catalog() -> String:
	var catalog := Files.read_array(ENCOUNTERS)
	if not catalog.ok:
		return catalog.error
	_encounters = catalog.data.duplicate()
	_encounters.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(str(a.get("name", "")), str(b.get("name", ""))))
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
	return _added.duplicate()


## The added encounters and their chances ready to save: {ok, error, ids, chances}.
func validated() -> Dictionary:
	var validation := EncounterChances.validate(_added, _chance_values)
	if not validation.ok:
		return validation
	for id in _added:
		if _entry(str(id)).is_empty():
			return {"ok": false, "error": "Encounter %s is no longer in the catalog. Reload and adjust the selection." % id}
	return {"ok": true, "ids": _added.duplicate(), "chances": validation.chances}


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
	_render_picker()
	_render_rows()


func _render_picker() -> void:
	_picker.clear()
	var available := _encounters.filter(func(encounter: Dictionary) -> bool:
		var id := str(encounter.get("id", ""))
		return not id.is_empty() and not _contains(_added, id)
	)
	for encounter in available:
		_picker.add_item(str(encounter.get("name", encounter.id)))
		_picker.set_item_metadata(_picker.item_count - 1, str(encounter.id))
	if available.is_empty():
		_picker.add_item("No encounters in the catalog." if _encounters.is_empty() else "All encounters added.")
		_picker.set_item_disabled(0, true)
	_picker.disabled = available.is_empty()
	_add.disabled = available.is_empty()


func _render_rows() -> void:
	for child in _rows.get_children():
		_rows.remove_child(child)
		child.queue_free()
	for id in _added:
		var id_text := str(id)
		var entry := _entry(id_text)
		var row := HBoxContainer.new()
		var label := Label.new()
		label.text = str(entry.get("name", id_text)) if not entry.is_empty() else "%s · not in catalog" % id_text
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(label)
		var input := LineEdit.new()
		input.custom_minimum_size.x = 105
		input.placeholder_text = "Automatic"
		input.text = str(_chance_values.get(id_text, ""))
		input.text_changed.connect(func(value: String) -> void:
			_chance_values[id_text] = value
			_notify_changed()
		)
		row.add_child(input)
		var percent := Label.new()
		percent.text = "%"
		row.add_child(percent)
		var remove := Button.new()
		remove.text = "Remove"
		remove.pressed.connect(_remove.bind(id_text))
		row.add_child(remove)
		_rows.add_child(row)
	_empty.visible = _added.is_empty()


func _add_picked() -> void:
	if _picker.disabled or _picker.selected < 0:
		return
	_added.append(_picker.get_item_metadata(_picker.selected))
	_render()
	_notify_changed()


func _remove(id: String) -> void:
	_added = _added.filter(func(value: Variant) -> bool: return str(value).nocasecmp_to(id) != 0)
	_chance_values.erase(id)
	_render()
	_notify_changed()


func _entry(id: String) -> Dictionary:
	for encounter in _encounters:
		if str(encounter.get("id", "")).nocasecmp_to(id) == 0:
			return encounter
	return {}


func _notify_changed() -> void:
	changed.emit()


static func _contains(values: Array, id: String) -> bool:
	return values.any(func(value: Variant) -> bool: return str(value).nocasecmp_to(id) == 0)
