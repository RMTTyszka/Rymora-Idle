@tool
extends VBoxContainer

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MonsterFields = preload("res://addons/rymora_content_editor/monster_template_fields.gd")
const MonsterStatFields = preload("res://addons/rymora_content_editor/monster_stat_fields.gd")
const RankFields = preload("res://addons/rymora_content_editor/monster_rank_fields.gd")
const TamableField = preload("res://addons/rymora_content_editor/monster_tamable_field.gd")
const ExtraWeaponFields = preload("res://addons/rymora_content_editor/extra_weapon_fields.gd")
const AnimaStoneFields = preload("res://addons/rymora_content_editor/anima_stone_fields.gd")
const FormTabs = preload("res://addons/rymora_content_editor/form_tabs.gd")
const StrategyFields = preload("res://addons/rymora_content_editor/monster_strategy_fields.gd")
const StatBonusFields = preload("res://addons/rymora_content_editor/stat_bonus_fields.gd")
## Largest attribute penalty of a race; keep equal to Race.MaxAttributePenalty in the game.
const RACE_MAX_ATTRIBUTE_PENALTY := 5
const CategoryTabs = preload("res://addons/rymora_content_editor/category_tabs.gd")
const MaterialFields = preload("res://addons/rymora_content_editor/material_fields.gd")
const ItemFields = preload("res://addons/rymora_content_editor/item_fields.gd")
const TraitsFields = preload("res://addons/rymora_content_editor/creature_traits_fields.gd")
const DropFields = preload("res://addons/rymora_content_editor/monster_drop_fields.gd")
const PowerFields = preload("res://addons/rymora_content_editor/monster_power_fields.gd")
const PowerRemoval = preload("res://addons/rymora_content_editor/power_removal.gd")
const SpriteField = preload("res://addons/rymora_content_editor/sprite_field.gd")

enum Catalog { MATERIALS, MONSTERS, ARCHETYPES, RACES, ITEMS }

const PATHS := [
	"res://assets/data/content/materials.json",
	"res://assets/data/content/creatures.json",
	"res://assets/data/content/monster_archetypes.json",
	"res://assets/data/content/races.json",
	"res://assets/data/content/items.json",
]
const MONSTER_REFERENCES := [MonsterFields.WEAPONS_PATH, MonsterFields.EQUIPMENT_PATH,
	PowerFields.POWERS_PATH, PATHS[Catalog.ITEMS], PATHS[Catalog.ARCHETYPES], PATHS[Catalog.RACES]]
const ID_KEYED := [Catalog.ARCHETYPES, Catalog.RACES]
const NAME_KEYED := [Catalog.MATERIALS, Catalog.MONSTERS, Catalog.ITEMS]
const LEVELED := [Catalog.MATERIALS, Catalog.ITEMS]
const MATERIAL_KINDS := {"Ore": "Ore", "Wood": "Wood", "RawLeather": "Raw leather", "Fish": "Fish", "Herb": "Herb",
	"Gem": "Gem", "Wool": "Wool", "Cotton": "Cotton"}
const PAGE_GENERAL := "General"
const PAGE_EQUIPMENT := "Equipment"
const PAGE_POWERS := "Powers"
const PAGE_STRATEGY := "Strategy"
const PAGE_LOOT := "Loot"
const INT_MAX := 2147483647
const FLOAT_MAX := 3.4028234663852886e38

var _catalog: int
var _race_scope_id := ""
var _records: Array = []
var _source := ""
var _selected := -1
var _dirty := false
var _loading := false
var _available := false
var _reference_error := ""
var _reference_versions: Array = []
var _archetypes: Dictionary = {}
var _races: Dictionary = {}
var _race_defaults: Dictionary = {}
var _pending_action := Callable()

var _list := ItemList.new()
var _key := LineEdit.new()
var _key_row := VBoxContainer.new()
var _level: LineEdit
var _level_row := VBoxContainer.new()
var _weight: LineEdit
var _material_tabs: CategoryTabs
var _material_fields: MaterialFields
var _monster_fields: MonsterFields
var _monster_stats: MonsterStatFields
var _monster_rank: RankFields
var _monster_tamable: TamableField
var _monster_extra_weapons: ExtraWeaponFields
var _monster_traits: TraitsFields
var _race_traits: TraitsFields
var _monster_anima: AnimaStoneFields
var _race_anima: AnimaStoneFields
var _tabs: FormTabs
var _pages: Dictionary = {}
var _drop_fields: DropFields
var _monster_powers: PowerFields
var _race_powers: PowerFields
var _monster_strategy: StrategyFields
var _current_race_power_ids: Array[String] = []
var _item_fields: ItemFields
var _sprite_field: SpriteField
var _monster_archetype: OptionButton
var _monster_race: OptionButton
var _record_name: LineEdit
var _archetype_skills: StatBonusFields
var _archetype_properties: StatBonusFields
var _race_attributes: StatBonusFields
var _race_properties: StatBonusFields
var _hero_race := CheckBox.new()
var _catalog_view: HSplitContainer
var _race_monsters_button: Button
var _race_monsters_view: VBoxContainer
var _race_monsters_editor: Control
var _form := VBoxContainer.new()
var _form_title := Label.new()
var _status := Label.new()
var _saving_automatically := false
var _auto_save := preload("res://addons/rymora_content_editor/auto_save.gd").new(_save_record.bind(true))
var _confirm := ConfirmationDialog.new()


func configure(catalog: int, race_scope_id := "") -> void:
	_catalog = catalog
	_race_scope_id = race_scope_id


func _ready() -> void:
	add_child(_auto_save)
	add_theme_constant_override("separation", 8)
	if _catalog == Catalog.MATERIALS:
		_material_tabs = CategoryTabs.new(MATERIAL_KINDS)
		_material_tabs.change_requested.connect(func(kind: String) -> void:
			_confirm_discard(func() -> void: _select_material_kind(kind)))
		add_child(_material_tabs)
	_catalog_view = HSplitContainer.new()
	_catalog_view.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(_catalog_view)
	var browser := VBoxContainer.new()
	browser.custom_minimum_size.x = 220
	_catalog_view.add_child(browser)
	var actions := HBoxContainer.new()
	browser.add_child(actions)
	var new_label := "New" if _race_scope_id.is_empty() else "New monster"
	_button(actions, new_label, func() -> void: _confirm_discard(func() -> void: _display_record(-1)))
	_button(actions, "Reload", func() -> void: _confirm_discard(_reload_snapshot))
	_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_list.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	browser.add_child(_list)
	_list.item_selected.connect(_on_record_selected)
	var detail := VBoxContainer.new()
	detail.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_catalog_view.add_child(detail)
	_form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_form.add_theme_constant_override("separation", 10)
	_form_title.add_theme_font_size_override("font_size", 19)
	_form.add_child(_form_title)
	_key_row.visible = _catalog in NAME_KEYED
	_add_field(_key_row, "Name", _key)
	if _catalog in [Catalog.MONSTERS, Catalog.RACES, Catalog.ARCHETYPES]:
		_form.size_flags_vertical = Control.SIZE_EXPAND_FILL
		detail.add_child(_form)
		if _catalog != Catalog.MONSTERS:
			_form.add_child(_key_row)
	else:
		_form.add_child(_key_row)
		_add_scrolling_form(detail)
	_build_fields()
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	detail.add_child(_status)
	_confirm.title = "Unsaved changes"
	_confirm.dialog_text = "Discard the changes in this form?"
	_confirm.get_ok_button().text = "Discard"
	_confirm.get_cancel_button().text = "Keep editing"
	_confirm.confirmed.connect(_on_discard_confirmed)
	add_child(_confirm)


func _add_scrolling_form(parent: Control) -> void:
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.follow_focus = true
	parent.add_child(scroll)
	scroll.add_child(_form)


func _select_material_kind(kind: String) -> void:
	_material_tabs.select(kind)
	_fill_list("")


func reload_data() -> void:
	if is_instance_valid(_race_monsters_editor):
		_race_monsters_editor.reload_data()
		return
	_refresh_references()
	var snapshot := Files.read_array(PATHS[_catalog])
	if _dirty:
		if not snapshot.ok or snapshot.source != _source:
			_status.text = "The catalog changed on disk. The form was kept."
		return
	if _available and snapshot.ok and snapshot.source == _source:
		return
	_load_snapshot(snapshot, _selected_key())


func _reload_snapshot() -> void:
	_refresh_references()
	_load_snapshot(Files.read_array(PATHS[_catalog]), _selected_key())


func _load_snapshot(snapshot: Dictionary, key: String, keep_form := false) -> void:
	_available = snapshot.ok
	_form.visible = _available
	_records = snapshot.data
	_source = snapshot.source
	if not _available:
		_list.clear()
		_status.text = snapshot.error
		return
	_fill_list(key, keep_form)


func _fill_list(key: String, keep_form := false) -> void:
	_list.clear()
	var selection := -1
	var rows: Array[Dictionary] = []
	for index in range(_records.size()):
		var record := _record_at(index)
		if not _is_listed(record):
			continue
		var record_key := _record_identity(record)
		var label := _get_string(record, _key_property())
		if _catalog in ID_KEYED:
			label = _get_string(record, "name")
		rows.append({"index": index, "label": label if not label.is_empty() else "Record without key", "level": int(_get_field(record, "level", 0))})
		if not key.is_empty() and record_key == key:
			selection = index
	rows.sort_custom(func(a: Dictionary, b: Dictionary) -> bool:
		if _catalog in LEVELED and a.level != b.level:
			return a.level < b.level
		return Files.name_before(a.label, b.label)
	)
	for row in rows:
		_list.add_item(row.label)
		_list.set_item_metadata(_list.item_count - 1, row.index)
	if selection < 0 and not rows.is_empty():
		selection = rows[0].index
	_display_record(selection, keep_form)


func _is_listed(record: Dictionary) -> bool:
	if _catalog == Catalog.MONSTERS and not _race_scope_id.is_empty():
		return _get_string(record, "race").nocasecmp_to(_race_scope_id) == 0
	return _catalog != Catalog.MATERIALS or _get_string(record, "kind") == _material_tabs.selected


func _build_fields() -> void:
	match _catalog:
		Catalog.MATERIALS:
			_add_level_and_weight()
			_material_fields = MaterialFields.new()
			_material_fields.edited.connect(_mark_dirty)
			_form.add_child(_material_fields)
		Catalog.MONSTERS:
			_build_monster_form()
		Catalog.ITEMS:
			_add_level_and_weight()
			_item_fields = ItemFields.new()
			_item_fields.edited.connect(_mark_dirty)
			_form.add_child(_item_fields)
		Catalog.ARCHETYPES:
			_record_name = LineEdit.new()
			_add_field(_form, "Name", _record_name)
			_tabs = FormTabs.new()
			_form.add_child(_tabs)
			_archetype_skills = StatBonusFields.new("Skills", StatBonusFields.SKILLS)
			_archetype_skills.edited.connect(_mark_dirty)
			_add_page(_archetype_skills.name).add_child(_archetype_skills)
			_archetype_properties = StatBonusFields.new("Properties", StatBonusFields.bonus_properties())
			_archetype_properties.edited.connect(_mark_dirty)
			_add_page(_archetype_properties.name).add_child(_archetype_properties)
		Catalog.RACES:
			_record_name = LineEdit.new()
			_add_field(_form, "Name", _record_name)
			_hero_race.text = "Hero race"
			_hero_race.toggled.connect(func(_pressed: bool) -> void: _mark_dirty())
			_form.add_child(_hero_race)
			_race_monsters_button = _button(_form, "Monsters", func() -> void: _confirm_discard(_open_race_monsters))
			_race_monsters_button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
			_race_monsters_button.disabled = true
			_tabs = FormTabs.new()
			_form.add_child(_tabs)
			_race_attributes = StatBonusFields.new("Attributes", StatBonusFields.ATTRIBUTES, -RACE_MAX_ATTRIBUTE_PENALTY)
			_race_attributes.edited.connect(_mark_dirty)
			_add_page(_race_attributes.name).add_child(_race_attributes)
			_race_properties = StatBonusFields.new("Properties", StatBonusFields.bonus_properties())
			_race_properties.edited.connect(_mark_dirty)
			_add_page(_race_properties.name).add_child(_race_properties)
			_race_traits = TraitsFields.new()
			_race_traits.edited.connect(_mark_dirty)
			_race_traits.add_pages(_add_page)
			var powers_page := _add_page(PAGE_POWERS)
			_race_powers = PowerFields.new()
			_race_powers.configure_race()
			_race_powers.edited.connect(_mark_dirty)
			powers_page.add_child(_race_powers)
			_race_anima = _add_anima_fields(powers_page, _race_powers)
			_race_anima.set_caption("Monsters of this race drop an Anima Stone")


func _open_race_monsters() -> void:
	var race := _record_at(_selected)
	var race_id := _get_string(race, "id")
	if race_id.is_empty() or is_instance_valid(_race_monsters_editor):
		return
	_race_monsters_view = VBoxContainer.new()
	_race_monsters_view.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_race_monsters_view.add_theme_constant_override("separation", 8)
	var header := HBoxContainer.new()
	_race_monsters_view.add_child(header)
	_button(header, "Back to race", func() -> void: _race_monsters_editor._confirm_discard(_close_race_monsters))
	var race_name := Label.new()
	race_name.text = _get_string(race, "name")
	race_name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	race_name.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	header.add_child(race_name)

	_race_monsters_editor = get_script().new()
	_race_monsters_editor.configure(Catalog.MONSTERS, race_id)
	_race_monsters_editor.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_race_monsters_view.add_child(_race_monsters_editor)
	_catalog_view.hide()
	add_child(_race_monsters_view)
	_race_monsters_editor.reload_data()


func _close_race_monsters() -> void:
	remove_child(_race_monsters_view)
	_race_monsters_view.queue_free()
	_race_monsters_view = null
	_race_monsters_editor = null
	_catalog_view.show()
	_reload_snapshot()


func _build_monster_form() -> void:
	_tabs = FormTabs.new()
	_form.add_child(_tabs)
	_build_general_page(_add_page(PAGE_GENERAL))
	_monster_stats = MonsterStatFields.new()
	_monster_stats.edited.connect(_mark_dirty)
	_monster_stats.add_pages(_add_page)
	_monster_traits = TraitsFields.new()
	_monster_traits.edited.connect(_mark_dirty)
	_monster_traits.add_pages(_add_page)
	_build_equipment_page(_add_page(PAGE_EQUIPMENT))
	_build_powers_page(_add_page(PAGE_POWERS))
	_build_strategy_page(_add_page(PAGE_STRATEGY))
	_build_loot_page(_add_page(PAGE_LOOT))


func _add_page(title: String) -> VBoxContainer:
	var page := _tabs.add_page(title)
	_pages[title] = page
	return page


func _build_general_page(page: VBoxContainer) -> void:
	page.add_child(_key_row)
	_monster_race = SearchablePicker.option()
	_monster_race.disabled = not _race_scope_id.is_empty()
	_add_field(page, "Race", _monster_race)
	_monster_race.item_selected.connect(func(_index: int) -> void: _sync_monster_powers(true))
	_monster_archetype = SearchablePicker.option()
	_add_field(page, "Archetype", _monster_archetype)
	_monster_rank = RankFields.new()
	_monster_rank.edited.connect(func() -> void:
		_monster_extra_weapons.set_count(_monster_rank.extra_weapon_count())
		_mark_dirty()
	)
	page.add_child(_monster_rank)
	_monster_tamable = TamableField.new()
	_monster_tamable.edited.connect(_mark_dirty)
	page.add_child(_monster_tamable)
	_sprite_field = SpriteField.new()
	_sprite_field.edited.connect(_mark_dirty)
	page.add_child(_sprite_field)


func _build_equipment_page(page: VBoxContainer) -> void:
	_monster_fields = MonsterFields.new()
	_monster_fields.edited.connect(_mark_dirty)
	page.add_child(_monster_fields)
	_monster_extra_weapons = ExtraWeaponFields.new()
	_monster_extra_weapons.edited.connect(_mark_dirty)
	page.add_child(_monster_extra_weapons)


func _build_powers_page(page: VBoxContainer) -> void:
	_monster_powers = PowerFields.new()
	_monster_powers.set_title_visible(false)
	_monster_powers.edited.connect(func() -> void:
		_sync_monster_powers()
		_mark_dirty()
	)
	page.add_child(_monster_powers)


func _build_strategy_page(page: VBoxContainer) -> void:
	_monster_strategy = StrategyFields.new()
	_monster_strategy.set_title_visible(false)
	_monster_strategy.edited.connect(_mark_dirty)
	_monster_powers.exclusive_removed.connect(_monster_strategy.forget_powers)
	page.add_child(_monster_strategy)


func _build_loot_page(page: VBoxContainer) -> void:
	_drop_fields = DropFields.new()
	_drop_fields.set_title_visible(false)
	_drop_fields.edited.connect(_mark_dirty)
	page.add_child(_drop_fields)
	page.add_child(HSeparator.new())
	_monster_anima = _add_anima_fields(page, _monster_powers)


## Adds Anima Stone fields to [param parent]; the stone can teach the powers of [param powers].
func _add_anima_fields(parent: Control, powers: PowerFields) -> AnimaStoneFields:
	var anima := AnimaStoneFields.new()
	anima.edited.connect(_mark_dirty)
	powers.choices_changed.connect(anima.set_choices)
	powers.exclusive_removed.connect(anima.forget_powers)
	parent.add_child(anima)
	return anima


## Whether materials of [param kind] carry a level; herbs take theirs from the hazard level where they are gathered.
static func _has_level(kind: String) -> bool:
	return kind not in ["Herb", "Wool", "Cotton"]


func _add_level_and_weight() -> void:
	_level = LineEdit.new()
	_weight = LineEdit.new()
	_add_field(_level_row, "Level", _level)
	_form.add_child(_level_row)
	_add_field(_form, "Weight", _weight)


func _on_record_selected(index: int) -> void:
	var record_index: int = _list.get_item_metadata(index)
	if record_index == _selected:
		return
	_restore_selection()
	_confirm_discard(func() -> void: _display_record(record_index))


func _restore_selection() -> void:
	_list.deselect_all()
	for index in _list.item_count:
		if _list.get_item_metadata(index) == _selected:
			_list.select(index)
			return


func _display_record(index: int, keep_form := false) -> void:
	if not _available:
		return
	_auto_save.stop()
	_dirty = false
	_selected = index
	_restore_selection()
	var record := _record_at(index)
	_form_title.text = "New record" if index < 0 else "Edit record"
	_key.editable = index < 0 or _catalog in NAME_KEYED
	if _catalog == Catalog.RACES:
		_race_monsters_button.disabled = _get_string(record, "id").is_empty()
	if keep_form:
		return
	_loading = true
	_key.text = _get_string(record, _key_property())
	if index < 0 and _catalog in ID_KEYED:
		_key.text = Files.new_guid()
	if _level != null:
		var previous_level: Variant = _get_field(record, "level", 1)
		_level.text = str(int(previous_level)) if previous_level is int or previous_level is float else ""
	match _catalog:
		Catalog.MATERIALS:
			_weight.text = str(_get_field(record, "weight", ""))
			_material_fields.show_kind(_material_tabs.selected)
			_level_row.visible = _has_level(_material_tabs.selected)
			_material_fields.display(record)
		Catalog.MONSTERS:
			_sprite_field.load_sprite(_get_field(record, "sprite"))
			_fill_race_option(_get_string(record, "race") if _race_scope_id.is_empty() else _race_scope_id)
			_fill_archetype_option(_get_string(record, "archetype"))
			_monster_stats.display(record)
			_monster_traits.display(record)
			_monster_fields.display(record)
			_monster_rank.display(record)
			_monster_tamable.display(record)
			_monster_extra_weapons.display(record, _monster_rank.extra_weapon_count())
			_monster_powers.display(record)
			_monster_anima.display(record)
			_sync_monster_powers()
			_monster_strategy.load_rules(_get_field(record, "strategy", []))
			_drop_fields.display(record)
		Catalog.ITEMS:
			_weight.text = str(_get_field(record, "weight", ""))
			_item_fields.display(record)
		Catalog.ARCHETYPES:
			_record_name.text = _get_string(record, "name")
			_archetype_skills.display(_get_field(record, "skillBonuses", {}))
			_archetype_properties.display(_get_field(record, "propertyBonuses", {}))
		Catalog.RACES:
			_record_name.text = _get_string(record, "name")
			_hero_race.button_pressed = _get_field(record, "isHeroRace", false) == true
			_race_attributes.display(_get_field(record, "attributeBonuses", {}))
			_race_properties.display(_get_field(record, "propertyBonuses", {}))
			_race_traits.display(record)
			_race_powers.display(record)
			_race_anima.display(record)
	_loading = false
	_dirty = false
	_status.text = _reference_error


func _refresh_references() -> void:
	if _catalog == Catalog.MONSTERS:
		var versions := MONSTER_REFERENCES.map(func(path: String) -> String: return FileAccess.get_sha256(Files.resolve(path)))
		if versions == _reference_versions:
			return
		_reference_versions = versions
		_reference_error = _monster_fields.reload_equipment()
		_monster_extra_weapons.reload(_monster_fields.main_hand_candidates(), _monster_fields.candidate_labels())
		var powers_error := _monster_powers.reload_powers()
		_monster_strategy.reload_catalogs()
		var items_error := _drop_fields.reload_items()
		if _reference_error.is_empty():
			_reference_error = items_error if not items_error.is_empty() else powers_error
		_reload_named_records(Catalog.ARCHETYPES, _archetypes)
		_reload_named_records(Catalog.RACES, _races)
		if _monster_archetype.item_count > 0:
			_fill_archetype_option(_option_value(_monster_archetype))
		if _monster_race.item_count > 0:
			_fill_race_option(_option_value(_monster_race))
		_sync_monster_powers(true)


func _reload_named_records(catalog: int, names: Dictionary) -> void:
	var snapshot := Files.read_array(PATHS[catalog])
	if not snapshot.ok:
		_reference_error = snapshot.error
	names.clear()
	if catalog == Catalog.RACES:
		_race_defaults.clear()
	for entry in snapshot.data:
		if entry is Dictionary:
			var id := _get_string(entry, "id")
			var display_name := _get_string(entry, "name")
			if not id.is_empty() and not display_name.is_empty():
				names[id] = display_name
				if catalog == Catalog.RACES:
					_race_defaults[id.to_lower()] = entry


func _add_field(parent: VBoxContainer, title: String, control: Control) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
	if control is LineEdit:
		control.text_changed.connect(func(_value: String) -> void: _mark_dirty())
	elif control is OptionButton:
		control.item_selected.connect(func(_index: int) -> void: _mark_dirty())


func _mark_dirty() -> void:
	if _loading or not _available:
		return
	_dirty = true
	_auto_save.start()


func _confirm_discard(action: Callable) -> void:
	_auto_save.flush()
	if _dirty:
		_pending_action = action
		_confirm.popup_centered()
	else:
		action.call()


func _on_discard_confirmed() -> void:
	var action := _pending_action
	_pending_action = Callable()
	_dirty = false
	if action.is_valid():
		action.call()


func _save_record(automatic := false) -> void:
	if not _available or (automatic and not _dirty):
		return
	_saving_automatically = automatic
	_auto_save.stop()
	var key := _key.text.strip_edges() if _selected < 0 or _catalog in NAME_KEYED else _selected_key()
	if key.is_empty():
		_status.text = "Enter the record key."
		return
	for i in range(_records.size()):
		if i != _selected and _get_string(_record_at(i), _key_property()).nocasecmp_to(key) == 0:
			_status.text = "A record with key %s already exists." % key
			return
	_refresh_references()
	if not _reference_error.is_empty():
		_status.text = _reference_error
		return
	var record := _record_at(_selected).duplicate(true)
	if _catalog in NAME_KEYED and _get_string(record, "id").is_empty():
		_set_field(record, "id", Files.new_guid())
	_set_field(record, _key_property(), key)
	var message := _apply_fields(record)
	if not message.is_empty():
		_status.text = message
		return
	var entries := _records.duplicate()
	if _selected < 0:
		entries.append(record)
	else:
		entries[_selected] = record
	var path: String = PATHS[_catalog]
	if _selected >= 0 and _catalog in [Catalog.MONSTERS, Catalog.RACES]:
		message = _resolve_exclusive_power_changes(_record_at(_selected), record, path)
		if not message.is_empty():
			_status.text = message
			return
	message = Files.save_array(path, entries, _source)
	if message.is_empty() and _catalog == Catalog.MATERIALS:
		message = _material_fields.save_brews()
	if not message.is_empty():
		_status.text = message
		return
	_load_snapshot(Files.read_array(path), _record_identity(record), automatic)
	if _available:
		_status.text = "Record saved in %s." % path.get_file()


func _resolve_exclusive_power_changes(previous: Dictionary, updated: Dictionary, path: String) -> String:
	var before := _exclusive_powers(previous)
	var after := _exclusive_powers(updated)
	var caster_only := {}
	var before_by_id := {}
	for power in before:
		if power is Dictionary:
			before_by_id[_get_string(power, "id").to_lower()] = power
	for power in after:
		if power is not Dictionary:
			continue
		var id := _get_string(power, "id").to_lower()
		if before_by_id.has(id) and _get_string(power, "target").nocasecmp_to("Caster") == 0 \
			and _get_string(before_by_id[id], "target").nocasecmp_to("Caster") != 0:
			caster_only[id] = _get_string(power, "name")
	var monster_id := ""
	if _catalog == Catalog.MONSTERS:
		monster_id = _get_string(previous, "id")
		before += _racial_powers(_get_string(previous, "race"))
		after += _racial_powers(_get_string(updated, "race"))
	var remaining := PowerFields.exclusive_ids(after)
	var removed := PowerFields.exclusive_ids(before).filter(func(id: String) -> bool: return not remaining.has(id))
	if removed.is_empty() and caster_only.is_empty():
		return ""
	var current := Files.read_array(path)
	if not current.ok:
		return current.error
	if current.source != _source:
		return "%s changed on disk. Reload the catalog before saving." % path.get_file()
	var error := PowerRemoval.validate_scoped_targets(caster_only, monster_id)
	if not error.is_empty():
		return error
	return PowerRemoval.remove_scope_links(removed, monster_id)


func _apply_fields(record: Dictionary) -> String:
	if _level != null and _level_row.visible:
		var level := _positive_int(_level.text)
		if level == 0:
			return "Enter a positive whole-number level."
		_set_field(record, "level", level)
	elif _level != null:
		record.erase(_field_key(record, "level"))
	match _catalog:
		Catalog.MATERIALS:
			var weight_error := _apply_weight(record)
			if not weight_error.is_empty():
				return weight_error
			_set_field(record, "kind", _material_tabs.selected)
			var material_error := _material_fields.apply(record, _material_tabs.selected)
			if not material_error.is_empty():
				return material_error
		Catalog.MONSTERS:
			return _apply_monster(record)
		Catalog.ITEMS:
			var weight_error := _apply_weight(record)
			if not weight_error.is_empty():
				return weight_error
			var item_error := _item_fields.apply(record)
			if not item_error.is_empty():
				return item_error
		Catalog.ARCHETYPES:
			var display_name := _record_name.text.strip_edges()
			if display_name.is_empty():
				return "Enter the archetype name."
			var skills := _archetype_skills.serialize()
			if not skills.error.is_empty():
				return _fail_in(_archetype_skills.name, skills.error)
			var properties := _archetype_properties.serialize()
			if not properties.error.is_empty():
				return _fail_in(_archetype_properties.name, properties.error)
			_set_field(record, "name", display_name)
			_set_field(record, "skillBonuses", skills.values)
			_set_field(record, "propertyBonuses", properties.values)
		Catalog.RACES:
			var display_name := _record_name.text.strip_edges()
			if display_name.is_empty():
				return "Enter the race name."
			var attributes := _race_attributes.serialize()
			if not attributes.error.is_empty():
				return _fail_in(_race_attributes.name, attributes.error)
			_set_field(record, "name", display_name)
			var properties := _race_properties.serialize()
			if not properties.error.is_empty():
				return _fail_in(_race_properties.name, properties.error)
			_set_field(record, "attributeBonuses", attributes.values)
			_set_field(record, "propertyBonuses", properties.values)
			var traits := _race_traits.apply_to(record)
			if not traits.error.is_empty():
				return _fail_in(traits.page, traits.error)
			_set_field(record, "isHeroRace", _hero_race.button_pressed)
			var power_error := _apply_power_fields(record, _race_powers)
			return power_error if not power_error.is_empty() else _apply_anima_field(record, _race_anima)
	return ""


func _apply_monster(record: Dictionary) -> String:
	for step: Callable in [_apply_monster_references, _apply_monster_template, _apply_monster_sprite, _apply_monster_rank, _apply_monster_tamable,
			_apply_monster_powers, _apply_monster_anima, _apply_monster_strategy, _apply_monster_drops]:
		var message: String = step.call(record)
		if not message.is_empty():
			return message
	record.erase(_field_key(record, "mainHandWeapon"))
	return ""


## Returns [param message], the error of a field on the tab named [param page], and opens that tab when there is one.
## Names the page of the failed field; an automatic save never changes the page the person is working on.
func _fail_in(page: String, message: String) -> String:
	if not message.is_empty() and not _saving_automatically:
		_tabs.show_page(_pages[page])
	return message


func _apply_monster_references(record: Dictionary) -> String:
	var race := _option_value(_monster_race) if _race_scope_id.is_empty() else _race_scope_id
	if not race.is_empty() and not _races.has(race):
		return _fail_in(PAGE_GENERAL, "Select a valid race.")
	var archetype := _option_value(_monster_archetype)
	if not _archetypes.has(archetype):
		return _fail_in(PAGE_GENERAL, "Select a valid archetype.")
	if race.is_empty():
		record.erase(_field_key(record, "race"))
	else:
		_set_field(record, "race", race)
	_set_field(record, "archetype", archetype)
	return ""


func _apply_monster_template(record: Dictionary) -> String:
	var template := _monster_fields.serialize()
	if not template.error.is_empty():
		return _fail_in(PAGE_EQUIPMENT, template.error)
	var stats := _monster_stats.serialize()
	if not stats.error.is_empty():
		return _fail_in(stats.page, stats.error)
	var traits := _monster_traits.apply_to(record)
	if not traits.error.is_empty():
		return _fail_in(traits.page, traits.error)
	record.erase(_field_key(record, "level"))
	_set_field(record, "attributeBonuses", stats.attributes)
	_set_field(record, "skillBonuses", stats.skills)
	_set_field(record, "propertyBonuses", stats.properties)
	_set_field(record, "equipmentPools", template.pools)
	if template.natural.is_empty():
		record.erase(_field_key(record, MonsterFields.NATURAL_FIELD))
	else:
		_set_field(record, MonsterFields.NATURAL_FIELD, template.natural)
	return ""


func _apply_monster_sprite(record: Dictionary) -> String:
	var sprite := _sprite_field.serialize()
	if not sprite.error.is_empty():
		return _fail_in(PAGE_GENERAL, sprite.error)
	if sprite.sprite == null:
		record.erase(_field_key(record, "sprite"))
	else:
		_set_field(record, "sprite", sprite.sprite)
	return ""


func _apply_monster_tamable(record: Dictionary) -> String:
	_monster_tamable.apply_to(record)
	return ""


func _apply_monster_rank(record: Dictionary) -> String:
	var extra := _monster_extra_weapons.serialize()
	if not extra.error.is_empty():
		return _fail_in(PAGE_EQUIPMENT, extra.error)
	_monster_rank.apply_to(record)
	var key := _field_key(record, ExtraWeaponFields.FIELD)
	if extra.weapons.is_empty():
		record.erase(key)
	else:
		record[key] = extra.weapons
	return ""


func _apply_monster_powers(record: Dictionary) -> String:
	return _fail_in(PAGE_POWERS, _apply_power_fields(record, _monster_powers))


func _apply_monster_anima(record: Dictionary) -> String:
	return _fail_in(PAGE_LOOT, _apply_anima_field(record, _monster_anima))


func _apply_monster_strategy(record: Dictionary) -> String:
	var strategy := _monster_strategy.serialize()
	if not strategy.error.is_empty():
		return _fail_in(PAGE_STRATEGY, strategy.error)
	if strategy.rules.is_empty():
		record.erase(_field_key(record, "strategy"))
	else:
		_set_field(record, "strategy", strategy.rules)
	return ""


func _apply_monster_drops(record: Dictionary) -> String:
	var drops := _drop_fields.serialize()
	if not drops.error.is_empty():
		return _fail_in(PAGE_LOOT, drops.error)
	if drops.drops.is_empty():
		record.erase(_field_key(record, "drops"))
	else:
		_set_field(record, "drops", drops.drops)
	return ""


func _sync_monster_powers(remove_previous_race := false) -> void:
	var racial := _racial_powers(_option_value(_monster_race))
	var race_power_ids := PowerFields.exclusive_ids(racial)
	if remove_previous_race:
		_monster_strategy.forget_powers(_current_race_power_ids.filter(func(id: String) -> bool: return not race_power_ids.has(id)))
	_current_race_power_ids = race_power_ids
	_monster_strategy.restrict_powers(_monster_powers.learned_ids() + race_power_ids, _monster_powers.exclusive_powers() + racial)


func _racial_powers(race_id: String) -> Array:
	return _exclusive_powers(_race_defaults.get(race_id.to_lower(), {}))


static func _exclusive_powers(record: Dictionary) -> Array:
	var value: Variant = _get_field(record, "exclusivePowers", [])
	return value if value is Array else []


static func _apply_power_fields(record: Dictionary, fields: PowerFields) -> String:
	var powers := fields.serialize()
	if not powers.error.is_empty():
		return powers.error
	for key in ["powerIds", "exclusivePowers"]:
		_set_or_erase(record, key, powers[key])
	return ""


static func _apply_anima_field(record: Dictionary, fields: AnimaStoneFields) -> String:
	var stone := fields.serialize()
	if not stone.error.is_empty():
		return stone.error
	_set_or_erase(record, "animaStone", stone.animaStone)
	return ""


static func _set_or_erase(record: Dictionary, key: String, value: Variant) -> void:
	if value.is_empty():
		record.erase(_field_key(record, key))
	else:
		_set_field(record, key, value)


func _apply_weight(record: Dictionary) -> String:
	var number := _weight.text.strip_edges().replace(",", ".")
	var weight := number.to_float() if number.is_valid_float() else -1.0
	if not is_finite(weight) or weight < 0.0 or weight > FLOAT_MAX:
		return "Enter a numeric weight of zero or more."
	_set_field(record, "weight", weight)
	return ""


func _fill_archetype_option(selected: String) -> void:
	_fill_enum(_monster_archetype, _archetypes, selected)
	if selected.is_empty() and _monster_archetype.item_count > 0:
		_monster_archetype.select(0)
	_add_missing_option(_monster_archetype, _archetypes, selected)


func _fill_race_option(selected: String) -> void:
	_monster_race.clear()
	_add_option(_monster_race, "None", "")
	for id in Files.keys_by_label(_races):
		_add_option(_monster_race, _races[id], id)
	_select_option(_monster_race, selected)
	_add_missing_option(_monster_race, _races, selected)


static func _add_missing_option(option: OptionButton, choices: Dictionary, selected: String) -> void:
	if not selected.is_empty() and not choices.has(selected):
		_add_option(option, "%s (missing reference)" % selected, selected)
		_select_option(option, selected)


func _record_at(index: int) -> Dictionary:
	return _records[index] if index >= 0 and index < _records.size() and _records[index] is Dictionary else {}


func _selected_key(index: int = -2) -> String:
	return _record_identity(_record_at(_selected if index == -2 else index))


func _record_identity(record: Dictionary) -> String:
	if _catalog in NAME_KEYED:
		return str(_get_field(record, "id", _get_string(record, "name")))
	return _get_string(record, _key_property())


func _key_property() -> String:
	return "id" if _catalog in ID_KEYED else "name"



static func _positive_int(text: String) -> int:
	var input := text.strip_edges()
	if not input.is_valid_int():
		return 0
	var value := input.to_int()
	return value if value > 0 and value <= INT_MAX else 0


static func _get_string(record: Dictionary, key: String) -> String:
	var value: Variant = _get_field(record, key)
	return value if value is String else ""


static func _get_field(record: Dictionary, key: String, fallback: Variant = null) -> Variant:
	return record.get(_field_key(record, key), fallback)


static func _set_field(record: Dictionary, key: String, value: Variant) -> void:
	record[_field_key(record, key)] = value


static func _field_key(record: Dictionary, key: String) -> String:
	return Files.field_key(record, key)


static func _fill_enum(option: OptionButton, choices: Dictionary, selected: String) -> void:
	option.clear()
	for key in Files.keys_by_label(choices):
		_add_option(option, choices[key], key)
	_select_option(option, selected)


static func _add_option(option: OptionButton, label: String, value: String) -> void:
	option.add_item(label)
	option.set_item_metadata(option.item_count - 1, value)


static func _option_value(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option.selected >= 0 else ""


static func _select_option(option: OptionButton, value: String) -> void:
	option.select(-1)
	for i in range(option.item_count):
		if str(option.get_item_metadata(i)).nocasecmp_to(value) == 0:
			option.select(i)
			break


static func _button(parent: Control, title: String, callback: Callable) -> Button:
	var button := Button.new()
	button.text = title
	button.pressed.connect(callback)
	parent.add_child(button)
	return button
