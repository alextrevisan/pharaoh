extends SceneTree
# Building menus: what the mission allows, prices, and putting a building on the map.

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

func click(cell: Vector2i) -> void: click_at(root.canvas_transform * terrain.map_to_local(cell))

func click_at(at: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = at
	motion.global_position = at
	root.push_input(motion, true)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = pressed
		event.position = at
		event.global_position = at
		root.push_input(event, true)

func right_click(cell: Vector2i) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_RIGHT
	event.pressed = true
	event.position = root.canvas_transform * terrain.map_to_local(cell)
	event.global_position = event.position
	root.push_input(event, true)

func tile(cell: Vector2i) -> Vector2i: return terrain.get_cell_atlas_coords(cell)
func funds() -> int: return int(ui.get_node("%Funds").text.split(" ", false)[-1])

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
	terrain = city.get_node("%Terrain")
	ui = city.get_node("%Interface")
	city.get_node("%Camera").notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
	root.get_node("SettingsManager").GameSpeed = 10

	check("the mission starts with its message", ui.get_node("%Dialogs/MessageWindow/%Title").text == "Housing and Roads")
	ui.get_node("%Dialogs/MessageWindow/%Close").pressed.emit()
	await settle()

	var menu: Control = ui.get_node("%BuildMenu")
	check("the first mission starts with almost everything closed", ui.get_node("%Categories/Storage").disabled
		and ui.get_node("%SmallCategories/Municipal").disabled and not ui.get_node("%Categories/Health").disabled)
	ui.get_node("%Categories/Health").pressed.emit()
	check("only the well is offered, with its price", menu.visible and menu.get_child_count() == 1
		and menu.get_child(0).get_node("Name").text == "Well" and menu.get_child(0).get_node("Price").text == "5Db")
	var before := funds()
	var item: Control = menu.get_child(0)
	await settle()
	var on_item := item.get_global_rect().get_center()
	var under := terrain.local_to_map(terrain.to_local(root.canvas_transform.affine_inverse() * on_item))
	var beneath := tile(under)
	click_at(on_item)
	check("the click that chooses a building does not reach the map", tile(under) == beneath and funds() == before
		and ui.get_node("%Warnings").get_child_count() == 0)
	check("choosing closes the menu", not menu.visible)

	var start := funds()
	var dry := Vector2i(41, 56)
	var ground := tile(dry)
	click(dry)
	check("the well under the mouse is faded there", city.get_node("%Ghost").visible and city.get_node("%Ghost").modulate.a < 1)
	check("a well needs groundwater", tile(dry) == ground and funds() == start and ui.get_node("%Warnings").get_child_count() == 1)
	var grass := Vector2i(33, 45)
	var over := InputEventMouseMotion.new()
	over.position = root.canvas_transform * terrain.map_to_local(grass)
	over.global_position = over.position
	root.push_input(over, true)
	var picture: Sprite2D = city.get_node("%Ghost").get_child(0)
	check("and not where it can be built", city.get_node("%Ghost").modulate.a == 1)
	check("the well under the mouse stands on its cell", city.get_node("%Ghost").visible and picture.position == Vector2(-30, 15 - picture.texture.get_height()))
	ground = tile(grass)
	click(grass)
	check("on the grass it is built and paid", tile(grass) != ground and funds() == start - 5)
	var well := tile(grass)
	click(grass)
	check("the place is taken", tile(grass) == well and funds() == start - 5)
	ui.get_node("%Undo").pressed.emit()
	check("undo takes it back", tile(grass) == ground and funds() == start)

	var turn := InputEventKey.new()
	turn.keycode = KEY_R
	turn.pressed = true
	root.push_input(over, true)
	root.push_input(turn, true)
	check("R turns the building under the mouse", city.get_node("%Ghost").visible and city.get_node("%Ghost").get_child(0).flip_h)
	click(grass)
	check("and it is built turned", tile(grass) == well and terrain.get_cell_alternative_tile(grass) != 0 and funds() == start - 5)
	ui.get_node("%Undo").pressed.emit()
	check("undo takes the turned one back too", tile(grass) == ground and terrain.get_cell_alternative_tile(grass) == 0 and funds() == start)

	var reach: Node2D = city.get_node("%Reach")
	check("the reach does not show unless asked for", reach.Count == 0)
	root.get_node("SettingsManager").ShowsReach = true
	over.position = root.canvas_transform * terrain.map_to_local(grass + Vector2i(1, 0))
	root.push_input(over, true)
	check("the reach of the well shows around it", reach.Count == 24)
	root.get_node("SettingsManager").ShowsReach = false
	var rounds: Node2D = city.get_node("%Rounds")
	check("nobody leaves a well", rounds.Count == 0)

	ui.get_node("%Categories/Health").pressed.emit()
	ui.get_node("%Categories/Roads").pressed.emit()
	check("another category closes the menu", not menu.visible)

	right_click(dry)
	check("the right button puts the tool away", ui.Category == -1 and not ui.HasDialog)
	right_click(dry)
	var panel: Control = ui.get_node("%Dialogs/InfoPanel")
	check("without a tool it tells what is there", panel.get_node("%Title").text == "Empty land" and panel.get_node("%Below").get_child(0).get_node("Words").text.begins_with("Open land is prime"))
	panel.get_node("%Close").pressed.emit()
	await settle()
	check("the check mark closes the panel", not ui.HasDialog)

	root.get_node("SettingsManager").GameSpeed = 10
	city.get_node("%Click").stop()
	await create_timer(0.3).timeout
	quit(1 if failures else 0)
