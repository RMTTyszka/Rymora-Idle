extends SceneTree

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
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
		{"id": "r", "name": "Rare Ore I", "kind": "Ore", "level": 5, "weight": 3, "rare": true},
		{"id": "b", "name": "Dire Oak", "kind": "Wood", "level": 1, "weight": 4, "color": "Dark Brown", "element": "Physical"},
		{"id": "c", "name": "Wild Fern", "kind": "Herb", "weight": 0, "color": "Light Green",
			"terrains": ["DenseForest", "Forest"]}]}, "a")
	var fields = materials._material_fields
	_check(not fields._color_row.visible and not fields._element_row.visible and not fields._terrain_row.visible,
		"Ores show no color, element or terrains")
	_check(not fields._rare.button_pressed and fields._rare.visible and materials._level_row.visible,
		"A common ore is not marked rare and shows its level")
	fields._rare.button_pressed = true
	var ore := {}
	materials._key.text = "Primordial Iron"
	_check(materials._apply_fields(ore).is_empty() and ore.rare == true, "Saving a material marked rare stores the flag")
	materials._dirty = false
	materials._on_record_selected(1)
	_check(fields._rare.button_pressed, "A rare ore displays its flag")
	fields._rare.button_pressed = false
	var rare := {"rare": true}
	materials._key.text = "Rare Ore I"
	_check(materials._apply_fields(rare).is_empty() and not rare.has("rare"), "Unmarking rare removes the flag")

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
	_check(fields._terrains.keys().all(func(type: String) -> bool: return Files.terrain_types().has(type))
		and fields._terrains.size() == Files.terrain_types().size() and not fields._terrains.has("Jungle"),
		"The herb terrains are the ones registered in the map")
	_check(fields._terrains.Forest.button_pressed and fields._terrains.DenseForest.button_pressed
		and not fields._terrains.Plain.button_pressed, "An herb displays its terrains")
	fields._terrains.Plain.button_pressed = true
	fields._color.text = ""
	var herb := {"color": "Light Green", "element": "Fire", "level": 3}
	materials._key.text = "Wild Fern"
	_check(materials._apply_fields(herb).is_empty() and herb.terrains == ["DenseForest", "Forest", "Plain"]
		and not herb.has("color") and not herb.has("element"), "Saving an herb stores its terrains and drops empty fields")
	_check(not materials._level_row.visible and fields._rare.visible and not herb.has("level"),
		"Herbs have no level (the hazard level gives it) but can be rare")
	_select_tab(materials, "Ore")
	_check(materials._level_row.visible and fields._rare.visible, "Selecting ores shows the level again")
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
