extends SceneTree

const MapEditor = preload("res://addons/rymora_content_editor/map_editor.gd")
var failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var editor = MapEditor.new()
	root.add_child(editor)
	await process_frame
	var sliders := {}
	for layer in ["Terrain", "Hazard", "Region"]:
		var slider := editor.find_child("%sOpacity" % layer, true, false) as HSlider
		_check(slider != null, "%s opacity slider exists" % layer)
		sliders[layer.to_lower()] = slider
	if failed:
		quit(1)
		return
	for tab in editor._editors.get_tab_count():
		editor._editors.current_tab = tab
		for layer in sliders:
			_check(sliders[layer].is_visible_in_tree(), "%s slider stays visible on every tab" % layer)
	sliders.region.value = 0
	sliders.hazard.value = 40
	_check(is_equal_approx(editor._map.layer_opacity("hazard"), 0.4), "Hazard slider changes only hazard")
	_check(is_equal_approx(editor._map.layer_opacity("terrain"), 1.0), "Terrain opacity unchanged by hazard slider")
	_check(is_equal_approx(editor._map.layer_opacity("region"), 0.0), "Region opacity unchanged by hazard slider")
	sliders.region.value = 75
	sliders.terrain.value = 20
	_check(is_equal_approx(editor._map.layer_opacity("region"), 0.75), "Region slider changes region")
	_check(is_equal_approx(editor._map.layer_opacity("terrain"), 0.2), "Terrain slider changes terrain")
	_check(is_equal_approx(editor._map.layer_opacity("hazard"), 0.4), "Hazard keeps its value")
	sliders.region.value = 0
	editor._editors.current_tab = editor._editors.get_tab_idx_from_control(editor._regions)
	_check(is_equal_approx(editor._map.layer_opacity("region"), 1.0), "Regions tab reveals a hidden region layer")
	print("map_opacity_check ", "FAILED" if failed else "OK")
	quit(1 if failed else 0)


func _check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error("FAIL: " + message)
		print("FAIL: ", message)
