@tool
extends RefCounted

## What a race or a creature has by its kind: innate effects and its answers to each type of damage, each on a page of its own.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const InnateEffectsFields = preload("res://addons/rymora_content_editor/innate_effects_fields.gd")
const DamageReactionsFields = preload("res://addons/rymora_content_editor/damage_reactions_fields.gd")
const INNATE_KEY := "innateEffects"
const REACTIONS_KEY := "damageReactions"

var _innate := InnateEffectsFields.new()
var _reactions := DamageReactionsFields.new()


## Puts each section on the page [param add_page] makes for its title, a Callable that takes the title and returns the page.
func add_pages(add_page: Callable) -> void:
	for section in [_innate, _reactions]:
		section.edited.connect(func() -> void: edited.emit())
		add_page.call(section.name).add_child(section)


func display(record: Dictionary) -> void:
	_innate.display(Files.field(record, INNATE_KEY))
	_reactions.display(Files.field(record, REACTIONS_KEY))


## Writes the lists into the record, leaving out the ones that are empty. Returns {"error": message, "page": title of the
## section that failed}; the error is empty when it worked.
func apply_to(record: Dictionary) -> Dictionary:
	var innate := _innate.serialize()
	if not innate.error.is_empty():
		return {"error": innate.error, "page": _innate.name}
	var reactions := _reactions.serialize()
	if not reactions.error.is_empty():
		return {"error": reactions.error, "page": _reactions.name}
	_write(record, INNATE_KEY, innate.values)
	_write(record, REACTIONS_KEY, reactions.values)
	return {"error": "", "page": ""}


static func _write(record: Dictionary, key: String, values: Array) -> void:
	var existing := Files.field_key(record, key)
	if values.is_empty():
		record.erase(existing)
	else:
		record[existing] = values
