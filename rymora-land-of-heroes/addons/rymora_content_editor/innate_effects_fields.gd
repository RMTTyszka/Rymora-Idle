@tool
extends "res://addons/rymora_content_editor/list_section_fields.gd"

## The effects a race or creature has through the whole combat. Each is picked from the effect catalog or written here.

const EffectSourceFields = preload("res://addons/rymora_content_editor/effect_source_fields.gd")


func _init() -> void:
	super("Innate effects", "Add innate effect")


func _create_row(original: Dictionary) -> Control:
	return EffectSourceFields.new(original, false)
