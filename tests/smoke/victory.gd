extends SceneTree
## What comes with the lessons and after winning a mission.

func _initialize() -> void:
	run.call_deferred()

func check(what: String, passed: bool) -> void:
	print("ok   " if passed else "FAIL ", what)

func settle() -> void:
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
	check("the hint of the mission is over the city", ui.get_node("%Hint").visible and ui.get_node("%Hint").text.begins_with("Mine some gold"))

	ui.Teach(0)
	var window: Control = ui.get_node("%Dialogs/MessageWindow")
	var text: String = window.get_node("%Text").get_parsed_text()
	check("the lesson about fire opens", window.get_node("%Title").text == "Fire in the village!")
	check("the marks of the text are gone", text.length() > 500 and not "@" in text)
	await right_click()
	check("the right button closes the lesson", not ui.HasDialog)
	await create_timer(0.3).timeout
	quit()
