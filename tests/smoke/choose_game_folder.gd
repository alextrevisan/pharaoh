extends SceneTree
# First run: with no folder chosen, the game asks; with one, it moves straight on. run.sh does not set it here.

var failures := 0

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func open_game() -> Node:
	change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene"))
	return await settle()

func settle() -> Node:
	for i in 6: await process_frame
	if root.has_node("LoadingScreen"):
		while root.has_node("LoadingScreen"): await process_frame
		for i in 6: await process_frame
	return current_scene

func _initialize() -> void: run.call_deferred()

func run() -> void:
	var s := await open_game()
	check("first run asks for the folder", s.name == "ChooseGameFolder" and s.visible)

	s.get_node("%FolderDialog").dir_selected.emit(OS.get_user_data_dir())
	s = await settle()
	check("a wrong folder is refused with a notice", s.name == "ChooseGameFolder" and s.get_node("%Status").text != "")
	check("a wrong folder is not saved", not FileAccess.file_exists("user://game_folder.txt"))

	s.get_node("%FolderDialog").dir_selected.emit(OS.get_environment("PHARAOH_DIR"))
	s = await settle()
	check("the right folder opens the splash screen", s.name == "SpashScreen")
	check("and brings the pointer of the game", root.get_node("GameCursor").Shown == 102)
	check("the splash screen uses the game image", s.get_node("Background").texture.get_width() == 640)

	s = await open_game()
	check("the next run does not ask", s.name == "SpashScreen")
	quit(1 if failures else 0)
