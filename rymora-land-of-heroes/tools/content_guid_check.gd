extends SceneTree

const Sandbox = preload("res://tools/check_sandbox.gd")

const EquipmentEditor = preload("res://addons/rymora_content_editor/equipment_editor.gd")
const RecordEditor = preload("res://addons/rymora_content_editor/record_editor.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const PowerEditor = preload("res://addons/rymora_content_editor/power_editor.gd")
const StrategyFields = preload("res://addons/rymora_content_editor/monster_strategy_fields.gd")
const MonsterCatalog = preload("res://addons/rymora_content_editor/encounter_monster_catalog.gd")
const EncounterCard = preload("res://addons/rymora_content_editor/encounter_card.gd")
const REGIONS := "res://assets/data/world/regions.json"
var failed := false

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	Sandbox.enter()
	var creatures_before: Array = Files.read_array("res://assets/data/content/creatures.json").data
	var regions_before: Array = Files.read_array(REGIONS).data
	var weapon = EquipmentEditor.new()
	root.add_child(weapon)
	var chosen := -1
	for i in weapon._items.size():
		if weapon._item_at(i).name == "Longsword":
			chosen = i
	_check(chosen >= 0, "A referenced weapon exists")
	weapon._display_item(chosen)
	var weapon_id: String = weapon._item_at(chosen).id
	_check(weapon._name.editable, "Existing equipment name should be editable")
	weapon._name.text = "Renamed test weapon"
	weapon._mark_dirty()
	weapon._save_item()
	_check(weapon._status.text == "Equipment saved.", "Equipment rename must save")
	var new_weapon: Array = Files.read_array(weapon.WEAPONS_PATH).data
	_check(new_weapon.any(func(row: Dictionary) -> bool: return row.id == weapon_id and row.name == "Renamed test weapon"), "Equipment GUID remains unchanged")
	_check(Files.read_array("res://assets/data/content/creatures.json").data == creatures_before, "Equipment rename must not rewrite references")

	var material = RecordEditor.new()
	material.configure(RecordEditor.Catalog.MATERIALS)
	root.add_child(material)
	material.reload_data()
	var material_id: String = material._record_at(0).id
	_check(material._key.editable, "Existing material name should be editable")
	material._key.text = "Renamed test material"
	material._mark_dirty()
	material._save_record()
	var new_materials: Array = Files.read_array(RecordEditor.PATHS[RecordEditor.Catalog.MATERIALS]).data
	_check(new_materials[0].id == material_id and new_materials[0].name == "Renamed test material", "Material rename preserves GUID")

	var monster = RecordEditor.new()
	monster.configure(RecordEditor.Catalog.MONSTERS)
	root.add_child(monster)
	monster.reload_data()
	var monster_index := 0
	for index in monster._records.size():
		if monster._record_at(index).id == regions_before[0].encounters[0].monsters[0].creatureId:
			monster_index = index
	monster._display_record(monster_index)
	var monster_id: String = monster._record_at(monster_index).id
	_check(regions_before[0].encounters[0].monsters[0].creatureId == monster_id, "The test creature is referenced by an encounter")
	_check(monster._key.editable, "Existing creature name should be editable")
	monster._key.text = "Renamed test creature"
	monster._mark_dirty()
	monster._save_record()
	var new_creatures: Array = Files.read_array(RecordEditor.PATHS[RecordEditor.Catalog.MONSTERS]).data
	_check(new_creatures[monster_index].id == monster_id and new_creatures[monster_index].name == "Renamed test creature", "Creature rename preserves GUID")
	_check(Files.read_array(REGIONS).data == regions_before, "Creature rename preserves encounter references")
	var monsters := MonsterCatalog.new()
	monsters.reload()
	_check(monsters.names.get(monster_id) == "Renamed test creature", "Encounter editor displays the renamed creature by GUID")
	var card := EncounterCard.new(monsters, regions_before[0].encounters[0], "")
	root.add_child(card)
	_check(card._rows[0].monster_id() == monster_id, "Encounter retains the selected creature GUID")
	var new_card := EncounterCard.new(monsters, {}, "")
	_check(new_card.encounter_id.length() == 36 and new_card.encounter_id[14] == "4", "New encounters receive a GUID")
	for catalog in [RecordEditor.Catalog.ARCHETYPES, RecordEditor.Catalog.RACES]:
		var editor = RecordEditor.new()
		editor.configure(catalog)
		root.add_child(editor)
		editor.reload_data()
		editor._display_record(-1)
		_check(editor._key.text.length() == 36 and editor._key.text[14] == "4", "New archetypes and races receive a GUID")
	var power = PowerEditor.new()
	root.add_child(power)
	power._display(-1)
	_check(power._id.text.length() == 36 and power._id.text[14] == "4", "New powers receive a generated GUID")
	var strategy = StrategyFields.new()
	root.add_child(strategy)
	strategy.load_rules([{"power": "Heal", "target": "Self", "condition": "Always", "lifePercent": 50}])
	var rule_result: Dictionary = strategy.serialize()
	_check(rule_result.error.is_empty() and rule_result.rules[0].get("powerId", "").length() == 36, "A default power resolves to its GUID")
	Sandbox.leave()
	quit(1 if failed else 0)

func _check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
