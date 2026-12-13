@tool
extends VBoxContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const StatBonusFields = preload("res://addons/rymora_content_editor/stat_bonus_fields.gd")
const NaturalGearFields = preload("res://addons/rymora_content_editor/natural_gear_fields.gd")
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

# The slots a creature can fill with a natural weapon or armor instead of items, and the record field that stores it.
const NATURAL_FIELDS := {"MainHand": "naturalWeapon", "Chest": "naturalArmor"}
const SOURCE_EQUIPMENT := 0
const SOURCE_NATURAL := 1

var _pool_slot := OptionButton.new()
var _source_row := HBoxContainer.new()
var _source := OptionButton.new()
var _picker_row := HBoxContainer.new()
var _natural_fields: Dictionary = {}
var _natural_slots: Dictionary = {}
var _pool_picker := SearchablePicker.option()
var _pool_add := Button.new()
var _pool_list := VBoxContainer.new()
var _pool_empty := Label.new()
var _slot_candidates: Dictionary = {}
var _candidate_labels: Dictionary = {}
var _pool_names: Dictionary = {}
var _attributes := StatBonusFields.new("Attributes", StatBonusFields.ATTRIBUTES, true)
var _skills := StatBonusFields.new("Skills", StatBonusFields.SKILLS, false)


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	var equipment_title := Label.new()
	equipment_title.text = "Equipment by slot"
	add_child(equipment_title)
	for slot in Files.keys_by_label(SLOTS):
		_pool_slot.add_item(SLOTS[slot])
		_pool_slot.set_item_metadata(_pool_slot.item_count - 1, slot)
	_pool_slot.item_selected.connect(func(_index: int) -> void: _render_pool())
	add_child(_pool_slot)
	_build_source_row()
	_pool_picker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_pool_picker.fit_to_longest_item = false
	_picker_row.add_child(_pool_picker)
	_pool_add.text = "Add"
	_pool_add.pressed.connect(_add_picked_item)
	_picker_row.add_child(_pool_add)
	add_child(_picker_row)
	_pool_empty.text = "No equipment added."
	add_child(_pool_empty)
	_pool_list.add_theme_constant_override("separation", 4)
	add_child(_pool_list)
	_build_natural_fields()
	for section in [_attributes, _skills]:
		section.edited.connect(func() -> void: edited.emit())
		add_child(section)


func _build_source_row() -> void:
	var label := Label.new()
	label.text = "Source"
	_source_row.add_theme_constant_override("separation", 8)
	_source_row.add_child(label)
	_source.add_item("Equipment")
	_source.add_item("Natural")
	_source.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_source.item_selected.connect(_on_source_selected)
	_source_row.add_child(_source)
	add_child(_source_row)


func _build_natural_fields() -> void:
	for slot in NATURAL_FIELDS:
		var kind := NaturalGearFields.KIND_WEAPON if slot == "MainHand" else NaturalGearFields.KIND_ARMOR
		var fields := NaturalGearFields.new(kind)
		fields.edited.connect(func() -> void: edited.emit())
		_natural_fields[slot] = fields
		add_child(fields)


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
	_render_pool()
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
	_pool_names = _read_pools(record)
	_natural_slots.clear()
	for slot in NATURAL_FIELDS:
		var stored: Variant = _field(record, NATURAL_FIELDS[slot])
		_natural_fields[slot].display(stored)
		_natural_slots[slot] = _natural_fields[slot].has_value(stored)
	_attributes.display(_field(record, "attributeBonuses", {}))
	_skills.display(_field(record, "skillBonuses", {}))
	_pool_slot.select(0)
	_render_pool()


func serialize() -> Dictionary:
	var pools: Dictionary = {}
	if _pool_names.has("Extra"):
		pools["Extra"] = _pool_names["Extra"].duplicate()
	var natural: Dictionary = {}
	for slot in NATURAL_FIELDS:
		if not _is_natural(slot):
			continue
		var stored: Dictionary = _natural_fields[slot].serialize()
		if not stored.error.is_empty():
			return stored
		natural[NATURAL_FIELDS[slot]] = stored.value
	for slot in SLOTS:
		var selected: Array = _pool_names.get(slot, [])
		if selected.is_empty() or _is_natural(slot):
			continue
		var compatible: Dictionary = _slot_candidates.get(slot, {})
		var names: Array[String] = []
		for name in selected:
			if not name is String or not compatible.has(name.to_lower()):
				return {"error": "%s has missing or incompatible equipment." % SLOTS[slot]}
			names.append(compatible[name.to_lower()])
		pools[slot] = names
	if not pools.has("MainHand") and not natural.has("naturalWeapon"):
		return {"error": "Select at least one main hand weapon or a natural weapon."}
	var attributes := _attributes.serialize()
	if not attributes.error.is_empty():
		return attributes
	var skills := _skills.serialize()
	if not skills.error.is_empty():
		return skills
	return {"error": "", "pools": pools, "natural": natural, "attributes": attributes.values, "skills": skills.values}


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
	var natural: Variant = _field(record, NATURAL_FIELDS["MainHand"])
	if natural is Dictionary and not natural.is_empty():
		return true
	var names: Array = _read_pools(record).get("MainHand", [])
	if names.is_empty():
		return false
	for name in names:
		if not name is String or not main_weapons.has(name.to_lower()):
			return false
	return true


func _add_candidate(slot: String, name: Variant, id: String) -> void:
	if name is String and not name.strip_edges().is_empty() and not id.strip_edges().is_empty():
		_slot_candidates[slot][id.to_lower()] = id
		_candidate_labels[id.to_lower()] = name


func _render_pool() -> void:
	_refresh_slot_labels()
	var slot := _active_slot()
	_render_source(slot)
	if _is_natural(slot):
		return
	var compatible: Dictionary = _slot_candidates.get(slot, {})
	var selected: Array = _pool_names.get(slot, [])
	var selected_keys: Dictionary = {}
	for name in selected:
		selected_keys[str(name).to_lower()] = true
	_render_picker(compatible, selected_keys)
	_render_selected(slot, compatible, selected)


func _render_source(slot: String) -> void:
	var can_be_natural := NATURAL_FIELDS.has(slot)
	var natural := _is_natural(slot)
	_source_row.visible = can_be_natural
	_source.select(SOURCE_NATURAL if natural else SOURCE_EQUIPMENT)
	for field_slot in _natural_fields:
		_natural_fields[field_slot].visible = natural and field_slot == slot
	_picker_row.visible = not natural
	_pool_list.visible = not natural
	if natural:
		_pool_empty.visible = false


func _on_source_selected(index: int) -> void:
	_natural_slots[_active_slot()] = index == SOURCE_NATURAL
	_render_pool()
	edited.emit()


func _is_natural(slot: String) -> bool:
	return NATURAL_FIELDS.has(slot) and _natural_slots.get(slot, false)


func _render_picker(compatible: Dictionary, selected_keys: Dictionary) -> void:
	_pool_picker.clear()
	var available: Array = compatible.keys().filter(func(key: String) -> bool: return not selected_keys.has(key))
	available.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_item_label(a), _item_label(b)))
	for key: String in available:
		_pool_picker.add_item(_item_label(key))
		_pool_picker.set_item_metadata(_pool_picker.item_count - 1, compatible[key])
	if available.is_empty():
		_pool_picker.add_item("No equipment for this slot." if compatible.is_empty() else "All equipment added.")
		_pool_picker.set_item_disabled(0, true)
	_pool_picker.disabled = available.is_empty()
	_pool_add.disabled = available.is_empty()


func _render_selected(slot: String, compatible: Dictionary, selected: Array) -> void:
	for child in _pool_list.get_children():
		_pool_list.remove_child(child)
		child.queue_free()
	var names: Array = selected.map(func(name: Variant) -> String: return str(name))
	names.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_item_label(a), _item_label(b)))
	for name: String in names:
		var row := HBoxContainer.new()
		row.set_meta("item", name)
		var label := Label.new()
		label.text = _item_label(name) if compatible.has(name.to_lower()) else "%s (missing or incompatible)" % name
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(label)
		var remove := Button.new()
		remove.text = "Remove"
		remove.pressed.connect(_remove_pool_item.bind(slot, name))
		row.add_child(remove)
		_pool_list.add_child(row)
	_pool_empty.visible = names.is_empty()


func _add_picked_item() -> void:
	if _pool_picker.disabled or _pool_picker.selected < 0:
		return
	var slot := _active_slot()
	var selected: Array = _pool_names.get(slot, []).duplicate()
	selected.append(_pool_picker.get_item_metadata(_pool_picker.selected))
	_pool_names[slot] = selected
	_render_pool()
	edited.emit()


func _remove_pool_item(slot: String, name: String) -> void:
	var selected: Array = _pool_names.get(slot, [])
	_pool_names[slot] = selected.filter(func(item: Variant) -> bool: return str(item).nocasecmp_to(name) != 0)
	_render_pool()
	edited.emit()


func _refresh_slot_labels() -> void:
	for index in _pool_slot.item_count:
		var slot: String = _pool_slot.get_item_metadata(index)
		var count: int = _pool_names.get(slot, []).size()
		if _is_natural(slot):
			_pool_slot.set_item_text(index, "%s (natural)" % SLOTS[slot])
		else:
			_pool_slot.set_item_text(index, "%s (%d)" % [SLOTS[slot], count] if count > 0 else SLOTS[slot])


func _active_slot() -> String:
	return _pool_slot.get_item_metadata(_pool_slot.selected)


func _item_label(name: String) -> String:
	return str(_candidate_labels.get(name.to_lower(), name))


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
