@tool
extends VBoxContainer

## Whether a hero can tame this creature, once a terrain or a region lists it, and what it becomes: an animal that fights in the
## party or a mount, which carries cargo and its rider at its own travel speed. A creature is never both (Ramiro, 2026-12-28).
## A tamable creature also lists the materials it makes while kept at a house with a stable (Ramiro, 2027-01-01).

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const StableMaterialFields = preload("res://addons/rymora_content_editor/stable_material_fields.gd")

const FIELD := "tamable"
const MOUNT_SPEED_FIELD := "mountSpeedPercent"

const NOT_TAMABLE := 0
const ANIMAL := 1
const MOUNT := 2

var _kind := OptionButton.new()
var _speed_row := HBoxContainer.new()
var _speed := LineEdit.new()
var _stable_materials := StableMaterialFields.new()


func _init() -> void:
	add_theme_constant_override("separation", 6)
	var title := Label.new()
	title.text = "Tamable"
	add_child(title)
	for choice in ["No", "Animal that fights", "Mount"]:
		_kind.add_item(choice)
	_kind.item_selected.connect(func(_index: int) -> void:
		_show_speed()
		edited.emit()
	)
	add_child(_kind)
	var speed_label := Label.new()
	speed_label.text = "Mount travel speed (%)"
	_speed_row.add_child(speed_label)
	_speed.custom_minimum_size.x = 105
	_speed.text_changed.connect(func(_text: String) -> void: edited.emit())
	_speed_row.add_child(_speed)
	add_child(_speed_row)
	_stable_materials.edited.connect(func() -> void: edited.emit())
	add_child(_stable_materials)
	_show_speed()


func display(record: Dictionary) -> void:
	var speed: Variant = Files.field(record, MOUNT_SPEED_FIELD)
	var tamable := bool(Files.field(record, FIELD, false))
	_kind.select(NOT_TAMABLE if not tamable else MOUNT if speed != null else ANIMAL)
	_speed.text = Files.number_text(speed)
	_stable_materials.display(record)
	_show_speed()


## Stores the choice, or returns why it can't be stored.
func apply_to(record: Dictionary) -> String:
	var speed := Files.number(_speed.text)
	if _kind.selected == MOUNT and (is_nan(speed) or speed < 0):
		return "The mount travel speed must be a number of 0 or more."
	Files.erase_field(record, FIELD)
	Files.erase_field(record, MOUNT_SPEED_FIELD)
	Files.erase_field(record, "stableMaterials")
	if _kind.selected != NOT_TAMABLE:
		record[FIELD] = true
	if _kind.selected == MOUNT:
		record[MOUNT_SPEED_FIELD] = speed
	return _stable_materials.apply_to(record) if _kind.selected != NOT_TAMABLE else ""


## Reads the materials catalog again and returns its read error, or an empty text.
func reload_materials() -> String:
	return _stable_materials.reload_materials()


func _show_speed() -> void:
	_speed_row.visible = _kind.selected == MOUNT
	_stable_materials.visible = _kind.selected != NOT_TAMABLE
