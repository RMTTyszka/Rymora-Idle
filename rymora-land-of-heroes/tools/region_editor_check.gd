extends SceneTree

const Sandbox = preload("res://tools/check_sandbox.gd")

const MapEditor = preload("res://addons/rymora_content_editor/map_editor.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const RegionAtlas = preload("res://addons/rymora_content_editor/region_atlas.gd")
const RegionPalette = preload("res://addons/rymora_content_editor/region_palette.gd")
const PNG_COPY := "user://region_atlas_check.png"
const TILESET_COPY := "user://region_tileset_check.tres"
## The atlas files live outside the catalogs, so the check puts them back.
const EDITED_FILES := [RegionAtlas.PNG_PATH, RegionAtlas.TILESET_PATH]
const ZONES := "res://assets/data/world/zones.json"
var failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	Sandbox.enter()
	_check_palette()
	_check_atlas()
	_check_map_geometry()
	await _check_editor()
	Sandbox.leave()
	print("region_editor_check ", "FAILED" if failed else "OK")
	quit(1 if failed else 0)


func _check_palette() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 7
	var ids := ["a", "b", "c", "d", "e", "f"]
	var adjacency := {"a": ["b", "c"], "b": ["a", "c", "d"], "c": ["a", "b", "e"], "d": ["b", "e", "f"], "e": ["c", "d", "f"], "f": ["d", "e"]}
	var colors := RegionPalette.assign(ids, adjacency, rng)
	_check(colors.size() == ids.size(), "Every region gets a color")
	var closest := 1.0
	for id in ids:
		for neighbor in adjacency[id]:
			var gap := absf(colors[id].h - colors[neighbor].h)
			closest = minf(closest, minf(gap, 1.0 - gap))
	_check(closest >= 1.0 / 6.0 - 0.001, "Neighbors keep a wide hue gap (%.3f)" % closest)
	var existing := [Color.from_hsv(0.0, 0.5, 0.8), Color.from_hsv(0.5, 0.5, 0.8)]
	var fresh := RegionPalette.distinct_color(existing, rng)
	var gap := minf(absf(fresh.h - 0.0), 1.0 - absf(fresh.h - 0.0))
	_check(gap > 0.1 and absf(fresh.h - 0.5) > 0.1, "A new color avoids the existing hues")


func _check_atlas() -> void:
	DirAccess.copy_absolute(RegionAtlas.PNG_PATH, PNG_COPY)
	DirAccess.copy_absolute(RegionAtlas.TILESET_PATH, TILESET_COPY)
	var entries: Array = JSON.parse_string(FileAccess.get_file_as_string("res://assets/data/world/regions.json"))
	var untouched := _tile_pixels(Vector2i(1, 0))
	_check(RegionAtlas.sync(entries, PNG_COPY, TILESET_COPY).is_empty(), "Syncing the saved catalog succeeds")
	_check(_tile_pixels(Vector2i(1, 0)) == untouched, "Matching colors leave the atlas untouched")
	entries.append({"atlasX": 10, "atlasY": 0, "color": "#123456"})
	_check(RegionAtlas.sync(entries, PNG_COPY, TILESET_COPY).is_empty(), "Syncing a new region succeeds")
	var image := Image.load_from_file(ProjectSettings.globalize_path(PNG_COPY))
	_check(image.get_width() == 11 * 96, "The atlas grows to hold the new tile")
	_check(image.get_pixel(10 * 96 + 48, 48).to_html(false) == "123456", "The new tile has the region color")
	_check(image.get_pixel(10 * 96, 0).a == 0.0, "The new tile keeps the hex shape")
	_check(_tile_pixels(Vector2i(1, 0)) == untouched, "Existing tiles stay as they were")
	var tileset := FileAccess.get_file_as_string(TILESET_COPY)
	_check(tileset.contains("\n10:0/0 = 0"), "The tile set gets the new tile")
	entries.append({"atlasX": 0, "atlasY": 1, "color": "#654321"})
	RegionAtlas.sync(entries, PNG_COPY, TILESET_COPY)
	_check(RegionAtlas.sync(entries, PNG_COPY, TILESET_COPY).is_empty(), "Syncing again succeeds")
	tileset = FileAccess.get_file_as_string(TILESET_COPY)
	_check(tileset.count("10:0/0 = 0") == 1, "A tile is never added twice")


func _check_map_geometry() -> void:
	var map := MapPicker.new()
	var west := {"id": "w", "name": "West"}
	var east := {"id": "e", "name": "East"}
	for x in range(0, 5):
		map._cells[Vector2i(x, 0)] = {"center": Vector2(x * 10, 0), "region": west if x < 3 else east}
	map._cells[Vector2i(9, 9)] = {"center": Vector2(90, 90), "region": west}
	var adjacency := map.region_adjacency()
	_check(adjacency.get("w", []) == ["e"] and adjacency.get("e", []) == ["w"], "Touching regions are neighbors")
	var anchors := map._region_label_anchors()
	_check(anchors.size() == 3, "Each separate stretch of a region gets a label")
	var west_anchor: Dictionary = anchors.filter(func(anchor: Dictionary) -> bool: return anchor.name == "West" and anchor.center.x < 50)[0]
	_check(west_anchor.center == Vector2(10, 0), "The label sits on the middle cell of the stretch")
	map.refresh_regions([{"id": "w", "name": "Renamed"}])
	_check(map._cells[Vector2i(0, 0)].region.name == "Renamed" and map._cells[Vector2i(4, 0)].region.name == "East", "Refreshing replaces only the matching region")
	map.free()


func _check_editor() -> void:
	var originals := {}
	for path in EDITED_FILES:
		originals[path] = FileAccess.get_file_as_bytes(path)
	var editor := MapEditor.new()
	root.add_child(editor)
	await process_frame
	_check_hazard_paint(editor)
	var regions = editor._regions
	var count: int = regions._regions.size()
	regions._start_draft()
	regions._save_region()
	_check(regions._regions.size() == count and regions._status.text == "Enter a name for the region.", "A region needs a name")
	regions._name.text = "wild"
	regions._save_region()
	_check(regions._regions.size() == count and regions._status.text == "Another region already has this name.", "Region names are unique")
	regions._name.text = "Test Coast"
	regions._save_region()
	_check(regions._regions.size() == count and regions._status.text == "Enter the encounter chance modifier.", "A new region needs its encounter chance modifier")
	regions._modifier.text = "7"
	var fields = regions._encounters
	_check(not fields.has_encounters(), "A new region starts without encounters")
	_check(fields._list.size() == 1 and fields._list[0].is_blank(), "The encounter list starts with one empty encounter")
	var card = fields._list[0]
	card._name_field.text = "Pair"
	regions._save_region()
	_check(regions._regions.size() == count and "at least 1 monster" in regions._status.text, "An encounter needs a monster")
	card._name_field.text = ""
	_pick_monster(card)
	_check(fields._list.size() == 2 and fields._list[1].is_blank(), "Filling the empty encounter adds another one")
	regions._save_region()
	_check(regions._regions.size() == count and regions._status.text == "Enter the encounter name.", "An encounter needs a name")
	card._name_field.text = "Pair"
	regions._save_region()
	_check(regions._regions.size() == count + 1 and regions._status.text == "Region saved.", "A new region is saved")
	var saved: Dictionary = regions._regions[regions._list.get_selected_items()[0]]
	_check(saved.name == "Test Coast" and saved.color.begins_with("#"), "The new region gets the typed name and an automatic color")
	_check(not regions._drafting and regions.selected_region_id() == saved.id, "The saved region stays selected")
	_check(is_equal_approx(saved.encounterProbabilityModifier, 7.0), "The new region keeps its modifier")
	_check(saved.encounters.size() == 1 and saved.encounters[0].name == "Pair" and saved.encounters[0].id.length() == 36,
		"The new region keeps the encounter it owns")
	_check(not saved.has("encounterChances") and not saved.has("encounterIds"), "Automatic chances store nothing")
	regions._modifier.text = "3"
	var second = fields._list[1]
	second._chance.text = "40"
	second._name_field.text = "Second"
	_pick_monster(second)
	fields._list[0]._chance.text = "60"
	regions._save_region()
	var edited: Dictionary = regions._regions[regions._list.get_selected_items()[0]]
	_check(is_equal_approx(edited.encounterProbabilityModifier, 3.0) and edited.encounters.size() == 2, "Editing a region saves its modifier and encounters")
	_check(edited.encounterChances.size() == 2 and edited.encounterChances[edited.encounters[0].id] == 60.0, "Chances are saved by encounter id")
	fields._list[0].removed.emit()
	_check(fields._list.size() == 2 and fields._list[1].is_blank(), "Remove takes the encounter off the region")
	var painted: Vector2i = editor._map.used_cells()[0]
	var previous_region: Dictionary = editor._map.cell_info(painted).region
	regions.paint_cell(painted)
	_check(editor._map.cell_info(painted).region.name == "Test Coast", "A tile can be painted with the new region")
	var before_delete: int = regions._regions.size()
	regions._delete_region()
	_check(regions._regions.size() == before_delete - 1 and regions._status.text == "Region deleted.", "A region can be deleted")
	_check(editor._map.cell_info(painted).region.is_empty(), "A deleted region's tiles are left without a region")
	_check(regions._regions.all(func(region: Dictionary) -> bool: return region.name != "Test Coast"), "The deleted region leaves the list")
	var reloaded: String = editor._map.load_map(Files.read_array("res://assets/data/world/terrain_tiles.json").data,
		Files.read_array("res://assets/data/world/regions.json").data, Files.read_array("res://assets/data/world/zones.json").data)
	_check(reloaded.is_empty() and editor._map.cell_info(painted).region.is_empty(), "The map reloads with the tiles left without a region (%s)" % reloaded)
	regions._start_draft()
	regions._name.text = "Test Peaks"
	regions._modifier.text = "0"
	regions._save_region()
	_check(regions._regions.size() == count + 1, "A second region is saved")
	var atlas := {}
	for region in regions._regions:
		_check(not atlas.has(Vector2i(int(region.atlasX), int(region.atlasY))), "Atlas coordinates stay unique")
		atlas[Vector2i(int(region.atlasX), int(region.atlasY))] = true
	regions._randomize_colors()
	_check(regions._status.text == "Region colors randomized.", "Colors can be randomized")
	for path in EDITED_FILES:
		var file := FileAccess.open(path, FileAccess.WRITE)
		file.store_buffer(originals[path])
		file.close()


func _tile_pixels(coords: Vector2i) -> PackedByteArray:
	var image := Image.load_from_file(ProjectSettings.globalize_path(PNG_COPY))
	return image.get_region(Rect2i(coords * 96, Vector2i.ONE * 96)).get_data()


func _check_hazard_paint(editor: MapEditor) -> void:
	var cell: Vector2i = editor._map.used_cells()[0]
	var current: Dictionary = editor._map.cell_info(cell).zone
	var palette_index := 1 if int(current.get("level", 0)) == 1 else 0
	editor._editors.current_tab = editor._editors.get_tab_idx_from_control(editor._zones)
	editor._zones._select_zone(palette_index)
	editor._map.cell_selected.emit(cell)
	var saved := Files.read_array(ZONES)
	var painted_levels: Array = []
	for zone in saved.data:
		if zone.get("cells", []).any(func(entry: Dictionary) -> bool: return int(entry.x) == cell.x and int(entry.y) == cell.y):
			painted_levels.append(int(zone.level))
	_check(painted_levels == [palette_index + 1], "Painting a hazard writes the cell immediately")
	editor._zones.reload_data()
	_check(int(editor._map.cell_info(cell).zone.level) == palette_index + 1, "The painted hazard survives reloading")
	editor._editors.current_tab = editor._editors.get_tab_idx_from_control(editor._regions)


func _pick_monster(card: Node) -> void:
	var row: Node = card._rows[card._rows.size() - 1]
	row._monster.select(1)
	row._on_monster_selected(1)


func _check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error("FAIL: " + message)
		print("FAIL: ", message)
