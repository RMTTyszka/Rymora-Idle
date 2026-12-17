@tool
extends TabContainer

## Tabs for a long form: every page scrolls on its own, so the pages never nest scrolls.

const PAGE_SEPARATION := 10
const PAGE_MARGIN := 8


func _init() -> void:
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	size_flags_vertical = Control.SIZE_EXPAND_FILL


## Adds a tab named [param title] and returns the column its fields go into.
func add_page(title: String) -> VBoxContainer:
	var scroll := ScrollContainer.new()
	scroll.name = title
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	add_child(scroll)
	var margin := MarginContainer.new()
	margin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	for side in ["left", "top", "right", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, PAGE_MARGIN)
	scroll.add_child(margin)
	var page := VBoxContainer.new()
	page.add_theme_constant_override("separation", PAGE_SEPARATION)
	margin.add_child(page)
	return page


## Shows or hides the tab of [param page]; hiding the open tab opens the first one.
func set_page_visible(page: Control, shown: bool) -> void:
	var index := _tab_index(page)
	set_tab_hidden(index, not shown)
	if not shown and current_tab == index:
		current_tab = 0


## Opens the tab of [param page].
func show_page(page: Control) -> void:
	var index := _tab_index(page)
	if not is_tab_hidden(index):
		current_tab = index


func _tab_index(page: Control) -> int:
	return get_tab_idx_from_control(page.get_parent().get_parent())


## Adds a tab named [param title] at position [param index] and returns the column its fields go into.
func insert_page(title: String, index: int) -> VBoxContainer:
	var page := add_page(title)
	move_child(page.get_parent().get_parent(), index)
	set_tab_title(index, title)
	return page


## Takes away the tab of [param page].
func remove_page(page: Control) -> void:
	var scroll := page.get_parent().get_parent()
	remove_child(scroll)
	scroll.queue_free()


func set_page_title(page: Control, title: String) -> void:
	set_tab_title(_tab_index(page), title)
