@tool
extends VBoxContainer

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const WEAPONS_PATH := "res://assets/data/content/weapons.json"
const EQUIPMENT_PATH := "res://assets/data/content/equipment.json"
const FLOAT_MAX := 3.4028234663852886e38

const SLOTS := {
	"MainHand": "Mão principal",
	"Offhand": "Mão secundária",
	"Head": "Cabeça",
	"Neck": "Pescoço",
	"Chest": "Peito",
	"Wrist": "Pulso",
	"Hand": "Mãos",
	"FingerLeft": "Dedo esquerdo",
	"FingerRight": "Dedo direito",
	"Waist": "Cintura",
	"Feet": "Pés",
}
const ATTRIBUTES := {
	"Strength": "Força", "Agility": "Agilidade", "Vitality": "Vitalidade",
	"Wisdom": "Sabedoria", "Intuition": "Intuição", "Charisma": "Carisma",
}
const SKILLS := {
	"Alchemy": "Alquimia", "Anatomy": "Anatomia", "AnimalTaming": "Domar animais",
	"Archery": "Arquearia", "Armorcrafting": "Fabricação de armaduras",
	"Armslore": "Conhecimento de armas", "Awareness": "Percepção",
	"Bowcrafting": "Fabricação de arcos", "Carpentery": "Carpintaria", "Fencing": "Esgrima",
	"Gathering": "Coleta", "Healing": "Cura", "Heavyweaponship": "Armas pesadas",
	"Jewelcrafting": "Joalheria", "Leatherworking": "Trabalho em couro", "Lore": "Conhecimento",
	"Lumberjacking": "Corte de madeira", "Magery": "Magia", "Mercantilism": "Mercantilismo",
	"Military": "Treinamento militar", "Mining": "Mineração", "Parry": "Aparar golpes",
	"Reflex": "Reflexos", "ResistSpells": "Resistência a feitiços", "Skinning": "Esfolamento",
	"Stealth": "Furtividade", "Swordmanship": "Espadas", "SpiritSpeaking": "Comunicação com espíritos",
	"Tactics": "Tática", "Tailoring": "Alfaiataria", "Wrestling": "Luta desarmada",
}

var _pool_slot := OptionButton.new()
var _pool_choices := VBoxContainer.new()
var _slot_candidates: Dictionary = {}
var _candidate_labels: Dictionary = {}
var _pool_names: Dictionary = {}
var _attribute_inputs: Dictionary = {}
var _skill_inputs: Dictionary = {}


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	var equipment_title := Label.new()
	equipment_title.text = "Equipamento por slot"
	add_child(equipment_title)
	var help := Label.new()
	help.text = "Marque os itens possíveis de cada slot. O jogo sorteia um por slot preenchido."
	help.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(help)
	for slot in Files.keys_by_label(SLOTS):
		_pool_slot.add_item(SLOTS[slot])
		_pool_slot.set_item_metadata(_pool_slot.item_count - 1, slot)
	_pool_slot.item_selected.connect(func(_index: int) -> void: _render_pool())
	add_child(_pool_slot)
	add_child(_pool_choices)
	var bonus_help := Label.new()
	bonus_help.text = "Os pontos do template são somados aos pontos gerados. Campo vazio vale zero."
	bonus_help.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(bonus_help)
	_attribute_inputs = _add_stat_section("Atributos", ATTRIBUTES, true)
	_skill_inputs = _add_stat_section("Perícias", SKILLS, false)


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
				return {"error": "%s contém um equipamento ausente ou incompatível." % SLOTS[slot]}
			names.append(compatible[name.to_lower()])
		pools[slot] = names
	if not pools.has("MainHand"):
		return {"error": "Selecione pelo menos uma arma para a mão principal."}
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
	for index in _pool_slot.item_count:
		var listed_slot: String = _pool_slot.get_item_metadata(index)
		var count: int = _pool_names.get(listed_slot, []).size()
		var label: String = SLOTS[listed_slot]
		_pool_slot.set_item_text(index, "%s (%d)" % [label, count] if count > 0 else label)
	for child in _pool_choices.get_children():
		_pool_choices.remove_child(child)
		child.queue_free()
	var slot: String = _pool_slot.get_item_metadata(_pool_slot.selected)
	var compatible: Dictionary = _slot_candidates.get(slot, {})
	var selected: Array = _pool_names.get(slot, [])
	var visible_names: Dictionary = compatible.duplicate()
	var selected_keys: Dictionary = {}
	for name in selected:
		var key: String = str(name).to_lower()
		selected_keys[key] = true
		if not visible_names.has(key):
			visible_names[key] = str(name)
	var names := visible_names.values()
	names.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(str(_candidate_labels.get(a.to_lower(), a)), str(_candidate_labels.get(b.to_lower(), b))))
	if names.is_empty():
		var empty_label := Label.new()
		empty_label.text = "Nenhum equipamento cadastrado para este slot."
		_pool_choices.add_child(empty_label)
	for name: String in names:
		var check := CheckBox.new()
		var key := name.to_lower()
		check.text = str(_candidate_labels.get(key, name)) if compatible.has(key) else "%s (ausente ou incompatível)" % name
		check.set_meta("item", name)
		check.set_pressed_no_signal(selected_keys.has(key))
		check.toggled.connect(_toggle_pool_item.bind(slot, name))
		_pool_choices.add_child(check)


func _toggle_pool_item(checked: bool, slot: String, name: String) -> void:
	var selected: Array = _pool_names.get(slot, [])
	selected = selected.filter(func(item: Variant) -> bool: return str(item).nocasecmp_to(name) != 0)
	if checked:
		selected.append(name)
	_pool_names[slot] = selected
	var label: String = SLOTS[slot]
	_pool_slot.set_item_text(_pool_slot.selected, "%s (%d)" % [label, selected.size()] if not selected.is_empty() else label)
	edited.emit()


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
			return {"error": "Informe um número válido para os pontos de %s." % labels[key]}
		if value != 0.0:
			values[key] = value
	return {"error": "", "values": values}
