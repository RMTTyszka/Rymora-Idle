@tool
extends RefCounted

## The levels of a place, one form tab each. The list always ends with an empty level ready to use, and the first level
## is always there: its encounters are also the ones met when traveling or gathering on the place's tile.

signal changed

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const LevelPage = preload("res://addons/rymora_content_editor/place_level_page.gd")
const FormTabs = preload("res://addons/rymora_content_editor/form_tabs.gd")
const LEVELS := "levels"
const LEGACY_ENCOUNTERS := "encounters"
const LEGACY_CHANCES := "encounterChances"
const NEW_TITLE := "New level"

var _tabs: FormTabs
var _first_tab: int
# One {column, page} per level, in order; the column is the tab's content and the page the level's fields.
var _levels: Array[Dictionary] = []
var _shown := true


## The level tabs go into [param tabs], starting at position [param first_tab].
func _init(tabs: FormTabs, first_tab: int) -> void:
	_tabs = tabs
	_first_tab = first_tab


## Shows the levels of [param place]. A place saved before levels existed shows its encounters as its first level.
func show_levels(place: Dictionary) -> void:
	for level in _levels:
		_tabs.remove_page(level.column)
	_levels.clear()
	var levels: Variant = Files.field(place, LEVELS)
	if levels is Array:
		for level in levels:
			if level is Dictionary:
				_add_level(level)
	elif Files.field(place, LEGACY_ENCOUNTERS) is Array:
		_add_level({LEGACY_ENCOUNTERS: Files.field(place, LEGACY_ENCOUNTERS), LEGACY_CHANCES: Files.field(place, LEGACY_CHANCES)})
	_ensure_blank_level()


## Reads the monster and item catalogs again. Returns an error text, empty on success.
func reload_catalogs() -> String:
	for level in _levels:
		var error: String = level.page.reload_catalogs()
		if not error.is_empty():
			return error
	return ""


## Shows the level tabs only where the place can have encounters.
func set_shown(shown: bool) -> void:
	_shown = shown
	for level in _levels:
		_tabs.set_page_visible(level.column, shown)


func has_content() -> bool:
	return _filled_pages().size() > 0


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
	for level in _levels:
		if not level.page.is_blank():
			pages.append(level.page)
	return pages


func _failure(page: Node, error: String) -> Dictionary:
	for level in _levels:
		if level.page == page:
			_tabs.show_page(level.column)
	return {"ok": false, "error": error}


func _add_level(source: Dictionary) -> void:
	var column: VBoxContainer = _tabs.insert_page(NEW_TITLE, _first_tab + _levels.size())
	var page := LevelPage.new(source)
	var level := {"column": column, "page": page}
	_levels.append(level)
	column.add_child(page)
	_tabs.set_page_visible(column, _shown)
	page.changed.connect(_on_level_changed)
	page.removed.connect(_remove_level.bind(level))


func _remove_level(level: Dictionary) -> void:
	var index := _levels.find(level)
	_levels.remove_at(index)
	_tabs.remove_page(level.column)
	_ensure_blank_level()
	_tabs.show_page(_levels[mini(index, _levels.size() - 1)].column)
	changed.emit()


## Keeps one empty level at the end of the list, ready to be used, after the first level, which is always there.
func _ensure_blank_level() -> void:
	while _levels.size() < 2 or not _levels.back().page.is_blank():
		_add_level({})
	_refresh_titles()


func _refresh_titles() -> void:
	for index in _levels.size():
		_tabs.set_page_title(_levels[index].column, _title(index))


## The first level is always "Level 1"; the empty level after the others is the new one.
func _title(index: int) -> String:
	var is_new: bool = index > 0 and index == _levels.size() - 1 and _levels[index].page.is_blank()
	return NEW_TITLE if is_new else "Level %d" % (index + 1)


## The name of a level as it is saved, counting only the levels that are filled in.
static func _saved_title(index: int) -> String:
	return "Level %d" % (index + 1)


func _on_level_changed() -> void:
	_ensure_blank_level()
	changed.emit()
