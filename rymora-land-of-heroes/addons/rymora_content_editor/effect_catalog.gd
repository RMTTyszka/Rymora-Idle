@tool
extends RefCounted

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const PATH := "res://assets/data/content/effects.json"


## The effects a picker offers, as {"error": String, "effects": Array of {id, name}}.
static func load_summaries() -> Dictionary:
	var snapshot := Files.read_array(PATH)
	if not snapshot.ok:
		return {"error": snapshot.error, "effects": []}
	var effects: Array[Dictionary] = []
	for entry in snapshot.data:
		if entry is not Dictionary or not entry.has("id") or not entry.has("name"):
			return {"error": "There is an invalid effect in the catalog.", "effects": []}
		effects.append({"id": str(entry.id), "name": str(entry.name)})
	return {"error": "", "effects": effects}
