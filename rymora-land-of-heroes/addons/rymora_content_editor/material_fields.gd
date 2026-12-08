@tool
extends VBoxContainer

## Material fields beyond name, level and weight: rarity for every kind, and the color, element and terrains only some kinds carry.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const COLORED_KINDS := ["Wood", "Herb", "Gem"]
const ELEMENTAL_KINDS := ["Wood"]
const TERRAIN_KINDS := ["Herb"]
const NOT_RARE_KINDS := ["Herb"]
const ELEMENTS := {
	"Physical": "Physical", "Fire": "Fire", "Ice": "Ice", "Electric": "Electric", "Acid": "Acid",
	"Sonic": "Sonic", "Holy": "Holy", "Unholy": "Unholy", "Arcane": "Arcane",
}

var _rare := CheckBox.new()
var _color := LineEdit.new()
var _element := OptionButton.new()
var _terrains: Dictionary = {}
var _color_row := VBoxContainer.new()
var _element_row := VBoxContainer.new()
var _terrain_row := VBoxContainer.new()


func _init() -> void:
	add_theme_constant_override("separation", 8)
	_rare.text = "Rare"
	_rare.toggled.connect(func(_pressed: bool) -> void: edited.emit())
	add_child(_rare)
	_color.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_row(_color_row, "Color", _color)
	_element.add_item("None")
	_element.set_item_metadata(0, "")
	for key in Files.keys_by_label(ELEMENTS):
		_element.add_item(ELEMENTS[key])
		_element.set_item_metadata(_element.item_count - 1, key)
	_element.item_selected.connect(func(_index: int) -> void: edited.emit())
	_add_row(_element_row, "Element", _element)
	var grid := GridContainer.new()
	grid.columns = 3
	for key in Files.keys_by_label(MapPicker.TERRAIN_LABELS):
		var check := CheckBox.new()
		check.text = MapPicker.TERRAIN_LABELS[key]
		check.toggled.connect(func(_pressed: bool) -> void: edited.emit())
		grid.add_child(check)
		_terrains[key] = check
	_add_row(_terrain_row, "Terrains", grid)


func show_kind(kind: String) -> void:
	_rare.visible = kind not in NOT_RARE_KINDS
	_color_row.visible = kind in COLORED_KINDS
	_element_row.visible = kind in ELEMENTAL_KINDS
	_terrain_row.visible = kind in TERRAIN_KINDS


func display(record: Dictionary) -> void:
	_rare.button_pressed = record.get("rare", false) == true
	var color: Variant = record.get("color")
	_color.text = color if color is String else ""
	_element.select(0)
	for index in _element.item_count:
		if str(_element.get_item_metadata(index)) == str(record.get("element", "")):
			_element.select(index)
	var terrains: Variant = record.get("terrains", [])
	for key in _terrains:
		_terrains[key].button_pressed = terrains is Array and terrains.has(key)


## Writes the fields of [param kind] into [param record] and removes the ones that kind does not carry.
func apply(record: Dictionary, kind: String) -> void:
	_store(record, "rare", true, _rare.button_pressed and kind not in NOT_RARE_KINDS)
	_store(record, "color", _color.text.strip_edges(), kind in COLORED_KINDS)
	_store(record, "element", str(_element.get_item_metadata(_element.selected)), kind in ELEMENTAL_KINDS)
	var terrains: Array = []
	for key in Files.keys_by_label(MapPicker.TERRAIN_LABELS):
		if _terrains[key].button_pressed:
			terrains.append(key)
	_store(record, "terrains", terrains, kind in TERRAIN_KINDS)


func _add_row(row: VBoxContainer, title: String, control: Control) -> void:
	var label := Label.new()
	label.text = title
	row.add_child(label)
	row.add_child(control)
	add_child(row)


static func _store(record: Dictionary, key: String, value: Variant, carried: bool) -> void:
	if carried and not (value is String and value.is_empty()) and not (value is Array and value.is_empty()):
		record[key] = value
	else:
		record.erase(key)
