@tool
extends VBoxContainer

## Material fields beyond name, level and weight: rarity for every kind, and the color, element, terrains and brews
## only some kinds carry. A herb can name the potion and the elixir Alchemy brews from it.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const ITEMS_PATH := "res://assets/data/content/items.json"
const BREWING_KINDS := ["Herb"]
const COLORED_KINDS := ["Wood", "Herb", "Gem"]
const ELEMENTAL_KINDS := ["Wood"]
const TERRAIN_KINDS := ["Herb"]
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
var _terrain_grid := GridContainer.new()
var _brew_rows := VBoxContainer.new()
var _potion := SearchablePicker.option()
var _elixir := SearchablePicker.option()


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
	_terrain_grid.columns = 3
	_add_row(_terrain_row, "Terrains", _terrain_grid)
	_brew_rows.add_theme_constant_override("separation", 8)
	add_child(_brew_rows)
	for picker: OptionButton in [_potion, _elixir]:
		picker.fit_to_longest_item = false
		picker.item_selected.connect(func(_index: int) -> void: edited.emit())
	_add_brew_row("Potion", _potion)
	_add_brew_row("Elixir", _elixir)


func show_kind(kind: String) -> void:
	_color_row.visible = kind in COLORED_KINDS
	_element_row.visible = kind in ELEMENTAL_KINDS
	_terrain_row.visible = kind in TERRAIN_KINDS
	_brew_rows.visible = kind in BREWING_KINDS
	_load_terrains()


func display(record: Dictionary) -> void:
	_rare.button_pressed = record.get("rare", false) == true
	var color: Variant = record.get("color")
	_color.text = color if color is String else ""
	_element.select(0)
	for index in _element.item_count:
		if str(_element.get_item_metadata(index)) == str(record.get("element", "")):
			_element.select(index)
	_load_terrains()
	var terrains: Variant = record.get("terrains", [])
	for key in _terrains:
		_terrains[key].button_pressed = terrains is Array and terrains.has(key)
	var items := _read_consumables()
	_fill_brew(_potion, items.filter(func(item: Dictionary) -> bool: return item.get("elixir", false) != true), str(record.get("potion", "")))
	_fill_brew(_elixir, items.filter(func(item: Dictionary) -> bool: return item.get("elixir", false) == true), str(record.get("elixir", "")))


## Writes the fields of [param kind] into [param record] and removes the ones that kind does not carry.
func apply(record: Dictionary, kind: String) -> void:
	_store(record, "rare", true, _rare.button_pressed)
	_store(record, "color", _color.text.strip_edges(), kind in COLORED_KINDS)
	_store(record, "element", str(_element.get_item_metadata(_element.selected)), kind in ELEMENTAL_KINDS)
	var terrains: Array = []
	for key in _terrains:
		if _terrains[key].button_pressed:
			terrains.append(key)
	_store(record, "terrains", terrains, kind in TERRAIN_KINDS)
	_store(record, "potion", _selected_id(_potion), kind in BREWING_KINDS)
	_store(record, "elixir", _selected_id(_elixir), kind in BREWING_KINDS)


static func _selected_id(picker: OptionButton) -> String:
	return str(picker.get_item_metadata(picker.selected)) if picker.selected >= 0 else ""


## The consumable items of the items catalog, the only ones a herb can brew.
static func _read_consumables() -> Array:
	var items := Files.read_array(ITEMS_PATH)
	if not items.ok:
		return []
	return items.data.filter(func(item: Variant) -> bool:
		return item is Dictionary and item.get("consumable", false) == true and item.get("id") is String and item.get("name") is String)


## Lists [param items] in [param picker] after "None" and selects [param selected_id], shown as missing when no item has it.
static func _fill_brew(picker: OptionButton, items: Array, selected_id: String) -> void:
	picker.clear()
	picker.add_item("None")
	picker.set_item_metadata(0, "")
	items.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(a.name, b.name))
	var selected := 0
	for item: Dictionary in items:
		picker.add_item(item.name)
		picker.set_item_metadata(picker.item_count - 1, item.id)
		if str(item.id).nocasecmp_to(selected_id) == 0:
			selected = picker.item_count - 1
	if selected == 0 and not selected_id.is_empty():
		picker.add_item(selected_id + " (missing)")
		picker.set_item_metadata(picker.item_count - 1, selected_id)
		selected = picker.item_count - 1
	picker.select(selected)


## Lists the terrains registered in the map, so a terrain added or removed there shows up here.
func _load_terrains() -> void:
	var types := Files.terrain_types()
	if types.size() == _terrains.size() and types.all(func(type: String) -> bool: return _terrains.has(type)):
		return
	for check in _terrain_grid.get_children():
		check.free()
	_terrains.clear()
	var labels := {}
	for type in types:
		labels[type] = MapPicker.terrain_label(type)
	for type in Files.keys_by_label(labels):
		var check := CheckBox.new()
		check.text = labels[type]
		check.toggled.connect(func(_pressed: bool) -> void: edited.emit())
		_terrain_grid.add_child(check)
		_terrains[type] = check


func _add_brew_row(title: String, picker: OptionButton) -> void:
	var label := Label.new()
	label.text = title
	_brew_rows.add_child(label)
	_brew_rows.add_child(picker)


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
