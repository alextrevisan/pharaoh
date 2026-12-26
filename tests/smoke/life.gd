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

func hover(cell: Vector2i) -> Vector2:
	var at := root.canvas_transform * terrain.map_to_local(cell)
	var motion := InputEventMouseMotion.new()
	motion.position = at
	motion.global_position = at
	root.push_input(motion, true)
	return at

func click(cell: Vector2i, button := MOUSE_BUTTON_LEFT) -> void:
	var at := hover(cell)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button
		event.pressed = pressed
		event.position = at
		event.global_position = at
		root.push_input(event, true)

func press(key: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = key
	event.pressed = true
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
	root.get_node("SettingsManager").ShowsRounds = true
	var marks: Node2D = city.get_node("%Rounds")
	ui.get_node("%Categories/Municipal").pressed.emit()
	for item in ui.get_node("%BuildMenu").get_children():
		if item.get_node("Name").text == "Firehouse": item.pressed.emit()
	hover(near)
	check("where a firehouse does not fit, nobody would leave it", marks.Count == 0)
	var station := near
	for x in range(-4, 5):
		for y in range(-4, 5):
			if marks.Count > 0: continue
			station = near + Vector2i(x, y)
			hover(station)
	check("where it fits, it shows where the marshal would go", marks.Count > 0)
	click(station)
	check("once it is there, no other fits", marks.Count == 0)
	ui.Select(-1)
	for news in ui.get_node("%Dialogs").get_children(): news.free()
	click(station, MOUSE_BUTTON_RIGHT)
	await settle()
	check("whoever looks at it sees the same", ui.has_node("%Dialogs/InfoPanel") and marks.Count > 0)
	ui.get_node("%Dialogs/InfoPanel/%Close").pressed.emit()
	await settle()
	check("until the panel closes", marks.Count == 0 and not ui.HasDialog)
	press(KEY_F)
	await settle()
	check("the overlay of fire shows where all the marshals go", marks.Count > 0)
	press(KEY_F)
	await settle()
	check("and the whole city does not", marks.Count == 0)
	root.get_node("SettingsManager").ShowsRounds = false

	var settings := root.get_node("SettingsManager")
	var summary: Control = ui.get_node("%Panel/CitySummary")
	check("the control panel has no summary, like the original", not summary.visible)
	press(KEY_EQUAL)
	check("a key makes time faster, and says so", settings.GameSpeed == 20 and ui.get_node("%Warnings").get_child(-1).Text.contains("20%"))
	settings.ShowsSummary = true
	root.size = Vector2i(1024, 768)
	await settle()
	summary.Refresh()
	press(KEY_MINUS)
	check("another makes it slower, and the summary shows it", settings.GameSpeed == 10 and summary.get_node("%SpeedValue").text == "10%")
	await settle()
	var parts := summary.get_node("%Parts").get_children()
	check("only the parts that fit are there", parts[0].visible and not parts[-1].visible and ui.get_node("%Panel").get_global_rect().encloses(summary.get_global_rect()))
	root.size = Vector2i(1920, 1080)
	await settle()
	summary.Refresh()
	await settle()
	check("a large window has them all", parts.all(func(part): return part.visible) and ui.get_node("%Panel").get_global_rect().encloses(summary.get_global_rect()))
	settings.ShowsCityStatus = true
	ui.get_node("CityStatus").Refresh()
	summary.Refresh()
	var above: bool = ui.get_node("CityStatus/%Ratings").visible
	check("the ratings are not in both places", above and not parts[-1].visible and parts[-2].visible and ui.get_node("%Population").tooltip_text.contains("Room for"))
	settings.ShowsCityStatus = false
	ui.get_node("CityStatus").Refresh()
	summary.Refresh()
	check("and come back to the summary", parts[-1].visible and not ui.get_node("%Population").tooltip_text.contains("Room for"))
	summary.get_node("%Pause").pressed.emit()
	check("its button stops time", ui.Paused)
	summary.get_node("%Pause").pressed.emit()
	summary.get_node("%Employment").pressed.emit()
	await settle()
	var overseers: Control = ui.get_node("%Dialogs").get_child(-1)
	check("a title leads to its overseer, whose hall takes the whole window", not ui.Paused and overseers.get_node("Hall").get_global_rect().size == Vector2(1920, 1080))
	overseers.free()
	settings.ShowsSummary = false
	city.get_node("%Click").stop()
	await create_timer(0.3).timeout
	quit(1 if failures else 0)
