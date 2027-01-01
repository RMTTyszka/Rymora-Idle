@tool
extends VBoxContainer

## The materials a tamed creature makes while it is kept at a house with a stable: one row per material, with a searchable
## material field.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EntryPicker = preload("res://addons/rymora_content_editor/entry_picker.gd")
const MATERIALS_PATH := "res://assets/data/content/materials.json"
const PLACEHOLDER := "Select a material"

var _list := VBoxContainer.new()
var _material_names: Dictionary = {}
# One entry per row; the last row is always empty and ready to use, and empty rows are left out when saving.
var _rows: Array[String] = []


func _init() -> void:
	add_theme_constant_override("separation", 6)
	var title := Label.new()
	title.text = "Stable materials"
	add_child(title)
	_list.add_theme_constant_override("separation", 4)
	add_child(_list)
	_render()


## Reads the materials catalog again and returns its read error, or an empty text.
func reload_materials() -> String:
	var materials := Files.read_array(MATERIALS_PATH)
	_material_names.clear()
	for entry in materials.data:
		if entry is Dictionary and entry.get("id") is String and entry.get("name") is String:
			_material_names[entry.id.to_lower()] = {"id": entry.id, "name": entry.name}
	_render()
	return materials.error if not materials.ok else ""


func display(record: Dictionary) -> void:
	_rows.clear()
	var stored: Variant = Files.field(record, "stableMaterials", [])
	if stored is Array:
		for id in stored:
			_rows.append(str(id))
	_render()


## Writes the materials into [param record]; returns an error text, or an empty text.
func apply_to(record: Dictionary) -> String:
	var ids: Array = []
	for id in _rows:
		if id.is_empty():
			continue
		if not _material_names.has(id.to_lower()):
			return "Stable material %s is not in the materials catalog." % id
		ids.append(_material_names[id.to_lower()].id)
	Files.erase_field(record, "stableMaterials")
	if not ids.is_empty():
		record["stableMaterials"] = ids
	return ""


func _render() -> void:
	for child in _list.get_children():
		_list.remove_child(child)
		child.queue_free()
	if _rows.is_empty() or not _rows[-1].is_empty():
		_rows.append("")
	var taken := {}
	for id in _rows:
		taken[id.to_lower()] = true
	for index in _rows.size():
		_list.add_child(_create_row(index, taken))


func _create_row(index: int, taken: Dictionary) -> Control:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	var picker := EntryPicker.create()
	EntryPicker.fill(picker, _material_names, taken, _rows[index], PLACEHOLDER)
	picker.item_selected.connect(func(_selected: int) -> void: _replace(index, EntryPicker.value(picker)))
	row.add_child(picker)
	if not _rows[index].is_empty():
		var remove := Button.new()
		remove.text = "Remove"
		remove.pressed.connect(func() -> void:
			_rows.remove_at(index)
			_render()
			edited.emit()
		)
		row.add_child(remove)
	return row


func _replace(index: int, id: String) -> void:
	_rows[index] = id
	# The field that was just used is rebuilt once its own signal has finished.
	_render.call_deferred()
	edited.emit()
