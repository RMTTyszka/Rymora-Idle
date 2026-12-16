@tool
extends TabContainer

## Tabs for the sections of one page, such as the attributes, skills and properties of a creature. Unlike [code]FormTabs[/code]
## the tabs do not scroll on their own: the page that holds them does.


func _init() -> void:
	size_flags_horizontal = Control.SIZE_EXPAND_FILL


## Adds [param section] as a tab named [param title].
func add_section(title: String, section: Control) -> void:
	section.name = title
	add_child(section)
