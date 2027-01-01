@tool
extends VBoxContainer

## A piece of furniture (Ramiro, 2027-01-01): the effect it gives as a Furniture bonus to heroes who rest in the house where it
## stands, and for how long. An item with no effect is not furniture.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EffectCatalog = preload("res://addons/rymora_content_editor/effect_catalog.gd")
const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const EFFECT := "furnitureEffect"
const SECONDS := "furnitureSeconds"

var _effect := SearchablePicker.option()
var _seconds := LineEdit.new()
var _seconds_row := VBoxContainer.new()
var _effect_id := ""


func _init() -> void:
	add_theme_constant_override("separation", 8)
	_effect.fit_to_longest_item = false
	_effect.item_selected.connect(func(index: int) -> void:
		_effect_id = str(_effect.get_item_metadata(index))
		_show_seconds()
		edited.emit()
	)
	_add_row(self, "Furniture effect", _effect)
	add_child(_seconds_row)
	_seconds.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_row(_seconds_row, "Furniture bonus duration (seconds)", _seconds)


func display(record: Dictionary) -> void:
	_effect_id = str(Files.field(record, EFFECT, ""))
	_fill_effects()
	_seconds.text = Files.number_text(Files.field(record, SECONDS))
	_show_seconds()


## Writes the fields into [param record] and returns an error text, or an empty text when they are valid.
func apply(record: Dictionary) -> String:
	if _effect_id.is_empty():
		Files.erase_field(record, EFFECT)
		Files.erase_field(record, SECONDS)
		return ""
	var seconds := Files.number(_seconds.text)
	if is_nan(seconds) or seconds <= 0.0:
		return "Enter a furniture bonus duration above zero."
	Files.set_field(record, EFFECT, _effect_id)
	Files.set_field(record, SECONDS, seconds)
	return ""


func _show_seconds() -> void:
	_seconds_row.visible = not _effect_id.is_empty()


func _fill_effects() -> void:
	_effect.clear()
	_effect.add_item("Not furniture")
	_effect.set_item_metadata(0, "")
	var effects: Array = EffectCatalog.load_summaries().effects
	effects.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(a.name, b.name))
	var selected := 0
	for effect: Dictionary in effects:
		_effect.add_item(effect.name)
		_effect.set_item_metadata(_effect.item_count - 1, effect.id)
		if str(effect.id).nocasecmp_to(_effect_id) == 0:
			selected = _effect.item_count - 1
	if selected == 0 and not _effect_id.is_empty():
		_effect.add_item(_effect_id + " (missing)")
		_effect.set_item_metadata(_effect.item_count - 1, _effect_id)
		selected = _effect.item_count - 1
	_effect.select(selected)


static func _add_row(parent: Control, title: String, control: Control) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
