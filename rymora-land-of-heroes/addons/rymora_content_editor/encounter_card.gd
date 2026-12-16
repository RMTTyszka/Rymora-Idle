@tool
extends PanelContainer

## One encounter owned by a region, a place or a terrain: its name, the chance it has to be picked and its monsters.

signal changed
signal removed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MonsterRow = preload("res://addons/rymora_content_editor/encounter_monster_row.gd")
const RankFields = preload("res://addons/rymora_content_editor/monster_rank_fields.gd")

var encounter_id: String
var _catalog: RefCounted
var _source: Dictionary
var _expanded: bool
var _toggle := Button.new()
var _name_field := LineEdit.new()
var _chance := LineEdit.new()
var _body := VBoxContainer.new()
var _monsters := VBoxContainer.new()
var _rows: Array[Node] = []
var _slots := Label.new()


func _init(catalog: RefCounted, source: Dictionary, chance: String, expanded: bool) -> void:
	_catalog = catalog
	_source = source
	_expanded = expanded
	_chance.text = chance
	var existing: Variant = Files.field(source, "id")
	encounter_id = str(existing) if existing != null and not str(existing).is_empty() else Files.new_guid()


func _ready() -> void:
	var layout := VBoxContainer.new()
	layout.add_theme_constant_override("separation", 8)
	add_child(layout)
	layout.add_child(_build_header())
	_body.add_theme_constant_override("separation", 6)
	layout.add_child(_body)
	_monsters.add_theme_constant_override("separation", 6)
	_body.add_child(_monsters)
	var footer := HBoxContainer.new()
	footer.add_theme_constant_override("separation", 12)
	_body.add_child(footer)
	var add := Button.new()
	add.text = "Add monster"
	add.pressed.connect(func() -> void:
		_add_row({})
		changed.emit()
	)
	footer.add_child(add)
	_slots.add_theme_color_override("font_color", Color(1, 1, 1, 0.6))
	footer.add_child(_slots)
	var monsters: Variant = Files.field(_source, "monsters")
	for monster in monsters if monsters is Array else []:
		if monster is Dictionary:
			_add_row(monster)
	_show_body(_expanded)
	_update_slots()


func chance_text() -> String:
	return _chance.text


## Fills the monster lists again from the catalog.
func reload_monsters() -> void:
	for row in _rows:
		row.reload_monsters()


## The encounter ready to save: {ok, error, encounter}. Whatever the editor does not show is kept as it was.
func validated() -> Dictionary:
	var encounter_name := _name_field.text.strip_edges()
	if encounter_name.is_empty():
		_show_body(true)
		return {"ok": false, "error": "Enter the encounter name."}
	if _rows.is_empty():
		_show_body(true)
		return {"ok": false, "error": "%s needs at least 1 monster." % encounter_name}
	if _used_slots() > RankFields.ENCOUNTER_SLOTS:
		_show_body(true)
		return {"ok": false, "error": "%s takes %d slots and an encounter holds %d." % [encounter_name, _used_slots(), RankFields.ENCOUNTER_SLOTS]}
	var monsters: Array = []
	for index in _rows.size():
		var row: Node = _rows[index]
		if not row.is_valid():
			_show_body(true)
			return {"ok": false, "error": "%s: select a monster with a valid weapon on line %d." % [encounter_name, index + 1]}
		var monster: Dictionary = row.serialize()
		if not monster.error.is_empty():
			_show_body(true)
			return {"ok": false, "error": "%s, line %d: %s" % [encounter_name, index + 1, monster.error]}
		monsters.append(monster.monster)
	var encounter := _source.duplicate(true)
	encounter[Files.field_key(encounter, "id")] = encounter_id
	encounter[Files.field_key(encounter, "name")] = encounter_name
	encounter[Files.field_key(encounter, "monsters")] = monsters
	encounter.erase(Files.field_key(encounter, "level"))
	return {"ok": true, "encounter": encounter}


func _build_header() -> HBoxContainer:
	var header := HBoxContainer.new()
	header.add_theme_constant_override("separation", 6)
	_toggle.flat = true
	_toggle.custom_minimum_size.x = 28
	_toggle.pressed.connect(func() -> void: _show_body(not _body.visible))
	header.add_child(_toggle)
	var stored_name: Variant = Files.field(_source, "name")
	_name_field.text = "" if stored_name == null else str(stored_name)
	_name_field.placeholder_text = "Encounter name"
	_name_field.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_name_field.text_changed.connect(func(_text: String) -> void: changed.emit())
	header.add_child(_name_field)
	_chance.custom_minimum_size.x = 105
	_chance.placeholder_text = "Automatic"
	_chance.text_changed.connect(func(_text: String) -> void: changed.emit())
	header.add_child(_chance)
	var percent := Label.new()
	percent.text = "%"
	header.add_child(percent)
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(func() -> void: removed.emit())
	header.add_child(remove)
	return header


func _show_body(shown: bool) -> void:
	_body.visible = shown
	_toggle.text = "▾" if shown else "▸"


func _used_slots() -> int:
	var used := 0
	for row in _rows:
		used += _catalog.slots_of(row.monster_id())
	return used


func _update_slots() -> void:
	_slots.text = "Slots %d / %d" % [_used_slots(), RankFields.ENCOUNTER_SLOTS]


func _add_row(source: Dictionary) -> void:
	var row := MonsterRow.new(_catalog, source)
	row.changed.connect(func() -> void:
		_update_slots()
		changed.emit()
	)
	row.removed.connect(func() -> void:
		_rows.erase(row)
		_monsters.remove_child(row)
		row.queue_free()
		_update_slots()
		changed.emit()
	)
	_rows.append(row)
	_monsters.add_child(row)
	_update_slots()
