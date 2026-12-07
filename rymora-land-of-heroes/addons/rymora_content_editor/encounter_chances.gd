@tool
extends RefCounted

static func validate(selected: Array, values: Dictionary) -> Dictionary:
	var chances := {}
	var total := 0.0
	for id in selected:
		var text := str(values.get(id, "")).strip_edges().replace(",", ".")
		if text.is_empty():
			continue
		if not text.is_valid_float() or not is_finite(text.to_float()) or text.to_float() < 0 or text.to_float() > 100:
			return {"ok": false, "error": "Enter percentages between 0 and 100."}
		chances[id] = text.to_float()
		total += text.to_float()
	if total > 100.0000001 or (not selected.is_empty() and chances.size() == selected.size() and absf(total - 100.0) > 0.0000001):
		return {"ok": false, "error": "The sum can't exceed 100%. If every percentage is filled in, the sum must be 100%."}
	return {"ok": true, "chances": chances}
