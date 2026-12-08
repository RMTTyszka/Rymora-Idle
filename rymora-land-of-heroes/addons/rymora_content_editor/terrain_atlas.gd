@tool
extends RefCounted
## Keeps the terrain atlas images in step with the colors in the terrain catalog.

const PNG_PATH := "res://assets/art/world/terrain_hex_atlas.png"
const SVG_PATH := "res://assets/art/world/extra_terrain_hex_atlas.svg"
const TILE_SIZE := 96
const PNG_SOURCE_ID := 0
const SVG_SOURCE_ID := 1
const OUTLINE_SAMPLE := Vector2i(48, 1)
const OUTLINE_BRIGHTNESS := 0.3
const OUTLINE_OFFSET := 5.0 / 255.0


## Repaints every atlas tile whose catalog color changed. Returns an error text, empty on success.
static func sync(entries: Array, png_path := PNG_PATH, svg_path := SVG_PATH) -> String:
	var png_entries: Array = entries.filter(func(entry: Variant) -> bool: return _source_id(entry) == PNG_SOURCE_ID)
	var svg_entries: Array = entries.filter(func(entry: Variant) -> bool: return _source_id(entry) == SVG_SOURCE_ID)
	var png_error := _sync_png(png_entries, png_path)
	return png_error if not png_error.is_empty() else _sync_svg(svg_entries, svg_path)


static func _sync_png(entries: Array, path: String) -> String:
	var image := Image.load_from_file(ProjectSettings.globalize_path(path))
	if image == null:
		return "Couldn't read the terrain atlas image."
	image.convert(Image.FORMAT_RGBA8)
	var changed := false
	for entry in entries:
		var origin := Vector2i(int(entry.atlasX), int(entry.atlasY)) * TILE_SIZE
		if not Rect2i(Vector2i.ZERO, image.get_size()).encloses(Rect2i(origin, Vector2i.ONE * TILE_SIZE)):
			return "%s is outside the terrain atlas image." % entry.type
		changed = _repaint_tile(image, origin, _entry_color(entry)) or changed
	if not changed:
		return ""
	return "" if image.save_png(ProjectSettings.globalize_path(path)) == OK else "Couldn't save the terrain atlas image."


## Recolors the fill and the outline of one tile, keeping its shape and shadow.
static func _repaint_tile(image: Image, origin: Vector2i, fill: Color) -> bool:
	var old_fill := image.get_pixelv(origin + Vector2i(TILE_SIZE, TILE_SIZE) / 2)
	if old_fill.to_rgba32() == fill.to_rgba32():
		return false
	var old_outline := image.get_pixelv(origin + OUTLINE_SAMPLE)
	var new_outline := _outline_color(fill)
	for y in TILE_SIZE:
		for x in TILE_SIZE:
			var position := origin + Vector2i(x, y)
			var pixel := image.get_pixelv(position)
			if pixel.to_rgba32() == old_fill.to_rgba32():
				image.set_pixelv(position, fill)
			elif pixel.to_rgba32() == old_outline.to_rgba32():
				image.set_pixelv(position, new_outline)
	return true


static func _outline_color(fill: Color) -> Color:
	return Color(fill.r * OUTLINE_BRIGHTNESS + OUTLINE_OFFSET, fill.g * OUTLINE_BRIGHTNESS + OUTLINE_OFFSET, fill.b * OUTLINE_BRIGHTNESS + OUTLINE_OFFSET)


static func _sync_svg(entries: Array, path: String) -> String:
	if entries.is_empty():
		return ""
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		return "Couldn't read the extra terrain atlas image."
	var source := file.get_as_text()
	file.close()
	var updated := source
	for entry in entries:
		var center_x := int(entry.atlasX) * TILE_SIZE + TILE_SIZE / 2
		var polygon := RegEx.create_from_string('(<polygon points="%d,[^"]*" fill=")#[0-9A-Fa-f]{6}' % center_x)
		var match := polygon.search(updated)
		if match == null:
			return "%s is missing from the extra terrain atlas image." % entry.type
		updated = updated.replace(match.get_string(), match.get_string(1) + "#" + _entry_color(entry).to_html(false).to_upper())
	if updated == source:
		return ""
	var output := FileAccess.open(path, FileAccess.WRITE)
	if output == null:
		return "Couldn't save the extra terrain atlas image."
	output.store_string(updated)
	output.close()
	return ""


static func _source_id(entry: Variant) -> int:
	return int(entry.get("sourceId", PNG_SOURCE_ID)) if entry is Dictionary else -1


static func _entry_color(entry: Dictionary) -> Color:
	return Color.from_string(str(entry.get("color", "")), Color.DIM_GRAY)
