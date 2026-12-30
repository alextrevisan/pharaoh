extends SceneTree
# The messages that came, and the goals of the mission, by the buttons under the build menu.

var failures := 0
var city: Node
var ui: Control

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func settle() -> Node:
	for i in 4: await process_frame
	if root.has_node("LoadingScreen"):
		while root.has_node("LoadingScreen"): await process_frame
		for i in 4: await process_frame
	return current_scene

func press(node: Control, button := MOUSE_BUTTON_LEFT) -> void:
	var at := node.get_global_rect().get_center()
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button
		event.pressed = pressed
		event.position = at
		event.global_position = at
		root.push_input(event, true)
	await settle()

func _initialize() -> void: run.call_deferred()

func run() -> void:
	change_scene_to_file("res://Ui/enter_family_name.tscn")
	var s := await settle()
	s.get_node("%FamilyNameInput").text = "Kiya"
	s.get_node("%ContinueButton").pressed.emit()
	await settle()
	change_scene_to_file("res://Ui/mission_briefing.tscn") # of the first mission
	s = await settle()
	s.get_node("%Continue").pressed.emit()
	city = await settle()
	ui = city.get_node("%Interface")
	var dialogs: Control = ui.get_node("%Dialogs")
	await press(dialogs.get_node("MessageWindow/%Close"))

	check("a quiet city has no trouble spots", ui.get_node("%Trouble").disabled)
	await press(ui.get_node("%Mission"))
	var briefing := dialogs.get_child(0)
	check("the ankh shows the goals over the city", briefing.get_node("%Title").text == "Nubt" and briefing.get_node("%Goals/Goal1").visible)
	check("the difficulty is not chosen there", not briefing.get_node("%Difficulty").visible)
	await press(briefing.get_node("%Continue"))
	check("and goes back to the same city", dialogs.get_child_count() == 0 and current_scene == city)

	await press(ui.get_node("%Messages"))
	var list := dialogs.get_child(0)
	var rows: Control = list.get_node("%Rows")
	check("the button counts the messages", ui.get_node("%Messages").get_child(0).text == "1")
	check("the first message is kept", rows.get_child_count() == 1 and rows.get_child(0).get_node("Subject").text == "Housing and Roads")
	await press(rows.get_child(0))
	check("the left button reads it again", dialogs.get_child_count() == 2 and dialogs.get_child(1).get_node("%Title").text == "Housing and Roads")
	await press(dialogs.get_child(1).get_node("%Close"))
	await press(list.get_node("%DeleteRead"))
	check("lessons are not deleted with the others", rows.get_child_count() == 1)
	await press(rows.get_child(0), MOUSE_BUTTON_RIGHT)
	check("the right button deletes it", rows.get_child_count() == 0 and list.get_node("%None").visible)
	await press(list.get_node("%Close"))
	check("the list closes", dialogs.get_child_count() == 0)
	check("and with no messages the button is off", ui.get_node("%Messages").disabled)

	ui.Announce(301)
	await settle()
	await press(dialogs.get_child(0).get_node("%Close"))
	await press(ui.get_node("%Messages"))
	await press(dialogs.get_child(0).get_node("%Rows").get_child(0))
	check("a message about health is over the list", dialogs.get_child_count() == 2 and dialogs.get_child(1).get_node("%Overseer").visible)
	await press(dialogs.get_child(1).get_node("%Overseer"))
	check("its overseer takes the place of both", dialogs.get_child_count() == 1 and dialogs.get_child(0).name == "Overseers" and dialogs.get_child(0).get_node("%Tabs").get_child(6).button_pressed)
	await press(dialogs.get_child(0).get_node("%Leave"))
	check("and the city is free after it", not ui.HasDialog)
	await help()
	await create_timer(0.3).timeout
	quit(1 if failures else 0)

func help() -> void:
	var dialogs := ui.get_node("%Dialogs")
	ui.get_node("%Help").index_pressed.emit(0)
	await process_frame
	var window := dialogs.get_child(0)
	var title: Label = window.get_node("%Title")
	check("the help menu opens the contents", title.text == "Table of Contents" and window.get_node("%Picture").texture != null)
	check("with nowhere to go back to", not window.get_node("%Back").visible)
	window.get_node("%Text").meta_clicked.emit(88)
	check("the links change the topic", title.text == "Recruiter and Academy" and window.get_node("%Back").visible)
	check("a topic has no picture", window.get_node("%Picture").texture == null)
	await settle() # the button takes its place
	await press(window.get_node("%Back"))
	check("and back returns to the one before", title.text == "Table of Contents" and not window.get_node("%Back").visible)
	await press(window.get_node("%Close"))

	ui.get_node("%Help").index_pressed.emit(3)
	await process_frame
	window = dialogs.get_child(0)
	check("the last item tells about the game", window.get_node("%Title").text == "About Pharaoh" and window.get_node("%Caption").visible)
	await press(window.get_node("%Close"))

	var menu: PopupMenu = ui.get_node("%Help")
	var was := menu.get_item_text(2)
	menu.index_pressed.emit(2)
	check("the warnings can be turned off", menu.get_item_text(2) != was)
	menu.index_pressed.emit(2)
	check("and on again", menu.get_item_text(2) == was)
