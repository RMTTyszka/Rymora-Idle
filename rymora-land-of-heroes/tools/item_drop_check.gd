extends SceneTree

const Records = preload("res://addons/rymora_content_editor/record_editor.gd")
var _failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	_check_items()
	_check_drops()
	quit(1 if _failed else 0)


func _check_items() -> void:
	var items = Records.new()
	items.configure(Records.Catalog.ITEMS)
	root.add_child(items)
	items._load_snapshot({"ok": true, "source": "i", "data": [
		{"id": "fang-id", "name": "Wolf Fang", "level": 2, "weight": 0.5, "basePrice": 30, "icon": "res://icon.svg", "ingredient": true, "sellable": true}]}, "fang-id")
	_check(items._item_fields._icon_preview.texture != null and items._item_fields._icon_name.text == "icon.svg", "The icon is previewed")
	_check(items._key.text == "Wolf Fang" and items._level.text == "2" and items._weight.text == "0.5", "The item fields are shown")
	_check(items._item_fields._uses["ingredient"].button_pressed and not items._item_fields._uses["consumable"].button_pressed,
		"The item uses are shown")
	items._item_fields._uses["consumable"].button_pressed = true
	items._weight.text = "0,25"
	var record := {"id": "fang-id"}
	items._item_fields._change_icon("")
	_check(items._apply_fields(record).is_empty(), "A valid item is accepted")
	_check(record.level == 2 and is_equal_approx(record.weight, 0.25), "Level and weight are saved")
	_check(record.ingredient and record.sellable and record.consumable, "Every use can be marked at once")
	_check(not record.has("icon"), "Clearing the icon removes it")
	_check(record.basePrice == 30, "The base price is saved")
	items._weight.text = "-1"
	_check(not items._apply_fields({}).is_empty(), "A negative weight is rejected")
	items._weight.text = "1"
	items._item_fields._price._inputs[3].text = "-5"
	_check(not items._apply_fields({}).is_empty(), "A negative base price is rejected")
	items._item_fields._price._inputs[3].text = "abc"
	_check(not items._apply_fields({}).is_empty(), "A base price that is not a number is rejected")


func _check_drops() -> void:
	var monsters = Records.new()
	monsters.configure(Records.Catalog.MONSTERS)
	root.add_child(monsters)
	monsters._archetypes = {"fighter-id": "Fighter"}
	monsters._fill_archetype_option("fighter-id")
	monsters._fill_race_option("")
	var fields = monsters._monster_fields
	for slot in fields.SLOTS:
		fields._slot_candidates[slot] = {}
	fields._add_candidate("MainHand", "Sword", "sword-id")
	fields.display({"equipmentPools": {"MainHand": ["sword-id"]}})
	var drops = monsters._drop_fields
	drops._item_names = {"fang-id": {"id": "fang-id", "name": "Wolf Fang"}, "bone-id": {"id": "bone-id", "name": "Bone"}}
	drops.display({"drops": [{"item": "fang-id", "chance": 12.5, "quantity": 2}]})
	_check(drops._rows[0].chance == "12.5" and drops._rows[0].quantity == "2", "Chance and quantity are shown")
	_check(_texts(_item_picker(0)) == ["Select an item", "Bone", "Wolf Fang"] and _item_picker(0).get_item_text(_item_picker(0).selected) == "Wolf Fang",
		"The item field shows the current drop")

	_check(_texts(_item_picker(1)) == ["Select an item", "Bone"], "The empty row at the end offers only items not listed yet")
	_check(monsters._apply_fields({}).is_empty(), "A row without an item is left out when saving")
	drops._replace(drops._rows[1], "bone-id")
	_check(drops._rows[1].item == "bone-id", "Picking an item fills the row")
	var record := {}
	_check(not monsters._apply_fields(record).is_empty(), "A drop without a chance is rejected")
	_row("bone-id").chance = "0,5"
	record = {}
	_check(monsters._apply_fields(record).is_empty(), "Decimal chances with a comma are accepted")
	_check(record.drops.size() == 2 and _drop(record, "bone-id").chance == 0.5 and _drop(record, "bone-id").quantity == 1,
		"A new drop is saved with its chance and a quantity of 1")
	for invalid in ["0", "100.5", "abc"]:
		_row("bone-id").chance = invalid
		_check(not monsters._apply_fields({}).is_empty(), "Chance %s is rejected" % invalid)
	_row("bone-id").chance = "100"
	_row("bone-id").quantity = "0"
	_check(not monsters._apply_fields({}).is_empty(), "A quantity of 0 is rejected")

	drops._remove_row(_row("bone-id"))
	drops._remove_row(_row("fang-id"))
	record = {"drops": [{"item": "fang-id", "chance": 1}]}
	_check(monsters._apply_fields(record).is_empty() and not record.has("drops"), "Removing every drop removes the list")
	_check(drops._rows.size() == 1 and drops._rows[0].item.is_empty(), "An empty drop list keeps one empty row")
	_check_anima_stone(monsters)

	drops.display({"drops": [{"item": "lost-id", "chance": 5}]})
	_check(not monsters._apply_fields({}).is_empty(), "A drop of a deleted item is rejected")


func _check_anima_stone(monsters: Node) -> void:
	var powers: Node = monsters._monster_powers
	var stone: Node = monsters._monster_anima
	powers._power_names = {"heal": {"id": "heal", "name": "Heal"}, "punch": {"id": "punch", "name": "Punch"}}
	powers.display({"powerIds": ["punch"]})
	_check(not stone._enabled.button_pressed, "Anima Stones are optional")
	stone._enabled.button_pressed = true
	_check(_texts(stone._power) == ["Punch"], "Anima Stones can teach only the monster's powers")
	stone._power.select(0)
	stone._power.item_selected.emit(0)
	stone._chance.text = "2,5"
	stone._quantity.text = "3"
	var record := {}
	_check(monsters._apply_fields(record).is_empty(), "The monster editor accepts an Anima Stone")
	var saved: Dictionary = record.get("animaStone", {})
	_check(saved.get("powerId") == "punch" and saved.get("chance") == 2.5 and saved.get("requiredQuantity") == 3,
		"The linked power, chance and quantity are saved")
	stone.display(JSON.parse_string(JSON.stringify(record)))
	_check(monsters._apply_fields(record).is_empty() and record.get("animaStone", {}) == saved,
		"The editor reopens the stone and preserves its item ID")
	stone.display({"PowerIds": ["punch"], "AnimaStone": {
		"ItemId": saved.get("itemId"), "PowerId": "punch", "Chance": 2.5, "RequiredQuantity": 3,
	}})
	_check(monsters._apply_fields(record).is_empty() and record.get("animaStone", {}) == saved,
		"Anima Stone fields with different casing preserve their values")
	powers._remove_at(powers._learned.find("punch"))
	_check(not monsters._apply_fields(record).is_empty(), "A stone requires a power the monster still knows")
	stone._enabled.button_pressed = false
	_check(monsters._apply_fields(record).is_empty() and not record.has("animaStone"), "Disabling the drop removes its configuration")


func _item_picker(row: int) -> OptionButton:
	var grid: Node = root.get_child(root.get_child_count() - 1)._drop_fields._grid
	return grid.get_child(4 + row * 4)


func _row(item: String) -> Dictionary:
	for row in (root.get_child(root.get_child_count() - 1)._drop_fields._rows):
		if row.item == item:
			return row
	return {}


func _drop(record: Dictionary, item: String) -> Dictionary:
	for drop in record.drops:
		if drop.item == item:
			return drop
	return {}


func _texts(option: OptionButton) -> Array:
	var texts := []
	for index in option.item_count:
		texts.append(option.get_item_text(index))
	return texts


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
