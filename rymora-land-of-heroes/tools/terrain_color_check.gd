extends SceneTree

const MapEditor = preload("res://addons/rymora_content_editor/map_editor.gd")
const TERRAIN := "Building"
const PREVIEW_COLOR := Color("#123456")
var failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var editor = MapEditor.new()
	root.add_child(editor)
	var tiles = editor._tiles
	var config = tiles._config
	var map = tiles._map
	var terrain: Dictionary = {}
	for entry in tiles._terrain_entries:
		if entry.type == TERRAIN: terrain = entry
	_check(not terrain.is_empty(), "%s terrain is in the catalog" % TERRAIN)
	var cell := Vector2i(1000, 1000)
	map._cells[cell] = {"center": Vector2.ZERO, "terrain": terrain, "region": {}, "zone": {}}
	_check(config.select_terrain(TERRAIN), "Terrain can be selected")

	config._color.color_changed.emit(PREVIEW_COLOR)
	_check(map.cell_info(cell).terrain.color == "#123456", "Changing the color updates the map before saving")
	_check(tiles._terrain_entries.any(func(entry: Dictionary) -> bool: return entry.type == TERRAIN and entry.color == terrain.color), "Unsaved color stays out of the catalog")

	config._discard_terrain()
	_check(map.cell_info(cell).terrain.color == terrain.color, "Discarding restores the saved color on the map")
	quit(1 if failed else 0)


func _check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
