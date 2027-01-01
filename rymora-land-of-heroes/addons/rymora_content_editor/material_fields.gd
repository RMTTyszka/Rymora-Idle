@tool
extends VBoxContainer

## Material fields beyond name, level and weight: rarity for every kind, and the color, element, terrains and brews
## only some kinds carry. A herb names the potion and the elixir Alchemy brews from it, and what those do is edited here
## too, written back to the items and effects catalogs. A herb that is not rare also names the seed Alchemy makes from it
## for the garden of the house: an item of the items catalog marked as a seed.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const BrewFields = preload("res://addons/rymora_content_editor/brew_fields.gd")
const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const ITEMS_PATH := "res://assets/data/content/items.json"
const EFFECTS_PATH := "res://assets/data/content/effects.json"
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
var _seed_row := VBoxContainer.new()
var _seed_picker := SearchablePicker.option()
var _seed_id := ""
var _potion := BrewFields.new("Potion", false)
var _elixir := BrewFields.new("Elixir", true)
## The items and effects catalogs as last read: {items, effects, items_source, effects_source}. The brews write into this
## same dictionary, so reading again refills it instead of replacing it.
var _catalogs: Dictionary = {}
var _saved_catalogs := ""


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
	_seed_picker.fit_to_longest_item = false
	_seed_picker.item_selected.connect(func(index: int) -> void:
		_seed_id = str(_seed_picker.get_item_metadata(index))
		edited.emit()
	)
	_add_row(_seed_row, "Seed", _seed_picker)
	_brew_rows.add_theme_constant_override("separation", 16)
	add_child(_brew_rows)
	for brew in [_potion, _elixir]:
		brew.edited.connect(func() -> void: edited.emit())
		_brew_rows.add_child(brew)


func show_kind(kind: String) -> void:
	_color_row.visible = kind in COLORED_KINDS
	_element_row.visible = kind in ELEMENTAL_KINDS
	_terrain_row.visible = kind in TERRAIN_KINDS
	_brew_rows.visible = kind in BREWING_KINDS
	_seed_row.visible = kind in BREWING_KINDS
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
	_read_catalogs()
	_seed_id = str(record.get("seed", ""))
	_fill_seeds()
	_potion.display(_catalogs, str(record.get("potion", "")))
	_elixir.display(_catalogs, str(record.get("elixir", "")))


## Writes the fields of [param kind] into [param record], removes the ones that kind does not carry, and returns an
## error text, or an empty text when they are valid. What the brews do is kept for [method save_brews].
func apply(record: Dictionary, kind: String) -> String:
	_store(record, "rare", true, _rare.button_pressed)
	_store(record, "color", _color.text.strip_edges(), kind in COLORED_KINDS)
	_store(record, "element", str(_element.get_item_metadata(_element.selected)), kind in ELEMENTAL_KINDS)
	var terrains: Array = []
	for key in _terrains:
		if _terrains[key].button_pressed:
			terrains.append(key)
	_store(record, "terrains", terrains, kind in TERRAIN_KINDS)
	_store(record, "potion", _potion.selected_id(), kind in BREWING_KINDS)
	_store(record, "elixir", _elixir.selected_id(), kind in BREWING_KINDS)
	_store(record, "seed", _seed_id, kind in BREWING_KINDS and not _rare.button_pressed)
	if kind not in BREWING_KINDS:
		return ""
	for brew in [_potion, _elixir]:
		var error: String = brew.apply_to_catalogs()
		if not error.is_empty():
			return error
	return ""


## Saves what the brews of the shown herb do into the items and effects catalogs, when it changed. Returns an error text,
## or an empty text.
func save_brews() -> String:
	if _catalogs.is_empty() or _snapshot() == _saved_catalogs:
		return ""
	var error := Files.save_array(ITEMS_PATH, _catalogs.items, _catalogs.items_source)
	if error.is_empty():
		error = Files.save_array(EFFECTS_PATH, _catalogs.effects, _catalogs.effects_source)
	_read_catalogs()
	return error


## Lists the items marked as seeds, so a seed added or removed in the Items editor shows up here.
func _fill_seeds() -> void:
	_seed_picker.clear()
	_seed_picker.add_item("None")
	_seed_picker.set_item_metadata(0, "")
	var seeds: Array = _catalogs.get("items", []).filter(func(item: Variant) -> bool:
		return item is Dictionary and item.get("seed", false) == true and item.get("id") is String and item.get("name") is String)
	seeds.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(a.name, b.name))
	var selected := 0
	for item: Dictionary in seeds:
		_seed_picker.add_item(item.name)
		_seed_picker.set_item_metadata(_seed_picker.item_count - 1, item.id)
		if str(item.id).nocasecmp_to(_seed_id) == 0:
			selected = _seed_picker.item_count - 1
	if selected == 0 and not _seed_id.is_empty():
		_seed_picker.add_item(_seed_id + " (missing)")
		_seed_picker.set_item_metadata(_seed_picker.item_count - 1, _seed_id)
		selected = _seed_picker.item_count - 1
	_seed_picker.select(selected)


func _read_catalogs() -> void:
	var items := Files.read_array(ITEMS_PATH)
	var effects := Files.read_array(EFFECTS_PATH)
	_catalogs.clear()
	if items.ok and effects.ok:
		_catalogs.merge({"items": items.data, "effects": effects.data, "items_source": items.source, "effects_source": effects.source})
	_saved_catalogs = _snapshot()


func _snapshot() -> String:
	return "" if _catalogs.is_empty() else JSON.stringify([_catalogs.items, _catalogs.effects])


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
