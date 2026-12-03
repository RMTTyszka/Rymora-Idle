@tool
extends Control

signal cell_selected(cell: Vector2i)

const MAP_SCENE := "res://scenes/bootstrap.tscn"
const BACKGROUND := Color(0.10, 0.11, 0.12)
const SELECTED := Color(0.99, 0.81, 0.42)
const TERRAIN_LABELS := {
	"Plain": "Planície", "Forest": "Floresta", "Mountain": "Montanha", "Mine": "Mina",
	"City": "Cidade", "Wall": "Muralha", "Desert": "Deserto", "Jungle": "Selva",
	"Swamp": "Pântano", "Snow": "Neve", "Water": "Água", "Ice": "Gelo",
	"Hills": "Colinas", "Road": "Estrada", "Place": "Lugar", "Volcano": "Vulcão",
}

var _cells: Dictionary = {}
var _markers: Dictionary = {}
var _outline := PackedVector2Array()
var _bounds := Rect2()
var _selected_cell: Variant = null
var _hovered_cell: Variant = null
var _show_zones := false
var drag_paint_enabled := false


func _ready() -> void:
	custom_minimum_size = Vector2(240, 255)
	mouse_filter = Control.MOUSE_FILTER_STOP
	clip_contents = true
	resized.connect(queue_redraw)
	mouse_exited.connect(_clear_hover)


func load_map(terrain_entries: Array, region_entries: Array, zone_entries: Array = [], places: Array = []) -> String:
	var scene := ResourceLoader.load(MAP_SCENE, "PackedScene", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene
	if scene == null:
		return "Não foi possível carregar o mapa salvo."
	var world := scene.instantiate()
	if world == null:
		return "Não foi possível ler as camadas do mapa salvo."
	var terrain_layer := world.get_node_or_null("TerrainLayer") as TileMapLayer
	var region_layer := world.get_node_or_null("RegionLayer") as TileMapLayer
	var zone_layer := world.get_node_or_null("ZoneLayer") as TileMapLayer
	if terrain_layer == null or terrain_layer.tile_set == null or region_layer == null:
		world.free()
		return "O mapa salvo precisa das camadas TerrainLayer e RegionLayer."

	var terrain_atlas := _index_atlas(terrain_entries)
	var region_atlas := _index_atlas(region_entries)
	var zone_atlas := _index_atlas(zone_entries)
	var painted: Dictionary = {}
	var place_by_cell: Dictionary = {}
	for place in places:
		if place is Dictionary and place.has("x") and place.has("y"):
			place_by_cell[Vector2i(int(place.x), int(place.y))] = place
	for zone in zone_entries:
		if zone is not Dictionary or zone.get("cells", []) is not Array:
			world.free()
			return "A lista de células de uma zona é inválida."
		for position in zone.get("cells", []):
			if position is not Dictionary or not position.has("x") or not position.has("y"):
				world.free()
				return "Uma zona contém uma célula inválida."
			var painted_cell := Vector2i(int(position.x), int(position.y))
			if painted.has(painted_cell):
				world.free()
				return "Mais de uma zona está atribuída ao mesmo hexágono."
			painted[painted_cell] = zone
	var half_tile := Vector2(terrain_layer.tile_set.tile_size) / 2.0
	var cells: Dictionary = {}
	var bounds := Rect2()
	for cell in terrain_layer.get_used_cells():
		var terrain: Dictionary = terrain_atlas.get(terrain_layer.get_cell_atlas_coords(cell), {})
		var region: Dictionary = region_atlas.get(region_layer.get_cell_atlas_coords(cell), {})
		if terrain.is_empty() or region.is_empty():
			world.free()
			return "Terreno ou região sem definição no hexágono (%d, %d)." % [cell.x, cell.y]
		var center := terrain_layer.map_to_local(cell)
		var area := Rect2(center - half_tile, half_tile * 2.0)
		bounds = area if cells.is_empty() else bounds.merge(area)
		var zone: Dictionary = {}
		if not zone_entries.is_empty():
			if zone_layer == null:
				world.free()
				return "O mapa salvo precisa da camada ZoneLayer."
			zone = painted.get(cell, zone_atlas.get(zone_layer.get_cell_atlas_coords(cell), {}))
			if zone.is_empty():
				world.free()
				return "Zona sem definição no hexágono (%d, %d)." % [cell.x, cell.y]
		cells[cell] = {"center": center, "terrain": terrain, "region": region, "zone": zone, "place": place_by_cell.get(cell, {})}
	for cell in painted:
		if not cells.has(cell):
			world.free()
			return "Uma zona contém hexágono fora do mapa (%d, %d)." % [cell.x, cell.y]
	world.free()
	if cells.is_empty():
		return "TerrainLayer não contém hexágonos no mapa salvo."

	_cells = cells
	_bounds = bounds
	_outline = PackedVector2Array([
		Vector2(0, -half_tile.y), Vector2(half_tile.x, -half_tile.y / 2),
		Vector2(half_tile.x, half_tile.y / 2), Vector2(0, half_tile.y),
		Vector2(-half_tile.x, half_tile.y / 2), Vector2(-half_tile.x, -half_tile.y / 2),
	])
	queue_redraw()
	return ""


func cell_info(cell: Vector2i) -> Dictionary:
	return _cells.get(cell, {})


func used_cells() -> Array:
	return _cells.keys()


func show_zones(enabled: bool) -> void:
	_show_zones = enabled
	queue_redraw()


func set_cell_zone(cell: Vector2i, zone: Dictionary) -> void:
	if _cells.has(cell):
		_cells[cell].zone = zone
		queue_redraw()


static func terrain_label(terrain_type: String) -> String:
	return TERRAIN_LABELS.get(terrain_type, terrain_type)


func set_markers(markers: Dictionary) -> void:
	_markers = markers
	queue_redraw()


func select_cell(cell: Variant) -> void:
	_selected_cell = cell
	queue_redraw()


func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO, size), BACKGROUND)
	if _cells.is_empty():
		return
	var map_transform := _map_transform()
	for cell in _cells:
		var info: Dictionary = _cells[cell]
		var terrain: Dictionary = info.terrain
		var center: Vector2 = info.center
		var visual: Dictionary = info.zone if _show_zones and not info.zone.is_empty() else terrain
		var fill := Color.from_string(str(visual.get("color", "")), Color.DIM_GRAY)
		if cell == _hovered_cell:
			fill = fill.lightened(0.17)
		var polygon := _tile_polygon(center, map_transform)
		draw_colored_polygon(polygon, fill)
		polygon.append(polygon[0])
		draw_polyline(polygon, BACKGROUND, 1.0, true)
		if _markers.has(cell):
			draw_circle(map_transform * center, 4.0, BACKGROUND, true, -1.0, true)
			draw_circle(map_transform * center, 2.5, SELECTED, true, -1.0, true)

	if _cells.has(_selected_cell):
		var polygon := _tile_polygon(_cells[_selected_cell].center, map_transform)
		polygon.append(polygon[0])
		draw_polyline(polygon, SELECTED, 2.0, true)


func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		var cell: Variant = _cell_at(event.position)
		if cell != _hovered_cell:
			_hovered_cell = cell
			mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND if cell != null else Control.CURSOR_ARROW
			queue_redraw()
			if drag_paint_enabled and (event.button_mask & MOUSE_BUTTON_MASK_LEFT) != 0 and cell is Vector2i:
				cell_selected.emit(cell)
				accept_event()
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		var cell: Variant = _cell_at(event.position)
		if cell is Vector2i:
			cell_selected.emit(cell)
			accept_event()


func _get_tooltip(at_position: Vector2) -> String:
	var cell: Variant = _cell_at(at_position)
	if not cell is Vector2i:
		return ""
	var terrain: Dictionary = _cells[cell].terrain
	if _show_zones:
		var info: Dictionary = _cells[cell]
		var place: Dictionary = info.place
		var level: Variant = place.get("level", info.zone.get("level", "?"))
		if level is float and level == floorf(level):
			level = int(level)
		return "%s · %s · Nível %s · (%d, %d)" % [info.region.get("name", ""), info.zone.get("name", ""), level, cell.x, cell.y]
	var marker := str(_markers.get(cell, terrain_label(str(terrain.get("type", "")))))
	return "%s · (%d, %d)" % [marker, cell.x, cell.y]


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
	return null


func _map_transform() -> Transform2D:
	var room := (size - Vector2(18, 18)).max(Vector2.ONE)
	var fit := minf(room.x / _bounds.size.x, room.y / _bounds.size.y)
	var origin := size / 2 - _bounds.get_center() * fit
	return Transform2D(Vector2(fit, 0), Vector2(0, fit), origin)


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
