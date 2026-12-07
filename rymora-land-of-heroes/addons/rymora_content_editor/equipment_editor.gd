@tool
extends VBoxContainer

const Files = preload("res://addons/rymora_content_editor/content_files.gd")

const WEAPONS_PATH := "res://assets/data/content/weapons.json"
const EQUIPMENT_PATH := "res://assets/data/content/equipment.json"
const MATERIALS_PATH := "res://assets/data/content/materials.json"
const CRAFTING_MATERIAL := "craftingMaterial"
const CRAFTING_QUANTITY := "craftingMaterialQuantity"
const MATERIAL_KINDS := {"Ore": "Minério", "Wood": "Madeira"}
const KINDS := {"Weapon": "Arma", "Shield": "Escudo", "Catalyst": "Catalisador", "Armor": "Armadura de peito", "Other": "Outro equipamento"}
const ALL_SLOTS := {
	"MainHand": "Mão principal", "Offhand": "Mão secundária", "Head": "Cabeça", "Neck": "Pescoço",
	"Chest": "Peito", "Wrist": "Pulso", "Hand": "Mãos", "Finger": "Dedo",
	"Waist": "Cintura", "Feet": "Pés",
}
const SIZES := {"Light": "Leve", "Medium": "Médio", "Heavy": "Pesado"}
const DAMAGE_CATEGORIES := {
	"Smashing": "Concussão", "Piercing": "Perfuração", "Cutting": "Corte",
}
const WEAPON_TRAITS := {"Ranged": "À distância", "Exotic": "Exótica"}
const WEAPON_LABELS := {
	"attackSpeed": "Tempo entre ataques (s)", "baseDamage": "Dano base", "sizeMultiplier": "Multiplicador de porte",
	"hitModifier": "Modificador de acerto", "penetration": "Penetração", "counterPotential": "Potencial de contra-ataque",
}
const ARMOR_LABELS := {"protection": "Proteção", "evasion": "Evasão"}
const MAX_FLOAT := 3.4028234663852886e38

var _catalogs: Dictionary = {}
var _materials: Dictionary = {}
var _items: Array[Dictionary] = []
var _selected := -1
var _dirty := false
var _pending_action := Callable()
var _active_slot := "MainHand"

var _list := ItemList.new()
var _empty := Label.new()
var _slot_buttons: Dictionary = {}
var _form := VBoxContainer.new()
var _title := Label.new()
var _status := Label.new()
var _name := LineEdit.new()
var _kind := OptionButton.new()
var _kind_row := VBoxContainer.new()
var _weapon_form := VBoxContainer.new()
var _armor_form := VBoxContainer.new()
var _size := OptionButton.new()
var _damage_category := OptionButton.new()
var _trait_checks: Dictionary = {}
var _armor_category := OptionButton.new()
var _weapon_values: Dictionary = {}
var _armor_values: Dictionary = {}
var _crafting_material := OptionButton.new()
var _crafting_quantity_row := VBoxContainer.new()
var _crafting_quantity := LineEdit.new()
var _save := Button.new()
var _confirm := ConfirmationDialog.new()


func _ready() -> void:
	var split := HSplitContainer.new()
	split.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(split)
	var browser := VBoxContainer.new()
	browser.custom_minimum_size.x = 300
	split.add_child(browser)
	var slot_label := Label.new()
	slot_label.text = "Slot de equipamento"
	browser.add_child(slot_label)
	var slot_grid := GridContainer.new()
	slot_grid.columns = 2
	browser.add_child(slot_grid)
	for slot in Files.keys_by_label(ALL_SLOTS):
		var button := Button.new()
		button.text = ALL_SLOTS[slot]
		button.toggle_mode = true
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.pressed.connect(_on_slot_button_pressed.bind(slot))
		slot_grid.add_child(button)
		_slot_buttons[slot] = button
	_update_slot_buttons()
	var actions := HBoxContainer.new()
	browser.add_child(actions)
	_add_button(actions, "Novo", func() -> void: _confirm_discard(func() -> void: _display_item(-1)))
	_add_button(actions, "Recarregar", func() -> void: _confirm_discard(func() -> void: _reload(_read_catalogs(), Files.read_array(MATERIALS_PATH))))
	_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_list.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_list.item_selected.connect(_on_item_selected)
	browser.add_child(_list)
	_empty.text = "Nenhum equipamento cadastrado."
	_empty.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_empty.size_flags_vertical = Control.SIZE_EXPAND_FILL
	browser.add_child(_empty)

	var detail := VBoxContainer.new()
	detail.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	split.add_child(detail)
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.follow_focus = true
	detail.add_child(scroll)
	_form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_form.add_theme_constant_override("separation", 10)
	scroll.add_child(_form)
	_title.add_theme_font_size_override("font_size", 19)
	_form.add_child(_title)
	_add_field(_form, "Nome", _name)
	_form.add_child(_kind_row)
	_add_field(_kind_row, "Tipo", _kind)
	_kind.item_selected.connect(func(_index: int) -> void: _show_kind())

	_form.add_child(_weapon_form)
	_add_field(_weapon_form, "Porte", _size)
	_add_field(_weapon_form, "Categoria de dano", _damage_category)
	_fill_options(_size, SIZES, "")
	_fill_options(_damage_category, DAMAGE_CATEGORIES, "")
	var traits_label := Label.new()
	traits_label.text = "Características"
	_weapon_form.add_child(traits_label)
	for trait_id in WEAPON_TRAITS:
		var check := CheckBox.new()
		check.text = WEAPON_TRAITS[trait_id]
		check.toggled.connect(func(_pressed: bool) -> void: _mark_dirty())
		_weapon_form.add_child(check)
		_trait_checks[trait_id] = check
	_build_number_fields(_weapon_form, _weapon_values, WEAPON_LABELS)
	_form.add_child(_armor_form)
	_add_field(_armor_form, "Categoria da armadura", _armor_category)
	_fill_options(_armor_category, SIZES, "")
	_build_number_fields(_armor_form, _armor_values, ARMOR_LABELS)
	_build_crafting_fields()

	_save.text = "Salvar equipamento"
	_save.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	_save.pressed.connect(_save_item)
	detail.add_child(_save)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	detail.add_child(_status)
	_confirm.title = "Alterações pendentes"
	_confirm.dialog_text = "Descartar as alterações deste formulário?"
	_confirm.get_ok_button().text = "Descartar"
	_confirm.get_cancel_button().text = "Continuar editando"
	_confirm.confirmed.connect(_discard_changes)
	add_child(_confirm)
	reload_data()


func reload_data() -> void:
	var catalogs := _read_catalogs()
	var materials := Files.read_array(MATERIALS_PATH)
	if _same_catalogs(catalogs) and materials.source == _materials.get("source"):
		return
	if _dirty:
		_status.text = "Os catálogos mudaram no disco. O formulário foi mantido."
		return
	_reload(catalogs, materials)


func _reload(catalogs: Dictionary, materials: Dictionary) -> void:
	_load_materials(materials)
	_load_catalogs(catalogs, _selected_name())


func _load_catalogs(catalogs: Dictionary, selected_name: String) -> void:
	_catalogs = catalogs
	_items.clear()
	_list.clear()
	var message := _catalog_error(catalogs)
	_form.visible = message.is_empty()
	_empty.visible = false
	_list.visible = true
	if not message.is_empty():
		_selected = -1
		_save.disabled = true
		_status.text = message
		return
	var selection := -1
	for path in catalogs:
		var records: Array = catalogs[path].data
		for index in range(records.size()):
			var record: Dictionary = records[index]
			var item_name := str(_get_field(record, "name", ""))
			var slot := str(_get_field(record, "slot", "MainHand" if path == WEAPONS_PATH else ""))
			if _slot_group(slot).nocasecmp_to(_active_slot) != 0:
				continue
			_items.append({"path": path, "index": index, "name": item_name})
	_items.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(a.name, b.name))
	for index in _items.size():
		var item_name: String = _items[index].name
		_list.add_item(item_name)
		if not selected_name.is_empty() and item_name.nocasecmp_to(selected_name) == 0:
			selection = index
	_empty.visible = _items.is_empty()
	_list.visible = not _items.is_empty()
	if selection < 0 and not _items.is_empty():
		selection = 0
	_display_item(selection)


func _display_item(index: int) -> void:
	if not _form.visible:
		return
	_selected = index
	_restore_list_selection()
	var record := _item_at(index)
	var path: String = _items[index].path if index >= 0 else WEAPONS_PATH
	_title.text = "Novo equipamento" if index < 0 else "Editar equipamento"
	_name.editable = true
	_name.text = str(_get_field(record, "name", ""))
	var allowed_kinds := _kinds_for_slot(_active_slot)
	var kind: String = _kind_for(path, record) if index >= 0 else allowed_kinds.keys()[0]
	if index >= 0 and _active_slot == "Offhand":
		if kind == "Weapon":
			allowed_kinds = {"Weapon": KINDS.Weapon}
		else:
			allowed_kinds.erase("Weapon")
	_fill_options(_kind, allowed_kinds, kind)
	_kind_row.visible = allowed_kinds.size() > 1
	_kind.disabled = allowed_kinds.size() == 1
	_show_kind()
	_select_option(_size, str(_get_field(record, "size", "")))
	_select_option(_damage_category, str(_get_field(record, "damageCategory", "")))
	var stored_traits: Variant = _get_field(record, "traits", [])
	for trait_id in _trait_checks:
		var selected := false
		if stored_traits is Array:
			for stored in stored_traits:
				if str(stored).nocasecmp_to(trait_id) == 0:
					selected = true
		_trait_checks[trait_id].set_pressed_no_signal(selected)
	_select_option(_armor_category, str(_get_field(record, "category", "")))
	_select_option(_crafting_material, str(_get_field(record, CRAFTING_MATERIAL, "")))
	_crafting_quantity.text = str(_get_field(record, CRAFTING_QUANTITY, 1))
	_show_crafting_quantity()
	for key in _weapon_values:
		var default := "0"
		if key == "attackSpeed" or key == "baseDamage":
			default = ""
		elif key == "sizeMultiplier":
			default = "1"
		_weapon_values[key].text = str(_get_field(record, key, default))
	for key in _armor_values:
		_armor_values[key].text = str(_get_field(record, key, 0))
	_dirty = false
	_save.disabled = index < 0
	_status.text = ""


func _show_kind() -> void:
	var kind := _option_value(_kind)
	_weapon_form.visible = kind == "Weapon"
	_armor_form.visible = kind == "Armor"


func _on_slot_button_pressed(slot: String) -> void:
	_update_slot_buttons()
	if slot != _active_slot:
		_confirm_discard(func() -> void: _set_active_slot(slot))


func _update_slot_buttons() -> void:
	for slot in _slot_buttons:
		_slot_buttons[slot].set_pressed_no_signal(slot == _active_slot)


func _set_active_slot(slot: String) -> void:
	_active_slot = slot
	_update_slot_buttons()
	_load_catalogs(_catalogs, "")


func _on_item_selected(index: int) -> void:
	if index == _selected:
		return
	_restore_list_selection()
	_confirm_discard(func() -> void: _display_item(index))


func _restore_list_selection() -> void:
	_list.deselect_all()
	if _selected >= 0:
		_list.select(_selected)


func _confirm_discard(action: Callable) -> void:
	if _dirty:
		_pending_action = action
		_confirm.popup_centered()
	else:
		action.call()


func _discard_changes() -> void:
	_dirty = false
	var action := _pending_action
	_pending_action = Callable()
	if action.is_valid():
		action.call()


func _mark_dirty() -> void:
	_dirty = true
	_save.disabled = false
	_status.text = "Alterações ainda não salvas."


func _save_item() -> void:
	var item_name := _name.text.strip_edges()
	if item_name.is_empty():
		_status.text = "Informe o nome do equipamento."
		return
	for path in _catalogs:
		var records: Array = _catalogs[path].data
		for index in range(records.size()):
			if _selected >= 0 and _items[_selected].path == path and _items[_selected].index == index:
				continue
			if item_name.nocasecmp_to(str(_get_field(records[index], "name", ""))) == 0:
				_status.text = "Já existe um equipamento com esse nome."
				return
	var fresh := _read_catalogs()
	var message := _catalog_error(fresh)
	if not message.is_empty():
		_status.text = message
		return
	if not _same_catalogs(fresh):
		_status.text = "Os catálogos mudaram no disco. Recarregue antes de salvar."
		return
	var record := _item_at(_selected).duplicate(true)
	if str(_get_field(record, "id", "")).is_empty():
		_set_field(record, "id", Files.new_guid())
	_set_field(record, "name", item_name)
	message = _apply_fields(record)
	if not message.is_empty():
		_status.text = message
		return
	var path := WEAPONS_PATH if _option_value(_kind) == "Weapon" else EQUIPMENT_PATH
	var entries: Array = _catalogs[path].data.duplicate()
	if _selected < 0:
		entries.append(record)
	else:
		entries[_items[_selected].index] = record
	message = Files.save_array(path, entries, _catalogs[path].source)
	if not message.is_empty():
		_status.text = message
		return
	_load_catalogs(_read_catalogs(), item_name)
	if _form.visible:
		_status.text = "Equipamento salvo."


func _apply_fields(record: Dictionary) -> String:
	var slot := _active_slot
	if slot.is_empty():
		return "Selecione a posição do equipamento."
	record.erase(_field_key(record, "level"))
	_set_field(record, "slot", slot)
	var crafting_error := _apply_crafting(record)
	if not crafting_error.is_empty():
		return crafting_error
	match _option_value(_kind):
		"Weapon":
			var size := _option_value(_size)
			var category := _option_value(_damage_category)
			if size.is_empty() or category.is_empty():
				return "Selecione o porte e a categoria de dano da arma."
			_set_field(record, "size", size)
			_set_field(record, "damageCategory", category)
			var traits: Array[String] = []
			for trait_id in _trait_checks:
				if _trait_checks[trait_id].button_pressed:
					traits.append(trait_id)
			if traits.is_empty():
				record.erase(_field_key(record, "traits"))
			else:
				_set_field(record, "traits", traits)
			return _apply_numbers(record, _weapon_values, WEAPON_LABELS)
		"Armor":
			var category := _option_value(_armor_category)
			if category.is_empty():
				return "Selecione a categoria da armadura."
			_set_field(record, "category", category)
			return _apply_numbers(record, _armor_values, ARMOR_LABELS)
		"Shield", "Catalyst":
			_set_field(record, "kind", _option_value(_kind))
		"Other":
			record.erase(_field_key(record, "kind"))
	return ""


func _apply_crafting(record: Dictionary) -> String:
	var material := _option_value(_crafting_material)
	if material.is_empty():
		record.erase(_field_key(record, CRAFTING_MATERIAL))
		record.erase(_field_key(record, CRAFTING_QUANTITY))
		return ""
	var quantity := _crafting_quantity.text.strip_edges()
	if not quantity.is_valid_int() or quantity.to_int() < 1:
		return "Informe uma quantidade de material inteira e maior que zero."
	_set_field(record, CRAFTING_MATERIAL, material)
	_set_field(record, CRAFTING_QUANTITY, quantity.to_int())
	return ""


func _build_crafting_fields() -> void:
	_form.add_child(HSeparator.new())
	_add_field(_form, "Material de fabricação", _crafting_material)
	_crafting_material.item_selected.connect(func(_index: int) -> void: _show_crafting_quantity())
	_form.add_child(_crafting_quantity_row)
	_add_field(_crafting_quantity_row, "Quantidade de material", _crafting_quantity)


func _load_materials(materials: Dictionary) -> void:
	_materials = materials
	var ordered: Array = materials.data.filter(func(entry: Variant) -> bool: return entry is Dictionary) if materials.ok else []
	ordered.sort_custom(_material_before)
	_crafting_material.clear()
	_crafting_material.add_item("Não fabricável")
	_crafting_material.set_item_metadata(0, "")
	for material in ordered:
		var kind := str(_get_field(material, "kind", ""))
		var label := "%s · %s · nível %d" % [_get_field(material, "name", ""), MATERIAL_KINDS.get(kind, kind), int(_get_field(material, "level", 0))]
		_crafting_material.add_item(label)
		_crafting_material.set_item_metadata(_crafting_material.item_count - 1, str(_get_field(material, "id", "")))


func _show_crafting_quantity() -> void:
	_crafting_quantity_row.visible = not _option_value(_crafting_material).is_empty()


static func _material_before(first: Dictionary, second: Dictionary) -> bool:
	var first_kind := str(_get_field(first, "kind", ""))
	var second_kind := str(_get_field(second, "kind", ""))
	if first_kind != second_kind:
		return first_kind < second_kind
	var first_level := int(_get_field(first, "level", 0))
	var second_level := int(_get_field(second, "level", 0))
	if first_level != second_level:
		return first_level < second_level
	return Files.name_before(str(_get_field(first, "name", "")), str(_get_field(second, "name", "")))


func _apply_numbers(record: Dictionary, fields: Dictionary, labels: Dictionary) -> String:
	for key in fields:
		var input: String = fields[key].text.strip_edges().replace(",", ".")
		var value := input.to_float() if input.is_valid_float() else NAN
		if not is_finite(value) or absf(value) > MAX_FLOAT:
			return "Informe um número válido para %s." % labels[key]
		if key == "attackSpeed" and value <= 0:
			return "O tempo entre ataques precisa ser maior que zero."
		_set_field(record, key, value)
	return ""


func _build_number_fields(parent: VBoxContainer, fields: Dictionary, labels: Dictionary) -> void:
	for key in labels:
		var input := LineEdit.new()
		fields[key] = input
		_add_field(parent, labels[key], input)


func _add_field(parent: VBoxContainer, label_text: String, control: Control) -> void:
	var label := Label.new()
	label.text = label_text
	parent.add_child(label)
	parent.add_child(control)
	if control is LineEdit:
		control.text_changed.connect(func(_value: String) -> void: _mark_dirty())
	elif control is OptionButton:
		control.item_selected.connect(func(_index: int) -> void: _mark_dirty())


func _same_catalogs(catalogs: Dictionary) -> bool:
	for path in catalogs:
		if not _catalogs.has(path) or not catalogs[path].ok or not _catalogs[path].ok or catalogs[path].source != _catalogs[path].source:
			return false
	return true


func _item_at(index: int) -> Dictionary:
	if index < 0:
		return {}
	var reference := _items[index]
	return _catalogs[reference.path].data[reference.index]


func _selected_name() -> String:
	return str(_get_field(_item_at(_selected), "name", ""))


static func _read_catalogs() -> Dictionary:
	return {WEAPONS_PATH: Files.read_array(WEAPONS_PATH), EQUIPMENT_PATH: Files.read_array(EQUIPMENT_PATH)}


static func _catalog_error(catalogs: Dictionary) -> String:
	for path in catalogs:
		if not catalogs[path].ok:
			return catalogs[path].error
		for record in catalogs[path].data:
			if not record is Dictionary:
				return "Há um equipamento inválido em %s." % path.get_file()
	return ""


static func _kind_for(path: String, record: Dictionary) -> String:
	if path == WEAPONS_PATH:
		return "Weapon"
	var slot := str(_get_field(record, "slot", ""))
	if slot.nocasecmp_to("Chest") == 0:
		return "Armor"
	if slot.nocasecmp_to("Offhand") == 0:
		var kind := str(_get_field(record, "kind", "Other"))
		for candidate in ["Shield", "Catalyst"]:
			if kind.nocasecmp_to(candidate) == 0:
				return candidate
	return "Other"


static func _kinds_for_slot(slot: String) -> Dictionary:
	match slot:
		"MainHand": return {"Weapon": KINDS.Weapon}
		"Offhand": return {"Weapon": KINDS.Weapon, "Shield": KINDS.Shield, "Catalyst": KINDS.Catalyst, "Other": KINDS.Other}
		"Chest": return {"Armor": KINDS.Armor}
	return {"Other": KINDS.Other}


static func _slot_group(slot: String) -> String:
	if slot.to_lower() in ["finger", "fingerleft", "fingerright"]:
		return "Finger"
	return slot


static func _fill_options(option: OptionButton, entries: Dictionary, selected: String) -> void:
	option.clear()
	var keys := entries.keys() if entries == SIZES else Files.keys_by_label(entries)
	for key in keys:
		option.add_item(entries[key])
		option.set_item_metadata(option.item_count - 1, key)
	_select_option(option, selected)


static func _select_option(option: OptionButton, selected: String) -> void:
	option.select(-1)
	for index in range(option.item_count):
		if str(option.get_item_metadata(index)).nocasecmp_to(selected) == 0:
			option.select(index)
			return


static func _option_value(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option.selected >= 0 else ""


static func _get_field(record: Dictionary, key: String, fallback: Variant) -> Variant:
	return record.get(_field_key(record, key), fallback)


static func _set_field(record: Dictionary, key: String, value: Variant) -> void:
	record[_field_key(record, key)] = value


static func _field_key(record: Dictionary, key: String) -> String:
	if not record.has(key):
		for existing in record:
			if str(existing).nocasecmp_to(key) == 0:
				return existing
	return key


static func _add_button(parent: Control, label: String, action: Callable) -> void:
	var button := Button.new()
	button.text = label
	button.pressed.connect(action)
	parent.add_child(button)
