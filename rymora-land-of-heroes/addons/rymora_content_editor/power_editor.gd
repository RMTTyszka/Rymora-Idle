@tool
extends VBoxContainer

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const MonsterFields = preload("res://addons/rymora_content_editor/monster_template_fields.gd")
const PATH := "res://assets/data/content/powers.json"
const BEHAVIORS := {"Heal": "Cura", "GoblinPunch": "Dano"}
const LIFE_DIRECTIONS := {"Lower": "Mais forte com menos vida", "Higher": "Mais forte com mais vida"}
const KINDS := {"Attribute": "Atributo", "Skill": "Perícia", "Property": "Propriedade"}
const PROPERTIES := {
	"Critical": "Crítico", "Resiliense": "Resiliência", "Hit": "Acerto", "PowerAttack": "Ataque de poder",
	"Evasion": "Evasão", "PowerDefense": "Defesa de poder", "SpiritPoints": "Pontos de espírito", "Life": "Vida",
	"ValiantPoints": "Pontos de bravura", "Protection": "Proteção", "Fortitude": "Fortitude", "AttackDamage": "Dano de ataque",
	"PowerDamage": "Dano de poder", "AttackSpeed": "Velocidade de ataque", "CastingSpeed": "Velocidade de conjuração",
	"CriticalDamage": "Dano crítico", "ArmorPenetration": "Penetração de armadura", "Reaction": "Reação", "Counter": "Contra-ataque", "Threat": "Ameaça"
}
const MAX_FLOAT := 3.4028234663852886e38

var _snapshot := {}
var _records: Array = []
var _selected := -1
var _dirty := false
var _loading := false
var _pending := Callable()
var _rows: Array[Dictionary] = []
var _list := ItemList.new()
var _form := VBoxContainer.new()
var _title := Label.new()
var _id := LineEdit.new()
var _name := LineEdit.new()
var _behavior := OptionButton.new()
var _casting := LineEdit.new()
var _minimum := LineEdit.new()
var _maximum := LineEdit.new()
var _life_enabled := CheckBox.new()
var _life_fields := VBoxContainer.new()
var _life_neutral := LineEdit.new()
var _life_coefficient := LineEdit.new()
var _life_direction := OptionButton.new()
var _terms := VBoxContainer.new()
var _save := Button.new()
var _status := Label.new()
var _confirm := ConfirmationDialog.new()

func _ready() -> void:
	var split := HSplitContainer.new()
	split.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(split)
	var browser := VBoxContainer.new()
	browser.custom_minimum_size.x = 240
	split.add_child(browser)
	var actions := HBoxContainer.new()
	browser.add_child(actions)
	_button(actions, "Novo", func() -> void: _discard_or(func() -> void: _display(-1)))
	_button(actions, "Recarregar", func() -> void: _discard_or(func() -> void: _load(Files.read_array(PATH), _selected_id())))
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
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.follow_focus = true
	detail.add_child(scroll)
	_form.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_form.add_theme_constant_override("separation", 8)
	scroll.add_child(_form)
	_title.add_theme_font_size_override("font_size", 19)
	_form.add_child(_title)
	_id.tooltip_text = "Identificador fixo usado nas estratégias e nos saves."
	var id_row := VBoxContainer.new()
	id_row.visible = false
	_form.add_child(id_row)
	_field("Identificador", _id, id_row)
	_field("Nome", _name)
	_fill(_behavior, BEHAVIORS, "Heal")
	_field("Efeito", _behavior)
	_field("Tempo de conjuração (segundos)", _casting)
	_field("Valor aleatório mínimo", _minimum)
	_field("Valor aleatório máximo", _maximum)
	_life_enabled.text = "Ajustar contribuições pela vida do alvo"
	_life_enabled.toggled.connect(func(enabled: bool) -> void:
		_life_fields.visible = enabled
		_mark_dirty()
	)
	_form.add_child(_life_enabled)
	_form.add_child(_life_fields)
	_field("Vida neutra do alvo (%)", _life_neutral, _life_fields)
	_field("Coeficiente da vida", _life_coefficient, _life_fields)
	_fill(_life_direction, LIFE_DIRECTIONS, "Lower")
	_field("Direção do ajuste", _life_direction, _life_fields)
	_life_neutral.tooltip_text = "Neste percentual, as contribuições permanecem inalteradas."
	_life_coefficient.tooltip_text = "Controla a intensidade da variação em relação à vida neutra."
	var explanation := Label.new()
	explanation.text = "Contribuições: valor do atributo, perícia ou propriedade multiplicado pelo coeficiente."
	explanation.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_form.add_child(explanation)
	_form.add_child(_terms)
	_button(_form, "Adicionar contribuição", func() -> void: _add_term({}); _mark_dirty())
	_save.text = "Salvar poder"
	_save.pressed.connect(_save_power)
	detail.add_child(_save)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	detail.add_child(_status)
	_confirm.title = "Alterações pendentes"
	_confirm.dialog_text = "Descartar as alterações deste formulário?"
	_confirm.get_ok_button().text = "Descartar"
	_confirm.get_cancel_button().text = "Continuar editando"
	_confirm.confirmed.connect(func() -> void:
		_dirty = false
		var action := _pending
		_pending = Callable()
		if action.is_valid(): action.call()
	)
	add_child(_confirm)
	reload_data()

func reload_data() -> void:
	var fresh := Files.read_array(PATH)
	if _snapshot.has("source") and fresh.ok and fresh.source == _snapshot.source:
		return
	if _dirty:
		_status.text = "O catálogo mudou no disco. O formulário foi mantido."
		return
	_load(fresh, _selected_id())

func _load(snapshot: Dictionary, selected_id: String) -> void:
	_snapshot = snapshot
	_list.clear()
	_records = snapshot.data
	_form.visible = snapshot.ok
	_save.disabled = not snapshot.ok
	if not snapshot.ok:
		_status.text = snapshot.error
		return
	var selection := -1
	var rows: Array[Dictionary] = []
	for i in _records.size():
		if _records[i] is not Dictionary:
			_form.visible = false
			_save.disabled = true
			_status.text = "Há um poder inválido no catálogo."
			return
		rows.append({"index": i, "name": str(_read_field(_records[i], "name", ""))})
		if str(_read_field(_records[i], "id", "")).nocasecmp_to(selected_id) == 0:
			selection = i
	rows.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return Files.name_before(a.name, b.name))
	for row in rows:
		_list.add_item(row.name)
		_list.set_item_metadata(_list.item_count - 1, row.index)
	if selection < 0 and not rows.is_empty(): selection = rows[0].index
	_display(selection)

func _display(index: int) -> void:
	if not _form.visible: return
	_loading = true
	_selected = index
	_restore_selection()
	var record: Dictionary = _records[index] if index >= 0 else {}
	_title.text = "Novo poder" if index < 0 else "Editar poder"
	_id.editable = index < 0
	_behavior.disabled = index >= 0
	_id.text = str(_read_field(record, "id", ""))
	if index < 0:
		_id.text = Files.new_guid()
	_name.text = str(_read_field(record, "name", ""))
	_select(_behavior, str(_read_field(record, "behavior", "Heal")))
	_casting.text = str(_read_field(record, "castingTime", 6))
	_minimum.text = _integer_text(_read_field(record, "minimum", 0))
	_maximum.text = _integer_text(_read_field(record, "maximum", 0))
	var raw_scaling: Variant = _read_field(record, "lifeScaling", null)
	var legacy := bool(_read_field(record, "divideByTargetLife", false))
	var scaling: Dictionary = raw_scaling if raw_scaling is Dictionary else {}
	_life_enabled.button_pressed = raw_scaling != null or legacy
	_life_fields.visible = _life_enabled.button_pressed
	_life_neutral.text = str(_read_field(scaling, "neutralPercent", 50)) if raw_scaling == null or raw_scaling is Dictionary else ""
	var coefficient: Variant = _read_field(scaling, "coefficient", 1)
	if coefficient is int or coefficient is float:
		_life_coefficient.text = str(absf(float(coefficient)))
		_select(_life_direction, "Higher" if coefficient < 0 else "Lower")
	else:
		_life_coefficient.text = ""
		_select(_life_direction, "Lower")
	for row in _rows:
		_terms.remove_child(row.panel)
		row.panel.queue_free()
	_rows.clear()
	var terms: Variant = _read_field(record, "terms", [])
	if terms is Array:
		for term in terms: _add_term(term if term is Dictionary else {"invalid": true})
	else:
		_add_term({"invalid": true})
	_loading = false
	_dirty = false
	_save.disabled = index < 0
	_status.text = ""

func _add_term(original: Dictionary) -> void:
	var panel := HFlowContainer.new()
	panel.add_theme_constant_override("h_separation", 8)
	_terms.add_child(panel)
	var kind := OptionButton.new()
	var stat := OptionButton.new()
	var multiplier := LineEdit.new()
	multiplier.custom_minimum_size.x = 90
	_fill(kind, KINDS, str(_read_field(original, "kind", "Attribute")))
	_fill(stat, _stats(_value(kind)), str(_read_field(original, "stat", "Strength")))
	multiplier.text = str(_read_field(original, "multiplier", 1))
	if original.has("invalid"): kind.select(-1)
	panel.add_child(kind)
	panel.add_child(stat)
	panel.add_child(multiplier)
	_button(panel, "Remover", func() -> void:
		for i in _rows.size():
			if _rows[i].panel == panel:
				_rows.remove_at(i)
				break
		_terms.remove_child(panel)
		panel.queue_free()
		_mark_dirty()
	)
	_rows.append({"panel": panel, "kind": kind, "stat": stat, "multiplier": multiplier, "source": original})
	kind.item_selected.connect(func(_i: int) -> void:
		_fill(stat, _stats(_value(kind)), "")
		if stat.item_count > 0: stat.select(0)
		_mark_dirty()
	)
	stat.item_selected.connect(func(_i: int) -> void: _mark_dirty())
	multiplier.text_changed.connect(func(_v: String) -> void: _mark_dirty())

func _save_power() -> void:
	var id := _id.text.strip_edges()
	var title := _name.text.strip_edges()
	if id.is_empty() or title.is_empty():
		_status.text = "Informe o identificador e o nome do poder."
		return
	for i in _records.size():
		if i != _selected and str(_read_field(_records[i], "id", "")).nocasecmp_to(id) == 0:
			_status.text = "Já existe um poder com esse identificador."
			return
	var casting := _number(_casting.text)
	var minimum := _minimum.text.strip_edges()
	var maximum := _maximum.text.strip_edges()
	if not is_finite(casting) or casting <= 0 or casting > MAX_FLOAT:
		_status.text = "Informe um tempo de conjuração maior que zero."
		return
	if not minimum.is_valid_int() or not maximum.is_valid_int() or minimum.to_int() < 0 or maximum.to_int() < minimum.to_int() or maximum.to_int() > 2147483647:
		_status.text = "Informe valores inteiros não negativos, com máximo maior ou igual ao mínimo."
		return
	if _value(_behavior).is_empty():
		_status.text = "Selecione o efeito."
		return
	var life_scaling: Variant = null
	if _life_enabled.button_pressed:
		var neutral := _number(_life_neutral.text)
		var coefficient := _number(_life_coefficient.text)
		if not is_finite(neutral) or neutral < 0 or neutral > 100:
			_status.text = "Informe uma vida neutra entre 0 e 100%."
			return
		if not is_finite(coefficient) or coefficient < 0 or coefficient > MAX_FLOAT or _value(_life_direction).is_empty():
			_status.text = "Informe um coeficiente não negativo e selecione a direção do ajuste."
			return
		var previous: Variant = _read_field(_records[_selected], "lifeScaling", null) if _selected >= 0 else null
		life_scaling = previous.duplicate(true) if previous is Dictionary else {}
		_write_field(life_scaling, "neutralPercent", neutral)
		_write_field(life_scaling, "coefficient", -coefficient if _value(_life_direction) == "Higher" else coefficient)
	var terms: Array = []
	for row in _rows:
		var multiplier := _number(row.multiplier.text)
		if _value(row.kind).is_empty() or _value(row.stat).is_empty() or not is_finite(multiplier) or absf(multiplier) > MAX_FLOAT:
			_status.text = "Revise o tipo, a característica e o coeficiente das contribuições."
			return
		var term: Dictionary = row.source.duplicate(true)
		_write_field(term, "kind", _value(row.kind))
		_write_field(term, "stat", _value(row.stat))
		_write_field(term, "multiplier", multiplier)
		terms.append(term)
	var record: Dictionary = _records[_selected].duplicate(true) if _selected >= 0 else {}
	_write_field(record, "id", id)
	_write_field(record, "name", title)
	_write_field(record, "behavior", _value(_behavior))
	_write_field(record, "castingTime", casting)
	_write_field(record, "minimum", minimum.to_int())
	_write_field(record, "maximum", maximum.to_int())
	_write_field(record, "terms", terms)
	record.erase(_key(record, "divideByTargetLife"))
	_write_field(record, "lifeScaling", life_scaling)
	var entries := _records.duplicate(true)
	if _selected < 0: entries.append(record)
	else: entries[_selected] = record
	var error := Files.save_array(PATH, entries, _snapshot.source)
	if not error.is_empty():
		_status.text = error
		return
	_load(Files.read_array(PATH), id)
	_status.text = "Poder salvo. Reinicie o jogo para carregar as alterações."

func _field(title: String, control: Control, parent: Control = _form) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
	if control is LineEdit: control.text_changed.connect(func(_v: String) -> void: _mark_dirty())
	elif control is OptionButton: control.item_selected.connect(func(_i: int) -> void: _mark_dirty())

func _mark_dirty() -> void:
	if _loading: return
	_dirty = true
	_save.disabled = false
	_status.text = "Alterações ainda não salvas."

func _discard_or(action: Callable) -> void:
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
	return str(_read_field(_records[_selected], "id", "")) if _selected >= 0 and _selected < _records.size() and _records[_selected] is Dictionary else ""

static func _integer_text(value: Variant) -> String:
	if value is float and is_finite(value) and value == floorf(value) and absf(value) <= 2147483647:
		return str(int(value))
	return str(value)

static func _number(value: String) -> float:
	var input := value.strip_edges().replace(",", ".")
	return input.to_float() if input.is_valid_float() else NAN

static func _stats(kind: String) -> Dictionary:
	match kind:
		"Attribute": return MonsterFields.ATTRIBUTES
		"Skill": return MonsterFields.SKILLS
		"Property": return PROPERTIES
	return {}

static func _fill(option: OptionButton, options: Dictionary, selected: String) -> void:
	option.clear()
	for key in Files.keys_by_label(options):
		option.add_item(options[key])
		option.set_item_metadata(option.item_count - 1, key)
	_select(option, selected)

static func _select(option: OptionButton, selected: String) -> void:
	option.select(-1)
	for i in option.item_count:
		if str(option.get_item_metadata(i)).nocasecmp_to(selected) == 0:
			option.select(i)
			return

static func _value(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option.selected >= 0 else ""

static func _key(record: Dictionary, key: String) -> String:
	for existing in record:
		if str(existing).nocasecmp_to(key) == 0: return existing
	return key

static func _read_field(record: Dictionary, key: String, fallback: Variant) -> Variant:
	return record.get(_key(record, key), fallback)

static func _write_field(record: Dictionary, key: String, value: Variant) -> void:
	record[_key(record, key)] = value

static func _button(parent: Control, title: String, action: Callable) -> void:
	var button := Button.new()
	button.text = title
	button.pressed.connect(action)
	parent.add_child(button)
