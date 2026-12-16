extends SceneTree

const Records = preload("res://addons/rymora_content_editor/record_editor.gd")
const MonsterCatalog = preload("res://addons/rymora_content_editor/encounter_monster_catalog.gd")
const EncounterCard = preload("res://addons/rymora_content_editor/encounter_card.gd")
const GOBLIN_ID := "f1884317-713e-4c29-87f9-3562de4d716a"
const GOBLIN_ARCHETYPE_ID := "450bb7be-ffc4-4b2a-897a-51c9fb405491"
const HEAL_ID := "1c480990-449a-4967-a5ff-484c86495817"
var _failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	_check_monster_strategy()
	_check_encounter_override()
	quit(1 if _failed else 0)


func _check_monster_strategy() -> void:
	var monsters = Records.new()
	monsters.configure(Records.Catalog.MONSTERS)
	root.add_child(monsters)
	monsters.reload_data()
	var record := {"id": GOBLIN_ID, "name": "Goblin"}
	monsters._display_record(-1)
	_arm(monsters._monster_fields)
	monsters._archetypes = {GOBLIN_ARCHETYPE_ID: "Fighter"}
	monsters._fill_archetype_option(GOBLIN_ARCHETYPE_ID)
	monsters._monster_strategy.load_rules([_heal_rule()])
	_check(not monsters._apply_fields(record).is_empty(), "A rule with a power the monster has not learned is rejected")
	monsters._monster_powers.display({"powerIds": [HEAL_ID]})
	monsters._monster_strategy.restrict_powers(monsters._monster_powers.learned_ids())
	monsters._monster_strategy.load_rules([_heal_rule()])
	_check(monsters._apply_fields(record).is_empty(), "A monster with a strategy saves")
	_check(record.strategy.size() == 1, "The monster strategy is saved on the monster")
	_check(record.powerIds == [HEAL_ID], "The learned powers are saved on the monster")
	_check(monsters._monster_strategy._available_powers().keys() == [HEAL_ID], "The strategy offers only the learned powers")
	monsters._monster_powers._remove_at(monsters._monster_powers._learned.find(HEAL_ID))
	_check(monsters._monster_strategy._available_powers().is_empty(), "A monster without powers has no power to pick for a rule")
	monsters._monster_strategy.load_rules([])
	monsters._monster_powers.display({})
	_check(monsters._apply_fields(record).is_empty() and not record.has("powerIds"), "A monster without powers saves no power list")
	monsters._monster_strategy.load_rules([])
	_check(monsters._apply_fields(record).is_empty() and not record.has("strategy"), "A monster without rules saves no strategy")
	monsters._monster_strategy.load_rules([{"invalid": true}])
	_check(not monsters._apply_fields(record).is_empty(), "A broken rule is rejected on save")


func _check_encounter_override() -> void:
	var catalog := MonsterCatalog.new()
	_check(catalog.reload().is_empty(), "The monster catalog loads")
	catalog._creatures[GOBLIN_ID]["powerIds"] = [HEAL_ID]
	var card := EncounterCard.new(catalog, {"id": "trio-id", "name": "Trio", "monsters": [
		{"creatureId": GOBLIN_ID},
		{"creatureId": GOBLIN_ID, "strategy": [_heal_rule()]},
		{"creatureId": GOBLIN_ID, "strategy": []},
		{"creatureId": GOBLIN_ID},
	]}, "", true)
	root.add_child(card)
	var rows: Array = card._rows
	_check(rows.size() == 5 and rows[4].is_blank(), "Every monster of the encounter has its own row, then one empty row")
	_check(not rows[0]._override.button_pressed and not rows[0]._strategy.visible, "A slot without a strategy inherits the monster's")
	_check(rows[1]._override.button_pressed and rows[1]._strategy.visible, "A slot with rules shows its override")
	_check(rows[2]._override.button_pressed, "A slot with an empty list is an override")
	var result: Dictionary = card.validated()
	_check(result.ok, "The encounter saves")
	var saved: Array = result.encounter.monsters
	_check(saved.size() == 4, "Identical monsters are saved as separate slots")
	_check(not saved[0].has("strategy"), "An inheriting slot stores no strategy")
	_check(saved[1].strategy.size() == 1, "An override stores its rules")
	_check(saved[2].has("strategy") and saved[2].strategy.is_empty(), "An empty override stores an empty list")
	_check(rows[1]._strategy._available_powers().keys() == [HEAL_ID], "An override offers only the powers of its monster")
	rows[1]._override.button_pressed = false
	_check(not card.validated().encounter.monsters[1].has("strategy"), "Turning the override off drops the stored rules")


func _arm(fields: Node) -> void:
	for slot in fields.SLOTS:
		fields._slot_candidates[slot] = {}
	fields._add_candidate("MainHand", "Sword", "sword-id")
	fields.display({"equipmentPools": {"MainHand": ["sword-id"]}})


func _heal_rule() -> Dictionary:
	return {"power": "Heal", "target": "Self", "condition": "Always"}


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
