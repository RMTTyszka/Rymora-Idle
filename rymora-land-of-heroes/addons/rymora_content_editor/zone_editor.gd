@tool
extends VBoxContainer

signal map_changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const ZONES := "res://assets/data/world/zones.json"
const TERRAIN := "res://assets/data/world/terrain_tiles.json"
const REGIONS := "res://assets/data/world/regions.json"
const ORE_TABLES := "res://assets/data/world/mining_tables.json"
const MATERIALS := "res://assets/data/content/materials.json"

var _zones: Array = []
var _painted: Dictionary = {}
var _ore_tables: Dictionary = {}
var _material_names: Dictionary = {}
var _material_levels: Dictionary = {}
var _zone_source_order: Dictionary = {}
var _source := ""
var _selected := -1
var _dirty := false
var _loading := false
var _available := false
var _pending_action := Callable()

var _list := ItemList.new()
var _modifier := LineEdit.new()
var _color := ColorPickerButton.new()
var _ores := Label.new()
var _map: MapPicker
var _status := Label.new()
var _save: Button
var _form := VBoxContainer.new()
var _confirm := ConfirmationDialog.new()


func _init(map: MapPicker) -> void:
	_map = map


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	var toolbar := HBoxContainer.new()
	add_child(toolbar)
	_button(toolbar, "Recarregar", func() -> void: _confirm_discard(_reload))
	_save = _button(toolbar, "Salvar", _save_zone)
	_save.disabled = true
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
	_add_input("Modificador da chance de encontro", _modifier)
	var color_label := Label.new()
	color_label.text = "Cor no mapa"
	_form.add_child(color_label)
	_color.custom_minimum_size.y = 32
	_color.color_changed.connect(func(_value: Color) -> void: _form_changed())
	_form.add_child(_color)
	_ores.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_form.add_child(_ores)
	_confirm.title = "Alterações pendentes"
	_confirm.dialog_text = "Descartar as alterações da periculosidade?"
	_confirm.ok_button_text = "Descartar"
	_confirm.confirmed.connect(_discard_changes)
	add_child(_confirm)
	reload_data()


func reload_data() -> void:
	if not is_node_ready():
		return
	var snapshot := Files.read_array(ZONES)
	if _dirty:
		if not snapshot.ok or snapshot.source != _source:
			_status.text = "As periculosidades mudaram no disco. O formulário foi mantido."
		return
	_reload()


func _reload() -> void:
	var snapshot := Files.read_array(ZONES)
	var terrain := Files.read_array(TERRAIN)
	var regions := Files.read_array(REGIONS)
	for result in [snapshot, terrain, regions]:
		if not result.ok:
			_set_error(result.error)
			return
	var zones: Array = snapshot.data
	if zones.size() != 20:
		_set_error("O mapa precisa ter os 20 níveis de periculosidade.")
		return
	var ids: Dictionary = {}
	var coords: Dictionary = {}
	var levels: Dictionary = {}
	for zone in zones:
		if zone is not Dictionary or not zone.get("id") is String or not zone.get("name") is String:
			_set_error("Há uma zona inválida no catálogo.")
			return
		var id: String = zone.id.strip_edges().to_lower()
		var atlas := Vector2i(int(zone.get("atlasX", -1)), int(zone.get("atlasY", -1)))
		var level: int = int(zone.get("level", 0))
		if id.is_empty() or ids.has(id) or coords.has(atlas) or level < 1 or level > 20 or levels.has(level):
			_set_error("Há periculosidade inválida ou repetida no catálogo.")
			return
		ids[id] = true
		coords[atlas] = true
		levels[level] = true
	var error := _map.load_map(terrain.data, regions.data, zones)
	if not error.is_empty():
		_set_error(error)
		return
	_source = snapshot.source
	_zone_source_order.clear()
	for index in zones.size():
		_zone_source_order[str(zones[index].id)] = index
	_zones = zones.duplicate()
	_zones.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return int(a.level) < int(b.level))
	_ore_tables.clear()
	_material_names.clear()
	_material_levels.clear()
	var material_catalog := Files.read_array(MATERIALS)
	if material_catalog.ok:
		for material in material_catalog.data:
			if material is Dictionary:
				var key := str(material.get("id", material.get("name", ""))).to_lower()
				_material_names[key] = str(material.get("name", ""))
				_material_levels[key] = int(material.get("level", 0))
	var ore_catalog := Files.read_array(ORE_TABLES)
	if ore_catalog.ok:
		for row in ore_catalog.data:
			if row is Dictionary and row.get("level") is float and row.get("ores") is Array:
				_ore_tables[int(row.level)] = row.ores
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
	_save.disabled = true
	if _zones.is_empty():
		_selected = -1
		_status.text = "Cadastre uma zona."
	else:
		_display_zone(clampi(_selected, 0, _zones.size() - 1))
		_status.text = "Periculosidades carregadas."
	map_changed.emit()


func _set_error(message: String) -> void:
	_available = false
	_form.visible = false
	_save.disabled = true
	_status.text = message


func _select_zone(index: int) -> void:
	if index == _selected:
		return
	if _dirty:
		var modifier := _modifier.text.strip_edges().replace(",", ".")
		if not modifier.is_valid_float() or not is_finite(modifier.to_float()) or absf(modifier.to_float()) > 3.4028234663852886e38:
			_restore_selection()
			_status.text = "Informe um modificador numérico válido."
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
	var ore_labels := PackedStringArray()
	var ores: Array = _ore_tables.get(int(zone.level), []).filter(func(ore: Variant) -> bool: return ore is Dictionary)
	ores.sort_custom(func(a: Dictionary, b: Dictionary) -> bool:
		var a_key := str(a.get("material", "")).to_lower()
		var b_key := str(b.get("material", "")).to_lower()
		var a_level: int = _material_levels.get(a_key, 0)
		var b_level: int = _material_levels.get(b_key, 0)
		if a_level != b_level: return a_level < b_level
		return Files.name_before(str(_material_names.get(a_key, a_key)), str(_material_names.get(b_key, b_key)))
	)
	for ore in ores:
		if ore is Dictionary and ore.get("material") is String and ore.get("percentage") is float:
			var rarity := " (raro)" if ore.get("rare", false) else ""
			ore_labels.append("%s %d%%%s" % [_material_names.get(ore.material.to_lower(), ore.material), int(ore.percentage), rarity])
	_ores.text = "Minérios · %s" % "  |  ".join(ore_labels)
	_ores.visible = not ore_labels.is_empty()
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
	if not _available or _selected < 0 or _map.cell_info(cell).is_empty():
		return
	if _painted.get(cell, -1) == _selected or (_painted.get(cell, -1) == -1 and _map.cell_info(cell).zone.get("id", "") == _zones[_selected].id):
		return
	_painted[cell] = _selected
	_map.set_cell_zone(cell, _zones[_selected])
	_mark_dirty()


func zones() -> Array:
	return _zones


func has_pending_changes() -> bool:
	return _dirty


func _save_zone() -> void:
	if not _available or _selected < 0:
		return
	var modifier_text := _modifier.text.strip_edges().replace(",", ".")
	if not modifier_text.is_valid_float() or not is_finite(modifier_text.to_float()) or absf(modifier_text.to_float()) > 3.4028234663852886e38:
		_status.text = "Informe um modificador numérico válido."
		return
	var zone: Dictionary = _zones[_selected]
	zone["encounterProbabilityModifier"] = modifier_text.to_float()
	zone["color"] = "#" + _color.color.to_html(false)
	var updated := _zones.duplicate(true)
	updated.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return _zone_source_order[str(a.id)] < _zone_source_order[str(b.id)])
	for entry in updated:
		entry.erase("cells")
	for cell in _painted:
		var target_id: String = _zones[_painted[cell]].id
		var target: Dictionary = updated[_zone_source_order[target_id]]
		if not target.has("cells"):
			target["cells"] = []
		target.cells.append({"x": cell.x, "y": cell.y})
	var message := Files.save_array(ZONES, updated, _source)
	if not message.is_empty():
		_status.text = message
		return
	_dirty = false
	_reload()
	if _available:
		_status.text = "Periculosidade salva."


func _mark_dirty() -> void:
	_dirty = true
	_save.disabled = false
	_status.text = "Alterações ainda não salvas."


func _confirm_discard(action: Callable) -> void:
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
