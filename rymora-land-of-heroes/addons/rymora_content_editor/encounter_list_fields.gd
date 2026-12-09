@tool
extends VBoxContainer
## Picks encounters from the catalog and the chance each one has. Regions and terrains edit their encounters with it.

signal changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EncounterChances = preload("res://addons/rymora_content_editor/encounter_chances.gd")
const ENCOUNTERS := "res://assets/data/content/encounters.json"

var _list := ItemList.new()
var _chance_rows := VBoxContainer.new()
var _chance_values := {}
var _encounters: Array = []
var _loading := false


func _ready() -> void:
	add_theme_constant_override("separation", 6)
	_list.select_mode = ItemList.SELECT_MULTI
	_list.allow_reselect = true
	_list.custom_minimum_size = Vector2(260, 140)
	_list.multi_selected.connect(func(_index: int, _selected: bool) -> void:
		_refresh_chance_rows()
		_notify_changed()
	)
	add_child(_list)
	add_child(_chance_rows)
	reload_catalog()


## Reads the encounter catalog. Returns an error text, empty on success.
func reload_catalog() -> String:
	var catalog := Files.read_array(ENCOUNTERS)
	if not catalog.ok:
		return catalog.error
	var shown := selected_ids()
	_encounters = catalog.data.duplicate()
	_encounters.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(str(a.get("name", "")), str(b.get("name", ""))))
	_fill(shown)
	return ""


## Shows the encounters and chances a record has now; null values start a record without any.
func show_encounters(ids: Variant, chances: Variant) -> void:
	_chance_values.clear()
	if chances is Dictionary:
		for id in chances:
			_chance_values[id] = str(chances[id])
	_loading = true
	_fill(ids if ids is Array else [])
	_loading = false


func selected_ids() -> Array:
	var ids: Array = []
	for index in _list.get_selected_items():
		ids.append(_list.get_item_metadata(index))
	return ids


## The selection and its chances ready to save: {ok, error, ids, chances}.
func validated() -> Dictionary:
	var ids := selected_ids()
	var validation := EncounterChances.validate(ids, _chance_values)
	if not validation.ok:
		return validation
	for id in ids:
		if not _encounters.any(func(encounter: Variant) -> bool: return encounter is Dictionary and str(encounter.get("id", "")).nocasecmp_to(str(id)) == 0):
			return {"ok": false, "error": "Encounter %s is no longer in the catalog. Reload and adjust the selection." % id}
	return {"ok": true, "ids": ids, "chances": validation.chances}


## Writes the validated selection into a record, leaving out whatever is empty.
static func store(record: Dictionary, validation: Dictionary) -> void:
	if validation.ids.is_empty():
		record.erase("encounterIds")
	else:
		record["encounterIds"] = validation.ids
	if validation.chances.is_empty():
		record.erase("encounterChances")
	else:
		record["encounterChances"] = validation.chances


func _fill(selected: Array) -> void:
	_list.clear()
	var known := {}
	for encounter in _encounters:
		var id := str(encounter.get("id", ""))
		if id.is_empty():
			continue
		known[id.to_lower()] = true
		_add_item(str(encounter.get("name", id)), id, _contains(selected, id))
	for id in selected:
		if not known.has(str(id).to_lower()):
			_add_item("%s · not in catalog" % id, str(id), true)
	_refresh_chance_rows()


func _add_item(title: String, id: String, selected: bool) -> void:
	_list.add_item(title)
	_list.set_item_metadata(_list.item_count - 1, id)
	if selected:
		_list.select(_list.item_count - 1, false)


func _refresh_chance_rows() -> void:
	for child in _chance_rows.get_children():
		_chance_rows.remove_child(child)
		child.queue_free()
	for index in _list.get_selected_items():
		var id := str(_list.get_item_metadata(index))
		var row := HBoxContainer.new()
		var label := Label.new()
		label.text = _list.get_item_text(index)
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(label)
		var input := LineEdit.new()
		input.custom_minimum_size.x = 105
		input.placeholder_text = "Automatic"
		input.text = str(_chance_values.get(id, ""))
		input.text_changed.connect(func(value: String) -> void:
			_chance_values[id] = value
			_notify_changed()
		)
		row.add_child(input)
		var percent := Label.new()
		percent.text = "%"
		row.add_child(percent)
		_chance_rows.add_child(row)


func _notify_changed() -> void:
	if not _loading:
		changed.emit()


static func _contains(values: Array, id: String) -> bool:
	return values.any(func(value: Variant) -> bool: return str(value).nocasecmp_to(id) == 0)
