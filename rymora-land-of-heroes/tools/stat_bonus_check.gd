extends SceneTree

const Records = preload("res://addons/rymora_content_editor/record_editor.gd")
const Monsters = preload("res://addons/rymora_content_editor/monster_template_fields.gd")
var failed := false

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var classes = Records.new()
	classes.configure(Records.Catalog.CLASSES)
	root.add_child(classes)
	classes._load_snapshot({"ok": true, "source": "c", "data": [
		{"id": "caster", "name": "Caster", "skillBonuses": {"Magery": 6, "Wrestling": -3}}]}, "caster")
	_check(classes._class_skills._inputs["Magery"].text == "6", "Class skill points are shown")
	_check(classes._class_skills._inputs["Wrestling"].text == "-3", "Negative class skill points are shown")
	classes._class_skills._inputs["Parry"].text = "-1,5"
	var record := {"id": "caster", "name": "Caster"}
	_check(classes._apply_fields(record).is_empty(), "A class with negative skill points is accepted")
	_check(record.skillBonuses == {"Magery": 6.0, "Wrestling": -3.0, "Parry": -1.5}, "Class skill points are saved")
	classes._class_skills._inputs["Parry"].text = "abc"
	_check(not classes._apply_fields({"id": "caster"}).is_empty(), "Invalid class skill points are rejected")

	var monster = Monsters.new()
	root.add_child(monster)
	monster.display({"attributeBonuses": {"Strength": -2}})
	_check(monster._attributes._inputs["Strength"].text == "-2", "Negative monster attribute points are shown")
	_check(monster._attributes.serialize().values == {"Strength": -2.0}, "Negative monster attribute points are kept")
	quit(1 if failed else 0)

func _check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
