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
	monster.display({"equipmentPools": {"MainHand": ["sword-id", "Lost blade"]}})
	var main_hand = monster._panels["MainHand"]

	_check(_row_texts(main_hand) == ["Lost blade (missing or incompatible)", "Sword"], "Only added equipment is listed, sorted by name")
	_check(not main_hand._empty.visible, "The empty state is hidden while equipment is listed")
	_check(_picker_texts(main_hand) == ["Axe", "Mace"], "The picker offers only equipment not yet added")
	_check(main_hand._title.text.ends_with("(2)"), "The slot shows how many items it has")
	_check(_all_panels_visible(monster), "Every slot is shown at once")

	main_hand._picker.select(1)
	main_hand._add_picked_item()
	_check(_row_texts(main_hand).has("Mace") and _picker_texts(main_hand) == ["Axe"], "Adding moves the picked equipment into the list")

	main_hand.remove_item("Lost blade")
	main_hand.remove_item("sword-id")
	_check(_row_texts(main_hand) == ["Mace"], "Removing takes equipment out of the list")
	_check(monster.serialize().get("pools", {}).get("MainHand", []) == ["mace-id"], "Saved pools keep equipment ids")

	main_hand._picker.select(0)
	main_hand._add_picked_item()
	main_hand._picker.select(0)
	main_hand._add_picked_item()
	_check(main_hand._picker.disabled and main_hand._add.disabled, "Adding is disabled once every compatible item is listed")

	var head = monster._panels["Head"]
	_check(_row_texts(head).is_empty() and head._empty.visible, "A slot without equipment shows the empty state")
	_check(head._picker.disabled and head._add.disabled, "A slot without candidates cannot add equipment")

	_check_natural_gear(monster)

	monster.queue_free()
	if not _failed:
		print("Monster equipment list checks passed")
	quit(1 if _failed else 0)


func _check_natural_gear(monster: Node) -> void:
	monster._add_candidate("Chest", "Armor", "armor-id")
	monster.display({
		"equipmentPools": {"MainHand": ["sword-id"], "Chest": ["armor-id"]},
		"naturalWeapon": {"size": "Heavy", "damageCategory": "Smashing"},
	})
	var main_hand = monster._panels["MainHand"]
	_check(main_hand._source.visible and not main_hand._picker_row.visible, "A natural main hand hides the equipment picker")
	_check(monster._panels["Chest"]._picker_row.visible, "Other slots keep their own picker")
	var saved: Dictionary = monster.serialize()
	_check(saved.error.is_empty() and not saved.pools.has("MainHand"), "A natural slot saves no equipment")
	_check(saved.natural.get("naturalWeapon", {}) == {"size": "Heavy", "damageCategory": "Smashing"}, "The natural weapon is saved")
	_check(not saved.natural.has("naturalArmor"), "No natural armor is saved when the chest uses equipment")

	main_hand._on_source_selected(main_hand.SOURCE_EQUIPMENT)
	_check(main_hand._picker_row.visible and not monster.serialize().natural.has("naturalWeapon"), "Switching back to equipment drops the natural weapon")
	main_hand._on_source_selected(main_hand.SOURCE_NATURAL)
	_check(monster.serialize().natural.get("naturalWeapon", {}).get("size", "") == "Heavy", "The natural weapon values survive a switch")

	_check(not monster._panels["Head"].has_natural_option(), "Slots other than main hand and chest have no source choice")

	monster.display({"naturalArmor": "Light"})
	_check(monster.serialize().error == "Select at least one main hand weapon or a natural weapon.", "A monster needs a weapon source")
	monster.display({"naturalWeapon": {"size": "Light", "damageCategory": "Cutting"}, "naturalArmor": "Light"})
	_check(monster.serialize().natural.get("naturalArmor", "") == "Light", "The natural armor category is saved")
	monster.display({"naturalWeapon": {"size": "Light"}})
	_check(not monster.serialize().error.is_empty(), "A natural weapon needs size and damage category")
	_check(MonsterFields.has_main_hand({"naturalWeapon": {"size": "Light", "damageCategory": "Cutting"}}, {}), "A natural weapon counts as a main hand")


func _row_texts(panel: Node) -> Array:
	var texts: Array = []
	for row in panel._list.get_children():
		if not row.is_queued_for_deletion():
			texts.append(row.get_child(0).text)
	return texts


func _picker_texts(panel: Node) -> Array:
	var texts: Array = []
	for index in panel._picker.item_count:
		if not panel._picker.is_item_disabled(index):
			texts.append(panel._picker.get_item_text(index))
	return texts


func _all_panels_visible(monster: Node) -> bool:
	return monster._panels.size() == MonsterFields.SLOTS.size() \
		and monster._panels.values().all(func(panel: Control) -> bool: return panel.is_visible_in_tree())


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
