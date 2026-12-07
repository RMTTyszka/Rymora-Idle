@tool
extends VBoxContainer

signal place_position_selected(cell: Variant)
signal places_changed

const ContentFiles = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const EncounterChances = preload("res://addons/rymora_content_editor/encounter_chances.gd")
const MasterFields = preload("res://addons/rymora_content_editor/master_fields.gd")
const MerchantFields = preload("res://addons/rymora_content_editor/merchant_fields.gd")
const ChurchFields = preload("res://addons/rymora_content_editor/church_fields.gd")
const PlaceServiceFields = preload("res://addons/rymora_content_editor/place_service_fields.gd")

const PLACES := "res://assets/data/world/places.json"
const MATERIALS := "res://assets/data/content/materials.json"
const ENCOUNTERS := "res://assets/data/content/encounters.json"
const WOODCUTTING := "woodcuttingMaterials"
const MASTERS := "masters"
const MERCHANTS := "merchants"
const CHURCHES := "churches"
const WORKSHOPS := {
	"forges": ["Forjas", "Forja", "Nenhuma forja neste lugar."],
	"tanneries": ["Curtumes", "Curtume", "Nenhum curtume neste lugar."],
	"sawmills": ["Serrarias", "Serraria", "Nenhuma serraria neste lugar."],
}
const IS_SAFE := "isSafe"
const IS_START := "isStart"
const LEGACY_IS_CITY := "isCity"
const LEGACY_ENCOUNTER_IDS := "encounterIds"
const EXPLORATION_ENCOUNTER_IDS := "explorationEncounterIds"
const TRAVEL_ENCOUNTER_IDS := "travelEncounterIds"
const ENCOUNTER_FIELDS := {EXPLORATION_ENCOUNTER_IDS: "exploration", TRAVEL_ENCOUNTER_IDS: "travel"}
const CHANCE_FIELDS := {EXPLORATION_ENCOUNTER_IDS: "explorationEncounterChances", TRAVEL_ENCOUNTER_IDS: "travelEncounterChances"}
const FIELDS := {
	WOODCUTTING: "Corte de madeira",
	EXPLORATION_ENCOUNTER_IDS: "Encontros de exploração",
	TRAVEL_ENCOUNTER_IDS: "Encontros de viagem",
}

var _places: Array = []
var _expected_source := ""
var _catalog_materials: Dictionary = {}
var _catalog_encounters: Dictionary = {}
var _overrides: Dictionary = {}
var _chance_values: Dictionary = {}
var _sections: Dictionary = {}
var _editing_id := ""
var _dirty := false
var _file_loaded := false
var _pending_navigation: Callable

var _place_list: OptionButton
var _map: MapPicker
var _status: Label
var _cell_status: Label
var _save_button: Button
var _discard: ConfirmationDialog
var _id_input: LineEdit
var _name_input: LineEdit
var _is_safe := CheckBox.new()
var _is_start := CheckBox.new()
var _level_input: LineEdit
var _x_input: LineEdit
var _y_input: LineEdit
var _choose_position := CheckButton.new()
var _master_fields := MasterFields.new()
var _merchant_fields := MerchantFields.new()
var _church_fields := ChurchFields.new()
var _workshop_fields := {}


func _init(map: MapPicker) -> void:
	_map = map


func _ready() -> void:
	add_theme_constant_override("separation", 10)
	var toolbar := HBoxContainer.new()
	add_child(toolbar)
	_place_list = OptionButton.new()
	_place_list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_place_list.fit_to_longest_item = false
	_place_list.item_selected.connect(_on_place_selected)
	toolbar.add_child(_place_list)
	_add_button(toolbar, "Recarregar", func(): _after_unsaved(_reload.bind(true)))
	_save_button = _add_button(toolbar, "Salvar lugar", _save_place)
	_save_button.disabled = true
	_status = _add_label(self, "")

	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.follow_focus = true
	add_child(scroll)
	var form := VBoxContainer.new()
	form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(form)
	_id_input = _add_input(form, "ID estável")
	_id_input.get_parent().visible = false
	_name_input = _add_input(form, "Nome do lugar")
	var flags := HBoxContainer.new()
	flags.add_theme_constant_override("separation", 16)
	form.add_child(flags)
	_is_safe.text = "Seguro"
	_is_safe.toggled.connect(func(_value: bool) -> void:
		_mark_dirty()
		_refresh_cell(false)
	)
	flags.add_child(_is_safe)
	_is_start.text = "Lugar inicial"
	_is_start.toggled.connect(func(_value: bool) -> void: _mark_dirty())
	flags.add_child(_is_start)
	_level_input = _add_input(form, "Nível do lugar")
	_choose_position.text = "Escolher posição no mapa"
	form.add_child(_choose_position)
	var coordinates := HBoxContainer.new()
	form.add_child(coordinates)
	_x_input = _add_input(coordinates, "X")
	_y_input = _add_input(coordinates, "Y")
	_x_input.text_changed.connect(func(_value: String): _refresh_cell())
	_y_input.text_changed.connect(func(_value: String): _refresh_cell())
	_cell_status = _add_label(form, "")
	for field in FIELDS:
		_add_override_section(form, field)
	for key in WORKSHOPS:
		var labels: Array = WORKSHOPS[key]
		_workshop_fields[key] = PlaceServiceFields.new(labels[0], labels[1], labels[2])
	for fields in [_merchant_fields, _church_fields] + _workshop_fields.values() + [_master_fields]:
		form.add_child(HSeparator.new())
		fields.edited.connect(_mark_dirty)
		form.add_child(fields)

	_discard = ConfirmationDialog.new()
	_discard.title = "Alterações pendentes"
	_discard.dialog_text = "Descartar as alterações deste lugar?"
	_discard.ok_button_text = "Descartar"
	_discard.confirmed.connect(_discard_changes)
	add_child(_discard)
	_open_place("")
	reload_data()


func reload_data() -> void:
	if is_node_ready():
		_reload(false)


func _reload(discard_changes: bool) -> void:
	var error := _load_catalogs()
	if not error.is_empty():
		_status.text = error
		return
	if _dirty and not discard_changes:
		_refresh_cell()
		return
	if _read_places():
		_open_place(_editing_id)
		_status.text = "Lugares carregados."


func _read_places() -> bool:
	var result := ContentFiles.read_array(PLACES)
	_file_loaded = result.ok
	_save_button.disabled = not _file_loaded
	if not _file_loaded:
		_status.text = result.error
		return false
	_places = result.data
	_expected_source = result.source
	_place_list.clear()
	_place_list.add_item("Selecionar lugar")
	_place_list.set_item_disabled(0, true)
	var sorted_places := _places.duplicate()
	sorted_places.sort_custom(func(a: Variant, b: Variant) -> bool: return ContentFiles.name_before(str(a.get("name", "")) if a is Dictionary else "", str(b.get("name", "")) if b is Dictionary else ""))
	for place in sorted_places:
		if not place is Dictionary or not place.get("id") is String or not place.get("name") is String:
			continue
		var x: Variant = place.get("x")
		var y: Variant = place.get("y")
		var label: String = place.name
		if (x is int or x is float) and (y is int or y is float):
			var cell := Vector2i(int(x), int(y))
			label = "%s · (%d, %d)" % [label, cell.x, cell.y]
		_place_list.add_item(label)
		_place_list.set_item_metadata(_place_list.item_count - 1, place.id)
	_place_list.disabled = _place_list.item_count == 1
	_map.set_places(_places)
	places_changed.emit()
	return true


func _load_catalogs() -> String:
	var data: Dictionary = {}
	for path in [MATERIALS, ENCOUNTERS]:
		var result := ContentFiles.read_array(path)
		if not result.ok:
			return result.error
		data[path] = result.data
	_catalog_materials = _index_catalog(data[MATERIALS], "id")
	_catalog_encounters = _index_catalog(data[ENCOUNTERS], "id")
	return ""


func _index_catalog(rows: Array, key: String) -> Dictionary:
	var catalog: Dictionary = {}
	for row in rows:
		if row is Dictionary and row.get(key) is String:
			var id: String = row[key]
			if not id.is_empty():
				catalog[id.to_lower()] = row
	return catalog


func _add_button(parent: Control, title: String, callback: Callable) -> Button:
	var button := Button.new()
	button.text = title
	button.pressed.connect(callback)
	parent.add_child(button)
	return button


func _add_label(parent: Control, text: String) -> Label:
	var label := Label.new()
	label.text = text
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	parent.add_child(label)
	return label


func _add_input(parent: Control, title: String) -> LineEdit:
	var group := VBoxContainer.new()
	group.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	parent.add_child(group)
	_add_label(group, title)
	var field := LineEdit.new()
	field.text_changed.connect(func(_value: String): _mark_dirty())
	group.add_child(field)
	return field


func _add_override_section(form: Control, field: String) -> void:
	form.add_child(HSeparator.new())
	var mode := CheckBox.new()
	mode.text = "Personalizar %s" % str(FIELDS[field]).to_lower()
	mode.toggled.connect(_on_override_toggled.bind(field))
	form.add_child(mode)
	var hint := _add_label(form, "")
	var options := VBoxContainer.new()
	form.add_child(options)
	_sections[field] = {"mode": mode, "hint": hint, "options": options}


func _on_place_selected(index: int) -> void:
	var id: String = _place_list.get_item_metadata(index)
	if id != _editing_id:
		_sync_place_selection()
		_after_unsaved(_open_place.bind(id))


func _sync_place_selection() -> void:
	for index in range(1, _place_list.item_count):
		if _place_list.get_item_metadata(index) == _editing_id:
			_place_list.select(index)
			return
	if _place_list.item_count > 0:
		_place_list.select(0)


func _after_unsaved(action: Callable) -> void:
	if not _dirty:
		action.call()
		return
	_pending_navigation = action
	_discard.popup_centered()


func _discard_changes() -> void:
	var action := _pending_navigation
	_pending_navigation = Callable()
	if action.is_valid():
		action.call()


func _find_place_index(id: String) -> int:
	if not id.is_empty():
		for index in _places.size():
			var entry: Variant = _places[index]
			if entry is Dictionary and str(entry.get("id", "")).nocasecmp_to(id) == 0:
				return index
	return -1


func _open_place(id: String) -> void:
	var index := _find_place_index(id)
	_load_form(_places[index] if index >= 0 else {})


func _open_draft(cell: Vector2i) -> void:
	_load_form({"x": cell.x, "y": cell.y})
	_status.text = "Novo lugar em (%d, %d)." % [cell.x, cell.y]


func _load_form(place: Dictionary) -> void:
	_editing_id = str(place.get("id", ""))
	_id_input.text = _editing_id if not _editing_id.is_empty() else ContentFiles.new_guid()
	_id_input.editable = false
	_name_input.text = str(place.get("name", ""))
	_is_safe.set_pressed_no_signal(place.get(_field_key(place, IS_SAFE), place.get(_field_key(place, LEGACY_IS_CITY), false)) == true)
	_is_start.set_pressed_no_signal(place.get(_field_key(place, IS_START), false) == true)
	_level_input.text = _coordinate_text(place.get("level"))
	_x_input.text = _coordinate_text(place.get("x"))
	_y_input.text = _coordinate_text(place.get("y"))
	_choose_position.button_pressed = false
	var legacy_encounters: Variant = place.get(_field_key(place, LEGACY_ENCOUNTER_IDS))
	_chance_values.clear()
	for field in FIELDS:
		var key := _field_key(place, field)
		var value: Variant = place.get(key)
		if ENCOUNTER_FIELDS.has(field) and not place.has(key) and legacy_encounters != null:
			value = _legacy_encounters(legacy_encounters, field) if legacy_encounters is Array else legacy_encounters
		_overrides[field] = value.duplicate() if value is Array else value
		if CHANCE_FIELDS.has(field):
			var chances: Variant = place.get(_field_key(place, CHANCE_FIELDS[field]), {})
			_chance_values[field] = {}
			if chances is Dictionary:
				for encounter_id in chances:
					_chance_values[field][encounter_id] = str(chances[encounter_id])
	_master_fields.load_masters(place.get(_field_key(place, MASTERS)))
	_merchant_fields.load_entries(place.get(_field_key(place, MERCHANTS)))
	_church_fields.load_entries(place.get(_field_key(place, CHURCHES)))
	for key in _workshop_fields:
		_workshop_fields[key].load_entries(place.get(_field_key(place, key)))
	_dirty = false
	_status.text = ""
	_sync_place_selection()
	_refresh_cell()


func _coordinate_text(value: Variant) -> String:
	if value is float and value == floorf(value):
		return str(int(value))
	return "" if value == null else str(value)


func _current_cell() -> Variant:
	var x_text := _x_input.text.strip_edges()
	var y_text := _y_input.text.strip_edges()
	if not x_text.is_valid_int() or not y_text.is_valid_int():
		return null
	var x := x_text.to_int()
	var y := y_text.to_int()
	if x < -2147483648 or x > 2147483647 or y < -2147483648 or y > 2147483647:
		return null
	return Vector2i(x, y)


func select_map_cell(cell: Vector2i) -> void:
	var info := _map.cell_info(cell)
	if info.is_empty():
		return
	if _choose_position.button_pressed:
		_move_to_cell(cell, info)
		return
	var place: Dictionary = info.place
	if place.is_empty():
		_open_draft_at(cell, info)
	elif place.id != _editing_id:
		_after_unsaved(_open_place.bind(place.id))


func _open_draft_at(cell: Vector2i, info: Dictionary) -> void:
	if _editing_id.is_empty() and _current_cell() == cell:
		return
	if not _is_walkable(info):
		_status.text = "Este hexágono não é caminhável e não pode ter lugar."
		return
	_after_unsaved(_open_draft.bind(cell))


func _move_to_cell(cell: Vector2i, info: Dictionary) -> void:
	var place: Dictionary = info.place
	if not place.is_empty() and place.id != _editing_id:
		_status.text = "Já existe um lugar nesse hexágono."
		return
	if not _is_walkable(info):
		_status.text = "Escolha um hexágono caminhável."
		return
	_choose_position.button_pressed = false
	if _current_cell() == cell:
		return
	_x_input.text = str(cell.x)
	_y_input.text = str(cell.y)
	_mark_dirty()
	_refresh_cell()


func stop_choosing_position() -> void:
	_choose_position.button_pressed = false


func refresh_map_details() -> void:
	_refresh_cell(false)


func _refresh_cell(focus_map := true) -> void:
	var cell: Variant = _current_cell()
	var info := _map.cell_info(cell) if cell is Vector2i else {}
	if focus_map and cell is Vector2i:
		place_position_selected.emit(cell)
	if info.is_empty():
		_cell_status.text = ""
	elif not _is_walkable(info):
		_cell_status.text = "Este hexágono não é caminhável."
	else:
		var zone: Dictionary = info.zone
		var danger_text := "Periculosidade %s" % _coordinate_text(zone.get("level")) if not zone.is_empty() else "Periculosidade não definida"
		var region_text := "Região %s" % info.region.get("name", "") if not info.region.is_empty() else "Região não definida"
		_cell_status.text = "%s · %s" % [danger_text, region_text]
	for field in FIELDS:
		_refresh_override(field, info)


func _is_walkable(info: Dictionary) -> bool:
	return not info.is_empty() and not info.get("blocked", false) and info.terrain.get("isWalkable", false) == true


func _allows_override(info: Dictionary, field: String) -> bool:
	if not _is_walkable(info):
		return false
	match field:
		WOODCUTTING:
			return info.terrain.get("allowsWoodcutting", false) == true
		EXPLORATION_ENCOUNTER_IDS, TRAVEL_ENCOUNTER_IDS:
			return not _is_safe.button_pressed and not info.region.get("isSafeSpot", false)
	return false


func _refresh_override(field: String, info: Dictionary) -> void:
	var section: Dictionary = _sections[field]
	var mode: CheckBox = section.mode
	var hint: Label = section.hint
	var options: VBoxContainer = section.options
	var values: Variant = _overrides[field]
	var allowed := _allows_override(info, field)
	mode.set_pressed_no_signal(values != null)
	mode.disabled = not allowed and values == null
	for child in options.get_children():
		options.remove_child(child)
		child.queue_free()
	if not allowed:
		_set_hint(hint, "Indisponível neste hexágono.")
		return
	if values == null:
		_set_hint(hint, _inherited_description(field, info))
		return
	if not values is Array:
		_set_hint(hint, "Lista inválida.")
		return

	_set_hint(hint, "")
	var catalog := _catalog_for(field)
	var keys := catalog.keys()
	keys.sort_custom(func(a: Variant, b: Variant) -> bool:
		var first: Dictionary = catalog[a]
		var second: Dictionary = catalog[b]
		if not ENCOUNTER_FIELDS.has(field) and int(first.get("level", 0)) != int(second.get("level", 0)):
			return int(first.get("level", 0)) < int(second.get("level", 0))
		return ContentFiles.name_before(str(first.get("name", "")), str(second.get("name", "")))
	)
	for key in keys:
		var entry: Dictionary = catalog[key]
		var id: String = entry.id
		var label := _option_label(field, entry)
		_add_option(options, field, id, label, _includes(values, id))
	for value in values:
		if value is String and not catalog.has(value.to_lower()):
			_add_option(options, field, value, "%s · Fora do catálogo" % value, true)


func _catalog_for(field: String) -> Dictionary:
	return _catalog_encounters if ENCOUNTER_FIELDS.has(field) else _catalog_materials


func _option_label(field: String, entry: Dictionary) -> String:
	if ENCOUNTER_FIELDS.has(field):
		return str(entry.get("name", entry.id))
	return "%s · Nível %s" % [entry.name, entry.get("level", 1)]


func _set_hint(hint: Label, text: String) -> void:
	hint.text = text
	hint.visible = not text.is_empty()


func _inherited_description(field: String, info: Dictionary) -> String:
	if ENCOUNTER_FIELDS.has(field):
		return ""
	var material_id := str(info.terrain.get("woodcuttingMaterial", ""))
	return "Herda do terreno · %s" % _catalog_materials.get(material_id.to_lower(), {}).get("name", "Nenhum material")


func _legacy_encounters(ids: Array, field: String) -> Array:
	var exploration := field == EXPLORATION_ENCOUNTER_IDS
	return ids.filter(func(id: Variant) -> bool:
		var encounter: Dictionary = _catalog_encounters.get(str(id).to_lower(), {})
		var kind := str(encounter.get(_field_key(encounter, "kind"), "")).strip_edges().to_lower()
		var is_exploration := kind == "exploration" or kind == "1"
		return is_exploration == exploration
	)


static func _field_key(record: Dictionary, key: String) -> String:
	if not record.has(key):
		for existing in record:
			if str(existing).nocasecmp_to(key) == 0:
				return existing
	return key


func _includes(values: Array, id: String) -> bool:
	for value in values:
		if value is String and value.nocasecmp_to(id) == 0:
			return true
	return false


func _add_option(options: VBoxContainer, field: String, id: String, label: String, selected: bool) -> void:
	if CHANCE_FIELDS.has(field):
		var row := HBoxContainer.new()
		var option := CheckBox.new()
		option.text = label
		option.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		option.set_pressed_no_signal(selected)
		row.add_child(option)
		var input := LineEdit.new()
		input.custom_minimum_size.x = 105
		input.placeholder_text = "Automático"
		input.text = str(_chance_values[field].get(id, ""))
		input.editable = selected
		input.text_changed.connect(func(value: String) -> void:
			_chance_values[field][id] = value
			_mark_dirty()
		)
		option.toggled.connect(func(enabled: bool) -> void:
			input.editable = enabled
			_on_option_toggled(enabled, field, id)
		)
		row.add_child(input)
		_add_label(row, "%")
		options.add_child(row)
		return
	var option := CheckBox.new()
	option.text = label
	option.set_pressed_no_signal(selected)
	option.toggled.connect(_on_option_toggled.bind(field, id))
	options.add_child(option)


func _on_override_toggled(enabled: bool, field: String) -> void:
	_overrides[field] = [] if enabled else null
	_mark_dirty()
	var cell: Variant = _current_cell()
	_refresh_override(field, _map.cell_info(cell) if cell is Vector2i else {})


func _on_option_toggled(enabled: bool, field: String, id: String) -> void:
	var values: Array = _overrides[field]
	if enabled:
		values.append(id)
	else:
		for index in range(values.size() - 1, -1, -1):
			if values[index] is String and values[index].nocasecmp_to(id) == 0:
				values.remove_at(index)
	_mark_dirty()


func _mark_dirty() -> void:
	_dirty = true
	_status.text = "Alterações ainda não salvas."


func _save_place() -> void:
	if not _file_loaded:
		return
	var error := _load_catalogs()
	if not error.is_empty():
		_status.text = error
		return
	var id := _id_input.text.strip_edges()
	var place_name := _name_input.text.strip_edges()
	var level_text := _level_input.text.strip_edges()
	if not level_text.is_empty() and (not level_text.is_valid_int() or level_text.to_int() < 1 or level_text.to_int() > 2147483647):
		_status.text = "Informe um nível inteiro positivo."
		return
	var cell: Variant = _current_cell()
	var info := _map.cell_info(cell) if cell is Vector2i else {}
	var current_index := _find_place_index(_editing_id)
	if id.is_empty() or place_name.is_empty():
		_status.text = "Preencha o ID e o nome do lugar."
		return
	if not _is_walkable(info):
		_status.text = "Escolha coordenadas de um hexágono caminhável."
		return
	var id_index := _find_place_index(id)
	if id_index >= 0 and id_index != current_index:
		_status.text = "Já existe um lugar com esse ID."
		return
	for index in _places.size():
		var entry: Variant = _places[index]
		if index != current_index and entry is Dictionary and entry.get("x") == cell.x and entry.get("y") == cell.y:
			_status.text = "Já existe um lugar nessas coordenadas."
			return

	var masters := _master_fields.serialize()
	var merchants := _merchant_fields.serialize()
	var churches := _church_fields.serialize()
	var workshops := {}
	for key in _workshop_fields:
		workshops[key] = _workshop_fields[key].serialize()
	for result in [masters, merchants, churches] + workshops.values():
		if not str(result.error).is_empty():
			_status.text = result.error
			return

	var place: Dictionary = _places[current_index].duplicate(true) if current_index >= 0 else {}
	_set_list(place, MASTERS, masters.masters)
	_set_list(place, MERCHANTS, merchants.entries)
	_set_list(place, CHURCHES, churches.entries)
	for key in workshops:
		_set_list(place, key, workshops[key].entries)
	place.merge({"id": id, "name": place_name, "x": cell.x, "y": cell.y}, true)
	place.erase(_field_key(place, LEGACY_IS_CITY))
	_set_flag(place, IS_SAFE, _is_safe.button_pressed)
	_set_flag(place, IS_START, _is_start.button_pressed)
	if level_text.is_empty():
		place.erase(_field_key(place, "level"))
	else:
		place[_field_key(place, "level")] = level_text.to_int()
	place.erase(_field_key(place, LEGACY_ENCOUNTER_IDS))
	for field in FIELDS:
		var key := _field_key(place, field)
		var values: Variant = _overrides[field]
		if values == null:
			place.erase(key)
			if CHANCE_FIELDS.has(field): place.erase(_field_key(place, CHANCE_FIELDS[field]))
			continue
		if not values is Array or (not values.is_empty() and not _allows_override(info, field)):
			_status.text = "%s tem uma lista incompatível com o hexágono." % FIELDS[field]
			_refresh_cell()
			return
		var canonical := _validate_options(field, values)
		if canonical.size() != values.size():
			_status.text = "%s contém opções inválidas ou repetidas." % FIELDS[field]
			_refresh_cell()
			return
		place[key] = canonical
		if CHANCE_FIELDS.has(field):
			var validation := EncounterChances.validate(canonical, _chance_values[field])
			if not validation.ok:
				_status.text = validation.error
				return
			var chance_key := _field_key(place, CHANCE_FIELDS[field])
			if validation.chances.is_empty(): place.erase(chance_key)
			else: place[chance_key] = validation.chances

	var updated := _places.duplicate()
	if current_index >= 0:
		updated[current_index] = place
	else:
		updated.append(place)
	if _is_start.button_pressed:
		_clear_other_starts(updated, id)
	var save_error := ContentFiles.save_array(PLACES, updated, _expected_source)
	if not save_error.is_empty():
		_status.text = save_error
		return
	if _read_places():
		_open_place(id)
		_status.text = "Lugar salvo."


static func _set_list(place: Dictionary, key: String, values: Array) -> void:
	if values.is_empty():
		place.erase(_field_key(place, key))
	else:
		place[_field_key(place, key)] = values


static func _set_flag(place: Dictionary, key: String, enabled: bool) -> void:
	if enabled:
		place[_field_key(place, key)] = true
	else:
		place.erase(_field_key(place, key))


static func _clear_other_starts(places: Array, start_id: String) -> void:
	for index in places.size():
		var entry: Variant = places[index]
		if entry is Dictionary and str(entry.get("id", "")) != start_id and entry.get(_field_key(entry, IS_START), false) == true:
			var cleared: Dictionary = entry.duplicate(true)
			cleared.erase(_field_key(cleared, IS_START))
			places[index] = cleared


func _validate_options(field: String, values: Array) -> Array:
	var catalog := _catalog_for(field)
	var result: Array = []
	for value in values:
		if value is String and catalog.has(value.to_lower()):
			var entry: Dictionary = catalog[value.to_lower()]
			var canonical: String = entry.id
			if not result.has(canonical):
				result.append(canonical)
	return result
