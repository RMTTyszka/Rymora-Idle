@tool
extends RefCounted
## Keeps the region atlas image and tile set in step with the region catalog.

const TerrainAtlas = preload("res://addons/rymora_content_editor/terrain_atlas.gd")
const PNG_PATH := "res://assets/art/world/region_hex_atlas.png"
const TILESET_PATH := "res://assets/world/region_hex_tileset.tres"
const TILE_LINE := "%d:%d/0 = 0"


## Paints every region tile in its catalog color, adding the tiles of new regions.
## Returns an error text, empty on success.
static func sync(entries: Array, png_path := PNG_PATH, tileset_path := TILESET_PATH) -> String:
	var png_error := _sync_png(entries, png_path)
	return png_error if not png_error.is_empty() else _sync_tileset(entries, tileset_path)


static func _sync_png(entries: Array, path: String) -> String:
	var image := Image.load_from_file(ProjectSettings.globalize_path(path))
	if image == null:
		return "Couldn't read the region atlas image."
	image.convert(Image.FORMAT_RGBA8)
	var template := image.get_region(Rect2i(Vector2i.ZERO, Vector2i.ONE * TerrainAtlas.TILE_SIZE))
	var original := Rect2i(Vector2i.ZERO, image.get_size())
	var grown := _grown(image, entries)
	var changed := grown.get_size() != image.get_size()
	for entry in entries:
		var origin := _origin(entry)
		if not original.encloses(Rect2i(origin, Vector2i.ONE * TerrainAtlas.TILE_SIZE)):
			grown.blit_rect(template, Rect2i(Vector2i.ZERO, template.get_size()), origin)
		changed = TerrainAtlas.repaint_tile(grown, origin, TerrainAtlas.entry_color(entry)) or changed
	if not changed:
		return ""
	return "" if grown.save_png(ProjectSettings.globalize_path(path)) == OK else "Couldn't save the region atlas image."


static func _grown(image: Image, entries: Array) -> Image:
	var size := image.get_size()
	for entry in entries:
		size = size.max(_origin(entry) + Vector2i.ONE * TerrainAtlas.TILE_SIZE)
	if size == image.get_size():
		return image
	var grown := Image.create_empty(size.x, size.y, false, Image.FORMAT_RGBA8)
	grown.blit_rect(image, Rect2i(Vector2i.ZERO, image.get_size()), Vector2i.ZERO)
	return grown


static func _origin(entry: Dictionary) -> Vector2i:
	return Vector2i(int(entry.atlasX), int(entry.atlasY)) * TerrainAtlas.TILE_SIZE


static func _sync_tileset(entries: Array, path: String) -> String:
	var source := FileAccess.get_file_as_string(path)
	var tile_lines := RegEx.create_from_string("(?m)^\\d+:\\d+/0 = 0$").search_all(source)
	if tile_lines.is_empty():
		return "The region tile set has no tiles to extend."
	var existing := {}
	for match in tile_lines:
		existing[match.get_string()] = true
	var missing := PackedStringArray()
	for entry in entries:
		var line := TILE_LINE % [int(entry.atlasX), int(entry.atlasY)]
		if not existing.has(line):
			missing.append(line)
	if missing.is_empty():
		return ""
	var insert_at := tile_lines[-1].get_end()
	var updated := source.insert(insert_at, "\n" + "\n".join(missing))
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		return "Couldn't update the region tile set."
	file.store_string(updated)
	file.close()
	return ""
