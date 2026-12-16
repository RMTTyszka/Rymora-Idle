@tool
extends VBoxContainer

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const NaturalGearFields = preload("res://addons/rymora_content_editor/natural_gear_fields.gd")
const SlotPanel = preload("res://addons/rymora_content_editor/monster_slot_panel.gd")
const WEAPONS_PATH := "res://assets/data/content/weapons.json"
const EQUIPMENT_PATH := "res://assets/data/content/equipment.json"

const SLOTS := {
	"MainHand": "Main hand",
	"Offhand": "Off hand",
	"Head": "Head",
	"Neck": "Neck",
	"Chest": "Chest",
	"Wrist": "Wrist",
	"Hand": "Hands",
	"FingerLeft": "Left finger",
	"FingerRight": "Right finger",
	"Waist": "Waist",
	"Feet": "Feet",
}

# The record field that stores the natural gear of each slot, keyed by slot.
const NATURAL_FIELD := "naturalGear"
const PANEL_COLUMNS := 2
const PANEL_SEPARATION := 10

var _panels: Dictionary = {}
var _slot_candidates: Dictionary = {}
var _candidate_labels: Dictionary = {}
var _legacy_extra: Array = []


func _ready() -> void:
	add_theme_constant_override("separation", PANEL_SEPARATION)
	var all_natural := Button.new()
	all_natural.text = "All natural"
	all_natural.size_flags_horizontal = Control.SIZE_SHRINK_END
	all_natural.pressed.connect(_use_natural_everywhere)
	add_child(all_natural)
	var grid := GridContainer.new()
	grid.columns = PANEL_COLUMNS
	grid.add_theme_constant_override("h_separation", PANEL_SEPARATION)
	grid.add_theme_constant_override("v_separation", PANEL_SEPARATION)
	grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(grid)
	for slot in SLOTS:
		var panel := SlotPanel.new(slot, SLOTS[slot])
		panel.edited.connect(func() -> void: edited.emit())
		_panels[slot] = panel
		grid.add_child(panel)


func reload_equipment() -> String:
	var weapons := Files.read_array(WEAPONS_PATH)
	var equipment := Files.read_array(EQUIPMENT_PATH)
	_slot_candidates.clear()
	_candidate_labels.clear()
	for slot in SLOTS:
		_slot_candidates[slot] = {}
	for entry in weapons.data:
		if not entry is Dictionary:
			continue
		var slot: String = _slot_name(str(_field(entry, "slot", "MainHand")))
		if slot == "MainHand" or slot == "Offhand":
			var name: Variant = _field(entry, "name")
			var id := str(_field(entry, "id", name))
			_add_candidate("Offhand", name, id)
			if slot == "MainHand":
				_add_candidate(slot, name, id)
	_add_equipment_candidates(equipment.data)
	_refresh_panels()
	return weapons.error if not weapons.ok else equipment.error


func _add_equipment_candidates(entries: Array) -> void:
	for entry in entries:
		if not entry is Dictionary:
			continue
		var raw_slot := str(_field(entry, "slot", ""))
		var name: Variant = _field(entry, "name")
		var id := str(_field(entry, "id", name))
		if raw_slot.to_lower() in ["finger", "fingerleft", "fingerright"]:
			_add_candidate("FingerLeft", name, id)
			_add_candidate("FingerRight", name, id)
			continue
		var slot: String = _slot_name(raw_slot)
		if not slot.is_empty() and slot != "MainHand":
			_add_candidate(slot, name, id)


func display(record: Dictionary) -> void:
	var pools := _read_pools(record)
	var natural := _read_natural(record)
	_legacy_extra = pools.get("Extra", []).duplicate()
	for slot in SLOTS:
		_panels[slot].display(pools.get(slot, []), natural.get(slot), _slot_candidates.get(slot, {}), _candidate_labels)


func serialize() -> Dictionary:
	var pools: Dictionary = {}
	if not _legacy_extra.is_empty():
		pools["Extra"] = _legacy_extra.duplicate()
	var natural: Dictionary = {}
	for slot in SLOTS:
		var panel = _panels[slot]
		if panel.uses_natural():
			var natural_gear: Dictionary = panel.serialize_natural()
			if not natural_gear.error.is_empty():
				return natural_gear
			natural[slot] = natural_gear.value
		elif not panel.selected_items().is_empty():
			var stored: Dictionary = panel.serialize_pool()
			if not stored.error.is_empty():
				return stored
			pools[slot] = stored.names
	if not pools.has("MainHand") and not natural.has("MainHand"):
		return {"error": "Select at least one main hand weapon or a natural weapon."}
	return {"error": "", "pools": pools, "natural": natural}


static func main_hand_weapons(weapons: Array) -> Dictionary:
	var names: Dictionary = {}
	for weapon in weapons:
		if not weapon is Dictionary or _slot_name(str(_field(weapon, "slot", "MainHand"))) != "MainHand":
			continue
		var id: Variant = _field(weapon, "id", _field(weapon, "name"))
		if id is String and not id.strip_edges().is_empty():
			names[id.to_lower()] = true
	return names


static func has_main_hand(record: Dictionary, main_weapons: Dictionary) -> bool:
	if _read_natural(record).has("MainHand"):
		return true
	var names: Array = _read_pools(record).get("MainHand", [])
	if names.is_empty():
		return false
	for name in names:
		if not name is String or not main_weapons.has(name.to_lower()):
			return false
	return true


## The main-hand weapons a monster can use, keyed by lowercase id, and the name shown for each id.
func main_hand_candidates() -> Dictionary:
	return _slot_candidates.get("MainHand", {})


func candidate_labels() -> Dictionary:
	return _candidate_labels


func _add_candidate(slot: String, name: Variant, id: String) -> void:
	if name is String and not name.strip_edges().is_empty() and not id.strip_edges().is_empty():
		_slot_candidates[slot][id.to_lower()] = id
		_candidate_labels[id.to_lower()] = name


func _refresh_panels() -> void:
	for slot in SLOTS:
		_panels[slot].refresh(_slot_candidates.get(slot, {}), _candidate_labels)


func _use_natural_everywhere() -> void:
	for panel in _panels.values():
		panel.use_natural()


## The natural gear a record stores, keyed by slot name.
static func _read_natural(record: Dictionary) -> Dictionary:
	var natural: Dictionary = {}
	var stored: Variant = _field(record, NATURAL_FIELD, {})
	if stored is Dictionary:
		for key in stored:
			var slot := _slot_name(str(key))
			if not slot.is_empty() and NaturalGearFields.has_value(stored[key]):
				natural[slot] = stored[key]
	return natural


static func _read_pools(record: Dictionary) -> Dictionary:
	var pools: Dictionary = {}
	var stored: Variant = _field(record, "equipmentPools", {})
	if stored is Dictionary:
		for key in stored:
			var slot: String = "Extra" if str(key).nocasecmp_to("Extra") == 0 else _slot_name(str(key))
			if not slot.is_empty():
				pools[slot] = stored[key].duplicate() if stored[key] is Array else []
	if not pools.has("MainHand"):
		var legacy: Variant = _field(record, "mainHandWeapon")
		if legacy is String and not legacy.strip_edges().is_empty():
			pools["MainHand"] = [legacy]
	return pools


static func _slot_name(value: String) -> String:
	for slot in SLOTS:
		if slot.nocasecmp_to(value) == 0:
			return slot
	return ""


static func _field(record: Dictionary, name: String, fallback: Variant = null) -> Variant:
	if record.has(name):
		return record[name]
	for key in record:
		if str(key).nocasecmp_to(name) == 0:
			return record[key]
	return fallback
