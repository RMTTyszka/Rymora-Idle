@tool
extends VBoxContainer

const PowerEditor = preload("res://addons/rymora_content_editor/power_editor.gd")
const EntryPicker = preload("res://addons/rymora_content_editor/entry_picker.gd")
const CombatValues = preload("res://addons/rymora_content_editor/combat_values.gd")

## Edits the powers a monster has learned: one searchable field per learned power, with Remove.

signal edited
signal exclusive_removed(ids: Array)
## The powers the monster knows, as ids with names, after every change; the Anima Stone can teach one of them.
signal choices_changed(choices: Dictionary)

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const POWERS_PATH := "res://assets/data/content/powers.json"
const PLACEHOLDER := "Select a power"

var _list := VBoxContainer.new()
var _power_names: Dictionary = {}
var _exclusive: Array = []
# One id per learned power; the field after the last one is always empty and ready to use.
var _learned: Array[String] = []
var _shared_section := VBoxContainer.new()
var _exclusive_count := Label.new()
var _editor: PowerEditor
var _window: Window
var _race_mode := false
var _title := Label.new()


func _init() -> void:
	add_theme_constant_override("separation", 8)
	_title.text = "Powers"
	add_child(_title)
	add_child(_shared_section)
	_list.add_theme_constant_override("separation", 4)
	_shared_section.add_child(_list)
	var exclusive_row := HBoxContainer.new()
	_exclusive_count.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	exclusive_row.add_child(_exclusive_count)
	var edit_exclusive := Button.new()
	edit_exclusive.text = "Edit exclusive powers"
	edit_exclusive.pressed.connect(_open_exclusive_editor)
	exclusive_row.add_child(edit_exclusive)
	add_child(exclusive_row)
	_update_exclusive_summary()


func configure_race() -> void:
	_race_mode = true
	_shared_section.hide()


func set_title_visible(shown: bool) -> void:
	_title.visible = shown


func _open_exclusive_editor() -> void:
	if _editor == null:
		_window = Window.new()
		_window.title = "Exclusive powers"
		_window.transient = true
		_window.exclusive = true
		_window.min_size = Vector2i(620, 450)
		_window.hide()
		_editor = PowerEditor.new()
		_editor.configure_scoped()
		_editor.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		_editor.scoped_powers_changed.connect(_replace_exclusive)
		_window.add_child(_editor)
		_window.close_requested.connect(func() -> void: _editor.close_scoped(_window.hide))
		add_child(_window)
	_editor.display_scoped(_exclusive)
	_window.popup_centered_ratio(0.85)


func _replace_exclusive(records: Array) -> void:
	var previous := exclusive_ids(_exclusive)
	_exclusive = records.duplicate(true)
	var current := exclusive_ids(_exclusive)
	var removed := previous.filter(func(id: String) -> bool: return not current.has(id))
	_render()
	if not removed.is_empty():
		exclusive_removed.emit(removed)
	edited.emit()


func exclusive_powers() -> Array:
	return _exclusive.duplicate(true)


static func exclusive_ids(records: Array) -> Array[String]:
	var ids: Array[String] = []
	for record in records:
		if record is Dictionary:
			var id := str(record.get(Files.field_key(record, "id"), ""))
			if not id.is_empty():
				ids.append(id)
	return ids


func _update_exclusive_summary() -> void:
	var names: Array[String] = []
	for record in _exclusive:
		if record is Dictionary:
			names.append(str(record.get(Files.field_key(record, "name"), "")))
	_exclusive_count.text = "No exclusive powers" if names.is_empty() else ", ".join(names)


## Reads the powers catalog again and returns its read error, or an empty text.
func reload_powers() -> String:
	var powers := Files.read_array(POWERS_PATH)
	_power_names.clear()
	for entry in powers.data:
		if entry is Dictionary and entry.get("id") is String and entry.get("name") is String \
			and entry.get("behavior") != CombatValues.USE_ITEM_BEHAVIOR:
			_power_names[entry.id.to_lower()] = {"id": entry.id, "name": entry.name}
	_render()
	return powers.error if not powers.ok else ""


func display(record: Dictionary) -> void:
	var exclusive: Variant = record.get(Files.field_key(record, "exclusivePowers"), [])
	_exclusive = exclusive.duplicate(true) if exclusive is Array else []
	_learned.clear()
	var ids: Variant = record.get(Files.field_key(record, "powerIds"), [])
	if not _race_mode and ids is Array:
		for id in ids:
			if id is String and not _learned.any(func(learned: String) -> bool: return learned.nocasecmp_to(id) == 0):
				_learned.append(id)
	_render()


## The ids of the learned powers.
func learned_ids() -> Array[String]:
	var ids := _filled()
	ids.append_array(exclusive_ids(_exclusive))
	return ids


func serialize() -> Dictionary:
	var ids: Array[String] = []
	for id in _filled():
		if not _power_names.has(id.to_lower()):
			return {"error": "Power %s is not in the powers catalog." % id}
		ids.append(_power_names[id.to_lower()].id)
	return {"error": "", "powerIds": ids, "exclusivePowers": exclusive_powers()}


func _render() -> void:
	_update_exclusive_summary()
	_render_rows()
	choices_changed.emit(power_choices())


func _render_rows() -> void:
	for child in _list.get_children():
		_list.remove_child(child)
		child.queue_free()
	var taken := {}
	for id in _learned:
		taken[id.to_lower()] = true
	for index in _learned.size() + 1:
		_list.add_child(_build_row(index, taken))


## The ids and names of the learned powers and of the exclusive powers.
func power_choices() -> Dictionary:
	var choices := {}
	for id in _learned:
		if _power_names.has(id.to_lower()):
			choices[_power_names[id.to_lower()].id] = _power_label(id)
	for record in _exclusive:
		if record is Dictionary:
			var id := str(record.get(Files.field_key(record, "id"), ""))
			if not id.is_empty():
				choices[id] = str(record.get(Files.field_key(record, "name"), id))
	return choices


func _build_row(index: int, taken: Dictionary) -> HBoxContainer:
	var row := HBoxContainer.new()
	var picker := EntryPicker.create()
	var current := _learned[index] if index < _learned.size() else ""
	EntryPicker.fill(picker, _power_names, taken, current, PLACEHOLDER)
	picker.item_selected.connect(func(_selected: int) -> void: _replace(index, EntryPicker.value(picker)))
	row.add_child(picker)
	if index < _learned.size():
		var remove := Button.new()
		remove.text = "Remove"
		remove.pressed.connect(_remove_at.bind(index))
		row.add_child(remove)
	return row


func _replace(index: int, id: String) -> void:
	if index >= _learned.size():
		if id.is_empty():
			return
		_learned.append(id)
	elif id.is_empty():
		_learned.remove_at(index)
	else:
		_learned[index] = id
	choices_changed.emit(power_choices())
	# The field that was just used is rebuilt once its own signal has finished.
	_render_rows.call_deferred()
	edited.emit()


func _remove_at(index: int) -> void:
	_learned.remove_at(index)
	_render()
	edited.emit()


func _filled() -> Array[String]:
	var ids: Array[String] = []
	for id in _learned:
		if not id.is_empty():
			ids.append(id)
	return ids


func _power_label(id: String) -> String:
	var entry: Variant = _power_names.get(id.to_lower())
	return entry.name if entry is Dictionary else id
