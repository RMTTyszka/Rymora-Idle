extends SceneTree

const Records = preload("res://addons/rymora_content_editor/record_editor.gd")
var failed := false

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var materials = Records.new()
	materials.configure(Records.Catalog.MATERIALS)
	root.add_child(materials)
	materials._load_snapshot({"ok": true, "source": "x", "data": [
		{"id": "a", "name": "Primordial Iron", "kind": "Ore", "level": 1, "weight": 3},
		{"id": "b", "name": "Dire Oak", "kind": "Wood", "level": 1, "weight": 4, "color": "Dark Brown", "element": "Physical"},
		{"id": "c", "name": "Wild Fern", "kind": "Herb", "level": 3, "weight": 0, "color": "Light Green",
			"terrains": ["DenseForest", "Forest"]}]}, "a")
	var fields = materials._material_fields
	_check(not fields._color_row.visible and not fields._element_row.visible and not fields._terrain_row.visible,
		"Ores show no color, element or terrains")

	_select_tab(materials, "Wood")
	_check(fields._color_row.visible and fields._element_row.visible and not fields._terrain_row.visible,
		"Woods show color and element")
	_check(fields._color.text == "Dark Brown" and str(fields._element.get_item_metadata(fields._element.selected)) == "Physical", "A wood displays its color and element")
	fields._element.select(_element_index(fields, "Fire"))
	var wood := {"terrains": ["Plain"]}
	materials._key.text = "Dire Oak"
	_check(materials._apply_fields(wood).is_empty() and wood.element == "Fire" and not wood.has("terrains"),
		"Saving a wood stores its element and drops terrains")

	_select_tab(materials, "Herb")
	_check(fields._color_row.visible and not fields._element_row.visible and fields._terrain_row.visible,
		"Herbs show color and terrains")
	_check(fields._terrains.Forest.button_pressed and fields._terrains.DenseForest.button_pressed
		and not fields._terrains.Plain.button_pressed, "An herb displays its terrains")
	fields._terrains.Plain.button_pressed = true
	fields._color.text = ""
	var herb := {"color": "Light Green", "element": "Fire"}
	materials._key.text = "Wild Fern"
	_check(materials._apply_fields(herb).is_empty() and herb.terrains == ["DenseForest", "Forest", "Plain"]
		and not herb.has("color") and not herb.has("element"), "Saving an herb stores its terrains and drops empty fields")
	quit(1 if failed else 0)

func _select_tab(materials, kind: String) -> void:
	materials._dirty = false
	materials._material_tabs.current_tab = Records.MATERIAL_KINDS.keys().find(kind)
	materials._on_record_selected(0)

func _element_index(fields, element: String) -> int:
	for index in fields._element.item_count:
		if fields._element.get_item_metadata(index) == element:
			return index
	return -1

func _check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
