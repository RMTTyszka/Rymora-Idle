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

	monster.queue_free()
	if not _failed:
		print("Monster equipment list checks passed")
	quit(1 if _failed else 0)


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
