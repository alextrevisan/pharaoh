extends SceneTree
# The city: terrain, water animation, camera, interface and return to the menus.

var failures := 0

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

func open_map(name: String) -> Node:
	var s := await goto("custom_missions")
	var maps = s.get_node("%MapList")
	maps.Select(maps.Items.find(name))
	s.get_node("%Play").pressed.emit()
	return await settle()

func open_mission(id: int) -> Node:
	var s := await goto("explore_history")
	s.get_node("%IndividualMissions").pressed.emit()
	s.get_node("%MissionList").Select(id)
	s.get_node("%Play").pressed.emit()
	s = await settle()
	s.get_node("%Continue").pressed.emit()
	return await settle()

func wheel(button: MouseButton, at: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = at
	motion.global_position = at
	root.push_input(motion, true)
	current_scene.get_node("%Camera").notification(Node.NOTIFICATION_WM_MOUSE_EXIT) # or it goes to the edge
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button
		event.pressed = pressed
		event.position = at
		event.global_position = at
		root.push_input(event, true)

func key(code: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.pressed = pressed
	Input.parse_input_event(event)

func _initialize() -> void: run.call_deferred()

func run() -> void:
	var s := await goto("enter_family_name")
	s.get_node("%FamilyNameInput").text = "Kiya"
	s.get_node("%ContinueButton").pressed.emit()
	await settle()

	var city := await open_map("Bridges")
	check("the standalone map opens the city", city.name == "City")
	var hover: Control = city.get_node("%Hover")
	check("nothing to tell over the bare land", hover._get_tooltip(Vector2(300, 300)) == "" and hover._make_custom_tooltip("") == null)
	var tip: Control = hover._make_custom_tooltip("Unemployment")
	check("the palace tells the state of the city", tip.get_child(1).text.ends_with("%") and tip.get_child(2).text == "Culture rating")
	tip.free()
	var terrain: TileMapLayer = city.get_node("%Terrain")
	var camera: Camera2D = city.get_node("%Camera")
	check("the map cells are drawn", terrain.get_used_cells().size() > 9000)
	# Corner of the view in half cells, read from the original: x - y = -35 and x + y = 70.
	var first: Rect2 = Rect2(terrain.map_to_local(Vector2i.ZERO) - Vector2(30, 15), Vector2.ZERO)
	check("opens where the original opens", camera.View.position == first.position + Vector2(-35 * 30, 70 * 15))
	var source: TileSetAtlasSource = terrain.tile_set.get_source(0)
	var animated := terrain.get_used_cells().filter(func(c): return source.get_tile_animation_frames_count(terrain.get_cell_atlas_coords(c)) == 6)
	check("the water is animated (%d cells)" % animated.size(), animated.size() > 1000)

	var before := camera.position
	key(KEY_RIGHT, true)
	await create_timer(0.3).timeout
	key(KEY_RIGHT, false)
	check("the arrow key moves the camera", camera.position.x > before.x and camera.position.y == before.y)
	for corner in [Vector2(-99999, -99999), Vector2(99999, 99999)]:
		camera.MoveTo(corner)
		check("the camera does not leave the map at %s" % corner, terrain.Bounds.encloses(camera.View))
	var drag := InputEventMouseMotion.new()
	drag.button_mask = MOUSE_BUTTON_MASK_RIGHT
	drag.relative = Vector2(50, 20)
	before = camera.position
	root.push_input(drag, true)
	check("dragging pulls the map", camera.position == before - Vector2(50, 20))

	# Window and scale: the interface does not stretch, and only the map changes size.
	var ui: Control = city.get_node("%Interface")
	var panel: Control = ui.get_node("%Panel")
	var before_size := root.size
	# Headless, the mouse is always in the corner, and the window edge scrolls the map.
	camera.notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
	camera.MoveTo(terrain.Bounds.get_center())
	var corner: Vector2 = camera.View.position
	for size in [Vector2i(1600, 1000), Vector2i(800, 600)]:
		root.size = size
		await settle()
		check("at %s the panel stays at the edge, the same size" % size, panel.position.x + panel.size.x == size.x - 24 and panel.size == Vector2(162, size.y - 30))
		check("at %s the window only shows more or less map" % size, camera.View.size == Vector2(size.x - 186, size.y - 30) and camera.View.position == corner)
	root.size = before_size
	await settle()
	var at := Vector2(200, 300)
	var under: Vector2 = root.canvas_transform.affine_inverse() * at
	wheel(MOUSE_BUTTON_WHEEL_UP, at)
	await settle()
	check("the wheel zooms the map around the mouse", camera.zoom.x == 1.5 and (root.canvas_transform.affine_inverse() * at).distance_to(under) < 2)
	check("the map scale does not affect the interface", panel.size == Vector2(162, before_size.y - 30) and panel.scale == Vector2.ONE)
	for i in 9: wheel(MOUSE_BUTTON_WHEEL_DOWN, at)
	check("the scale has a limit", camera.zoom.x == 0.5 and city.get_node("%Gaps").visible)
	camera.ChangeScale(2, at)
	check("back to normal, without filtering", camera.zoom.x == 1 and not city.get_node("%Gaps").visible)
	for place in ["%Picture", "%Categories/Housing", "%Minimap", "Bar"]:
		var over: Vector2 = city.get_node("%Interface").get_node(place).get_global_rect().get_center()
		wheel(MOUSE_BUTTON_WHEEL_UP, over)
		check("the wheel over %s leaves the map alone" % place, camera.zoom.x == 1)

	check("shows the scenario's funds, population and date", ui.get_node("%Funds").text.ends_with(" 7500")
		and ui.get_node("%Population").text.ends_with(" 0") and ui.get_node("%Year").text.begins_with("500"))
	var minimap: Control = ui.get_node("%Minimap")
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = true
	click.position = minimap.global_position + minimap.size / 2
	click.global_position = click.position
	camera.MoveTo(terrain.Bounds.position)
	before = camera.position
	root.push_input(click, true)
	check("clicking the minimap moves the camera", camera.position != before)
	var marked: Control = ui.get_node("%View")
	check("the view is in the middle of the minimap", (marked.position + marked.size / 2).distance_to(minimap.size / 2) < 3)
	var width: float = camera.View.size.x
	corner = camera.View.position
	ui.get_node("%Collapse").pressed.emit()
	check("collapsing the panel shows more map", camera.View.size.x == width + 120 and camera.View.position == corner)
	ui.get_node("%Expand").pressed.emit()
	check("and expanding undoes it", camera.View.size.x == width and panel.visible)

	ui.get_node("%Categories/Food").pressed.emit()
	check("choosing a category marks both panels", ui.Category == 3 and ui.get_node("%SmallCategories/Food").button_pressed
		and ui.get_node("%Picture").texture == ui.Pictures[3])
	key(KEY_ESCAPE, true)
	key(KEY_ESCAPE, false)
	await settle()
	check("Esc drops the category before leaving", current_scene == city and ui.Category == -1 and not ui.get_node("%Categories/Food").button_pressed)
	var menu: PopupMenu = ui.get_node("%Options")
	menu.popup()
	menu.set_focused_item(1)
	await settle()
	var yellow: Label = menu.get_children().filter(func(n): return n is Label)[0]
	check("the item under the mouse gets the yellow font", yellow.visible and yellow.text == menu.get_item_text(1)
		and yellow.get_theme_font("font") == yellow.get_theme_font("font", "YellowLabel"))
	menu.set_focused_item(-1)
	await settle()
	check("and returns to normal when the mouse leaves", not yellow.visible)
	menu.hide()
	ui.get_node("%File").index_pressed.emit(5)
	key(KEY_ESCAPE, true)
	key(KEY_ESCAPE, false)
	await settle()
	check("with a window open, the city waits", current_scene == city and ui.HasDialog and not camera.is_processing())
	ui.get_node("%Dialogs").get_child(0).get_node("%No").pressed.emit()
	await settle()
	check("and resumes when it closes", not ui.HasDialog and camera.is_processing())
	ui.get_node("%File").index_pressed.emit(1)
	city = await settle()
	check("replaying opens the same map", city.name == "City" and city.get_node("%Interface/%Funds").text.ends_with(" 7500"))

	var music: AudioStreamPlayer = root.get_node("SoundManager/Music")
	key(KEY_ESCAPE, true)
	key(KEY_ESCAPE, false)
	s = await settle()
	for i in 200: # the music is read behind the scenes
		if music.playing: break
		await process_frame
	check("Esc returns to the menus, with the music", s.name == "FamilyHome" and music.playing)

	city = await open_mission(0)
	check("the mission opens the city", city.name == "City" and city.get_node("%Terrain").get_used_cells().size() > 3000)
	# The cliffs of the Valley of the Kings come from another image file.
	city = await open_mission(38)
	check("mission with images from Expansion", city.name == "City" and city.get_node("%Terrain").get_used_cells().size() == 25658)

	# Time, pause and saving.
	var settings := root.get_node("SettingsManager")
	city = await open_map("Bridges")
	ui = city.get_node("%Interface")
	city.get_node("%Camera").notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
	settings.GameSpeed = 100
	for i in 20:
		if ui.get_node("%Date").text != "Jan": break
		await create_timer(0.25).timeout
	check("time passes: %s" % ui.get_node("%Date").text, ui.get_node("%Date").text == "Feb")
	key(KEY_P, true)
	key(KEY_P, false)
	await settle()
	var date: String = ui.get_node("%Date").text
	await create_timer(2.5).timeout
	check("P stops time, with a notice", ui.get_node("%Paused").visible and ui.get_node("%Date").text == date)
	ui.get_node("%File").index_pressed.emit(3)
	await settle()
	var saving := ui.get_node("%Dialogs").get_child(0)
	saving.get_node("%FileName").text = "written"
	saving.get_node("%Proceed").pressed.emit()
	await settle()
	check("saves from the menu", FileAccess.file_exists("user://Save/Kiya/written.sav") and not ui.HasDialog)
	ui.get_node("%Options").index_pressed.emit(2)
	await settle()
	var speed := ui.get_node("%Dialogs").get_child(0)
	speed.get_node("%Game/Down").pressed.emit()
	check("speed in steps of 10", speed.get_node("%Game/Value").text == "90%")
	speed.get_node("%Cancel").pressed.emit()
	await settle()
	check("canceling restores the speed", settings.GameSpeed == 100)
	settings.GameSpeed = 10
	var options: PopupMenu = ui.get_node("%Options")
	check("the game settings are in the options", options.get_item_text(options.item_count - 1) == "Game settings")
	for ending in ["%Cancel", "%Ok"]:
		options.index_pressed.emit(options.item_count - 1)
		await settle()
		var choices := ui.get_node("%Dialogs").get_child(0)
		check("walkers wander unless told otherwise", not choices.get_node("%ForcedWalkers").button_pressed)
		choices.get_node("%ForcedWalkers").button_pressed = true
		choices.get_node(ending).pressed.emit()
		await settle()
		check("%s of the game settings" % ending, settings.ForcedWalkers == (ending == "%Ok") and not ui.HasDialog)
	check("the choice is kept", FileAccess.get_file_as_string("user://settings.json").contains('"ForcedWaterCarriers":true'))
	options.index_pressed.emit(options.item_count - 1)
	await settle()
	var pool := ui.get_node("%Dialogs").get_child(0)
	check("nothing is on that was not chosen", not pool.get_node("%GlobalLabor").button_pressed and pool.get_node("%ForcedWalkers").button_pressed)
	pool.get_node("%Defaults").pressed.emit()
	check("the defaults are those of the original", not pool.get_node("%ForcedWalkers").button_pressed and settings.ForcedWalkers)
	check("there is something to apply", not pool.get_node("%Apply").disabled)
	pool.get_node("%Apply").pressed.emit()
	check("applying keeps the window open", not settings.ForcedWalkers and pool.get_node("%Apply").disabled and ui.HasDialog)
	pool.get_node("%GlobalLabor").button_pressed = true
	pool.get_node("%Ok").pressed.emit()
	await settle()
	check("the labor pool is kept", not settings.ForcedWalkers and settings.GlobalLaborPool
		and FileAccess.get_file_as_string("user://settings.json").contains('"GlobalLaborPool":true'))
	settings.GlobalLaborPool = false

	var crt := root.get_node("CrtScreen")
	check("no old monitor unless asked for", not crt.visible)
	options.index_pressed.emit(0)
	await settle()
	ui.get_node("%Dialogs").get_child(0).get_node("%CrtToggle").button_pressed = true
	check("the old monitor covers the menus too", crt.visible and crt.layer > 1024 and settings.UseCrt)
	ui.get_node("%Dialogs").get_child(0).get_node("%CrtColor").value = 150
	check("its colours are as strong as asked", is_equal_approx(crt.get_node("%Glass").material.get_shader_parameter("saturation"), 1.5))
	ui.get_node("%Dialogs").get_child(0).get_node("%CrtColor").value = 120
	ui.get_node("%Dialogs").get_child(0).get_node("%Back").pressed.emit()
	await settle()
	settings.UseCrt = false
	settings.SaveSettings()
	check("and goes away", not crt.visible)
	var video: CanvasLayer = load("res://Ui/video_screen.tscn").instantiate()
	root.add_child(video)
	await settle()
	var picture: Rect2 = video.get_node("%Picture").get_global_rect()
	var window := root.get_visible_rect()
	check("videos fill the window without being cut", window.grow(1).encloses(picture) and (absf(picture.size.x - window.size.x) < 1 or absf(picture.size.y - window.size.y) < 1))
	check("and they do not look old unless asked for", not crt.visible and not video.get_node("%Sharpen").visible)
	settings.UseCrtInVideos = true
	settings.SaveSettings()
	check("only the videos may look old", crt.visible)
	video.free()
	check("and the game does not", not crt.visible)
	settings.UseCrtInVideos = false
	settings.SharpensVideos = true
	video = load("res://Ui/video_screen.tscn").instantiate()
	root.add_child(video)
	check("videos may be sharper", video.get_node("%Sharpen").visible and video.get_node("%Picture").material != null and video.get_node("%Player").material == null)
	video.free()
	settings.SharpensVideos = false
	settings.DebandsVideos = true
	video = load("res://Ui/video_screen.tscn").instantiate()
	root.add_child(video)
	check("or have smoother colours", video.get_node("%Player").material != null and video.get_node("%Picture").material == null)
	video.free()
	settings.DebandsVideos = false
	settings.SaveSettings()

	# Each mission in mission1.pak is a complete saved game: it works as a .sav file.
	var game := FileAccess.get_file_as_string("user://game_folder.txt").strip_edges()
	var pak := FileAccess.open(game + "/mission1.pak", FileAccess.READ)
	var start := pak.get_32()
	var next := pak.get_32()
	pak.seek(start)
	var bytes := pak.get_buffer(next - start)
	FileAccess.open("user://Save/Kiya/saved.sav", FileAccess.WRITE).store_buffer(bytes)
	FileAccess.open("user://Save/Kiya/truncated.sav", FileAccess.WRITE).store_buffer(bytes.slice(0, 9000))
	for name in ["truncated", "saved", "written"]:
		s = await goto("family_home")
		s.get_node("%LoadSavedGame").pressed.emit()
		var dialog := s.get_node("LoadGameDialog")
		var list = dialog.get_node("%SaveList")
		list.Select(list.Items.find(name))
		dialog.get_node("%Proceed").pressed.emit()
		city = await settle()
		if name == "truncated": check("a broken saved game only warns", city == s)
		if name == "saved": check("a saved mission opens", city.name == "City")
	check("what we saved comes back the same", city.get_node("%Interface/%Date").text == date and city.get_node("%Interface/%Funds").text.ends_with(" 7500"))
	check("a saved game opens the city", city.name == "City" and city.get_node("%Terrain").get_used_cells().size() > 3000)
	quit(1 if failures else 0)
