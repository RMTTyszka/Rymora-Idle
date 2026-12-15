@tool
extends VBoxContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

signal place_position_selected(cell: Variant)
signal places_changed

const ContentFiles = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const FormTabs = preload("res://addons/rymora_content_editor/form_tabs.gd")
const EncounterListFields = preload("res://addons/rymora_content_editor/encounter_list_fields.gd")
const MasterFields = preload("res://addons/rymora_content_editor/master_fields.gd")
const MerchantFields = preload("res://addons/rymora_content_editor/merchant_fields.gd")
const ChurchFields = preload("res://addons/rymora_content_editor/church_fields.gd")
const TavernFields = preload("res://addons/rymora_content_editor/tavern_fields.gd")
const PlaceServiceFields = preload("res://addons/rymora_content_editor/place_service_fields.gd")

const PLACES := "res://assets/data/world/places.json"
const MASTERS := "masters"
const MERCHANTS := "merchants"
const CHURCHES := "churches"
const TAVERNS := "taverns"
const WORKSHOPS := {
	"forges": ["Forges", "Forge", "No forges at this place."],
	"tanneries": ["Tanneries", "Tannery", "No tanneries at this place."],
	"sawmills": ["Sawmills", "Sawmill", "No sawmills at this place."],
	"jewelers": ["Jewelers", "Jeweler", "No jewelers at this place."],
	"tailors": ["Tailors", "Tailor", "No tailors at this place."],
}
const IS_SAFE := "isSafe"
const IS_START := "isStart"
const LEGACY_IS_CITY := "isCity"
const LEGACY_WOODCUTTING := "woodcuttingMaterials"
const ENCOUNTER_IDS := "encounterIds"
const ENCOUNTER_CHANCES := "encounterChances"

var _places: Array = []
var _expected_source := ""
var _encounter_hint: Label
var _encounter_fields := EncounterListFields.new()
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
var _tavern_fields := TavernFields.new()
var _workshop_fields := {}


func _init(map: MapPicker) -> void:
	_map = map


func _ready() -> void:
	add_theme_constant_override("separation", 10)
	var toolbar := HBoxContainer.new()
	add_child(toolbar)
	_place_list = SearchablePicker.option()
	_place_list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_place_list.fit_to_longest_item = false
	_place_list.item_selected.connect(_on_place_selected)
	toolbar.add_child(_place_list)
	_add_button(toolbar, "Reload", func(): _after_unsaved(_reload.bind(true)))
	_save_button = _add_button(toolbar, "Save place", _save_place)
	_save_button.disabled = true
	_status = _add_label(self, "")

	var tabs := FormTabs.new()
	add_child(tabs)
	_build_general_page(tabs.add_page("General"))
	_add_encounter_section(tabs.add_page("Encounters"))
	_build_services_page(tabs.add_page("Services"))
	_build_workshops_page(tabs.add_page("Workshops"))

	_discard = ConfirmationDialog.new()
	_discard.title = "Unsaved changes"
	_discard.dialog_text = "Discard the changes to this place?"
	_discard.ok_button_text = "Discard"
	_discard.confirmed.connect(_discard_changes)
	add_child(_discard)
	_open_place("")
	reload_data()


func reload_data() -> void:
	if is_node_ready():
		_reload(false)


func _reload(discard_changes: bool) -> void:
	var error := _encounter_fields.reload_catalog()
	if not error.is_empty():
		_status.text = error
		return
	_master_fields.refresh_catalogs()
	if _dirty and not discard_changes:
		_refresh_cell()
		return
	if _read_places():
		_open_place(_editing_id)
		_status.text = "Places loaded."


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
	_place_list.add_item("Select place")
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


func _build_general_page(page: VBoxContainer) -> void:
	_id_input = _add_input(page, "Stable ID")
	_id_input.get_parent().visible = false
	_name_input = _add_input(page, "Place name")
	var flags := HBoxContainer.new()
	flags.add_theme_constant_override("separation", 16)
	page.add_child(flags)
	_is_safe.text = "Safe"
	_is_safe.toggled.connect(func(_value: bool) -> void:
		_mark_dirty()
		_refresh_cell(false)
	)
	flags.add_child(_is_safe)
	_is_start.text = "Starting place"
	_is_start.toggled.connect(func(_value: bool) -> void: _mark_dirty())
	flags.add_child(_is_start)
	_level_input = _add_input(page, "Place level")
	_choose_position.text = "Pick position on map"
	page.add_child(_choose_position)
	var coordinates := HBoxContainer.new()
	page.add_child(coordinates)
	_x_input = _add_input(coordinates, "X")
	_y_input = _add_input(coordinates, "Y")
	_x_input.text_changed.connect(func(_value: String): _refresh_cell())
	_y_input.text_changed.connect(func(_value: String): _refresh_cell())
	_cell_status = _add_label(page, "")


func _build_services_page(page: VBoxContainer) -> void:
	_add_service_fields(page, [_merchant_fields, _church_fields, _tavern_fields, _master_fields])


func _build_workshops_page(page: VBoxContainer) -> void:
	for key in WORKSHOPS:
		var labels: Array = WORKSHOPS[key]
		_workshop_fields[key] = PlaceServiceFields.new(labels[0], labels[1], labels[2])
	_add_service_fields(page, _workshop_fields.values())


## Stacks the editors in [param page], with a separator between neighbours.
func _add_service_fields(page: VBoxContainer, fields_list: Array) -> void:
	for index in fields_list.size():
		if index > 0:
			page.add_child(HSeparator.new())
		fields_list[index].edited.connect(_mark_dirty)
		page.add_child(fields_list[index])


func _add_encounter_section(form: Control) -> void:
	_encounter_hint = _add_label(form, "")
	_encounter_fields.changed.connect(_mark_dirty)
	form.add_child(_encounter_fields)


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
	_status.text = "New place at (%d, %d)." % [cell.x, cell.y]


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
	_encounter_fields.show_encounters(place.get(_field_key(place, ENCOUNTER_IDS)), place.get(_field_key(place, ENCOUNTER_CHANCES)))
	_master_fields.load_masters(place.get(_field_key(place, MASTERS)))
	_merchant_fields.load_entries(place.get(_field_key(place, MERCHANTS)))
	_church_fields.load_entries(place.get(_field_key(place, CHURCHES)))
	_tavern_fields.load_taverns(place.get(_field_key(place, TAVERNS)), _places)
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
		_status.text = "This terrain isn't walkable and can't have a place."
		return
	_after_unsaved(_open_draft.bind(cell))


func _move_to_cell(cell: Vector2i, info: Dictionary) -> void:
	var place: Dictionary = info.place
	if not place.is_empty() and place.id != _editing_id:
		_status.text = "A place already exists on this terrain."
		return
	if not _is_walkable(info):
		_status.text = "Choose a walkable terrain."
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
		_cell_status.text = "This terrain isn't walkable."
	else:
		var zone: Dictionary = info.zone
		var danger_text := "Hazard %s" % _coordinate_text(zone.get("level")) if not zone.is_empty() else "Hazard not set"
		var region_text := "Region %s" % info.region.get("name", "") if not info.region.is_empty() else "Region not set"
		_cell_status.text = "%s · %s" % [danger_text, region_text]
	_refresh_encounters(info)


func _is_walkable(info: Dictionary) -> bool:
	return not info.is_empty() and not info.get("blocked", false) and info.terrain.get("isWalkable", false) == true


func _allows_encounters(info: Dictionary) -> bool:
	return _is_walkable(info) and not _is_safe.button_pressed


func _refresh_encounters(info: Dictionary) -> void:
	var allowed := _allows_encounters(info)
	_set_hint(_encounter_hint, "Unavailable on this terrain." if not allowed else "")
	_encounter_fields.visible = allowed


func _set_hint(hint: Label, text: String) -> void:
	hint.text = text
	hint.visible = not text.is_empty()


static func _field_key(record: Dictionary, key: String) -> String:
	if not record.has(key):
		for existing in record:
			if str(existing).nocasecmp_to(key) == 0:
				return existing
	return key


func _mark_dirty() -> void:
	_dirty = true
	_status.text = "Changes not saved yet."


func _save_place() -> void:
	if not _file_loaded:
		return
	var error := _encounter_fields.reload_catalog()
	if not error.is_empty():
		_status.text = error
		return
	var id := _id_input.text.strip_edges()
	var place_name := _name_input.text.strip_edges()
	var level_text := _level_input.text.strip_edges()
	if not level_text.is_empty() and (not level_text.is_valid_int() or level_text.to_int() < 1 or level_text.to_int() > 2147483647):
		_status.text = "Enter a positive whole-number level."
		return
	var cell: Variant = _current_cell()
	var info := _map.cell_info(cell) if cell is Vector2i else {}
	var current_index := _find_place_index(_editing_id)
	if id.is_empty() or place_name.is_empty():
		_status.text = "Fill in the place's ID and name."
		return
	if not _is_walkable(info):
		_status.text = "Choose the coordinates of a walkable terrain."
		return
	var id_index := _find_place_index(id)
	if id_index >= 0 and id_index != current_index:
		_status.text = "A place with this ID already exists."
		return
	for index in _places.size():
		var entry: Variant = _places[index]
		if index != current_index and entry is Dictionary and entry.get("x") == cell.x and entry.get("y") == cell.y:
			_status.text = "A place already exists at these coordinates."
			return

	var other_places := _places.duplicate()
	if current_index >= 0:
		other_places.remove_at(current_index)
	var masters := _master_fields.serialize(other_places)
	var merchants := _merchant_fields.serialize()
	var churches := _church_fields.serialize()
	var taverns := _tavern_fields.serialize()
	var workshops := {}
	for key in _workshop_fields:
		workshops[key] = _workshop_fields[key].serialize()
	for result in [masters, merchants, churches, taverns] + workshops.values():
		if not str(result.error).is_empty():
			_status.text = result.error
			return

	var place: Dictionary = _places[current_index].duplicate(true) if current_index >= 0 else {}
	_set_list(place, MASTERS, masters.masters)
	_set_list(place, MERCHANTS, merchants.entries)
	_set_list(place, CHURCHES, churches.entries)
	_set_list(place, TAVERNS, taverns.entries)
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
	place.erase(_field_key(place, LEGACY_WOODCUTTING))
	var encounters: Dictionary = _encounter_fields.validated()
	if not encounters.ok:
		_status.text = encounters.error
		return
	if not encounters.ids.is_empty() and not _allows_encounters(info):
		_status.text = "Encounters are incompatible with the terrain."
		_refresh_cell()
		return
	place.erase(_field_key(place, ENCOUNTER_CHANCES))
	EncounterListFields.store(place, encounters)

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
		_status.text = "Place saved."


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

