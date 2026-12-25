@tool
extends VBoxContainer

## What using a consumable item does: the life and Spirit Points it restores at once, the effect it gives, how long that
## effect lasts and, when shown, whether the item is an elixir. The Items editor and the herb brews share it.

signal edited
signal effect_changed(effect_id: String)

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EffectCatalog = preload("res://addons/rymora_content_editor/effect_catalog.gd")
const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

var _restores_life := LineEdit.new()
var _restores_spirit := LineEdit.new()
var _effect := SearchablePicker.option()
var _effect_seconds := LineEdit.new()
var _effect_id := ""
var _elixir := CheckBox.new()


func _init(with_elixir := true) -> void:
	add_theme_constant_override("separation", 8)
	for field: LineEdit in [_restores_life, _restores_spirit, _effect_seconds]:
		field.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_row("Restores life", _restores_life)
	_add_row("Restores Spirit Points", _restores_spirit)
	_effect.fit_to_longest_item = false
	_effect.item_selected.connect(func(index: int) -> void:
		_effect_id = str(_effect.get_item_metadata(index))
		effect_changed.emit(_effect_id)
		edited.emit()
	)
	_add_row("Effect", _effect)
	_add_row("Effect duration (seconds)", _effect_seconds)
	_elixir.text = "Elixir"
	_elixir.visible = with_elixir
	_elixir.toggled.connect(func(_pressed: bool) -> void: edited.emit())
	add_child(_elixir)


func display(record: Dictionary) -> void:
	_restores_life.text = _amount_text(record.get("restoresLife"))
	_restores_spirit.text = _amount_text(record.get("restoresSpiritPoints"))
	_effect_id = str(record.get("effect", ""))
	_fill_effects()
	var seconds: Variant = record.get("effectSeconds")
	_effect_seconds.text = str(seconds) if seconds is int or seconds is float else ""
	_elixir.set_pressed_no_signal(record.get("elixir", false) == true)


func effect_id() -> String:
	return _effect_id


## Writes the fields into [param record] and returns an error text, or an empty text when they are valid.
func apply(record: Dictionary) -> String:
	var error := _apply_amount(record, "restoresLife", _restores_life, "life")
	if error.is_empty():
		error = _apply_amount(record, "restoresSpiritPoints", _restores_spirit, "Spirit Points")
	return error if not error.is_empty() else _apply_effect(record)


## Takes away everything a consumable carries, for an item that is no longer one.
static func clear(record: Dictionary) -> void:
	for key in ["restoresLife", "restoresSpiritPoints", "effect", "effectSeconds", "elixir"]:
		record.erase(key)


## Empty or zero restores nothing and is not stored.
static func _apply_amount(record: Dictionary, key: String, field: LineEdit, what: String) -> String:
	var text := field.text.strip_edges()
	if text.is_empty() or text == "0":
		record.erase(key)
		return ""
	if not text.is_valid_int() or text.to_int() < 0:
		return "Enter the %s restored as a whole number of zero or more." % what
	record[key] = text.to_int()
	return ""


func _apply_effect(record: Dictionary) -> String:
	if _effect_id.is_empty():
		record.erase("effect")
		record.erase("effectSeconds")
		record.erase("elixir")
		return "Choose the effect the elixir gives." if _elixir.visible and _elixir.button_pressed else ""
	var seconds := _effect_seconds.text.strip_edges().replace(",", ".")
	if not seconds.is_valid_float() or seconds.to_float() <= 0.0:
		return "Enter an effect duration above zero."
	record["effect"] = _effect_id
	record["effectSeconds"] = seconds.to_float()
	if _elixir.visible:
		if _elixir.button_pressed:
			record["elixir"] = true
		else:
			record.erase("elixir")
	return ""


static func _amount_text(value: Variant) -> String:
	return str(int(value)) if (value is int or value is float) and value > 0 else ""


func _fill_effects() -> void:
	_effect.clear()
	_effect.add_item("None")
	_effect.set_item_metadata(0, "")
	var catalog := EffectCatalog.load_summaries()
	var effects: Array = catalog.effects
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


func _add_row(title: String, control: Control) -> void:
	var label := Label.new()
	label.text = title
	add_child(label)
	add_child(control)
