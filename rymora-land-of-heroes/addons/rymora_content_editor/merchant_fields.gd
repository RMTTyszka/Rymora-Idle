@tool
extends "res://addons/rymora_content_editor/place_service_fields.gd"

## Edits the merchants of a place and what each of them buys.

const FLAGS := {
	"buysOre": "Buys ore", "buysWood": "Buys wood", "buysLeather": "Buys leather", "buysFish": "Buys fish",
	"buysHerbs": "Buys herbs", "buysGems": "Buys gems", "buysEquipment": "Buys equipment", "buysItems": "Buys items",
}


func _init() -> void:
	super("Merchants", "Merchant", "No merchants at this place.")


func _add_details(row: HBoxContainer, original: Dictionary, entry: Dictionary) -> void:
	var flags := HFlowContainer.new()
	flags.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(flags)
	for key in FLAGS:
		var flag := CheckBox.new()
		flag.text = FLAGS[key]
		flag.set_pressed_no_signal(original.get(_field_key(original, key), false) == true)
		flag.toggled.connect(func(_pressed: bool) -> void: edited.emit())
		flags.add_child(flag)
		entry[key] = flag


func _write_details(entry: Dictionary, record: Dictionary) -> String:
	for key in FLAGS:
		var flag: CheckBox = entry[key]
		record[_field_key(record, key)] = flag.button_pressed
	return ""
