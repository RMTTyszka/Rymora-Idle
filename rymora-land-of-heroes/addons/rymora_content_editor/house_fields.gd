@tool
extends VBoxContainer

## What a house type is made of: the parts it takes (each needs the full total), the lowest material level, what the house holds
## and allows, and its sprite on the map.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CoinField = preload("res://addons/rymora_content_editor/coin_field.gd")
const SpriteField = preload("res://addons/rymora_content_editor/sprite_field.gd")

const PAGE_CONSTRUCTION := "Construction"
const PAGE_FEATURES := "Features"
const PAGE_SPRITE := "Sprite"
const INT_MAX := 2147483647
const PARTS := {
	"Carpentry": "Carpentry (planks)",
	"Blacksmithing": "Blacksmithing (ingots)",
	"Gathering": "Gathering (herbs)",
	"AnimalTaming": "Animal taming (tests only)",
}

var _part_boxes := {}
var _total := LineEdit.new()
var _minimum_level := LineEdit.new()
var _storage_weight := LineEdit.new()
var _workstations := LineEdit.new()
var _kept_animals := LineEdit.new()
var _furniture_slots := LineEdit.new()
var _garden_plots := LineEdit.new()
var _permit_price := CoinField.new(true)
var _allows_plants := CheckBox.new()
var _raises_animals := CheckBox.new()
var _sprite := SpriteField.new()


## Puts each section on the page [param add_page] makes for its title, a Callable that takes the title and returns the page.
func add_pages(add_page: Callable) -> void:
	var construction: VBoxContainer = add_page.call(PAGE_CONSTRUCTION)
	_add_label(construction, "Parts")
	for part in PARTS:
		var box := CheckBox.new()
		box.text = PARTS[part]
		box.toggled.connect(func(_pressed: bool) -> void: edited.emit())
		construction.add_child(box)
		_part_boxes[part] = box
	_add_input(construction, "Total needed by each part", _total)
	_add_input(construction, "Minimum material level", _minimum_level)
	_add_label(construction, "Building Charter price")
	_permit_price.edited.connect(func() -> void: edited.emit())
	construction.add_child(_permit_price)
	var features: VBoxContainer = add_page.call(PAGE_FEATURES)
	_add_input(features, "Storage weight", _storage_weight)
	_add_input(features, "Workstations", _workstations)
	_add_input(features, "Kept animals and mounts", _kept_animals)
	_add_input(features, "Furniture slots", _furniture_slots)
	_add_input(features, "Garden plots", _garden_plots)
	for box: CheckBox in [_allows_plants, _raises_animals]:
		box.toggled.connect(func(_pressed: bool) -> void: edited.emit())
		features.add_child(box)
	_allows_plants.text = "Allows plants"
	_raises_animals.text = "Raises animals"
	_sprite.edited.connect(func() -> void: edited.emit())
	(add_page.call(PAGE_SPRITE) as VBoxContainer).add_child(_sprite)


func display(record: Dictionary) -> void:
	var parts: Variant = Files.field(record, "parts", [])
	for part in _part_boxes:
		_part_boxes[part].button_pressed = parts is Array and parts.has(part)
	_total.text = Files.number_text(Files.field(record, "totalPerPart"))
	_minimum_level.text = Files.number_text(Files.field(record, "minimumMaterialLevel"))
	_storage_weight.text = Files.number_text(Files.field(record, "storageWeight"))
	_workstations.text = Files.number_text(Files.field(record, "workstations"))
	_kept_animals.text = Files.number_text(Files.field(record, "keptAnimals"))
	_furniture_slots.text = Files.number_text(Files.field(record, "furnitureSlots"))
	_garden_plots.text = Files.number_text(Files.field(record, "gardenPlots"))
	_permit_price.set_copper(Files.field(record, "permitPrice"))
	_allows_plants.button_pressed = Files.field(record, "allowsPlants", false) == true
	_raises_animals.button_pressed = Files.field(record, "raisesAnimals", false) == true
	_sprite.load_sprite(Files.field(record, "sprite"))


## Writes the fields into [param record]. Returns {"error": message, "page": title of the page that failed}; the error is empty
## when it worked.
func apply_to(record: Dictionary) -> Dictionary:
	var parts: Array = _part_boxes.keys().filter(func(part: String) -> bool: return _part_boxes[part].button_pressed)
	if parts.is_empty():
		return _failure(PAGE_CONSTRUCTION, "Choose at least one part.")
	var total := _whole_number(_total.text, 1)
	if total < 0:
		return _failure(PAGE_CONSTRUCTION, "Enter a whole total of one or more.")
	var level := _whole_number(_minimum_level.text, 1)
	if level < 0:
		return _failure(PAGE_CONSTRUCTION, "Enter a whole minimum level of one or more.")
	var price := _permit_price.copper()
	if not price.error.is_empty():
		return _failure(PAGE_CONSTRUCTION, "Building Charter price: %s Leave it empty while it is not set." % price.error)
	var weight := Files.number(_storage_weight.text)
	if is_nan(weight) or weight < 0.0:
		return _failure(PAGE_FEATURES, "Enter a storage weight of zero or more.")
	var workstations := _whole_number(_workstations.text, 0)
	if workstations < 0:
		return _failure(PAGE_FEATURES, "Enter a whole number of workstations, zero or more.")
	var kept := _whole_number(_kept_animals.text, 0)
	if kept < 0:
		return _failure(PAGE_FEATURES, "Enter a whole number of kept animals, zero or more.")
	var furniture := _whole_number(_furniture_slots.text, 0)
	if furniture < 0:
		return _failure(PAGE_FEATURES, "Enter a whole number of furniture slots, zero or more.")
	var plots := _whole_number(_garden_plots.text, 0)
	if plots < 0:
		return _failure(PAGE_FEATURES, "Enter a whole number of garden plots, zero or more.")
	if plots > 0 and not _allows_plants.button_pressed:
		return _failure(PAGE_FEATURES, "Only a house that allows plants has garden plots.")
	var sprite := _sprite.serialize()
	if not sprite.error.is_empty():
		return _failure(PAGE_SPRITE, sprite.error)
	Files.set_field(record, "parts", parts)
	Files.set_field(record, "totalPerPart", total)
	Files.set_field(record, "minimumMaterialLevel", level)
	Files.set_field(record, "storageWeight", weight)
	Files.set_field(record, "workstations", workstations)
	Files.set_field(record, "keptAnimals", kept)
	Files.set_field(record, "furnitureSlots", furniture)
	Files.set_field(record, "gardenPlots", plots)
	if price.copper == null:
		Files.erase_field(record, "permitPrice")
	else:
		Files.set_field(record, "permitPrice", price.copper)
	Files.set_field(record, "allowsPlants", _allows_plants.button_pressed)
	Files.set_field(record, "raisesAnimals", _raises_animals.button_pressed)
	if sprite.sprite == null:
		Files.erase_field(record, "sprite")
	else:
		Files.set_field(record, "sprite", sprite.sprite)
	return {"error": "", "page": ""}


static func _failure(page: String, message: String) -> Dictionary:
	return {"error": message, "page": page}


## The whole number typed in [param text] when it is at least [param minimum], otherwise -1.
static func _whole_number(text: String, minimum: int) -> int:
	var input := text.strip_edges()
	if not input.is_valid_int():
		return -1
	var value := input.to_int()
	return value if value >= minimum and value <= INT_MAX else -1


func _add_label(parent: Control, text: String) -> void:
	var label := Label.new()
	label.text = text
	parent.add_child(label)


func _add_input(parent: Control, title: String, field: LineEdit) -> void:
	_add_label(parent, title)
	field.text_changed.connect(func(_text: String) -> void: edited.emit())
	parent.add_child(field)
