@tool
extends VBoxContainer

## One level of a place: how many levels its monsters add to the place's level, its boss, what beating the boss gives and
## the encounters exploring it meets.

signal changed
signal removed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const EncounterListFields = preload("res://addons/rymora_content_editor/encounter_list_fields.gd")
const EncounterCard = preload("res://addons/rymora_content_editor/encounter_card.gd")
const MonsterCatalog = preload("res://addons/rymora_content_editor/encounter_monster_catalog.gd")
const DropFields = preload("res://addons/rymora_content_editor/monster_drop_fields.gd")
const MODIFIER := "levelModifier"
const BOSS := "boss"
const LOOT := "loot"
const INT_MAX := 2147483647

var _source: Dictionary
var _modifier := LineEdit.new()
var _remove := Button.new()
var _boss_catalog := MonsterCatalog.new()
var _boss: Node
var _boss_slot := VBoxContainer.new()
var _loot := DropFields.new()
var _encounters := EncounterListFields.new()


func _init(source: Dictionary) -> void:
	_source = source


func _ready() -> void:
	add_theme_constant_override("separation", 10)
	add_child(_build_header())
	_add_section("Boss encounter", _boss_slot)
	_loot.set_title_visible(false)
	_loot.edited.connect(_on_changed)
	_add_section("Boss loot", _loot)
	_encounters.changed.connect(_on_changed)
	_add_section("Encounters", _encounters)
	_modifier.text = _modifier_text(Files.field(_source, MODIFIER))
	_boss_catalog.reload()
	_show_boss(Files.field(_source, BOSS))
	_loot.reload_items()
	_loot.show_drops(Files.field(_source, LOOT))
	_encounters.show_encounters(Files.field(_source, "encounters"), Files.field(_source, "encounterChances"))
	refresh_remove()


## Reads the monster and item catalogs again. Returns an error text, empty on success.
func reload_catalogs() -> String:
	var errors: Array[String] = [_boss_catalog.reload(), _encounters.reload_catalog(), _loot.reload_items()]
	if _boss != null:
		_boss.reload_monsters()
	for error in errors:
		if not error.is_empty():
			return error
	return ""


## Whether nothing is filled in yet: the empty level at the end of the list.
func is_blank() -> bool:
	return _modifier.text.strip_edges().is_empty() and _boss.is_blank() and not _loot.has_drops() \
		and not _encounters.has_encounters()


func has_boss() -> bool:
	return not _boss.is_blank()


func has_encounters() -> bool:
	return _encounters.has_encounters()


## The empty level has nothing to remove.
func refresh_remove() -> void:
	_remove.visible = not is_blank()


## The level ready to save: {ok, error, level}. Whatever the editor does not show is kept as it was.
func validated(title: String) -> Dictionary:
	var level := _source.duplicate(true)
	var modifier_text := _modifier.text.strip_edges()
	if modifier_text.is_empty():
		level.erase(Files.field_key(level, MODIFIER))
	elif not modifier_text.is_valid_int() or modifier_text.to_int() < 0 or modifier_text.to_int() > INT_MAX:
		return _failure(title, "enter a level modifier of 0 or more.")
	else:
		level[Files.field_key(level, MODIFIER)] = modifier_text.to_int()
	if _boss.is_blank():
		level.erase(Files.field_key(level, BOSS))
	else:
		var boss: Dictionary = _boss.validated()
		if not boss.ok:
			return _failure(title, boss.error)
		level[Files.field_key(level, BOSS)] = boss.encounter
	var loot := _loot.serialize()
	if not str(loot.error).is_empty():
		return _failure(title, loot.error)
	if loot.drops.is_empty():
		level.erase(Files.field_key(level, LOOT))
	else:
		level[Files.field_key(level, LOOT)] = loot.drops
	var encounters: Dictionary = _encounters.validated()
	if not encounters.ok:
		return _failure(title, encounters.error)
	level.erase(Files.field_key(level, "encounterChances"))
	EncounterListFields.store(level, encounters)
	return {"ok": true, "level": level}


func _build_header() -> HBoxContainer:
	var header := HBoxContainer.new()
	header.add_theme_constant_override("separation", 8)
	var label := Label.new()
	label.text = "Level modifier  +"
	header.add_child(label)
	_modifier.placeholder_text = "0"
	_modifier.custom_minimum_size.x = 80
	_modifier.text_changed.connect(func(_text: String) -> void: _on_changed())
	header.add_child(_modifier)
	var spacer := Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(spacer)
	_remove.text = "Remove level"
	_remove.pressed.connect(func() -> void: removed.emit())
	header.add_child(_remove)
	return header


func _add_section(title: String, content: Control) -> void:
	add_child(HSeparator.new())
	var label := Label.new()
	label.text = title
	add_child(label)
	add_child(content)


func _show_boss(source: Variant) -> void:
	_boss = EncounterCard.new(_boss_catalog, source if source is Dictionary else {}, "", true)
	_boss.changed.connect(_on_changed)
	_boss_slot.add_child(_boss)


func _on_changed() -> void:
	refresh_remove()
	changed.emit()


static func _failure(title: String, error: String) -> Dictionary:
	return {"ok": false, "error": "%s: %s" % [title, error]}


static func _modifier_text(value: Variant) -> String:
	if value is float and value == floorf(value):
		return str(int(value))
	return "" if value == null else str(value)
