extends SceneTree

const Records = preload("res://addons/rymora_content_editor/record_editor.gd")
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
	_check(Records._option_value(monsters._monster_race).is_empty(), "A monster without a race shows None")

	var record := {"race": "goblin-id"}
	_check(monsters._apply_fields(record).is_empty() and not record.has("race"), "Choosing None removes the race")
	_check(record.archetype == "fighter-id", "The archetype is saved")
	monsters._fill_race_option("orc-id")
	_check(monsters._apply_fields(record).is_empty() and record.race == "orc-id", "The chosen race is saved by id")

	monsters._fill_race_option("lost-id")
	_check(_texts(monsters._monster_race).back() == "lost-id (missing reference)", "A deleted race is flagged")
	_check(not monsters._apply_fields(record).is_empty(), "A missing race is rejected on save")
	quit(1 if _failed else 0)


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
