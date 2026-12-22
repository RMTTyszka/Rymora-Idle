@tool
extends VBoxContainer

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const AutoSave = preload("res://addons/rymora_content_editor/auto_save.gd")
const EffectCatalog = preload("res://addons/rymora_content_editor/effect_catalog.gd")
const ContentFields = preload("res://addons/rymora_content_editor/effect_content_fields.gd")
const EffectRemoval = preload("res://addons/rymora_content_editor/effect_removal.gd")
## Where the bonuses of the effect come from. Types add up with each other; within a type only the highest bonus and the worst penalty count, except Innate, which always adds up.
const BONUS_TYPES := {"": "None", "Innate": "Innate", "Magic": "Magic", "Equipment": "Equipment", "Food": "Food", "Furniture": "Furniture"}

var _snapshot := {}
var _records: Array = []
var _selected := -1
var _dirty := false
var _loading := false
var _pending := Callable()
var _content: ContentFields
var _list := ItemList.new()
var _form := VBoxContainer.new()
var _title := Label.new()
var _id := LineEdit.new()
var _name := LineEdit.new()
var _bonus_type := OptionButton.new()
var _content_slot := VBoxContainer.new()
var _auto_save := AutoSave.new(_save_effect.bind(true))
var _remove := Button.new()
var _status := Label.new()
var _confirm := ConfirmationDialog.new()
var _remove_confirm := ConfirmationDialog.new()


func _ready() -> void:
	add_child(_auto_save)
	add_theme_constant_override("separation", 8)
	var split := HSplitContainer.new()
	split.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(split)
	var browser := VBoxContainer.new()
	browser.custom_minimum_size.x = 240
	split.add_child(browser)
	var actions := HBoxContainer.new()
	browser.add_child(actions)
	_button(actions, "New", func() -> void: _discard_or(func() -> void: _display(-1)))
	_button(actions, "Reload", func() -> void: _discard_or(func() -> void: _load(Files.read_array(EffectCatalog.PATH), _selected_id())))
	_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_list.item_selected.connect(func(index: int) -> void:
		var record_index: int = _list.get_item_metadata(index)
		_restore_selection()
		_discard_or(func() -> void: _display(record_index))
	)
	browser.add_child(_list)
	var detail := VBoxContainer.new()
	detail.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	split.add_child(detail)
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.follow_focus = true
	detail.add_child(scroll)
	_form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_form.add_theme_constant_override("separation", 8)
	scroll.add_child(_form)
	_title.add_theme_font_size_override("font_size", 19)
	_form.add_child(_title)
	var id_row := VBoxContainer.new()
	id_row.visible = false
	_form.add_child(id_row)
	_field("Identifier", _id, id_row)
	_field("Name", _name)
	_fill_bonus_types()
	_field("Bonus type", _bonus_type)
	_form.add_child(_content_slot)
	var buttons := HBoxContainer.new()
	detail.add_child(buttons)
	_remove.text = "Remove effect"
	_remove.pressed.connect(_ask_removal)
	buttons.add_child(_remove)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	detail.add_child(_status)
	_confirm.title = "Unsaved changes"
	_confirm.dialog_text = "Discard the changes in this form?"
	_confirm.get_ok_button().text = "Discard"
	_confirm.get_cancel_button().text = "Keep editing"
	_confirm.confirmed.connect(func() -> void:
		_dirty = false
		var action := _pending
		_pending = Callable()
		if action.is_valid(): action.call()
	)
	add_child(_confirm)
	_remove_confirm.title = "Remove effect"
	_remove_confirm.get_ok_button().text = "Remove"
	_remove_confirm.get_cancel_button().text = "Cancel"
	_remove_confirm.confirmed.connect(_remove_effect)
	add_child(_remove_confirm)
	reload_data()


func reload_data() -> void:
	var fresh := Files.read_array(EffectCatalog.PATH)
	if _snapshot.has("source") and fresh.ok and fresh.source == _snapshot.source:
		return
	if _dirty:
		_status.text = "The catalog changed on disk. The form was kept."
		return
	_load(fresh, _selected_id())


func _load(snapshot: Dictionary, selected_id: String, keep_form := false) -> void:
	_snapshot = snapshot
	_list.clear()
	_records = snapshot.data
	_form.visible = snapshot.ok
	_remove.disabled = true
	if not snapshot.ok:
		_status.text = snapshot.error
		return
	if _records.any(func(record: Variant) -> bool: return record is not Dictionary):
		_form.visible = false
		_status.text = "There is an invalid effect in the catalog."
		return
	_fill_list(selected_id, keep_form)


func _fill_list(selected_id: String, keep_form := false) -> void:
	_list.clear()
	var selection := -1
	var rows: Array[Dictionary] = []
	for i in _records.size():
		rows.append({"index": i, "name": str(_read_field(_records[i], "name", ""))})
		if str(_read_field(_records[i], "id", "")).nocasecmp_to(selected_id) == 0:
			selection = i
	rows.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(a.name, b.name))
	for row in rows:
		_list.add_item(row.name)
		_list.set_item_metadata(_list.item_count - 1, row.index)
	if selection < 0 and not rows.is_empty(): selection = rows[0].index
	_display(selection, keep_form)


func _display(index: int, keep_form := false) -> void:
	if not _form.visible: return
	_auto_save.stop()
	_dirty = false
	_selected = index
	_restore_selection()
	var record: Dictionary = _records[index] if index >= 0 else {}
	_title.text = "New effect" if index < 0 else "Edit effect"
	_id.editable = index < 0
	if keep_form:
		return
	_loading = true
	_id.text = str(_read_field(record, "id", ""))
	if index < 0:
		_id.text = Files.new_guid()
	_name.text = str(_read_field(record, "name", ""))
	_select_bonus_type(str(_read_field(record, "bonusType", "")))
	_show_content(record)
	_loading = false
	_dirty = false
	_remove.disabled = index < 0
	_status.text = ""


## Shows the duration and parts of the record. A record with parts that cannot be read shows one invalid part to fix.
func _show_content(record: Dictionary) -> void:
	if _content != null:
		_content_slot.remove_child(_content)
		_content.queue_free()
	var source := record.duplicate(true)
	if not _read_field(source, "parts", []) is Array:
		_write_field(source, "parts", [{"invalid": true}])
	_content = ContentFields.new(source)
	_content.edited.connect(_mark_dirty)
	_content_slot.add_child(_content)


func _save_effect(automatic := false) -> void:
	if automatic and not _dirty:
		return
	_auto_save.stop()
	var id := _id.text.strip_edges()
	var title := _name.text.strip_edges()
	if id.is_empty() or title.is_empty():
		_status.text = "Enter the effect's identifier and name."
		return
	for i in _records.size():
		if i != _selected and str(_read_field(_records[i], "id", "")).nocasecmp_to(id) == 0:
			_status.text = "An effect with this identifier already exists."
			return
		if i != _selected and str(_read_field(_records[i], "name", "")).nocasecmp_to(title) == 0:
			_status.text = "An effect with this name already exists."
			return
	var content := _content.serialize()
	if not content.error.is_empty():
		_status.text = content.error
		return
	var record: Dictionary = _records[_selected].duplicate(true) if _selected >= 0 else {}
	_write_field(record, "id", id)
	_write_field(record, "name", title)
	var bonus_type := str(_bonus_type.get_item_metadata(_bonus_type.selected))
	if bonus_type.is_empty(): record.erase(_key(record, "bonusType"))
	else: _write_field(record, "bonusType", bonus_type)
	record.erase(_key(record, "nature"))
	record.erase(_key(record, "tiers"))
	_write_field(record, "minimumDuration", content.content.minimumDuration)
	_write_field(record, "parts", content.content.parts)
	var entries := _records.duplicate(true)
	if _selected < 0: entries.append(record)
	else: entries[_selected] = record
	var error := Files.save_array(EffectCatalog.PATH, entries, _snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_load(Files.read_array(EffectCatalog.PATH), id, automatic)
	_status.text = "Effect saved. Restart the game to load the changes."


func _ask_removal() -> void:
	if _selected < 0: return
	var title := str(_read_field(_records[_selected], "name", "this effect"))
	_remove_confirm.dialog_text = "Remove %s? Powers, strategy rules and masters that use it lose it too." % title
	_remove_confirm.popup_centered()


func _remove_effect() -> void:
	var result := EffectRemoval.remove(_selected_id())
	_dirty = false
	_load(Files.read_array(EffectCatalog.PATH), "")
	_status.text = str(result.error) if not str(result.error).is_empty() else "Effect removed. Restart the game to load the changes.%s" % result.summary


func _fill_bonus_types() -> void:
	for key in BONUS_TYPES:
		_bonus_type.add_item(BONUS_TYPES[key])
		_bonus_type.set_item_metadata(_bonus_type.item_count - 1, key)
	_bonus_type.item_selected.connect(func(_i: int) -> void: _mark_dirty())


func _select_bonus_type(type: String) -> void:
	_bonus_type.select(0)
	for i in _bonus_type.item_count:
		if str(_bonus_type.get_item_metadata(i)).nocasecmp_to(type) == 0:
			_bonus_type.select(i)
			return


func _field(title: String, control: Control, parent: Control = _form) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
	if control is LineEdit: control.text_changed.connect(func(_v: String) -> void: _mark_dirty())


func _mark_dirty() -> void:
	if _loading: return
	_dirty = true
	_auto_save.start()


func _discard_or(action: Callable) -> void:
	_auto_save.flush()
	if _dirty:
		_pending = action
		_confirm.popup_centered()
	else: action.call()


func _restore_selection() -> void:
	_list.deselect_all()
	for index in _list.item_count:
		if _list.get_item_metadata(index) == _selected:
			_list.select(index)
			return


func _selected_id() -> String:
	return str(_read_field(_records[_selected], "id", "")) if _selected >= 0 and _selected < _records.size() and _records[_selected] is Dictionary else ""


static func _key(record: Dictionary, key: String) -> String:
	for existing in record:
		if str(existing).nocasecmp_to(key) == 0: return existing
	return key


static func _read_field(record: Dictionary, key: String, fallback: Variant) -> Variant:
	return record.get(_key(record, key), fallback)


static func _write_field(record: Dictionary, key: String, value: Variant) -> void:
	record[_key(record, key)] = value


static func _button(parent: Control, title: String, action: Callable) -> void:
	var button := Button.new()
	button.text = title
	button.pressed.connect(action)
	parent.add_child(button)
