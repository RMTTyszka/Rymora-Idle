@tool
extends VBoxContainer

signal map_changed
signal adding_changed(enabled: bool)
signal terrain_changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const TerrainConfigEditor = preload("res://addons/rymora_content_editor/terrain_config_editor.gd")
const ZoneEditor = preload("res://addons/rymora_content_editor/zone_editor.gd")
const TILES := "res://assets/data/world/additional_tiles.json"
const TERRAIN := Files.TERRAIN_TILES
const TERRAIN_OVERRIDES := "res://assets/data/world/terrain_overrides.json"
const BLOCKED := "res://assets/data/world/blocked_tiles.json"

var _map: MapPicker
var _zones_editor: Control
var _terrain := ItemList.new()
var _add_mode := CheckButton.new()
var _operation := OptionButton.new()
var _status := Label.new()
var _tiles := {}
var _terrain_snapshot := {}
var _blocked_snapshot := {}
var _terrain_entries: Array = []
var _config: TerrainConfigEditor


func _init(map: MapPicker, zones_editor: Control) -> void:
	_map = map
	_zones_editor = zones_editor
	_config = TerrainConfigEditor.new(map)


func _ready() -> void:
	var terrain_label := Label.new()
	terrain_label.text = "Terrain"
	add_child(terrain_label)
	_terrain.icon_mode = ItemList.ICON_MODE_TOP
	_terrain.max_columns = 4
	_terrain.fixed_icon_size = Vector2i(52, 52)
	_terrain.fixed_column_width = 75
	_terrain.custom_minimum_size.y = 210
	_terrain.item_selected.connect(_on_terrain_selected)
	add_child(_terrain)
	_operation.add_item("Block terrain", 1)
	_operation.add_item("Unblock terrain", 2)
	_operation.add_item("Paint terrain", 0)
	_operation.select(_operation.get_item_index(0))
	add_child(_operation)
	_add_mode.text = "Add terrain"
	_add_mode.toggled.connect(func(enabled: bool) -> void:
		adding_changed.emit(enabled)
	)
	add_child(_add_mode)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_status)
	_config.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_config.terrain_saved.connect(_on_terrain_saved)
	_config.terrain_previewed.connect(_show_terrain_on_map)
	_config.region_saved.connect(_on_region_saved)
	add_child(_config)
	reload_data()


func reload_data() -> void:
	var terrain := Files.read_array(TERRAIN)
	_tiles = Files.read_array(TILES)
	_terrain_snapshot = Files.read_array(TERRAIN_OVERRIDES)
	_blocked_snapshot = Files.read_array(BLOCKED)
	for catalog in [terrain, _tiles, _terrain_snapshot, _blocked_snapshot]:
		if not catalog.ok:
			_status.text = catalog.error
			_add_mode.disabled = true
			return
	_terrain_entries = terrain.data
	_fill_terrain()
	_config.reload_data()
	_config.select_terrain(str(_selected_terrain().get("type", "")))
	_add_mode.disabled = _terrain.item_count == 0


func add_cell(cell: Vector2i) -> void:
	if not _add_mode.button_pressed or not _map.is_candidate(cell):
		return
	if _zones_editor.has_pending_changes():
		_status.text = "Save or discard the hazard changes before adding terrain."
		return
	var updated: Array = _tiles.data.duplicate(true)
	updated.append({"x": cell.x, "y": cell.y, "terrain": _selected_terrain().get("type", "")})
	var error := Files.save_array(TILES, updated, _tiles.source)
	if not error.is_empty():
		_status.text = error
		return
	_tiles = Files.read_array(TILES)
	map_changed.emit()
	_status.text = "Terrain (%d, %d) added." % [cell.x, cell.y]


func stop_adding() -> void:
	_add_mode.button_pressed = false


func paint_cell(cell: Vector2i) -> void:
	var info: Dictionary = _map.cell_info(cell)
	if _operation.get_selected_id() != 0:
		_paint_blocked(cell, info, _operation.get_selected_id() == 1)
		return
	var terrain := _selected_terrain()
	if info.is_empty() or terrain.is_empty(): return
	if str(info.terrain.get("type", "")) == str(terrain.type): return
	var place: Dictionary = info.place
	if not place.is_empty():
		if not terrain.get("isWalkable", false):
			_status.text = "The place must stay on walkable terrain."
			return
	var updated: Array = _terrain_snapshot.data.duplicate(true)
	for index in range(updated.size() - 1, -1, -1):
		if int(updated[index].x) == cell.x and int(updated[index].y) == cell.y: updated.remove_at(index)
	updated.append({"x": cell.x, "y": cell.y, "terrain": terrain.type})
	var error := Files.save_array(TERRAIN_OVERRIDES, updated, _terrain_snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_terrain_snapshot = Files.read_array(TERRAIN_OVERRIDES)
	_map.set_cell_terrain(cell, terrain)
	_status.text = "Terrain applied at (%d, %d)." % [cell.x, cell.y]
	terrain_changed.emit()


func _paint_blocked(cell: Vector2i, info: Dictionary, blocked: bool) -> void:
	if info.is_empty() or info.get("blocked", false) == blocked:
		return
	if blocked and not info.place.is_empty():
		_status.text = "A terrain with a place can't be blocked."
		return
	var updated: Array = _blocked_snapshot.data.duplicate(true)
	for index in range(updated.size() - 1, -1, -1):
		if int(updated[index].x) == cell.x and int(updated[index].y) == cell.y:
			updated.remove_at(index)
	if blocked:
		updated.append({"x": cell.x, "y": cell.y})
	var error := Files.save_array(BLOCKED, updated, _blocked_snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_blocked_snapshot = Files.read_array(BLOCKED)
	_map.set_cell_blocked(cell, blocked)
	terrain_changed.emit()


func _fill_terrain() -> void:
	var selected := str(_selected_terrain().get("type", ""))
	_terrain.clear()
	var sorted_entries := _terrain_entries.duplicate()
	sorted_entries.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(MapPicker.terrain_label(str(a.type)), MapPicker.terrain_label(str(b.type))))
	for entry in sorted_entries:
		var texture := ZoneEditor._tile_icon(Color.from_string(str(entry.get("color", "")), Color.DIM_GRAY))
		_terrain.add_item(MapPicker.terrain_label(str(entry.type)), texture)
		_terrain.set_item_metadata(_terrain.item_count - 1, entry)
		_terrain.set_item_tooltip(_terrain.item_count - 1, MapPicker.terrain_label(str(entry.type)))
		if str(entry.type) == selected: _terrain.select(_terrain.item_count - 1)
	if _terrain.get_selected_items().is_empty() and _terrain.item_count > 0: _terrain.select(0)


func _selected_terrain() -> Dictionary:
	var selected := _terrain.get_selected_items()
	return _terrain.get_item_metadata(selected[0]) if not selected.is_empty() else {}


func _on_terrain_selected(index: int) -> void:
	var entry: Dictionary = _terrain.get_item_metadata(index)
	if not _config.select_terrain(str(entry.type)):
		_select_palette(_config.selected_terrain_id())
		_status.text = "Save or discard the changes before switching terrain."
	else:
		_status.text = ""


func _select_palette(id: String) -> void:
	for index in _terrain.item_count:
		if str(_terrain.get_item_metadata(index).get("type", "")) == id:
			_terrain.select(index)
			return


func _on_terrain_saved(entry: Dictionary) -> void:
	for index in _terrain_entries.size():
		if str(_terrain_entries[index].type) == str(entry.type):
			_terrain_entries[index] = entry
	for index in _terrain.item_count:
		if str(_terrain.get_item_metadata(index).get("type", "")) == str(entry.type):
			_terrain.set_item_metadata(index, entry)
	_show_terrain_on_map(entry)


## Shows the terrain's current appearance in the palette and on the map, saved or not.
func _show_terrain_on_map(entry: Dictionary) -> void:
	for index in _terrain.item_count:
		if str(_terrain.get_item_metadata(index).get("type", "")) == str(entry.type):
			_terrain.set_item_icon(index, ZoneEditor._tile_icon(Color.from_string(str(entry.get("color", "")), Color.DIM_GRAY)))
	for cell in _map.used_cells():
		if str(_map.cell_info(cell).terrain.get("type", "")) == str(entry.type):
			_map.set_cell_terrain(cell, entry)
	terrain_changed.emit()


func _on_region_saved(entry: Dictionary) -> void:
	for cell in _map.used_cells():
		if str(_map.cell_info(cell).region.get("id", "")) == str(entry.id):
			_map.set_cell_region(cell, entry)
	terrain_changed.emit()
