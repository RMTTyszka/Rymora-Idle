@tool
extends VBoxContainer

signal terrain_saved(terrain: Dictionary)
signal terrain_previewed(terrain: Dictionary)

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const TerrainAtlas = preload("res://addons/rymora_content_editor/terrain_atlas.gd")
const EncounterListFields = preload("res://addons/rymora_content_editor/encounter_list_fields.gd")
const TerrainSpriteFields = preload("res://addons/rymora_content_editor/terrain_sprite_fields.gd")
const TamableCreatureFields = preload("res://addons/rymora_content_editor/tamable_creature_fields.gd")
const TERRAIN := "res://assets/data/world/terrain_tiles.json"

var _map: MapPicker
var _terrain_snapshot := {}
var _terrain_index := -1
var _terrain_order: Array[int] = []
var _loading := false
var _terrain_dirty := false
var _encounters_dirty := false
var _auto_save := preload("res://addons/rymora_content_editor/auto_save.gd").new(_save_pending)
var _terrain_select := OptionButton.new()
var _terrain_title := Label.new()
var _speed := LineEdit.new()
var _modifier := LineEdit.new()
var _color := ColorPickerButton.new()
var _walkable := CheckBox.new()
var _mining := CheckBox.new()
var _woodcutting := CheckBox.new()
var _hunting := CheckBox.new()
var _fishing := CheckBox.new()
var _prospecting := CheckBox.new()
var _sprite_fields := TerrainSpriteFields.new()
var _tamable_fields := TamableCreatureFields.new()
var _encounter_fields := EncounterListFields.new()
var _status := Label.new()


func _init(map: MapPicker) -> void:
	_map = map


func _ready() -> void:
	add_child(_auto_save)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	add_child(scroll)
	var form := VBoxContainer.new()
	form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	form.add_theme_constant_override("separation", 8)
	scroll.add_child(form)
	form.add_child(_terrain_title)
	form.add_child(_terrain_select)
	_terrain_select.hide()
	_terrain_select.item_selected.connect(_on_terrain_selected)
	_add_label(form, "Movement speed (%)")
	form.add_child(_speed)
	_speed.text_changed.connect(func(_text: String) -> void: _mark_terrain_dirty())
	_add_label(form, "Encounter chance modifier")
	form.add_child(_modifier)
	_modifier.text_changed.connect(func(_text: String) -> void: _mark_terrain_dirty())
	_add_label(form, "Map color")
	form.add_child(_color)
	_color.color_changed.connect(_on_color_changed)
	_walkable.text = "Allows movement"
	form.add_child(_walkable)
	_walkable.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_mining.text = "Allows mining"
	form.add_child(_mining)
	_mining.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_woodcutting.text = "Allows woodcutting"
	form.add_child(_woodcutting)
	_woodcutting.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_hunting.text = "Allows hunting"
	form.add_child(_hunting)
	_hunting.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_fishing.text = "Allows fishing"
	form.add_child(_fishing)
	_fishing.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_prospecting.text = "Allows prospecting"
	form.add_child(_prospecting)
	_prospecting.toggled.connect(func(_value: bool) -> void: _mark_terrain_dirty())
	_add_label(form, "Tamable creatures")
	_tamable_fields.edited.connect(_mark_terrain_dirty)
	form.add_child(_tamable_fields)
	_sprite_fields.edited.connect(_mark_terrain_dirty)
	form.add_child(_sprite_fields)
	_add_button(form, "Discard terrain changes", _discard_terrain)
	form.add_child(HSeparator.new())
	_add_label(form, "Default encounters")
	_encounter_fields.changed.connect(_mark_encounters_dirty)
	form.add_child(_encounter_fields)
	_add_button(form, "Discard encounter changes", _discard_encounters)
	_add_button(form, "Reload catalogs", reload_data)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	form.add_child(_status)
	reload_data()


func reload_data() -> void:
	if not is_node_ready(): return
	_auto_save.flush()
	if _terrain_dirty or _encounters_dirty:
		return
	var result := Files.read_array(TERRAIN)
	if not result.ok:
		_status.text = result.error
		return
	var catalog_error := _encounter_fields.reload_catalog()
	if catalog_error.is_empty():
		catalog_error = _tamable_fields.reload_catalog()
	if not catalog_error.is_empty():
		_status.text = catalog_error
		return
	var previous_terrain := _selected_id(_terrain_select)
	_terrain_snapshot = result
	_loading = true
	_terrain_select.clear()
	_terrain_order.clear()
	for index in _terrain_snapshot.data.size():
		_terrain_order.append(index)
	_terrain_order.sort_custom(func(a: int, b: int) -> bool: return Files.name_before(MapPicker.terrain_label(str(_terrain_snapshot.data[a].type)), MapPicker.terrain_label(str(_terrain_snapshot.data[b].type))))
	for index in _terrain_order:
		var entry: Dictionary = _terrain_snapshot.data[index]
		_add_choice(_terrain_select, MapPicker.terrain_label(str(entry.type)), str(entry.type), previous_terrain)
	_terrain_index = _terrain_order[_terrain_select.selected] if _terrain_select.selected >= 0 else -1
	_loading = false
	_show_terrain()
	_show_encounters()
	_status.text = "Settings loaded."


func _add_choice(option: OptionButton, title: String, id: String, selected: String) -> void:
	option.add_item(title)
	option.set_item_metadata(option.item_count - 1, id)
	if id == selected: option.select(option.item_count - 1)


func _selected_id(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option.selected >= 0 else ""


func _on_terrain_selected(index: int) -> void:
	_auto_save.flush()
	if _terrain_dirty or _encounters_dirty:
		_terrain_select.select(_terrain_order.find(_terrain_index))
		return
	_terrain_index = _terrain_order[index]
	_show_terrain()
	_show_encounters()


func select_terrain(id: String) -> bool:
	if _selected_id(_terrain_select) == id: return true
	_auto_save.flush()
	if _terrain_dirty or _encounters_dirty:
		return false
	for index in _terrain_select.item_count:
		if str(_terrain_select.get_item_metadata(index)) == id:
			_terrain_select.select(index)
			_on_terrain_selected(index)
			return true
	return false


func selected_terrain_id() -> String:
	return _selected_id(_terrain_select)


func _show_terrain() -> void:
	if _terrain_index < 0 or _terrain_index >= _terrain_snapshot.data.size(): return
	var entry: Dictionary = _terrain_snapshot.data[_terrain_index]
	_loading = true
	_terrain_title.text = "Settings · %s" % MapPicker.terrain_label(str(entry.type))
	_speed.text = str(entry.get("moveSpeed", 0))
	_modifier.text = str(int(entry.get("encounterRateModifier", 0)))
	_color.color = Color.from_string(str(entry.get("color", "")), Color.DIM_GRAY)
	_walkable.button_pressed = bool(entry.get("isWalkable", false))
	_mining.button_pressed = bool(entry.get("allowsMining", false))
	_woodcutting.button_pressed = bool(entry.get("allowsWoodcutting", false))
	_hunting.button_pressed = bool(entry.get("allowsHunting", false))
	_fishing.button_pressed = bool(entry.get("allowsFishing", false))
	_prospecting.button_pressed = bool(entry.get("allowsProspecting", false))
	_tamable_fields.show_creatures(entry.get(TamableCreatureFields.FIELD), entry.get(TamableCreatureFields.CHANCES_FIELD))
	_sprite_fields.show_sprites(entry.get("sprites"))
	_loading = false


func _show_encounters() -> void:
	if _terrain_index < 0 or _terrain_index >= _terrain_snapshot.data.size(): return
	var entry: Dictionary = _terrain_snapshot.data[_terrain_index]
	_encounter_fields.show_encounters(entry.get("encounters"), entry.get("encounterChances"))


func _on_color_changed(value: Color) -> void:
	if _loading or _terrain_index < 0: return
	_mark_terrain_dirty()
	var preview: Dictionary = _terrain_snapshot.data[_terrain_index].duplicate()
	preview.color = "#" + value.to_html(false)
	terrain_previewed.emit(preview)


func _mark_terrain_dirty() -> void:
	if not _loading:
		_terrain_dirty = true
		_auto_save.start()


func _mark_encounters_dirty() -> void:
	if not _loading:
		_encounters_dirty = true
		_auto_save.start()


func _discard_terrain() -> void:
	_terrain_dirty = false
	_show_terrain()
	if _terrain_index >= 0: terrain_previewed.emit(_terrain_snapshot.data[_terrain_index])
	_status.text = "Terrain changes discarded."
	if not _encounters_dirty:
		_auto_save.stop()


func _discard_encounters() -> void:
	_encounters_dirty = false
	_show_encounters()
	_status.text = "Encounter changes discarded."
	if not _terrain_dirty:
		_auto_save.stop()


func _save_pending() -> void:
	if _terrain_dirty:
		_save_terrain()
	var terrain_error := _status.text if _terrain_dirty else ""
	if _encounters_dirty:
		_save_encounters()
	if not terrain_error.is_empty() and not _encounters_dirty:
		_status.text = terrain_error


func _save_terrain() -> void:
	if _terrain_index < 0: return
	var speed := _speed.text.strip_edges().replace(",", ".")
	var modifier := _modifier.text.strip_edges()
	if not speed.is_valid_float() or not is_finite(speed.to_float()) or speed.to_float() < 0 or speed.to_float() > 3.4e38 or (_walkable.button_pressed and speed.to_float() < 1.4e-45):
		_status.text = "Enter a valid speed; walkable terrain needs a speed greater than zero."
		return
	if not modifier.is_valid_int() or modifier.to_int() < -2147483648 or modifier.to_int() > 2147483647:
		_status.text = "Enter a valid whole-number modifier."
		return
	var sprites := _sprite_fields.stored_sprites()
	if not sprites.error.is_empty():
		_status.text = sprites.error
		return
	var tamable: Dictionary = _tamable_fields.validated()
	if not tamable.ok:
		_status.text = tamable.error
		return
	var terrain: Dictionary = _terrain_snapshot.data[_terrain_index]
	for cell in _map.used_cells():
		var info: Dictionary = _map.cell_info(cell)
		if str(info.terrain.get("type", "")) != str(terrain.type) or info.place.is_empty(): continue
		if not _walkable.button_pressed:
			_status.text = "Place %s at (%d, %d) uses this terrain and would become incompatible." % [info.place.name, cell.x, cell.y]
			return
	var updated: Array = _terrain_snapshot.data.duplicate(true)
	var entry: Dictionary = updated[_terrain_index]
	entry.moveSpeed = speed.to_float()
	entry.encounterRateModifier = modifier.to_int()
	entry.color = "#" + _color.color.to_html(false)
	entry.isWalkable = _walkable.button_pressed
	entry.allowsMining = _mining.button_pressed
	entry.allowsWoodcutting = _woodcutting.button_pressed
	entry.allowsHunting = _hunting.button_pressed
	entry.allowsFishing = _fishing.button_pressed
	entry.allowsProspecting = _prospecting.button_pressed
	TamableCreatureFields.store(entry, tamable)
	entry.erase("woodcuttingMaterial")
	if sprites.sprites.is_empty():
		entry.erase("sprites")
	else:
		entry.sprites = sprites.sprites
	var error := Files.save_array(TERRAIN, updated, _terrain_snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_terrain_snapshot = Files.read_array(TERRAIN)
	_terrain_dirty = false
	var atlas_error := TerrainAtlas.sync(_terrain_snapshot.data)
	_status.text = "Terrain saved." if atlas_error.is_empty() else "Terrain saved, but the atlas wasn't updated: " + atlas_error
	terrain_saved.emit(_terrain_snapshot.data[_terrain_index])


func _save_encounters() -> void:
	if _terrain_index < 0: return
	var validation: Dictionary = _encounter_fields.validated()
	if not validation.ok:
		_status.text = validation.error
		return
	var updated: Array = _terrain_snapshot.data.duplicate(true)
	EncounterListFields.store(updated[_terrain_index], validation)
	var error := Files.save_array(TERRAIN, updated, _terrain_snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_terrain_snapshot = Files.read_array(TERRAIN)
	_encounters_dirty = false
	_status.text = "Terrain encounters saved."
	terrain_saved.emit(_terrain_snapshot.data[_terrain_index])


func _add_label(parent: Control, text: String) -> Label:
	var label := Label.new()
	label.text = text
	parent.add_child(label)
	return label


func _add_button(parent: Control, text: String, action: Callable) -> void:
	var button := Button.new()
	button.text = text
	button.pressed.connect(action)
	parent.add_child(button)
