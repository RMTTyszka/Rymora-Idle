extends SceneTree

const PowerRemoval = preload("res://addons/rymora_content_editor/power_removal.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const FOLDER := "user://power_removal_check"
const SHELL := "shell"
const PUNCH := "punch"
var _failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	DirAccess.make_dir_recursive_absolute(FOLDER)
	var catalogs := {}
	for catalog in ["powers", "creatures", "regions", "terrain", "places", "tiles"]:
		catalogs[catalog] = "%s/%s.json" % [FOLDER, catalog]
	_write(catalogs.powers, [{"id": SHELL, "name": "Shell", "behavior": "ApplyEffects"},
		{"id": PUNCH, "name": "Punch", "behavior": "GoblinPunch", "isDefault": true}])
	_write(catalogs.creatures, [
		{"id": "ent", "powerIds": [SHELL.to_upper()], "animaStone": {"powerId": SHELL.to_upper()},
			"strategy": [{"power": "ApplyEffects", "powerId": SHELL}]},
		{"id": "goblin", "powerIds": [SHELL, PUNCH], "animaStone": {"powerId": PUNCH}, "strategy": [
			{"power": "ApplyEffects", "powerId": SHELL}, {"power": "GoblinPunch"}, {"power": "GoblinPunch", "powerId": PUNCH}]},
		{"id": "bat"}])
	_write(catalogs.regions, [{"id": "wild", "encounters": [{"id": "grove", "monsters": [
		{"creatureId": "ent", "strategy": [{"power": "ApplyEffects", "powerId": SHELL}]}, {"creatureId": "goblin"}]}]}])
	_write(catalogs.terrain, [])
	_write(catalogs.tiles, [])
	_write(catalogs.places, [{"id": "forest", "masters": [{"id": "master", "techniques": [
		{"kind": "Power", "powerId": SHELL}, {"kind": "Power", "powerId": PUNCH}, {"kind": "Condition", "condition": "Always"}]}],
		"encounters": [{"id": "cave", "monsters": [{"creatureId": "ent", "strategy": [{"power": "ApplyEffects", "powerId": SHELL}]}]}]}])

	var result := PowerRemoval.remove(SHELL, catalogs)
	_check(str(result.error).is_empty(), "A power in use is removed")
	_check(Files.read_array(catalogs.powers).data.size() == 1, "The power leaves the catalog")
	var creatures: Array = Files.read_array(catalogs.creatures).data
	_check(not creatures[0].has("powerIds") and not creatures[0].has("strategy"), "A monster left with nothing keeps no empty lists")
	_check(creatures[1].powerIds == [PUNCH] and creatures[1].strategy.size() == 2, "Other powers and rules of a monster stay")
	_check(not creatures[0].has("animaStone") and creatures[1].animaStone.powerId == PUNCH,
		"Only stones teaching the removed power are removed")
	var override: Dictionary = Files.read_array(catalogs.regions).data[0].encounters[0].monsters[0]
	_check(not override.has("strategy"), "A region encounter override of the power is removed")
	var place_override: Dictionary = Files.read_array(catalogs.places).data[0].encounters[0].monsters[0]
	_check(not place_override.has("strategy"), "A place encounter override of the power is removed")
	var techniques: Array = Files.read_array(catalogs.places).data[0].masters[0].techniques
	_check(techniques.size() == 2 and techniques[0].powerId == PUNCH, "The master stops teaching the power")
	_check("4 strategy rules" in result.summary and "1 master technique" in result.summary, "The result says what else was removed")
	_check("1 Anima Stone" in result.summary, "The result reports the removed Anima Stone")

	result = PowerRemoval.remove(PUNCH, catalogs)
	creatures = Files.read_array(catalogs.creatures).data
	_check(not creatures[1].has("strategy"), "A default power takes the rules that name only its effect")
	_check(Files.read_array(catalogs.powers).data.is_empty(), "The last power can be removed")

	result = PowerRemoval.remove("missing", catalogs)
	_check(not str(result.error).is_empty(), "A power that is not in the catalog is reported")
	var racing_rule := {"powerId": SHELL, "target": "Allies"}
	_write(catalogs.creatures, [{"id": "ent", "name": "Ent", "strategy": [racing_rule]}])
	_write(catalogs.regions, [{"id": "wild", "encounters": [{"id": "grove", "name": "Grove", "monsters": [
		{"creatureId": "ent", "strategy": [racing_rule]}, {"creatureId": "goblin", "strategy": [racing_rule]}]}]}])
	_write(catalogs.places, [])
	_check("Ent" in PowerRemoval.validate_scoped_targets({SHELL: "Shell"}, "", catalogs),
		"A racial power cannot be changed to Self only while a member monster targets allies.")
	_check("Grove" in PowerRemoval.validate_scoped_targets({SHELL: "Shell"}, "ent", catalogs),
		"A personal power cannot be changed to Self only while an encounter override targets allies.")
	_check(PowerRemoval.remove_scope_links([SHELL], "ent", catalogs).is_empty(), "A monster can remove scoped links from its slots.")
	var slots: Array = Files.read_array(catalogs.regions).data[0].encounters[0].monsters
	_check(slots[0].has("strategy") and slots[0].strategy.is_empty() and slots[1].strategy.size() == 1,
		"Scoped cleanup keeps empty overrides and leaves other monsters' overrides intact.")
	quit(1 if _failed else 0)


func _write(path: String, entries: Array) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(JSON.stringify(entries, "  ") + "\n")
	file.close()


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
