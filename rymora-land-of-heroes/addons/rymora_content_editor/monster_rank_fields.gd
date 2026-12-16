@tool
extends VBoxContainer

## The rank of a monster (Normal, Superior or Elite) and, for the higher ranks, what makes up for the damage it loses by being one monster.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")

const RANK_FIELD := "rank"
const ABILITIES_FIELD := "rankAbilities"
const NORMAL := "Normal"
const EXTRA_WEAPONS := "ExtraWeapons"

## The slots each rank takes up in an encounter.
const SLOTS := {"Normal": 1, "Superior": 2, "Elite": 3}
const ENCOUNTER_SLOTS := 3

## The ability names the content stores, and how the editor shows them.
const ABILITIES := {"Area": "Area attack", "Fast": "Fast", EXTRA_WEAPONS: "More weapons"}

var _rank := OptionButton.new()
var _abilities := HFlowContainer.new()
var _boxes: Dictionary = {}


func _init() -> void:
	add_theme_constant_override("separation", 6)
	var title := Label.new()
	title.text = "Type"
	add_child(title)
	for rank in SLOTS:
		_rank.add_item(rank)
		_rank.set_item_metadata(_rank.item_count - 1, rank)
	_rank.item_selected.connect(func(_index: int) -> void: _changed())
	add_child(_rank)
	_abilities.add_theme_constant_override("h_separation", 12)
	add_child(_abilities)
	for ability in ABILITIES:
		var box := CheckBox.new()
		box.text = ABILITIES[ability]
		box.toggled.connect(func(_pressed: bool) -> void: _changed())
		_abilities.add_child(box)
		_boxes[ability] = box
	_show_abilities()


## The slots a stored creature takes up in an encounter.
static func slots_of(record: Dictionary) -> int:
	return SLOTS.get(_stored_rank(record), 1)


func display(record: Dictionary) -> void:
	var rank := _stored_rank(record)
	_rank.select(SLOTS.keys().find(rank))
	var stored: Variant = Files.field(record, ABILITIES_FIELD)
	for ability in _boxes:
		_boxes[ability].set_pressed_no_signal(stored is Array and stored.has(ability))
	_show_abilities()


func apply_to(record: Dictionary) -> void:
	var rank := _selected_rank()
	_erase(record, RANK_FIELD)
	_erase(record, ABILITIES_FIELD)
	if rank == NORMAL:
		return
	record[RANK_FIELD] = rank
	var abilities: Array = ABILITIES.keys().filter(func(ability: String) -> bool: return _boxes[ability].button_pressed)
	if not abilities.is_empty():
		record[ABILITIES_FIELD] = abilities


## How many extra weapons the monster has: one for each slot beyond the first, when it was marked with more weapons.
func extra_weapon_count() -> int:
	if _selected_rank() == NORMAL or not _boxes[EXTRA_WEAPONS].button_pressed:
		return 0
	return SLOTS[_selected_rank()] - 1


func _changed() -> void:
	_show_abilities()
	edited.emit()


func _show_abilities() -> void:
	_abilities.visible = _selected_rank() != NORMAL


func _selected_rank() -> String:
	return str(_rank.get_item_metadata(_rank.selected)) if _rank.selected >= 0 else NORMAL


static func _stored_rank(record: Dictionary) -> String:
	var rank := str(Files.field(record, RANK_FIELD))
	for known in SLOTS:
		if known.nocasecmp_to(rank) == 0:
			return known
	return NORMAL


static func _erase(record: Dictionary, key: String) -> void:
	record.erase(Files.field_key(record, key))
