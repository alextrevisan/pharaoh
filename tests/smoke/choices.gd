extends SceneTree
# More of what the original does not have: the city that loads during the briefing, what is cleared in red, the building that is
# highlighted, the alerts, how the map moves, the separators and the question before a saved game is replaced.

var failures := 0
var city: Node
var ui: Control
var terrain: TileMapLayer
var settings: Node

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func settle() -> Node:
	for i in 4: await process_frame
	if root.has_node("LoadingScreen"):
		while root.has_node("LoadingScreen"): await process_frame
		for i in 4: await process_frame
	return current_scene

func hover(cell: Vector2i) -> Vector2:
	var at := root.canvas_transform * terrain.map_to_local(cell)
	var motion := InputEventMouseMotion.new()
	motion.position = at
	motion.global_position = at
	root.push_input(motion, true)
	city.get_node("%Camera").notification(Node.NOTIFICATION_WM_MOUSE_EXIT) # or the view would move with it at the edge
	return at

func button(at: Vector2, pressed: bool, which := MOUSE_BUTTON_LEFT) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = which
	event.pressed = pressed
	event.position = at
	event.global_position = at
	root.push_input(event, true)

func click(cell: Vector2i, which := MOUSE_BUTTON_LEFT) -> void:
	var at := hover(cell)
	button(at, true, which)
	button(at, false, which)

func press(key: Key, ctrl := false) -> void:
	var event := InputEventKey.new()
	event.keycode = key
	event.ctrl_pressed = ctrl
	event.pressed = true
	root.push_input(event, true)

func close_windows() -> void:
	for window in ui.get_node("%Dialogs").get_children(): window.queue_free()
	await settle()

func drag(by: Vector2, mask: int) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = Vector2(400, 400)
	motion.global_position = motion.position
	motion.relative = by
	motion.button_mask = mask
	root.push_input(motion, true)
	city.get_node("%Camera").notification(Node.NOTIFICATION_WM_MOUSE_EXIT)

func _initialize() -> void: run.call_deferred()

func run() -> void:
	settings = root.get_node("SettingsManager")
	change_scene_to_file("res://Ui/enter_family_name.tscn")
	var s := await settle()
	s.get_node("%FamilyNameInput").text = "Kiya"
	s.get_node("%ContinueButton").pressed.emit()
	await settle()
	change_scene_to_file("res://Ui/mission_briefing.tscn") # of the first mission
	s = await settle()
	s.get_node("%Difficulty/%Up").pressed.emit() # it has to load for this level
	var level: int = settings.Difficulty
	for i in 300:
		if s.IsReady: break
		await create_timer(0.1).timeout
	s.get_node("%Continue").pressed.emit()
	check("the city is ready when the player goes on", not root.has_node("LoadingScreen"))
	city = await settle()
	check("and it opens", city.name == "City" and settings.Difficulty == level)
	ui = city.get_node("%Interface")
	terrain = city.get_node("%Terrain")
	await close_windows()

	var camera: Camera2D = city.get_node("%Camera")
	camera.MoveTo(camera.position + Vector2(300, 300))
	settings.StaysAtEdge = true
	var before := camera.position
	var edge := InputEventMouseMotion.new()
	root.push_input(edge, true) # at the corner of the window
	for i in 10: await process_frame
	check("the edge does not move the map", camera.position == before)
	settings.StaysAtEdge = false
	for i in 10: await process_frame
	check("but it usually does", camera.position != before)
	camera.notification(Node.NOTIFICATION_WM_MOUSE_EXIT)

	camera.MoveTo(before)
	drag(Vector2(40, 20), MOUSE_BUTTON_MASK_RIGHT)
	check("the ground goes with the mouse", camera.position == before - Vector2(40, 20))
	settings.DragsBackwards = true
	drag(Vector2(40, 20), MOUSE_BUTTON_MASK_RIGHT)
	check("or the view does", camera.position == before)
	settings.KeepsRightButton = true
	drag(Vector2(40, 20), MOUSE_BUTTON_MASK_RIGHT)
	check("the right button may do nothing", camera.position == before)
	drag(Vector2(-40, -20), MOUSE_BUTTON_MASK_MIDDLE)
	check("while the middle one goes on", camera.position == before - Vector2(40, 20))

	# A road, to be cleared.
	ui.Select(1)
	var free := Vector2i(-1, -1)
	var middle: Vector2i = terrain.CellAt(camera.position)
	for d in 200:
		var cell := middle + Vector2i(d % 14 - 7, d / 14 - 7)
		hover(cell)
		if city.get_node("%Ghost").visible:
			free = cell
			break
	var bare := terrain.get_cell_atlas_coords(free)
	click(free)
	await settle()
	var road := terrain.get_cell_atlas_coords(free)
	check("there is a road", free.x >= 0 and road != bare)
	var doomed: Node2D = city.get_node("Tints/Doomed")
	ui.Select(2)
	button(hover(free), true)
	await settle()
	check("without the option it goes away at once", doomed.Count == 0 and terrain.get_cell_atlas_coords(free) != road)
	button(hover(free), true, MOUSE_BUTTON_RIGHT)
	settings.MarksCleared = true
	button(hover(free), true)
	await settle()
	check("with it, it stays in red", doomed.Count == 1 and terrain.get_cell_atlas_coords(free) == road)
	button(hover(free), true, MOUSE_BUTTON_RIGHT)
	await settle()
	check("giving up leaves it there", doomed.Count == 0 and terrain.get_cell_atlas_coords(free) == road)
	button(hover(free), true)
	button(hover(free), false)
	await settle()
	check("and then it is gone", doomed.Count == 0 and terrain.get_cell_atlas_coords(free) != road)

	ui.Select(0)
	click(free)
	click(free, MOUSE_BUTTON_RIGHT) # the tool goes away
	await settle()
	settings.LightsSelected = true
	var selected: Node2D = city.get_node("Tints/Selected")
	click(free, MOUSE_BUTTON_RIGHT)
	await settle()
	check("the building of the panel is brighter", ui.HasDialog and selected.Count == 1)
	await close_windows()
	await settle()
	check("until it closes", selected.Count == 0)

	settings.AlertsOnly = true
	var warnings: Control = ui.get_node("%Warnings")
	for old in warnings.get_children(): old.free()
	ui.Announce(100)
	await settle()
	check("a message is only told", not ui.HasDialog and warnings.get_child_count() == 1)
	var at: Vector2 = warnings.get_child(0).get_global_rect().get_center()
	button(at, true)
	button(at, false)
	await settle()
	check("and opens with a click", ui.HasDialog and warnings.get_child_count() == 0)
	await close_windows()

	settings.AlertsOnly = false
	settings.SendsFromMessages = true
	ui.Announce(120)
	await settle()
	var message: Control = ui.get_node("%Dialogs").get_child(0)
	check("only the messages about a request offer to send it", not message.get_node("%Send").visible and not message.get_node("%Asked").visible)
	await close_windows()

	ui.Warn("One")
	ui.Warn("Two")
	click(free, MOUSE_BUTTON_RIGHT)
	await close_windows()
	check("warnings stay for a while", warnings.get_child_count() == 2)
	settings.DismissesWarnings = true
	click(free, MOUSE_BUTTON_RIGHT)
	await close_windows()
	check("or until the right button", warnings.get_child_count() == 0)

	settings.GameSpeed = 70
	ui.SlowForAttack()
	check("time slows down for an attack", settings.GameSpeed == 30)
	settings.GameSpeed = 10
	ui.SlowForAttack()
	check("and never gets faster", settings.GameSpeed == 10)

	var troops: Control = ui.get_node("%Panel/TroopsPanel")
	settings.ShowsTroops = true
	ui.Pick(44)
	var fort := free
	for i in 400:
		fort = free + Vector2i(i % 20 - 10, i / 20 - 10)
		hover(fort)
		if city.get_node("%Ghost").visible and city.get_node("%Ghost").modulate.a == 1: break
	click(fort)
	await settle()
	ui.CloseMenu()
	await close_windows()
	click(fort)
	await settle()
	check("a fort shows its company in the control panel", troops.is_visible_in_tree() and not ui.HasDialog)
	check("without orders if it has no soldiers", not troops.get_node("%Orders").visible and troops.get_node("%About").text != "")
	click(fort, MOUSE_BUTTON_RIGHT)
	await settle()
	check("until the right button", not troops.visible and not ui.HasDialog)
	click(fort)
	ui.Select(1)
	await settle()
	check("or until the player builds again", not troops.visible)
	ui.Select(-1)
	click(fort, MOUSE_BUTTON_RIGHT)
	await settle()
	check("the right button still opens the window", ui.HasDialog and not troops.visible)
	var company: Control = ui.get_node("%Dialogs").get_child(0)
	check("with its standard and its facts", company.get_node("%Emblem").texture != null and company.get_node("%Morale").text != "")
	check("and nothing to order without soldiers", not company.get_node("%Orders").visible and company.get_node("%Recall").disabled and company.get_node("%RecallAll").disabled and company.get_node("%About").text != "")
	await close_windows()
	settings.ShowsTroops = false

	ui.ShowFunds(31665)
	check("numbers are usually whole", ui.get_node("%Funds").text.ends_with("31665"))
	settings.SeparatesThousands = true
	ui.ShowFunds(31665)
	check("or have separators", ui.get_node("%Funds").text.ends_with("31,665"))

	for i in 2:
		ui.Open("save_game_dialog")
		await settle()
		var dialog: Control = ui.get_node("%Dialogs").get_child(0)
		dialog.get_node("%FileName").text = "Twice"
		dialog.get_node("%Proceed").pressed.emit()
		await settle()
		check("a saved game is only replaced after asking" if i else "a new one is saved at once", ui.HasDialog == (i == 1))
		if i:
			dialog.get_node("ConfirmDialog/%Yes").pressed.emit()
			await settle()
			check("and then it is", not ui.HasDialog)

	ui.Open("options_dialog")
	await settle()
	check("there are three ways to show the game", ui.get_node("%Dialogs").get_child(0).get_node("%DisplayMode").item_count == 3)
	quit(1 if failures else 0)
