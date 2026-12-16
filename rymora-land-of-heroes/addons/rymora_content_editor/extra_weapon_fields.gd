@tool
extends VBoxContainer

## The extra main-hand weapons of a Superior or Elite monster marked with more weapons, each set up like the main hand.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const SlotPanel = preload("res://addons/rymora_content_editor/monster_slot_panel.gd")

const FIELD := "extraWeapons"
const SLOT := "MainHand"

var _panels: Array = []
var _candidates: Dictionary = {}
var _labels: Dictionary = {}


func _init() -> void:
	add_theme_constant_override("separation", 10)
	visible = false


## Gives the panels the main-hand weapons they can choose from.
func reload(candidates: Dictionary, labels: Dictionary) -> void:
	_candidates = candidates
	_labels = labels
	for panel in _panels:
		panel.refresh(_candidates, _labels)


## Shows [param count] panels filled from the weapons the record stores.
func display(record: Dictionary, count: int) -> void:
	var stored: Variant = Files.field(record, FIELD)
	var weapons: Array = stored if stored is Array else []
	set_count(count)
	for index in _panels.size():
		var weapon: Dictionary = weapons[index] if index < weapons.size() and weapons[index] is Dictionary else {}
		var pool: Variant = weapon.get("weapons")
		_panels[index].display(pool if pool is Array else [], weapon.get("natural"), _candidates, _labels)


## Adds or drops panels at the end, keeping the ones that stay as they are.
func set_count(count: int) -> void:
	while _panels.size() > count:
		var panel: Node = _panels.pop_back()
		remove_child(panel)
		panel.queue_free()
	while _panels.size() < count:
		var panel := SlotPanel.new(SLOT, "Extra weapon %d" % (_panels.size() + 1))
		panel.edited.connect(func() -> void: edited.emit())
		panel.display([], null, _candidates, _labels)
		_panels.append(panel)
		add_child(panel)
	visible = count > 0


## Returns {"error": String, "weapons": Array}: what the record stores in [constant FIELD].
func serialize() -> Dictionary:
	var weapons: Array = []
	for index in _panels.size():
		var panel: Node = _panels[index]
		if panel.uses_natural():
			var natural: Dictionary = panel.serialize_natural()
			if not natural.error.is_empty():
				return {"error": "Extra weapon %d: %s" % [index + 1, natural.error]}
			weapons.append({"natural": natural.value})
			continue
		var pool: Dictionary = panel.serialize_pool()
		if not pool.error.is_empty():
			return {"error": pool.error}
		if pool.names.is_empty():
			return {"error": "Select a weapon for extra weapon %d." % (index + 1)}
		weapons.append({"weapons": pool.names})
	return {"error": "", "weapons": weapons}
