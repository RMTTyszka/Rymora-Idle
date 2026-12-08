@tool
extends VBoxContainer
## Edits which travel and exploration encounters a region has on each terrain.

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const ENCOUNTERS := "res://assets/data/content/encounters.json"
const KINDS := {"travel": "Travel encounters", "exploration": "Exploration encounters"}

var _terrain := OptionButton.new()
var _lists := {}
var _tables := {}
var _encounters: Array = []
var _shown_terrain := ""


func _ready() -> void:
	add_theme_constant_override("separation", 6)
	_add_label("Encounters on")
	_terrain.item_selected.connect(func(_index: int) -> void: _show_terrain())
	add_child(_terrain)
	for kind in KINDS:
		_add_label(KINDS[kind])
		var list := ItemList.new()
		list.select_mode = ItemList.SELECT_MULTI
		list.allow_reselect = true
		list.custom_minimum_size = Vector2(260, 110)
		add_child(list)
		_lists[kind] = list
	reload_catalogs()


## Reads the encounter and terrain catalogs. Returns an error text, empty on success.
func reload_catalogs() -> String:
	var catalog := Files.read_array(ENCOUNTERS)
	if not catalog.ok:
		return catalog.error
	_encounters = catalog.data.duplicate()
	_encounters.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(str(a.get("name", "")), str(b.get("name", ""))))
	var previous := _terrain_id()
	_terrain.clear()
	for type in Files.terrain_types():
		_terrain.add_item(MapPicker.terrain_label(type))
		_terrain.set_item_metadata(_terrain.item_count - 1, type)
		if type == previous:
			_terrain.select(_terrain.item_count - 1)
	_show_terrain()
	return ""


## Loads the encounters a region has now; an empty dictionary starts a region without any.
func show_region(encounters_by_terrain: Dictionary) -> void:
	_tables = encounters_by_terrain.duplicate(true)
	_shown_terrain = ""
	_show_terrain()


## The edited encounters of every terrain, keeping the chances of encounters that stay selected.
func encounters_by_terrain() -> Dictionary:
	_store_shown_terrain()
	return _tables.duplicate(true)


func _show_terrain() -> void:
	_store_shown_terrain()
	_shown_terrain = _terrain_id()
	var table: Variant = _tables.get(_shown_terrain, {})
	for kind in KINDS:
		_fill(_lists[kind], table.get(kind, []) if table is Dictionary else [])


func _store_shown_terrain() -> void:
	if _shown_terrain.is_empty():
		return
	var previous: Variant = _tables.get(_shown_terrain, {})
	var table: Dictionary = previous.duplicate(true) if previous is Dictionary else {}
	for kind in KINDS:
		var selected := _selected_ids(_lists[kind])
		table[kind] = selected
		_keep_chances(table, kind + "Chances", selected)
	if not _tables.has(_shown_terrain) and table.travel.is_empty() and table.exploration.is_empty():
		return
	_tables[_shown_terrain] = table


static func _keep_chances(table: Dictionary, key: String, selected: Array) -> void:
	var chances: Variant = table.get(key)
	if chances is not Dictionary:
		return
	for id in chances.keys():
		if not selected.any(func(value: Variant) -> bool: return str(value).nocasecmp_to(str(id)) == 0):
			chances.erase(id)
	if chances.is_empty():
		table.erase(key)


func _fill(list: ItemList, selected: Array) -> void:
	list.clear()
	var known := {}
	for encounter in _encounters:
		var id := str(encounter.get("id", ""))
		if id.is_empty():
			continue
		known[id.to_lower()] = true
		_add_item(list, str(encounter.get("name", id)), id, _contains(selected, id))
	for id in selected:
		if not known.has(str(id).to_lower()):
			_add_item(list, "%s · not in catalog" % id, str(id), true)


func _add_item(list: ItemList, title: String, id: String, selected: bool) -> void:
	list.add_item(title)
	list.set_item_metadata(list.item_count - 1, id)
	if selected:
		list.select(list.item_count - 1, false)


static func _selected_ids(list: ItemList) -> Array:
	var ids: Array = []
	for index in list.get_selected_items():
		ids.append(list.get_item_metadata(index))
	return ids


static func _contains(values: Array, id: String) -> bool:
	return values.any(func(value: Variant) -> bool: return str(value).nocasecmp_to(id) == 0)


func _terrain_id() -> String:
	return str(_terrain.get_item_metadata(_terrain.selected)) if _terrain.selected >= 0 else ""


func _add_label(text: String) -> void:
	var label := Label.new()
	label.text = text
	add_child(label)
