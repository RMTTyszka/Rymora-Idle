@tool
extends VBoxContainer

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const ZONES := "res://assets/data/world/zones.json"
const TERRAIN := "res://assets/data/world/terrain_tiles.json"
const REGIONS := "res://assets/data/world/regions.json"
const PLACES := "res://assets/data/world/places.json"

var _zones: Array = []
var _painted: Dictionary = {}
var _source := ""
var _selected := -1
var _new_zone := false
var _dirty := false
var _loading := false
var _available := false
var _pending_action := Callable()

var _list := ItemList.new()
var _name := LineEdit.new()
var _level := LineEdit.new()
var _modifier := LineEdit.new()
var _color := ColorPickerButton.new()
var _paint_mode := CheckButton.new()
var _map: MapPicker
var _cell_status := Label.new()
var _status := Label.new()
var _save: Button
var _form := VBoxContainer.new()
var _confirm := ConfirmationDialog.new()


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	var toolbar := HBoxContainer.new()
	add_child(toolbar)
	_button(toolbar, "Nova zona", func() -> void: _confirm_discard(_create_zone))
	_button(toolbar, "Recarregar", func() -> void: _confirm_discard(_reload))
	_save = _button(toolbar, "Salvar zona", _save_zone)
	_save.disabled = true
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_status)
	var split := HSplitContainer.new()
	split.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(split)
	var left := VBoxContainer.new()
	left.custom_minimum_size.x = 250
	left.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	split.add_child(left)
	_list.custom_minimum_size.y = 120
	_list.item_selected.connect(_select_zone)
	left.add_child(_list)
	_form.add_theme_constant_override("separation", 6)
	left.add_child(_form)
	_add_input("Nome", _name)
	_add_input("Nível", _level)
	_add_input("Modificador da chance de encontro", _modifier)
	var color_label := Label.new()
	color_label.text = "Cor no mapa"
	_form.add_child(color_label)
	_color.custom_minimum_size.y = 32
	_color.color_changed.connect(func(_value: Color) -> void: _form_changed())
	_form.add_child(_color)
	var right := VBoxContainer.new()
	right.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	right.size_flags_vertical = Control.SIZE_EXPAND_FILL
	split.add_child(right)
	var hint := Label.new()
	hint.text = "Clique no mapa para consultar um hexágono. Ative a pintura para atribuir a zona selecionada."
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	right.add_child(hint)
	_paint_mode.text = "Pintar zona selecionada"
	_paint_mode.toggled.connect(func(enabled: bool) -> void: _map.drag_paint_enabled = enabled)
	right.add_child(_paint_mode)
	_map = MapPicker.new()
	_map.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_map.show_zones(true)
	_map.cell_selected.connect(_select_cell)
	right.add_child(_map)
	_cell_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	right.add_child(_cell_status)
	_confirm.title = "Alterações pendentes"
	_confirm.dialog_text = "Descartar as alterações desta zona?"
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
			_status.text = "As zonas mudaram no disco. O formulário foi mantido."
		return
	_reload()


func _reload() -> void:
	var snapshot := Files.read_array(ZONES)
	var terrain := Files.read_array(TERRAIN)
	var regions := Files.read_array(REGIONS)
	var places := Files.read_array(PLACES)
	for result in [snapshot, terrain, regions, places]:
		if not result.ok:
			_set_error(result.error)
			return
	var zones: Array = snapshot.data
	var ids: Dictionary = {}
	var coords: Dictionary = {}
	for zone in zones:
		if zone is not Dictionary or not zone.get("id") is String or not zone.get("name") is String:
			_set_error("Há uma zona inválida no catálogo.")
			return
		var id: String = zone.id.strip_edges().to_lower()
		var atlas := Vector2i(int(zone.get("atlasX", -1)), int(zone.get("atlasY", -1)))
		if id.is_empty() or ids.has(id) or coords.has(atlas):
			_set_error("Há zonas com identificador ou tile repetido.")
			return
		ids[id] = true
		coords[atlas] = true
	var error := _map.load_map(terrain.data, regions.data, zones, places.data)
	if not error.is_empty():
		_set_error(error)
		return
	_source = snapshot.source
	_zones = zones
	_painted.clear()
	_list.clear()
	for index in _zones.size():
		var zone: Dictionary = _zones[index]
		_list.add_item(zone.name)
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
		_status.text = "Zonas carregadas."


func _set_error(message: String) -> void:
	_available = false
	_form.visible = false
	_save.disabled = true
	_status.text = message


func _select_zone(index: int) -> void:
	if index == _selected:
		return
	_restore_selection()
	_confirm_discard(func() -> void: _display_zone(index))


func _restore_selection() -> void:
	_list.deselect_all()
	if _selected >= 0 and _selected < _list.item_count:
		_list.select(_selected)


func _display_zone(index: int) -> void:
	_selected = index
	_new_zone = false
	_loading = true
	var zone: Dictionary = _zones[index]
	_name.text = str(zone.get("name", ""))
	_level.text = str(int(zone.get("level", 1)))
	_modifier.text = str(zone.get("encounterProbabilityModifier", 0))
	_color.color = Color.from_string(str(zone.get("color", "#808080")), Color.GRAY)
	_form.visible = true
	_restore_selection()
	_loading = false
	_dirty = false
	_save.disabled = true
	_cell_status.text = ""


func _create_zone() -> void:
	if not _available:
		return
	var used: Dictionary = {}
	for zone in _zones:
		used[Vector2i(int(zone.atlasX), int(zone.atlasY))] = true
	var atlas_x := 0
	while used.has(Vector2i(atlas_x, 0)):
		atlas_x += 1
	_zones.append({"id": "", "name": "", "level": 1, "encounterProbabilityModifier": 0,
		"atlasX": atlas_x, "atlasY": 0, "color": "#808080"})
	_list.add_item("Nova zona")
	_display_zone(_zones.size() - 1)
	_new_zone = true
	_mark_dirty()
	_name.grab_focus()


func _form_changed() -> void:
	if _loading or _selected < 0:
		return
	var zone: Dictionary = _zones[_selected]
	zone["name"] = _name.text.strip_edges()
	zone["color"] = "#" + _color.color.to_html(false)
	if _level.text.strip_edges().is_valid_int():
		zone["level"] = _level.text.strip_edges().to_int()
	var modifier := _modifier.text.strip_edges().replace(",", ".")
	if modifier.is_valid_float():
		zone["encounterProbabilityModifier"] = modifier.to_float()
	_map.queue_redraw()
	_mark_dirty()


func _select_cell(cell: Vector2i) -> void:
	if not _available or _selected < 0:
		return
	if _paint_mode.button_pressed:
		_painted[cell] = _selected
		_map.set_cell_zone(cell, _zones[_selected])
		_mark_dirty()
	_map.select_cell(cell)
	var info: Dictionary = _map.cell_info(cell)
	var place: Dictionary = info.place
	var level: Variant = place.get("level", info.zone.get("level", "?"))
	if level is float and level == floorf(level):
		level = int(level)
	_cell_status.text = "%s · %s · Nível %s · (%d, %d)" % [info.region.get("name", ""), info.zone.get("name", ""), level, cell.x, cell.y]
	if not place.is_empty():
		_cell_status.text += " · " + str(place.get("name", ""))


func _save_zone() -> void:
	if not _available or _selected < 0:
		return
	var name := _name.text.strip_edges()
	var level_text := _level.text.strip_edges()
	var modifier_text := _modifier.text.strip_edges().replace(",", ".")
	if name.is_empty():
		_status.text = "Informe o nome da zona."
		return
	if not level_text.is_valid_int() or level_text.to_int() < 1 or level_text.to_int() > 2147483647:
		_status.text = "Informe um nível inteiro positivo."
		return
	if not modifier_text.is_valid_float() or not is_finite(modifier_text.to_float()) or absf(modifier_text.to_float()) > 3.4028234663852886e38:
		_status.text = "Informe um modificador numérico válido."
		return
	var zone: Dictionary = _zones[_selected]
	zone["name"] = name
	zone["level"] = level_text.to_int()
	zone["encounterProbabilityModifier"] = modifier_text.to_float()
	zone["color"] = "#" + _color.color.to_html(false)
	if _new_zone:
		zone["id"] = _unique_id(name)
	var updated := _zones.duplicate(true)
	for entry in updated:
		entry.erase("cells")
	for cell in _painted:
		var target: Dictionary = updated[_painted[cell]]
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
		_status.text = "Zona salva."


func _unique_id(display_name: String) -> String:
	var pattern := RegEx.create_from_string("[^a-z0-9]+")
	var base := pattern.sub(display_name.to_lower(), "-", true).trim_prefix("-").trim_suffix("-")
	if base.is_empty():
		base = "zona"
	var candidate := base
	var number := 2
	while _id_exists(candidate):
		candidate = "%s-%d" % [base, number]
		number += 1
	return candidate


func _id_exists(candidate: String) -> bool:
	for index in _zones.size():
		if index != _selected and str(_zones[index].get("id", "")).nocasecmp_to(candidate) == 0:
			return true
	return false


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


func _button(parent: Control, title: String, callback: Callable) -> Button:
	var button := Button.new()
	button.text = title
	button.pressed.connect(callback)
	parent.add_child(button)
	return button
