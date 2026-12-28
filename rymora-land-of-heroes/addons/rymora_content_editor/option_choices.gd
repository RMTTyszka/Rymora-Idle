@tool
extends RefCounted

## What every editor form does with an OptionButton whose items carry the stored value as metadata.

const Files = preload("res://addons/rymora_content_editor/content_files.gd")


## Offers [param choices] (stored value to label) in the order of their labels and selects [param selected].
static func fill(option: OptionButton, choices: Dictionary, selected: String) -> void:
	option.clear()
	for value in Files.keys_by_label(choices):
		add(option, choices[value], value)
	select(option, selected)


static func add(option: OptionButton, label: String, value: String) -> void:
	option.add_item(label)
	option.set_item_metadata(option.item_count - 1, value)


## Selects the item that stores [param selected], whatever its case, or nothing when there is none.
static func select(option: OptionButton, selected: String) -> void:
	option.select(-1)
	for index in option.item_count:
		if str(option.get_item_metadata(index)).nocasecmp_to(selected) == 0:
			option.select(index)
			return


## The stored value of the selected item, empty while nothing is selected.
static func value(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option != null and option.selected >= 0 else ""
