@tool
extends VBoxContainer

## The animals and mounts a hero can tame on a terrain or in a region: one searchable field per creature flagged Tamable, always
## followed by an empty one.
## Each animal has the chance it is drawn with, filled in as an encounter's is: empty shares what is left equally.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EntryPicker = preload("res://addons/rymora_content_editor/entry_picker.gd")
const MonsterTamableField = preload("res://addons/rymora_content_editor/monster_tamable_field.gd")

const CREATURES := "res://assets/data/content/creatures.json"
const EncounterChances = preload("res://addons/rymora_content_editor/encounter_chances.gd")

const FIELD := "tamableCreatures"
const CHANCES_FIELD := "tamableChances"
const PLACEHOLDER := "Select a creature"

var _list := VBoxContainer.new()
var _creatures: Dictionary = {}
# One id per tamable creature of the terrain or region.
var _chosen: Array[String] = []
# The chance text typed for each chosen creature, by lowercase id.
var _chance_texts := {}


func _init() -> void:
	add_theme_constant_override("separation", 4)
	_list.add_theme_constant_override("separation", 4)
	add_child(_list)


## Reads the creatures again and returns the read error, or an empty text.
func reload_catalog() -> String:
	var result := Files.read_array(CREATURES)
	if not result.ok:
		return result.error
	_creatures.clear()
	for creature in result.data:
		if creature is Dictionary and bool(Files.field(creature, MonsterTamableField.FIELD, false)):
			var id := str(Files.field(creature, "id"))
			var creature_name := str(Files.field(creature, "name"))
			if not id.is_empty() and not creature_name.strip_edges().is_empty():
				_creatures[id.to_lower()] = {"id": id, "name": creature_name}
	_render()
	return ""


func show_creatures(ids: Variant, chances: Variant) -> void:
	_chosen.clear()
	_chance_texts.clear()
	if chances is Dictionary:
		for id in chances:
			_chance_texts[str(id).to_lower()] = Files.number_text(chances[id])
	if ids is Array:
		for id in ids:
			if id is String and not _chosen.any(func(chosen: String) -> bool: return chosen.nocasecmp_to(id) == 0):
				_chosen.append(id)
	_render()


## The ids to store, or an error when a chosen creature is no longer tamable.
func validated() -> Dictionary:
	for id in _chosen:
		if not _creatures.has(id.to_lower()):
			return {"ok": false, "error": "Creature %s is no longer flagged Tamable." % id}
	var ids: Array = []
	var chance_values := {}
	for id in _chosen:
		var stored: String = _creatures[id.to_lower()].id
		ids.append(stored)
		chance_values[stored] = _chance_texts.get(id.to_lower(), "")
	var chances := EncounterChances.validate(ids, chance_values)
	if not chances.ok:
		return {"ok": false, "error": chances.error}
	return {"ok": true, "error": "", "ids": ids, "chances": chances.chances}


static func store(owner: Dictionary, validation: Dictionary) -> void:
	for field in [FIELD, CHANCES_FIELD]:
		owner.erase(Files.field_key(owner, field))
	if not validation.ids.is_empty():
		owner[FIELD] = validation.ids
	if not validation.chances.is_empty():
		owner[CHANCES_FIELD] = validation.chances


func _render() -> void:
	for child in _list.get_children():
		_list.remove_child(child)
		child.queue_free()
	var taken := {}
	for id in _chosen:
		taken[id.to_lower()] = true
	for index in _chosen.size() + 1:
		_list.add_child(_build_row(index, taken))


func _build_row(index: int, taken: Dictionary) -> HBoxContainer:
	var row := HBoxContainer.new()
	var picker := EntryPicker.create()
	EntryPicker.fill(picker, _creatures, taken, _chosen[index] if index < _chosen.size() else "", PLACEHOLDER)
	picker.item_selected.connect(func(_selected: int) -> void: _replace(index, EntryPicker.value(picker)))
	row.add_child(picker)
	if index < _chosen.size():
		row.add_child(_build_chance_field(_chosen[index]))
		var remove := Button.new()
		remove.text = "Remove"
		remove.pressed.connect(_remove_at.bind(index))
		row.add_child(remove)
	return row


func _build_chance_field(id: String) -> LineEdit:
	var chance := LineEdit.new()
	chance.custom_minimum_size.x = 105
	chance.placeholder_text = "Automatic"
	chance.text = str(_chance_texts.get(id.to_lower(), ""))
	chance.text_changed.connect(func(text: String) -> void:
		_chance_texts[id.to_lower()] = text
		edited.emit()
	)
	return chance


func _replace(index: int, id: String) -> void:
	if index >= _chosen.size():
		if id.is_empty():
			return
		_chosen.append(id)
	elif id.is_empty():
		_chosen.remove_at(index)
	else:
		_chosen[index] = id
	# The field that was just used is rebuilt once its own signal has finished.
	_render.call_deferred()
	edited.emit()


func _remove_at(index: int) -> void:
	_chance_texts.erase(_chosen[index].to_lower())
	_chosen.remove_at(index)
	_render()
	edited.emit()
