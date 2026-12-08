@tool
extends RefCounted
## Picks region colors so that regions touching each other get clearly different hues.

const SATURATION := 0.55
const VALUE := 0.8
const ATTEMPTS := 400
const CANDIDATES := 32


## Returns a color per region id. `adjacency` maps a region id to the ids it touches.
static func assign(region_ids: Array, adjacency: Dictionary, rng: RandomNumberGenerator) -> Dictionary:
	var count := region_ids.size()
	var offset := rng.randf()
	var slots: Array = range(count)
	var best_slots := slots.duplicate()
	var best_score := -1.0
	for attempt in ATTEMPTS:
		_shuffle(slots, rng)
		var score := _score(region_ids, adjacency, slots, count)
		if score > best_score:
			best_score = score
			best_slots = slots.duplicate()
	var colors := {}
	for index in count:
		colors[region_ids[index]] = Color.from_hsv(fposmod(offset + float(best_slots[index]) / count, 1.0), SATURATION, VALUE)
	return colors


## A random color whose hue is as far as possible from the given colors.
static func distinct_color(existing: Array, rng: RandomNumberGenerator) -> Color:
	var best_hue := rng.randf()
	var best_gap := -1.0
	for candidate in CANDIDATES:
		var hue := rng.randf()
		var gap := 1.0
		for color in existing:
			gap = minf(gap, _hue_distance(hue, color.h))
		if gap > best_gap:
			best_gap = gap
			best_hue = hue
	return Color.from_hsv(best_hue, SATURATION, VALUE)


static func _score(region_ids: Array, adjacency: Dictionary, slots: Array, count: int) -> float:
	var slot_of := {}
	for index in count:
		slot_of[region_ids[index]] = slots[index]
	var closest := 1.0
	for id in region_ids:
		for neighbor in adjacency.get(id, []):
			if slot_of.has(neighbor):
				closest = minf(closest, _hue_distance(float(slot_of[id]) / count, float(slot_of[neighbor]) / count))
	return closest


static func _hue_distance(first: float, second: float) -> float:
	var gap := absf(first - second)
	return minf(gap, 1.0 - gap)


static func _shuffle(values: Array, rng: RandomNumberGenerator) -> void:
	for index in range(values.size() - 1, 0, -1):
		var other := rng.randi_range(0, index)
		var held: Variant = values[index]
		values[index] = values[other]
		values[other] = held
