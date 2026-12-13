@tool
extends VBoxContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

## Edits the powers a monster has learned: a power picker with Add, and one row per learned power with Remove.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const POWERS_PATH := "res://assets/data/content/powers.json"

var _picker := SearchablePicker.option()
var _add := Button.new()
var _list := VBoxContainer.new()
var _empty := Label.new()
var _power_names: Dictionary = {}
var _learned: Array[String] = []


func _init() -> void:
	add_theme_constant_override("separation", 8)
	var title := Label.new()
	title.text = "Powers"
	add_child(title)
	var picker_row := HBoxContainer.new()
	_picker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_picker.fit_to_longest_item = false
	picker_row.add_child(_picker)
	_add.text = "Add"
	_add.pressed.connect(_add_picked_power)
	picker_row.add_child(_add)
	add_child(picker_row)
	_empty.text = "No powers learned."
	add_child(_empty)
	_list.add_theme_constant_override("separation", 4)
	add_child(_list)


## Reads the powers catalog again and returns its read error, or an empty text.
func reload_powers() -> String:
	var powers := Files.read_array(POWERS_PATH)
	_power_names.clear()
	for entry in powers.data:
		if entry is Dictionary and entry.get("id") is String and entry.get("name") is String:
			_power_names[entry.id.to_lower()] = {"id": entry.id, "name": entry.name}
	_render()
	return powers.error if not powers.ok else ""


func display(record: Dictionary) -> void:
	_learned.clear()
	var ids: Variant = record.get("powerIds", [])
	if ids is Array:
		for id in ids:
			if id is String and not _is_learned(id):
				_learned.append(id)
	_render()


## The ids of the learned powers.
func learned_ids() -> Array[String]:
	return _learned.duplicate()


func serialize() -> Dictionary:
	var ids: Array[String] = []
	for id in _learned:
		if not _power_names.has(id.to_lower()):
			return {"error": "Power %s is not in the powers catalog." % id}
		ids.append(_power_names[id.to_lower()].id)
	return {"error": "", "powerIds": ids}


func _render() -> void:
	_render_picker()
	for child in _list.get_children():
		_list.remove_child(child)
		child.queue_free()
	_empty.visible = _learned.is_empty()
	var sorted := _learned.duplicate()
	sorted.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_power_label(a), _power_label(b)))
	for id in sorted:
		_add_row(id)


func _add_row(id: String) -> void:
	var row := HBoxContainer.new()
	var name := Label.new()
	name.text = _power_label(id) if _power_names.has(id.to_lower()) else "%s (missing power)" % id
	name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(name)
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(_remove_power.bind(id))
	row.add_child(remove)
	_list.add_child(row)


func _render_picker() -> void:
	_picker.clear()
	var available: Array = _power_names.keys().filter(func(key: String) -> bool: return not _is_learned(key))
	available.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_power_names[a].name, _power_names[b].name))
	for key: String in available:
		_picker.add_item(_power_names[key].name)
		_picker.set_item_metadata(_picker.item_count - 1, _power_names[key].id)
	if available.is_empty():
		_picker.add_item("No powers registered." if _power_names.is_empty() else "All powers added.")
		_picker.set_item_disabled(0, true)
	_picker.disabled = available.is_empty()
	_add.disabled = available.is_empty()


func _add_picked_power() -> void:
	if _picker.disabled or _picker.selected < 0:
		return
	_learned.append(str(_picker.get_item_metadata(_picker.selected)))
	_render()
	edited.emit()


func _remove_power(id: String) -> void:
	_learned = _learned.filter(func(learned: String) -> bool: return learned.nocasecmp_to(id) != 0)
	_render()
	edited.emit()


func _is_learned(id: String) -> bool:
	return _learned.any(func(learned: String) -> bool: return learned.nocasecmp_to(id) == 0)


func _power_label(id: String) -> String:
	var entry: Variant = _power_names.get(id.to_lower())
	return entry.name if entry is Dictionary else id
