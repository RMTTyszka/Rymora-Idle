@tool
extends TabBar

## Tabs that split a catalog by category. A click only asks for the change, so the
## owner can confirm unsaved edits before calling select().

signal change_requested(category: String)

var selected := ""
var _categories: Array = []


func _init(choices: Dictionary) -> void:
	clip_tabs = false
	_categories = choices.keys()
	for category in _categories:
		add_tab(choices[category])
	selected = _categories[0]
	tab_changed.connect(_on_tab_changed)


func select(category: String) -> void:
	selected = category
	_show(category)


func _on_tab_changed(index: int) -> void:
	var category: String = _categories[index]
	if category == selected:
		return
	_show(selected)
	change_requested.emit(category)


func _show(category: String) -> void:
	set_block_signals(true)
	current_tab = _categories.find(category)
	set_block_signals(false)
