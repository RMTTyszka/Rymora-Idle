extends SceneTree

const MasterFields = preload("res://addons/rymora_content_editor/master_fields.gd")
const HEAL_ID := "1c480990-449a-4967-a5ff-484c86495817"
const PUNCH_ID := "870aec95-f153-4922-83de-33bedd56f7af"
var _failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var fields := MasterFields.new()
	root.add_child(fields)
	fields.load_masters([_master("Kaito", [HEAL_ID]), _master("Mira", [PUNCH_ID])])
	_check(str(fields.serialize([]).error).is_empty(), "Masters teaching different powers save")
	fields.load_masters([_master("Kaito", [HEAL_ID]), _master("Mira", [HEAL_ID])])
	_check(not str(fields.serialize([]).error).is_empty(), "A power taught by two masters of the place is rejected")
	fields.load_masters([_master("Kaito", [HEAL_ID, HEAL_ID])])
	_check(str(fields.serialize([]).error).is_empty(), "A master may list a power twice")
	fields.load_masters([_master("Kaito", [HEAL_ID])])
	var elsewhere := [{"name": "Dojo", "masters": [_master("Mira", [HEAL_ID])]}]
	_check(not str(fields.serialize(elsewhere).error).is_empty(), "A power taught at another place is rejected")
	var other_power := [{"name": "Dojo", "masters": [_master("Mira", [PUNCH_ID])]}]
	_check(str(fields.serialize(other_power).error).is_empty(), "Another place teaching a different power is fine")
	quit(1 if _failed else 0)


func _master(master_name: String, power_ids: Array) -> Dictionary:
	var techniques := []
	for power_id in power_ids:
		techniques.append({"id": str(randi()), "kind": "Power", "powerId": power_id, "price": 1, "trainingSeconds": 1})
	return {"id": master_name, "name": master_name, "techniques": techniques}


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
