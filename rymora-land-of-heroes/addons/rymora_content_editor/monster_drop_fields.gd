@tool
extends VBoxContainer

## Edits what a monster drops: one row per drop with a searchable item field, its chance and its quantity.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EntryPicker = preload("res://addons/rymora_content_editor/entry_picker.gd")
const ITEMS_PATH := "res://assets/data/content/items.json"
const PLACEHOLDER := "Select an item"
const MAX_CHANCE := 100.0
const INT_MAX := 2147483647

var _add := Button.new()
var _grid := GridContainer.new()
var _empty := Label.new()
var _item_names: Dictionary = {}
# One entry per row; a row nobody has filled yet has an empty item and is left out when saving.
var _rows: Array[Dictionary] = []
var _title := Label.new()


func _init() -> void:
	add_theme_constant_override("separation", 8)
	_title.text = "Drops"
	add_child(_title)
	_empty.text = "No drops added."
	add_child(_empty)
	_grid.columns = 4
	_grid.add_theme_constant_override("h_separation", 8)
	_grid.add_theme_constant_override("v_separation", 4)
	add_child(_grid)
	_add.text = "Add drop"
	_add.pressed.connect(_add_row)
	add_child(_add)


func set_title_visible(shown: bool) -> void:
	_title.visible = shown


## Reads the items catalog again and returns its read error, or an empty text.
func reload_items() -> String:
	var items := Files.read_array(ITEMS_PATH)
	_item_names.clear()
	for entry in items.data:
		if entry is Dictionary and entry.get("id") is String and entry.get("name") is String:
			_item_names[entry.id.to_lower()] = {"id": entry.id, "name": entry.name}
	_render()
	return items.error if not items.ok else ""


func display(record: Dictionary) -> void:
	_rows.clear()
	var drops: Variant = record.get("drops", [])
	if drops is Array:
		for drop in drops:
			if drop is Dictionary:
				_rows.append({
					"item": str(drop.get("item", "")),
					"chance": _number_text(drop.get("chance")),
					"quantity": _number_text(drop.get("quantity", 1)),
				})
	_render()


func serialize() -> Dictionary:
	var drops: Array = []
	for row in _rows:
		var item: String = row.item
		if item.is_empty():
			continue
		var label := _item_label(item)
		if not _item_names.has(item.to_lower()):
			return {"error": "Drop %s is not in the items catalog." % item}
		var chance := _parse_chance(row.chance)
		if chance <= 0.0:
			return {"error": "Enter a drop chance above 0 and up to 100 for %s." % label}
		var quantity := _parse_quantity(row.quantity)
		if quantity == 0:
			return {"error": "Enter a positive whole quantity for %s." % label}
		drops.append({"item": _item_names[item.to_lower()].id, "chance": chance, "quantity": quantity})
	return {"error": "", "drops": drops}


func _render() -> void:
	for child in _grid.get_children():
		_grid.remove_child(child)
		child.queue_free()
	_empty.visible = _rows.is_empty()
	_grid.visible = not _rows.is_empty()
	if _rows.is_empty():
		return
	for header in ["Item", "Chance (%)", "Quantity", ""]:
		var label := Label.new()
		label.text = header
		_grid.add_child(label)
	var taken := {}
	for row in _rows:
		taken[row.item.to_lower()] = true
	for row in _rows:
		_add_row_controls(row, taken)


func _add_row_controls(row: Dictionary, taken: Dictionary) -> void:
	var picker := EntryPicker.create()
	EntryPicker.fill(picker, _item_names, taken, row.item, PLACEHOLDER)
	picker.item_selected.connect(func(_selected: int) -> void: _replace(row, EntryPicker.value(picker)))
	_grid.add_child(picker)
	_grid.add_child(_number_field(row, "chance", 96))
	_grid.add_child(_number_field(row, "quantity", 80))
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(_remove_row.bind(row))
	_grid.add_child(remove)


func _number_field(row: Dictionary, key: String, width: float) -> LineEdit:
	var field := LineEdit.new()
	field.text = row[key]
	field.custom_minimum_size.x = width
	field.text_changed.connect(func(text: String) -> void:
		row[key] = text
		edited.emit())
	return field


func _add_row() -> void:
	_rows.append({"item": "", "chance": "", "quantity": "1"})
	_render()
	edited.emit()


func _replace(row: Dictionary, item: String) -> void:
	row.item = item
	# The field that was just used is rebuilt once its own signal has finished.
	_render.call_deferred()
	edited.emit()


func _remove_row(row: Dictionary) -> void:
	_rows.erase(row)
	_render()
	edited.emit()


func _item_label(item: String) -> String:
	var entry: Variant = _item_names.get(item.to_lower())
	return entry.name if entry is Dictionary else item


static func _parse_chance(text: String) -> float:
	var input := text.strip_edges().replace(",", ".")
	if not input.is_valid_float():
		return 0.0
	var chance := input.to_float()
	return chance if is_finite(chance) and chance > 0.0 and chance <= MAX_CHANCE else 0.0


static func _parse_quantity(text: String) -> int:
	var input := text.strip_edges()
	if not input.is_valid_int():
		return 0
	var quantity := input.to_int()
	return quantity if quantity > 0 and quantity <= INT_MAX else 0


static func _number_text(value: Variant) -> String:
	if value is float and value == floorf(value):
		return str(int(value))
	return str(value) if value is int or value is float else ""
