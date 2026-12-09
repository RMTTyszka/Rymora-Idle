@tool
extends VBoxContainer

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CategoryTabs = preload("res://addons/rymora_content_editor/category_tabs.gd")
const EffectCatalog = preload("res://addons/rymora_content_editor/effect_catalog.gd")
const TierFields = preload("res://addons/rymora_content_editor/effect_tier_fields.gd")
const CATEGORIES := {"Beneficial": "Beneficial", "Harmful": "Harmful"}

var _snapshot := {}
var _records: Array = []
var _selected := -1
var _dirty := false
var _loading := false
var _pending := Callable()
var _tiers: Array[TierFields] = []
var _categories := CategoryTabs.new(CATEGORIES)
var _list := ItemList.new()
var _form := VBoxContainer.new()
var _title := Label.new()
var _id := LineEdit.new()
var _name := LineEdit.new()
var _tier_list := VBoxContainer.new()
var _add_tier := Button.new()
var _save := Button.new()
var _status := Label.new()
var _confirm := ConfirmationDialog.new()


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	_categories.change_requested.connect(func(category: String) -> void:
		_discard_or(func() -> void: _select_category(category)))
	add_child(_categories)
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
	var tiers_title := Label.new()
	tiers_title.text = "Tiers"
	_form.add_child(tiers_title)
	_tier_list.add_theme_constant_override("separation", 8)
	_form.add_child(_tier_list)
	_add_tier.text = "Add tier"
	_add_tier.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	_add_tier.pressed.connect(func() -> void:
		_append_tier(_copy_of_last_tier())
		_refresh_tiers()
		_mark_dirty()
	)
	_form.add_child(_add_tier)
	_save.text = "Save effect"
	_save.pressed.connect(_save_effect)
	detail.add_child(_save)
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
	reload_data()


func reload_data() -> void:
	var fresh := Files.read_array(EffectCatalog.PATH)
	if _snapshot.has("source") and fresh.ok and fresh.source == _snapshot.source:
		return
	if _dirty:
		_status.text = "The catalog changed on disk. The form was kept."
		return
	_load(fresh, _selected_id())


func _select_category(category: String) -> void:
	_categories.select(category)
	_fill_list("")


func _load(snapshot: Dictionary, selected_id: String) -> void:
	_snapshot = snapshot
	_list.clear()
	_records = snapshot.data
	_form.visible = snapshot.ok
	_save.disabled = not snapshot.ok
	if not snapshot.ok:
		_status.text = snapshot.error
		return
	if _records.any(func(record: Variant) -> bool: return record is not Dictionary):
		_form.visible = false
		_save.disabled = true
		_status.text = "There is an invalid effect in the catalog."
		return
	_fill_list(selected_id)


func _fill_list(selected_id: String) -> void:
	_list.clear()
	var selection := -1
	var rows: Array[Dictionary] = []
	for i in _records.size():
		if str(_read_field(_records[i], "nature", "")) != _categories.selected:
			continue
		rows.append({"index": i, "name": str(_read_field(_records[i], "name", ""))})
		if str(_read_field(_records[i], "id", "")).nocasecmp_to(selected_id) == 0:
			selection = i
	rows.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(a.name, b.name))
	for row in rows:
		_list.add_item(row.name)
		_list.set_item_metadata(_list.item_count - 1, row.index)
	if selection < 0 and not rows.is_empty(): selection = rows[0].index
	_display(selection)


func _display(index: int) -> void:
	if not _form.visible: return
	_loading = true
	_selected = index
	_restore_selection()
	var record: Dictionary = _records[index] if index >= 0 else {}
	_title.text = "New effect" if index < 0 else "Edit effect"
	_id.editable = index < 0
	_id.text = str(_read_field(record, "id", ""))
	if index < 0:
		_id.text = Files.new_guid()
	_name.text = str(_read_field(record, "name", ""))
	for tier in _tiers:
		_tier_list.remove_child(tier)
		tier.queue_free()
	_tiers.clear()
	var stored: Variant = _read_field(record, "tiers", [])
	if index < 0:
		_append_tier({})
	elif stored is Array and not stored.is_empty():
		for tier in stored.slice(0, EffectCatalog.MAX_TIERS):
			_append_tier(tier if tier is Dictionary else {"parts": [{"invalid": true}]})
	else:
		_append_tier({"parts": [{"invalid": true}]})
	_refresh_tiers()
	_loading = false
	_dirty = false
	_save.disabled = index < 0
	_status.text = ""


func _append_tier(original: Dictionary) -> void:
	var tier := TierFields.new(original)
	_tier_list.add_child(tier)
	_tiers.append(tier)
	tier.edited.connect(_mark_dirty)
	tier.removed.connect(func() -> void:
		_tiers.erase(tier)
		_tier_list.remove_child(tier)
		tier.queue_free()
		_refresh_tiers()
		_mark_dirty()
	)


## The last tier as it stands, so a new tier starts from it. An unfinished last tier gives an empty one.
func _copy_of_last_tier() -> Dictionary:
	if _tiers.is_empty():
		return {}
	var result: Dictionary = _tiers[-1].serialize()
	return result.tier if result.error.is_empty() else {}


func _refresh_tiers() -> void:
	for i in _tiers.size():
		_tiers[i].set_position_in_effect(i + 1, i == _tiers.size() - 1 and _tiers.size() > 1)
	_add_tier.visible = _tiers.size() < EffectCatalog.MAX_TIERS


func _save_effect() -> void:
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
	var tiers: Array = []
	for tier in _tiers:
		var result := tier.serialize()
		if not result.error.is_empty():
			_status.text = result.error
			return
		tiers.append(result.tier)
	var record: Dictionary = _records[_selected].duplicate(true) if _selected >= 0 else {}
	_write_field(record, "id", id)
	_write_field(record, "name", title)
	_write_field(record, "nature", _categories.selected)
	_write_field(record, "tiers", tiers)
	var entries := _records.duplicate(true)
	if _selected < 0: entries.append(record)
	else: entries[_selected] = record
	var error := Files.save_array(EffectCatalog.PATH, entries, _snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_load(Files.read_array(EffectCatalog.PATH), id)
	_status.text = "Effect saved. Restart the game to load the changes."


func _field(title: String, control: Control, parent: Control = _form) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
	if control is LineEdit: control.text_changed.connect(func(_v: String) -> void: _mark_dirty())


func _mark_dirty() -> void:
	if _loading: return
	_dirty = true
	_save.disabled = false
	_status.text = "Changes not saved yet."


func _discard_or(action: Callable) -> void:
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
