@tool
extends MarginContainer

const RecordEditor = preload("res://addons/rymora_content_editor/record_editor.gd")
const MapEditor = preload("res://addons/rymora_content_editor/map_editor.gd")
const EquipmentEditor = preload("res://addons/rymora_content_editor/equipment_editor.gd")
const PowerEditor = preload("res://addons/rymora_content_editor/power_editor.gd")
const EffectEditor = preload("res://addons/rymora_content_editor/effect_editor.gd")
const BalanceEditor = preload("res://addons/rymora_content_editor/balance_editor.gd")
const AutoSave = preload("res://addons/rymora_content_editor/auto_save.gd")

var _tabs := TabContainer.new()


func _ready() -> void:
	for side in ["left", "top", "right", "bottom"]:
		add_theme_constant_override("margin_" + side, 12)
	add_child(_tabs)
	_add_catalog("Archetypes", RecordEditor.Catalog.ARCHETYPES)
	var balance := BalanceEditor.new()
	balance.name = "Balance"
	_tabs.add_child(balance)
	var effects := EffectEditor.new()
	effects.name = "Effects"
	_tabs.add_child(effects)
	var equipment = EquipmentEditor.new()
	equipment.name = "Equipment"
	_tabs.add_child(equipment)
	_add_catalog("Houses", RecordEditor.Catalog.HOUSES)
	_add_catalog("Items", RecordEditor.Catalog.ITEMS)
	var map_editor := MapEditor.new()
	map_editor.name = "Map"
	_tabs.add_child(map_editor)
	_add_catalog("Materials", RecordEditor.Catalog.MATERIALS)
	var materials_tab := _tabs.get_tab_count() - 1
	_add_catalog("Monsters", RecordEditor.Catalog.MONSTERS)
	var powers = PowerEditor.new()
	powers.name = "Powers"
	_tabs.add_child(powers)
	_add_catalog("Races", RecordEditor.Catalog.RACES)
	_tabs.current_tab = materials_tab
	_tabs.tab_changed.connect(func(_index: int) -> void:
		AutoSave.flush_all(get_tree())
		reload_current_tab()
	)


func reload_current_tab() -> void:
	var selected := _tabs.get_current_tab_control()
	if selected != null:
		selected.call("reload_data")


func _add_catalog(title: String, catalog: int) -> void:
	var editor := RecordEditor.new()
	editor.name = title
	editor.configure(catalog)
	_tabs.add_child(editor)
