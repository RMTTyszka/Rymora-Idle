@tool
extends VBoxContainer

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CoinField = preload("res://addons/rymora_content_editor/coin_field.gd")
const CONFIG_PATH := "res://assets/data/game_config.json"
const VALIDATOR_PATH := "res://src/Godot/Content/BalanceConfigValidator.cs"

const SECTIONS := {
	"Encounters": ["encounterProbability", "encounterInterval", "encounterRampPerSecond", "encounterRampMaxBonus", "encounterPolicy", "encounterTuning", "placeLevels"],
	"Life and recovery": ["life", "spiritPoints", "recovery"],
	"Combat": ["combat", "powerDelay", "combatStrategy", "corpseDecayTime", "groundLootLifetimeSeconds"],
	"Gathering": ["collection", "animals"],
	"Crafting": ["crafting", "smelting", "tanning", "sawing", "bandageCrafting", "alchemy", "standardEquipmentOre"],
	"Equipment": ["itemLevelBonuses", "attackSpeed", "castingSpeed", "monsterMagicLevels"],
	"Economy": ["currency", "selling", "carrying"],
	"Progression": ["progression", "creatureLevel", "monsterProgression", "skillTests", "training", "gossip", "bestiary", "characterCreation", "startingKnowledge"],
	"Housing": ["houses"],
	"Travel": ["travel", "cautious"],
	"Saving": ["save"],
}
const LABELS := {
	"encounterProbability": "Base encounter chance",
	"encounterInterval": "Exploration cycle",
	"encounterRampPerSecond": "Encounter chance gained per second",
	"encounterRampMaxBonus": "Maximum encounter chance bonus",
	"encounterTuning.oneCreatureChance": "Chance to draw one creature",
	"encounterTuning.twoCreaturesChance": "Chance to draw two creatures",
	"encounterTuning.secondaryPoolChance": "Chance to use the secondary encounter pool",
	"encounterTuning.gatheringChanceMultiplier": "Gathering encounter chance multiplier",
	"encounterTuning.cautiousChanceMultiplier": "Cautious encounter chance multiplier",
	"placeLevels.victoriesBeforeBoss.#": "Weight of %d victories before a place boss",
	"gossip.testSeconds": "Gossip: test time",
	"houses.testSeconds": "House construction: test time",
	"houses.workstationTotal": "House workstation: total for each part",
	"houses.gardenGrowthSeconds": "Garden: time for a seed to ripen",
	"houses.gardenYield": "Garden: herbs a ripe plot holds",
	"houses.stableUnitsPerHour": "Stable: materials an animal makes per hour",
	"houses.stableStock": "Stable: most materials an animal keeps ready",
	"houses.unitWorth.plank": "House: progress per plank",
	"houses.unitWorth.ingot": "House: progress per ingot",
	"houses.unitWorth.herb": "House: progress per herb",
	"animals.tamingActionTime": "Animal taming: cycle time",
	"animals.trainingActionTime": "Animal training: cycle time",
	"animals.maxLevel": "Highest animal level",
	"animals.progressPerLevel": "Animal training: progress per level",
	"animals.femaleChancePercent": "Tamed creature: female chance",
	"creatureLevel.skillCount": "Creature level: highest skills averaged",
	"creatureLevel.attributeCount": "Creature level: highest attributes averaged",
	"creatureLevel.divisor": "Creature level: divisor",
	"corpseDecayTime": "Corpse decay time (reserved)",
	"combat.channelingProgressLossPercent": "Channeling progress lost per hit",
	"powerDelay.baseSeconds": "Power delay: seconds without reduction",
	"powerDelay.minimumSeconds": "Power delay: minimum seconds",
	"powerDelay.noReductionTotal": "Power delay: test total with no reduction",
	"powerDelay.fullReductionTotal": "Power delay: test total for the minimum",
	"spiritPoints.defaultPowerCost": "Default cost for powers without a cost set",
	"itemLevelBonuses.weaponHitPerLevel": "Weapon: Hit per level",
	"itemLevelBonuses.weaponAttackDamagePerLevel": "Weapon: Attack damage per level",
	"itemLevelBonuses.weaponExtraAttackDamagePerLevel": "Weapon: extra Attack damage per level",
	"itemLevelBonuses.weaponAttackSpeedPerLevel": "Weapon: Attack speed points per level",
	"itemLevelBonuses.chestEvasionPerLevel": "Chest: Evasion per level",
	"itemLevelBonuses.catalystSpecialHitPerLevel": "Catalyst: Special hit per level",
	"itemLevelBonuses.handSpecialHitPerLevel": "Hands: Special hit per level",
	"itemLevelBonuses.headPowerDefensePerLevel": "Head: Power defense per level",
	"itemLevelBonuses.neckSpiritPointsPerLevel": "Neck: Spirit points per level",
	"itemLevelBonuses.ringSpecialPowerPerLevel": "Rings: Special power per level (each)",
	"itemLevelBonuses.waistResiliensePerLevel": "Waist: Resilience per level",
	"itemLevelBonuses.wristCriticalPerLevel": "Wrist: Critical per level",
	"itemLevelBonuses.feetAttackSpeedPerLevel": "Feet: Attack speed points per level",
	"attackSpeed.percentPerPoint": "Attack speed: percent per point",
	"attackSpeed.pointsPerAgilityLevel": "Agility: Attack speed points per level",
	"castingSpeed.percentPerPoint": "Casting speed: percent per point",
	"recovery.lifeRegen.percentPerPoint": "Life regen: percent per point",
	"recovery.spiritPointsRegen.percentPerPoint": "Spirit points regen: percent per point",
	"monsterMagicLevels.maxItemLevel": "Monster gear maximum item level",
	"monsterMagicLevels.chances.#.levelOffset": "Monster gear roll %d: item level offset",
	"monsterMagicLevels.chances.#.chancePercent": "Monster gear roll %d: chance",
	"carrying.riderBodyWeight": "Rider body weight on a mount",
}
## Settings that are prices: shown as gold, silver and copper, stored as copper.
const COIN_SETTINGS := ["selling.basePrices"]
const UNITS := {
	"placeLevels.victoriesBeforeBoss": "weight",
	"encounterProbability": "%",
	"encounterInterval": "s",
	"encounterRampPerSecond": "percentage points / s",
	"encounterRampMaxBonus": "percentage points",
	"gossip.testSeconds": "s",
	"houses.testSeconds": "s",
	"houses.workstationTotal": "progress",
	"houses.gardenGrowthSeconds": "s",
	"houses.gardenYield": "herbs",
	"houses.stableUnitsPerHour": "materials / h",
	"houses.stableStock": "materials",
	"houses.unitWorth": "progress",
	"animals.tamingActionTime": "s",
	"animals.trainingActionTime": "s",
	"animals.maxLevel": "level",
	"animals.progressPerLevel": "progress",
	"animals.femaleChancePercent": "%",
	"carrying.riderBodyWeight": "weight",
	"creatureLevel.skillCount": "skills",
	"creatureLevel.attributeCount": "attributes",
	"powerDelay.baseSeconds": "s",
	"powerDelay.minimumSeconds": "s",
	"powerDelay.noReductionTotal": "test total",
	"powerDelay.fullReductionTotal": "test total",
	"collection.levelChances": "%",
	"combatStrategy.lifePercents": "%",
	"itemLevelBonuses.weaponAttackSpeedPerLevel": "points per level",
	"itemLevelBonuses.feetAttackSpeedPerLevel": "points per level",
	"attackSpeed.percentPerPoint": "% per point",
	"attackSpeed.pointsPerAgilityLevel": "points per level",
	"castingSpeed.percentPerPoint": "% per point",
	"recovery.lifeRegen.percentPerPoint": "% per point",
	"recovery.spiritPointsRegen.percentPerPoint": "% per point",
	"monsterMagicLevels.maxItemLevel": "item level",
	"monsterMagicLevels.chances.#.levelOffset": "levels from monster level",
	"monsterMagicLevels.chances.#.chancePercent": "%",
}

var config_path := CONFIG_PATH
var _config: Dictionary = {}
var _source := ""
var _dirty := false
var _fields: Array[Dictionary] = []
var _sections: Dictionary = {}

var _search := LineEdit.new()
var _category := OptionButton.new()
var _auto_save := preload("res://addons/rymora_content_editor/auto_save.gd").new(_save_config)
var _status := Label.new()
var _form := VBoxContainer.new()
var _empty := Label.new()
var _confirm_reload := ConfirmationDialog.new()


func _ready() -> void:
	add_child(_auto_save)
	add_theme_constant_override("separation", 10)
	var toolbar := HBoxContainer.new()
	_search.placeholder_text = "Search global settings"
	_search.clear_button_enabled = true
	_search.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_search.text_changed.connect(func(_text: String) -> void: _filter())
	toolbar.add_child(_search)
	_category.item_selected.connect(func(_index: int) -> void: _filter())
	toolbar.add_child(_category)
	var reload := Button.new()
	reload.text = "Reload"
	reload.pressed.connect(func() -> void:
		_auto_save.flush()
		if _dirty:
			_confirm_reload.popup_centered()
		else:
			_load_config()
	)
	toolbar.add_child(reload)
	add_child(toolbar)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_status)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_form.add_theme_constant_override("separation", 14)
	scroll.add_child(_form)
	add_child(scroll)
	_empty.text = "No matching settings."
	_empty.hide()
	add_child(_empty)
	_confirm_reload.title = "Reload balance settings"
	_confirm_reload.dialog_text = "Discard unsaved changes and reload the settings from disk?"
	_confirm_reload.confirmed.connect(_load_config)
	add_child(_confirm_reload)


func reload_data() -> void:
	if not _dirty:
		_load_config()


func _load_config() -> void:
	var result := Files.read_object(config_path)
	if not result.ok:
		_status.text = result.error
		return
	if not _dirty and not _source.is_empty() and _source == result.source:
		return
	_config = result.data
	_source = result.source
	_dirty = false
	_auto_save.stop()
	_build_form()
	_status.text = "Changes take effect when the game starts again."


func _build_form() -> void:
	var current_category := _category.get_item_text(_category.selected) if _category.selected >= 0 else ""
	_category.clear()
	_category.add_item("All categories")
	for child in _form.get_children():
		_form.remove_child(child)
		child.queue_free()
	_fields.clear()
	_sections.clear()
	var remaining := _config.keys()
	for section: String in SECTIONS:
		for key: String in SECTIONS[section]:
			var actual := Files.field_key(_config, key)
			if _config.has(actual):
				_add_setting(section, [actual], [key], _config[actual])
				remaining.erase(actual)
	for key: String in remaining:
		_add_setting("Other global settings", [key], [key], _config[key])
	for section: String in _sections:
		_category.add_item(section)
		if section == current_category:
			_category.select(_category.item_count - 1)
	_filter()


func _add_setting(section: String, path: Array, labels: Array, value: Variant) -> void:
	if value is Dictionary:
		for key: String in value:
			_add_setting(section, path + [key], labels + [key], value[key])
		return
	if value is Array:
		for index in value.size():
			_add_setting(section, path + [index], labels + [str(index + 1)], value[index])
		return
	if value == null:
		return

	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	var label := Label.new()
	var field_path := ".".join(labels)
	label.text = _label(labels)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(label)

	var input: Control
	var original_text := str(value)
	var is_coin := (value is int or value is float) and _is_coin(labels)
	if is_coin:
		var coins := CoinField.new()
		coins.set_copper(value)
		coins.edited.connect(_mark_dirty)
		original_text = str(int(value))
		input = coins
	elif value is bool:
		var toggle := CheckBox.new()
		toggle.button_pressed = value
		toggle.toggled.connect(func(_enabled: bool) -> void: _mark_dirty())
		input = toggle
	else:
		var field := LineEdit.new()
		if value is float or value is int:
			original_text = Files.compact_json(value)
		field.text = original_text
		field.text_changed.connect(func(_text: String) -> void: _mark_dirty())
		input = field
	input.custom_minimum_size.x = 180
	row.add_child(input)

	var unit := Label.new()
	unit.text = _unit(labels)
	unit.custom_minimum_size.x = 115
	row.add_child(unit)
	_section(section).add_child(row)
	_fields.append({
		"section": section, "path": path, "input": input, "row": row, "type": typeof(value), "coin": is_coin,
		"original": original_text, "label": label.text,
		"search": ("%s %s %s %s" % [section, label.text, field_path, unit.text]).to_lower(),
	})


func _section(title: String) -> VBoxContainer:
	if not _sections.has(title):
		var section := VBoxContainer.new()
		section.add_theme_constant_override("separation", 5)
		var heading := Label.new()
		heading.text = title
		heading.add_theme_font_size_override("font_size", 18)
		section.add_child(heading)
		_form.add_child(section)
		_sections[title] = section
	return _sections[title]


func _filter() -> void:
	var selected := _category.get_item_text(_category.selected) if _category.selected > 0 else ""
	var words := Array(_search.text.to_lower().strip_edges().split(" ", false))
	var visible_sections := {}
	for field in _fields:
		var matches: bool = (selected.is_empty() or selected == field.section) \
			and words.all(func(word: String) -> bool: return word in field.search)
		field.row.visible = matches
		if matches:
			visible_sections[field.section] = true
	for section in _sections:
		_sections[section].visible = visible_sections.has(section)
	_empty.visible = visible_sections.is_empty() and not _source.is_empty()


func _mark_dirty() -> void:
	_dirty = true
	_auto_save.start()


func _save_config() -> void:
	if not _dirty:
		return
	_auto_save.stop()
	var candidate := _config.duplicate(true)
	for field in _fields:
		var value: Variant
		if field.type == TYPE_BOOL:
			value = field.input.button_pressed
		elif field.coin:
			var amount: Dictionary = field.input.copper()
			if not amount.error.is_empty():
				_status.text = "%s: %s" % [field.label, amount.error]
				return
			if str(amount.copper) == field.original:
				continue
			value = amount.copper
		else:
			var input: String = field.input.text
			if input == field.original:
				continue
			if field.type == TYPE_FLOAT or field.type == TYPE_INT:
				var number := Files.number(input)
				if is_nan(number):
					_status.text = "%s needs a finite number." % field.label
					return
				value = number
			else:
				value = input
		_set_value(candidate, field.path, value)

	var script := load(VALIDATOR_PATH) as Script
	if script == null or not script.can_instantiate():
		_status.text = "Build the Godot C# project to enable validation."
		return
	var validator: Object = script.new()
	if not is_instance_valid(validator) or not validator.has_method("ValidateJson"):
		_status.text = "Build the Godot C# project to enable validation."
		return
	var error: String = validator.call("ValidateJson", Files.compact_json(candidate))
	if error.is_empty():
		error = Files.save_object(config_path, candidate, _source)
	if not error.is_empty():
		_status.text = error
		return
	var saved := Files.read_object(config_path)
	if not saved.ok:
		_status.text = saved.error
		return
	_config = saved.data
	_source = saved.source
	_dirty = false
	for field in _fields:
		if field.coin:
			field.original = str(field.input.copper().copper)
		elif field.type != TYPE_BOOL:
			field.original = field.input.text
	_status.text = "Global settings saved. Changes take effect when the game starts again."


static func _set_value(root: Dictionary, path: Array, value: Variant) -> void:
	var parent: Variant = root
	for index in path.size() - 1:
		parent = parent[path[index]]
	parent[path[-1]] = value


static func _label(path: Array) -> String:
	var template := _template(path)
	if LABELS.has(template):
		return LABELS[template].replace("%d", str(_row_number(path)))
	return LABELS.get(".".join(path), _display_path(path))


## The path with each array position replaced by "#", so one entry describes every row of a list.
static func _template(path: Array) -> String:
	var parts := PackedStringArray()
	for part: String in path:
		parts.append("#" if part.is_valid_int() else part)
	return ".".join(parts)


static func _row_number(path: Array) -> int:
	for part: String in path:
		if part.is_valid_int():
			return part.to_int()
	return 0


static func _display_path(path: Array) -> String:
	var names := PackedStringArray()
	for part: String in path:
		names.append(part.capitalize())
	return " / ".join(names)


static func _is_coin(path: Array) -> bool:
	var prefix := ""
	for part: String in path:
		prefix = part if prefix.is_empty() else "%s.%s" % [prefix, part]
		if prefix in COIN_SETTINGS:
			return true
	return false


static func _unit(path: Array) -> String:
	var key: String = path[-1]
	if UNITS.has(_template(path)):
		return UNITS[_template(path)]
	var prefix := ""
	for part: String in path:
		prefix = part if prefix.is_empty() else "%s.%s" % [prefix, part]
		if UNITS.has(prefix):
			return UNITS[prefix]
	if key.ends_with("Seconds") or key.ends_with("Time"):
		return "s"
	if key.ends_with("Chance") or key.ends_with("Percent"):
		return "%"
	if key.ends_with("Multiplier") or key.ends_with("Ratio"):
		return "×"
	if key == "points" and path[0] == "recovery":
		return "points / cycle"
	return ""
