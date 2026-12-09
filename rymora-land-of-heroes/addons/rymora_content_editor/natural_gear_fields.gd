@tool
extends VBoxContainer

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EquipmentEditor = preload("res://addons/rymora_content_editor/equipment_editor.gd")

const KIND_WEAPON := "weapon"
const KIND_ARMOR := "armor"

var _kind: String
var _size := OptionButton.new()
var _damage_category := OptionButton.new()
var _armor_category := OptionButton.new()


func _init(kind: String) -> void:
	_kind = kind


func _ready() -> void:
	add_theme_constant_override("separation", 6)
	if _kind == KIND_WEAPON:
		_add_row("Size", _size, EquipmentEditor.SIZES, EquipmentEditor.SIZES.keys())
		_add_row("Damage category", _damage_category, EquipmentEditor.DAMAGE_CATEGORIES,
			Files.keys_by_label(EquipmentEditor.DAMAGE_CATEGORIES))
	else:
		_add_row("Armor category", _armor_category, EquipmentEditor.SIZES, EquipmentEditor.SIZES.keys())


func display(value: Variant) -> void:
	if _kind == KIND_WEAPON:
		var weapon: Dictionary = value if value is Dictionary else {}
		_select(_size, str(weapon.get("size", "")))
		_select(_damage_category, str(weapon.get("damageCategory", "")))
	else:
		_select(_armor_category, str(value) if value is String else "")


func has_value(value: Variant) -> bool:
	if _kind == KIND_WEAPON:
		return value is Dictionary and not value.is_empty()
	return value is String and not value.strip_edges().is_empty()


## Returns {"error": String, "value": Variant}; the value is the dictionary or string the creature stores.
func serialize() -> Dictionary:
	if _kind == KIND_WEAPON:
		var size := _value(_size)
		var category := _value(_damage_category)
		if size.is_empty() or category.is_empty():
			return {"error": "Select the natural weapon's size and damage category."}
		return {"error": "", "value": {"size": size, "damageCategory": category}}
	var armor := _value(_armor_category)
	if armor.is_empty():
		return {"error": "Select the natural armor category."}
	return {"error": "", "value": armor}


func _add_row(title: String, option: OptionButton, entries: Dictionary, keys: Array) -> void:
	var label := Label.new()
	label.text = title
	add_child(label)
	_fill(option, entries, keys)
	option.item_selected.connect(func(_index: int) -> void: edited.emit())
	add_child(option)


static func _fill(option: OptionButton, entries: Dictionary, keys: Array) -> void:
	for key in keys:
		option.add_item(entries[key])
		option.set_item_metadata(option.item_count - 1, key)
	option.select(-1)


static func _select(option: OptionButton, selected: String) -> void:
	option.select(-1)
	for index in option.item_count:
		if str(option.get_item_metadata(index)).nocasecmp_to(selected) == 0:
			option.select(index)
			return


static func _value(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option.selected >= 0 else ""
