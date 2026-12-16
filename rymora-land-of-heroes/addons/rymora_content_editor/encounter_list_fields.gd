@tool
extends VBoxContainer

## The encounters a region, a place or a terrain owns, each with the chance it has to be picked.

signal changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EncounterChances = preload("res://addons/rymora_content_editor/encounter_chances.gd")
const MonsterCatalog = preload("res://addons/rymora_content_editor/encounter_monster_catalog.gd")
const EncounterCard = preload("res://addons/rymora_content_editor/encounter_card.gd")

var _cards := TabContainer.new()
var _catalog := MonsterCatalog.new()
var _list: Array[Node] = []


func _ready() -> void:
	add_theme_constant_override("separation", 6)
	_cards.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(_cards)
	_ensure_blank_card()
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
			_add_card(encounter, str(chance))
	_ensure_blank_card()


func has_encounters() -> bool:
	return _list.any(func(card: Node) -> bool: return not card.is_blank())


## The encounters and their chances ready to save: {ok, error, encounters, chances}.
func validated() -> Dictionary:
	var encounters: Array = []
	var ids: Array = []
	var chance_values := {}
	for card in _list:
		if card.is_blank():
			continue
		var result: Dictionary = card.validated()
		if not result.ok:
			_cards.current_tab = _list.find(card)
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


func _add_card(source: Dictionary, chance: String) -> void:
	var card := EncounterCard.new(_catalog, source, chance)
	card.changed.connect(_on_card_changed)
	card.removed.connect(func() -> void:
		_list.erase(card)
		_cards.remove_child(card)
		card.queue_free()
		_on_card_changed()
	)
	_list.append(card)
	_cards.add_child(card)


## Keeps one empty encounter at the end of the list, ready to be used.
func _ensure_blank_card() -> void:
	if _list.is_empty() or not _list.back().is_blank():
		_add_card({}, "")
	_refresh_tabs()


func _refresh_tabs() -> void:
	for index in _list.size():
		_list[index].refresh_remove()
		_cards.set_tab_title(index, _list[index].title())


func _on_card_changed() -> void:
	_ensure_blank_card()
	changed.emit()
