@tool
extends VBoxContainer

## Item fields besides name, level and weight: the icon, the base price, what the item can be used for and, for a
## consumable, the life and Spirit Points using it restores at once, the effect it gives, how long that effect lasts and
## whether the item is an elixir.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EffectCatalog = preload("res://addons/rymora_content_editor/effect_catalog.gd")
const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const USES := {"ingredient": "Ingredient", "sellable": "Sellable", "consumable": "Consumable"}

const ICON_SIZE := 64
const ICON_FILTERS := ["*.png, *.webp, *.svg, *.jpg, *.jpeg ; Images"]

var _icon_preview := TextureRect.new()
var _icon_name := Label.new()
var _icon_clear := Button.new()
var _icon_dialog := FileDialog.new()
var _icon_path := ""
var _price := LineEdit.new()
var _uses: Dictionary = {}
var _effect_rows := VBoxContainer.new()
var _restores_life := LineEdit.new()
var _restores_spirit := LineEdit.new()
var _effect := SearchablePicker.option()
var _effect_seconds := LineEdit.new()
var _effect_id := ""
var _elixir := CheckBox.new()


func _init() -> void:
	add_theme_constant_override("separation", 8)
	_add_row("Icon", _build_icon_row())
	_price.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_row("Base price (copper)", _price)
	var flags := HBoxContainer.new()
	flags.add_theme_constant_override("separation", 16)
	for key in Files.keys_by_label(USES):
		var check := CheckBox.new()
		check.text = USES[key]
		check.toggled.connect(func(_pressed: bool) -> void:
			_show_effect_rows()
			edited.emit()
		)
		flags.add_child(check)
		_uses[key] = check
	_add_row("Uses", flags)
	_effect_rows.add_theme_constant_override("separation", 8)
	add_child(_effect_rows)
	for field: LineEdit in [_restores_life, _restores_spirit]:
		field.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_row("Restores life", _restores_life, _effect_rows)
	_add_row("Restores Spirit Points", _restores_spirit, _effect_rows)
	_effect.fit_to_longest_item = false
	_effect.item_selected.connect(func(index: int) -> void:
		_effect_id = str(_effect.get_item_metadata(index))
		edited.emit()
	)
	_effect_seconds.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_row("Effect", _effect, _effect_rows)
	_add_row("Effect duration (seconds)", _effect_seconds, _effect_rows)
	_elixir.text = "Elixir"
	_elixir.toggled.connect(func(_pressed: bool) -> void: edited.emit())
	_effect_rows.add_child(_elixir)


func display(record: Dictionary) -> void:
	var icon: Variant = record.get("icon")
	_show_icon(icon if icon is String else "")
	var price: Variant = record.get("basePrice", 0)
	_price.text = str(int(price)) if price is int or price is float else ""
	for key in _uses:
		_uses[key].set_pressed_no_signal(record.get(key, false) == true)
	_restores_life.text = _amount_text(record.get("restoresLife"))
	_restores_spirit.text = _amount_text(record.get("restoresSpiritPoints"))
	_effect_id = str(record.get("effect", ""))
	_fill_effects()
	var seconds: Variant = record.get("effectSeconds")
	_effect_seconds.text = str(seconds) if seconds is int or seconds is float else ""
	_elixir.set_pressed_no_signal(record.get("elixir", false) == true)
	_show_effect_rows()


## Writes the fields into [param record] and returns an error text, or an empty text when they are valid.
func apply(record: Dictionary) -> String:
	var price := _price.text.strip_edges()
	if not price.is_valid_int() or price.to_int() < 0:
		return "Enter a base price of zero or more."
	record["basePrice"] = price.to_int()
	if _icon_path.is_empty():
		record.erase("icon")
	else:
		record["icon"] = _icon_path
	for key in _uses:
		record[key] = _uses[key].button_pressed
	var restore_error := _apply_amount(record, "restoresLife", _restores_life, "life")
	if restore_error.is_empty():
		restore_error = _apply_amount(record, "restoresSpiritPoints", _restores_spirit, "Spirit Points")
	return restore_error if not restore_error.is_empty() else _apply_effect(record)


## Writes what a consumable restores at once; empty or zero restores nothing and is not stored.
func _apply_amount(record: Dictionary, key: String, field: LineEdit, what: String) -> String:
	var text := field.text.strip_edges()
	if not _uses.consumable.button_pressed or text.is_empty() or text == "0":
		record.erase(key)
		return ""
	if not text.is_valid_int() or text.to_int() < 0:
		return "Enter the %s restored as a whole number of zero or more." % what
	record[key] = text.to_int()
	return ""


static func _amount_text(value: Variant) -> String:
	return str(int(value)) if (value is int or value is float) and value > 0 else ""


func _apply_effect(record: Dictionary) -> String:
	if not _uses.consumable.button_pressed or _effect_id.is_empty():
		record.erase("effect")
		record.erase("effectSeconds")
		record.erase("elixir")
		return "Choose the effect the elixir gives." if _uses.consumable.button_pressed and _elixir.button_pressed else ""
	var seconds := _effect_seconds.text.strip_edges().replace(",", ".")
	if not seconds.is_valid_float() or seconds.to_float() <= 0.0:
		return "Enter an effect duration above zero."
	record["effect"] = _effect_id
	record["effectSeconds"] = seconds.to_float()
	if _elixir.button_pressed:
		record["elixir"] = true
	else:
		record.erase("elixir")
	return ""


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


func _show_effect_rows() -> void:
	_effect_rows.visible = _uses.consumable.button_pressed


func _build_icon_row() -> HBoxContainer:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	var frame := PanelContainer.new()
	frame.custom_minimum_size = Vector2(ICON_SIZE, ICON_SIZE)
	_icon_preview.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_icon_preview.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	frame.add_child(_icon_preview)
	row.add_child(frame)
	_icon_name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_icon_name.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	row.add_child(_icon_name)
	var choose := Button.new()
	choose.text = "Choose"
	choose.pressed.connect(func() -> void: _icon_dialog.popup_centered_ratio(0.6))
	row.add_child(choose)
	_icon_clear.text = "Clear"
	_icon_clear.pressed.connect(func() -> void: _change_icon(""))
	row.add_child(_icon_clear)
	_icon_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	_icon_dialog.access = FileDialog.ACCESS_RESOURCES
	_icon_dialog.filters = PackedStringArray(ICON_FILTERS)
	_icon_dialog.title = "Choose icon"
	_icon_dialog.file_selected.connect(_change_icon)
	row.add_child(_icon_dialog)
	return row


func _change_icon(path: String) -> void:
	if path == _icon_path:
		return
	_show_icon(path)
	edited.emit()


func _show_icon(path: String) -> void:
	_icon_path = path
	var exists := not path.is_empty() and ResourceLoader.exists(path)
	_icon_preview.texture = load(path) as Texture2D if exists else null
	if path.is_empty():
		_icon_name.text = "No icon"
	else:
		_icon_name.text = path.get_file() if exists else "%s (missing file)" % path.get_file()
	_icon_clear.disabled = path.is_empty()


func _add_row(title: String, control: Control, parent: Control = self) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
