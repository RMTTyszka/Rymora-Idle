@tool
extends MarginContainer

const RecordEditor = preload("res://addons/rymora_content_editor/record_editor.gd")
const PlaceEditor = preload("res://addons/rymora_content_editor/place_editor.gd")
const EquipmentEditor = preload("res://addons/rymora_content_editor/equipment_editor.gd")
const PowerEditor = preload("res://addons/rymora_content_editor/power_editor.gd")
const ZoneEditor = preload("res://addons/rymora_content_editor/zone_editor.gd")

var _tabs := TabContainer.new()


func _ready() -> void:
	for side in ["left", "top", "right", "bottom"]:
		add_theme_constant_override("margin_" + side, 12)
	add_child(_tabs)
	_add_catalog("Materiais", RecordEditor.Catalog.MATERIALS)
	_add_catalog("Monstros", RecordEditor.Catalog.MONSTERS)
	_add_catalog("Encontros", RecordEditor.Catalog.ENCOUNTERS)
	var places: Control = PlaceEditor.new()
	places.name = "Lugares"
	_tabs.add_child(places)
	var equipment = EquipmentEditor.new()
	equipment.name = "Equipamentos"
	_tabs.add_child(equipment)
	_add_catalog("Classes", RecordEditor.Catalog.CLASSES)
	var powers = PowerEditor.new()
	powers.name = "Poderes"
	_tabs.add_child(powers)
	var zones = ZoneEditor.new()
	zones.name = "Zonas"
	_tabs.add_child(zones)
	_tabs.tab_changed.connect(func(_index: int) -> void: reload_current_tab())


func reload_current_tab() -> void:
	var selected := _tabs.get_current_tab_control()
	if selected != null:
		selected.call("reload_data")


func _add_catalog(title: String, catalog: int) -> void:
	var editor := RecordEditor.new()
	editor.name = title
	editor.configure(catalog)
	_tabs.add_child(editor)
