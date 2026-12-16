@tool
extends PanelContainer

## How a race or creature answers damage of one type: it takes more of it (weakness), less of it (resistance), or
## the damage applies an effect to it.

signal edited
signal removed

const DamageTypes = preload("res://addons/rymora_content_editor/damage_types.gd")
const EffectSourceFields = preload("res://addons/rymora_content_editor/effect_source_fields.gd")
const FLOAT_MAX := 3.4028234663852886e38
const WEAKNESS := "Weakness"
const RESISTANCE := "Resistance"
const APPLY_EFFECT := "ApplyEffect"
const KINDS := [[WEAKNESS, "Takes more damage"], [RESISTANCE, "Takes less damage"], [APPLY_EFFECT, "Applies an effect"]]

var _type := OptionButton.new()
var _kind := OptionButton.new()
var _percent_row := HBoxContainer.new()
var _percent := LineEdit.new()
var _effect_slot := VBoxContainer.new()
var _effect: EffectSourceFields
var _remove := Button.new()
var _original: Dictionary


func _init(original: Dictionary) -> void:
	_original = original
	var body := VBoxContainer.new()
	body.add_theme_constant_override("separation", 8)
	add_child(body)
	var header := HFlowContainer.new()
	header.add_theme_constant_override("h_separation", 8)
	body.add_child(header)
	var damage_label := Label.new()
	damage_label.text = "Damage"
	header.add_child(damage_label)
	DamageTypes.fill(_type, DamageTypes.ALL, str(original.get("damageType", "")))
	_type.item_selected.connect(func(_index: int) -> void: edited.emit())
	header.add_child(_type)
	for entry in KINDS:
		_kind.add_item(entry[1])
		_kind.set_item_metadata(_kind.item_count - 1, entry[0])
	_kind.select(_kind_index(original))
	_kind.item_selected.connect(func(_index: int) -> void:
		_update_rows()
		edited.emit()
	)
	header.add_child(_kind)
	_remove.text = "Remove"
	_remove.pressed.connect(func() -> void: removed.emit())
	header.add_child(_remove)
	body.add_child(_percent_row)
	_percent_row.add_theme_constant_override("separation", 8)
	var percent_label := Label.new()
	percent_label.text = "Percent of the damage"
	_percent_row.add_child(percent_label)
	_percent.custom_minimum_size.x = 90
	var stored: Variant = original.get("percent", null)
	_percent.text = str(absf(float(stored))) if stored is int or stored is float else ""
	_percent.text_changed.connect(func(_text: String) -> void: edited.emit())
	_percent_row.add_child(_percent)
	_effect_slot.add_theme_constant_override("separation", 8)
	body.add_child(_effect_slot)
	var effect_original: Variant = original.get("effect", {})
	_effect = EffectSourceFields.new(effect_original if effect_original is Dictionary else {}, true, false)
	_effect.edited.connect(func() -> void: edited.emit())
	_effect_slot.add_child(_effect)
	_update_rows()


## Whether no damage type is chosen yet: the empty row at the end of the list.
func is_blank() -> bool:
	return _original.is_empty() and DamageTypes.value(_type).is_empty()


## The empty row has nothing to remove.
func refresh_remove() -> void:
	_remove.visible = not is_blank()


## Returns {"error": "", "value": Dictionary} as the creature stores the reaction.
func serialize() -> Dictionary:
	var damage_type := DamageTypes.value(_type)
	var kind := DamageTypes.value(_kind)
	if damage_type.is_empty() or kind.is_empty():
		return {"error": "Select the damage type and what it does in every reaction."}
	if kind == APPLY_EFFECT:
		var effect := _effect.serialize()
		if not effect.error.is_empty():
			return effect
		return {"error": "", "value": {"kind": "ApplyEffect", "damageType": damage_type, "effect": effect.value}}
	var text := _percent.text.strip_edges().replace(",", ".")
	var percent := text.to_float()
	if not text.is_valid_float() or not is_finite(percent) or percent <= 0 or percent > FLOAT_MAX:
		return {"error": "Enter a percent greater than zero in every weakness and resistance."}
	return {"error": "", "value": {"kind": "DamageTaken", "damageType": damage_type, "percent": percent if kind == WEAKNESS else -percent}}


func _update_rows() -> void:
	var applies := DamageTypes.value(_kind) == APPLY_EFFECT
	_percent_row.visible = not applies
	_effect_slot.visible = applies


static func _kind_index(original: Dictionary) -> int:
	if str(original.get("kind", "")) == "ApplyEffect":
		return 2
	var percent: Variant = original.get("percent", null)
	return 1 if (percent is int or percent is float) and percent < 0 else 0
