extends SceneTree

const Options = preload("res://addons/rymora_content_editor/option_choices.gd")
const Records = preload("res://addons/rymora_content_editor/record_editor.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const Sandbox = preload("res://tools/check_sandbox.gd")
var _failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var races = Records.new()
	races.configure(Records.Catalog.RACES)
	root.add_child(races)
	races._load_snapshot({"ok": true, "source": "r", "data": [
		{"id": "goblin-id", "name": "Goblin", "isHeroRace": true, "attributeBonuses": {"Agility": 3, "Strength": -2}}]}, "goblin-id")
	_check(races._record_name.text == "Goblin", "The race name is shown")
	_check(races._race_attributes._inputs["Strength"].text == "-2", "Race attribute penalties are shown")
	_check(races._hero_race.button_pressed, "The hero race flag is shown")
	races._record_name.text = " "
	_check(not races._apply_fields({"id": "goblin-id"}).is_empty(), "A race without a name is rejected")
	races._record_name.text = "Hobgoblin"
	var race_record := {"id": "goblin-id"}
	_check(races._apply_fields(race_record).is_empty() and race_record.name == "Hobgoblin", "The race name is saved")
	_check(race_record.attributeBonuses == {"Agility": 3.0, "Strength": -2.0}, "Race attribute points are saved")
	_check(race_record.isHeroRace == true, "The hero race flag is saved")
	races._hero_race.button_pressed = false
	var monster_only := {"id": "goblin-id"}
	_check(races._apply_fields(monster_only).is_empty() and monster_only.isHeroRace == false, "Unchecking the flag saves a non-hero race")
	races._race_attributes._inputs["Vitality"].text = "abc"
	_check(not races._apply_fields({"id": "goblin-id"}).is_empty(), "Invalid race attribute points are rejected")

	var monsters = Records.new()
	monsters.configure(Records.Catalog.MONSTERS)
	root.add_child(monsters)
	_arm(monsters._monster_fields)
	monsters._archetypes = {"fighter-id": "Fighter"}
	monsters._races = {"goblin-id": "Goblin", "orc-id": "Orc"}
	monsters._fill_archetype_option("fighter-id")
	monsters._fill_race_option("")
	_check(_texts(monsters._monster_race) == ["None", "Goblin", "Orc"], "Races are listed after None, sorted by name")
	_check(Options.value(monsters._monster_race).is_empty(), "A monster without a race shows None")

	var record := {"race": "goblin-id"}
	_check(monsters._apply_fields(record).is_empty() and not record.has("race"), "Choosing None removes the race")
	_check(record.archetype == "fighter-id", "The archetype is saved")
	monsters._fill_race_option("orc-id")
	_check(monsters._apply_fields(record).is_empty() and record.race == "orc-id", "The chosen race is saved by id")

	monsters._fill_race_option("lost-id")
	_check(_texts(monsters._monster_race).back() == "lost-id (missing reference)", "A deleted race is flagged")
	_check(not monsters._apply_fields(record).is_empty(), "A missing race is rejected on save")
	races.free()
	monsters.free()
	Sandbox.enter()
	await _check_race_monster_editor()
	Sandbox.leave()
	if not _failed:
		print("MONSTER_RACE_CHECK_OK")
	quit(1 if _failed else 0)


func _check_race_monster_editor() -> void:
	var creatures_path: String = Records.PATHS[Records.Catalog.MONSTERS]
	var before: Array = Files.read_array(creatures_path).data
	var race_id := ""
	for creature in before:
		var candidate: String = creature.get("race", "")
		if not candidate.is_empty() and before.filter(func(row: Dictionary) -> bool: return row.get("race", "") == candidate).size() > 1:
			race_id = candidate
			break
	_check(not race_id.is_empty(), "The fixture has a race with multiple monsters")
	if race_id.is_empty():
		return

	var races := Records.new()
	races.configure(Records.Catalog.RACES)
	root.add_child(races)
	races.reload_data()
	races._fill_list(race_id)
	races._race_monsters_button.pressed.emit()
	var scoped: Control = races._race_monsters_editor
	_check(is_instance_valid(scoped), "The race opens its monster editor")
	if not is_instance_valid(scoped):
		races.free()
		return
	var expected := before.filter(func(row: Dictionary) -> bool: return row.get("race", "") == race_id)
	_check(scoped._list.item_count == expected.size(), "The race editor lists only its monsters")
	for index in scoped._list.item_count:
		_check(scoped._record_at(scoped._list.get_item_metadata(index)).race == race_id, "A listed monster belongs to this race")
	var existing_id: String = scoped._selected_key()
	scoped._key.text = "Scoped editor renamed monster"
	scoped._key.text_changed.emit(scoped._key.text)
	await create_timer(0.6).timeout
	var edited: Array = Files.read_array(creatures_path).data
	var renamed := edited.any(func(row: Dictionary) -> bool:
		return row.id == existing_id and row.race == race_id and row.name == "Scoped editor renamed monster"
	)
	_check(renamed, "Editing a monster here autosaves its existing record")
	for index in before.size():
		if before[index].id != existing_id:
			_check(edited[index] == before[index], "Editing one monster preserves the other catalog records")

	var new_buttons := scoped.find_children("*", "Button", true, false).filter(func(button: Button) -> bool: return button.text == "New monster")
	_check(new_buttons.size() == 1, "The race offers a New monster button")
	if new_buttons.size() == 1:
		new_buttons[0].pressed.emit()
		_check(scoped._monster_race.disabled and Options.value(scoped._monster_race) == race_id, "New monsters start with this race selected")
		scoped._monster_fields._use_natural_everywhere()
		var gear: Dictionary = scoped._monster_fields._panels
		gear.MainHand._natural.display({"kind": "Weapon", "size": "Light", "damageCategory": "Cutting"})
		gear.Chest._natural.display({"kind": "Armor", "category": "Light"})
		scoped._key.text = "Scoped editor new monster"
		scoped._key.text_changed.emit(scoped._key.text)
		var back := races._race_monsters_view.get_child(0).get_child(0) as Button
		back.pressed.emit()
		var saved: Array = Files.read_array(creatures_path).data
		_check(saved.size() == before.size() + 1 and saved.any(func(row: Dictionary) -> bool:
			return row.name == "Scoped editor new monster" and row.race == race_id), "Leaving saves the new monster with this race")
		_check(races._race_monsters_editor == null and races._selected_key() == race_id, "Back returns to the original race")
	races.free()


func _arm(fields: Node) -> void:
	for slot in fields.SLOTS:
		fields._slot_candidates[slot] = {}
	fields._add_candidate("MainHand", "Sword", "sword-id")
	fields.display({"equipmentPools": {"MainHand": ["sword-id"]}})


func _texts(option: OptionButton) -> Array:
	var texts := []
	for index in option.item_count:
		texts.append(option.get_item_text(index))
	return texts


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
