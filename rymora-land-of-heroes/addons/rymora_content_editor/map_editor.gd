@tool
extends HSplitContainer

const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const PlaceEditor = preload("res://addons/rymora_content_editor/place_editor.gd")
const ZoneEditor = preload("res://addons/rymora_content_editor/zone_editor.gd")
const TileEditor = preload("res://addons/rymora_content_editor/tile_editor.gd")
const RegionEditor = preload("res://addons/rymora_content_editor/region_editor.gd")
const TileEncounterEditor = preload("res://addons/rymora_content_editor/tile_encounter_editor.gd")
const AutoSave = preload("res://addons/rymora_content_editor/auto_save.gd")

var _map := MapPicker.new()
var _places := PlaceEditor.new(_map)
var _zones := ZoneEditor.new(_map)
var _tiles := TileEditor.new(_map, _zones)
var _regions := RegionEditor.new(_map)
var _tile_encounters := TileEncounterEditor.new(_map)
var _editors := TabContainer.new()
var _legend := HFlowContainer.new()
var _opacity_sliders := {}
var _details := Label.new()
var _edit_place := Button.new()
var _selected_cell: Variant = null


func _ready() -> void:
	var left := VBoxContainer.new()
	left.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(left)
	var header := HBoxContainer.new()
	left.add_child(header)
	for layer in MapPicker.LAYERS:
		header.add_child(_opacity_control(layer))
	left.add_child(_legend)
	_map.name = "HexMap"
	_map.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_map.cell_selected.connect(_on_cell_selected)
	left.add_child(_map)
	var footer := HBoxContainer.new()
	left.add_child(footer)
	_details.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_details.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	footer.add_child(_details)
	_edit_place.text = "Edit place"
	_edit_place.pressed.connect(_open_selected_place)
	footer.add_child(_edit_place)

	_editors.custom_minimum_size.x = 440
	add_child(_editors)
	_places.name = "Places"
	_zones.name = "Hazard"
	_regions.name = "Regions"
	_tiles.name = "Terrain"
	_tile_encounters.name = "Tile encounters"
	_zones.map_changed.connect(_refresh_zones)
	_places.places_changed.connect(_refresh_details)
	_tiles.map_changed.connect(func() -> void:
		_zones.reload_data()
		_places.reload_data()
	)
	_tiles.operation_changed.connect(_update_map_editing)
	_tiles.terrain_changed.connect(func() -> void:
		_places.refresh_map_details()
		_refresh_details()
	)
	_regions.region_changed.connect(func() -> void:
		_places.refresh_map_details()
		_refresh_zones()
	)
	_places.place_position_selected.connect(func(cell: Vector2i) -> void:
		if not _editing_zones():
			_inspect_cell(cell)
	)
	_editors.add_child(_zones)
	_editors.add_child(_places)
	_editors.add_child(_regions)
	_editors.add_child(_tiles)
	_editors.add_child(_tile_encounters)
	_editors.current_tab = _editors.get_tab_idx_from_control(_places)
	_editors.tab_changed.connect(_on_editor_changed)
	_refresh_details()


func _opacity_control(layer: String) -> Control:
	var control := VBoxContainer.new()
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var title := Label.new()
	title.text = "%s opacity" % layer.capitalize()
	control.add_child(title)
	var row := HBoxContainer.new()
	control.add_child(row)
	var slider := HSlider.new()
	slider.name = "%sOpacity" % layer.capitalize()
	slider.max_value = 100
	slider.step = 1
	slider.value = _map.layer_opacity(layer) * 100.0
	slider.custom_minimum_size.x = 80
	slider.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(slider)
	_opacity_sliders[layer] = slider
	var percentage := Label.new()
	percentage.custom_minimum_size.x = 48
	percentage.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	percentage.text = "%d%%" % int(slider.value)
	row.add_child(percentage)
	slider.value_changed.connect(func(value: float) -> void:
		_map.set_layer_opacity(layer, value / 100.0)
		percentage.text = "%d%%" % int(value)
	)
	return control


func reload_data() -> void:
	_zones.reload_data()
	_places.reload_data()
	_tiles.reload_data()
	_regions.reload_data()
	_tile_encounters.reload_data()
	_update_map_editing()
	_refresh_details()


func _editing_zones() -> bool:
	return _editors.get_current_tab_control() == _zones


func _update_map_editing() -> void:
	var active_tab := _editors.get_current_tab_control()
	_map.set_terrain_candidates_visible(active_tab == _tiles and _tiles.can_add_terrain())
	_map.drag_paint_enabled = active_tab in [_zones, _regions, _tiles]


func _on_editor_changed(_index: int) -> void:
	AutoSave.flush_all(get_tree())
	_places.stop_choosing_position()
	var showing_regions := _editors.get_current_tab_control() == _regions
	_map.set_region_highlight_enabled(showing_regions)
	if showing_regions and _map.layer_opacity("region") == 0.0:
		_opacity_sliders.region.value = 100
	_refresh_zones()
	if showing_regions:
		_regions.reload_data()
	if _editors.get_current_tab_control() == _tiles:
		_tiles.reload_data()
	_update_map_editing()
	if not _editing_zones():
		_places.refresh_map_details()
	_refresh_details()


func _on_cell_selected(cell: Vector2i) -> void:
	if _editors.get_current_tab_control() == _regions:
		_regions.paint_cell(cell)
		_inspect_cell(cell)
		return
	if _editors.get_current_tab_control() == _tiles:
		if _map.is_candidate(cell):
			_tiles.add_cell(cell)
		else:
			_tiles.paint_cell(cell)
		if not _map.cell_info(cell).is_empty():
			_inspect_cell(cell)
		return
	if _editors.get_current_tab_control() == _tile_encounters:
		if not _map.cell_info(cell).is_empty() and _tile_encounters.select_cell(cell):
			_inspect_cell(cell)
		return
	if _editing_zones():
		_zones.paint_cell(cell)
	else:
		_places.select_map_cell(cell)
	_inspect_cell(cell)


func _inspect_cell(cell: Vector2i) -> void:
	_selected_cell = cell
	_map.select_cell(cell)
	_refresh_details()


func _open_selected_place() -> void:
	if _selected_cell is Vector2i:
		_editors.current_tab = _editors.get_tab_idx_from_control(_places)
		_places.select_map_cell(_selected_cell)


func _refresh_details() -> void:
	var cell: Variant = _selected_cell
	var info := _map.cell_info(cell) if cell is Vector2i else {}
	_details.text = "" if info.is_empty() else _map.describe_cell(cell)
	_edit_place.visible = _editing_zones() and not info.get("place", {}).is_empty()


func _refresh_zones() -> void:
	for child in _legend.get_children():
		_legend.remove_child(child)
		child.queue_free()
	if _editors.get_current_tab_control() == _tiles:
		_refresh_details()
		return
	var showing_regions := _editors.get_current_tab_control() == _regions
	var entries: Array = _regions.regions() if showing_regions else _zones.zones()
	for zone in entries:
		var entry := HBoxContainer.new()
		var swatch := ColorRect.new()
		swatch.color = Color.from_string(str(zone.get("color", "")), Color.DIM_GRAY)
		swatch.custom_minimum_size = Vector2(12, 12)
		swatch.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		entry.add_child(swatch)
		var label := Label.new()
		label.text = str(zone.get("name", "")) if showing_regions else str(int(zone.get("level", 1)))
		entry.add_child(label)
		_legend.add_child(entry)
	_refresh_details()
