@tool
extends Button

const SCRIPT_PATH := "res://src/Godot/Presentation/searchable_picker.gd"
const MAX_VISIBLE_ROWS := 7
const MIN_FIELD_WIDTH := 120
const ACCENTS := {
	"a": "áàâãäå", "e": "éèêë", "i": "íìîï", "o": "óòôõö", "u": "úùûü", "c": "ç", "n": "ñ",
}

var _field: LineEdit
var _source: PopupMenu
var _option: OptionButton
var _overlay: CanvasLayer
var _panel: PanelContainer
var _results: ItemList
var _query := ""
var _sync_pending := false


static func option() -> OptionButton:
	var picker := OptionButton.new()
	picker.set_script(load(SCRIPT_PATH))
	return picker


static func menu() -> MenuButton:
	var picker := MenuButton.new()
	picker.set_script(load(SCRIPT_PATH))
	return picker


func _ready() -> void:
	var native_button: Variant = self
	_option = native_button as OptionButton
	_source = call("get_popup") as PopupMenu
	if _option != null:
		_option.fit_to_longest_item = false
	# Keep the native selection, metadata, and signals available to existing callers.
	self_modulate.a = 0.0
	focus_mode = Control.FOCUS_NONE
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	set_process(false)
	set_process_input(false)

	_field = LineEdit.new()
	_field.name = "ValueField"
	_field.clear_button_enabled = true
	if _option == null:
		_field.placeholder_text = text
	add_child(_field)
	_field.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var field_minimum := _field.get_combined_minimum_size()
	custom_minimum_size = custom_minimum_size.max(Vector2(maxf(MIN_FIELD_WIDTH, field_minimum.x), field_minimum.y))

	_field.focus_entered.connect(_open)
	_field.focus_exited.connect(func() -> void: _close_if_unfocused.call_deferred())
	_field.gui_input.connect(func(event: InputEvent) -> void:
		if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
			_open()
	)
	_field.text_changed.connect(_filter)
	_source.menu_changed.connect(_queue_sync)
	draw.connect(_queue_sync)
	visibility_changed.connect(func() -> void:
		if not is_visible_in_tree():
			_close()
	)
	_sync()


func _exit_tree() -> void:
	if is_instance_valid(_overlay):
		_overlay.queue_free()
	_overlay = null


func _input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index in [MOUSE_BUTTON_LEFT, MOUSE_BUTTON_RIGHT]:
		if not _field_bounds().has_point(event.position) and not _panel.get_global_rect().has_point(event.position):
			_close()
		return
	if not _field.has_focus():
		return
	if event.is_action_pressed("ui_cancel"):
		_close()
	elif event.is_action_pressed("ui_down", true):
		_move_selection(1)
	elif event.is_action_pressed("ui_up", true):
		_move_selection(-1)
	elif _is_accept(event):
		var selected := _results.get_selected_items()
		if not selected.is_empty():
			_choose(selected[0])
	else:
		return
	get_viewport().set_input_as_handled()


func _is_accept(event: InputEvent) -> bool:
	if event is InputEventKey:
		return event.pressed and not event.echo and event.keycode in [KEY_ENTER, KEY_KP_ENTER]
	return event is InputEventJoypadButton and event.is_action_pressed("ui_accept")


func _process(_delta: float) -> void:
	_position_results()


func _open() -> void:
	if disabled or not is_visible_in_tree() or _is_open():
		return
	_build_overlay()
	_query = ""
	_fill_results(_option.selected if _option != null else -1)
	_position_results()
	_panel.show()
	set_process(true)
	set_process_input(true)
	_select_current_text.call_deferred()


func _select_current_text() -> void:
	if _is_open() and _query.is_empty():
		_field.select_all()


func _close() -> void:
	if not _is_open():
		return
	_panel.hide()
	set_process(false)
	set_process_input(false)
	_show_current_value()


func _close_if_unfocused() -> void:
	if is_instance_valid(_field) and not _field.has_focus():
		_close()


func _is_open() -> bool:
	return is_instance_valid(_panel) and _panel.visible


func _filter(value: String) -> void:
	if not _is_open():
		_open()
	if _is_open():
		_query = value
		_fill_results()
		_position_results()


func _queue_sync() -> void:
	if _sync_pending or not is_inside_tree():
		return
	_sync_pending = true
	_sync.call_deferred()


func _sync() -> void:
	_sync_pending = false
	if disabled:
		_close()
	_field.editable = not disabled
	if _is_open():
		var selected := _results.get_selected_items()
		_fill_results(int(_results.get_item_metadata(selected[0])) if not selected.is_empty() else -1)
	else:
		_show_current_value()


func _show_current_value() -> void:
	var value := ""
	if _option != null:
		var index := _option.selected
		if index >= 0 and index < _source.item_count and not _source.is_item_disabled(index):
			value = _source.get_item_text(index)
	else:
		var checked := PackedStringArray()
		for index in _source.item_count:
			if _source.is_item_checked(index):
				checked.append(_source.get_item_text(index))
		value = ", ".join(checked)
	if _field.text != value:
		_field.text = value


func _build_overlay() -> void:
	if is_instance_valid(_overlay):
		return
	_overlay = CanvasLayer.new()
	_overlay.layer = 120
	_panel = PanelContainer.new()
	_panel.hide()
	_panel.mouse_filter = Control.MOUSE_FILTER_STOP
	_panel.add_theme_stylebox_override("panel", get_theme_stylebox("panel", "PopupMenu"))
	_overlay.add_child(_panel)

	_results = ItemList.new()
	_results.focus_mode = Control.FOCUS_NONE
	_results.add_theme_font_override("font", get_theme_font("font", "PopupMenu"))
	_results.add_theme_font_size_override("font_size", get_theme_font_size("font_size", "PopupMenu"))
	_results.add_theme_constant_override("v_separation", 6)
	_results.add_theme_constant_override("icon_margin", 8)
	_results.item_clicked.connect(func(index: int, _position: Vector2, button: int) -> void:
		if button == MOUSE_BUTTON_LEFT:
			_choose(index)
	)
	_panel.add_child(_results)
	get_viewport().add_child(_overlay)


func _fill_results(preferred_index: int = -1) -> void:
	var terms := _normalized(_query).split(" ", false)
	_results.clear()
	var preferred_row := -1
	for index in _source.item_count:
		if _source.is_item_separator(index) or _source.is_item_disabled(index):
			continue
		var label := _source.get_item_text(index)
		if not terms.is_empty() and not _matches(label, terms):
			continue
		var icon := _source.get_item_icon(index)
		if _option == null and _source.is_item_checkable(index):
			icon = get_theme_icon("checked" if _source.is_item_checked(index) else "unchecked", "PopupMenu")
		var row := _results.add_item(label, icon)
		_results.set_item_metadata(row, index)
		if index == preferred_index:
			preferred_row = row
	if _results.item_count == 0:
		_results.add_item("No matches", null, false)
		return
	var selected_row := maxi(preferred_row, 0)
	_results.select(selected_row)
	_results.ensure_current_is_visible()


func _move_selection(direction: int) -> void:
	var selected := _results.get_selected_items()
	if selected.is_empty():
		return
	var next := clampi(selected[0] + direction, 0, _results.item_count - 1)
	_results.select(next)
	_results.ensure_current_is_visible()


func _choose(row: int) -> void:
	if not _results.is_item_selectable(row):
		return
	var index := int(_results.get_item_metadata(row))
	if index < 0 or index >= _source.item_count or _source.is_item_disabled(index):
		return
	if _option != null:
		if _option.selected != index or _option.allow_reselect:
			_option.select(index)
			_option.item_selected.emit(index)
		_close()
	else:
		_source.index_pressed.emit(index)
		_fill_results(index)


func _field_bounds() -> Rect2:
	return _field.get_global_transform_with_canvas() * Rect2(Vector2.ZERO, _field.size)


func _position_results() -> void:
	var bounds := _field_bounds()
	var viewport := get_viewport().get_visible_rect()
	var results_style := _results.get_theme_stylebox("panel")
	var popup_style := _panel.get_theme_stylebox("panel")
	var desired_height := results_style.get_minimum_size().y + popup_style.get_minimum_size().y
	var horizontal_scroll := _results.get_h_scroll_bar()
	if horizontal_scroll.visible:
		desired_height += horizontal_scroll.get_combined_minimum_size().y
	var font := _results.get_theme_font("font")
	var text_height := ceilf(font.get_height(_results.get_theme_font_size("font_size")))
	var separation := _results.get_theme_constant("v_separation")
	var preferred_below := desired_height
	for index in mini(MAX_VISIBLE_ROWS, _results.item_count):
		var icon := _results.get_item_icon(index)
		var icon_height := icon.get_height() * _results.icon_scale if icon != null else 0.0
		desired_height += maxf(text_height, icon_height) + separation
		if index < 3:
			preferred_below = desired_height
	var below := maxf(0, viewport.end.y - bounds.end.y)
	var above := maxf(0, bounds.position.y - viewport.position.y)
	var open_below := below >= preferred_below or below >= above
	var height := minf(desired_height, below if open_below else above)
	var width := minf(maxf(bounds.size.x, MIN_FIELD_WIDTH), viewport.size.x)
	_panel.position = Vector2(clampf(bounds.position.x, viewport.position.x, viewport.end.x - width),
		bounds.end.y if open_below else bounds.position.y - height)
	_panel.size = Vector2(width, height)


static func _matches(label: String, terms: PackedStringArray) -> bool:
	var normalized := _normalized(label)
	for term in terms:
		if not normalized.contains(term):
			return false
	return true


static func _normalized(value: String) -> String:
	var normalized := value.to_lower()
	for letter in ACCENTS:
		for variant in ACCENTS[letter]:
			normalized = normalized.replace(variant, letter)
	return normalized
