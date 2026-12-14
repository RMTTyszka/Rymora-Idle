@tool
extends PanelContainer

## One equipment slot of a creature: a single searchable field for its equipment, or a natural weapon/armor for the slots that allow it.

signal edited

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const NaturalGearFields = preload("res://addons/rymora_content_editor/natural_gear_fields.gd")

const SOURCE_EQUIPMENT := 0
const SOURCE_NATURAL := 1
const NO_ITEM := "None"

var slot: String
var _title := Label.new()
var _source := OptionButton.new()
var _picker := SearchablePicker.option()
var _natural: NaturalGearFields
var _value := ""
# Items a record stored after the first one; kept untouched until the field is changed.
var _extras: Array = []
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
	_picker.item_selected.connect(_on_item_selected)
	rows.add_child(_picker)
	if not natural_kind.is_empty():
		_natural = NaturalGearFields.new(natural_kind)
		_natural.edited.connect(func() -> void: edited.emit())
		rows.add_child(_natural)


func has_natural_option() -> bool:
	return _natural != null


func uses_natural() -> bool:
	return _is_natural


func selected_items() -> Array:
	var items: Array = [] if _value.is_empty() else [_value]
	items.append_array(_extras)
	return items


## Replaces the slot's content and redraws it against the equipment that fits it.
func display(selected: Array, natural_value: Variant, compatible: Dictionary, labels: Dictionary) -> void:
	_value = str(selected[0]) if not selected.is_empty() else ""
	_extras = selected.slice(1)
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


## Returns {"error": String, "names": Array[String]}: the stored ids of the chosen equipment.
func serialize_pool() -> Dictionary:
	var names: Array[String] = []
	for name in selected_items():
		if not name is String or not _compatible.has(name.to_lower()):
			return {"error": "%s has missing or incompatible equipment." % _title_text}
		names.append(_compatible[name.to_lower()])
	return {"error": "", "names": names}


## Returns what [NaturalGearFields] serializes, for the slots that use natural gear.
func serialize_natural() -> Dictionary:
	return _natural.serialize()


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


func _on_item_selected(index: int) -> void:
	_value = str(_picker.get_item_metadata(index))
	_extras = []
	edited.emit()


func _render() -> void:
	if has_natural_option():
		_source.select(SOURCE_NATURAL if _is_natural else SOURCE_EQUIPMENT)
		_natural.visible = _is_natural
	_picker.visible = not _is_natural
	if not _is_natural:
		_render_picker()


func _render_picker() -> void:
	_picker.clear()
	_picker.add_item(NO_ITEM)
	_picker.set_item_metadata(0, "")
	var keys: Array = _compatible.keys()
	keys.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_label(a), _label(b)))
	for key: String in keys:
		_picker.add_item(_label(key))
		_picker.set_item_metadata(_picker.item_count - 1, _compatible[key])
	if not _value.is_empty() and not _compatible.has(_value.to_lower()):
		_picker.add_item("%s (missing or incompatible)" % _label(_value))
		_picker.set_item_metadata(_picker.item_count - 1, _value)
	_picker.select(_index_of(_value))


func _index_of(value: String) -> int:
	for index in _picker.item_count:
		if str(_picker.get_item_metadata(index)).nocasecmp_to(value) == 0:
			return index
	return 0


func _label(name: String) -> String:
	return str(_labels.get(name.to_lower(), name))
