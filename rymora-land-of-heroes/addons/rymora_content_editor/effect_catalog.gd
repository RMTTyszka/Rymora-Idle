@tool
extends RefCounted

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const PATH := "res://assets/data/content/effects.json"
const NATURES := {"Beneficial": "Beneficial", "Harmful": "Harmful"}


## The effects a picker offers, as {"error": String, "effects": Array of {id, name, nature}}.
static func load_summaries() -> Dictionary:
	var snapshot := Files.read_array(PATH)
	if not snapshot.ok:
		return {"error": snapshot.error, "effects": []}
	var effects: Array[Dictionary] = []
	for entry in snapshot.data:
		if entry is not Dictionary or not entry.has("id") or not entry.has("name"):
			return {"error": "There is an invalid effect in the catalog.", "effects": []}
		effects.append({"id": str(entry.id), "name": str(entry.name), "nature": str(entry.get("nature", ""))})
	return {"error": "", "effects": effects}
