@tool
extends VBoxContainer

## The natural gear of one creature slot: its kind and, for a weapon, armor or shield, the values that describe it.
## The creature stores it as a dictionary with a "kind" key plus the weapon's size and damage type, the armor's category or the shield's size.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EquipmentEditor = preload("res://addons/rymora_content_editor/equipment_editor.gd")
const DamageTypes = preload("res://addons/rymora_content_editor/damage_types.gd")

const KIND_NONE := "None"
const KIND_WEAPON := "Weapon"
const KIND_ARMOR := "Armor"
const KIND_SHIELD := "Shield"

## The kinds each slot offers, the first being the one it starts with; the other slots only offer a natural piece with no stats.
const KINDS_BY_SLOT := {
	"MainHand": [KIND_WEAPON],
	"Chest": [KIND_ARMOR],
	"Offhand": [KIND_NONE, KIND_WEAPON, KIND_SHIELD],
}
const DEFAULT_KINDS := [KIND_NONE]

var _kinds: Array
var _kind := OptionButton.new()
var _size := OptionButton.new()
var _damage_category := OptionButton.new()
var _element := OptionButton.new()
var _armor_category := OptionButton.new()
var _shield_size := OptionButton.new()
var _weapon_rows := VBoxContainer.new()
var _armor_rows := VBoxContainer.new()
var _shield_rows := VBoxContainer.new()


func _init(slot: String) -> void:
	_kinds = KINDS_BY_SLOT.get(slot, DEFAULT_KINDS)
	add_theme_constant_override("separation", 6)
	var kind_row := _add_row(self, "Type", _kind, _kinds)
	kind_row.visible = _kinds.size() > 1
	_kind.item_selected.connect(func(_index: int) -> void: _update_rows())
	for rows in [_weapon_rows, _armor_rows, _shield_rows]:
		rows.add_theme_constant_override("separation", 6)
		add_child(rows)
	_add_row(_weapon_rows, "Size", _size, EquipmentEditor.SIZES.keys(), EquipmentEditor.SIZES)
	_add_row(_weapon_rows, "Damage category", _damage_category, Files.keys_by_label(EquipmentEditor.DAMAGE_CATEGORIES),
		EquipmentEditor.DAMAGE_CATEGORIES)
	_add_row(_weapon_rows, "Element", _element, [])
	DamageTypes.fill(_element, DamageTypes.ELEMENTS, "", "None")
	_add_row(_armor_rows, "Armor category", _armor_category, EquipmentEditor.SIZES.keys(), EquipmentEditor.SIZES)
	_add_row(_shield_rows, "Shield size", _shield_size, EquipmentEditor.SIZES.keys(), EquipmentEditor.SIZES)
	_kind.select(0)
	_update_rows()


func display(value: Variant) -> void:
	var gear: Dictionary = value if value is Dictionary else {}
	_select(_kind, str(gear.get("kind", "")))
	if _kind.selected < 0:
		_kind.select(0)
	_select(_size, str(gear.get("size", "")))
	_select(_damage_category, str(gear.get("damageCategory", "")))
	DamageTypes.select(_element, str(gear.get("element", "")))
	_select(_armor_category, str(gear.get("category", "")))
	_select(_shield_size, str(gear.get("size", "")))
	_update_rows()


static func has_value(value: Variant) -> bool:
	return value is Dictionary and value.get("kind") is String and not value.kind.strip_edges().is_empty()


## Returns {"error": String, "value": Dictionary}; the value is what the creature stores for the slot.
func serialize() -> Dictionary:
	var kind := _value(_kind)
	if kind == KIND_WEAPON:
		var size := _value(_size)
		var category := _value(_damage_category)
		if size.is_empty() or category.is_empty():
			return {"error": "Select the natural weapon's size and damage category."}
		var weapon := {"kind": kind, "size": size, "damageCategory": category}
		if not _value(_element).is_empty():
			weapon["element"] = _value(_element)
		return {"error": "", "value": weapon}
	if kind == KIND_ARMOR:
		var armor := _value(_armor_category)
		if armor.is_empty():
			return {"error": "Select the natural armor category."}
		return {"error": "", "value": {"kind": kind, "category": armor}}
	if kind == KIND_SHIELD:
		var shield := _value(_shield_size)
		if shield.is_empty():
			return {"error": "Select the natural shield's size."}
		return {"error": "", "value": {"kind": kind, "size": shield}}
	return {"error": "", "value": {"kind": kind}}


func _update_rows() -> void:
	var kind := _value(_kind)
	_weapon_rows.visible = kind == KIND_WEAPON
	_armor_rows.visible = kind == KIND_ARMOR
	_shield_rows.visible = kind == KIND_SHIELD


func _add_row(parent: Control, title: String, option: OptionButton, keys: Array, labels: Dictionary = {}) -> VBoxContainer:
	var row := VBoxContainer.new()
	row.add_theme_constant_override("separation", 6)
	var label := Label.new()
	label.text = title
	row.add_child(label)
	for key in keys:
		option.add_item(str(labels.get(key, key)))
		option.set_item_metadata(option.item_count - 1, key)
	option.select(-1)
	option.item_selected.connect(func(_index: int) -> void: edited.emit())
	row.add_child(option)
	parent.add_child(row)
	return row


static func _select(option: OptionButton, selected: String) -> void:
	option.select(-1)
	for index in option.item_count:
		if str(option.get_item_metadata(index)).nocasecmp_to(selected) == 0:
			option.select(index)
			return


static func _value(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option.selected >= 0 else ""
