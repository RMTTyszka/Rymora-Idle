@tool
extends PanelContainer

## What an effect does: its minimum duration (unless it never ends) and its parts.

signal edited

const PartFields = preload("res://addons/rymora_content_editor/effect_part_fields.gd")
const FLOAT_MAX := 3.4028234663852886e38

var _source: Dictionary
var _with_duration: bool
var _duration := LineEdit.new()
var _parts := VBoxContainer.new()
var _rows: Array[PartFields] = []


func _init(original: Dictionary, with_duration := true) -> void:
	_source = original
	_with_duration = with_duration
	var content := VBoxContainer.new()
	content.add_theme_constant_override("separation", 8)
	add_child(content)
	if with_duration:
		var duration_label := Label.new()
		duration_label.text = "Minimum duration (seconds)"
		content.add_child(duration_label)
		var duration = _read(original, "minimumDuration", null)
		_duration.text = str(duration) if duration != null else ""
		_duration.text_changed.connect(func(_text: String) -> void: edited.emit())
		content.add_child(_duration)
	var parts_label := Label.new()
	parts_label.text = "Parts"
	content.add_child(parts_label)
	_parts.add_theme_constant_override("separation", 8)
	content.add_child(_parts)
	var stored: Variant = _read(original, "parts", [])
	if stored is Array:
		for part in stored:
			_add_part(part if part is Dictionary else {"invalid": true})
	else:
		_add_part({"invalid": true})
	_ensure_blank_part()


## Returns {"error": "", "content": {"minimumDuration", "parts"}} or {"error": message}.
func serialize() -> Dictionary:
	var seconds := PartFields._number(_duration.text)
	if _with_duration and (not is_finite(seconds) or seconds <= 0 or seconds > FLOAT_MAX):
		return {"error": "Enter a minimum duration greater than zero."}
	var parts: Array = []
	for row in _rows:
		if row.is_blank():
			continue
		var result := row.serialize()
		if not result.error.is_empty():
			return result
		parts.append(result.part)
	var content: Dictionary = _source.duplicate(true)
	if _with_duration:
		content["minimumDuration"] = seconds
	else:
		content.erase("minimumDuration")
	content["parts"] = parts
	return {"error": "", "content": content}


func _add_part(original: Dictionary) -> void:
	var row := PartFields.new(original)
	_parts.add_child(row)
	_rows.append(row)
	row.edited.connect(_on_part_edited)
	row.removed.connect(func() -> void:
		_rows.erase(row)
		_parts.remove_child(row)
		row.queue_free()
		_on_part_edited()
	)


## Keeps one empty part at the end of the effect, ready to be used.
func _ensure_blank_part() -> void:
	if _rows.is_empty() or not _rows.back().is_blank():
		_add_part({})
	for row in _rows:
		row.refresh_remove()


func _on_part_edited() -> void:
	_ensure_blank_part()
	edited.emit()


static func _read(record: Dictionary, key: String, fallback: Variant) -> Variant:
	for existing in record:
		if str(existing).nocasecmp_to(key) == 0:
			return record[existing]
	return fallback
