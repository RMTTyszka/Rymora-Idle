extends SceneTree

const Editor = preload("res://addons/rymora_content_editor/equipment_editor.gd")
const Records = preload("res://addons/rymora_content_editor/record_editor.gd")
const Powers = preload("res://addons/rymora_content_editor/power_editor.gd")
const MapPicker = preload("res://addons/rymora_content_editor/map_picker.gd")
const TerrainConfig = preload("res://addons/rymora_content_editor/terrain_config_editor.gd")
var failed := false

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var editor = Editor.new()
	root.add_child(editor)
	var catalogs := {
		Editor.WEAPONS_PATH: {"ok": true, "source": "w", "data": [
			{"name": "Zebra", "slot": "MainHand"}, {"name": "Águia", "slot": "MainHand"}, {"name": "Abelha", "slot": "MainHand"}]},
		Editor.EQUIPMENT_PATH: {"ok": true, "source": "e", "data": []},
	}
	editor._load_catalogs(catalogs, "Zebra")
	_check(_texts(editor._list) == ["Abelha", "Águia", "Zebra"], "Equipment list sorts alphabetically with accents")
	_check(editor._selected_name() == "Zebra", "Equipment selection stays attached to the record")
	editor._on_item_selected(0)
	_check(editor._selected_name() == "Abelha", "Choosing a sorted row selects the correct equipment")
	_check(catalogs[Editor.WEAPONS_PATH].data[0].name == "Zebra", "Sorting does not change stored catalog order")

	var materials = Records.new()
	materials.configure(Records.Catalog.MATERIALS)
	root.add_child(materials)
	var snapshot := {"ok": true, "source": "x", "data": [
		{"id":"a", "name":"Zinco", "kind":"Ore", "level":2, "weight":1},
		{"id":"b", "name":"Ferro", "kind":"Ore", "level":1, "weight":1},
		{"id":"c", "name":"Âmbar", "kind":"Ore", "level":2, "weight":1},
		{"id":"d", "name":"Hide", "kind":"RawLeather", "level":1, "weight":1}]}
	materials._load_snapshot(snapshot, "a")
	_check(_texts(materials._list) == ["Ferro", "Âmbar", "Zinco"], "Materials sort by level, then name")
	_check(materials._selected_key() == "a", "Material selection stays attached to its ID")
	materials._on_record_selected(0)
	_check(materials._selected_key() == "b", "Choosing a sorted material selects the correct record")
	_check(snapshot.data[0].name == "Zinco", "Sorting does not rewrite material order")
	materials._material_tabs.current_tab = Records.MATERIAL_KINDS.keys().find("RawLeather")
	_check(_texts(materials._list) == ["Hide"], "A material tab lists only its kind")
	materials._display_record(-1)
	materials._key.text = "New hide"
	materials._level.text = "1"
	materials._weight.text = "1"
	var draft := {}
	_check(materials._apply_fields(draft).is_empty() and draft.kind == "RawLeather", "A new material takes the kind of its tab")

	var powers = Powers.new()
	root.add_child(powers)
	powers._load({"ok":true, "source":"x", "data":[{"id":"1", "name":"Zelo", "category":"Technique"},
		{"id":"2", "name":"Água", "category":"Technique"}, {"id":"3", "name":"Heal", "category":"Spell"}]}, "1")
	_check(_texts(powers._list) == ["Água", "Zelo"], "Powers sort alphabetically")
	_check(powers._selected_id() == "1", "Power selection stays attached to its ID")
	powers._categories.current_tab = Powers.CATEGORIES.keys().find("Spell")
	_check(_texts(powers._list) == ["Heal"], "A power tab lists only its category")

	var picker = MapPicker.new()
	var terrain = TerrainConfig.new(picker)
	root.add_child(terrain)
	for index in terrain._terrain_order.size():
		var source: Dictionary = terrain._terrain_snapshot.data[terrain._terrain_order[index]]
		_check(terrain._terrain_select.get_item_metadata(index) == source.type, "Sorted terrain keeps its source mapping")
	if terrain._terrain_select.item_count > 1:
		terrain._terrain_select.select(1)
		terrain._on_terrain_selected(1)
		_check(terrain._terrain_snapshot.data[terrain._terrain_index].type == terrain._selected_id(terrain._terrain_select), "Selecting a terrain opens the correct record")
	if terrain._region_select.item_count > 1:
		terrain._region_select.select(1)
		terrain._on_region_selected(1)
		_check(terrain._region_snapshot.data[terrain._region_index].id == terrain._selected_id(terrain._region_select), "Selecting a region opens the correct record")
	picker.free()
	quit(1 if failed else 0)

func _texts(list: ItemList) -> Array[String]:
	var result: Array[String] = []
	for index in list.item_count:
		result.append(list.get_item_text(index))
	return result

func _check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
