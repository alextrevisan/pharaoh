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

	var menu: Control = ui.get_node("%BuildMenu")
	var button: BaseButton = ui.get_node("%OverlaysButton")
	button.pressed.emit()
	check("the button lists the overlays", menu.visible and menu.get_child_count() == 10 and menu.get_child(2).get_node("Name").text == "Water")
	button.pressed.emit()
	check("and closes the list", not menu.visible)
	button.pressed.emit()
	menu.get_node("Overlay1").pressed.emit()
	check("the risks have a list of their own", menu.visible and menu.get_child_count() == 5 and menu.get_child(0).get_node("Name").text == "Fire")
	menu.get_node("Overlay8").pressed.emit()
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
