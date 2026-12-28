@tool
extends RefCounted

const Files = preload("res://addons/rymora_content_editor/content_files.gd")


static func validate(selected: Array, values: Dictionary) -> Dictionary:
	var chances := {}
	var total := 0.0
	for id in selected:
		var text := str(values.get(id, "")).strip_edges()
		if text.is_empty():
			continue
		var chance := Files.number(text)
		if is_nan(chance) or chance < 0 or chance > 100:
			return {"ok": false, "error": "Enter percentages between 0 and 100."}
		chances[id] = chance
		total += chance
	if total > 100.0000001 or (not selected.is_empty() and chances.size() == selected.size() and absf(total - 100.0) > 0.0000001):
		return {"ok": false, "error": "The sum can't exceed 100%. If every percentage is filled in, the sum must be 100%."}
	return {"ok": true, "chances": chances}
