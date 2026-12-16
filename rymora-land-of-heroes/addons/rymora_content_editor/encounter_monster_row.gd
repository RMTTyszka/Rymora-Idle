@tool
extends PanelContainer

## One monster of an encounter: which monster it is, its sprite and, when wanted, a strategy that replaces its own.

signal changed
signal removed

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const StrategyFields = preload("res://addons/rymora_content_editor/monster_strategy_fields.gd")
const PLACEHOLDER := "Select a monster"
const MISSING_SUFFIX := " (missing reference)"

var _catalog: RefCounted
var _source: Dictionary
var _monster := SearchablePicker.option()
var _sprite := LineEdit.new()
var _override := CheckBox.new()
var _strategy := StrategyFields.new()
var _remove := Button.new()
var _loading := true


func _init(catalog: RefCounted, source: Dictionary) -> void:
	_catalog = catalog
	_source = source


func _ready() -> void:
	var rows := VBoxContainer.new()
	add_child(rows)
	var fields := HFlowContainer.new()
	fields.add_theme_constant_override("h_separation", 8)
	fields.add_theme_constant_override("v_separation", 6)
	rows.add_child(fields)
	_monster.custom_minimum_size.x = 160
	_monster.fit_to_longest_item = false
	_monster.item_selected.connect(_on_monster_selected)
	_add_field(fields, "Monster", _monster)
	_sprite.custom_minimum_size.x = 114
	_sprite.text = _sprite_id(_source)
	_sprite.text_changed.connect(func(_text: String) -> void: changed.emit())
	_add_field(fields, "Sprite ID", _sprite)
	_override.text = "Override strategy"
	_override.button_pressed = Files.field_key(_source, "strategy") in _source
	_override.toggled.connect(_on_override_toggled)
	fields.add_child(_override)
	_remove.text = "Remove"
	_remove.size_flags_vertical = Control.SIZE_SHRINK_END
	_remove.pressed.connect(func() -> void: removed.emit())
	fields.add_child(_remove)
	_strategy.edited.connect(func() -> void: changed.emit())
	rows.add_child(_strategy)
	reload_monsters()
	var rules: Variant = Files.field(_source, "strategy")
	_strategy.load_rules(rules if rules is Array else [])
	_strategy.visible = _override.button_pressed
	_loading = false
	refresh_remove()


## Fills the monster list again from the catalog, keeping the monster that is chosen.
func reload_monsters() -> void:
	var selected := monster_id() if _monster.item_count > 0 else _monster_reference(_source)
	_monster.clear()
	_add_option(PLACEHOLDER, "")
	for id in Files.keys_by_label(_catalog.names):
		_add_option(_catalog.names[id], id)
	if not selected.is_empty() and not _catalog.has_monster(selected):
		_add_option(selected + MISSING_SUFFIX, selected)
	_select(selected)
	_strategy.reload_catalogs()
	_restrict_powers()


func monster_id() -> String:
	return str(_monster.get_item_metadata(_monster.selected)) if _monster.selected >= 0 else ""


## Whether no monster is chosen yet: the empty row at the end of the encounter.
func is_blank() -> bool:
	return monster_id().is_empty()


## The empty row has nothing to remove.
func refresh_remove() -> void:
	_remove.visible = not is_blank()


func is_valid() -> bool:
	return _catalog.has_monster(monster_id())


## The monster ready to save: {error, monster}. Whatever the editor does not show is kept as it was.
func serialize() -> Dictionary:
	var monster := _source.duplicate(true)
	var strategy_key := Files.field_key(monster, "strategy")
	if _override.button_pressed:
		var strategy: Dictionary = _strategy.serialize()
		if not strategy.error.is_empty():
			return {"error": strategy.error}
		monster[strategy_key] = strategy.rules
	else:
		monster.erase(strategy_key)
	monster[Files.field_key(monster, "creatureId")] = monster_id()
	monster.erase(Files.field_key(monster, "creatureName"))
	_store_sprite(monster, _sprite.text.strip_edges())
	return {"error": "", "monster": monster}


func _on_monster_selected(_index: int) -> void:
	_restrict_powers()
	changed.emit()


func _on_override_toggled(enabled: bool) -> void:
	_strategy.visible = enabled
	if enabled and not _loading:
		_strategy.load_rules(_catalog.monster_list(monster_id(), "strategy"))
	changed.emit()


## Limits the strategy of the slot to the powers its monster can use.
func _restrict_powers() -> void:
	var powers: Dictionary = _catalog.usable_powers(monster_id())
	_strategy.restrict_powers(powers.ids, powers.exclusive)


func _add_option(label: String, value: String) -> void:
	_monster.add_item(label)
	_monster.set_item_metadata(_monster.item_count - 1, value)


func _select(value: String) -> void:
	_monster.select(0)
	for index in _monster.item_count:
		if not value.is_empty() and str(_monster.get_item_metadata(index)).nocasecmp_to(value) == 0:
			_monster.select(index)
			return


static func _add_field(parent: Control, title: String, control: Control) -> void:
	var field := VBoxContainer.new()
	var label := Label.new()
	label.text = title
	field.add_child(label)
	field.add_child(control)
	parent.add_child(field)


static func _monster_reference(source: Dictionary) -> String:
	var id: Variant = Files.field(source, "creatureId")
	if id == null:
		id = Files.field(source, "creatureName")
	return "" if id == null else str(id)


static func _sprite_id(source: Dictionary) -> String:
	var sprite: Variant = Files.field(source, "sprite")
	var id: Variant = Files.field(sprite, "id") if sprite is Dictionary else null
	return "" if id == null else str(id)


static func _store_sprite(monster: Dictionary, sprite_id: String) -> void:
	var sprite: Variant = Files.field(monster, "sprite")
	if sprite_id.is_empty() and not (sprite is Dictionary and Files.field_key(sprite, "id") in sprite):
		return
	var fields: Dictionary = sprite if sprite is Dictionary else {}
	fields[Files.field_key(fields, "id")] = sprite_id
	monster[Files.field_key(monster, "sprite")] = fields
