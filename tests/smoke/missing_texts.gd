extends SceneTree
# Install with only the Data folder: the screens open and explain what is missing. run.sh prepares the folder.

var failures := 0

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func goto(scene: String) -> Node:
	change_scene_to_file("res://Ui/%s.tscn" % scene)
	for i in 4: await process_frame
	if root.has_node("LoadingScreen"):
		while root.has_node("LoadingScreen"): await process_frame
		for i in 4: await process_frame
	return current_scene

func _initialize() -> void: run.call_deferred()

func run() -> void:
	var s := await goto("explore_history")
	var text: String = s.get_node("%CampaignText").text
	check("Explore History lists the missing files",
		"campaign.txt" in text and "Pharaoh_MM.txt" in text and "Pharaoh_Text.txt" in text and "mission1.pak" in text)
	for b in ["PredynasticPeriod", "RamsesII", "IndividualMissions", "Campaigns"]:
		s.get_node("%" + b).pressed.emit()
	check("without campaigns, Play stays disabled", s.get_node("%Play").disabled)
	check("without mission1.pak, there are no objectives to show", s.get_node("%ShowObjectives").disabled)
	s = await goto("custom_missions")
	check("without maps, explains", s.get_node("%Notice").text != "" and s.get_node("%Play").disabled)
	# The folder of this install is temporary, made by run.sh.
	var maps := FileAccess.get_file_as_string("user://game_folder.txt") + "/Maps"
	DirAccess.make_dir_absolute(maps)
	FileAccess.open(maps + "/Broken.map", FileAccess.WRITE).store_string("this is not a map")
	s = await goto("custom_missions")
	check("an unreadable map is reported and does not open", s.get_node("%Objectives").get_node("%Title").text == "Broken"
		and s.get_node("%Notice").text != "" and s.get_node("%Play").disabled
		and not s.get_node("%Objectives").get_node("%Details").visible)
	s = await goto("greatest_families")
	check("high scores use the fallback text", s.get_node("%Empty").text == "There are no high scores.")
	s = await goto("main_menu")
	s.get_node("%Options").play_theme_sound(s.get_node("%Options").get_theme_sound("pressed_sound"))
	check("without the Audio folder, goes on in silence", not root.get_node("SoundManager/Music").playing)
	quit(1 if failures else 0)
