@tool
extends RefCounted

## The single searchable field used for one catalog entry: it shows the chosen entry, opens a filter when clicked and
## offers only the entries no other row of the same list has taken.

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const Files = preload("res://addons/rymora_content_editor/content_files.gd")

const MISSING_SUFFIX := " (missing)"


static func create() -> OptionButton:
	var picker := SearchablePicker.option()
	picker.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	picker.fit_to_longest_item = false
	return picker


## Fills [param picker] from [param entries], a dictionary of lowercase id to {"id", "name"}, and selects [param current].
## [param taken] holds the lowercase ids other rows already use. An id missing from the catalog stays selected and is flagged.
static func fill(picker: OptionButton, entries: Dictionary, taken: Dictionary, current: String, placeholder: String) -> void:
	picker.clear()
	picker.add_item(placeholder)
	picker.set_item_metadata(0, "")
	picker.set_item_disabled(0, true)
	var keys: Array = entries.keys().filter(func(key: String) -> bool: return key == current.to_lower() or not taken.has(key))
	keys.sort_custom(func(a: String, b: String) -> bool: return Files.name_before(str(entries[a].name), str(entries[b].name)))
	for key: String in keys:
		picker.add_item(str(entries[key].name))
		picker.set_item_metadata(picker.item_count - 1, str(entries[key].id))
	if not current.is_empty() and not entries.has(current.to_lower()):
		picker.add_item(current + MISSING_SUFFIX)
		picker.set_item_metadata(picker.item_count - 1, current)
	picker.select(_index_of(picker, current))


## The id the picker shows, empty while nothing is chosen.
static func value(picker: OptionButton) -> String:
	return str(picker.get_item_metadata(picker.selected)) if picker.selected >= 0 else ""


static func _index_of(picker: OptionButton, id: String) -> int:
	for index in picker.item_count:
		if not id.is_empty() and str(picker.get_item_metadata(index)).nocasecmp_to(id) == 0:
			return index
	return 0
