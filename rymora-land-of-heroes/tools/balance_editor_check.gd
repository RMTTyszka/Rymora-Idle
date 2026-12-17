extends SceneTree

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const Editor = preload("res://addons/rymora_content_editor/balance_editor.gd")
var _failed := false


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var path := "user://balance-check-%s.json" % Files.new_guid()
	var source := FileAccess.get_file_as_string(Editor.CONFIG_PATH)
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		push_error("Could not create the balance test file.")
		quit(1)
		return
	file.store_string(source)
	file.close()

	var balance := Editor.new()
	balance.config_path = path
	root.add_child(balance)
	balance.reload_data()
	var points := _field(balance, ["recovery", "passiveSpirit", "points"])
	var interval := _field(balance, ["recovery", "passiveSpirit", "intervalSeconds"])
	var base_encounter_chance := _field(balance, ["encounterProbability"])
	if points.is_empty() or interval.is_empty() or base_encounter_chance.is_empty():
		push_error("Global balance fields were not displayed.")
		quit(1)
		return

	balance._search.text = "recovery passive spirit"
	balance._filter()
	_check(points.row.visible and not base_encounter_chance.row.visible, "Search filters global settings across categories.")
	points.input.text = "7"
	interval.input.text = "2,5"
	balance._mark_dirty()
	balance.reload_data()
	_check(points.input.text == "7", "Switching tabs keeps pending edits.")

	await create_timer(0.6).timeout
	var saved := Files.read_object(path)
	var changes: Dictionary = saved.data.get("recovery", {}).get("passiveSpirit", {})
	_check(changes.get("points") == 7 and changes.get("intervalSeconds") == 2.5, "Valid recovery edits autosave to the global configuration.")
	_check(saved.data.get("collection") == JSON.parse_string(source).collection, "Other settings survive the write.")

	balance._search.text = ""
	balance._filter()
	interval = _field(balance, ["recovery", "passiveSpirit", "intervalSeconds"])
	interval.input.text = "0"
	balance._mark_dirty()
	balance._save_config()
	_check(FileAccess.get_file_as_string(path) == saved.source, "Invalid recovery is rejected before saving.")

	interval.input.text = "5"
	var external := FileAccess.open(path, FileAccess.WRITE)
	external.store_string(saved.source + "\n")
	external.close()
	balance._save_config()
	_check(FileAccess.get_file_as_string(path) == saved.source + "\n", "A file changed by another editor is preserved.")

	balance.queue_free()
	await process_frame
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
	if not _failed:
		print("Balance editor checks passed")
	quit(1 if _failed else 0)


func _field(balance: Editor, path: Array) -> Dictionary:
	for field in balance._fields:
		if field.path == path:
			return field
	return {}


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failed = true
		push_error(message)
