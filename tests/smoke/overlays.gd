extends SceneTree
# Overlays: the menu, its second list, the keys, and the name on the button.

var failures := 0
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

func press(key: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = key
	event.pressed = true
	root.push_input(event)

func shown() -> String: return ui.get_node("%Overlays").text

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
	var city := await settle()
	ui = city.get_node("%Interface")
	var terrain: TileMapLayer = city.get_node("%Terrain")
	ui.get_node("%Dialogs/MessageWindow/%Close").pressed.emit()
	await settle()

	var menu: Control = ui.get_node("OverlayMenu")
	var list: Control = menu.get_node("%Main")
	var nested: Control = menu.get_node("%Nested")
	var button: BaseButton = ui.get_node("%OverlaysButton")
	var edge: float = ui.get_node("%Panel").global_position.x
	button.pressed.emit()
	await settle()
	check("the button lists the overlays", menu.visible and list.get_children().filter(func(line): return line.visible).size() == 10 and list.get_child(2).get_node("Name").text == "Water")
	check("beside the panel, below the button", list.global_position == Vector2(edge - 170, 74))
	button.pressed.emit()
	check("and closes the list", not menu.visible)
	button.pressed.emit()
	list.get_node("Overlay1").mouse_entered.emit()
	await settle()
	check("the mouse over the risks opens a list of their own", list.is_visible_in_tree() and nested.visible
		and menu.get_node("%Items").get_child_count() == 5 and menu.get_node("%Items").get_child(0).get_node("Name").text == "Fire")
	check("to the left, at the height of the line", nested.global_position == Vector2(edge - 348, list.get_node("Overlay1").global_position.y))
	list.get_node("Overlay3").mouse_entered.emit()
	check("and over another line, that of the other", nested.global_position.y == list.get_node("Overlay3").global_position.y
		and menu.get_node("%Items").get_child_count() == 6)
	list.get_node("Overlay45").mouse_entered.emit()
	check("a line without a list closes it", menu.visible and not nested.visible)
	list.get_node("Overlay1").mouse_entered.emit()
	list.get_node("Overlay1").mouse_exited.emit()
	menu.get_node("%Items").get_node("Overlay8").mouse_entered.emit()
	await create_timer(0.7).timeout
	check("the mouse may cross to it", nested.visible)
	menu.get_node("%Items").get_node("Overlay8").mouse_exited.emit()
	await create_timer(0.7).timeout
	check("and it closes after the mouse leaves", not nested.visible and menu.visible)
	list.get_node("Overlay1").pressed.emit()
	menu.get_node("%Items").get_node("Overlay8").pressed.emit()
	check("choosing one closes it and names the button", not menu.visible and shown() == "Fire")

	var before := terrain.get_used_cells().map(func(cell): return terrain.get_cell_atlas_coords(cell))
	press(KEY_W)
	check("a key changes to its overlay", shown() == "Water")
	check("the land has another look", terrain.get_used_cells().map(func(cell): return terrain.get_cell_atlas_coords(cell)) != before)
	press(KEY_W)
	check("and again to the city", shown() == "Overlays")
	check("that looks as before", terrain.get_used_cells().map(func(cell): return terrain.get_cell_atlas_coords(cell)) == before)
	press(KEY_SPACE)
	check("the space bar goes back to the last one", shown() == "Water")
	press(KEY_SPACE)
	check("and leaves it", shown() == "Overlays")

	print("RESULT: ", "ok" if failures == 0 else "%d failures" % failures)
	quit(failures)
