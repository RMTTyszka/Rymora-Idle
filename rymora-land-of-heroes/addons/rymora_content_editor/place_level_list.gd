@tool
extends VBoxContainer

## The levels of a place, edited one at a time: a picker at the top chooses the level shown below it. The list always
## ends with an empty "New level" ready to use, and the first level is always there: its encounters are also the ones
## met when traveling or gathering on the place's tile.

signal changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const LevelPage = preload("res://addons/rymora_content_editor/place_level_page.gd")
const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const LEVELS := "levels"
const LEGACY_ENCOUNTERS := "encounters"
const LEGACY_CHANCES := "encounterChances"
const NEW_TITLE := "New level"

var _picker: OptionButton
var _pages := VBoxContainer.new()
var _levels: Array[Node] = []


func _ready() -> void:
	add_theme_constant_override("separation", 10)
	var header := HBoxContainer.new()
	header.add_theme_constant_override("separation", 8)
	var label := Label.new()
	label.text = "Level"
	header.add_child(label)
	_picker = SearchablePicker.option()
	_picker.custom_minimum_size.x = 200
	_picker.item_selected.connect(_select)
	header.add_child(_picker)
	add_child(header)
	add_child(HSeparator.new())
	add_child(_pages)


## Shows the levels of [param place]. A place saved before levels existed shows its encounters as its first level.
func show_levels(place: Dictionary) -> void:
	for page in _levels:
		_pages.remove_child(page)
		page.queue_free()
	_levels.clear()
	var levels: Variant = Files.field(place, LEVELS)
	if levels is Array:
		for level in levels:
			if level is Dictionary:
				_add_level(level)
	elif Files.field(place, LEGACY_ENCOUNTERS) is Array:
		_add_level({LEGACY_ENCOUNTERS: Files.field(place, LEGACY_ENCOUNTERS), LEGACY_CHANCES: Files.field(place, LEGACY_CHANCES)})
	_ensure_blank_level()
	_select(0)


## Reads the monster and item catalogs again. Returns an error text, empty on success.
func reload_catalogs() -> String:
	for page in _levels:
		var error: String = page.reload_catalogs()
		if not error.is_empty():
			return error
	return ""


## The levels ready to save: {ok, error, levels}. Once a place has a boss or more than one level, every level needs
## encounters, and only the last level can be without a boss.
func validated() -> Dictionary:
	var pages := _filled_pages()
	var levels: Array = []
	for index in pages.size():
		var result: Dictionary = pages[index].validated(_saved_title(index))
		if not result.ok:
			return _failure(pages[index], result.error)
		levels.append(result.level)
	if pages.size() > 1 or pages.any(func(page: Node) -> bool: return page.has_boss()):
		for index in pages.size():
			if not pages[index].has_encounters():
				return _failure(pages[index], "%s needs at least 1 encounter." % _saved_title(index))
			if index < pages.size() - 1 and not pages[index].has_boss():
				return _failure(pages[index], "%s needs a boss to reach %s." % [_saved_title(index), _saved_title(index + 1)])
	return {"ok": true, "levels": levels}


## Writes the validated levels into [param place], dropping the encounters it kept before levels existed.
static func store(place: Dictionary, levels: Array) -> void:
	place.erase(Files.field_key(place, LEGACY_ENCOUNTERS))
	place.erase(Files.field_key(place, LEGACY_CHANCES))
	if levels.is_empty():
		place.erase(Files.field_key(place, LEVELS))
	else:
		place[Files.field_key(place, LEVELS)] = levels


func _filled_pages() -> Array[Node]:
	var pages: Array[Node] = []
	for page in _levels:
		if not page.is_blank():
			pages.append(page)
	return pages


func _failure(page: Node, error: String) -> Dictionary:
	_select(_levels.find(page))
	return {"ok": false, "error": error}


func _add_level(source: Dictionary) -> void:
	var page := LevelPage.new(source)
	_levels.append(page)
	_pages.add_child(page)
	page.visible = false
	page.changed.connect(_on_level_changed)
	page.removed.connect(_remove_level.bind(page))


func _remove_level(page: Node) -> void:
	var index := _levels.find(page)
	_levels.remove_at(index)
	_pages.remove_child(page)
	page.queue_free()
	_ensure_blank_level()
	_select(mini(index, _levels.size() - 1))
	changed.emit()


## Shows the level at [param index] and hides the others.
func _select(index: int) -> void:
	for position in _levels.size():
		_levels[position].visible = position == index
	_picker.select(index)


## Keeps one empty level at the end of the list, ready to be used, after the first level, which is always there.
func _ensure_blank_level() -> void:
	while _levels.size() < 2 or not _levels.back().is_blank():
		_add_level({})
	_refresh_picker()


func _refresh_picker() -> void:
	var selected := _picker.selected
	_picker.clear()
	for index in _levels.size():
		_picker.add_item(_title(index))
	if selected >= 0 and selected < _levels.size():
		_picker.select(selected)


## The first level is always "Level 1"; the empty level after the others is the new one.
func _title(index: int) -> String:
	var is_new: bool = index > 0 and index == _levels.size() - 1 and _levels[index].is_blank()
	return NEW_TITLE if is_new else "Level %d" % (index + 1)


## The name of a level as it is saved, counting only the levels that are filled in.
static func _saved_title(index: int) -> String:
	return "Level %d" % (index + 1)


func _on_level_changed() -> void:
	_ensure_blank_level()
	changed.emit()
