@tool
extends VBoxContainer

signal map_changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const AutoSave = preload("res://addons/rymora_content_editor/auto_save.gd")
const ZONES := "res://assets/data/world/zones.json"
const TERRAIN := "res://assets/data/world/terrain_tiles.json"
const REGIONS := "res://assets/data/world/regions.json"

var _zones: Array = []
var _painted: Dictionary = {}
var _zone_source_order: Dictionary = {}
var _snapshot := {}
var _selected := -1
var _dirty := false
var _loading := false
var _available := false
var _pending_action := Callable()

var _list := ItemList.new()
var _modifier := LineEdit.new()
var _color := ColorPickerButton.new()
var _map: MapPicker
var _status := Label.new()
var _auto_save := AutoSave.new(_save_zone)
var _form := VBoxContainer.new()
var _confirm := ConfirmationDialog.new()


func _init(map: MapPicker) -> void:
	_map = map


func _ready() -> void:
	add_child(_auto_save)
	add_theme_constant_override("separation", 8)
	var toolbar := HBoxContainer.new()
	add_child(toolbar)
	_button(toolbar, "Reload", func() -> void: _confirm_discard(_reload))
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_status)
	_list.icon_mode = ItemList.ICON_MODE_TOP
	_list.max_columns = 5
	_list.fixed_icon_size = Vector2i(48, 48)
	_list.fixed_column_width = 70
	_list.custom_minimum_size.y = 340
	_list.item_selected.connect(_select_zone)
	add_child(_list)
	_form.add_theme_constant_override("separation", 6)
	add_child(_form)
	_add_input("Encounter chance modifier", _modifier)
	var color_label := Label.new()
	color_label.text = "Map color"
	_form.add_child(color_label)
	_color.custom_minimum_size.y = 32
	_color.color_changed.connect(func(_value: Color) -> void: _form_changed())
	_form.add_child(_color)
	_confirm.title = "Unsaved changes"
	_confirm.dialog_text = "Discard the hazard changes?"
	_confirm.ok_button_text = "Discard"
	_confirm.confirmed.connect(_discard_changes)
	add_child(_confirm)
	reload_data()


func reload_data() -> void:
	if not is_node_ready():
		return
	var snapshot := Files.read_array(ZONES)
	if _dirty:
		if not snapshot.ok or snapshot.source != _snapshot.source:
			_status.text = "Hazards changed on disk. The form was kept."
		return
	_reload()


func _reload() -> void:
	_auto_save.stop()
	var snapshot := Files.read_array(ZONES)
	var terrain := Files.read_array(TERRAIN)
	var regions := Files.read_array(REGIONS)
	for result in [snapshot, terrain, regions]:
		if not result.ok:
			_set_error(result.error)
			return
	var zones: Array = snapshot.data.duplicate(true)
	if zones.size() != 20:
		_set_error("The map must have all 20 hazard levels.")
		return
	var ids: Dictionary = {}
	var coords: Dictionary = {}
	var levels: Dictionary = {}
	for zone in zones:
		if zone is not Dictionary or not zone.get("id") is String or not zone.get("name") is String:
			_set_error("There is an invalid zone in the catalog.")
			return
		var id: String = zone.id.strip_edges().to_lower()
		var atlas := Vector2i(int(zone.get("atlasX", -1)), int(zone.get("atlasY", -1)))
		var level: int = int(zone.get("level", 0))
		if id.is_empty() or ids.has(id) or coords.has(atlas) or level < 1 or level > 20 or levels.has(level):
			_set_error("The catalog has an invalid or repeated hazard level.")
			return
		ids[id] = true
		coords[atlas] = true
		levels[level] = true
	var error := _map.load_map(terrain.data, regions.data, zones)
	if not error.is_empty():
		_set_error(error)
		return
	_snapshot = snapshot
	_zone_source_order.clear()
	for index in zones.size():
		_zone_source_order[str(zones[index].id)] = index
	_zones = zones.duplicate()
	_zones.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return int(a.level) < int(b.level))
	_painted.clear()
	_list.clear()
	for index in _zones.size():
		var zone: Dictionary = _zones[index]
		var color := Color.from_string(str(zone.get("color", "")), Color.GRAY)
		_list.add_item(str(int(zone.level)), _tile_icon(color))
		_list.set_item_tooltip(index, str(zone.name))
		for cell in zone.get("cells", []):
			_painted[Vector2i(int(cell.x), int(cell.y))] = index
	_available = true
	_form.visible = not _zones.is_empty()
	_dirty = false
	if _zones.is_empty():
		_selected = -1
		_status.text = "Add a zone."
	else:
		_display_zone(clampi(_selected, 0, _zones.size() - 1))
		_status.text = "Hazards loaded."
	map_changed.emit()


func _set_error(message: String) -> void:
	_available = false
	_form.visible = false
	_status.text = message


func _select_zone(index: int) -> void:
	if index == _selected:
		return
	_auto_save.flush()
	if _dirty:
		_restore_selection()
		_confirm_discard(_display_zone.bind(index))
		return
	_display_zone(index)


func _restore_selection() -> void:
	_list.deselect_all()
	if _selected >= 0 and _selected < _list.item_count:
		_list.select(_selected)


func _display_zone(index: int) -> void:
	_selected = index
	_loading = true
	var zone: Dictionary = _zones[index]
	_modifier.text = str(zone.get("encounterProbabilityModifier", 0))
	_color.color = Color.from_string(str(zone.get("color", "#808080")), Color.GRAY)
	_form.visible = true
	_restore_selection()
	_loading = false


func _form_changed() -> void:
	if _loading or _selected < 0:
		return
	var zone: Dictionary = _zones[_selected]
	zone["color"] = "#" + _color.color.to_html(false)
	_list.set_item_icon(_selected, _tile_icon(_color.color))
	var modifier := _modifier.text.strip_edges().replace(",", ".")
	if modifier.is_valid_float():
		zone["encounterProbabilityModifier"] = modifier.to_float()
	_map.queue_redraw()
	_mark_dirty()
	map_changed.emit()


func paint_cell(cell: Vector2i) -> void:
	var info := _map.cell_info(cell)
	if not _available or _selected < 0 or info.is_empty():
		return
	var zone: Dictionary = _zones[_selected]
	if str(info.zone.get("id", "")).nocasecmp_to(str(zone.id)) == 0:
		return
	var updated: Array = _snapshot.data.duplicate(true)
	if _painted.has(cell):
		var previous: Dictionary = updated[_zone_source_order[str(_zones[_painted[cell]].id)]]
		var cells: Array = previous.get("cells", [])
		var index := cells.find_custom(func(entry: Dictionary) -> bool: return int(entry.x) == cell.x and int(entry.y) == cell.y)
		if index >= 0:
			cells.remove_at(index)
		if cells.is_empty():
			previous.erase("cells")
	var target: Dictionary = updated[_zone_source_order[str(zone.id)]]
	var target_cells: Array = target.get("cells", [])
	target_cells.append({"x": cell.x, "y": cell.y})
	target["cells"] = target_cells
	if not _write_zones(updated):
		return
	_painted[cell] = _selected
	_map.set_cell_zone(cell, zone)
	if not _dirty:
		_status.text = "Hazard applied at (%d, %d)." % [cell.x, cell.y]


func zones() -> Array:
	return _zones


func has_pending_changes() -> bool:
	_auto_save.flush()
	return _dirty


func _save_zone() -> void:
	if not _available or _selected < 0 or not _dirty:
		return
	var modifier_text := _modifier.text.strip_edges().replace(",", ".")
	if not modifier_text.is_valid_float() or not is_finite(modifier_text.to_float()) or absf(modifier_text.to_float()) > 3.4028234663852886e38:
		_status.text = "Enter a valid numeric modifier."
		return
	var updated: Array = _snapshot.data.duplicate(true)
	var target: Dictionary = updated[_zone_source_order[str(_zones[_selected].id)]]
	target["encounterProbabilityModifier"] = modifier_text.to_float()
	target["color"] = "#" + _color.color.to_html(false)
	if _write_zones(updated):
		_dirty = false
		_status.text = "Hazard settings saved."


func _write_zones(updated: Array) -> bool:
	var message := Files.save_array(ZONES, updated, _snapshot.source)
	if not message.is_empty():
		_status.text = message
		return false
	_snapshot = Files.read_array(ZONES)
	if not _snapshot.ok:
		_set_error(_snapshot.error)
		return false
	return true


func _mark_dirty() -> void:
	_dirty = true
	_auto_save.start()


func _confirm_discard(action: Callable) -> void:
	_auto_save.flush()
	if not _dirty:
		action.call()
		return
	_pending_action = action
	_confirm.popup_centered()


func _discard_changes() -> void:
	var action := _pending_action
	_pending_action = Callable()
	_dirty = false
	_reload()
	if _available and action.is_valid():
		action.call()


func _add_input(title: String, field: LineEdit) -> void:
	var label := Label.new()
	label.text = title
	_form.add_child(label)
	_form.add_child(field)
	field.text_changed.connect(func(_value: String) -> void: _form_changed())


static func _tile_icon(color: Color) -> ImageTexture:
	var icon := Image.create(48, 48, false, Image.FORMAT_RGBA8)
	var outline := PackedVector2Array([Vector2(24, 2), Vector2(44, 12), Vector2(44, 36),
		Vector2(24, 46), Vector2(4, 36), Vector2(4, 12)])
	var inside := PackedVector2Array([Vector2(24, 4), Vector2(42, 13), Vector2(42, 35),
		Vector2(24, 44), Vector2(6, 35), Vector2(6, 13)])
	for y in range(48):
		for x in range(48):
			var point := Vector2(x + 0.5, y + 0.5)
			if Geometry2D.is_point_in_polygon(point, inside):
				icon.set_pixel(x, y, color)
			elif Geometry2D.is_point_in_polygon(point, outline):
				icon.set_pixel(x, y, Color(0.08, 0.08, 0.08))
	return ImageTexture.create_from_image(icon)


func _button(parent: Control, title: String, callback: Callable) -> Button:
	var button := Button.new()
	button.text = title
	button.pressed.connect(callback)
	parent.add_child(button)
	return button
