@tool
extends VBoxContainer

## A collapsible list of entries stored in a record under one key. A subclass says how one row looks by overriding
## [method _create_row]; a row has the signals [code]edited[/code] and [code]removed[/code] and a
## [code]serialize()[/code] that returns {"error": String, "value": Variant}.

signal edited

var _list := VBoxContainer.new()


func _init(title: String, add_label: String) -> void:
	add_theme_constant_override("separation", 8)
	var header := Button.new()
	header.text = title
	header.alignment = HORIZONTAL_ALIGNMENT_LEFT
	header.toggle_mode = true
	add_child(header)
	var body := VBoxContainer.new()
	body.add_theme_constant_override("separation", 8)
	body.visible = false
	header.toggled.connect(func(open: bool) -> void: body.visible = open)
	add_child(body)
	_list.add_theme_constant_override("separation", 8)
	body.add_child(_list)
	var add := Button.new()
	add.text = add_label
	add.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	add.pressed.connect(func() -> void:
		_add_row({})
		edited.emit()
	)
	body.add_child(add)


func display(stored: Variant) -> void:
	for row in _list.get_children():
		_list.remove_child(row)
		row.queue_free()
	if stored is Array:
		for entry in stored:
			_add_row(entry if entry is Dictionary else {"invalid": true})


## Returns {"error": "", "values": Array} with one entry per row, or {"error": message}.
func serialize() -> Dictionary:
	var values: Array = []
	for row in _list.get_children():
		var result: Dictionary = row.serialize()
		if not result.error.is_empty():
			return result
		values.append(result.value)
	return {"error": "", "values": values}


func _create_row(_original: Dictionary) -> Control:
	return null


func _add_row(original: Dictionary) -> void:
	var row := _create_row(original)
	row.edited.connect(func() -> void: edited.emit())
	row.removed.connect(func() -> void:
		_list.remove_child(row)
		row.queue_free()
		edited.emit()
	)
	_list.add_child(row)
