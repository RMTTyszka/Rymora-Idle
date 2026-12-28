extends SceneTree

const Options = preload("res://addons/rymora_content_editor/option_choices.gd")
const Sandbox = preload("res://tools/check_sandbox.gd")

const EquipmentEditorScript = preload("res://addons/rymora_content_editor/equipment_editor.gd")
const MonsterFields = preload("res://addons/rymora_content_editor/monster_template_fields.gd")
var _failed := false

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	Sandbox.enter()
	var editor = EquipmentEditorScript.new()
	root.add_child(editor)
	var catalogs := {
		EquipmentEditorScript.WEAPONS_PATH: {"ok": true, "source": "weapons", "data": [
			{"name": "Sword", "slot": "MainHand"},
			{"name": "Dagger", "slot": "Offhand"},
		]},
		EquipmentEditorScript.EQUIPMENT_PATH: {"ok": true, "source": "equipment", "data": [
			{"name": "Shield", "slot": "Offhand"},
			{"name": "Boots", "slot": "Feet"},
			{"name": "Ring", "slot": "Finger"},
			{"name": "Old left ring", "slot": "FingerLeft"},
			{"name": "Old right ring", "slot": "FingerRight"},
		]},
	}
	editor._load_catalogs(catalogs, "")
	_assert(editor._slot_buttons.size() == EquipmentEditorScript.ALL_SLOTS.size(), "Every slot has a visible button")
	_assert(not editor._slot_buttons.has("Extra") and not MonsterFields.SLOTS.has("Extra"), "Extra is not offered for equipment or monster slots")
	_assert(editor._slot_buttons["MainHand"].button_pressed, "The active slot button is selected")
	_assert(editor._list.item_count == 1, "Main hand shows only its equipment")
	_assert(editor._name.editable, "Existing equipment names can be edited")
	var guid: String = EquipmentEditorScript.Files.new_guid()
	_assert(guid.length() == 36 and guid[14] == "4" and guid[19] in ["8", "9", "a", "b"], "New identifiers are UUID version 4")
	_assert(editor._list.get_item_text(0) == "Sword", "The list does not repeat the selected slot")
	_assert(not editor._kind_row.visible, "A fixed equipment type does not occupy a form field")
	_assert(editor._trait_checks.has("Ranged") and editor._trait_checks.has("Exotic"), "Weapons expose both traits")
	_assert(not editor._trait_checks["Ranged"].button_pressed and not editor._trait_checks["Exotic"].button_pressed, "Weapons without traits have unchecked controls")
	editor._display_item(-1)
	Options.select(editor._size, "Light")
	Options.select(editor._damage_category, "Cutting")
	editor._trait_checks["Ranged"].button_pressed = true
	editor._trait_checks["Exotic"].button_pressed = true
	var weapon_record := {}
	editor._weight.text = "1"
	_assert(editor._apply_fields(weapon_record).is_empty() and weapon_record.get("traits") == ["Ranged", "Exotic"], "Both selected traits are saved on a weapon")
	catalogs[EquipmentEditorScript.WEAPONS_PATH].data[0]["traits"] = weapon_record.traits
	editor._display_item(0)
	_assert(editor._trait_checks["Ranged"].button_pressed and editor._trait_checks["Exotic"].button_pressed, "Saved traits reappear when editing")
	editor._display_item(-1)
	_assert(not editor._trait_checks["Ranged"].button_pressed and not editor._trait_checks["Exotic"].button_pressed, "Creating a new weapon resets traits")
	editor._set_active_slot("Offhand")
	_assert(editor._list.item_count == 2, "Offhand shows weapons and other equipment")
	_assert(editor._list.get_item_text(0) == "Dagger" and editor._list.get_item_text(1) == "Shield", "Offhand items show their names without repeating the slot")
	editor._display_item(-1)
	_assert(editor._kind_row.visible and editor._kind.item_count == 4, "Offhand offers weapons, shields, catalysts and other items")
	for kind in ["Shield", "Catalyst"]:
		Options.select(editor._kind, kind)
		editor._show_kind()
		var offhand_record := {}
		editor._weight.text = "1"
		if kind == "Shield":
			_assert(not editor._apply_fields({}).is_empty(), "A shield needs its size")
			Options.select(editor._shield_size, "Medium")
		_assert(editor._apply_fields(offhand_record).is_empty() and offhand_record.get("slot") == "Offhand" and offhand_record.get("kind") == kind, "Offhand type is preserved when creating %s" % kind)
		_assert(kind != "Shield" or (offhand_record.get("size") == "Medium" and not offhand_record.has("weight")), "A shield saves its size and follows the material rule")
		_assert(EquipmentEditorScript._kind_for(EquipmentEditorScript.EQUIPMENT_PATH, offhand_record) == kind, "Saved offhand types are recognized when reopened")
	_assert(EquipmentEditorScript.DAMAGE_CATEGORIES.size() == 3 and EquipmentEditorScript.DAMAGE_CATEGORIES.has("Cutting") and EquipmentEditorScript.DAMAGE_CATEGORIES.has("Piercing") and EquipmentEditorScript.DAMAGE_CATEGORIES.has("Smashing"), "Weapon damage categories are cutting, piercing and smashing")
	editor._set_active_slot("Feet")
	editor._display_item(-1)
	_assert(editor._list.item_count == 1 and editor._list.get_item_text(0) == "Boots", "Feet filters items")
	_assert(Options.value(editor._kind) == "Other", "Feet uses the appropriate type")
	_assert(not editor._kind_row.visible, "Feet hides the fixed equipment type")
	editor._name.text = "Sword"
	editor._save_item()
	_assert(editor._status.text.contains("already exists"), "Names must be unique across all slots")
	editor._mark_dirty()
	editor._slot_buttons["Offhand"].button_pressed = true
	editor._slot_buttons["Offhand"].pressed.emit()
	_assert(editor._active_slot == "Feet" and editor._slot_buttons["Feet"].button_pressed and not editor._slot_buttons["Offhand"].button_pressed, "Changing slots preserves unsaved edits until confirmed")
	editor._discard_changes()
	_assert(editor._active_slot == "Offhand" and editor._slot_buttons["Offhand"].button_pressed and editor._list.item_count == 2, "Confirming discard opens the selected slot")
	editor._set_active_slot("Head")
	_assert(editor._empty.visible and not editor._list.visible and editor._selected == -1, "An empty slot explains how to create equipment")
	_assert(editor._name.editable, "The form is ready to create equipment in an empty slot")
	_assert(editor._slot_buttons.has("Finger") and not editor._slot_buttons.has("FingerLeft") and not editor._slot_buttons.has("FingerRight"), "The equipment catalog has one finger category")
	editor._set_active_slot("Finger")
	_assert(editor._list.item_count == 3, "The finger category includes new and legacy rings")
	var legacy_record: Dictionary = editor._item_at(1).duplicate(true)
	editor._weight.text = "1"
	_assert(editor._apply_fields(legacy_record).is_empty() and legacy_record.slot == "Finger", "Editing a legacy ring stores the shared category")
	var monster = MonsterFields.new()
	root.add_child(monster)
	for side in MonsterFields.SLOTS:
		monster._slot_candidates[side] = {}
	monster._add_equipment_candidates(catalogs[EquipmentEditorScript.EQUIPMENT_PATH].data)
	monster._add_equipment_candidates([{"id": guid, "name": "Renamed ring", "slot": "Finger"}])
	_assert(monster._slot_candidates["FingerLeft"].has(guid) and monster._candidate_labels[guid] == "Renamed ring", "Monster equipment stores ids and displays names")
	for side in ["FingerLeft", "FingerRight"]:
		_assert(monster._slot_candidates[side].size() == 4, "Each finger position offers all rings")
	monster._slot_candidates["MainHand"] = {"sword": "Sword"}
	monster.display({"equipmentPools": {"MainHand": ["Sword"], "Extra": ["Old item"]}})
	_assert(monster.serialize().get("pools", {}).get("Extra", []) == ["Old item"], "Editing an old monster preserves its hidden legacy slot")
	monster.queue_free()
	for slot in EquipmentEditorScript.ALL_SLOTS:
		editor._set_active_slot(slot)
		editor._display_item(-1)
		_assert(editor._active_slot == slot and editor._slot_buttons[slot].button_pressed, "New equipment uses slot %s" % slot)
		if slot != "MainHand" and slot != "Offhand" and slot != "Chest":
			var record := {}
			editor._weight.text = "1"
			_assert(editor._apply_fields(record).is_empty() and record.get("slot") == slot, "Equipment saves its selected slot")
	editor._display_item(-1)
	_assert(Options.value(editor._crafting_kind).is_empty() and not editor._crafting_quantity_row.visible, "New equipment is not craftable until a material kind is chosen")
	var plain_record := {"craftingMaterialKind": "Ore", "craftingMaterialQuantity": 2}
	editor._weight.text = "1"
	_assert(editor._apply_fields(plain_record).is_empty() and not plain_record.has("craftingMaterialKind") and not plain_record.has("craftingMaterialQuantity"), "Clearing the material kind makes equipment not craftable")
	Options.select(editor._crafting_kind, "Timber")
	editor._show_crafting_quantity()
	editor._crafting_quantity.text = "3"
	var crafted_record := {}
	editor._weight.text = "1"
	_assert(editor._crafting_quantity_row.visible and editor._apply_fields(crafted_record).is_empty() and crafted_record.get("craftingMaterialKind") == "Timber" and crafted_record.get("craftingMaterialQuantity") == 3, "Crafting material kind and quantity are saved")
	editor._crafting_quantity.text = "0"
	_assert(not editor._apply_fields({}).is_empty(), "Material quantity must be a positive whole number")
	editor._crafting_quantity.text = "3"
	editor._weight.text = "2,5"
	var weighted_record := {}
	_assert(editor._apply_fields(weighted_record).is_empty() and is_equal_approx(weighted_record.get("weight"), 2.5), "Equipment weight accepts a decimal comma")
	editor._weight.text = "-1"
	_assert(not editor._apply_fields({}).is_empty(), "Equipment weight cannot be negative")
	editor._weight.text = ""
	_assert(not editor._apply_fields({}).is_empty(), "Equipment weight is required")
	catalogs[EquipmentEditorScript.WEAPONS_PATH].data[0]["weight"] = 4.5
	editor._set_active_slot("MainHand")
	editor._load_catalogs(catalogs, "Sword")
	_assert(editor._weight.text == "4.5", "Saved weight reappears when editing")
	if not _failed:
		print("Equipment editor slot checks passed")
	Sandbox.leave()
	quit(1 if _failed else 0)

func _assert(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
