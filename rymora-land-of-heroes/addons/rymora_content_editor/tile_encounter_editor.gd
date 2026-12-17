@tool
extends VBoxContainer

## Edits the encounters of one specific map tile, picked by clicking it on the map.

signal tile_encounters_changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const EncounterListFields = preload("res://addons/rymora_content_editor/encounter_list_fields.gd")
const TILE_ENCOUNTERS := "res://assets/data/world/tile_encounters.json"

var _map: MapPicker
var _snapshot := {}
var _cell: Variant = null
var _dirty := false
var _title := Label.new()
var _share := LineEdit.new()
var _form := VBoxContainer.new()
var _encounters := EncounterListFields.new()
var _auto_save := preload("res://addons/rymora_content_editor/auto_save.gd").new(_save_tile)
var _discard := Button.new()
var _status := Label.new()


func _init(map: MapPicker) -> void:
	_map = map


func _ready() -> void:
	add_child(_auto_save)
	add_theme_constant_override("separation", 8)
	var toolbar := HBoxContainer.new()
	add_child(toolbar)
	_title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	toolbar.add_child(_title)
	_discard.text = "Discard"
	_discard.pressed.connect(_discard_changes)
	toolbar.add_child(_discard)
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	add_child(scroll)
	_form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_form.add_theme_constant_override("separation", 6)
	scroll.add_child(_form)
	var share_label := Label.new()
	share_label.text = "Chance %"
	_form.add_child(share_label)
	_share.text_changed.connect(func(_text: String) -> void: _set_dirty(true))
	_form.add_child(_share)
	var encounters_label := Label.new()
	encounters_label.text = "Encounters"
	_form.add_child(encounters_label)
	_encounters.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_encounters.changed.connect(func() -> void: _set_dirty(true))
	_form.add_child(_encounters)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_status)
	reload_data()


func reload_data() -> void:
	var fresh := Files.read_array(TILE_ENCOUNTERS)
	if _dirty and (not fresh.ok or fresh.source != _snapshot.source):
		_status.text = "Tile encounters changed on disk. The form was kept."
		return
	_snapshot = fresh
	var error := _encounters.reload_catalog()
	if not _snapshot.ok or not error.is_empty():
		_status.text = _snapshot.error if not _snapshot.ok else error
	if not _dirty:
		_show_cell()


## Whether there are edits that selecting another tile would lose.
func has_pending_changes() -> bool:
	return _dirty


## Opens the encounters of [param cell]. Returns false when unsaved edits of the current tile stop the switch.
func select_cell(cell: Vector2i) -> bool:
	if cell == _cell:
		return true
	_auto_save.flush()
	if _dirty:
		return false
	_cell = cell
	_show_cell()
	return true


func _show_cell() -> void:
	var has_cell: bool = _cell is Vector2i and not _map.cell_info(_cell).is_empty()
	_form.visible = has_cell
	if not has_cell:
		_title.text = "Select a tile on the map"
		_discard.disabled = true
		return
	var entry := _entry_at(_cell)
	_title.text = "Tile (%d, %d)" % [_cell.x, _cell.y]
	_share.text = str(entry.get("chance", ""))
	_encounters.show_encounters(entry.get("encounters"), entry.get("encounterChances"))
	_status.text = ""
	_set_dirty(false)


func _set_dirty(value: bool) -> void:
	_dirty = value
	_discard.disabled = not value
	if value:
		_auto_save.start()
	else:
		_auto_save.stop()


func _discard_changes() -> void:
	_set_dirty(false)
	reload_data()


func _entry_at(cell: Vector2i) -> Dictionary:
	for entry in _snapshot.get("data", []):
		if int(entry.get("x", -1)) == cell.x and int(entry.get("y", -1)) == cell.y:
			return entry
	return {}


func _save_tile() -> void:
	if not _dirty or not _snapshot.get("ok", false) or not _cell is Vector2i:
		return
	var validation: Dictionary = _encounters.validated()
	if not validation.ok:
		_status.text = validation.error
		return
	var updated: Array = _snapshot.data.filter(func(entry: Dictionary) -> bool:
		return int(entry.get("x", -1)) != _cell.x or int(entry.get("y", -1)) != _cell.y)
	var share := _share.text.strip_edges().replace(",", ".")
	if not validation.encounters.is_empty() and (not share.is_valid_float() or share.to_float() <= 0.0 or share.to_float() > 100.0):
		_status.text = "Enter a chance between 0 and 100."
		return
	if not validation.encounters.is_empty():
		var entry := {"x": _cell.x, "y": _cell.y, "chance": share.to_float()}
		EncounterListFields.store(entry, validation)
		updated.append(entry)
	var error := Files.save_array(TILE_ENCOUNTERS, updated, _snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_snapshot = Files.read_array(TILE_ENCOUNTERS)
	_set_dirty(false)
	_status.text = "Tile encounters saved."
	tile_encounters_changed.emit()
