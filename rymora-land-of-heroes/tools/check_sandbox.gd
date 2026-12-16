extends RefCounted

## A temporary copy of the content catalogs for editor checks: the editor reads and saves there, never in assets/data.

const Files = preload("res://addons/rymora_content_editor/content_files.gd")
const ROOT := "user://check_data/"

static var _folder := ""


## Copies assets/data to a temporary folder and points the editor to it.
static func enter() -> void:
	_folder = "%s%d/" % [ROOT, Time.get_ticks_usec()]
	_copy(Files.DATA_ROOT, _folder)
	Files.data_root = _folder


## Points the editor back to assets/data and deletes the copy.
static func leave() -> void:
	Files.data_root = Files.DATA_ROOT
	if not _folder.is_empty():
		_remove(_folder)
		_folder = ""


static func _copy(source: String, target: String) -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(target))
	for file in DirAccess.get_files_at(source):
		if file.ends_with(".json"):
			DirAccess.copy_absolute(ProjectSettings.globalize_path(source + file), ProjectSettings.globalize_path(target + file))
	for folder in DirAccess.get_directories_at(source):
		_copy("%s%s/" % [source, folder], "%s%s/" % [target, folder])


static func _remove(folder: String) -> void:
	for file in DirAccess.get_files_at(folder):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(folder + file))
	for child in DirAccess.get_directories_at(folder):
		_remove("%s%s/" % [folder, child])
	DirAccess.remove_absolute(ProjectSettings.globalize_path(folder))
