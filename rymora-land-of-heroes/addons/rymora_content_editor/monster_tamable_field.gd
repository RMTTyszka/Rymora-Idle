@tool
extends CheckBox

## Marks a monster as tamable: a terrain can then list it among the animals a hero can tame there.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")

const FIELD := "tamable"


func _init() -> void:
	text = "Tamable"
	toggled.connect(func(_pressed: bool) -> void: edited.emit())


func display(record: Dictionary) -> void:
	set_pressed_no_signal(bool(Files.field(record, FIELD, false)))


func apply_to(record: Dictionary) -> void:
	record.erase(Files.field_key(record, FIELD))
	if button_pressed:
		record[FIELD] = true
