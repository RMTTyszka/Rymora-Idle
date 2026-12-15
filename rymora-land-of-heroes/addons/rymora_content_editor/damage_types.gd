@tool
extends RefCounted

## The damage types of the game: the physical ones a weapon has by its shape, and the elements.

const PHYSICAL := {"Smashing": "Smashing", "Piercing": "Piercing", "Cutting": "Cutting"}
const ELEMENTS := {
	"Fire": "Fire", "Cold": "Cold", "Electricity": "Electricity", "Holy": "Holy", "Unholy": "Unholy", "Acid": "Acid",
	"Poison": "Poison",
}
const ALL := {
	"Smashing": "Smashing", "Piercing": "Piercing", "Cutting": "Cutting",
	"Fire": "Fire", "Cold": "Cold", "Electricity": "Electricity", "Holy": "Holy", "Unholy": "Unholy", "Acid": "Acid",
	"Poison": "Poison",
}


## Fills the picker with the types in the order of the game, after a "None" entry when [param none_label] is not empty,
## and selects [param selected]; with nothing selected it keeps the "None" entry or no entry.
static func fill(option: OptionButton, types: Dictionary, selected: String, none_label := "") -> void:
	option.clear()
	if not none_label.is_empty():
		option.add_item(none_label)
		option.set_item_metadata(0, "")
	for key in types:
		option.add_item(str(types[key]))
		option.set_item_metadata(option.item_count - 1, key)
	option.select(-1)
	select(option, selected)


static func select(option: OptionButton, selected: String) -> void:
	option.select(-1)
	for index in option.item_count:
		if str(option.get_item_metadata(index)).nocasecmp_to(selected) == 0:
			option.select(index)
			return


static func value(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option != null and option.selected >= 0 else ""
