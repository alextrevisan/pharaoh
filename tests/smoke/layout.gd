extends SceneTree
# The main panel of each screen must fit the default window.

const PANELS := {
	"main_menu": "%Quit",
	"options_dialog": "%Panel",
	"sound_options": "%Panel",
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
		for i in 4: await process_frame
		var rect: Rect2 = current_scene.get_node(PANELS[scene]).get_global_rect()
		var ok := root.get_visible_rect().encloses(rect)
		print("%s %s fits the window %s" % ["ok  " if ok else "FAIL", scene, rect])
		failed = failed or not ok
	quit(1 if failed else 0)
