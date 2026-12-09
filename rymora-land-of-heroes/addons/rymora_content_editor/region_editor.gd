@tool
extends VBoxContainer

signal region_changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const RegionAtlas = preload("res://addons/rymora_content_editor/region_atlas.gd")
const EncounterListFields = preload("res://addons/rymora_content_editor/encounter_list_fields.gd")
const RegionPalette = preload("res://addons/rymora_content_editor/region_palette.gd")
const REGIONS := "res://assets/data/world/regions.json"
const OVERRIDES := "res://assets/data/world/region_overrides.json"
const ADDITIONAL_TILES := "res://assets/data/world/additional_tiles.json"

var _map: Control
var _regions: Array = []
var _snapshot := {}
var _regions_snapshot := {}
var _drafting := false
var _rng := RandomNumberGenerator.new()
var _list := ItemList.new()
var _name := LineEdit.new()
var _modifier := LineEdit.new()
var _encounters := EncounterListFields.new()
var _save := Button.new()
var _delete := Button.new()
var _delete_dialog := ConfirmationDialog.new()
var _status := Label.new()


func _init(map: Control) -> void:
	_map = map
	_rng.randomize()


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	var toolbar := HBoxContainer.new()
	add_child(toolbar)
	_add_button(toolbar, "New region", _start_draft)
	_save.text = "Save region"
	_save.pressed.connect(_save_region)
	toolbar.add_child(_save)
	_delete.text = "Delete region"
	_delete.pressed.connect(_confirm_delete)
	toolbar.add_child(_delete)
	_delete_dialog.title = "Delete region"
	_delete_dialog.confirmed.connect(_delete_region)
	add_child(_delete_dialog)
	_add_button(toolbar, "Randomize colors", _randomize_colors)
	_list.custom_minimum_size.y = 150
	_list.item_selected.connect(_on_region_selected)
	add_child(_list)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	add_child(scroll)
	var form := VBoxContainer.new()
	form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	form.add_theme_constant_override("separation", 6)
	scroll.add_child(form)
	_add_field(form, "Name", _name)
	_add_field(form, "Encounter chance modifier", _modifier)
	_add_field(form, "Encounters", _encounters)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_status)
	reload_data()


func reload_data(keep_id := "") -> void:
	var catalog := Files.read_array(REGIONS)
	_snapshot = Files.read_array(OVERRIDES)
	_regions_snapshot = catalog
	var encounter_error := _encounters.reload_catalog()
	_save.disabled = true
	_delete.disabled = true
	if not catalog.ok or not _snapshot.ok or not encounter_error.is_empty():
		_status.text = catalog.error if not catalog.ok else _snapshot.error if not _snapshot.ok else encounter_error
		_map.set_highlighted_region("")
		return
	var previous := keep_id if not keep_id.is_empty() else selected_region_id()
	_regions = catalog.data.duplicate()
	_regions.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(str(a.get("name", "")), str(b.get("name", ""))))
	_list.clear()
	for region in _regions:
		_list.add_item(str(region.get("name", "")))
	if not _regions.is_empty():
		_select_region(maxi(_index_of(previous), 0))
	else:
		_map.set_highlighted_region("")


func _select_region(index: int) -> void:
	_list.select(index)
	_on_region_selected(index)


func _index_of(region_id: String) -> int:
	for index in _regions.size():
		if str(_regions[index].get("id", "")) == region_id:
			return index
	return -1


func selected_region_id() -> String:
	var selected := _list.get_selected_items()
	return str(_regions[selected[0]].get("id", "")) if not selected.is_empty() and selected[0] < _regions.size() else ""


func _on_region_selected(index: int) -> void:
	_drafting = false
	_save.disabled = index < 0 or index >= _regions.size()
	_delete.disabled = _save.disabled
	_status.text = ""
	if _save.disabled:
		_map.set_highlighted_region("")
		return
	var region: Dictionary = _regions[index]
	_name.text = str(region.get("name", ""))
	_modifier.text = str(region.get("encounterProbabilityModifier", 0))
	_encounters.show_encounters(region.get("encounterIds"), region.get("encounterChances"))
	_map.set_highlighted_region(str(region.get("id", "")))


func _start_draft() -> void:
	_drafting = true
	_list.deselect_all()
	_map.set_highlighted_region("")
	_name.text = ""
	_modifier.text = ""
	_encounters.show_encounters(null, null)
	_save.disabled = false
	_delete.disabled = true
	_status.text = ""
	_name.grab_focus()


func _save_region() -> void:
	if not _regions_snapshot.get("ok", false):
		return
	var name_error := _name_error()
	if not name_error.is_empty():
		_status.text = name_error
		return
	if not _modifier.text.strip_edges().replace(",", ".").is_valid_float():
		_status.text = "Enter the encounter chance modifier."
		return
	var encounters: Dictionary = _encounters.validated()
	if not encounters.ok:
		_status.text = encounters.error
		return
	var updated: Array = _regions_snapshot.data.duplicate(true)
	var region_id := selected_region_id()
	if _drafting:
		region_id = Files.new_guid()
		updated.append(_new_region(region_id, updated, encounters))
	else:
		var region: Dictionary = updated[_catalog_index(updated, region_id)]
		region.name = _name.text.strip_edges()
		region.encounterProbabilityModifier = _modifier_value()
		EncounterListFields.store(region, encounters)
	var error := _write_catalog(updated)
	if not error.is_empty():
		_status.text = error
		return
	_after_catalog_saved(region_id, "Region saved.")


func _confirm_delete() -> void:
	var region_id := selected_region_id()
	if _drafting or region_id.is_empty():
		return
	var region: Dictionary = _regions[_index_of(region_id)]
	_delete_dialog.dialog_text = "Delete region %s? Its %d tiles are left without a region." % [region.get("name", ""), _cells_of(region_id).size()]
	_delete_dialog.popup_centered()


## Removes the selected region from the catalog. Its tiles stay on the map without a region.
func _delete_region() -> void:
	var region_id := selected_region_id()
	if _drafting or region_id.is_empty() or not _regions_snapshot.get("ok", false):
		return
	var cells := _cells_of(region_id)
	var error := _clear_region_tiles(region_id, cells)
	if not error.is_empty():
		_status.text = error
		return
	var updated: Array = _regions_snapshot.data.filter(func(region: Dictionary) -> bool: return str(region.get("id", "")) != region_id)
	error = _write_catalog(updated)
	if not error.is_empty():
		_status.text = error
		return
	for cell in cells:
		_map.set_cell_region(cell, {})
	_after_catalog_saved("", "Region deleted.")


func _cells_of(region_id: String) -> Array:
	return _map.used_cells().filter(func(cell: Vector2i) -> bool: return str(_map.cell_info(cell).region.get("id", "")) == region_id)


## Leaves the tiles of a region without one in the saved map files. Returns an error text, empty on success.
func _clear_region_tiles(region_id: String, cells: Array) -> String:
	var overrides := Files.read_array(OVERRIDES)
	var additional := Files.read_array(ADDITIONAL_TILES)
	if not overrides.ok or not additional.ok:
		return overrides.error if not overrides.ok else additional.error
	var cleared := {}
	for cell in cells:
		cleared[cell] = true
	var kept: Array = overrides.data.filter(func(entry: Dictionary) -> bool: return not cleared.has(Vector2i(int(entry.x), int(entry.y))))
	for cell in cells:
		kept.append({"x": cell.x, "y": cell.y, "region": null})
	var tiles: Array = additional.data.duplicate(true)
	for tile in tiles:
		if str(tile.get("region", "")) == region_id:
			tile.erase("region")
	var error := Files.save_array(ADDITIONAL_TILES, tiles, additional.source)
	if error.is_empty():
		error = Files.save_array(OVERRIDES, kept, overrides.source)
	if error.is_empty():
		_snapshot = Files.read_array(OVERRIDES)
	return error


func _randomize_colors() -> void:
	if not _regions_snapshot.get("ok", false) or _regions.is_empty():
		return
	var updated: Array = _regions_snapshot.data.duplicate(true)
	var ids: Array = updated.map(func(region: Dictionary) -> String: return str(region.id))
	var colors := RegionPalette.assign(ids, _map.region_adjacency(), _rng)
	for region in updated:
		region.color = _color_html(colors[str(region.id)])
	var error := _write_catalog(updated)
	if not error.is_empty():
		_status.text = error
		return
	_after_catalog_saved(selected_region_id(), "Region colors randomized.")


func _write_catalog(updated: Array) -> String:
	var error := Files.save_array(REGIONS, updated, _regions_snapshot.source)
	if not error.is_empty():
		return error
	var atlas_error := RegionAtlas.sync(updated)
	return "Saved, but the region atlas couldn't be updated: %s" % atlas_error if not atlas_error.is_empty() else ""


func _after_catalog_saved(region_id: String, message: String) -> void:
	reload_data(region_id)
	_map.refresh_regions(_regions)
	_status.text = message
	region_changed.emit()


func _name_error() -> String:
	var typed := _name.text.strip_edges()
	if typed.is_empty():
		return "Enter a name for the region."
	var own_id := "" if _drafting else selected_region_id()
	for region in _regions:
		if str(region.get("name", "")).nocasecmp_to(typed) == 0 and str(region.get("id", "")) != own_id:
			return "Another region already has this name."
	return ""


func _new_region(region_id: String, catalog: Array, encounters: Dictionary) -> Dictionary:
	var region := {
		"atlasX": _free_atlas_x(catalog), "atlasY": 0, "id": region_id, "name": _name.text.strip_edges(),
		"encounterProbabilityModifier": _modifier_value(),
		"color": _color_html(RegionPalette.distinct_color(_catalog_colors(catalog), _rng))}
	EncounterListFields.store(region, encounters)
	return region


func _modifier_value() -> float:
	return _modifier.text.strip_edges().replace(",", ".").to_float()


func _catalog_colors(catalog: Array) -> Array:
	return catalog.map(func(region: Dictionary) -> Color: return Color.from_string(str(region.get("color", "")), Color.DIM_GRAY))


func _free_atlas_x(catalog: Array) -> int:
	var taken := {}
	for region in catalog:
		taken[Vector2i(int(region.atlasX), int(region.atlasY))] = true
	var x := 0
	while taken.has(Vector2i(x, 0)):
		x += 1
	return x


func _catalog_index(catalog: Array, region_id: String) -> int:
	for index in catalog.size():
		if str(catalog[index].get("id", "")) == region_id:
			return index
	return -1


static func _color_html(color: Color) -> String:
	return "#" + color.to_html(false).to_upper()


func _add_button(parent: Control, text: String, action: Callable) -> void:
	var button := Button.new()
	button.text = text
	button.pressed.connect(action)
	parent.add_child(button)


func _add_field(parent: Control, text: String, field: Control) -> void:
	var label := Label.new()
	label.text = text
	parent.add_child(label)
	parent.add_child(field)


func paint_cell(cell: Vector2i) -> void:
	if not _snapshot.get("ok", false) or _list.get_selected_items().is_empty(): return
	var region: Dictionary = _regions[_list.get_selected_items()[0]]
	var info: Dictionary = _map.cell_info(cell)
	if info.is_empty(): return
	if str(info.region.get("id", "")).nocasecmp_to(str(region.id)) == 0: return
	var updated: Array = _snapshot.data.duplicate(true)
	for index in range(updated.size() - 1, -1, -1):
		if int(updated[index].x) == cell.x and int(updated[index].y) == cell.y: updated.remove_at(index)
	updated.append({"x": cell.x, "y": cell.y, "region": region.id})
	var error := Files.save_array(OVERRIDES, updated, _snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_snapshot = Files.read_array(OVERRIDES)
	_map.set_cell_region(cell, region)
	_status.text = "Region applied at (%d, %d)." % [cell.x, cell.y]
	region_changed.emit()


func regions() -> Array:
	return _regions
