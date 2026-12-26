extends SceneTree
# Building with the mouse: roads, plots, clearing, giving up and undoing.

var failures := 0
var city: Node
var terrain: TileMapLayer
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

func move(at: Vector2) -> void:
	var event := InputEventMouseMotion.new()
	event.position = at
	event.global_position = at
	root.push_input(event, true)

func press(button: MouseButton, pressed: bool, at: Vector2) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = button
	event.pressed = pressed
	event.position = at
	event.global_position = at
	root.push_input(event, true)

func on_screen(cell: Vector2i) -> Vector2:
	return root.canvas_transform * terrain.map_to_local(cell)

func hold(from: Vector2i, to: Vector2i) -> void:
	move(on_screen(from))
	press(MOUSE_BUTTON_LEFT, true, on_screen(from))
	move(on_screen(to))

func drag(from: Vector2i, to: Vector2i) -> void:
	hold(from, to)
	press(MOUSE_BUTTON_LEFT, false, on_screen(to))

func tile(cell: Vector2i) -> Vector2i: return terrain.get_cell_atlas_coords(cell)
func funds() -> int: return int(ui.get_node("%Funds").text.get_slice(" ", ui.get_node("%Funds").text.get_slice_count(" ") - 1))
func choose(category: String) -> void: ui.get_node("%Categories/" + category).pressed.emit()
func warnings() -> Array: return ui.get_node("%Warnings").get_children().map(func(w): return w.Text)

func _initialize() -> void: run.call_deferred()

func run() -> void:
	change_scene_to_file("res://Ui/enter_family_name.tscn")
	var s := await settle()
	s.get_node("%FamilyNameInput").text = "Kiya"
	s.get_node("%ContinueButton").pressed.emit()
	await settle()
	change_scene_to_file("res://Ui/custom_missions.tscn")
	s = await settle()
	var maps = s.get_node("%MapList")
	maps.Select(maps.Items.find("NAFTA"))
	s.get_node("%Play").pressed.emit()
	city = await settle()
	terrain = city.get_node("%Terrain")
	ui = city.get_node("%Interface")
	var camera: Camera2D = city.get_node("%Camera")
	camera.notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
	var ghost: Node2D = city.get_node("%Ghost")
	var blocked: Polygon2D = city.get_node("%Blocked")
	var cost: Label = city.get_node("%Cost")

	# A stretch of empty desert, far from the river.
	var minimap: Control = ui.get_node("%Minimap")
	press(MOUSE_BUTTON_LEFT, true, minimap.global_position + Vector2(18, 41))
	press(MOUSE_BUTTON_LEFT, false, minimap.global_position + Vector2(18, 41))
	await settle()
	var o := terrain.local_to_map(root.canvas_transform.affine_inverse() * Vector2(420, 400))
	var start := funds()

	move(on_screen(o))
	check("without a tool there is nothing under the mouse", not ghost.visible and not blocked.visible)
	choose("Roads")
	move(on_screen(o))
	check("the road shows green under the mouse", ghost.visible and not blocked.visible and city.get_node("%Builder").position == terrain.map_to_local(o))
	move(ui.get_node("%Panel").global_position + Vector2(50, 50))
	check("and disappears over the panel", not ghost.visible)

	var empty := tile(o + Vector2i(2, 0))
	# The sound plays in another thread and is short: `playing` may miss it, but its end is always announced.
	var clicks := [0]
	city.get_node("%Click").finished.connect(func(): clicks[0] += 1)
	hold(o, o + Vector2i(4, 0))
	check("dragging shows the price, without charging", cost.visible and cost.text == "20" and funds() == start and tile(o + Vector2i(2, 0)) != empty)
	press(MOUSE_BUTTON_RIGHT, true, on_screen(o))
	press(MOUSE_BUTTON_RIGHT, false, on_screen(o))
	check("the right button gives up and keeps the tool", tile(o + Vector2i(2, 0)) == empty and not cost.visible and ui.Category == 1)
	press(MOUSE_BUTTON_LEFT, false, on_screen(o))
	check("releasing after that does not build", funds() == start)
	camera.notification(Node.NOTIFICATION_WM_MOUSE_EXIT) # or the view would scroll while waiting
	for i in 100:
		if clicks[0] > 0: break
		await create_timer(0.02).timeout
	check("the click sounds when the map is pressed", clicks[0] == 1)

	var undo: BaseButton = ui.get_node("%Undo")
	drag(o, o + Vector2i(4, 0))
	check("releasing charges for the road", funds() == start - 20 and not cost.visible and not undo.disabled)
	check("under the mouse, where there is already a road it turns red", blocked.visible and not ghost.visible)
	undo.pressed.emit()
	check("undo restores the ground and the money", funds() == start and tile(o + Vector2i(2, 0)) == empty and undo.disabled)

	drag(o, o + Vector2i(4, 0))
	choose("Housing")
	drag(o + Vector2i(0, 1), o + Vector2i(4, 2))
	check("plots in a rectangle", funds() == start - 120 and tile(o + Vector2i(1, 1)) == tile(o + Vector2i(3, 2)) and warnings().is_empty())
	drag(o + Vector2i(0, 5), o + Vector2i(0, 5))
	check("a plot far from the road warns", funds() == start - 130 and warnings().size() == 1)
	drag(o + Vector2i(0, 5), o + Vector2i(0, 5))
	check("an occupied cell warns and does not charge", funds() == start - 130 and warnings().size() == 2)

	choose("ClearLand")
	move(on_screen(o))
	check("and the pointer becomes a hoe", root.get_node("GameCursor").Shown == 130)
	check("clearing shows nothing under the mouse", not ghost.visible and not blocked.visible)
	var road = tile(o + Vector2i(2, 0))
	drag(o, o + Vector2i(4, 5))
	check("clearing only charges for what was there", funds() == start - 130 - 16 * 2 and undo.disabled)
	check("and leaves sand where the road was", tile(o + Vector2i(2, 0)) != road)

	camera.ChangeScale(1, Vector2(420, 400))
	choose("Roads")
	drag(o, o + Vector2i(0, 2))
	check("with the map zoomed in, builds in the right cell", funds() == start - 162 - 12 and tile(o + Vector2i(0, 1)) != tile(o + Vector2i(1, 1)))
	check("and the usual pointer is back", root.get_node("GameCursor").Shown == 102)
	city.get_node("%Click").stop()
	await create_timer(0.3).timeout # the sound is still fading out
	await settle()
	quit(1 if failures else 0)
