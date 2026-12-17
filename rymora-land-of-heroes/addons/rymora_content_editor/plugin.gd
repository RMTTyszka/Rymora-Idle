@tool
extends EditorPlugin

const ContentEditor = preload("res://addons/rymora_content_editor/content_editor.gd")
const AutoSave = preload("res://addons/rymora_content_editor/auto_save.gd")

var _editor: ContentEditor


func _enter_tree() -> void:
	_editor = ContentEditor.new()
	_editor.name = "RymoraContentEditor"
	_editor.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_editor.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_editor.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_editor.hide()
	EditorInterface.get_editor_main_screen().add_child(_editor)


func _exit_tree() -> void:
	if is_instance_valid(_editor):
		_save_external_data()
		_editor.get_parent().remove_child(_editor)
		_editor.queue_free()


func _has_main_screen() -> bool:
	return true


func _make_visible(visible: bool) -> void:
	if is_instance_valid(_editor):
		if not visible:
			_save_external_data()
		_editor.visible = visible
		if visible:
			_editor.reload_current_tab()


func _save_external_data() -> void:
	if is_inside_tree():
		AutoSave.flush_all(get_tree())


func _get_plugin_name() -> String:
	return "Content"


func _get_plugin_icon() -> Texture2D:
	return EditorInterface.get_base_control().get_theme_icon("FileSystem", "EditorIcons")
