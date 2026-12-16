extends SceneTree

const Sandbox = preload("res://tools/check_sandbox.gd")

const MapEditor = preload("res://addons/rymora_content_editor/map_editor.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const ContentEditor = preload("res://addons/rymora_content_editor/content_editor.gd")
var failed := false

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	Sandbox.enter()
	var editor = MapEditor.new()
	root.add_child(editor)
	var tabs: Array[String] = []
	for child in editor._editors.get_children():
		tabs.append(child.name)
	_check(_alphabetical(tabs), "Map editor tabs are alphabetical (%s)" % ", ".join(tabs))
	var regions = editor._regions._regions
	for i in range(1, regions.size()):
		_check(not Files.name_before(str(regions[i].name), str(regions[i - 1].name)), "Regions appear alphabetically")
	var zones = editor._zones._zones
	_check(editor._zones._available and zones.size() == 20, "Hazards load")
	for i in range(1, zones.size()):
		_check(int(zones[i - 1].level) < int(zones[i].level), "Hazards appear by level")
	var palette: ItemList = editor._tiles._terrain
	for i in range(1, palette.item_count):
		_check(not Files.name_before(palette.get_item_text(i), palette.get_item_text(i - 1)), "Terrain palette appears alphabetically")
	if palette.item_count > 1:
		var saved: Dictionary = palette.get_item_metadata(1).duplicate(true)
		saved["color"] = "#123456"
		editor._tiles._on_terrain_saved(saved)
		_check(palette.get_item_metadata(1).get("color") == "#123456", "Updating a sorted terrain keeps the correct palette row")
		_check(palette.get_item_metadata(0).get("type") != saved.type, "Updating one terrain does not replace another")
	var content = ContentEditor.new()
	root.add_child(content)
	var content_tabs: Array[String] = []
	for child in content._tabs.get_children():
		content_tabs.append(child.name)
	_check(_alphabetical(content_tabs), "Content editor tabs are alphabetical (%s)" % ", ".join(content_tabs))
	_check(content._tabs.get_current_tab_control().name == "Materials", "The initial tab stays the same")
	Sandbox.leave()
	quit(1 if failed else 0)

func _alphabetical(titles: Array[String]) -> bool:
	for index in range(1, titles.size()):
		if Files.name_before(titles[index], titles[index - 1]):
			return false
	return true

func _check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
