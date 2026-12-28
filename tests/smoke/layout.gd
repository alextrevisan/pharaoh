extends SceneTree
# The main panel of each screen must fit in the window, without changing size with it.

const PANELS := {
	"main_menu": "%Quit",
	"video_gallery": "%Back",
	"options_dialog": "%Panel",
	"sound_options": "%Panel",
	"speed_options": "%Panel",
	"game_settings": "%Panel",
	"difficulty_options": "%Panel",
	"family_registry": "%Panel",
	"enter_family_name": "%Panel",
	"egyptian_name_picker": "%Panel",
	"family_home": "%Panel",
	"explore_history": "Screen",
	"confirm_dialog": "%Panel",
	"delete_dialog": "%Panel",
	"load_game_dialog": "%Panel",
	"greatest_families": "%Panel",
	"custom_missions": "%Play",
	"mission_briefing": "%Continue",
}

func _initialize() -> void: run.call_deferred()

func run() -> void:
	var failed := false
	for scene in PANELS:
		change_scene_to_file("res://Ui/%s.tscn" % scene)
		var sizes := {}
		for window in [Vector2i(1024, 768), Vector2i(800, 600), Vector2i(1920, 1080)]:
			root.size = window
			for i in 3: await process_frame
			var rect: Rect2 = current_scene.get_node(PANELS[scene]).get_global_rect()
			sizes[rect.size] = true
			var ok := root.get_visible_rect().encloses(rect) and root.get_visible_rect().size == Vector2(window) and sizes.size() == 1
			print("%s %s fits in %s: %s" % ["ok  " if ok else "FAIL", scene, window, rect])
			failed = failed or not ok
	quit(1 if failed else 0)
