@tool
extends VBoxContainer

## One brew of a herb, its potion or its elixir: the item of the items catalog it brews and, right here, what that item
## does: what it restores at once, its effect, the effect's duration and the effect's parts. The changes go back to the
## items and effects catalogs, which stay the only place that data lives.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const ConsumableFields = preload("res://addons/rymora_content_editor/consumable_fields.gd")
const EffectContentFields = preload("res://addons/rymora_content_editor/effect_content_fields.gd")
const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

var _title: String
var _brews_elixir: bool
var _picker := SearchablePicker.option()
var _details := VBoxContainer.new()
var _consumable := ConsumableFields.new(false)
var _effect_holder := VBoxContainer.new()
var _effect_parts: EffectContentFields
var _catalogs: Dictionary = {}
var _item_id := ""


## [param brews_elixir] picks which items the brew offers: elixirs, or the other consumable items.
func _init(title: String, brews_elixir: bool) -> void:
	_title = title
	_brews_elixir = brews_elixir
	add_theme_constant_override("separation", 8)
	var label := Label.new()
	label.text = title
	add_child(label)
	_picker.fit_to_longest_item = false
	_picker.item_selected.connect(func(index: int) -> void:
		_item_id = str(_picker.get_item_metadata(index))
		_show_item()
		edited.emit()
	)
	add_child(_picker)
	_details.add_theme_constant_override("separation", 8)
	add_child(_details)
	_consumable.edited.connect(func() -> void: edited.emit())
	_consumable.effect_changed.connect(_show_effect)
	_details.add_child(_consumable)
	_details.add_child(_effect_holder)


## Shows the brew named [param item_id], reading and later writing the records of [param catalogs] ({items, effects}).
func display(catalogs: Dictionary, item_id: String) -> void:
	_catalogs = catalogs
	_item_id = item_id
	_fill_picker()
	_show_item()


func selected_id() -> String:
	return _item_id


## Writes what the brewed item and its effect do into the shared catalogs and returns an error text, or an empty text.
func apply_to_catalogs() -> String:
	var index := _index_of(_catalogs.get("items", []), _item_id)
	if index < 0:
		return ""
	var item: Dictionary = _catalogs.items[index].duplicate(true)
	var error := _consumable.apply(item)
	if not error.is_empty():
		return "%s: %s" % [_title, error]
	_catalogs.items[index] = item
	if _effect_parts == null:
		return ""
	var result := _effect_parts.serialize()
	if not result.error.is_empty():
		return "%s: %s" % [_title, result.error]
	var effect_index := _index_of(_catalogs.get("effects", []), _consumable.effect_id())
	if effect_index >= 0:
		var effect: Dictionary = _catalogs.effects[effect_index].duplicate(true)
		effect["parts"] = result.content.parts
		_catalogs.effects[effect_index] = effect
	return ""


func _fill_picker() -> void:
	_picker.clear()
	_picker.add_item("None")
	_picker.set_item_metadata(0, "")
	var items: Array = _catalogs.get("items", []).filter(func(item: Variant) -> bool:
		return item is Dictionary and item.get("consumable", false) == true and item.get("id") is String \
			and item.get("name") is String and (item.get("elixir", false) == true) == _brews_elixir)
	items.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(a.name, b.name))
	var selected := 0
	for item: Dictionary in items:
		_picker.add_item(item.name)
		_picker.set_item_metadata(_picker.item_count - 1, item.id)
		if str(item.id).nocasecmp_to(_item_id) == 0:
			selected = _picker.item_count - 1
	if selected == 0 and not _item_id.is_empty():
		_picker.add_item(_item_id + " (missing)")
		_picker.set_item_metadata(_picker.item_count - 1, _item_id)
		selected = _picker.item_count - 1
	_picker.select(selected)


func _show_item() -> void:
	var index := _index_of(_catalogs.get("items", []), _item_id)
	_details.visible = index >= 0
	if index < 0:
		_show_effect("")
		return
	var item: Dictionary = _catalogs.items[index]
	_consumable.display(item)
	_show_effect(str(item.get("effect", "")))


func _show_effect(effect_id: String) -> void:
	if _effect_parts != null:
		_effect_holder.remove_child(_effect_parts)
		_effect_parts.queue_free()
		_effect_parts = null
	var index := _index_of(_catalogs.get("effects", []), effect_id)
	if index < 0:
		return
	_effect_parts = EffectContentFields.new(_catalogs.effects[index], false)
	_effect_parts.edited.connect(func() -> void: edited.emit())
	_effect_holder.add_child(_effect_parts)


static func _index_of(records: Array, id: String) -> int:
	if id.is_empty():
		return -1
	for index in records.size():
		var record: Variant = records[index]
		if record is Dictionary and str(record.get("id", "")).nocasecmp_to(id) == 0:
			return index
	return -1
