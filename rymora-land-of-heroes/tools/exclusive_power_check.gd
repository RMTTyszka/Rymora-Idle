extends SceneTree

const Sandbox = preload("res://tools/check_sandbox.gd")

const Records = preload("res://addons/rymora_content_editor/record_editor.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CombatValues = preload("res://addons/rymora_content_editor/combat_values.gd")
var _failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	Sandbox.enter()
	var shared: String = Files.read_array("res://assets/data/content/powers.json").source
	var cast := _find_cast()
	_check(not cast.is_empty(), "The content has a race shared by two creatures and a creature of another race.")
	if cast.is_empty():
		Sandbox.leave()
		quit(1)
		return
	var races := Records.new()
	races.configure(Records.Catalog.RACES)
	root.add_child(races)
	races.reload_data()
	races._display_record(_record_index(races, cast.race))
	var racial_id := _create_power(races._race_powers, "Plant Bloom")
	_configure_stone(races._race_anima, racial_id)
	var race_record := races._record_at(races._selected).duplicate(true)
	_check(races._apply_fields(race_record).is_empty(), "A race can create a power and link it to its Anima Stone.")
	_check(race_record.get("animaStone", {}).get("powerId") == racial_id, "The race stores one shared stone for its own power.")

	var monsters := Records.new()
	monsters.configure(Records.Catalog.MONSTERS)
	root.add_child(monsters)
	monsters.reload_data()
	monsters._race_defaults[cast.race_id] = race_record
	monsters._display_record(_record_index(monsters, cast.first))
	var personal_id := _create_power(monsters._monster_powers, "Oak Mend")
	_configure_stone(monsters._monster_anima, personal_id)
	_check(monsters._monster_strategy._available_powers().has(racial_id), "A monster's strategy can use the powers of its race.")
	_check(monsters._monster_strategy._available_powers().has(personal_id), "A monster's strategy can use its own exclusive power.")
	_check(not monsters._monster_powers.power_choices().has(racial_id), "The racial power uses the racial stone.")

	monsters._monster_strategy._add_rule({"powerId": personal_id, "power": "Heal", "target": "Self", "condition": "Always"})
	var monster_record := monsters._record_at(monsters._selected).duplicate(true)
	_check(monsters._apply_fields(monster_record).is_empty(), "The editor saves the exclusive power, its rule and its stone together.")
	_check(monster_record.get("animaStone", {}).get("powerId") == personal_id, "The personal stone points to the monster's power.")
	_check(not monster_record.get("powerIds", []).has(personal_id), "Exclusive definitions stay inside their owner records.")

	monsters._display_record(_record_index(monsters, cast.second))
	_check(monsters._monster_strategy._available_powers().has(racial_id), "Another monster of that race inherits the same race power.")
	_check(not monsters._monster_strategy._available_powers().has(personal_id), "A same-race monster cannot use another monster's exclusive power.")
	monsters._display_record(_record_index(monsters, cast.other))
	_check(not monsters._monster_strategy._available_powers().has(racial_id), "A monster of another race cannot use the race power.")

	var values: Array = CombatValues.load_values().values
	_check(not values.any(func(value: Dictionary) -> bool: return value.key in [racial_id, personal_id]), "Shared power value lists omit both exclusive powers.")
	_check(FileAccess.get_file_as_string(Files.resolve("res://assets/data/content/powers.json")) == shared, "Staging exclusive powers leaves the shared file untouched.")

	races.queue_free()
	monsters.queue_free()
	await process_frame
	if not _failed:
		print("Exclusive monster and race power editor checks passed")
	Sandbox.leave()
	quit(1 if _failed else 0)


## A race two creatures share, those two creatures, and a creature of another race, found in the content whatever their names.
func _find_cast() -> Dictionary:
	var races: Array = Files.read_array("res://assets/data/content/races.json").data
	var creatures: Array = Files.read_array("res://assets/data/content/creatures.json").data
	for race: Dictionary in races:
		var members := creatures.filter(func(creature: Dictionary) -> bool: return str(creature.get("race", "")) == str(race.id))
		var others := creatures.filter(func(creature: Dictionary) -> bool: return str(creature.get("race", "")) != str(race.id))
		if members.size() >= 2 and not others.is_empty():
			return {"race": race.name, "race_id": race.id, "first": members[0].name, "second": members[1].name, "other": others[0].name}
	return {}


func _create_power(fields: Node, power_name: String) -> String:
	fields._open_exclusive_editor()
	var power_editor: Node = fields._editor
	var id: String = power_editor._id.text
	power_editor._name.text = power_name
	power_editor._mark_dirty()
	power_editor._save_power()
	_check(fields.exclusive_powers().size() == 1, "Applying a power stages it in the selected record.")
	fields._window.hide()
	return id


func _configure_stone(fields: Node, power_id: String) -> void:
	fields._enabled.button_pressed = true
	for index in fields._power.item_count:
		if fields._power.get_item_metadata(index) == power_id:
			fields._power.select(index)
			fields._power.item_selected.emit(index)
			break
	fields._chance.text = "100"
	fields._quantity.text = "2"


func _record_index(editor: Node, display_name: String) -> int:
	for index in editor._records.size():
		if editor._record_at(index).get("name") == display_name:
			return index
	push_error("No record found for %s." % display_name)
	_failed = true
	return -1


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
