extends SceneTree

const MonsterFields = preload("res://addons/rymora_content_editor/monster_template_fields.gd")
var _failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var monster = MonsterFields.new()
	root.add_child(monster)
	for slot in MonsterFields.SLOTS:
		monster._slot_candidates[slot] = {}
	monster._add_candidate("MainHand", "Sword", "sword-id")
	monster._add_candidate("MainHand", "Axe", "axe-id")
	monster._add_candidate("MainHand", "Mace", "mace-id")
	monster.display({"equipmentPools": {"MainHand": ["sword-id"]}})
	var main_hand = monster._panels["MainHand"]

	_check(_picker_texts(main_hand) == ["None", "Axe", "Mace", "Sword"], "The field offers none plus every compatible item, sorted by name")
	_check(main_hand._picker.get_item_text(main_hand._picker.selected) == "Sword", "The field shows the current value")
	_check(_all_panels_visible(monster), "Every slot is shown at once")
	_check(not _has_button(monster), "No slot has an Add button")

	main_hand._picker.select(2)
	main_hand._on_item_selected(2)
	_check(monster.serialize().get("pools", {}).get("MainHand", []) == ["mace-id"], "Picking an item replaces the slot's value and saves its id")

	main_hand._picker.select(0)
	main_hand._on_item_selected(0)
	_check(not monster.serialize().get("pools", {}).has("MainHand") and not monster.serialize().error.is_empty(), "Clearing the field empties the slot")

	monster.display({"equipmentPools": {"MainHand": ["Lost blade"]}})
	_check(main_hand._picker.get_item_text(main_hand._picker.selected) == "Lost blade (missing or incompatible)", "A stored item that no longer fits is flagged")
	_check(not monster.serialize().error.is_empty(), "A missing item blocks saving")

	monster.display({"equipmentPools": {"MainHand": ["sword-id", "axe-id"]}})
	_check(monster.serialize().get("pools", {}).get("MainHand", []) == ["sword-id", "axe-id"], "A record with several items keeps them until the field changes")
	main_hand._picker.select(3)
	main_hand._on_item_selected(3)
	_check(monster.serialize().get("pools", {}).get("MainHand", []) == ["sword-id"], "Changing the field replaces every stored item")

	var head = monster._panels["Head"]
	_check(_picker_texts(head) == ["None"], "A slot without candidates offers only none")

	_check_natural_gear(monster)

	monster.queue_free()
	if not _failed:
		print("Monster equipment list checks passed")
	quit(1 if _failed else 0)


func _check_natural_gear(monster: Node) -> void:
	monster._add_candidate("Chest", "Armor", "armor-id")
	var heavy_claws := {"kind": "Weapon", "size": "Heavy", "damageCategory": "Smashing"}
	monster.display({
		"equipmentPools": {"MainHand": ["sword-id"], "Chest": ["armor-id"]},
		"naturalGear": {"MainHand": heavy_claws},
	})
	var main_hand = monster._panels["MainHand"]
	_check(main_hand._source.visible and not main_hand._picker.visible, "A natural main hand hides the equipment picker")
	_check(monster._panels["Chest"]._picker.visible, "Other slots keep their own picker")
	var saved: Dictionary = monster.serialize()
	_check(saved.error.is_empty() and not saved.pools.has("MainHand"), "A natural slot saves no equipment")
	_check(saved.natural.get("MainHand", {}) == heavy_claws, "The natural weapon is saved")
	_check(not saved.natural.has("Chest"), "No natural armor is saved when the chest uses equipment")

	main_hand._on_source_selected(main_hand.SOURCE_EQUIPMENT)
	_check(main_hand._picker.visible and not monster.serialize().natural.has("MainHand"), "Switching back to equipment drops the natural weapon")
	main_hand._on_source_selected(main_hand.SOURCE_NATURAL)
	_check(monster.serialize().natural.get("MainHand", {}).get("size", "") == "Heavy", "The natural weapon values survive a switch")

	var light_claws := {"kind": "Weapon", "size": "Light", "damageCategory": "Cutting"}
	monster.display({"naturalGear": {"Chest": {"kind": "Armor", "category": "Light"}}})
	_check(monster.serialize().error == "Select at least one main hand weapon or a natural weapon.", "A monster needs a weapon source")
	monster.display({"naturalGear": {"MainHand": light_claws, "Chest": {"kind": "Armor", "category": "Light"}}})
	_check(monster.serialize().natural.get("Chest", {}) == {"kind": "Armor", "category": "Light"}, "The natural armor category is saved")
	monster.display({"naturalGear": {"MainHand": {"kind": "Weapon", "size": "Light"}}})
	_check(not monster.serialize().error.is_empty(), "A natural weapon needs size and damage category")
	_check(MonsterFields.has_main_hand({"naturalGear": {"MainHand": light_claws}}, {}), "A natural weapon counts as a main hand")

	_check_offhand_and_pieces(monster, light_claws)
	_check_all_natural(monster)


func _check_offhand_and_pieces(monster: Node, light_claws: Dictionary) -> void:
	monster.display({"naturalGear": {"MainHand": light_claws, "Offhand": {"kind": "None"}, "Head": {"kind": "None"}}})
	var saved: Dictionary = monster.serialize()
	_check(saved.natural.get("Offhand", {}) == {"kind": "None"}, "A natural offhand can hold nothing")
	_check(saved.natural.get("Head", {}) == {"kind": "None"}, "A natural piece saves no stats")
	_check(not saved.natural.has("Neck"), "Slots left on equipment save no natural gear")
	var offhand = monster._panels["Offhand"]
	_check(offhand._natural._kind.get_item_text(0) == "None" and offhand._natural._kind.get_item_count() == 3, "The offhand offers None, Weapon and Shield, starting at None")
	monster.display({"naturalGear": {"MainHand": light_claws, "Offhand": {"kind": "Shield", "size": "Heavy"}}})
	_check(monster.serialize().natural.get("Offhand", {}) == {"kind": "Shield", "size": "Heavy"}, "A natural shield is saved with its size")
	var offhand_claws := {"kind": "Weapon", "size": "Medium", "damageCategory": "Piercing"}
	monster.display({"naturalGear": {"MainHand": light_claws, "Offhand": offhand_claws}})
	_check(monster.serialize().natural.get("Offhand", {}) == offhand_claws, "A natural offhand weapon keeps its size and damage type")
	_check(not monster._panels["Head"]._natural._kind.get_parent().visible, "A slot with a single natural kind shows no type choice")


func _check_all_natural(monster: Node) -> void:
	monster.display({"equipmentPools": {"MainHand": ["sword-id"]}})
	monster._use_natural_everywhere()
	_check(monster._panels.values().all(func(panel: Control) -> bool: return panel.uses_natural()), "The shortcut marks every slot natural")
	var saved: Dictionary = monster.serialize()
	_check(saved.error == "Select the natural weapon's size and damage category.", "The shortcut leaves the main hand weapon to be chosen")
	monster._panels["MainHand"]._natural.display({"kind": "Weapon", "size": "Light", "damageCategory": "Cutting"})
	monster._panels["Chest"]._natural.display({"kind": "Armor", "category": "Light"})
	saved = monster.serialize()
	_check(saved.error.is_empty() and saved.pools.is_empty() and saved.natural.size() == MonsterFields.SLOTS.size(), "Every slot is saved as natural")
	_check(saved.natural.Offhand == {"kind": "None"}, "The offhand starts at None")


func _picker_texts(panel: Node) -> Array:
	var texts: Array = []
	for index in panel._picker.item_count:
		texts.append(panel._picker.get_item_text(index))
	return texts


func _has_button(node: Node) -> bool:
	if node is Button and not node is OptionButton and node.text.begins_with("Add"):
		return true
	return node.get_children().any(func(child: Node) -> bool: return _has_button(child))


func _all_panels_visible(monster: Node) -> bool:
	return monster._panels.size() == MonsterFields.SLOTS.size() \
		and monster._panels.values().all(func(panel: Control) -> bool: return panel.is_visible_in_tree())


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
