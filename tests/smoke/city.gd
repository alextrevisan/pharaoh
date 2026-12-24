extends SceneTree
# The city map: terrain, water animation, camera and the way back to the menus.

var failures := 0

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func settle() -> Node:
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

func view(city: Node) -> Rect2:
	var size := root.get_visible_rect().size
	return Rect2(city.get_node("%Camera").position - size / 2, size)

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
	var terrain: TileMapLayer = city.get_node("%Terrain")
	var camera: Camera2D = city.get_node("%Camera")
	check("the map cells are drawn", terrain.get_used_cells().size() > 9000)
	check("opens where the original opens, as far as the map edge allows", terrain.local_to_map(Vector2(camera.position.x, terrain.to_global(terrain.map_to_local(Vector2i(28, 56))).y)) == Vector2i(28, 56))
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
		check("the camera stays inside the map at %s" % corner, terrain.Bounds.encloses(view(city)))
	var drag := InputEventMouseMotion.new()
	drag.button_mask = MOUSE_BUTTON_MASK_RIGHT
	drag.relative = Vector2(50, 20)
	before = camera.position
	root.push_input(drag, true)
	check("dragging pulls the map", camera.position == before - Vector2(50, 20))

	var music: AudioStreamPlayer = root.get_node("SoundManager/Music")
	key(KEY_ESCAPE, true)
	key(KEY_ESCAPE, false)
	s = await settle()
	check("Esc returns to the menus, with the music", s.name == "FamilyHome" and music.playing)

	city = await open_mission(0)
	check("the mission opens the city", city.name == "City" and city.get_node("%Terrain").get_used_cells().size() > 3000)
	# The cliffs of the Valley of the Kings come from another image file.
	city = await open_mission(38)
	check("mission with images from Expansion", city.name == "City" and city.get_node("%Terrain").get_used_cells().size() == 25658)
	quit(1 if failures else 0)
