@tool
extends Timer

const GROUP := "rymora_content_auto_save"
var _waiting_to_leave := false


func _init(save: Callable) -> void:
	wait_time = 0.45
	one_shot = true
	timeout.connect(save)


func _ready() -> void:
	add_to_group(GROUP)


func schedule(wait_to_leave := false) -> void:
	_waiting_to_leave = wait_to_leave
	if wait_to_leave:
		stop()
	else:
		start()


func cancel() -> void:
	_waiting_to_leave = false
	stop()


func flush() -> void:
	if _waiting_to_leave or not is_stopped():
		cancel()
		timeout.emit()


static func flush_all(tree: SceneTree) -> void:
	# Scoped power edits flow into their containing records before the records are written.
	tree.call_group_flags(SceneTree.GROUP_CALL_REVERSE, GROUP, "flush")
