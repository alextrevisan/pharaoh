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
	await news()
	await alerts()
	await places()
	await defeat()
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

func windows() -> Array: return ui.get_node("%Dialogs").get_children()
func titles() -> Array: return windows().map(func(window): return window.get_node("%Title").text)
func plaques() -> Array: return ui.get_node("%Warnings").get_children().map(func(plaque): return plaque.Text)
func is_lit() -> bool: return ui.get_node("%Messages").texture_normal == ui.get_node("%Messages").texture_hover

func close_top() -> void:
	windows()[-1].queue_free()
	await settle()

# The news wait for one another, and for any other window.
func news() -> void:
	ui.Paused = true
	for number in [301, 100, 302]: ui.Announce(number)
	check("the news wait for the next frame, and the city for them", windows().is_empty() and ui.HasDialog)
	var seen := []
	for i in 3:
		await settle()
		seen.append(titles())
		check("message %d opens alone" % (i + 1), windows().size() == 1 and is_lit() == (i < 2))
		await close_top()
	check("in the order that they came", seen == [["Illness"], ["Population milestone"], ["Disease"]])
	check("and nothing is left to open", not ui.HasDialog)

	ui.Open("options_dialog")
	ui.Announce(301)
	await settle()
	check("the news wait for another window to close", windows().size() == 1 and windows()[0].name == "OptionsDialog" and is_lit())
	await close_top()
	check("and then open", titles() == ["Illness"] and not is_lit())
	ui.Teach(0)
	check("a lesson does not wait", titles() == ["Illness", "Fire in the village!"] and not is_lit())
	await close_top()
	await close_top()
	ui.Introduce(9)
	check("only the first missions are introduced", not ui.HasDialog)

# The player may ask for the titles only, over the city.
func alerts() -> void:
	var settings := root.get_node("SettingsManager")
	var warnings: Control = ui.get_node("%Warnings")
	for old in warnings.get_children(): old.free()
	settings.AlertsOnly = true
	var all_read := not is_lit()
	ui.Announce(301)
	await settle()
	await press(warnings.get_child(0), MOUSE_BUTTON_RIGHT)
	check("the right button sends an alert away unread", all_read and plaques().is_empty() and not ui.HasDialog and is_lit())
	var told := []
	for number in [301, 100, 302, 303, 311]:
		ui.Announce(number)
		told.append(plaques()[-1])
	check("five alerts are told at once, and nothing opens", plaques() == told and not ui.HasDialog)
	ui.Announce(326)
	await settle()
	check("the sixth alert takes out the first", plaques().size() == 5 and plaques().slice(0, 4) == told.slice(1) and plaques()[4] not in told and not ui.HasDialog)
	ui.Warn("Passing by")
	ui.DismissWarnings()
	await settle()
	check("the alerts stay when the warnings are sent away", plaques().size() == 5 and plaques()[0] == told[1])
	await press(warnings.get_child(0), MOUSE_BUTTON_RIGHT)
	check("the right button sends away only that one", plaques().size() == 4 and not ui.HasDialog)
	await press(warnings.get_child(0))
	check("the left one opens its message", plaques().size() == 3 and titles() == [told[2]])
	await close_top()
	ui.Teach(0)
	check("lessons are never only told", titles() == ["Fire in the village!"] and plaques().size() == 3)
	await close_top()

	settings.OnlyAtTop = 1 << 2
	for old in warnings.get_children(): old.free()
	ui.Announce(100)
	await settle()
	check("a kind that is only at the top is a warning, and not an alert", plaques() == ["Population milestone reached"] and not ui.HasDialog)
	settings.ShowsWarnings = false
	var count: Label = ui.get_node("%Messages").get_child(0)
	var kept := int(count.text)
	ui.Announce(101)
	ui.Warn("Nobody reads this")
	await settle()
	check("without warnings it is only in the list", plaques().size() == 1 and not ui.HasDialog and int(count.text) == kept + 1)
	settings.ShowsWarnings = true
	settings.OnlyAtTop = 0

	for old in warnings.get_children(): old.free()
	ui.Announce(301)
	ui.Warn("Passing by")
	Engine.time_scale = 20
	var stays := {} # each plaque, with the last moment that it was seen and the first one without it
	var seconds := 0.0
	while seconds < 30 and not plaques().is_empty():
		var there := plaques()
		var step := root.get_process_delta_time()
		await process_frame
		for text in there:
			if text not in plaques(): stays[text] = [seconds, seconds + step]
		seconds += step
	Engine.time_scale = 1
	var lasts := func(text: String, wanted: float) -> bool: return text in stays and stays[text][0] < wanted + 0.1 and stays[text][1] > wanted - 0.1
	check("warnings stay for eight seconds", lasts.call("Passing by", 8))
	check("and alerts for twenty", lasts.call(told[0], 20))
	check("and then go away too", plaques().is_empty() and not ui.HasDialog)
	settings.AlertsOnly = false

const FIGURES = 21
const YEAR = 37
const MESSAGES = 77
const ORDER = 78
const EVENTS = 136

# Opens the first mission as a saved game, with other numbers in some of its chunks: where, how many bytes and what.
func open(changes: Dictionary) -> void:
	var pak := FileAccess.open(OS.get_environment("PHARAOH_DIR") + "/mission1.pak", FileAccess.READ)
	pak.seek(pak.get_32())
	var save := pak.get_buffer(1 << 20)
	save[3] = 0 # the first mission, and not a map of its own
	var at := 12 + 300 * 20 # after the table of chunks, whose entries tell if each one is compressed and how long it is
	var year := 0
	for chunk in range(7, EVENTS + 1):
		var entry := 12 + chunk * 20
		var size := save.decode_s32(entry + 8) * save.decode_s32(entry + 12)
		var stored := 4 + save.decode_s32(at) if save.decode_s32(entry) else size
		if chunk == YEAR: year = save.decode_s32(at)
		if chunk in changes:
			if save.decode_s32(entry): # what was there goes away, as it cannot be compressed here
				save.encode_s32(entry, 0)
				var rest := save.slice(at + stored)
				save.resize(at)
				save.resize(at + size)
				for i in range(at, at + size): save[i] = 0
				save.append_array(rest)
				stored = size
			for change in changes[chunk].call(year):
				if change[1] == 1: save[at + change[0]] = change[2]
				else: save.encode_s16(at + change[0], change[2])
		at += stored
	FileAccess.open("user://Save/Kiya/changed.sav", FileAccess.WRITE).store_buffer(save)
	change_scene_to_file("res://Ui/family_home.tscn")
	await settle()
	current_scene.get_node("%LoadSavedGame").pressed.emit()
	await settle()
	var list := current_scene.get_node("LoadGameDialog")
	list.get_node("%SaveList").Select(list.get_node("%SaveList").Items.find("changed"))
	list.get_node("%Proceed").pressed.emit()
	city = await settle()
	ui = city.get_node("%Interface")

# A message of the saved game, about a cell of its grid.
func message(slot: int, number: int, year: int, cell := 0) -> Array:
	var at := slot * 48
	return [[at + 4, 2, cell & 0xffff], [at + 6, 2, cell >> 16], [at + 8, 2, year], [at + 10, 2, number], [at + 12, 2, slot], [at + 14, 1, 1],
		[at + 16, 2, -1], [at + 18, 2, -1], [at + 20, 2, -1]]

func places() -> void:
	var middle := 114 * 228 + 114
	root.get_node("SettingsManager").SendsFromMessages = true
	# A fire of this year, a collapse, a fire of two years ago, another of five and a lesson of nine.
	var kept := func(year: int) -> Array:
		return message(0, 111, year, middle) + message(1, 112, year, middle - 10 * 228) + message(2, 111, year - 2, middle + 5) + message(3, 111, year - 5, middle + 5) + message(4, 239, year - 9)
	# The first event asks for 100 deben, in five months.
	var request := func(_year: int) -> Array:
		return [[0, 2, 1], [4 + 2, 1, 1], [4 + 4, 2, 36], [4 + 12, 2, 100], [4 + 40, 2, 0], [4 + 46, 2, 5], [4 + 48, 1, 0], [4 + 50, 1, 1], [4 + 51, 1, 0], [4 + 52, 2, -1], [4 + 96, 1, 0]]
	await open({ MESSAGES: kept, ORDER: func(_year): return [[0, 2, 5]], EVENTS: request })
	root.get_node("SettingsManager").GameSpeed = 100
	for i in 100:
		if ui.HasDialog: break
		await create_timer(0.05).timeout
	ui.Paused = true
	await settle()
	var window: Control = windows()[0]
	check("a request that can be answered is told, with a button to send it", window.get_node("%Send").visible and window.get_node("%AskedText").text.begins_with("100 "))
	window.get_node("%Send").pressed.emit()
	await settle()
	check("which closes the message", not ui.HasDialog)
	await press(ui.get_node("%Messages"))
	var rows: Control = windows()[0].get_node("%Rows")
	check("the button counts them all", ui.get_node("%Messages").get_child(0).text == "6" and rows.get_child_count() == 6)
	await press(rows.get_child(0))
	check("the request was sent, and is not offered again", titles()[-1] == "Compliance now possible" and not windows()[1].get_node("%Send").visible)
	await close_top()
	var camera: Camera2D = city.get_node("%Camera")
	var terrain: Node = city.get_node("%Terrain")
	await press(rows.get_child(5))
	check("a message read again leads to its place", windows().size() == 2 and windows()[1].get_node("%Site").visible)
	windows()[1].get_node("%Go").pressed.emit()
	await settle()
	var first: Vector2i = terrain.CellAt(camera.position)
	check("the list closes too", not ui.HasDialog)

	var spots := []
	for i in 3:
		await press(ui.get_node("%Trouble"))
		spots.append(terrain.CellAt(camera.position) - first)
	check("each click shows the next of the last troubles, and then the first again: %s" % [spots], spots == [Vector2i.ZERO, Vector2i(0, -10), Vector2i.ZERO])
	ui.DeleteOldMessages()
	check("those of five years ago are deleted, but not the lessons", ui.get_node("%Messages").get_child(0).text == "5")
	await press(ui.get_node("%Messages"))
	check("and only they", windows()[0].get_node("%Rows").get_child_count() == 5)

# An enemy in a city without people, even one who is dying.
func defeat() -> void:
	var soldier := func(_year: int) -> Array: return [[388 + 10, 1, 43], [388 + 14, 1, 1], [388 + 20, 2, 30], [388 + 22, 2, 30], [388 + 24, 2, 30], [388 + 26, 2, 30], [388 + 56, 1, 4]]
	await open({ FIGURES: soldier })
	for i in 100:
		if ui.HasDialog: break
		await create_timer(0.05).timeout
	await settle()
	check("a lost city tells it first", windows().size() == 1 and current_scene == city)
	await close_top()
	check("and ends after the player reads it", current_scene.name == "Defeat")
