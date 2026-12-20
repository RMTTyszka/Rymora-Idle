@tool
extends VBoxContainer

const Files = preload("res://addons/rymora_content_editor/content_files.gd")

const WEAPONS_PATH := "res://assets/data/content/weapons.json"
const EQUIPMENT_PATH := "res://assets/data/content/equipment.json"
const WEIGHT := "weight"
const CRAFTING_KIND := "craftingMaterialKind"
const CRAFTING_QUANTITY := "craftingMaterialQuantity"
const MATERIAL_KINDS := {"": "Not craftable", "Ingot": "Ingot", "Leather": "Leather", "Timber": "Timber"}
const ARMOR_MATERIAL_KINDS := {"": "Not craftable", "Ingot": "Ingot", "Leather": "Leather"}
const OTHER_MATERIAL_KINDS := {"": "Not craftable", "Ingot": "Ingot", "Leather": "Leather", "Timber": "Timber", "Gem": "Gem"}
const KINDS := {"Weapon": "Weapon", "Shield": "Shield", "Catalyst": "Catalyst", "Armor": "Chest armor", "Other": "Other equipment"}
const ALL_SLOTS := {
	"MainHand": "Main hand", "Offhand": "Off hand", "Head": "Head", "Neck": "Neck",
	"Chest": "Chest", "Wrist": "Wrist", "Hand": "Hands", "Finger": "Finger",
	"Waist": "Waist", "Feet": "Feet",
}
const SIZES := {"Light": "Light", "Medium": "Medium", "Heavy": "Heavy"}
const DAMAGE_CATEGORIES := {
	"Smashing": "Smashing", "Piercing": "Piercing", "Cutting": "Cutting",
}
const DamageTypes = preload("res://addons/rymora_content_editor/damage_types.gd")
const WEAPON_TRAITS := {"Ranged": "Ranged", "Exotic": "Exotic"}
const MAX_FLOAT := 3.4028234663852886e38

var _catalogs: Dictionary = {}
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
var _weight_row := VBoxContainer.new()
var _weight := LineEdit.new()
var _weapon_form := VBoxContainer.new()
var _shield_form := VBoxContainer.new()
var _armor_form := VBoxContainer.new()
var _size := OptionButton.new()
var _shield_size := OptionButton.new()
var _two_handed := CheckBox.new()
var _damage_category := OptionButton.new()
var _element := OptionButton.new()
var _trait_checks: Dictionary = {}
var _armor_category := OptionButton.new()
var _crafting_kind := OptionButton.new()
var _crafting_quantity_row := VBoxContainer.new()
var _crafting_quantity := LineEdit.new()
var _auto_save := preload("res://addons/rymora_content_editor/auto_save.gd").new(_save_item.bind(true))
var _confirm := ConfirmationDialog.new()


func _ready() -> void:
	add_child(_auto_save)
	var split := HSplitContainer.new()
	split.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(split)
	var browser := VBoxContainer.new()
	browser.custom_minimum_size.x = 300
	split.add_child(browser)
	var slot_label := Label.new()
	slot_label.text = "Equipment slot"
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
	_add_button(actions, "New", func() -> void: _confirm_discard(func() -> void: _display_item(-1)))
	_add_button(actions, "Reload", func() -> void: _confirm_discard(func() -> void: _load_catalogs(_read_catalogs(), _selected_name())))
	_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_list.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_list.item_selected.connect(_on_item_selected)
	browser.add_child(_list)
	_empty.text = "No equipment yet."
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
	_add_field(_form, "Name", _name)
	_form.add_child(_kind_row)
	_add_field(_kind_row, "Type", _kind)
	_kind.item_selected.connect(func(_index: int) -> void: _show_kind())
	_form.add_child(_weight_row)
	_add_field(_weight_row, "Weight", _weight)

	_form.add_child(_weapon_form)
	_add_field(_weapon_form, "Size", _size)
	_add_field(_weapon_form, "Damage category", _damage_category)
	_add_field(_weapon_form, "Element", _element)
	_fill_options(_size, SIZES, "")
	_fill_options(_damage_category, DAMAGE_CATEGORIES, "")
	DamageTypes.fill(_element, DamageTypes.ELEMENTS, "", "None")
	var traits_label := Label.new()
	traits_label.text = "Traits"
	_weapon_form.add_child(traits_label)
	for trait_id in WEAPON_TRAITS:
		var check := CheckBox.new()
		check.text = WEAPON_TRAITS[trait_id]
		check.toggled.connect(func(_pressed: bool) -> void: _mark_dirty())
		_weapon_form.add_child(check)
		_trait_checks[trait_id] = check
	_two_handed.text = "Two-handed"
	_two_handed.toggled.connect(func(_pressed: bool) -> void: _mark_dirty())
	_weapon_form.add_child(_two_handed)
	_form.add_child(_shield_form)
	_add_field(_shield_form, "Shield size", _shield_size)
	_fill_options(_shield_size, SIZES, "")
	_form.add_child(_armor_form)
	_add_field(_armor_form, "Armor category", _armor_category)
	_fill_options(_armor_category, SIZES, "")
	_build_crafting_fields()

	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	detail.add_child(_status)
	_confirm.title = "Unsaved changes"
	_confirm.dialog_text = "Discard the changes in this form?"
	_confirm.get_ok_button().text = "Discard"
	_confirm.get_cancel_button().text = "Keep editing"
	_confirm.confirmed.connect(_discard_changes)
	add_child(_confirm)
	reload_data()


func reload_data() -> void:
	var catalogs := _read_catalogs()
	if _same_catalogs(catalogs):
		return
	if _dirty:
		_status.text = "The catalogs changed on disk. The form was kept."
		return
	_load_catalogs(catalogs, _selected_name())


func _load_catalogs(catalogs: Dictionary, selected_name: String, keep_form := false) -> void:
	_catalogs = catalogs
	_items.clear()
	_list.clear()
	var message := _catalog_error(catalogs)
	_form.visible = message.is_empty()
	_empty.visible = false
	_list.visible = true
	if not message.is_empty():
		_selected = -1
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
	_display_item(selection, keep_form)


func _display_item(index: int, keep_form := false) -> void:
	if not _form.visible:
		return
	_auto_save.cancel()
	_dirty = false
	_selected = index
	_restore_list_selection()
	var record := _item_at(index)
	var path: String = _items[index].path if index >= 0 else WEAPONS_PATH
	_title.text = "New equipment" if index < 0 else "Edit equipment"
	if keep_form:
		return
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
	_select_option(_shield_size, str(_get_field(record, "size", "")))
	_two_handed.set_pressed_no_signal(bool(_get_field(record, "twoHanded", false)))
	_select_option(_damage_category, str(_get_field(record, "damageCategory", "")))
	DamageTypes.select(_element, str(_get_field(record, "element", "")))
	var stored_traits: Variant = _get_field(record, "traits", [])
	for trait_id in _trait_checks:
		var selected := false
		if stored_traits is Array:
			for stored in stored_traits:
				if str(stored).nocasecmp_to(trait_id) == 0:
					selected = true
		_trait_checks[trait_id].set_pressed_no_signal(selected)
	_select_option(_armor_category, str(_get_field(record, "category", "")))
	_weight.text = str(_get_field(record, WEIGHT, ""))
	_select_option(_crafting_kind, str(_get_field(record, CRAFTING_KIND, "")))
	_crafting_quantity.text = str(_get_field(record, CRAFTING_QUANTITY, 1))
	_show_crafting_quantity()
	_dirty = false
	_status.text = ""


func _show_kind() -> void:
	var kind := _option_value(_kind)
	_weapon_form.visible = kind == "Weapon"
	_shield_form.visible = kind == "Shield"
	_armor_form.visible = kind == "Armor"
	_weight_row.visible = not _follows_material_rule()
	_refresh_crafting_kinds()
	_show_crafting_quantity()


func _follows_material_rule() -> bool:
	return _option_value(_kind) in ["Weapon", "Armor", "Shield"]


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
	var name: String = _items[index].name
	_restore_list_selection()
	_confirm_discard(func() -> void:
		_display_item(_items.find_custom(func(item: Dictionary) -> bool: return item.name == name))
	)


func _restore_list_selection() -> void:
	_list.deselect_all()
	if _selected >= 0:
		_list.select(_selected)


func _confirm_discard(action: Callable) -> void:
	_auto_save.flush()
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
	_auto_save.schedule(_selected < 0 and _active_slot == "Offhand")


func _save_item(automatic := false) -> void:
	if not _form.visible or (automatic and not _dirty):
		return
	_auto_save.cancel()
	var item_name := _name.text.strip_edges()
	if item_name.is_empty():
		_status.text = "Enter the equipment name."
		return
	for path in _catalogs:
		var records: Array = _catalogs[path].data
		for index in range(records.size()):
			if _selected >= 0 and _items[_selected].path == path and _items[_selected].index == index:
				continue
			if item_name.nocasecmp_to(str(_get_field(records[index], "name", ""))) == 0:
				_status.text = "Equipment with this name already exists."
				return
	var fresh := _read_catalogs()
	var message := _catalog_error(fresh)
	if not message.is_empty():
		_status.text = message
		return
	if not _same_catalogs(fresh):
		_status.text = "The catalogs changed on disk. Reload before saving."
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
	# A new offhand entry locks to its existing catalog after creation.
	var keep_form := automatic and (_selected >= 0 or _active_slot != "Offhand")
	_load_catalogs(_read_catalogs(), item_name, keep_form)
	if _form.visible:
		_status.text = "Equipment saved."


func _apply_fields(record: Dictionary) -> String:
	var slot := _active_slot
	if slot.is_empty():
		return "Select the equipment slot."
	record.erase(_field_key(record, "level"))
	_set_field(record, "slot", slot)
	if _follows_material_rule():
		record.erase(_field_key(record, WEIGHT))
	else:
		var weight_error := _apply_weight(record)
		if not weight_error.is_empty():
			return weight_error
	var crafting_error := _apply_crafting(record)
	if not crafting_error.is_empty():
		return crafting_error
	match _option_value(_kind):
		"Weapon":
			var size := _option_value(_size)
			var category := _option_value(_damage_category)
			if size.is_empty() or category.is_empty():
				return "Select the weapon's size and damage category."
			_set_field(record, "size", size)
			_set_field(record, "damageCategory", category)
			if _option_value(_element).is_empty():
				record.erase(_field_key(record, "element"))
			else:
				_set_field(record, "element", _option_value(_element))
			if _two_handed.button_pressed:
				_set_field(record, "twoHanded", true)
			else:
				record.erase(_field_key(record, "twoHanded"))
			var traits: Array[String] = []
			for trait_id in _trait_checks:
				if _trait_checks[trait_id].button_pressed:
					traits.append(trait_id)
			if traits.is_empty():
				record.erase(_field_key(record, "traits"))
			else:
				_set_field(record, "traits", traits)
		"Armor":
			var category := _option_value(_armor_category)
			if category.is_empty():
				return "Select the armor category."
			_set_field(record, "category", category)
		"Shield":
			var shield_size := _option_value(_shield_size)
			if shield_size.is_empty():
				return "Select the shield's size."
			_set_field(record, "kind", "Shield")
			_set_field(record, "size", shield_size)
		"Catalyst":
			_set_field(record, "kind", "Catalyst")
		"Other":
			record.erase(_field_key(record, "kind"))
	if _option_value(_kind) != "Shield" and _option_value(_kind) != "Weapon":
		record.erase(_field_key(record, "size"))
	return ""


func _apply_weight(record: Dictionary) -> String:
	var input := _weight.text.strip_edges().replace(",", ".")
	var weight := input.to_float() if input.is_valid_float() else NAN
	if not is_finite(weight) or weight < 0.0 or weight > MAX_FLOAT:
		return "Enter a numeric weight of zero or more."
	_set_field(record, WEIGHT, weight)
	return ""


func _apply_crafting(record: Dictionary) -> String:
	var kind := _option_value(_crafting_kind)
	if kind.is_empty():
		record.erase(_field_key(record, CRAFTING_KIND))
		record.erase(_field_key(record, CRAFTING_QUANTITY))
		return ""
	_set_field(record, CRAFTING_KIND, kind)
	if _follows_material_rule():
		record.erase(_field_key(record, CRAFTING_QUANTITY))
		return ""
	var quantity := _crafting_quantity.text.strip_edges()
	if not quantity.is_valid_int() or quantity.to_int() < 1:
		return "Enter a whole material quantity greater than zero."
	_set_field(record, CRAFTING_QUANTITY, quantity.to_int())
	return ""


func _build_crafting_fields() -> void:
	_form.add_child(HSeparator.new())
	_add_field(_form, "Crafting material", _crafting_kind)
	_refresh_crafting_kinds()
	_crafting_kind.item_selected.connect(func(_index: int) -> void: _show_crafting_quantity())
	_form.add_child(_crafting_quantity_row)
	_add_field(_crafting_quantity_row, "Material quantity", _crafting_quantity)


func _refresh_crafting_kinds() -> void:
	var selected := _option_value(_crafting_kind)
	var kinds: Dictionary = {"Armor": ARMOR_MATERIAL_KINDS, "Other": OTHER_MATERIAL_KINDS}.get(_option_value(_kind), MATERIAL_KINDS)
	_crafting_kind.clear()
	for kind in kinds:
		_crafting_kind.add_item(kinds[kind])
		_crafting_kind.set_item_metadata(_crafting_kind.item_count - 1, kind)
	_select_option(_crafting_kind, selected if kinds.has(selected) else "")


func _show_crafting_quantity() -> void:
	_crafting_quantity_row.visible = not _option_value(_crafting_kind).is_empty() and not _follows_material_rule()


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
				return "There is invalid equipment in %s." % path.get_file()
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
