@tool
extends "res://addons/rymora_content_editor/place_service_fields.gd"

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

const MAX_TOTAL := 1000000

var _places := {}


func _init() -> void:
	super("Taverns", "Tavern")


func load_taverns(value: Variant, places: Array) -> void:
	_places.clear()
	for place in places:
		if place is not Dictionary or place.get("id") is not String or place.get("name") is not String:
			continue
		var id: String = place.id.to_lower()
		if not id.is_empty():
			_places[id] = place.name
	load_entries(value)


func _add_details(row: HBoxContainer, original: Dictionary, entry: Dictionary) -> void:
	var details := VBoxContainer.new()
	details.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(details)
	entry.gossips = []
	entry.gossip_list = VBoxContainer.new()
	details.add_child(entry.gossip_list)
	var gossips: Variant = original.get(Files.field_key(original, "gossips"), [])
	if gossips != null and gossips is not Array:
		_load_error = "The gossip list is invalid."
	elif gossips is Array:
		for gossip in gossips:
			_add_gossip(entry, gossip if gossip is Dictionary else {})
	_ensure_blank_gossip(entry)


func _add_gossip(tavern: Dictionary, original: Dictionary) -> void:
	var fields := VBoxContainer.new()
	tavern.gossip_list.add_child(fields)
	var text := TextEdit.new()
	text.custom_minimum_size.y = 72
	text.wrap_mode = TextEdit.LINE_WRAPPING_BOUNDARY
	text.placeholder_text = "Gossip text"
	var source_text: Variant = original.get(Files.field_key(original, "text"))
	text.text = source_text if source_text is String else ""
	fields.add_child(text)
	var controls := HBoxContainer.new()
	fields.add_child(controls)
	var places := SearchablePicker.menu()
	places.text = "Places"
	controls.add_child(places)
	var total_label := Label.new()
	total_label.text = "Total"
	controls.add_child(total_label)
	var total := SpinBox.new()
	total.min_value = 0
	total.max_value = MAX_TOTAL
	total.step = 1
	total.suffix = "progress"
	total.custom_minimum_size.x = 170
	var source_total: Variant = original.get(Files.field_key(original, "requiredProgress"))
	total.value = int(source_total) if source_total is float or source_total is int else 0
	controls.add_child(total)
	var popup := places.get_popup()
	popup.hide_on_checkable_item_selection = false
	var saved_ids: Variant = original.get(Files.field_key(original, "placeIds"))
	var selected := {}
	if saved_ids is Array:
		for id in saved_ids:
			selected[str(id).to_lower()] = true
	var options := _places.duplicate()
	for id in selected:
		if not options.has(id):
			options[id] = id
	for id in Files.keys_by_label(options):
		popup.add_check_item(options[id])
		var index := popup.item_count - 1
		popup.set_item_metadata(index, id)
		popup.set_item_checked(index, selected.has(id))
	places.disabled = popup.item_count == 0
	var gossip := {"source": original, "id": str(original.get(Files.field_key(original, "id"), Files.new_guid())),
		"text": text, "places": popup, "total": total, "fields": fields}
	text.text_changed.connect(func() -> void: _gossip_edited(tavern))
	total.value_changed.connect(func(_value: float) -> void: _touch(tavern))
	popup.index_pressed.connect(func(index: int) -> void:
		popup.toggle_item_checked(index)
		_gossip_edited(tavern)
	)
	tavern.gossips.append(gossip)
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(func() -> void:
		tavern.gossips.erase(gossip)
		fields.queue_free()
		_ensure_blank_gossip(tavern)
		_touch(tavern)
	)
	controls.add_child(remove)
	gossip["remove"] = remove


## Keeps one empty gossip at the end of the tavern, ready to be used.
func _ensure_blank_gossip(tavern: Dictionary) -> void:
	if tavern.gossips.is_empty() or not _gossip_is_blank(tavern.gossips.back()):
		_add_gossip(tavern, {})
	for gossip in tavern.gossips:
		gossip.remove.visible = not _gossip_is_blank(gossip)


func _gossip_edited(tavern: Dictionary) -> void:
	_ensure_blank_gossip(tavern)
	_touch(tavern)


static func _gossip_is_blank(gossip: Dictionary) -> bool:
	var popup: PopupMenu = gossip.places
	for item in popup.item_count:
		if popup.is_item_checked(item):
			return false
	return gossip.text.text.strip_edges().is_empty()


func _write_details(entry: Dictionary, record: Dictionary) -> String:
	var gossips := []
	for index in entry.gossips.size():
		var gossip: Dictionary = entry.gossips[index]
		if _gossip_is_blank(gossip):
			continue
		var text: String = gossip.text.text
		if text.strip_edges().is_empty():
			return "Gossip %d needs text." % (index + 1)
		if gossip.total.value < 1:
			return "Gossip %d needs a total above 0." % (index + 1)
		var saved: Dictionary = gossip.source.duplicate(true)
		saved[Files.field_key(saved, "id")] = gossip.id
		saved[Files.field_key(saved, "text")] = text
		saved[Files.field_key(saved, "requiredProgress")] = int(gossip.total.value)
		var place_ids := []
		var popup: PopupMenu = gossip.places
		for item in popup.item_count:
			if not popup.is_item_checked(item):
				continue
			var id: String = popup.get_item_metadata(item)
			if not _places.has(id):
				return "Gossip %d references an unknown place." % (index + 1)
			place_ids.append(id)
		var key := Files.field_key(saved, "placeIds")
		if place_ids.is_empty():
			saved.erase(key)
		else:
			saved[key] = place_ids
		gossips.append(saved)
	var key := Files.field_key(record, "gossips")
	if gossips.is_empty():
		record.erase(key)
	else:
		record[key] = gossips
	return ""
