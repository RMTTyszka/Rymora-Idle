@tool
extends PanelContainer

## An effect a race or creature record uses: one picked from the effect catalog, or one written in the record itself.
## A reaction needs the effect's minimum duration; an innate effect never ends, so it has none.

signal edited
signal removed

const SearchablePicker = preload("res://src/Godot/Presentation/searchable_picker.gd")
const EffectCatalog = preload("res://addons/rymora_content_editor/effect_catalog.gd")
const ContentFields = preload("res://addons/rymora_content_editor/effect_content_fields.gd")
const SOURCE_CATALOG := "Catalog"
const SOURCE_WRITTEN := "Written"
const SOURCES := [[SOURCE_CATALOG, "Existing effect"], [SOURCE_WRITTEN, "New effect"]]

var _source := OptionButton.new()
var _catalog := SearchablePicker.option()
var _written := VBoxContainer.new()
var _name := LineEdit.new()
var _content: ContentFields
var _remove := Button.new()
var _source_record: Dictionary


func _init(original: Dictionary, with_duration: bool, removable := true) -> void:
	_source_record = original
	var body := VBoxContainer.new()
	body.add_theme_constant_override("separation", 8)
	add_child(body)
	var header := HFlowContainer.new()
	header.add_theme_constant_override("h_separation", 8)
	body.add_child(header)
	for entry in SOURCES:
		_source.add_item(entry[1])
		_source.set_item_metadata(_source.item_count - 1, entry[0])
	_source.item_selected.connect(func(_index: int) -> void:
		_update_rows()
		edited.emit()
	)
	header.add_child(_source)
	_fill_catalog(str(original.get("effectId", "")))
	_catalog.item_selected.connect(func(_index: int) -> void: edited.emit())
	header.add_child(_catalog)
	if removable:
		_remove.text = "Remove"
		_remove.pressed.connect(func() -> void: removed.emit())
		header.add_child(_remove)
	_written.add_theme_constant_override("separation", 8)
	body.add_child(_written)
	var name_label := Label.new()
	name_label.text = "Name"
	_written.add_child(name_label)
	_name.text = str(original.get("name", ""))
	_name.text_changed.connect(func(_text: String) -> void: edited.emit())
	_written.add_child(_name)
	_content = ContentFields.new(original, with_duration)
	_content.edited.connect(func() -> void: edited.emit())
	_written.add_child(_content)
	_source.select(1 if original.has("parts") and not original.has("effectId") else 0)
	_update_rows()


## Whether no effect is chosen yet: the empty row at the end of the list.
func is_blank() -> bool:
	return _source_record.is_empty() and not _is_written() and (_catalog.selected < 0 or str(_catalog.get_item_metadata(_catalog.selected)).is_empty())


## The empty row has nothing to remove.
func refresh_remove() -> void:
	_remove.visible = not is_blank()


## Returns {"error": "", "value": Dictionary}: {"effectId"} for a catalog effect, or the written effect with its name and parts.
func serialize() -> Dictionary:
	if _is_written():
		var name := _name.text.strip_edges()
		if name.is_empty():
			return {"error": "Name every new effect."}
		var content := _content.serialize()
		if not content.error.is_empty():
			return content
		var value: Dictionary = content.content
		value["name"] = name
		value.erase("effectId")
		return {"error": "", "value": value}
	var id := str(_catalog.get_item_metadata(_catalog.selected)) if _catalog.selected >= 0 else ""
	if id.is_empty():
		return {"error": "Select every effect."}
	return {"error": "", "value": {"effectId": id}}


func _is_written() -> bool:
	return _source.selected >= 0 and str(_source.get_item_metadata(_source.selected)) == SOURCE_WRITTEN


func _update_rows() -> void:
	_catalog.visible = not _is_written()
	_written.visible = _is_written()


func _fill_catalog(selected_id: String) -> void:
	_catalog.clear()
	for effect in EffectCatalog.load_summaries().effects:
		_catalog.add_item(effect.name)
		_catalog.set_item_metadata(_catalog.item_count - 1, effect.id)
	_catalog.select(-1)
	for index in _catalog.item_count:
		if str(_catalog.get_item_metadata(index)) == selected_id:
			_catalog.select(index)
			return
