extends SceneTree

const TerrainAtlas = preload("res://addons/rymora_content_editor/terrain_atlas.gd")
const PNG_COPY := "user://terrain_atlas_check.png"
const SVG_COPY := "user://terrain_atlas_check.svg"
const NEW_COLOR := "#123456"
var failed := false


func _initialize() -> void:
	DirAccess.copy_absolute(TerrainAtlas.PNG_PATH, PNG_COPY)
	DirAccess.copy_absolute(TerrainAtlas.SVG_PATH, SVG_COPY)
	var entries: Array = JSON.parse_string(FileAccess.get_file_as_string("res://assets/data/world/terrain_tiles.json"))
	var plain := _entry(entries, "Plain")
	var peak := _entry(entries, "Peak")
	var untouched_before := _tile_pixels(Vector2i(1, 0))

	_check(TerrainAtlas.sync(entries, PNG_COPY, SVG_COPY).is_empty(), "Syncing the saved catalog succeeds")
	_check(_tile_pixels(Vector2i(0, 0)) == _tile_pixels(Vector2i(0, 0), TerrainAtlas.PNG_PATH), "Colors that already match leave the atlas untouched")

	plain.color = NEW_COLOR
	peak.color = NEW_COLOR
	_check(TerrainAtlas.sync(entries, PNG_COPY, SVG_COPY).is_empty(), "Syncing a changed color succeeds")
	var image := Image.load_from_file(ProjectSettings.globalize_path(PNG_COPY))
	_check(image.get_pixel(48, 48).to_html(false) == NEW_COLOR.trim_prefix("#"), "The PNG tile takes the new color")
	_check(image.get_pixel(48, 0).a < 1.0 and image.get_pixel(0, 0).a == 0.0, "The tile keeps its shape and shadow")
	_check(_tile_pixels(Vector2i(1, 0)) == untouched_before, "Other tiles stay as they were")
	var svg := FileAccess.get_file_as_string(SVG_COPY)
	_check(svg.contains('fill="#123456"') and not svg.contains('fill="#B6B1A6"'), "The SVG tile takes the new color")
	quit(1 if failed else 0)


func _entry(entries: Array, type: String) -> Dictionary:
	return entries.filter(func(entry: Dictionary) -> bool: return entry.type == type)[0]


func _tile_pixels(coords: Vector2i, path := PNG_COPY) -> PackedByteArray:
	var image := Image.load_from_file(ProjectSettings.globalize_path(path))
	return image.get_region(Rect2i(coords * TerrainAtlas.TILE_SIZE, Vector2i.ONE * TerrainAtlas.TILE_SIZE)).get_data()


func _check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
