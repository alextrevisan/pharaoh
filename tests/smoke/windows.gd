extends SceneTree
# The windows that the right button closes: each one closes alone, and only two of them let the click go on to the screen below.

## Counts the right clicks that no window kept. As the first node of all, it is the last one to hear of them.
class Below extends Node:
	var clicks := 0
	func _input(event: InputEvent) -> void:
		if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_RIGHT and event.pressed: clicks += 1

var failures := 0
var below := Below.new()
var settings: Node
var ui: Control
var dialogs: Control

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func settle() -> Node:
	for i in 4: await process_frame
	if root.has_node("LoadingScreen"):
		while root.has_node("LoadingScreen"): await process_frame
		for i in 4: await process_frame
	return current_scene

func goto(scene: String) -> Node:
	change_scene_to_file("res://Ui/%s.tscn" % scene)
	return await settle()

func press(node: Node, button: String) -> Node:
	node.get_node(button).pressed.emit()
	return await settle()

func button(which: MouseButton, pressed: bool, at := Vector2.ZERO) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = which
	event.pressed = pressed
	event.position = at
	event.global_position = at
	root.push_input(event, true)

func move(at: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = at
	motion.global_position = at
	root.push_input(motion, true)

func right_click(at: Vector2) -> void:
	move(at)
	for pressed in [true, false]: button(MOUSE_BUTTON_RIGHT, pressed, at)
	await settle()

func last(parent: Node) -> Node: return parent.get_child(-1) if parent.get_child_count() else null

## Sends the right button to the window on top, and checks that only that one goes away.
func closes(name: String, window: Node, keeps_click := true) -> void:
	var parent := window.get_parent() if window else null
	if window == null or window.scene_file_path.get_file().get_basename() != name:
		check("%s opens" % name, false)
		return
	var others := parent.get_child_count() - 1
	button(MOUSE_BUTTON_RIGHT, false)
	await settle()
	var stays := is_instance_valid(window)
	below.clicks = 0
	button(MOUSE_BUTTON_RIGHT, true)
	var reached := below.clicks
	await settle()
	check("the right button closes %s, when pressed" % name, stays and not is_instance_valid(window))
	check("and closes nothing else", is_instance_valid(parent) and parent.is_inside_tree() and parent.get_child_count() == others)
	check("and the click %s" % ("stays there" if keeps_click else "goes on to the screen below"), reached == (0 if keeps_click else 1))
	if is_instance_valid(window): # or the next ones would open over it
		window.free()

## Opens a window of the city by its name.
func open(name: String) -> Node:
	ui.Open(name)
	await settle()
	return last(dialogs)

## Puts a window in place without what the city would have to have for it to open.
func put(name: String, parent: Node) -> Node:
	var window: Node = load("res://Ui/%s.tscn" % name).instantiate()
	parent.add_child(window)
	await settle()
	return window

## Builds what is chosen in the first place where it fits. Returns where on the screen.
func place() -> Vector2:
	var before: String = ui.get_node("%Funds").text
	var ghost: CanvasItem = current_scene.get_node("%Ghost")
	for y in range(120, 700, 30):
		for x in range(60, 780, 30):
			move(Vector2(x, y))
			if not ghost.visible or ghost.modulate.a < 1: continue
			for pressed in [true, false]: button(MOUSE_BUTTON_LEFT, pressed, Vector2(x, y))
			if ui.get_node("%Funds").text != before: return Vector2(x, y)
	return Vector2.ZERO

func _initialize() -> void: run.call_deferred()

func run() -> void:
	settings = root.get_node("SettingsManager")
	settings.StaysAtEdge = true # the mouse of a test is in a corner
	root.add_child(below)
	root.move_child(below, 0)
	await menus()
	await options()
	await reports()
	await panels()
	await create_timer(0.3).timeout
	quit(1 if failures else 0)

func menus() -> void:
	var s := await goto("enter_family_name")
	await press(s, "%ChooseEgyptianName")
	await closes("egyptian_name_picker", last(s), false)
	check("the screen of the name does not go back with it", current_scene == s and s.is_inside_tree())
	s.get_node("%FamilyNameInput").text = "Kiya"
	s = await press(s, "%ContinueButton")

	await press(s, "%ChooseAMission")
	var answers := []
	last(s).connect("Confirmed", func(): answers.append("yes"))
	last(s).connect("Cancelled", func(): answers.append("no"))
	await closes("confirm_dialog", last(s))
	check("which is to cancel", answers == ["no"] and current_scene == s)

	# The fifth mission, through the saved game that it is.
	var pak := FileAccess.open(OS.get_environment("PHARAOH_DIR") + "/mission1.pak", FileAccess.READ)
	pak.seek(4 * 4)
	pak.seek(pak.get_32())
	var bytes := pak.get_buffer(1 << 20)
	FileAccess.open("user://Save/Kiya/mission.sav", FileAccess.WRITE).store_buffer(bytes)
	s = await goto("family_home")
	await press(s, "%LoadSavedGame")
	var list := last(s)
	list.get_node("%SaveList").Select(0)
	await press(list, "%Delete")
	await closes("delete_dialog", last(list))
	check("the list of games is still under the question", is_instance_valid(list) and FileAccess.file_exists("user://Save/Kiya/mission.sav"))
	DirAccess.remove_absolute("user://Save/Kiya/mission.sav")
	await closes("load_game_dialog", list)
	check("and the screen below knows that the games changed", not s.get_node("%LoadSavedGame").visible)

	FileAccess.open("user://Save/Kiya/mission.sav", FileAccess.WRITE).store_buffer(bytes)
	s = await goto("family_home")
	await press(s, "%LoadSavedGame")
	last(s).get_node("%SaveList").Select(0)
	s = await press(last(s), "%Proceed")
	ui = s.get_node("%Interface")
	dialogs = ui.get_node("%Dialogs")
	ui.Paused = true
	for news in dialogs.get_children(): news.free()

func options() -> void:
	await closes("save_game_dialog", await open("save_game_dialog"))
	await closes("game_settings", await open("game_settings"))
	await closes("popup_messages", await open("popup_messages"))
	await closes("options_dialog", await open("options_dialog"), false)

	var speeds := [settings.GameSpeed, settings.ScrollSpeed]
	var window := await open("speed_options")
	window.get_node("%Game/Down").pressed.emit()
	window.get_node("%Scroll/Down").pressed.emit()
	var changed: bool = settings.GameSpeed != speeds[0] and settings.ScrollSpeed != speeds[1]
	await closes("speed_options", window)
	check("and the speeds are what they were", changed and [settings.GameSpeed, settings.ScrollSpeed] == speeds)

	# Over the other options, which let the click go on but do not get this one.
	var under := await open("options_dialog")
	await press(under, "%Sound")
	window = last(under)
	var music := AudioServer.get_bus_index("Music")
	var volume := AudioServer.get_bus_volume_linear(music)
	window.get_node("%Music/Toggle").pressed.emit()
	window.get_node("%Music/Down").pressed.emit()
	changed = AudioServer.is_bus_mute(music) and AudioServer.get_bus_volume_linear(music) != volume
	await closes("sound_options", window)
	check("and the sound is what it was", changed and not AudioServer.is_bus_mute(music) and AudioServer.get_bus_volume_linear(music) == volume)
	under.free()

	var level: int = settings.Difficulty
	var prices := func() -> Array:
		ui.Select(3)
		var all := ui.get_node("%BuildMenu").get_children().map(func(item): return item.get_node("Price").text)
		ui.Select(-1)
		return all
	var before: Array = prices.call()
	ui.get_node("%Options").index_pressed.emit(5)
	await settle()
	window = last(dialogs)
	window.get_node("%Up").pressed.emit()
	await closes("difficulty_options", window)
	check("and the new level is kept", settings.Difficulty == level + 1 and FileAccess.get_file_as_string("user://settings.json").contains('"Difficulty":%d' % settings.Difficulty))
	check("and is that of the city", prices.call() != before)

	ui.get_node("%Help").index_pressed.emit(0)
	await settle()
	window = last(dialogs)
	window.set("_mustAnswer", true) # as when it offers a gift
	below.clicks = 0
	button(MOUSE_BUTTON_RIGHT, true)
	var reached := below.clicks
	await settle()
	check("a message that wants an answer stays, and keeps the click", is_instance_valid(window) and dialogs.get_child_count() == 1 and reached == 0)
	window.set("_mustAnswer", false)
	await closes("message_window", window)

func reports() -> void:
	await press(ui, "%OverseersButton")
	var hall := last(dialogs)
	var tab := func(name: String) -> Node:
		await press(hall, "%Tabs/" + name)
		return last(hall.get_node("%Report"))

	var report: Node = await tab.call("Chief")
	await press(report.get_node("%Matters").get_child(5), ".")
	await closes("overseer_note", last(report))

	report = await tab.call("Workers")
	await press(report.get_node("%Sectors").get_child(3), ".")
	await closes("priority_dialog", last(report))

	report = await tab.call("Political")
	for name in ["Gift", "Donate", "Salary"]: # the last one is hidden without a mansion
		await press(report, "%" + name)
		await closes({"Gift": "gift_dialog", "Donate": "donation_dialog", "Salary": "salary_dialog"}[name], last(report))

	report = await tab.call("Commerce")
	await press(report.find_child("Goods", true, false).get_child(0), ".")
	await closes("trade_dialog", last(report))

	# A festival needs a square, and a burial needs what is in the yards.
	report = await tab.call("Temples")
	await closes("festival_dialog", await put("festival_dialog", report))
	report = await tab.call("Monuments")
	await closes("burial_dialog", await put("burial_dialog", report))
	await press(hall, "%Help")
	await closes("message_window", last(dialogs))
	await closes("overseers", hall)
	check("and the city is free again", not ui.HasDialog)

func panels() -> void:
	ui.get_node("%Categories/Storage").pressed.emit()
	for item in ui.get_node("%BuildMenu").get_children():
		if item.get_node("Name").text == "Storage Yard": item.pressed.emit()
	var yard := place()
	ui.Pick(44)
	var fort := place()
	ui.Select(-1)
	check("a storage yard and a fort are built", yard != Vector2.ZERO and fort != Vector2.ZERO)

	await right_click(yard)
	var panel := last(dialogs)
	check("the panel of the yard leaves the control panel in view", panel.offset_right == ui.get_node("%Panel").offset_left)
	await press(panel, "%Help")
	await closes("message_window", last(dialogs))
	await press(panel, "%Orders")
	check("and so do its orders", last(dialogs).offset_right == panel.offset_right)
	await closes("orders_panel", last(dialogs))
	check("the panel of the yard comes back", panel.visible)
	await closes("info_panel", panel)

	await right_click(fort)
	panel = last(dialogs)
	check("the same goes for a fort", panel.offset_right == ui.get_node("%Panel").offset_left)
	await press(panel, "%Help")
	await closes("message_window", last(dialogs))
	await closes("company_panel", last(dialogs))
	await closes("ship_panel", await put("ship_panel", dialogs)) # a ship takes too long to build
	check("nothing is left over the city", not ui.HasDialog)
