@tool
extends VBoxContainer

signal painting_changed(enabled: bool)
signal region_changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const REGIONS := "res://assets/data/world/regions.json"
const OVERRIDES := "res://assets/data/world/region_overrides.json"

var _map: Control
var _regions: Array = []
var _snapshot := {}
var _list := ItemList.new()
var _paint := CheckButton.new()
var _status := Label.new()


func _init(map: Control) -> void:
	_map = map


func _ready() -> void:
	_list.custom_minimum_size.y = 150
	_list.item_selected.connect(_on_region_selected)
	add_child(_list)
	_paint.text = "Pintar região selecionada"
	_paint.toggled.connect(func(enabled: bool) -> void: painting_changed.emit(enabled))
	add_child(_paint)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	add_child(_status)
	reload_data()


func reload_data() -> void:
	var catalog := Files.read_array(REGIONS)
	_snapshot = Files.read_array(OVERRIDES)
	if not catalog.ok or not _snapshot.ok:
		_status.text = catalog.error if not catalog.ok else _snapshot.error
		_paint.disabled = true
		_map.set_highlighted_region("")
		return
	var previous := selected_region_id()
	_regions = catalog.data
	_list.clear()
	for region in _regions:
		_list.add_item(str(region.get("name", "")))
	if not _regions.is_empty():
		var index := 0
		for i in _regions.size():
			if str(_regions[i].get("id", "")) == previous:
				index = i
				break
		_list.select(index)
		_on_region_selected(index)
	else:
		_map.set_highlighted_region("")
	_paint.disabled = _regions.is_empty()


func selected_region_id() -> String:
	var selected := _list.get_selected_items()
	return str(_regions[selected[0]].get("id", "")) if not selected.is_empty() and selected[0] < _regions.size() else ""


func _on_region_selected(index: int) -> void:
	_map.set_highlighted_region(str(_regions[index].get("id", "")) if index >= 0 and index < _regions.size() else "")


func paint_cell(cell: Vector2i) -> void:
	if not _paint.button_pressed or _list.get_selected_items().is_empty(): return
	var region: Dictionary = _regions[_list.get_selected_items()[0]]
	var info: Dictionary = _map.cell_info(cell)
	if info.is_empty(): return
	var place: Dictionary = info.place
	if region.get("isSafeSpot", false) and MapPicker.has_custom_entries(place, ["travelEncounterIds", "explorationEncounterIds", "encounterIds"]):
		_status.text = "O lugar tem encontros próprios. Remova-os antes de definir uma região segura."
		return
	var updated: Array = _snapshot.data.duplicate(true)
	for index in range(updated.size() - 1, -1, -1):
		if int(updated[index].x) == cell.x and int(updated[index].y) == cell.y: updated.remove_at(index)
	updated.append({"x": cell.x, "y": cell.y, "region": region.id})
	var error := Files.save_array(OVERRIDES, updated, _snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_snapshot = Files.read_array(OVERRIDES)
	_map.set_cell_region(cell, region)
	_status.text = "Região aplicada em (%d, %d)." % [cell.x, cell.y]
	region_changed.emit()


func stop_painting() -> void:
	_paint.button_pressed = false


func regions() -> Array:
	return _regions
