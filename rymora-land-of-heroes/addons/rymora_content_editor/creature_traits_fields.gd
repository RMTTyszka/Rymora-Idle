@tool
extends VBoxContainer

## What a race or a creature has by its kind: innate effects and its answers to each type of damage.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const InnateEffectsFields = preload("res://addons/rymora_content_editor/innate_effects_fields.gd")
const DamageReactionsFields = preload("res://addons/rymora_content_editor/damage_reactions_fields.gd")
const SectionTabs = preload("res://addons/rymora_content_editor/section_tabs.gd")
const INNATE_KEY := "innateEffects"
const REACTIONS_KEY := "damageReactions"

var _innate := InnateEffectsFields.new()
var _reactions := DamageReactionsFields.new()


func _init() -> void:
	var tabs := SectionTabs.new()
	add_child(tabs)
	for section in [_innate, _reactions]:
		section.edited.connect(func() -> void: edited.emit())
		tabs.add_section(section.name, section)


func display(record: Dictionary) -> void:
	_innate.display(Files.field(record, INNATE_KEY))
	_reactions.display(Files.field(record, REACTIONS_KEY))


## Writes the lists into the record, leaving out the ones that are empty. Returns an error message, or "" when it worked.
func apply_to(record: Dictionary) -> String:
	var innate := _innate.serialize()
	if not innate.error.is_empty():
		return innate.error
	var reactions := _reactions.serialize()
	if not reactions.error.is_empty():
		return reactions.error
	_write(record, INNATE_KEY, innate.values)
	_write(record, REACTIONS_KEY, reactions.values)
	return ""


static func _write(record: Dictionary, key: String, values: Array) -> void:
	var existing := Files.field_key(record, key)
	if values.is_empty():
		record.erase(existing)
	else:
		record[existing] = values
