extends SceneTree
# What the original does not have: the top bar, disabling buildings, copying orders, the grid, more overlays, the keys and the quick save.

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

func is_free_in_view(cell: Vector2i) -> bool:
	var at: Vector2 = root.canvas_transform * terrain.CenterOf(Vector2(cell))
	var motion := InputEventMouseMotion.new()
	motion.position = at
	motion.global_position = at
	root.push_input(motion, true)
	city.get_node("%Camera").notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
	return city.get_node("%Ghost").visible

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
	s.get_node("%Continue").pressed.emit()
	city = await settle()
	ui = city.get_node("%Interface")
	terrain = city.get_node("%Terrain")
	await close_windows()

	var grid: Node2D = city.get_node("%Grid")
	var status: Control = ui.get_node("CityStatus")
	check("without the options, nothing changes", not status.visible and grid.Count == 0)
	settings.ShowsCityStatus = true
	settings.ShowsGrid = true
	settings.ClosesBuildings = true
	settings.ShowsMoreOverlays = true
	settings.ShowsAreaSize = true
	status.Refresh()
	await settle()
	check("the bar tells more", status.visible and status.get_node("%Health/Value").text.is_valid_int())
	press(KEY_6)
	await settle()
	check("a key opens the overseer of the granaries", ui.get_node("%Dialogs").get_child_count() == 1)
	await close_windows()

	var camera: Camera2D = city.get_node("%Camera")
	var before := camera.position
	press(KEY_F1, true)
	camera.MoveTo(before + Vector2(600, 300))
	var moved := camera.position
	press(KEY_F1)
	check("a bookmark goes back to its place", moved.distance_to(before) > 100 and camera.position.distance_to(before) < 60)

	# The compass beside the date.
	var center: Vector2i = terrain.CellAt(camera.position)
	var cells := terrain.get_used_cells().size()
	ui.get_node("Pyramid/Compass/Left").pressed.emit()
	check("the compass turns the view around the same place", terrain.Turn == 3 and (terrain.CellAt(camera.position) - center).length() < 3 and terrain.get_used_cells().size() == cells)
	check("a cell has its place in the turned view", terrain.CellAt(terrain.CenterOf(Vector2(center))) == center and terrain.ToView(center) != center)
	ui.Select(1)
	var held := center
	for d in 200:
		held = center + Vector2i(d % 14 - 7, d / 14 - 7)
		if is_free_in_view(held): break
	check("what is built goes under the mouse", is_free_in_view(held) and city.get_node("%Builder").position.distance_to(terrain.MiddleOf(held)) < 1)
	ui.Select(1)
	press(KEY_HOME)
	check("a key turns it back", terrain.Turn == 0 and terrain.get_used_cells().size() == cells)

	# An area being dragged, and then the road that it leaves there.
	ui.Select(1)
	var free := Vector2i(-1, -1)
	var middle: Vector2i = terrain.CellAt(camera.position)
	for d in 200:
		var cell := middle + Vector2i(d % 14 - 7, d / 14 - 7)
		hover(cell)
		if city.get_node("%Ghost").visible:
			free = cell
			break
	check("there is a place for a road", free.x >= 0)
	button(hover(free), true)
	await settle()
	check("the size of the area shows", city.get_node("%AreaSize").visible and city.get_node("%AreaSize").text == "1 x 1")
	button(hover(free), false)
	click(free, MOUSE_BUTTON_RIGHT)
	await settle()
	check("the tool is away", ui.Category == -1)
	hover(free)
	press(KEY_Q)
	await settle()
	check("the key builds another of the same", ui.Category == 1)
	click(free, MOUSE_BUTTON_RIGHT)
	await settle()

	var overlays: Control = ui.get_node("OverlayMenu")
	ui.get_node("%OverlaysButton").pressed.emit()
	var others: Control = overlays.get_node("%Main").get_child(-1)
	check("there are more overlays", others.visible)
	others.pressed.emit()
	check("with their names", overlays.get_node("%Items").get_child_count() == 5 and overlays.get_node("%Items/Overlay1002/Name").text == "Employment")
	overlays.get_node("%Items/Overlay1002").pressed.emit()
	check("the button has the name of the overlay", ui.get_node("%Overlays").text == "Employment")
	press(KEY_SPACE)

	ui.Open("shortcuts_dialog")
	await settle()
	var dialog: Control = ui.get_node("%Dialogs").get_child(0)
	var pause: Button
	for row in dialog.get_node("%List").get_children():
		if row.has_node("Name") and row.get_node("Name").text == "Pause": pause = row.get_node("Key")
	pause.pressed.emit()
	press(KEY_K)
	check("the key is another", pause.text == "K")
	dialog.get_node("%Ok").pressed.emit()
	await settle()
	press(KEY_P)
	check("the old key does nothing", not ui.Paused)
	press(KEY_K)
	check("the new one pauses", ui.Paused)
	press(KEY_K)

	press(KEY_F5)
	var path := "user://Save/Kiya/quicksave.sav"
	var limit := Time.get_ticks_msec() + 5000 # frames are short without a screen
	while not FileAccess.file_exists(path) and Time.get_ticks_msec() < limit:
		await process_frame
	check("the quick save is there", FileAccess.file_exists(path))
	press(KEY_F9)
	await settle()
	check("the quick load asks first", ui.get_node("%Dialogs").get_child_count() == 1)
	ui.get_node("%Dialogs").get_child(0).get_node("%Yes").pressed.emit()
	await process_frame
	await settle()
	check("and opens the city", current_scene != city and current_scene.has_node("%Interface"))
	quit(1 if failures else 0)
