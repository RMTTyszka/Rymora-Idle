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
	monster._pool_slot.select(_slot_index(monster, "MainHand"))
	monster._render_pool()

	_check(_row_texts(monster) == ["Lost blade (missing or incompatible)", "Sword"], "Only added equipment is listed, sorted by name")
	_check(not monster._pool_empty.visible, "The empty state is hidden while equipment is listed")
	_check(_picker_texts(monster) == ["Axe", "Mace"], "The picker offers only equipment not yet added")
	_check(monster._pool_slot.get_item_text(monster._pool_slot.selected).ends_with("(2)"), "The slot shows how many items it has")

	monster._pool_picker.select(1)
	monster._add_picked_item()
	_check(_row_texts(monster).has("Mace") and _picker_texts(monster) == ["Axe"], "Adding moves the picked equipment into the list")

	monster._remove_pool_item("MainHand", "Lost blade")
	monster._remove_pool_item("MainHand", "sword-id")
	_check(_row_texts(monster) == ["Mace"], "Removing takes equipment out of the list")
	_check(monster.serialize().get("pools", {}).get("MainHand", []) == ["mace-id"], "Saved pools keep equipment ids")

	monster._pool_picker.select(0)
	monster._add_picked_item()
	monster._pool_picker.select(0)
	monster._add_picked_item()
	_check(monster._pool_picker.disabled and monster._pool_add.disabled, "Adding is disabled once every compatible item is listed")

	monster._pool_slot.select(_slot_index(monster, "Head"))
	monster._render_pool()
	_check(_row_texts(monster).is_empty() and monster._pool_empty.visible, "A slot without equipment shows the empty state")
	_check(monster._pool_picker.disabled and monster._pool_add.disabled, "A slot without candidates cannot add equipment")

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
	monster._pool_slot.select(_slot_index(monster, "MainHand"))
	monster._render_pool()
	_check(monster._source_row.visible and not monster._picker_row.visible, "A natural main hand hides the equipment picker")
	_check(monster._pool_slot.get_item_text(monster._pool_slot.selected) == "Main hand (natural)", "The slot is labeled natural")
	var saved: Dictionary = monster.serialize()
	_check(saved.error.is_empty() and not saved.pools.has("MainHand"), "A natural slot saves no equipment")
	_check(saved.natural.get("naturalWeapon", {}) == {"size": "Heavy", "damageCategory": "Smashing"}, "The natural weapon is saved")
	_check(not saved.natural.has("naturalArmor"), "No natural armor is saved when the chest uses equipment")

	monster._on_source_selected(MonsterFields.SOURCE_EQUIPMENT)
	_check(monster._picker_row.visible and not monster.serialize().natural.has("naturalWeapon"), "Switching back to equipment drops the natural weapon")
	monster._on_source_selected(MonsterFields.SOURCE_NATURAL)
	_check(monster.serialize().natural.get("naturalWeapon", {}).get("size", "") == "Heavy", "The natural weapon values survive a switch")

	monster._pool_slot.select(_slot_index(monster, "Head"))
	monster._render_pool()
	_check(not monster._source_row.visible, "Slots other than main hand and chest have no source choice")

	monster.display({"naturalArmor": "Light"})
	monster._pool_slot.select(_slot_index(monster, "Chest"))
	monster._render_pool()
	_check(monster.serialize().error == "Select at least one main hand weapon or a natural weapon.", "A monster needs a weapon source")
	monster.display({"naturalWeapon": {"size": "Light", "damageCategory": "Cutting"}, "naturalArmor": "Light"})
	_check(monster.serialize().natural.get("naturalArmor", "") == "Light", "The natural armor category is saved")
	monster.display({"naturalWeapon": {"size": "Light"}})
	_check(not monster.serialize().error.is_empty(), "A natural weapon needs size and damage category")
	_check(MonsterFields.has_main_hand({"naturalWeapon": {"size": "Light", "damageCategory": "Cutting"}}, {}), "A natural weapon counts as a main hand")


func _row_texts(monster: Node) -> Array:
	var texts: Array = []
	for row in monster._pool_list.get_children():
		if not row.is_queued_for_deletion():
			texts.append(row.get_child(0).text)
	return texts


func _picker_texts(monster: Node) -> Array:
	var texts: Array = []
	for index in monster._pool_picker.item_count:
		if not monster._pool_picker.is_item_disabled(index):
			texts.append(monster._pool_picker.get_item_text(index))
	return texts


func _slot_index(monster: Node, slot: String) -> int:
	for index in monster._pool_slot.item_count:
		if monster._pool_slot.get_item_metadata(index) == slot:
			return index
	return -1


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
