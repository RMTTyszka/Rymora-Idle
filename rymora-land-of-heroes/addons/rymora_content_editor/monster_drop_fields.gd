@tool
extends VBoxContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

## Edits what a monster drops: an item picker with Add, and one row per added item with its chance and quantity.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const ITEMS_PATH := "res://assets/data/content/items.json"
const MAX_CHANCE := 100.0
const INT_MAX := 2147483647

var _picker := SearchablePicker.option()
var _add := Button.new()
var _grid := GridContainer.new()
var _empty := Label.new()
var _item_names: Dictionary = {}
var _rows: Array[Dictionary] = []
var _title := Label.new()


func _init() -> void:
	add_theme_constant_override("separation", 8)
	_title.text = "Drops"
	add_child(_title)
	var picker_row := HBoxContainer.new()
	_picker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_picker.fit_to_longest_item = false
	picker_row.add_child(_picker)
	_add.text = "Add"
	_add.pressed.connect(_add_picked_item)
	picker_row.add_child(_add)
	add_child(picker_row)
	_empty.text = "No drops added."
	add_child(_empty)
	_grid.columns = 4
	_grid.add_theme_constant_override("h_separation", 8)
	_grid.add_theme_constant_override("v_separation", 4)
	add_child(_grid)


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
	_render_picker()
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
	var sorted := _rows.duplicate()
	sorted.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(_item_label(a.item), _item_label(b.item)))
	for row in sorted:
		_add_row_controls(row)


func _add_row_controls(row: Dictionary) -> void:
	var name := Label.new()
	name.text = _item_label(row.item) if _item_names.has(row.item.to_lower()) else "%s (missing item)" % row.item
	name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_grid.add_child(name)
	_grid.add_child(_number_field(row, "chance", 96))
	_grid.add_child(_number_field(row, "quantity", 80))
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(_remove_item.bind(row.item))
	_grid.add_child(remove)


func _number_field(row: Dictionary, key: String, width: float) -> LineEdit:
	var field := LineEdit.new()
	field.text = row[key]
	field.custom_minimum_size.x = width
	field.text_changed.connect(func(text: String) -> void:
		row[key] = text
		edited.emit())
	return field


func _render_picker() -> void:
	_picker.clear()
	var added: Dictionary = {}
	for row in _rows:
		added[row.item.to_lower()] = true
	var available: Array = _item_names.keys().filter(func(key: String) -> bool: return not added.has(key))
	available.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(_item_names[a].name, _item_names[b].name))
	for key: String in available:
		_picker.add_item(_item_names[key].name)
		_picker.set_item_metadata(_picker.item_count - 1, _item_names[key].id)
	if available.is_empty():
		_picker.add_item("No items registered." if _item_names.is_empty() else "All items added.")
		_picker.set_item_disabled(0, true)
	_picker.disabled = available.is_empty()
	_add.disabled = available.is_empty()


func _add_picked_item() -> void:
	if _picker.disabled or _picker.selected < 0:
		return
	_rows.append({"item": str(_picker.get_item_metadata(_picker.selected)), "chance": "", "quantity": "1"})
	_render()
	edited.emit()


func _remove_item(item: String) -> void:
	_rows = _rows.filter(func(row: Dictionary) -> bool: return row.item.nocasecmp_to(item) != 0)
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
