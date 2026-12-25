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
	await create_timer(0.3).timeout
	quit()
