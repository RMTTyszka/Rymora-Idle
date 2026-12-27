@tool
extends VBoxContainer

## What lets a party rest outside a Safe place: how many units cover it (one per living hero or one for the whole party) and the
## percentage of the encounter chance it takes away at level 1 and at level 20. The levels in between are worked out. An item
## with no coverage is no shelter.

signal edited

const COVERAGE := "shelterCoverage"
const AT_LEVEL_1 := "shelterReductionAtLevel1"
const AT_TOP_LEVEL := "shelterReductionAtTopLevel"
const COVERAGES := {"": "Not a shelter", "Hero": "One per hero", "Party": "One for the party"}

var _coverage := OptionButton.new()
var _reductions := VBoxContainer.new()
var _at_level_1 := LineEdit.new()
var _at_top_level := LineEdit.new()


func _init() -> void:
	add_theme_constant_override("separation", 8)
	for key in COVERAGES:
		_coverage.add_item(COVERAGES[key])
		_coverage.set_item_metadata(_coverage.item_count - 1, key)
	_coverage.item_selected.connect(func(_index: int) -> void:
		_show_reductions()
		edited.emit()
	)
	_add_row(self, "Rest shelter", _coverage)
	_reductions.add_theme_constant_override("separation", 8)
	add_child(_reductions)
	for field: LineEdit in [_at_level_1, _at_top_level]:
		field.text_changed.connect(func(_text: String) -> void: edited.emit())
	_add_row(_reductions, "Encounter chance reduction at level 1 (%)", _at_level_1)
	_add_row(_reductions, "Encounter chance reduction at level 20 (%)", _at_top_level)


func display(record: Dictionary) -> void:
	_select(str(record.get(COVERAGE, "")))
	_at_level_1.text = _amount_text(record.get(AT_LEVEL_1))
	_at_top_level.text = _amount_text(record.get(AT_TOP_LEVEL))
	_show_reductions()


## Writes the fields into [param record] and returns an error text, or an empty text when they are valid.
func apply(record: Dictionary) -> String:
	var coverage := str(_coverage.get_item_metadata(_coverage.selected))
	if coverage.is_empty():
		for key in [COVERAGE, AT_LEVEL_1, AT_TOP_LEVEL]:
			record.erase(key)
		return ""
	var at_level_1 := _percentage(_at_level_1)
	var at_top_level := _percentage(_at_top_level)
	if at_level_1 < 0 or at_top_level < 0:
		return "Enter each reduction as a whole percentage from 0 to 100."
	if at_top_level < at_level_1:
		return "The reduction at level 20 cannot be lower than at level 1."
	record[COVERAGE] = coverage
	record[AT_LEVEL_1] = at_level_1
	record[AT_TOP_LEVEL] = at_top_level
	return ""


## The whole percentage in [param field], or -1 when it is not one from 0 to 100.
static func _percentage(field: LineEdit) -> int:
	var text := field.text.strip_edges()
	return text.to_int() if text.is_valid_int() and text.to_int() >= 0 and text.to_int() <= 100 else -1


static func _amount_text(value: Variant) -> String:
	return str(int(value)) if value is int or value is float else "0"


func _select(coverage: String) -> void:
	for index in range(_coverage.item_count):
		if str(_coverage.get_item_metadata(index)) == coverage:
			_coverage.select(index)
			return
	_coverage.select(0)


func _show_reductions() -> void:
	_reductions.visible = not str(_coverage.get_item_metadata(_coverage.selected)).is_empty()


static func _add_row(parent: Control, title: String, control: Control) -> void:
	var label := Label.new()
	label.text = title
	parent.add_child(label)
	parent.add_child(control)
