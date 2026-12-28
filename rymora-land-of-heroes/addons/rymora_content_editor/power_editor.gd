@tool
extends VBoxContainer

signal scoped_powers_changed(records: Array)

const DamageTypes = preload("res://addons/rymora_content_editor/damage_types.gd")
const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const Options = preload("res://addons/rymora_content_editor/option_choices.gd")
const AutoSave = preload("res://addons/rymora_content_editor/auto_save.gd")
const EffectCatalog = preload("res://addons/rymora_content_editor/effect_catalog.gd")
const StatBonusFields = preload("res://addons/rymora_content_editor/stat_bonus_fields.gd")
const CategoryTabs = preload("res://addons/rymora_content_editor/category_tabs.gd")
const FormTabs = preload("res://addons/rymora_content_editor/form_tabs.gd")
const PowerRemoval = preload("res://addons/rymora_content_editor/power_removal.gd")
const PATH := "res://assets/data/content/powers.json"
const PASSIVE_TAB := "Passive"
const CATEGORIES := {"Technique": "Techniques", "Spell": "Spells", PASSIVE_TAB: "Passive powers"}
const BEHAVIORS := {"Heal": "Heal", "GoblinPunch": "Damage", "ApplyEffects": "Apply effects", "Meditate": "Meditate", "UseItem": "Use item"}
## Use item applies what the used item gives, so it has no values, effects or target of its own.
const USE_ITEM_BEHAVIOR := "UseItem"
const PASSIVE_BEHAVIOR := "Passive"
const PASSIVE_CATEGORIES := {"BattleStance": "Battle stance"}
## Where the bonuses of the effects the power applies come from. Types add up with each other; within a type only the highest bonus and the worst penalty count, except Innate, which always adds up.
const BONUS_TYPES := {"": "None", "Innate": "Innate", "Magic": "Magic", "Equipment": "Equipment", "Food": "Food", "Furniture": "Furniture"}
const RESISTANCES := {"ResistSpells": "Resist spells", "Reflex": "Reflexes", "Military": "Military training", "Vigor": "Vigor", "Awareness": "Awareness"}
const TARGETS := {"Free": "Free", "Caster": "Caster only"}
const LIFE_DIRECTIONS := {"Lower": "Stronger with less life", "Higher": "Stronger with more life"}
const KINDS := {"Attribute": "Attribute", "Skill": "Skill", "Property": "Property"}
const MATERIALS := {"": "None", "Bandages": "Bandages", "Cotton": "Cotton", "Fish": "Fish", "Gem": "Gem", "Herb": "Herb",
	"Ingot": "Ingot", "Leather": "Leather", "Ore": "Ore", "Plank": "Plank", "RawLeather": "Raw leather",
	"Timber": "Timber", "Wood": "Wood", "Wool": "Wool"}

var _snapshot := {}
var _scoped := false
var _records: Array = []
var _selected := -1
var _dirty := false
var _loading := false
var _pending := Callable()
var _rows: Array[Dictionary] = []
var _effect_rows: Array[Dictionary] = []
var _effect_options: Array[Dictionary] = []
var _categories := CategoryTabs.new(CATEGORIES)
var _list := ItemList.new()
var _form := VBoxContainer.new()
var _tabs := FormTabs.new()
var _values_page: VBoxContainer
var _test_page: VBoxContainer
var _effects_page: VBoxContainer
var _title := Label.new()
var _id := LineEdit.new()
var _name := LineEdit.new()
var _behavior := OptionButton.new()
var _passive_row := VBoxContainer.new()
var _passive_category := OptionButton.new()
var _cast_rows := VBoxContainer.new()
var _bonus_type_row := VBoxContainer.new()
var _bonus_type := OptionButton.new()
var _casting := LineEdit.new()
var _channeling := CheckBox.new()
var _cooldown := LineEdit.new()
var _repeatable := CheckBox.new()
var _spirit_cost := LineEdit.new()
var _material_kind := SearchablePicker.option()
var _material_amount_row := VBoxContainer.new()
var _material_amount := LineEdit.new()
var _minimum := LineEdit.new()
var _maximum := LineEdit.new()
var _life_enabled := CheckBox.new()
var _life_fields := VBoxContainer.new()
var _life_neutral := LineEdit.new()
var _life_coefficient := LineEdit.new()
var _life_direction := OptionButton.new()
var _terms := VBoxContainer.new()
var _damage_row := VBoxContainer.new()
var _damage_type := OptionButton.new()
var _values := VBoxContainer.new()
var _test := VBoxContainer.new()
var _test_skill := SearchablePicker.option()
var _test_attribute := OptionButton.new()
var _target_row := VBoxContainer.new()
var _target := OptionButton.new()
var _resistance_row := VBoxContainer.new()
var _resistance := OptionButton.new()
var _effects := VBoxContainer.new()
var _auto_save := AutoSave.new(_save_power.bind(true))
var _remove := Button.new()
var _status := Label.new()
var _confirm := ConfirmationDialog.new()
var _remove_confirm := ConfirmationDialog.new()

func configure_scoped() -> void:
	_scoped = true

func display_scoped(records: Array) -> void:
	if not records.is_empty():
		_categories.select(_tab_of(records[0]))
	_load({"ok": true, "data": records.duplicate(true), "error": "", "source": ""}, "")

func close_scoped(close_window: Callable) -> void:
	_discard_or(close_window)

func _ready() -> void:
	add_child(_auto_save)
	add_theme_constant_override("separation", 8)
	_categories.change_requested.connect(func(category: String) -> void:
		_discard_or(func() -> void: _select_category(category)))
	add_child(_categories)
	var split := HSplitContainer.new()
	split.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(split)
	var browser := VBoxContainer.new()
	browser.custom_minimum_size.x = 240
	split.add_child(browser)
	var actions := HBoxContainer.new()
	browser.add_child(actions)
	_button(actions, "New", func() -> void: _discard_or(func() -> void: _display(-1)))
	if not _scoped:
		_button(actions, "Reload", func() -> void: _discard_or(func() -> void: _load(Files.read_array(PATH), _selected_id())))
	_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_list.item_selected.connect(func(index: int) -> void:
		var record_index: int = _list.get_item_metadata(index)
		_restore_selection()
		_discard_or(func() -> void: _display(record_index))
	)
	browser.add_child(_list)
	var detail := VBoxContainer.new()
	detail.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	split.add_child(detail)
	_form.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_form.add_theme_constant_override("separation", 10)
	detail.add_child(_form)
	_title.add_theme_font_size_override("font_size", 19)
	_form.add_child(_title)
	_form.add_child(_tabs)
	_build_general_page(_tabs.add_page("General"))
	_values_page = _tabs.add_page("Values")
	_build_values_page(_values_page)
	_test_page = _tabs.add_page("Test")
	_build_test_page(_test_page)
	_effects_page = _tabs.add_page("Effects")
	_build_effects_page(_effects_page)
	var buttons := HBoxContainer.new()
	detail.add_child(buttons)
	_remove.text = "Remove power"
	_remove.pressed.connect(_ask_removal)
	buttons.add_child(_remove)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	detail.add_child(_status)
	_confirm.title = "Unsaved changes"
	_confirm.dialog_text = "Discard the changes in this form?"
	_confirm.get_ok_button().text = "Discard"
	_confirm.get_cancel_button().text = "Keep editing"
	_confirm.confirmed.connect(func() -> void:
		_dirty = false
		var action := _pending
		_pending = Callable()
		if action.is_valid(): action.call()
	)
	add_child(_confirm)
	_remove_confirm.title = "Remove power"
	_remove_confirm.get_ok_button().text = "Remove"
	_remove_confirm.get_cancel_button().text = "Cancel"
	_remove_confirm.confirmed.connect(_remove_power)
	add_child(_remove_confirm)
	if not _scoped:
		reload_data()

func _build_general_page(page: VBoxContainer) -> void:
	var id_row := VBoxContainer.new()
	id_row.visible = false
	page.add_child(id_row)
	_field("Identifier", _id, id_row)
	_field("Name", _name, page)
	Options.fill(_behavior, _behaviors_of_tab(), "Heal")
	_field("Effect", _behavior, page)
	_behavior.item_selected.connect(func(_i: int) -> void: _update_visibility())
	_passive_row.add_theme_constant_override("separation", 8)
	page.add_child(_passive_row)
	Options.fill(_passive_category, PASSIVE_CATEGORIES, "")
	_field("Passive category", _passive_category, _passive_row)
	_cast_rows.add_theme_constant_override("separation", 8)
	page.add_child(_cast_rows)
	_field("Casting time (seconds)", _casting, _cast_rows)
	_channeling.text = "Channeling"
	_channeling.toggled.connect(func(_enabled: bool) -> void: _mark_dirty())
	_cast_rows.add_child(_channeling)
	_field("Cooldown (seconds)", _cooldown, _cast_rows)
	_field("Spirit Points cost", _spirit_cost, _cast_rows)
	Options.fill(_material_kind, MATERIALS, "")
	_field("Material cost", _material_kind, _cast_rows)
	_material_kind.item_selected.connect(func(_index: int) -> void: _update_material_cost())
	_cast_rows.add_child(_material_amount_row)
	_field("Material quantity", _material_amount, _material_amount_row)
	_target_row.add_theme_constant_override("separation", 8)
	page.add_child(_target_row)
	_bonus_type_row.add_theme_constant_override("separation", 8)
	page.add_child(_bonus_type_row)
	Options.fill(_bonus_type, BONUS_TYPES, "")
	_field("Bonus type", _bonus_type, _bonus_type_row)
	_field("Target", _target, _target_row)
	Options.fill(_target, TARGETS, "Free")
	_repeatable.text = "Repeatable between heroes"
	_repeatable.visible = not _scoped
	_repeatable.toggled.connect(func(_enabled: bool) -> void: _mark_dirty())
	page.add_child(_repeatable)


func _build_values_page(page: VBoxContainer) -> void:
	_values.add_theme_constant_override("separation", 8)
	page.add_child(_values)
	_damage_row.add_theme_constant_override("separation", 8)
	_values.add_child(_damage_row)
	DamageTypes.fill(_damage_type, DamageTypes.ALL, "", "Select a type")
	_field("Damage type", _damage_type, _damage_row)
	_field("Minimum random value", _minimum, _values)
	_field("Maximum random value", _maximum, _values)
	_life_enabled.text = "Scale contributions by target life"
	_life_enabled.toggled.connect(func(enabled: bool) -> void:
		_life_fields.visible = enabled
		_mark_dirty()
	)
	_values.add_child(_life_enabled)
	_values.add_child(_life_fields)
	_field("Target neutral life (%)", _life_neutral, _life_fields)
	_field("Life coefficient", _life_coefficient, _life_fields)
	Options.fill(_life_direction, LIFE_DIRECTIONS, "Lower")
	_field("Scaling direction", _life_direction, _life_fields)
	var terms_title := Label.new()
	terms_title.text = "Contributions"
	_values.add_child(terms_title)
	_values.add_child(_terms)


func _build_test_page(page: VBoxContainer) -> void:
	Options.fill(_test_skill, StatBonusFields.SKILLS, "")
	Options.fill(_test_attribute, StatBonusFields.ATTRIBUTES, "")
	_fill_resistances()
	_test.add_theme_constant_override("separation", 8)
	page.add_child(_test)
	_field("Test skill", _test_skill, _test)
	_field("Test attribute", _test_attribute, _test)
	_resistance_row.add_theme_constant_override("separation", 8)
	_test.add_child(_resistance_row)
	_field("Resistance", _resistance, _resistance_row)


func _build_effects_page(page: VBoxContainer) -> void:
	page.add_child(_effects)


func reload_data() -> void:
	_refresh_effect_options()
	var fresh := Files.read_array(PATH)
	if _snapshot.has("source") and fresh.ok and fresh.source == _snapshot.source:
		return
	if _dirty:
		_status.text = "The catalog changed on disk. The form was kept."
		return
	_load(fresh, _selected_id())

func _select_category(category: String) -> void:
	_categories.select(category)
	_fill_list("")

func _load(snapshot: Dictionary, selected_id: String, keep_form := false) -> void:
	_snapshot = snapshot
	_list.clear()
	_records = snapshot.data
	_form.visible = snapshot.ok
	_remove.disabled = true
	if not snapshot.ok:
		_status.text = snapshot.error
		return
	if _records.any(func(record: Variant) -> bool: return record is not Dictionary):
		_form.visible = false
		_status.text = "There is an invalid power in the catalog."
		return
	_fill_list(selected_id, keep_form)

func _fill_list(selected_id: String, keep_form := false) -> void:
	_list.clear()
	var selection := -1
	var rows: Array[Dictionary] = []
	for i in _records.size():
		if _tab_of(_records[i]) != _categories.selected:
			continue
		rows.append({"index": i, "name": str(Files.field(_records[i], "name", ""))})
		if str(Files.field(_records[i], "id", "")).nocasecmp_to(selected_id) == 0:
			selection = i
	rows.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(a.name, b.name))
	for row in rows:
		_list.add_item(row.name)
		_list.set_item_metadata(_list.item_count - 1, row.index)
	if selection < 0 and not rows.is_empty(): selection = rows[0].index
	_display(selection, keep_form)

func _display(index: int, keep_form := false) -> void:
	if not _form.visible: return
	_auto_save.cancel()
	_dirty = false
	_selected = index
	_remove.disabled = index < 0
	_restore_selection()
	var record: Dictionary = _records[index] if index >= 0 else {}
	_title.text = "New power" if index < 0 else "Edit power"
	_id.editable = index < 0 and not _scoped
	_behavior.disabled = index >= 0
	if keep_form:
		return
	_loading = true
	Options.fill(_behavior, _behaviors_of_tab(), "")
	_id.text = str(Files.field(record, "id", ""))
	if index < 0:
		_id.text = Files.new_guid()
	_name.text = str(Files.field(record, "name", ""))
	Options.select(_behavior, str(Files.field(record, "behavior", PASSIVE_BEHAVIOR if _categories.selected == PASSIVE_TAB else "Heal")))
	Options.select(_passive_category, str(Files.field(record, "passiveCategory", "")))
	Options.select(_bonus_type, str(Files.field(record, "bonusType", "")))
	_casting.text = Files.number_text(Files.field(record, "castingTime", 6))
	_channeling.set_pressed_no_signal(bool(Files.field(record, "channeling", false)))
	_cooldown.text = Files.number_text(Files.field(record, "cooldown", 0))
	_repeatable.set_pressed_no_signal(bool(Files.field(record, "repeatable", false)))
	_spirit_cost.text = Files.number_text(Files.field(record, "spiritPointCost", _default_spirit_cost()))
	var raw_material: Variant = Files.field(record, "materialCost", null)
	var material: Dictionary = raw_material if raw_material is Dictionary else {}
	Options.select(_material_kind, str(Files.field(material, "kind", "")))
	_material_amount.text = Files.number_text(Files.field(material, "quantity", 1))
	_update_material_cost()
	_minimum.text = Files.number_text(Files.field(record, "minimum", 0))
	_maximum.text = Files.number_text(Files.field(record, "maximum", 0))
	var raw_scaling: Variant = Files.field(record, "lifeScaling", null)
	var legacy := bool(Files.field(record, "divideByTargetLife", false))
	var scaling: Dictionary = raw_scaling if raw_scaling is Dictionary else {}
	_life_enabled.button_pressed = raw_scaling != null or legacy
	_life_fields.visible = _life_enabled.button_pressed
	_life_neutral.text = Files.number_text(Files.field(scaling, "neutralPercent", 50)) if raw_scaling == null or raw_scaling is Dictionary else ""
	var coefficient: Variant = Files.field(scaling, "coefficient", 1)
	if coefficient is int or coefficient is float:
		_life_coefficient.text = Files.number_text(absf(float(coefficient)))
		Options.select(_life_direction, "Higher" if coefficient < 0 else "Lower")
	else:
		_life_coefficient.text = ""
		Options.select(_life_direction, "Lower")
	for row in _rows:
		_terms.remove_child(row.panel)
		row.panel.queue_free()
	_rows.clear()
	var terms: Variant = Files.field(record, "terms", [])
	if terms is Array:
		for term in terms: _add_term(term if term is Dictionary else {"invalid": true})
	else:
		_add_term({"invalid": true})
	_ensure_blank_term()
	Options.select(_test_skill, str(Files.field(record, "testSkill", "")))
	Options.select(_test_attribute, str(Files.field(record, "testAttribute", "")))
	Options.select(_resistance, str(Files.field(record, "resistance", "")))
	Options.select(_damage_type, str(Files.field(record, "damageType", "")))
	Options.select(_target, str(Files.field(record, "target", "Free")))
	var summaries := EffectCatalog.load_summaries()
	_effect_options.assign(summaries.effects)
	for row in _effect_rows:
		_effects.remove_child(row.panel)
		row.panel.queue_free()
	_effect_rows.clear()
	var applied: Variant = Files.field(record, "effects", [])
	if applied is Array:
		for entry in applied: _add_effect(entry if entry is Dictionary else {"invalid": true})
	else:
		_add_effect({"invalid": true})
	_ensure_blank_effect()
	_loading = false
	_dirty = false
	_status.text = summaries.error
	_update_visibility()

func _add_term(original: Dictionary) -> void:
	var panel := HFlowContainer.new()
	panel.add_theme_constant_override("h_separation", 8)
	_terms.add_child(panel)
	var kind := OptionButton.new()
	var stat := SearchablePicker.option()
	var multiplier := LineEdit.new()
	multiplier.custom_minimum_size.x = 90
	Options.fill(kind, KINDS, str(Files.field(original, "kind", "")))
	Options.fill(stat, _stats(Options.value(kind)), str(Files.field(original, "stat", "")))
	multiplier.text = Files.number_text(Files.field(original, "multiplier", 1))
	if original.has("invalid"): kind.select(-1)
	panel.add_child(kind)
	panel.add_child(stat)
	panel.add_child(multiplier)
	var remove := _button(panel, "Remove", func() -> void:
		for i in _rows.size():
			if _rows[i].panel == panel:
				_rows.remove_at(i)
				break
		_terms.remove_child(panel)
		panel.queue_free()
		_ensure_blank_term()
		_mark_dirty()
	)
	_rows.append({"panel": panel, "kind": kind, "stat": stat, "multiplier": multiplier, "source": original, "remove": remove})
	kind.item_selected.connect(func(_i: int) -> void:
		Options.fill(stat, _stats(Options.value(kind)), "")
		if stat.item_count > 0: stat.select(0)
		_ensure_blank_term()
		_mark_dirty()
	)
	stat.item_selected.connect(func(_i: int) -> void: _mark_dirty())
	multiplier.text_changed.connect(func(_v: String) -> void: _mark_dirty())


func _term_is_blank(row: Dictionary) -> bool:
	return row.source.is_empty() and row.kind.selected < 0


## Keeps one empty contribution at the end of the list, ready to be used.
func _ensure_blank_term() -> void:
	if _rows.is_empty() or not _term_is_blank(_rows.back()):
		_add_term({})
	for row in _rows:
		row.remove.visible = not _term_is_blank(row)

func _add_effect(original: Dictionary) -> void:
	var panel := HFlowContainer.new()
	panel.add_theme_constant_override("h_separation", 8)
	_effects.add_child(panel)
	var effect := SearchablePicker.option()
	_fill_effect_picker(effect)
	Options.select(effect, str(Files.field(original, "effectId", "")))
	if original.has("invalid"): effect.select(-1)
	panel.add_child(effect)
	var remove := _button(panel, "Remove", func() -> void:
		for i in _effect_rows.size():
			if _effect_rows[i].panel == panel:
				_effect_rows.remove_at(i)
				break
		_effects.remove_child(panel)
		panel.queue_free()
		_ensure_blank_effect()
		_mark_dirty()
		_update_visibility()
	)
	_effect_rows.append({"panel": panel, "effect": effect, "source": original, "remove": remove})
	effect.item_selected.connect(func(_i: int) -> void:
		_ensure_blank_effect()
		_mark_dirty()
		_update_visibility()
	)


func _effect_is_blank(row: Dictionary) -> bool:
	return row.source.is_empty() and row.effect.selected < 0


## Keeps one empty effect at the end of the list, ready to be used.
func _ensure_blank_effect() -> void:
	if _effect_rows.is_empty() or not _effect_is_blank(_effect_rows.back()):
		_add_effect({})
	for row in _effect_rows:
		row.remove.visible = not _effect_is_blank(row)


## Reads the effects catalog again and gives every effect field the current list, keeping what each one has chosen.
func _refresh_effect_options() -> void:
	_effect_options.assign(EffectCatalog.load_summaries().effects)
	for row in _effect_rows:
		var picker: OptionButton = row.effect
		var chosen := Options.value(picker)
		var had_choice := picker.selected >= 0
		_fill_effect_picker(picker)
		Options.select(picker, chosen)
		if not had_choice:
			picker.select(-1)

func _fill_effect_picker(picker: OptionButton) -> void:
	picker.clear()
	for option in _effect_options:
		picker.add_item(option.name)
		picker.set_item_metadata(picker.item_count - 1, option.id)

func _update_visibility() -> void:
	var behavior := Options.value(_behavior)
	var meditating := behavior == "Meditate"
	_spirit_cost.editable = not meditating
	if meditating:
		_spirit_cost.text = "0"
	var passive := behavior == PASSIVE_BEHAVIOR
	var using_item := behavior == USE_ITEM_BEHAVIOR
	_passive_row.visible = passive
	_cast_rows.visible = not passive
	_values.visible = behavior not in ["ApplyEffects", PASSIVE_BEHAVIOR, USE_ITEM_BEHAVIOR]
	_test.visible = not passive and not using_item and (behavior in ["GoblinPunch", "ApplyEffects"] or _effect_rows.any(func(row: Dictionary) -> bool: return not _effect_is_blank(row)))
	_resistance_row.visible = _test.visible
	_target_row.visible = behavior != "GoblinPunch" and not meditating and not passive and not using_item
	_bonus_type_row.visible = not passive and not using_item and (behavior == "ApplyEffects" or _effect_rows.any(func(row: Dictionary) -> bool: return not _effect_is_blank(row)))
	_damage_row.visible = behavior == "GoblinPunch"
	_tabs.set_page_visible(_values_page, _values.visible)
	_tabs.set_page_visible(_test_page, _test.visible)
	_tabs.set_page_visible(_effects_page, not using_item)

func _update_material_cost() -> void:
	_material_amount_row.visible = not Options.value(_material_kind).is_empty()

## The record the form describes, or the error that stops it from being saved.
func _build_record() -> Dictionary:
	var id := _id.text.strip_edges()
	var title := _name.text.strip_edges()
	if id.is_empty() or title.is_empty():
		return {"error": "Enter the power's identifier and name."}
	for i in _records.size():
		if i != _selected and str(Files.field(_records[i], "id", "")).nocasecmp_to(id) == 0:
			return {"error": "A power with this identifier already exists."}
	var passive := Options.value(_behavior) == PASSIVE_BEHAVIOR
	var casting := Files.number(_casting.text)
	var cooldown := Files.number(_cooldown.text)
	var spirit_cost := _spirit_cost.text.strip_edges()
	var material_kind := Options.value(_material_kind)
	var material_amount := _material_amount.text.strip_edges()
	var minimum := _minimum.text.strip_edges()
	var maximum := _maximum.text.strip_edges()
	if not passive and (is_nan(casting) or casting < 0):
		return {"error": "Enter a casting time of zero or more."}
	if not passive and (is_nan(cooldown) or cooldown < 0):
		return {"error": "Enter a cooldown of zero or more."}
	if not passive and (not spirit_cost.is_valid_int() or spirit_cost.to_int() < 0 or spirit_cost.to_int() > 2147483647):
		return {"error": "Enter a non-negative whole Spirit Points cost."}
	if not passive and _material_kind.selected < 0:
		return {"error": "Select the material for the cost."}
	if passive and Options.value(_passive_category).is_empty():
		return {"error": "Select the passive category."}
	if not passive and not material_kind.is_empty() and (not material_amount.is_valid_int() or material_amount.to_int() <= 0 or material_amount.to_int() > 2147483647):
		return {"error": "Enter a whole material quantity greater than zero."}
	var has_values := _values.visible
	if not has_values:
		minimum = "0"
		maximum = "0"
	if not minimum.is_valid_int() or not maximum.is_valid_int() or minimum.to_int() < 0 or maximum.to_int() < minimum.to_int() or maximum.to_int() > 2147483647:
		return {"error": "Enter non-negative whole values, with the maximum greater than or equal to the minimum."}
	if Options.value(_behavior).is_empty():
		return {"error": "Select the effect."}
	var effects: Array = []
	for row in _effect_rows if Options.value(_behavior) != USE_ITEM_BEHAVIOR else []:
		if _effect_is_blank(row):
			continue
		if Options.value(row.effect).is_empty():
			return {"error": "Select every applied effect."}
		var entry: Dictionary = row.source.duplicate(true)
		Files.set_field(entry, "effectId", Options.value(row.effect))
		entry.erase(Files.field_key(entry, "tier"))
		effects.append(entry)
	if Options.value(_behavior) == "ApplyEffects" and effects.is_empty():
		return {"error": "Select at least one effect to apply."}
	if passive and effects.size() != 1:
		return {"error": "Select the one effect of the passive power."}
	if _test.visible and (Options.value(_test_skill).is_empty() or Options.value(_test_attribute).is_empty()):
		return {"error": "Select the test skill and attribute."}
	if _resistance_row.visible and Options.value(_behavior) == "GoblinPunch" and Options.value(_resistance).is_empty():
		return {"error": "Select the resistance."}
	if _damage_row.visible and Options.value(_damage_type).is_empty():
		return {"error": "Select the damage type."}
	var life_scaling: Variant = null
	if has_values and _life_enabled.button_pressed:
		var neutral := Files.number(_life_neutral.text)
		var coefficient := Files.number(_life_coefficient.text)
		if is_nan(neutral) or neutral < 0 or neutral > 100:
			return {"error": "Enter a neutral life between 0 and 100%."}
		if is_nan(coefficient) or coefficient < 0 or Options.value(_life_direction).is_empty():
			return {"error": "Enter a non-negative coefficient and select the scaling direction."}
		var previous: Variant = Files.field(_records[_selected], "lifeScaling", null) if _selected >= 0 else null
		life_scaling = previous.duplicate(true) if previous is Dictionary else {}
		Files.set_field(life_scaling, "neutralPercent", neutral)
		Files.set_field(life_scaling, "coefficient", -coefficient if Options.value(_life_direction) == "Higher" else coefficient)
	var terms: Array = []
	for row in _rows if has_values else []:
		if _term_is_blank(row):
			continue
		var multiplier := Files.number(row.multiplier.text)
		if Options.value(row.kind).is_empty() or Options.value(row.stat).is_empty() or is_nan(multiplier):
			return {"error": "Check the type, stat and coefficient of the contributions."}
		var term: Dictionary = row.source.duplicate(true)
		Files.set_field(term, "kind", Options.value(row.kind))
		Files.set_field(term, "stat", Options.value(row.stat))
		Files.set_field(term, "multiplier", multiplier)
		terms.append(term)
	var record: Dictionary = _records[_selected].duplicate(true) if _selected >= 0 else {}
	Files.set_field(record, "id", id)
	Files.set_field(record, "name", title)
	Files.set_field(record, "category", "Technique" if _categories.selected == PASSIVE_TAB else _categories.selected)
	Files.set_field(record, "behavior", Options.value(_behavior))
	_write_optional(record, "passiveCategory", Options.value(_passive_category), passive)
	_write_optional(record, "castingTime", casting, not passive)
	_write_optional(record, "channeling", true, not passive and _channeling.button_pressed)
	_write_optional(record, "cooldown", cooldown, not passive and cooldown > 0)
	_write_optional(record, "repeatable", true, not _scoped and _repeatable.button_pressed)
	if passive:
		record.erase(Files.field_key(record, "spiritPointCost"))
	elif Files.field(record, "spiritPointCost", null) != null or Options.value(_behavior) == "Meditate" \
		or spirit_cost.to_int() != int(_default_spirit_cost()):
		Files.set_field(record, "spiritPointCost", spirit_cost.to_int())
	_write_optional(record, "materialCost", {"kind": material_kind, "quantity": material_amount.to_int()}, not passive and not material_kind.is_empty())
	Files.set_field(record, "minimum", minimum.to_int())
	Files.set_field(record, "maximum", maximum.to_int())
	Files.set_field(record, "terms", terms)
	_write_optional(record, "testSkill", Options.value(_test_skill), _test.visible)
	_write_optional(record, "testAttribute", Options.value(_test_attribute), _test.visible)
	_write_optional(record, "resistance", Options.value(_resistance), _resistance_row.visible and not Options.value(_resistance).is_empty())
	_write_optional(record, "damageType", Options.value(_damage_type), _damage_row.visible)
	_write_optional(record, "target", "Caster" if Options.value(_behavior) == USE_ITEM_BEHAVIOR else Options.value(_target),
		Options.value(_behavior) == USE_ITEM_BEHAVIOR or (_target_row.visible and Options.value(_target) == "Caster"))
	_write_optional(record, "effects", effects, not effects.is_empty())
	_write_optional(record, "bonusType", Options.value(_bonus_type), _bonus_type_row.visible and not Options.value(_bonus_type).is_empty())
	record.erase(Files.field_key(record, "divideByTargetLife"))
	Files.set_field(record, "lifeScaling", life_scaling)
	return {"error": "", "record": record, "id": id}

func _save_power(automatic := false) -> void:
	if automatic and not _dirty:
		return
	_auto_save.cancel()
	var built := _build_record()
	if not built.error.is_empty():
		_status.text = built.error
		return
	var record: Dictionary = built.record
	var id: String = built.id
	var entries := _records.duplicate(true)
	if _selected < 0: entries.append(record)
	else: entries[_selected] = record
	if _scoped:
		_load({"ok": true, "data": entries, "error": "", "source": ""}, id, automatic)
		scoped_powers_changed.emit(entries)
		_status.text = "Power applied to the record."
		return
	var error := Files.save_array(PATH, entries, _snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_load(Files.read_array(PATH), id, automatic)
	_status.text = "Power saved. Restart the game to load the changes."

func _ask_removal() -> void:
	if _selected < 0: return
	var title := str(Files.field(_records[_selected], "name", "this power"))
	_remove_confirm.dialog_text = ("Remove %s and its Anima Stone and strategy links?" if _scoped
		else "Remove %s? Masters, monsters and encounters that use it lose it too.") % title
	_remove_confirm.popup_centered()

func _remove_power() -> void:
	if _scoped:
		var entries := _records.duplicate(true)
		entries.remove_at(_selected)
		_load({"ok": true, "data": entries, "error": "", "source": ""}, "")
		scoped_powers_changed.emit(entries)
		_status.text = "Power removed from the record."
		return
	var result := PowerRemoval.remove(_selected_id())
	_dirty = false
	_load(Files.read_array(PATH), "")
	_status.text = str(result.error) if not str(result.error).is_empty() else "Power removed. Restart the game to load the changes.%s" % result.summary

func _field(title: String, control: Control, parent: Control) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
	if control is LineEdit: control.text_changed.connect(func(_v: String) -> void: _mark_dirty())
	elif control is OptionButton: control.item_selected.connect(func(_i: int) -> void: _mark_dirty())

func _mark_dirty() -> void:
	if _loading: return
	_dirty = true
	_auto_save.schedule(_selected < 0)

func _discard_or(action: Callable) -> void:
	_auto_save.flush()
	if _dirty:
		_pending = action
		_confirm.popup_centered()
	else: action.call()

func _restore_selection() -> void:
	_list.deselect_all()
	for index in _list.item_count:
		if _list.get_item_metadata(index) == _selected:
			_list.select(index)
			return

func _selected_id() -> String:
	return str(Files.field(_records[_selected], "id", "")) if _selected >= 0 and _selected < _records.size() and _records[_selected] is Dictionary else ""

## Passive powers have their own tab; every other power is listed by its category.
static func _tab_of(record: Variant) -> String:
	if record is not Dictionary:
		return ""
	if str(Files.field(record, "behavior", "")) == PASSIVE_BEHAVIOR:
		return PASSIVE_TAB
	return str(Files.field(record, "category", ""))

## A new power takes the behaviors of the tab it is made in: the passive tab offers only Passive.
func _behaviors_of_tab() -> Dictionary:
	return {PASSIVE_BEHAVIOR: "Passive"} if _categories.selected == PASSIVE_TAB else BEHAVIORS

static func _default_spirit_cost() -> Variant:
	var config := Files.read_object("res://assets/data/game_config.json")
	var settings: Variant = Files.field(config.data, "spiritPoints", {}) if config.ok else {}
	return Files.field(settings, "defaultPowerCost", 20) if settings is Dictionary else 20

static func _stats(kind: String) -> Dictionary:
	match kind:
		"Attribute": return StatBonusFields.ATTRIBUTES
		"Skill": return StatBonusFields.SKILLS
		"Property": return StatBonusFields.PROPERTIES
	return {}

## The resistances to choose from, after the choice of having none, which makes the power test against a difficulty.
func _fill_resistances() -> void:
	_resistance.clear()
	_resistance.add_item("None")
	_resistance.set_item_metadata(0, "")
	for key in Files.keys_by_label(RESISTANCES):
		_resistance.add_item(RESISTANCES[key])
		_resistance.set_item_metadata(_resistance.item_count - 1, key)

static func _write_optional(record: Dictionary, key: String, value: Variant, present: bool) -> void:
	if present: Files.set_field(record, key, value)
	else: Files.erase_field(record, key)

static func _button(parent: Control, title: String, action: Callable) -> Button:
	var button := Button.new()
	button.text = title
	button.pressed.connect(action)
	parent.add_child(button)
	return button
