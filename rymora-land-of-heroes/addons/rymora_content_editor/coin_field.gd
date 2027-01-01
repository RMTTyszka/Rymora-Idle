@tool
extends HBoxContainer

## A price as coins: platinum, gold, silver and copper side by side. It is read and written as one whole number of copper, and
## every 100 of a coin (the `currency` rates of game_config.json) count as 1 of the next one, so 150 copper becomes
## 1 silver 50 copper as soon as the person leaves the field. An optional field with all three coins empty has no value.

signal edited

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const CONFIG_PATH := "res://assets/data/game_config.json"
## Largest whole amount a JSON number holds exactly.
const AMOUNT_MAX := 9007199254740992
const COIN_WIDTH := 76.0
const COINS := ["platinum", "gold", "silver", "copper"]
const ERROR := "Enter whole amounts of platinum, gold, silver and copper."

var _optional: bool
var _copper_per_silver := 100
var _silver_per_gold := 100
var _gold_per_platinum := 100
var _inputs: Array[LineEdit] = []


func _init(optional := false) -> void:
	_optional = optional
	add_theme_constant_override("separation", 6)
	_read_rates()
	for coin in COINS:
		var input := LineEdit.new()
		input.placeholder_text = "0"
		input.custom_minimum_size.x = COIN_WIDTH
		input.text_changed.connect(func(_text: String) -> void: edited.emit())
		input.focus_exited.connect(_normalize)
		input.text_submitted.connect(func(_text: String) -> void: _normalize())
		var label := Label.new()
		label.text = coin
		add_child(input)
		add_child(label)
		_inputs.append(input)


## Shows [param amount], a whole number of copper; anything else empties the field (an optional price that is not set).
func set_copper(amount: Variant) -> void:
	if amount is not int and amount is not float:
		_fill(-1)
		return
	_fill(int(amount))


## Returns {"error": "", "copper": int, or null when an optional field is empty} or {"error": message}.
func copper() -> Dictionary:
	var parts: Array[int] = []
	var empty := true
	for input in _inputs:
		var text := input.text.strip_edges()
		if not text.is_empty():
			empty = false
			if not text.is_valid_int() or text.to_int() < 0:
				return {"error": ERROR}
		parts.append(text.to_int())
	if empty:
		return {"error": "", "copper": null} if _optional else {"error": "", "copper": 0}
	var total := ((float(parts[0]) * _gold_per_platinum + parts[1]) * _silver_per_gold + parts[2]) * _copper_per_silver + parts[3]
	if total > AMOUNT_MAX:
		return {"error": ERROR}
	return {"error": "", "copper": int(total)}


func _normalize() -> void:
	var result := copper()
	if result.error.is_empty() and result.copper != null:
		_fill(result.copper)


## A negative amount empties every coin.
func _fill(amount: int) -> void:
	if amount < 0:
		for input in _inputs:
			input.text = ""
		return
	var per_gold := _copper_per_silver * _silver_per_gold
	var per_platinum := per_gold * _gold_per_platinum
	_inputs[0].text = str(amount / per_platinum)
	_inputs[1].text = str(amount % per_platinum / per_gold)
	_inputs[2].text = str(amount % per_gold / _copper_per_silver)
	_inputs[3].text = str(amount % _copper_per_silver)


func _read_rates() -> void:
	var config := Files.read_object(CONFIG_PATH)
	var currency: Variant = Files.field(config.data, "currency") if config.ok else null
	if currency is not Dictionary:
		return
	var per_silver: Variant = Files.field(currency, "copperPerSilver")
	var per_gold: Variant = Files.field(currency, "silverPerGold")
	if (per_silver is int or per_silver is float) and per_silver > 1:
		_copper_per_silver = int(per_silver)
	if (per_gold is int or per_gold is float) and per_gold > 1:
		_silver_per_gold = int(per_gold)
	var per_platinum: Variant = Files.field(currency, "goldPerPlatinum")
	if (per_platinum is int or per_platinum is float) and per_platinum > 1:
		_gold_per_platinum = int(per_platinum)
