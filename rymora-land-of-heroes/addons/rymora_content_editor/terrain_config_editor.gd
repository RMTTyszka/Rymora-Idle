@tool
extends VBoxContainer

signal terrain_saved(terrain: Dictionary)
signal region_saved(region: Dictionary)

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const EncounterChances = preload("res://addons/rymora_content_editor/encounter_chances.gd")
const TERRAIN := "res://assets/data/world/terrain_tiles.json"
const REGIONS := "res://assets/data/world/regions.json"
const MATERIALS := "res://assets/data/content/materials.json"
const ENCOUNTERS := "res://assets/data/content/encounters.json"

var _map: MapPicker
var _terrain_snapshot := {}
var _region_snapshot := {}
var _materials: Array = []
var _encounters: Array = []
var _terrain_index := -1
var _region_index := -1
var _terrain_order: Array[int] = []
var _region_order: Array[int] = []
var _loading := false
var _terrain_dirty := false
var _region_dirty := false
var _terrain_select := OptionButton.new()
var _terrain_title := Label.new()
var _region_select := OptionButton.new()
var _speed := LineEdit.new()
var _modifier := LineEdit.new()
var _color := ColorPickerButton.new()
var _walkable := CheckBox.new()
var _mining := CheckBox.new()
var _woodcutting := CheckBox.new()
var _woodcutting_material := OptionButton.new()
var _hunting := CheckBox.new()
var _travel := ItemList.new()
var _chance_rows := VBoxContainer.new()
var _chance_values: Dictionary = {}
var _status := Label.new()


func _init(map: MapPicker) -> void:
	_map = map


func _ready() -> void:
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	add_child(scroll)
	var form := VBoxContainer.new()
	form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	form.add_theme_constant_override("separation", 8)
	scroll.add_child(form)
	form.add_child(_terrain_title)
	form.add_child(_terrain_select)
	_terrain_select.hide()
	_terrain_select.item_selected.connect(_on_terrain_selected)
	_add_label(form, "Velocidade de movimento (%)")
	form.add_child(_speed)
	_speed.text_changed.connect(func(_text: String) -> void: _mark_terrain_dirty())
	_add_label(form, "Modificador da chance de encontro")
	form.add_child(_modifier)
	_modifier.text_changed.connect(func(_text: String) -> void: _mark_terrain_dirty())
	_add_label(form, "Cor no mapa")
	form.add_child(_color)
	_color.color_changed.connect(func(_value: Color) -> void: _mark_terrain_dirty())
	_walkable.text = "Permite movimentação"
	form.add_child(_walkable)
	_walkable.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_mining.text = "Permite mineração"
	form.add_child(_mining)
	_mining.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_woodcutting.text = "Permite corte de madeira"
	form.add_child(_woodcutting)
	_woodcutting.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_add_label(form, "Material padrão de corte")
	form.add_child(_woodcutting_material)
	_woodcutting_material.item_selected.connect(func(_index: int) -> void: _mark_terrain_dirty())
	_hunting.text = "Permite caça"
	form.add_child(_hunting)
	_hunting.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_add_button(form, "Salvar terreno", _save_terrain)
	_add_button(form, "Descartar alterações do terreno", _discard_terrain)
	form.add_child(HSeparator.new())
	_add_label(form, "Encontros de viagem e coleta")
	form.add_child(_region_select)
	_region_select.item_selected.connect(_on_region_selected)
	_configure_encounter_list(_travel)
	form.add_child(_travel)
	form.add_child(_chance_rows)
	_add_button(form, "Salvar encontros", _save_region)
	_add_button(form, "Descartar alterações dos encontros", _discard_region)
	_add_button(form, "Recarregar catálogos", reload_data)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	form.add_child(_status)
	reload_data()


func _configure_encounter_list(list: ItemList) -> void:
	list.select_mode = ItemList.SELECT_MULTI
	list.allow_reselect = true
	list.custom_minimum_size = Vector2(260, 140)
	list.multi_selected.connect(func(_index: int, _selected: bool) -> void:
		_mark_region_dirty()
		_refresh_chance_rows()
	)


func reload_data() -> void:
	if not is_node_ready(): return
	if _terrain_dirty or _region_dirty:
		_status.text = "Há alterações pendentes. Salve antes de recarregar ou trocar o terreno."
		return
	var catalogs: Dictionary = {}
	for path in [TERRAIN, REGIONS, MATERIALS, ENCOUNTERS]:
		var result := Files.read_array(path)
		if not result.ok:
			_status.text = result.error
			return
		catalogs[path] = result
	var previous_terrain := _selected_id(_terrain_select)
	var previous_region := _selected_id(_region_select)
	_terrain_snapshot = catalogs[TERRAIN]
	_region_snapshot = catalogs[REGIONS]
	_materials = catalogs[MATERIALS].data
	_encounters = catalogs[ENCOUNTERS].data
	_loading = true
	_terrain_select.clear()
	_terrain_order.clear()
	for index in _terrain_snapshot.data.size():
		_terrain_order.append(index)
	_terrain_order.sort_custom(func(a: int, b: int) -> bool: return Files.name_before(MapPicker.terrain_label(str(_terrain_snapshot.data[a].type)), MapPicker.terrain_label(str(_terrain_snapshot.data[b].type))))
	for index in _terrain_order:
		var entry: Dictionary = _terrain_snapshot.data[index]
		_add_choice(_terrain_select, MapPicker.terrain_label(str(entry.type)), str(entry.type), previous_terrain)
	_region_select.clear()
	_add_choice(_region_select, "Padrão do terreno", "", previous_region)
	_region_order.clear()
	for index in _region_snapshot.data.size():
		_region_order.append(index)
	_region_order.sort_custom(func(a: int, b: int) -> bool: return Files.name_before(str(_region_snapshot.data[a].name), str(_region_snapshot.data[b].name)))
	for index in _region_order:
		var entry: Dictionary = _region_snapshot.data[index]
		_add_choice(_region_select, str(entry.name), str(entry.id), previous_region)
	_fill_material(_woodcutting_material, "")
	_terrain_index = _terrain_order[_terrain_select.selected] if _terrain_select.selected >= 0 else -1
	_region_index = _region_order[_region_select.selected - 1] if _region_select.selected > 0 else -1
	_loading = false
	_show_terrain()
	_show_region()
	_status.text = "Configurações carregadas."


func _add_choice(option: OptionButton, title: String, id: String, selected: String) -> void:
	option.add_item(title)
	option.set_item_metadata(option.item_count - 1, id)
	if id == selected: option.select(option.item_count - 1)


func _selected_id(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option.selected >= 0 else ""


func _fill_material(option: OptionButton, value: String) -> void:
	option.clear()
	_add_choice(option, "Nenhum", "", value)
	var materials := _materials.filter(func(item: Variant) -> bool: return item is Dictionary)
	materials.sort_custom(func(a: Dictionary, b: Dictionary) -> bool:
		if int(a.get("level", 0)) != int(b.get("level", 0)):
			return int(a.get("level", 0)) < int(b.get("level", 0))
		return Files.name_before(str(a.get("name", "")), str(b.get("name", "")))
	)
	for material in materials:
		if material is Dictionary and material.get("name") is String:
			_add_choice(option, "%s · nível %s" % [material.name, material.get("level", 1)], str(material.get("id", material.name)), value)
	if not value.is_empty() and _selected_id(option) != value:
		_add_choice(option, "%s · fora do catálogo" % value, value, value)


func _on_terrain_selected(index: int) -> void:
	if _terrain_dirty or _region_dirty:
		_terrain_select.select(_terrain_order.find(_terrain_index))
		_status.text = "Salve as alterações pendentes antes de trocar o terreno."
		return
	_terrain_index = _terrain_order[index]
	_show_terrain()
	_show_region()


func select_terrain(id: String) -> bool:
	if _selected_id(_terrain_select) == id: return true
	if _terrain_dirty or _region_dirty:
		_status.text = "Salve ou descarte as alterações antes de trocar o terreno."
		return false
	for index in _terrain_select.item_count:
		if str(_terrain_select.get_item_metadata(index)) == id:
			_terrain_select.select(index)
			_on_terrain_selected(index)
			return true
	return false


func selected_terrain_id() -> String:
	return _selected_id(_terrain_select)


func _on_region_selected(index: int) -> void:
	if _region_dirty:
		_region_select.select(_region_order.find(_region_index) + 1)
		_status.text = "Salve os encontros antes de trocar a região."
		return
	_region_index = _region_order[index - 1] if index > 0 else -1
	_show_region()


func _show_terrain() -> void:
	if _terrain_index < 0 or _terrain_index >= _terrain_snapshot.data.size(): return
	var entry: Dictionary = _terrain_snapshot.data[_terrain_index]
	_loading = true
	_terrain_title.text = "Configurações · %s" % MapPicker.terrain_label(str(entry.type))
	_speed.text = str(entry.get("moveSpeed", 0))
	_modifier.text = str(int(entry.get("encounterRateModifier", 0)))
	_color.color = Color.from_string(str(entry.get("color", "")), Color.DIM_GRAY)
	_walkable.button_pressed = bool(entry.get("isWalkable", false))
	_mining.button_pressed = bool(entry.get("allowsMining", false))
	_woodcutting.button_pressed = bool(entry.get("allowsWoodcutting", false))
	_fill_material(_woodcutting_material, str(entry.get("woodcuttingMaterial", "")))
	_hunting.button_pressed = bool(entry.get("allowsHunting", false))
	_loading = false


func _show_region() -> void:
	if _terrain_index < 0: return
	if _region_index < 0:
		_loading = true
		_set_chances(_terrain_snapshot.data[_terrain_index].get("travelEncounterChances", {}))
		_fill_encounters(_travel, _terrain_snapshot.data[_terrain_index].get("travelEncounterIds", []))
		_refresh_chance_rows()
		_loading = false
		return
	var region: Dictionary = _region_snapshot.data[_region_index]
	var by_terrain: Dictionary = region.get("encountersByTerrain", {})
	var terrain := _selected_id(_terrain_select)
	if not by_terrain.has(terrain):
		_loading = true
		_set_chances(_terrain_snapshot.data[_terrain_index].get("travelEncounterChances", {}))
		_fill_encounters(_travel, _terrain_snapshot.data[_terrain_index].get("travelEncounterIds", []))
		_refresh_chance_rows()
		_loading = false
		return
	var table: Variant = by_terrain.get(terrain, {})
	var travel: Array = []
	if table is Dictionary:
		travel = table.get("travel", [])
	elif table is Array:
		for id in table:
			var kind := ""
			for encounter in _encounters:
				if str(encounter.get("id", "")).nocasecmp_to(str(id)) == 0:
					kind = str(encounter.get("kind", "")).to_lower()
			if kind != "exploration" and kind != "1": travel.append(id)
	_loading = true
	_set_chances(table.get("travelChances", {}) if table is Dictionary else {})
	_fill_encounters(_travel, travel)
	_refresh_chance_rows()
	_loading = false


func _set_chances(chances: Variant) -> void:
	_chance_values.clear()
	if chances is Dictionary:
		for id in chances:
			_chance_values[id] = str(chances[id])


func _refresh_chance_rows() -> void:
	for child in _chance_rows.get_children():
		_chance_rows.remove_child(child)
		child.queue_free()
	for index in _travel.get_selected_items():
		var id := str(_travel.get_item_metadata(index))
		var row := HBoxContainer.new()
		var label := Label.new()
		label.text = _travel.get_item_text(index)
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(label)
		var input := LineEdit.new()
		input.custom_minimum_size.x = 105
		input.placeholder_text = "Automático"
		input.text = str(_chance_values.get(id, ""))
		input.text_changed.connect(func(value: String) -> void:
			_chance_values[id] = value
			_mark_region_dirty()
		)
		row.add_child(input)
		_add_label(row, "%")
		_chance_rows.add_child(row)


func _fill_encounters(list: ItemList, selected: Array) -> void:
	list.clear()
	var known: Array[String] = []
	var ordered := _encounters.duplicate()
	ordered.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(str(a.get("name", "")), str(b.get("name", ""))))
	for encounter in ordered:
		var id := str(encounter.get("id", ""))
		if id.is_empty(): continue
		known.append(id.to_lower())
		list.add_item(str(encounter.get("name", id)))
		list.set_item_metadata(list.item_count - 1, id)
		if _contains_id(selected, id): list.select(list.item_count - 1, false)
	for id in selected:
		if not known.has(str(id).to_lower()):
			list.add_item("%s · fora do catálogo" % id)
			list.set_item_metadata(list.item_count - 1, id)
			list.select(list.item_count - 1, false)


func _contains_id(values: Array, id: String) -> bool:
	return values.any(func(value: Variant) -> bool: return str(value).nocasecmp_to(id) == 0)


func _mark_terrain_dirty() -> void:
	if not _loading:
		_terrain_dirty = true
		_status.text = "Terreno com alterações não salvas."


func _mark_region_dirty() -> void:
	if not _loading:
		_region_dirty = true
		_status.text = "Encontros com alterações não salvas."


func _discard_terrain() -> void:
	_terrain_dirty = false
	_show_terrain()
	_status.text = "Alterações do terreno descartadas."


func _discard_region() -> void:
	_region_dirty = false
	_show_region()
	_status.text = "Alterações dos encontros descartadas."


func _save_terrain() -> void:
	if _terrain_index < 0: return
	var speed := _speed.text.strip_edges().replace(",", ".")
	var modifier := _modifier.text.strip_edges()
	if not speed.is_valid_float() or not is_finite(speed.to_float()) or speed.to_float() < 0 or speed.to_float() > 3.4e38 or (_walkable.button_pressed and speed.to_float() < 1.4e-45):
		_status.text = "Informe uma velocidade válida; terrenos caminháveis precisam de velocidade maior que zero."
		return
	if not modifier.is_valid_int() or modifier.to_int() < -2147483648 or modifier.to_int() > 2147483647:
		_status.text = "Informe um modificador inteiro válido."
		return
	var material_catalog := Files.read_array(MATERIALS)
	if not material_catalog.ok:
		_status.text = material_catalog.error
		return
	var wood := _selected_id(_woodcutting_material)
	if not wood.is_empty() and not material_catalog.data.any(func(material: Variant) -> bool: return material is Dictionary and str(material.get("id", material.get("name", ""))).nocasecmp_to(wood) == 0):
		_status.text = "O material %s não está mais no catálogo. Recarregue e escolha outro." % wood
		return
	var terrain: Dictionary = _terrain_snapshot.data[_terrain_index]
	for cell in _map.used_cells():
		var info: Dictionary = _map.cell_info(cell)
		if str(info.terrain.get("type", "")) != str(terrain.type) or info.place.is_empty(): continue
		if not _walkable.button_pressed or (not _woodcutting.button_pressed and MapPicker.has_custom_entries(info.place, ["woodcuttingMaterials"])):
			_status.text = "O lugar %s em (%d, %d) usa este terreno e ficaria incompatível." % [info.place.name, cell.x, cell.y]
			return
	var updated: Array = _terrain_snapshot.data.duplicate(true)
	var entry: Dictionary = updated[_terrain_index]
	entry.moveSpeed = speed.to_float()
	entry.encounterRateModifier = modifier.to_int()
	entry.color = "#" + _color.color.to_html(false)
	entry.isWalkable = _walkable.button_pressed
	entry.allowsMining = _mining.button_pressed
	entry.allowsWoodcutting = _woodcutting.button_pressed
	entry.allowsHunting = _hunting.button_pressed
	_set_optional(entry, "woodcuttingMaterial", wood)
	var error := Files.save_array(TERRAIN, updated, _terrain_snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_terrain_snapshot = Files.read_array(TERRAIN)
	_terrain_dirty = false
	_status.text = "Terreno salvo."
	terrain_saved.emit(_terrain_snapshot.data[_terrain_index])


func _set_optional(entry: Dictionary, field: String, value: String) -> void:
	if value.is_empty(): entry.erase(field)
	else: entry[field] = value


func _save_region() -> void:
	if _terrain_index < 0: return
	var selected := _selected_encounters(_travel)
	var validation := EncounterChances.validate(selected, _chance_values)
	if not validation.ok:
		_status.text = validation.error
		return
	var catalog := Files.read_array(ENCOUNTERS)
	if not catalog.ok:
		_status.text = catalog.error
		return
	for id in _selected_encounters(_travel):
		if not catalog.data.any(func(encounter: Variant) -> bool: return encounter is Dictionary and str(encounter.get("id", "")).nocasecmp_to(str(id)) == 0):
			_status.text = "O encontro %s não está mais no catálogo. Recarregue e ajuste a seleção." % id
			return
	if _region_index < 0:
		var updated_terrain: Array = _terrain_snapshot.data.duplicate(true)
		updated_terrain[_terrain_index]["travelEncounterIds"] = selected
		if validation.chances.is_empty(): updated_terrain[_terrain_index].erase("travelEncounterChances")
		else: updated_terrain[_terrain_index]["travelEncounterChances"] = validation.chances
		var terrain_error := Files.save_array(TERRAIN, updated_terrain, _terrain_snapshot.source)
		if not terrain_error.is_empty():
			_status.text = terrain_error
			return
		_terrain_snapshot = Files.read_array(TERRAIN)
		_region_dirty = false
		_status.text = "Encontros do terreno salvos."
		terrain_saved.emit(_terrain_snapshot.data[_terrain_index])
		return
	var updated: Array = _region_snapshot.data.duplicate(true)
	var region: Dictionary = updated[_region_index]
	var by_terrain: Dictionary = region.get("encountersByTerrain", {}).duplicate(true)
	var key := _selected_id(_terrain_select)
	var existing: Variant = by_terrain.get(key, {})
	var table: Dictionary = existing.duplicate(true) if existing is Dictionary else {}
	table["travel"] = selected
	if validation.chances.is_empty(): table.erase("travelChances")
	else: table["travelChances"] = validation.chances
	by_terrain[key] = table
	region.encountersByTerrain = by_terrain
	var error := Files.save_array(REGIONS, updated, _region_snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_region_snapshot = Files.read_array(REGIONS)
	_region_dirty = false
	_status.text = "Encontros da região salvos."
	region_saved.emit(_region_snapshot.data[_region_index])


func _selected_encounters(list: ItemList) -> Array:
	var result: Array = []
	for index in list.get_selected_items(): result.append(list.get_item_metadata(index))
	return result


func _add_label(parent: Control, text: String) -> Label:
	var label := Label.new()
	label.text = text
	parent.add_child(label)
	return label


func _add_button(parent: Control, text: String, action: Callable) -> void:
	var button := Button.new()
	button.text = text
	button.pressed.connect(action)
	parent.add_child(button)
