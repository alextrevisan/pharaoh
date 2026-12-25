extends SceneTree
# People arriving: the plot beside the road becomes a house, and the one far from it vanishes.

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

func click(cell: Vector2i) -> void:
	var at := root.canvas_transform * terrain.map_to_local(cell)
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

func tile(cell: Vector2i) -> Vector2i: return terrain.get_cell_atlas_coords(cell)
func population() -> int: return int(ui.get_node("%Population").text.split(" ", false)[-1])

func wait_until(done: Callable) -> bool:
	for i in 80:
		if done.call(): return true
		await create_timer(0.1).timeout
	return false

func _initialize() -> void: run.call_deferred()

func run() -> void:
	change_scene_to_file("res://Ui/enter_family_name.tscn")
	var s := await settle()
	s.get_node("%FamilyNameInput").text = "Kiya"
	s.get_node("%ContinueButton").pressed.emit()
	await settle()

	# The first mission, started early through the saved game that it is.
	var pak := FileAccess.open(OS.get_environment("PHARAOH_DIR") + "/mission1.pak", FileAccess.READ)
	pak.seek(pak.get_32())
	var save := FileAccess.open("user://Save/Kiya/mission.sav", FileAccess.WRITE)
	save.store_buffer(pak.get_buffer(1 << 20))
	save.close()
	change_scene_to_file("res://Ui/family_home.tscn")
	s = await settle()
	s.get_node("%LoadSavedGame").pressed.emit()
	var dialog := s.get_node("LoadGameDialog")
	dialog.get_node("%SaveList").Select(0)
	dialog.get_node("%Proceed").pressed.emit()
	city = await settle()
	terrain = city.get_node("%Terrain")
	ui = city.get_node("%Interface")
	city.get_node("%Camera").notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
	var figures: Node2D = city.get_node("%Figures")
	check("the mission's animals appear", figures.get_child_count() > 0)
	var animals := figures.get_child_count()

	root.get_node("SettingsManager").GameSpeed = 100
	var near := Vector2i(41, 56)
	var far := Vector2i(34, 48)
	var ground := [tile(near), tile(far)]
	ui.get_node("%Categories/Housing").pressed.emit()
	click(near)
	click(far)
	var lot := tile(near)
	check("two plots", lot != ground[0] and tile(far) == lot)
	check("starts with nobody", population() == 0)
	check("the plot far from the road vanishes", await wait_until(func(): return tile(far) != lot))
	check("a family appears on its way", await wait_until(func(): return figures.get_child_count() > animals))
	check("and occupies the plot", await wait_until(func(): return population() == 5) and tile(near) != lot)
	await settle()
	check("whoever arrived leaves the map", figures.get_child_count() == animals)

	root.get_node("SettingsManager").GameSpeed = 10
	city.get_node("%Click").stop()
	await create_timer(0.3).timeout
	quit(1 if failures else 0)
