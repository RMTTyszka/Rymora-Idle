@tool
extends VBoxContainer

## Collapsible list of flat stat points (negative amounts allowed) stored as {"Stat": amount}.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const FLOAT_MAX := 3.4028234663852886e38
const ATTRIBUTES := {
	"Strength": "Strength", "Agility": "Agility", "Vitality": "Vitality",
	"Wisdom": "Wisdom", "Intuition": "Intuition", "Charisma": "Charisma",
}
const SKILLS := {
	"Alchemy": "Alchemy", "Anatomy": "Anatomy", "AnimalTaming": "Animal taming",
	"Archery": "Archery", "Armslore": "Arms lore", "Awareness": "Awareness",
	"Blacksmithing": "Blacksmithing", "Carpentery": "Carpentry", "Fencing": "Fencing",
	"Fishing": "Fishing", "Gathering": "Gathering", "Healing": "Healing", "Heavyweaponship": "Heavy weapons",
	"Jewelcrafting": "Jewelcrafting", "Leatherworking": "Leatherworking", "Lore": "Lore",
	"Lumberjacking": "Woodcutting", "Magery": "Magery", "Mercantilism": "Mercantilism",
	"Military": "Military training", "Mining": "Mining", "Parry": "Parry",
	"Prospecting": "Prospecting", "Reflex": "Reflexes", "ResistSpells": "Resist spells", "Skinning": "Skinning",
	"Stealth": "Stealth", "Swordmanship": "Swordsmanship", "SpiritSpeaking": "Spirit speaking",
	"Tactics": "Tactics", "Tailoring": "Tailoring", "Tinkering": "Tinkering", "Vigor": "Vigor", "Wrestling": "Wrestling",
	"Persuasion": "Persuasion",
}
const PROPERTIES := {
	"Critical": "Critical", "Resiliense": "Resilience", "Hit": "Hit", "SpecialHit": "Special hit",
	"Evasion": "Evasion", "PowerDefense": "Power defense", "SpiritPoints": "Spirit points", "Life": "Life",
	"ValiantPoints": "Valiant points", "Protection": "Protection", "Fortitude": "Fortitude", "AttackDamage": "Attack damage",
	"SpecialPower": "Special power", "AttackSpeed": "Attack speed points", "CastingSpeed": "Casting speed points",
	"CriticalDamage": "Critical damage", "ArmorPenetration": "Armor penetration", "Reaction": "Reaction", "Counter": "Counterattack", "Threat": "Threat",
	"LifeRegen": "Life regen points", "SpiritPointsRegen": "Spirit points regen points"
}
## Properties that have no function in the game yet; effects, races and creatures cannot give them.
const UNSUPPORTED_PROPERTIES := ["Life", "SpiritPoints", "ValiantPoints", "Reaction"]

var _labels: Dictionary
var _min_value: float
var _inputs: Dictionary = {}


func _init(title: String, labels: Dictionary, expanded: bool, min_value := -FLOAT_MAX) -> void:
	_labels = labels
	_min_value = min_value
	add_theme_constant_override("separation", 8)
	var header := Button.new()
	header.text = title
	header.alignment = HORIZONTAL_ALIGNMENT_LEFT
	header.toggle_mode = true
	header.button_pressed = expanded
	add_child(header)
	var grid := GridContainer.new()
	grid.columns = 2
	grid.visible = expanded
	header.toggled.connect(func(open: bool) -> void: grid.visible = open)
	add_child(grid)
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
		_inputs[key] = value


func display(stored: Variant) -> void:
	for key in _inputs:
		var value: Variant = _field(stored, key) if stored is Dictionary else null
		_inputs[key].text = str(value) if value != null else ""


## Returns {"error": "", "values": {"Stat": amount}} without zero amounts, or {"error": message}.
func serialize() -> Dictionary:
	var values: Dictionary = {}
	for key in _inputs:
		var number: String = _inputs[key].text.strip_edges().replace(",", ".")
		if number.is_empty():
			continue
		var value := number.to_float()
		if not number.is_valid_float() or not is_finite(value) or absf(value) > FLOAT_MAX:
			return {"error": "Enter a valid number for %s points." % _labels[key]}
		if value < _min_value:
			return {"error": "%s penalty cannot exceed %d." % [_labels[key], int(-_min_value)]}
		if value != 0.0:
			values[key] = value
	return {"error": "", "values": values}


## The properties an effect, a race or a creature can give.
static func bonus_properties() -> Dictionary:
	var result := {}
	for key in PROPERTIES:
		if key not in UNSUPPORTED_PROPERTIES:
			result[key] = PROPERTIES[key]
	return result


static func _field(record: Dictionary, name: String) -> Variant:
	if record.has(name):
		return record[name]
	for key in record:
		if str(key).nocasecmp_to(name) == 0:
			return record[key]
	return null
