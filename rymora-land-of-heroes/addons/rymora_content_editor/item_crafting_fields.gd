@tool
extends VBoxContainer

## What crafting an item takes: the kind of material (any material of the kind will do) and how many units of it. An item
## with no material kind cannot be crafted.

signal edited

const KIND := "craftingMaterialKind"
const QUANTITY := "craftingMaterialQuantity"
const KINDS := {"": "Not craftable", "Ingot": "Ingot", "Leather": "Leather", "Timber": "Timber", "Plank": "Plank"}

var _kind := OptionButton.new()
var _quantity := LineEdit.new()
var _quantity_row := VBoxContainer.new()


func _init() -> void:
	add_theme_constant_override("separation", 8)
	for key in KINDS:
		_kind.add_item(KINDS[key])
		_kind.set_item_metadata(_kind.item_count - 1, key)
	_kind.item_selected.connect(func(_index: int) -> void:
		_show_quantity()
		edited.emit()
	)
	_add_row(self, "Crafting material", _kind)
	add_child(_quantity_row)
	_quantity.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_row(_quantity_row, "Material quantity", _quantity)


func display(record: Dictionary) -> void:
	_select(str(record.get(KIND, "")))
	var quantity: Variant = record.get(QUANTITY, 1)
	_quantity.text = str(int(quantity)) if quantity is int or quantity is float else "1"
	_show_quantity()


## Writes the fields into [param record] and returns an error text, or an empty text when they are valid.
func apply(record: Dictionary) -> String:
	var kind := str(_kind.get_item_metadata(_kind.selected))
	if kind.is_empty():
		record.erase(KIND)
		record.erase(QUANTITY)
		return ""
	var quantity := _quantity.text.strip_edges()
	if not quantity.is_valid_int() or quantity.to_int() < 1:
		return "Enter a whole material quantity greater than zero."
	record[KIND] = kind
	record[QUANTITY] = quantity.to_int()
	return ""


func _select(kind: String) -> void:
	for index in range(_kind.item_count):
		if str(_kind.get_item_metadata(index)) == kind:
			_kind.select(index)
			return
	_kind.select(0)


func _show_quantity() -> void:
	_quantity_row.visible = not str(_kind.get_item_metadata(_kind.selected)).is_empty()


static func _add_row(parent: Control, title: String, control: Control) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
