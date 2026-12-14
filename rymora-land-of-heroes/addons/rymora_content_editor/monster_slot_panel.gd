@tool
extends PanelContainer

## One equipment slot of a creature: its pool of equipment, or a natural weapon/armor for the slots that allow it.

signal edited

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const NaturalGearFields = preload("res://addons/rymora_content_editor/natural_gear_fields.gd")

const SOURCE_EQUIPMENT := 0
const SOURCE_NATURAL := 1

var slot: String
var _title := Label.new()
var _source := OptionButton.new()
var _picker_row := HBoxContainer.new()
var _picker := SearchablePicker.option()
var _add := Button.new()
var _list := VBoxContainer.new()
var _empty := Label.new()
var _natural: NaturalGearFields
var _selected: Array = []
var _compatible: Dictionary = {}
var _labels: Dictionary = {}
var _is_natural := false
var _title_text: String


## [param natural_kind] is a [constant NaturalGearFields.KIND_WEAPON] or [constant NaturalGearFields.KIND_ARMOR]; empty when the slot has no natural option.
func _init(slot_key: String, title_text: String, natural_kind: String = "") -> void:
	slot = slot_key
	_title_text = title_text
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	var margin := MarginContainer.new()
	for side in ["left", "top", "right", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 8)
	add_child(margin)
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 6)
	margin.add_child(rows)
	rows.add_child(_build_header(not natural_kind.is_empty()))
	_picker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_picker.fit_to_longest_item = false
	_picker_row.add_child(_picker)
	_add.text = "Add"
	_add.pressed.connect(_add_picked_item)
	_picker_row.add_child(_add)
	rows.add_child(_picker_row)
	_empty.text = "No equipment added."
	rows.add_child(_empty)
	_list.add_theme_constant_override("separation", 4)
	rows.add_child(_list)
	if not natural_kind.is_empty():
		_natural = NaturalGearFields.new(natural_kind)
		_natural.edited.connect(func() -> void: edited.emit())
		rows.add_child(_natural)


func has_natural_option() -> bool:
	return _natural != null


func uses_natural() -> bool:
	return _is_natural


func selected_items() -> Array:
	return _selected


## Replaces the slot's content and redraws it against the equipment that fits it.
func display(selected: Array, natural_value: Variant, compatible: Dictionary, labels: Dictionary) -> void:
	_selected = selected.duplicate()
	_compatible = compatible
	_labels = labels
	_is_natural = has_natural_option() and _natural.has_value(natural_value)
	if has_natural_option():
		_natural.display(natural_value)
	_render()


## Redraws after the equipment catalog changed, keeping what the slot holds.
func refresh(compatible: Dictionary, labels: Dictionary) -> void:
	_compatible = compatible
	_labels = labels
	_render()


## Returns {"error": String, "names": Array[String]}: the stored ids of the listed equipment.
func serialize_pool() -> Dictionary:
	var names: Array[String] = []
	for name in _selected:
		if not name is String or not _compatible.has(name.to_lower()):
			return {"error": "%s has missing or incompatible equipment." % _title_text}
		names.append(_compatible[name.to_lower()])
	return {"error": "", "names": names}


## Returns what [NaturalGearFields] serializes, for the slots that use natural gear.
func serialize_natural() -> Dictionary:
	return _natural.serialize()


func add_item(item: String) -> void:
	_selected.append(item)
	_render()
	edited.emit()


func remove_item(name: String) -> void:
	_selected = _selected.filter(func(item: Variant) -> bool: return str(item).nocasecmp_to(name) != 0)
	_render()
	edited.emit()


func _build_header(can_be_natural: bool) -> HBoxContainer:
	var header := HBoxContainer.new()
	header.add_theme_constant_override("separation", 8)
	_title.text = _title_text
	_title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(_title)
	if can_be_natural:
		_source.add_item("Equipment")
		_source.add_item("Natural")
		_source.item_selected.connect(_on_source_selected)
		header.add_child(_source)
	return header


func _on_source_selected(index: int) -> void:
	_is_natural = index == SOURCE_NATURAL
	_render()
	edited.emit()


func _render() -> void:
	_title.text = "%s (%d)" % [_title_text, _selected.size()] if _selected.size() > 0 and not _is_natural else _title_text
	if has_natural_option():
		_source.select(SOURCE_NATURAL if _is_natural else SOURCE_EQUIPMENT)
		_natural.visible = _is_natural
	_picker_row.visible = not _is_natural
	_list.visible = not _is_natural
	if _is_natural:
		_empty.visible = false
		return
	var selected_keys: Dictionary = {}
	for name in _selected:
		selected_keys[str(name).to_lower()] = true
	_render_picker(selected_keys)
	_render_selected()


func _render_picker(selected_keys: Dictionary) -> void:
	_picker.clear()
	var available: Array = _compatible.keys().filter(func(key: String) -> bool: return not selected_keys.has(key))
	available.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_label(a), _label(b)))
	for key: String in available:
		_picker.add_item(_label(key))
		_picker.set_item_metadata(_picker.item_count - 1, _compatible[key])
	if available.is_empty():
		_picker.add_item("No equipment for this slot." if _compatible.is_empty() else "All equipment added.")
		_picker.set_item_disabled(0, true)
	_picker.disabled = available.is_empty()
	_add.disabled = available.is_empty()


func _render_selected() -> void:
	for child in _list.get_children():
		_list.remove_child(child)
		child.queue_free()
	var names: Array = _selected.map(func(name: Variant) -> String: return str(name))
	names.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_label(a), _label(b)))
	for name: String in names:
		var row := HBoxContainer.new()
		row.set_meta("item", name)
		var label := Label.new()
		label.text = _label(name) if _compatible.has(name.to_lower()) else "%s (missing or incompatible)" % name
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(label)
		var remove := Button.new()
		remove.text = "Remove"
		remove.pressed.connect(remove_item.bind(name))
		row.add_child(remove)
		_list.add_child(row)
	_empty.visible = names.is_empty()


func _add_picked_item() -> void:
	if _picker.disabled or _picker.selected < 0:
		return
	add_item(_picker.get_item_metadata(_picker.selected))


func _label(name: String) -> String:
	return str(_labels.get(name.to_lower(), name))
