@tool
extends "res://addons/rymora_content_editor/list_section_fields.gd"

## The weaknesses, resistances and applied effects of a race or creature, by damage type.

const DamageReactionFields = preload("res://addons/rymora_content_editor/damage_reaction_fields.gd")


func _init() -> void:
	super("Weaknesses and resistances", "Add reaction")


func _create_row(original: Dictionary) -> Control:
	return DamageReactionFields.new(original)
