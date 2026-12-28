@tool
extends VBoxContainer

signal region_changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const RegionAtlas = preload("res://addons/rymora_content_editor/region_atlas.gd")
const EncounterListFields = preload("res://addons/rymora_content_editor/encounter_list_fields.gd")
const TamableCreatureFields = preload("res://addons/rymora_content_editor/tamable_creature_fields.gd")
const RegionPalette = preload("res://addons/rymora_content_editor/region_palette.gd")
const REGIONS := "res://assets/data/world/regions.json"
const OVERRIDES := "res://assets/data/world/region_overrides.json"
const ADDITIONAL_TILES := "res://assets/data/world/additional_tiles.json"

var _map: Control
var _regions: Array = []
var _snapshot := {}
var _regions_snapshot := {}
var _drafting := false
var _editing_id := ""
var _dirty := false
var _pending_navigation := Callable()
var _rng := RandomNumberGenerator.new()
var _list := ItemList.new()
var _name := LineEdit.new()
var _modifier := LineEdit.new()
var _encounters := EncounterListFields.new()
var _tamables := TamableCreatureFields.new()
var _auto_save := preload("res://addons/rymora_content_editor/auto_save.gd").new(_save_region.bind(true))
var _discard_dialog := ConfirmationDialog.new()
var _delete := Button.new()
var _delete_dialog := ConfirmationDialog.new()
var _status := Label.new()


func _init(map: Control) -> void:
	_map = map
	_rng.randomize()


func _ready() -> void:
	add_child(_auto_save)
	add_theme_constant_override("separation", 8)
	var toolbar := HBoxContainer.new()
	add_child(toolbar)
	_add_button(toolbar, "New region", func() -> void: _navigate(_start_draft))
	_discard_dialog.title = "Unsaved changes"
	_discard_dialog.dialog_text = "Discard the changes to this region?"
	_discard_dialog.ok_button_text = "Discard"
	_discard_dialog.confirmed.connect(func() -> void:
		_dirty = false
		reload_data(_editing_id)
		if _pending_navigation.is_valid():
			_pending_navigation.call()
		_pending_navigation = Callable()
	)
	add_child(_discard_dialog)
	_delete.text = "Delete region"
	_delete.pressed.connect(_confirm_delete)
	toolbar.add_child(_delete)
	_delete_dialog.title = "Delete region"
	_delete_dialog.confirmed.connect(_delete_region)
	add_child(_delete_dialog)
	_add_button(toolbar, "Randomize colors", _randomize_colors)
	_list.custom_minimum_size.y = 150
	_list.item_selected.connect(func(index: int) -> void:
		var id := str(_regions[index].id)
		_list.deselect_all()
		var current := _index_of(_editing_id)
		if current >= 0:
			_list.select(current)
		_navigate(func() -> void: _select_region(_index_of(id)))
	)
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
	_add_field(form, "Tamable creatures", _tamables)
	_name.text_changed.connect(func(_text: String) -> void: _mark_dirty())
	_modifier.text_changed.connect(func(_text: String) -> void: _mark_dirty())
	_encounters.changed.connect(_mark_dirty)
	_tamables.edited.connect(_mark_dirty)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_status)
	reload_data()


func reload_data(keep_id := "", keep_form := false) -> void:
	_auto_save.flush()
	if _dirty:
		return
	var catalog := Files.read_array(REGIONS)
	_snapshot = Files.read_array(OVERRIDES)
	_regions_snapshot = catalog
	var encounter_error := _encounters.reload_catalog()
	if encounter_error.is_empty():
		encounter_error = _tamables.reload_catalog()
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
		_select_region(maxi(_index_of(previous), 0), keep_form)
	else:
		_editing_id = ""
		_map.set_highlighted_region("")


func _select_region(index: int, keep_form := false) -> void:
	if index < 0 or index >= _regions.size():
		return
	_list.select(index)
	_on_region_selected(index, keep_form)


func _index_of(region_id: String) -> int:
	for index in _regions.size():
		if str(_regions[index].get("id", "")) == region_id:
			return index
	return -1


func selected_region_id() -> String:
	return _editing_id


func _on_region_selected(index: int, keep_form := false) -> void:
	_auto_save.stop()
	_dirty = false
	_drafting = false
	var valid := index >= 0 and index < _regions.size()
	_delete.disabled = not valid
	_status.text = ""
	_editing_id = str(_regions[index].id) if valid else ""
	if not valid:
		_map.set_highlighted_region("")
		return
	_map.set_highlighted_region(_editing_id)
	if keep_form:
		return
	var region: Dictionary = _regions[index]
	_name.text = str(region.get("name", ""))
	_modifier.text = Files.number_text(region.get("encounterProbabilityModifier", 0))
	_encounters.show_encounters(region.get("encounters"), region.get("encounterChances"))
	_tamables.show_creatures(region.get(TamableCreatureFields.FIELD), region.get(TamableCreatureFields.CHANCES_FIELD))
	_auto_save.stop()
	_dirty = false


func _start_draft() -> void:
	_drafting = true
	_editing_id = ""
	_list.deselect_all()
	_map.set_highlighted_region("")
	_name.text = ""
	_modifier.text = ""
	_encounters.show_encounters(null, null)
	_tamables.show_creatures(null, null)
	_delete.disabled = true
	_status.text = ""
	_name.grab_focus()
	_auto_save.stop()
	_dirty = false


func _mark_dirty() -> void:
	if _drafting or not _editing_id.is_empty():
		_dirty = true
		_auto_save.start()


func _navigate(action: Callable) -> void:
	_auto_save.flush()
	if _dirty:
		_pending_navigation = action
		_discard_dialog.popup_centered()
	else:
		action.call()


func _save_region(automatic := false) -> void:
	if not _regions_snapshot.get("ok", false) or (automatic and not _dirty):
		return
	_auto_save.stop()
	var name_error := _name_error()
	if not name_error.is_empty():
		_status.text = name_error
		return
	var modifier := Files.number(_modifier.text)
	if is_nan(modifier):
		_status.text = "Enter the encounter chance modifier."
		return
	var encounters: Dictionary = _encounters.validated()
	if not encounters.ok:
		_status.text = encounters.error
		return
	var tamables: Dictionary = _tamables.validated()
	if not tamables.ok:
		_status.text = tamables.error
		return
	var updated: Array = _regions_snapshot.data.duplicate(true)
	var region_id := selected_region_id()
	if _drafting:
		region_id = Files.new_guid()
		var created := _new_region(region_id, updated, encounters)
		TamableCreatureFields.store(created, tamables)
		updated.append(created)
	else:
		var region_index := _catalog_index(updated, region_id)
		if region_index < 0:
			return
		var region: Dictionary = updated[region_index]
		region.name = _name.text.strip_edges()
		region.encounterProbabilityModifier = modifier
		EncounterListFields.store(region, encounters)
		TamableCreatureFields.store(region, tamables)
	_write_catalog(updated, region_id, "Region saved.", _drafting, automatic)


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
	if not _write_catalog(updated, "", "Region deleted."):
		return
	for cell in cells:
		_map.set_cell_region(cell, {})
	region_changed.emit()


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
	_auto_save.flush()
	if _dirty:
		return
	if not _regions_snapshot.get("ok", false) or _regions.is_empty():
		return
	var updated: Array = _regions_snapshot.data.duplicate(true)
	var ids: Array = updated.map(func(region: Dictionary) -> String: return str(region.id))
	var colors := RegionPalette.assign(ids, _map.region_adjacency(), _rng)
	for region in updated:
		region.color = _color_html(colors[str(region.id)])
	_write_catalog(updated, selected_region_id(), "Region colors randomized.")


func _write_catalog(updated: Array, region_id: String, message: String, sync_atlas := true, keep_form := false) -> bool:
	var error := Files.save_array(REGIONS, updated, _regions_snapshot.source)
	if not error.is_empty():
		_status.text = error
		return false
	var atlas_error := RegionAtlas.sync(updated) if sync_atlas else ""
	_auto_save.stop()
	_dirty = false
	reload_data(region_id, keep_form)
	_map.refresh_regions(_regions)
	_status.text = message if atlas_error.is_empty() else "Region saved. Atlas update failed: %s" % atlas_error
	region_changed.emit()
	return true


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
		"encounterProbabilityModifier": Files.number(_modifier.text),
		"color": _color_html(RegionPalette.distinct_color(_catalog_colors(catalog), _rng))}
	EncounterListFields.store(region, encounters)
	return region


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
	_auto_save.flush()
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
