extends SceneTree
## What comes with the lessons and after winning a mission.

func _initialize() -> void:
	run.call_deferred()

func check(what: String, passed: bool) -> void:
	print("ok   " if passed else "FAIL ", what)

func settle() -> void:
	for i in 4: await process_frame
	if root.has_node("LoadingScreen"):
		while root.has_node("LoadingScreen"): await process_frame
		for i in 4: await process_frame

func right_click() -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_RIGHT
	event.pressed = true
	root.push_input(event)
	await settle()

func run() -> void:
	change_scene_to_file("res://Ui/mission_results.tscn")
	await settle()
	check("the results have a title", current_scene.get_node("%Title").text == "Victory")
	await right_click()
	check("the right button goes on to the next mission", current_scene.name == "MissionBriefing" and current_scene.get_node("%Title").text == "Thinis")

	current_scene.get_node("%Continue").pressed.emit()
	await settle()
	var ui: Control = current_scene.get_node("%Interface")
	check("the hint of the mission is over the city", ui.get_node("%Hint").visible and ui.get_node("%Hint").Text.begins_with("Mine some gold"))

	check("the second mission starts with its message", ui.get_node("%Dialogs/MessageWindow/%Title").text == "Gold and Crime")
	check("gold mines come with it, and temples later", not ui.get_node("%Categories/Industry").disabled and ui.get_node("%Categories/Religion").disabled)
	await right_click()

	ui.Teach(0)
	var window: Control = ui.get_node("%Dialogs/MessageWindow")
	var text: String = window.get_node("%Text").get_parsed_text()
	check("the lesson about fire opens", window.get_node("%Title").text == "Fire in the village!")
	check("the marks of the text are gone", text.length() > 500 and not "@" in text)
	await right_click()
	check("the right button closes the lesson", not ui.HasDialog)

	change_scene_to_file("res://Ui/defeat.tscn")
	await settle()
	check("the defeat tells what happened", current_scene.get_node("%Title").text == "Defeat!" and current_scene.get_node("%Message").text.begins_with("What a dark end"))
	check("the mission can be played again", current_scene.get_node("%Replay").text == "Replay mission")
	current_scene.get_node("%NewGame").pressed.emit()
	await settle()
	check("a new game starts from the family", current_scene.name == "FamilyHome")
	await win("Kiya", 0)
	check("and its results follow", current_scene.name == "MissionResults")
	await win("Tiye", 255)
	check("so do those of a game without a mission", current_scene.name == "MissionResults")
	await right_click()
	check("and it goes back to the family", current_scene.name == "FamilyHome")
	await create_timer(0.3).timeout
	quit()

## Wins a mission at once: the saved game that it is, with nothing left to reach. 255 is for a map that is not of the campaign.
func win(family: String, mission: int) -> void:
	change_scene_to_file("res://Ui/enter_family_name.tscn")
	await settle()
	current_scene.get_node("%FamilyNameInput").text = family
	current_scene.get_node("%ContinueButton").pressed.emit()
	await settle()
	var pak := FileAccess.open(OS.get_environment("PHARAOH_DIR") + "/mission1.pak", FileAccess.READ)
	pak.seek(pak.get_32())
	var save := pak.get_buffer(1 << 20)
	var goals := 12 + 300 * 20 # after the table of chunks, whose entries tell if each one is compressed and how long it is
	for chunk in range(7, 75):
		var entry := 12 + chunk * 20
		goals += 4 + save.decode_s32(goals) if save.decode_s32(entry) else save.decode_s32(entry + 8) * save.decode_s32(entry + 12)
	for goal in [[860, 0], [896, 1], [900, 0]]: save.encode_s32(goals + goal[0], goal[1]) # no houses, and as many people as there are
	save[3] = mission
	FileAccess.open("user://Save/%s/mission.sav" % family, FileAccess.WRITE).store_buffer(save)
	change_scene_to_file("res://Ui/family_home.tscn")
	await settle()
	current_scene.get_node("%LoadSavedGame").pressed.emit()
	await settle()
	var list := current_scene.get_node("LoadGameDialog")
	list.get_node("%SaveList").Select(0)
	list.get_node("%Proceed").pressed.emit()
	await settle()
	var ui: Control = current_scene.get_node("%Interface")
	for i in 100:
		if ui.has_node("%Dialogs/VictoryDialog"): break
		await create_timer(0.05).timeout
	var window: Control = ui.get_node("%Dialogs").get_child(-1)
	check("the city is won", window.name == "VictoryDialog" and window.get_node("%Title").text == "Victory" and window.get_node("%Message").text == "Click to proceed")
	window.get_node("%Proceed").pressed.emit()
	await settle()
