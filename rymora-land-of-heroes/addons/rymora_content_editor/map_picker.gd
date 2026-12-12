@tool
extends Control

signal cell_selected(cell: Vector2i)

const MAP_SCENE := "res://scenes/bootstrap.tscn"
const BACKGROUND := Color(0.10, 0.11, 0.12)
const SELECTED := Color(0.99, 0.81, 0.42)
const HAZARD_MARKER_RATIO := 0.5
const LAYERS := ["terrain", "hazard", "region"]
const DEFAULT_OPACITIES := {"terrain": 1.0, "hazard": 1.0, "region": 0.0}
const WORLD_NEIGHBORS := [Vector2i(1, 0), Vector2i(1, -1), Vector2i(0, -1),
	Vector2i(-1, 0), Vector2i(-1, 1), Vector2i(0, 1)]
const TERRAIN_LABELS := {
	"Plain": "Plain", "Forest": "Forest", "Mountain": "Mountain", "Mine": "Mine",
	"Building": "Building", "Wall": "Wall", "Desert": "Desert", "Jungle": "Jungle",
	"Swamp": "Swamp", "Snow": "Snow", "Water": "Water", "Ice": "Ice",
	"Hills": "Hills", "Road": "Road", "Place": "Place", "Volcano": "Volcano",
	"Peak": "Peak", "DenseForest": "Dense forest", "Marsh": "Marsh", "Trail": "Trail",
	"Caatinga": "Caatinga",
}

var _cells: Dictionary = {}
var _candidates: Dictionary = {}
var _expanded_bounds := Rect2()
var _terrain_candidates_visible := false
var _places: Dictionary = {}
var _outline := PackedVector2Array()
var _bounds := Rect2()
var _selected_cell: Variant = null
var _hovered_cell: Variant = null
var _opacities := DEFAULT_OPACITIES.duplicate()
var _region_highlight_enabled := false
var _highlighted_region := ""
var _region_labels: Array = []
var _region_labels_stale := true
var drag_paint_enabled := false


func _ready() -> void:
	custom_minimum_size = Vector2(240, 255)
	mouse_filter = Control.MOUSE_FILTER_STOP
	clip_contents = true
	resized.connect(queue_redraw)
	mouse_exited.connect(_clear_hover)


func load_map(terrain_entries: Array, region_entries: Array, zone_entries: Array) -> String:
	var scene := ResourceLoader.load(MAP_SCENE, "PackedScene", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene
	if scene == null:
		return "Couldn't load the saved map."
	var world := scene.instantiate()
	if world == null:
		return "Couldn't read the saved map's layers."
	var terrain_layer := world.get_node_or_null("TerrainLayer") as TileMapLayer
	var region_layer := world.get_node_or_null("RegionLayer") as TileMapLayer
	var zone_layer := world.get_node_or_null("ZoneLayer") as TileMapLayer
	if terrain_layer == null or terrain_layer.tile_set == null or region_layer == null:
		world.free()
		return "The saved map needs the TerrainLayer and RegionLayer layers."

	var terrain_atlas := _index_atlas(terrain_entries)
	var region_atlas := _index_atlas(region_entries)
	var zone_atlas := _index_atlas(zone_entries)
	var additional := preload("res://addons/rymora_content_editor/content_files.gd").read_array("res://assets/data/world/additional_tiles.json")
	var extra_zones: Dictionary = {}
	var additional_cells: Dictionary = {}
	if not additional.ok or zone_layer == null:
		world.free()
		return additional.error if not additional.ok else "The map needs the ZoneLayer layer."
	for tile in additional.data:
		if tile is not Dictionary or not tile.has("x") or not tile.has("y"):
			world.free()
			return "There is an invalid additional terrain."
		var cell := Vector2i(int(tile.x), int(tile.y))
		var terrain := _find_entry(terrain_entries, "type", str(tile.get("terrain", "")))
		var region_id := str(tile.get("region", "")) if tile.get("region") != null else ""
		var zone_id := str(tile.get("zone", "")) if tile.get("zone") != null else ""
		var region := _find_entry(region_entries, "id", region_id)
		var zone := _find_entry(zone_entries, "id", zone_id)
		if terrain_layer.get_cell_source_id(cell) != -1 or terrain.is_empty() or (not region_id.is_empty() and region.is_empty()) or (not zone_id.is_empty() and zone.is_empty()):
			world.free()
			return "Invalid or duplicate additional terrain at (%d, %d)." % [cell.x, cell.y]
		terrain_layer.set_cell(cell, int(terrain.get("sourceId", 0)), Vector2i(int(terrain.atlasX), int(terrain.atlasY)))
		additional_cells[cell] = true
		if not region.is_empty():
			region_layer.set_cell(cell, 0, Vector2i(int(region.atlasX), int(region.atlasY)))
		if not zone.is_empty():
			extra_zones[cell] = zone
	var cleared_regions: Dictionary = {}
	for spec in [
		{"path": "res://assets/data/world/terrain_overrides.json", "layer": terrain_layer, "entries": terrain_entries, "key": "type", "field": "terrain"},
		{"path": "res://assets/data/world/region_overrides.json", "layer": region_layer, "entries": region_entries, "key": "id", "field": "region"}]:
		var snapshot: Dictionary = preload("res://addons/rymora_content_editor/content_files.gd").read_array(spec.path)
		if not snapshot.ok:
			world.free()
			return snapshot.error
		var seen: Dictionary = {}
		for override in snapshot.data:
			if override is not Dictionary or not override.has("x") or not override.has("y"):
				world.free()
				return "There is an invalid terrain in %s." % spec.path.get_file()
			var position := Vector2i(int(override.x), int(override.y))
			var wanted := str(override.get(spec.field, "")) if override.get(spec.field) != null else ""
			var definition := _find_entry(spec.entries, spec.key, wanted)
			var clears_region: bool = spec.field == "region" and wanted.is_empty()
			if terrain_layer.get_cell_source_id(position) == -1 or seen.has(position) or (definition.is_empty() and not clears_region):
				world.free()
				return "Invalid or duplicate terrain in %s." % spec.path.get_file()
			seen[position] = true
			if clears_region:
				spec.layer.erase_cell(position)
				cleared_regions[position] = true
				continue
			spec.layer.set_cell(position, int(definition.get("sourceId", 0)), Vector2i(int(definition.atlasX), int(definition.atlasY)))
	var painted: Dictionary = {}
	for zone in zone_entries:
		if zone is not Dictionary or zone.get("cells", []) is not Array:
			world.free()
			return "A zone's cell list is invalid."
		for position in zone.get("cells", []):
			if position is not Dictionary or not position.has("x") or not position.has("y"):
				world.free()
				return "A zone has an invalid cell."
			var painted_cell := Vector2i(int(position.x), int(position.y))
			if painted.has(painted_cell):
				world.free()
				return "More than one zone is assigned to the same terrain."
			painted[painted_cell] = zone
	var half_tile := Vector2(terrain_layer.tile_set.tile_size) / 2.0
	var blocked_snapshot := preload("res://addons/rymora_content_editor/content_files.gd").read_array("res://assets/data/world/blocked_tiles.json")
	if not blocked_snapshot.ok:
		world.free()
		return blocked_snapshot.error
	var blocked: Dictionary = {}
	for entry in blocked_snapshot.data:
		if entry is not Dictionary or not entry.has("x") or not entry.has("y"):
			world.free()
			return "There is an invalid block."
		var position := Vector2i(int(entry.x), int(entry.y))
		if blocked.has(position) or terrain_layer.get_cell_source_id(position) == -1:
			world.free()
			return "There is a duplicate block or one outside the map."
		blocked[position] = true
	var cells: Dictionary = {}
	var bounds := Rect2()
	for cell in terrain_layer.get_used_cells():
		var terrain: Dictionary = terrain_atlas.get(terrain_layer.get_cell_atlas_coords(cell), {})
		var region: Dictionary = region_atlas.get(region_layer.get_cell_atlas_coords(cell), {})
		if terrain.is_empty() or (region.is_empty() and not additional_cells.has(cell) and not cleared_regions.has(cell)):
			world.free()
			return "Terrain or region not set at (%d, %d)." % [cell.x, cell.y]
		var center := terrain_layer.map_to_local(cell)
		var area := Rect2(center - half_tile, half_tile * 2.0)
		bounds = area if cells.is_empty() else bounds.merge(area)
		var zone: Dictionary = {}
		if not zone_entries.is_empty():
			if zone_layer == null:
				world.free()
				return "The saved map needs the ZoneLayer layer."
			zone = painted.get(cell, extra_zones.get(cell, zone_atlas.get(zone_layer.get_cell_atlas_coords(cell), {})))
			if zone.is_empty() and not additional_cells.has(cell):
				world.free()
				return "Zone not set on terrain (%d, %d)." % [cell.x, cell.y]
		cells[cell] = {"center": center, "terrain": terrain, "region": region, "zone": zone, "blocked": blocked.has(cell)}
	for cell in painted:
		if not cells.has(cell):
			world.free()
			return "A zone has a terrain outside the map (%d, %d)." % [cell.x, cell.y]
	var candidates: Dictionary = {}
	var expanded := bounds
	for cell in cells:
		for neighbor in terrain_layer.get_surrounding_cells(cell):
			if not cells.has(neighbor) and not candidates.has(neighbor) and _has_world_neighbor(neighbor, cells):
				var center := terrain_layer.map_to_local(neighbor)
				candidates[neighbor] = center
				expanded = expanded.merge(Rect2(center - half_tile, half_tile * 2.0))
	world.free()
	if cells.is_empty():
		return "TerrainLayer has no terrain in the saved map."

	_cells = cells
	_region_labels_stale = true
	_candidates = candidates
	_expanded_bounds = expanded
	_bounds = bounds
	_outline = PackedVector2Array([
		Vector2(0, -half_tile.y), Vector2(half_tile.x, -half_tile.y / 2),
		Vector2(half_tile.x, half_tile.y / 2), Vector2(0, half_tile.y),
		Vector2(-half_tile.x, half_tile.y / 2), Vector2(-half_tile.x, -half_tile.y / 2),
	])
	_update_place_cells()
	return ""


func cell_info(cell: Vector2i) -> Dictionary:
	return _cells.get(cell, {})


func used_cells() -> Array:
	return _cells.keys()


func set_terrain_candidates_visible(value: bool) -> void:
	if _terrain_candidates_visible != value:
		_terrain_candidates_visible = value
		_clear_hover()


func is_candidate(cell: Vector2i) -> bool:
	return _candidates.has(cell)


func set_layer_opacity(layer: String, amount: float) -> void:
	_opacities[layer] = clampf(amount, 0.0, 1.0)
	queue_redraw()


func layer_opacity(layer: String) -> float:
	return _opacities[layer]


func set_region_highlight_enabled(enabled: bool) -> void:
	_region_highlight_enabled = enabled
	queue_redraw()


func set_highlighted_region(region_id: String) -> void:
	_highlighted_region = region_id
	queue_redraw()


func _is_highlighted_region(info: Dictionary) -> bool:
	return _region_highlight_enabled and not _highlighted_region.is_empty() and str(info.region.get("id", "")).nocasecmp_to(_highlighted_region) == 0


func set_cell_zone(cell: Vector2i, zone: Dictionary) -> void:
	if _cells.has(cell):
		_cells[cell].zone = zone
		queue_redraw()


func set_cell_region(cell: Vector2i, region: Dictionary) -> void:
	if _cells.has(cell):
		_cells[cell].region = region
		_region_labels_stale = true
		queue_redraw()


## Replaces the stored copy of every region with its current catalog entry.
func refresh_regions(entries: Array) -> void:
	var by_id := {}
	for entry in entries:
		by_id[str(entry.id).to_lower()] = entry
	for cell in _cells:
		var current: Dictionary = _cells[cell].region
		if by_id.has(str(current.get("id", "")).to_lower()):
			_cells[cell].region = by_id[str(current.id).to_lower()]
	_region_labels_stale = true
	queue_redraw()


## Maps each region id to the ids of the regions that touch it.
func region_adjacency() -> Dictionary:
	var touching := {}
	for cell in _cells:
		var id := _region_id(cell)
		for offset in WORLD_NEIGHBORS:
			var neighbor_id := _region_id(cell + offset)
			if not id.is_empty() and not neighbor_id.is_empty() and neighbor_id != id:
				touching[id] = touching.get(id, {})
				touching[id][neighbor_id] = true
	var adjacency := {}
	for id in touching:
		adjacency[id] = touching[id].keys()
	return adjacency


func _region_id(cell: Vector2i) -> String:
	return str(_cells.get(cell, {}).get("region", {}).get("id", ""))


## One entry per connected stretch of a region: its name and the cell nearest to its middle.
func _region_label_anchors() -> Array:
	if not _region_labels_stale:
		return _region_labels
	_region_labels = []
	var visited := {}
	for start in _cells:
		if visited.has(start) or _region_id(start).is_empty():
			continue
		var stretch := _connected_stretch(start)
		for cell in stretch:
			visited[cell] = true
		_region_labels.append({"name": str(_cells[start].region.get("name", "")), "center": _middle_cell_center(stretch)})
	_region_labels_stale = false
	return _region_labels


func _connected_stretch(start: Vector2i) -> Array:
	var id := _region_id(start)
	var stretch: Array = [start]
	var seen := {start: true}
	var index := 0
	while index < stretch.size():
		for offset in WORLD_NEIGHBORS:
			var neighbor: Vector2i = stretch[index] + offset
			if not seen.has(neighbor) and _region_id(neighbor) == id:
				seen[neighbor] = true
				stretch.append(neighbor)
		index += 1
	return stretch


func _middle_cell_center(stretch: Array) -> Vector2:
	var sum := Vector2.ZERO
	for cell in stretch:
		sum += _cells[cell].center
	var average := sum / stretch.size()
	var nearest: Vector2 = _cells[stretch[0]].center
	for cell in stretch:
		var center: Vector2 = _cells[cell].center
		if center.distance_squared_to(average) < nearest.distance_squared_to(average):
			nearest = center
	return nearest


func set_cell_terrain(cell: Vector2i, terrain: Dictionary) -> void:
	if _cells.has(cell):
		_cells[cell].terrain = terrain
		queue_redraw()


func set_cell_blocked(cell: Vector2i, blocked: bool) -> void:
	if _cells.has(cell):
		_cells[cell].blocked = blocked
		queue_redraw()


static func terrain_label(terrain_type: String) -> String:
	return TERRAIN_LABELS.get(terrain_type, terrain_type)


static func has_custom_entries(place: Dictionary, keys: Array[String]) -> bool:
	for field in place:
		for key in keys:
			if str(field).nocasecmp_to(key) == 0 and place[field] is Array and not place[field].is_empty():
				return true
	return false


func set_places(places: Array) -> void:
	_places.clear()
	for place in places:
		if place is not Dictionary or place.get("id") is not String or place.get("name") is not String:
			continue
		var x: Variant = place.get("x")
		var y: Variant = place.get("y")
		if (x is int or x is float) and (y is int or y is float):
			_places[Vector2i(int(x), int(y))] = place
	_update_place_cells()


func _update_place_cells() -> void:
	for cell in _cells:
		_cells[cell].place = _places.get(cell, {})
	queue_redraw()


func select_cell(cell: Variant) -> void:
	_selected_cell = cell
	queue_redraw()


func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO, size), BACKGROUND)
	if _cells.is_empty():
		return
	var map_transform := _map_transform()
	if _terrain_candidates_visible:
		for cell in _candidates:
			var border := _tile_polygon(_candidates[cell], map_transform)
			draw_colored_polygon(border, Color(0.28, 0.3, 0.32, 0.7))
			border.append(border[0])
			draw_polyline(border, Color(0.6, 0.62, 0.64), 1.0, true)
	var marker_radius := _hazard_marker_radius(map_transform)
	for cell in _cells:
		var info: Dictionary = _cells[cell]
		var terrain: Dictionary = info.terrain
		var center: Vector2 = info.center
		var fill := BACKGROUND.lerp(Color.from_string(str(terrain.get("color", "")), Color.DIM_GRAY), _opacities.terrain)
		var region: Dictionary = info.region
		if not region.is_empty():
			fill = fill.lerp(Color.from_string(str(region.get("color", "")), Color.DIM_GRAY), _opacities.region)
		var highlighted := _is_highlighted_region(info)
		if _region_highlight_enabled and not _highlighted_region.is_empty() and not highlighted:
			fill = fill.darkened(0.35)
		if cell == _hovered_cell:
			fill = fill.lightened(0.17)
		var polygon := _tile_polygon(center, map_transform)
		draw_colored_polygon(polygon, fill)
		polygon.append(polygon[0])
		draw_polyline(polygon, Color.WHITE if highlighted else BACKGROUND, 2.0 if highlighted else 1.0, true)
		var zone: Dictionary = info.zone
		if not zone.is_empty():
			var zone_color := Color.from_string(str(zone.get("color", "")), Color.DIM_GRAY)
			zone_color.a = _opacities.hazard
			draw_circle(map_transform * center, marker_radius, zone_color, true, -1.0, true)
		if info.get("blocked", false):
			var middle := map_transform * center
			draw_line(middle + Vector2(-7, -7), middle + Vector2(7, 7), Color.BLACK, 3.0, true)
			draw_line(middle + Vector2(7, -7), middle + Vector2(-7, 7), Color.BLACK, 3.0, true)

	if _cells.has(_selected_cell):
		var polygon := _tile_polygon(_cells[_selected_cell].center, map_transform)
		polygon.append(polygon[0])
		draw_polyline(polygon, SELECTED, 2.0, true)

	var font := get_theme_default_font()
	var font_size := get_theme_default_font_size()
	if _opacities.region > 0.0:
		_draw_region_names(map_transform, font, font_size)
	var label_rects: Array[Rect2] = []
	var markers := PackedVector2Array()
	for cell in _places:
		if not _cells.has(cell):
			continue
		var center: Vector2 = map_transform * _cells[cell].center
		markers.append(center)
		var title: String = _places[cell].name
		var label_width := minf(font.get_string_size(title, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x + 12, size.x)
		var label_size := Vector2(label_width, font.get_height(font_size) + 4)
		var x := clampf(center.x - label_size.x / 2, 0, size.x - label_size.x)
		for y in [center.y + 7, center.y - 7 - label_size.y]:
			var rect := Rect2(Vector2(x, y), label_size)
			if not Rect2(Vector2.ZERO, size).encloses(rect) or label_rects.any(func(other: Rect2) -> bool: return other.intersects(rect)):
				continue
			draw_rect(rect, BACKGROUND)
			var baseline := rect.position + Vector2(6, 2 + font.get_ascent(font_size))
			draw_string(font, baseline, title, HORIZONTAL_ALIGNMENT_LEFT, label_width - 12, font_size, SELECTED)
			label_rects.append(rect)
			break
	for center in markers:
		draw_circle(center, 5.0, BACKGROUND, true, -1.0, true)
		draw_circle(center, 3.0, SELECTED, true, -1.0, true)


func _draw_region_names(map_transform: Transform2D, font: Font, font_size: int) -> void:
	var text_color := Color(Color.WHITE, _opacities.region)
	var outline_color := Color(BACKGROUND, _opacities.region)
	var half_line := (font.get_ascent(font_size) - font.get_descent(font_size)) / 2.0
	for label in _region_label_anchors():
		var width := font.get_string_size(label.name, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x
		var middle: Vector2 = map_transform * label.center
		var origin := Vector2(clampf(middle.x - width / 2.0, 0.0, maxf(size.x - width, 0.0)), middle.y + half_line)
		draw_string_outline(font, origin, label.name, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, 4, outline_color)
		draw_string(font, origin, label.name, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, text_color)


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		var cell: Variant = _cell_at(event.position)
		if cell != _hovered_cell:
			_hovered_cell = cell
			mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND if cell != null else Control.CURSOR_ARROW
			queue_redraw()
			if drag_paint_enabled and (event.button_mask & MOUSE_BUTTON_MASK_LEFT) != 0 and cell is Vector2i and _cells.has(cell):
				cell_selected.emit(cell)
				accept_event()
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		var cell: Variant = _cell_at(event.position)
		if cell is Vector2i:
			cell_selected.emit(cell)
			accept_event()


func _get_tooltip(at_position: Vector2) -> String:
	var cell: Variant = _cell_at(at_position)
	return describe_cell(cell) if cell is Vector2i else ""


func describe_cell(cell: Vector2i) -> String:
	var info := cell_info(cell)
	if info.is_empty():
		return ""
	var parts := PackedStringArray()
	if info.get("blocked", false):
		parts.append("Blocked")
	var place: Dictionary = info.place
	if not place.is_empty():
		var level: Variant = place.get("level")
		var suffix := " (own level %d)" % int(level) if level is int or level is float else ""
		parts.append(str(place.name) + suffix)
	var zone: Dictionary = info.zone
	if not zone.is_empty():
		parts.append("Hazard %d" % int(zone.get("level", 1)))
	else:
		parts.append("Hazard not set")
	parts.append("Region %s" % info.region.name if not info.region.is_empty() else "Region not set")
	parts.append(terrain_label(str(info.terrain.get("type", ""))))
	parts.append("(%d, %d)" % [cell.x, cell.y])
	return " · ".join(parts)


func _clear_hover() -> void:
	_hovered_cell = null
	mouse_default_cursor_shape = Control.CURSOR_ARROW
	queue_redraw()


func _cell_at(at_position: Vector2) -> Variant:
	if _cells.is_empty():
		return null
	var point: Vector2 = _map_transform().affine_inverse() * at_position
	for cell in _cells:
		var center: Vector2 = _cells[cell].center
		if Geometry2D.is_point_in_polygon(point - center, _outline):
			return cell
	if _terrain_candidates_visible:
		for cell in _candidates:
			if Geometry2D.is_point_in_polygon(point - _candidates[cell], _outline):
				return cell
	return null


func _map_transform() -> Transform2D:
	var room := (size - Vector2(18, 18)).max(Vector2.ONE)
	var bounds := _expanded_bounds if _terrain_candidates_visible else _bounds
	var fit := minf(room.x / bounds.size.x, room.y / bounds.size.y)
	var origin := size / 2 - bounds.get_center() * fit
	return Transform2D(Vector2(fit, 0), Vector2(0, fit), origin)


func _hazard_marker_radius(map_transform: Transform2D) -> float:
	var inradius := INF
	for index in _outline.size():
		var edge_middle := (_outline[index] + _outline[(index + 1) % _outline.size()]) / 2
		inradius = minf(inradius, edge_middle.length())
	return inradius * map_transform.get_scale().x * HAZARD_MARKER_RATIO


func _tile_polygon(center: Vector2, map_transform: Transform2D) -> PackedVector2Array:
	var polygon := PackedVector2Array()
	for point in _outline:
		polygon.append(map_transform * (center + point))
	return polygon


func _index_atlas(entries: Array) -> Dictionary:
	var atlas: Dictionary = {}
	for entry in entries:
		if entry is Dictionary and entry.has("atlasX") and entry.has("atlasY"):
			atlas[Vector2i(int(entry.atlasX), int(entry.atlasY))] = entry
	return atlas


static func _find_entry(entries: Array, key: String, value: String) -> Dictionary:
	for entry in entries:
		if entry is Dictionary and str(entry.get(key, "")).nocasecmp_to(value) == 0:
			return entry
	return {}


static func _has_world_neighbor(cell: Vector2i, cells: Dictionary) -> bool:
	for offset in WORLD_NEIGHBORS:
		if cells.has(cell + offset):
			return true
	return false
