@tool
extends VBoxContainer

## The encounters a region, a place or a terrain owns, each with the chance it has to be picked.

signal changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EncounterChances = preload("res://addons/rymora_content_editor/encounter_chances.gd")
const MonsterCatalog = preload("res://addons/rymora_content_editor/encounter_monster_catalog.gd")
const EncounterCard = preload("res://addons/rymora_content_editor/encounter_card.gd")

var _add := Button.new()
var _cards := VBoxContainer.new()
var _empty := Label.new()
var _catalog := MonsterCatalog.new()
var _list: Array[Node] = []


func _ready() -> void:
	add_theme_constant_override("separation", 6)
	_empty.text = "No encounters added."
	add_child(_empty)
	_cards.add_theme_constant_override("separation", 8)
	add_child(_cards)
	_add.text = "Add encounter"
	_add.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	_add.pressed.connect(func() -> void:
		_add_card({}, "", true)
		changed.emit()
	)
	add_child(_add)
	reload_catalog()


## Reads the monster catalog again. Returns an error text, empty on success.
func reload_catalog() -> String:
	var error := _catalog.reload()
	for card in _list:
		card.reload_monsters()
	return error


## Shows the encounters and chances a record has now; null values start a record without any.
func show_encounters(encounters: Variant, chances: Variant) -> void:
	for card in _list:
		_cards.remove_child(card)
		card.queue_free()
	_list.clear()
	for encounter in encounters if encounters is Array else []:
		if encounter is Dictionary:
			var id := str(Files.field(encounter, "id"))
			var chance: Variant = chances.get(id, "") if chances is Dictionary else ""
			_add_card(encounter, str(chance), false)
	_refresh_empty()


func has_encounters() -> bool:
	return not _list.is_empty()


## The encounters and their chances ready to save: {ok, error, encounters, chances}.
func validated() -> Dictionary:
	var encounters: Array = []
	var ids: Array = []
	var chance_values := {}
	for card in _list:
		var result: Dictionary = card.validated()
		if not result.ok:
			return result
		encounters.append(result.encounter)
		ids.append(card.encounter_id)
		chance_values[card.encounter_id] = card.chance_text()
	var chances := EncounterChances.validate(ids, chance_values)
	if not chances.ok:
		return chances
	return {"ok": true, "encounters": encounters, "chances": chances.chances}


## Writes the validated encounters into a record, leaving out whatever is empty.
static func store(record: Dictionary, validation: Dictionary) -> void:
	record.erase(Files.field_key(record, "encounterIds"))
	_store_or_erase(record, "encounters", validation.encounters)
	_store_or_erase(record, "encounterChances", validation.chances)


static func _store_or_erase(record: Dictionary, key: String, value: Variant) -> void:
	var stored_key := Files.field_key(record, key)
	if value.is_empty():
		record.erase(stored_key)
	else:
		record[stored_key] = value


func _add_card(source: Dictionary, chance: String, expanded: bool) -> void:
	var card := EncounterCard.new(_catalog, source, chance, expanded)
	card.changed.connect(func() -> void: changed.emit())
	card.removed.connect(func() -> void:
		_list.erase(card)
		_cards.remove_child(card)
		card.queue_free()
		_refresh_empty()
		changed.emit()
	)
	_list.append(card)
	_cards.add_child(card)
	_refresh_empty()


func _refresh_empty() -> void:
	_empty.visible = _list.is_empty()
