@tool
extends RefCounted

## Edits the attribute, skill and property points of a monster, each on a page of its own.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const StatBonusFields = preload("res://addons/rymora_content_editor/stat_bonus_fields.gd")

var _attributes := StatBonusFields.new("Attributes", StatBonusFields.ATTRIBUTES)
var _skills := StatBonusFields.new("Skills", StatBonusFields.SKILLS)
var _properties := StatBonusFields.new("Properties", StatBonusFields.bonus_properties())


## Puts each section on the page [param add_page] makes for its title, a Callable that takes the title and returns the page.
func add_pages(add_page: Callable) -> void:
	for section in [_attributes, _skills, _properties]:
		section.edited.connect(func() -> void: edited.emit())
		add_page.call(section.name).add_child(section)


func display(record: Dictionary) -> void:
	_attributes.display(_stored(record, "attributeBonuses"))
	_skills.display(_stored(record, "skillBonuses"))
	_properties.display(_stored(record, "propertyBonuses"))


## Returns the points of each section, or {"error": message, "page": title of the section that failed}.
func serialize() -> Dictionary:
	var attributes := _attributes.serialize()
	if not attributes.error.is_empty():
		return {"error": attributes.error, "page": _attributes.name}
	var skills := _skills.serialize()
	if not skills.error.is_empty():
		return {"error": skills.error, "page": _skills.name}
	var properties := _properties.serialize()
	if not properties.error.is_empty():
		return {"error": properties.error, "page": _properties.name}
	return {"error": "", "attributes": attributes.values, "skills": skills.values, "properties": properties.values}


static func _stored(record: Dictionary, key: String) -> Variant:
	return record.get(Files.field_key(record, key), {})
