@tool
extends VBoxContainer

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const WEAPONS_PATH := "res://assets/data/content/weapons.json"
const EQUIPMENT_PATH := "res://assets/data/content/equipment.json"
const FLOAT_MAX := 3.4028234663852886e38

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
const ATTRIBUTES := {
	"Strength": "Strength", "Agility": "Agility", "Vitality": "Vitality",
	"Wisdom": "Wisdom", "Intuition": "Intuition", "Charisma": "Charisma",
}
const SKILLS := {
	"Alchemy": "Alchemy", "Anatomy": "Anatomy", "AnimalTaming": "Animal taming",
	"Archery": "Archery", "Armslore": "Arms lore", "Awareness": "Awareness",
	"Blacksmithing": "Blacksmithing",
	"Bowcrafting": "Bowcrafting", "Carpentery": "Carpentry", "Fencing": "Fencing",
	"Gathering": "Gathering", "Healing": "Healing", "Heavyweaponship": "Heavy weapons",
	"Jewelcrafting": "Jewelcrafting", "Leatherworking": "Leatherworking", "Lore": "Lore",
	"Lumberjacking": "Woodcutting", "Magery": "Magery", "Mercantilism": "Mercantilism",
	"Military": "Military training", "Mining": "Mining", "Parry": "Parry",
	"Reflex": "Reflexes", "ResistSpells": "Resist spells", "Skinning": "Skinning",
	"Stealth": "Stealth", "Swordmanship": "Swordsmanship", "SpiritSpeaking": "Spirit speaking",
	"Tactics": "Tactics", "Tailoring": "Tailoring", "Wrestling": "Wrestling",
}

var _pool_slot := OptionButton.new()
var _pool_picker := OptionButton.new()
var _pool_add := Button.new()
var _pool_list := VBoxContainer.new()
var _pool_empty := Label.new()
var _slot_candidates: Dictionary = {}
var _candidate_labels: Dictionary = {}
var _pool_names: Dictionary = {}
var _attribute_inputs: Dictionary = {}
var _skill_inputs: Dictionary = {}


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
	var picker_row := HBoxContainer.new()
	_pool_picker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_pool_picker.fit_to_longest_item = false
	picker_row.add_child(_pool_picker)
	_pool_add.text = "Add"
	_pool_add.pressed.connect(_add_picked_item)
	picker_row.add_child(_pool_add)
	add_child(picker_row)
	_pool_empty.text = "No equipment added."
	add_child(_pool_empty)
	_pool_list.add_theme_constant_override("separation", 4)
	add_child(_pool_list)
	_attribute_inputs = _add_stat_section("Attributes", ATTRIBUTES, true)
	_skill_inputs = _add_stat_section("Skills", SKILLS, false)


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
	_fill_stat_inputs(_attribute_inputs, _field(record, "attributeBonuses", {}))
	_fill_stat_inputs(_skill_inputs, _field(record, "skillBonuses", {}))
	_pool_slot.select(0)
	_render_pool()


func serialize() -> Dictionary:
	var pools: Dictionary = {}
	if _pool_names.has("Extra"):
		pools["Extra"] = _pool_names["Extra"].duplicate()
	for slot in SLOTS:
		var selected: Array = _pool_names.get(slot, [])
		if selected.is_empty():
			continue
		var compatible: Dictionary = _slot_candidates.get(slot, {})
		var names: Array[String] = []
		for name in selected:
			if not name is String or not compatible.has(name.to_lower()):
				return {"error": "%s has missing or incompatible equipment." % SLOTS[slot]}
			names.append(compatible[name.to_lower()])
		pools[slot] = names
	if not pools.has("MainHand"):
		return {"error": "Select at least one main hand weapon."}
	var attributes := _parse_stats(_attribute_inputs, ATTRIBUTES)
	if not attributes.error.is_empty():
		return attributes
	var skills := _parse_stats(_skill_inputs, SKILLS)
	if not skills.error.is_empty():
		return skills
	return {"error": "", "pools": pools, "attributes": attributes.values, "skills": skills.values}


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
	var names: Array = _read_pools(record).get("MainHand", [])
	if names.is_empty():
		return false
	for name in names:
		if not name is String or not main_weapons.has(name.to_lower()):
			return false
	return true


func _add_stat_section(title: String, labels: Dictionary, expanded: bool) -> Dictionary:
	var button := Button.new()
	button.text = title
	button.alignment = HORIZONTAL_ALIGNMENT_LEFT
	button.toggle_mode = true
	button.button_pressed = expanded
	add_child(button)
	var grid := GridContainer.new()
	grid.columns = 2
	grid.visible = expanded
	button.toggled.connect(func(open: bool) -> void: grid.visible = open)
	add_child(grid)
	var inputs: Dictionary = {}
	for key in Files.keys_by_label(labels):
		var label := Label.new()
		label.text = labels[key]
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		grid.add_child(label)
		var value := LineEdit.new()
		value.placeholder_text = "0"
		value.custom_minimum_size.x = 90.0
		value.text_changed.connect(func(_text: String) -> void: edited.emit())
		grid.add_child(value)
		inputs[key] = value
	return inputs


func _add_candidate(slot: String, name: Variant, id: String) -> void:
	if name is String and not name.strip_edges().is_empty() and not id.strip_edges().is_empty():
		_slot_candidates[slot][id.to_lower()] = id
		_candidate_labels[id.to_lower()] = name


func _render_pool() -> void:
	_refresh_slot_labels()
	var slot := _active_slot()
	var compatible: Dictionary = _slot_candidates.get(slot, {})
	var selected: Array = _pool_names.get(slot, [])
	var selected_keys: Dictionary = {}
	for name in selected:
		selected_keys[str(name).to_lower()] = true
	_render_picker(compatible, selected_keys)
	_render_selected(slot, compatible, selected)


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


static func _fill_stat_inputs(inputs: Dictionary, stored: Variant) -> void:
	for key in inputs:
		var value: Variant = _field(stored, key) if stored is Dictionary else null
		inputs[key].text = str(value) if value != null else ""


static func _parse_stats(inputs: Dictionary, labels: Dictionary) -> Dictionary:
	var values: Dictionary = {}
	for key in inputs:
		var number: String = inputs[key].text.strip_edges().replace(",", ".")
		if number.is_empty():
			continue
		var value := number.to_float()
		if not number.is_valid_float() or not is_finite(value) or absf(value) > FLOAT_MAX:
			return {"error": "Enter a valid number for %s points." % labels[key]}
		if value != 0.0:
			values[key] = value
	return {"error": "", "values": values}
