@tool
extends VBoxContainer

## Edits the attribute, skill and property points of a monster.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const StatBonusFields = preload("res://addons/rymora_content_editor/stat_bonus_fields.gd")

var _attributes := StatBonusFields.new("Attributes", StatBonusFields.ATTRIBUTES, true)
var _skills := StatBonusFields.new("Skills", StatBonusFields.SKILLS, false)
var _properties := StatBonusFields.new("Properties", StatBonusFields.bonus_properties(), false)


func _init() -> void:
	add_theme_constant_override("separation", 8)
	for section in [_attributes, _skills, _properties]:
		section.edited.connect(func() -> void: edited.emit())
		add_child(section)


func display(record: Dictionary) -> void:
	_attributes.display(_stored(record, "attributeBonuses"))
	_skills.display(_stored(record, "skillBonuses"))
	_properties.display(_stored(record, "propertyBonuses"))


func serialize() -> Dictionary:
	var attributes := _attributes.serialize()
	if not attributes.error.is_empty():
		return attributes
	var skills := _skills.serialize()
	if not skills.error.is_empty():
		return skills
	var properties := _properties.serialize()
	if not properties.error.is_empty():
		return properties
	return {"error": "", "attributes": attributes.values, "skills": skills.values, "properties": properties.values}


static func _stored(record: Dictionary, key: String) -> Variant:
	return record.get(Files.field_key(record, key), {})
