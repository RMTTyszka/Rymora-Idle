@tool
extends VBoxContainer

## A list of entries stored in a record under one key. A subclass says how one row looks by overriding
## [method _create_row]; a row has the signals [code]edited[/code] and [code]removed[/code], a
## [code]serialize()[/code] that returns {"error": String, "value": Variant}, [code]is_blank()[/code] and
## [code]refresh_remove()[/code]. The list always ends with one blank row ready to be used; blank rows are not saved.

signal edited

var _list := VBoxContainer.new()


func _init(title: String) -> void:
	name = title
	add_theme_constant_override("separation", 8)
	_list.add_theme_constant_override("separation", 8)
	add_child(_list)
	_ensure_blank_row()


func display(stored: Variant) -> void:
	for row in _list.get_children():
		_list.remove_child(row)
		row.queue_free()
	if stored is Array:
		for entry in stored:
			_add_row(entry if entry is Dictionary else {"invalid": true})
	_ensure_blank_row()


## Returns {"error": "", "values": Array} with one entry per row, or {"error": message}.
func serialize() -> Dictionary:
	var values: Array = []
	for row in _list.get_children():
		if row.is_blank():
			continue
		var result: Dictionary = row.serialize()
		if not result.error.is_empty():
			return result
		values.append(result.value)
	return {"error": "", "values": values}


func _create_row(_original: Dictionary) -> Control:
	return null


func _add_row(original: Dictionary) -> void:
	var row := _create_row(original)
	row.edited.connect(_on_row_edited)
	row.removed.connect(func() -> void:
		_list.remove_child(row)
		row.queue_free()
		_on_row_edited()
	)
	_list.add_child(row)


func _ensure_blank_row() -> void:
	var rows := _list.get_children()
	if rows.is_empty() or not rows.back().is_blank():
		_add_row({})
	for row in _list.get_children():
		row.refresh_remove()


func _on_row_edited() -> void:
	_ensure_blank_row()
	edited.emit()
