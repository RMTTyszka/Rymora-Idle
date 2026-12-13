@tool
extends "res://addons/rymora_content_editor/place_service_fields.gd"

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")

var _places := {}


func _init() -> void:
	super("Taverns", "Tavern", "No taverns at this place.")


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
	var add := Button.new()
	add.text = "Add gossip"
	add.pressed.connect(func() -> void:
		_add_gossip(entry, {})
		edited.emit()
	)
	details.add_child(add)
	details.add_child(entry.gossip_list)
	var gossips: Variant = original.get(_field_key(original, "gossips"), [])
	if gossips != null and gossips is not Array:
		_load_error = "The gossip list is invalid."
	elif gossips is Array:
		for gossip in gossips:
			_add_gossip(entry, gossip if gossip is Dictionary else {})


func _add_gossip(tavern: Dictionary, original: Dictionary) -> void:
	var fields := VBoxContainer.new()
	tavern.gossip_list.add_child(fields)
	var text := TextEdit.new()
	text.custom_minimum_size.y = 72
	text.wrap_mode = TextEdit.LINE_WRAPPING_BOUNDARY
	text.placeholder_text = "Gossip text"
	var source_text: Variant = original.get(_field_key(original, "text"))
	text.text = source_text if source_text is String else ""
	text.text_changed.connect(func() -> void: edited.emit())
	fields.add_child(text)
	var controls := HBoxContainer.new()
	fields.add_child(controls)
	var places := SearchablePicker.menu()
	places.text = "Places"
	controls.add_child(places)
	var popup := places.get_popup()
	popup.hide_on_checkable_item_selection = false
	var saved_ids: Variant = original.get(_field_key(original, "placeIds"))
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
	popup.index_pressed.connect(func(index: int) -> void:
		popup.toggle_item_checked(index)
		edited.emit()
	)
	var gossip := {"source": original, "id": str(original.get(_field_key(original, "id"), Files.new_guid())),
		"text": text, "places": popup, "fields": fields}
	tavern.gossips.append(gossip)
	var remove := Button.new()
	remove.text = "Remove"
	remove.pressed.connect(func() -> void:
		tavern.gossips.erase(gossip)
		fields.queue_free()
		edited.emit()
	)
	controls.add_child(remove)


func _write_details(entry: Dictionary, record: Dictionary) -> String:
	var gossips := []
	for index in entry.gossips.size():
		var gossip: Dictionary = entry.gossips[index]
		var text: String = gossip.text.text
		if text.strip_edges().is_empty():
			return "Gossip %d needs text." % (index + 1)
		var saved: Dictionary = gossip.source.duplicate(true)
		saved[_field_key(saved, "id")] = gossip.id
		saved[_field_key(saved, "text")] = text
		var place_ids := []
		var popup: PopupMenu = gossip.places
		for item in popup.item_count:
			if not popup.is_item_checked(item):
				continue
			var id: String = popup.get_item_metadata(item)
			if not _places.has(id):
				return "Gossip %d references an unknown place." % (index + 1)
			place_ids.append(id)
		var key := _field_key(saved, "placeIds")
		if place_ids.is_empty():
			saved.erase(key)
		else:
			saved[key] = place_ids
		gossips.append(saved)
	var key := _field_key(record, "gossips")
	if gossips.is_empty():
		record.erase(key)
	else:
		record[key] = gossips
	return ""
