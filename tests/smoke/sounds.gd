extends SceneTree
# Music, narration, click and the sound options. Headless, Godot does not emit real sound.

var failures := 0

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func settle() -> Node:
	for i in 4: await process_frame
	if root.has_node("LoadingScreen"):
		while root.has_node("LoadingScreen"): await process_frame
		for i in 4: await process_frame
	await create_timer(0.3).timeout # the sounds are read behind the scenes
	return current_scene

func goto(scene: String) -> Node:
	change_scene_to_file("res://Ui/%s.tscn" % scene)
	return await settle()

func press(node: Node, button: String) -> Node:
	node.get_node(button).pressed.emit()
	return await settle()

# Records what comes out of the Effects bus during the action and returns the highest peak (0 to 32768).
func effects_peak(action: Callable) -> int:
	var bus_index := AudioServer.get_bus_index("Effects")
	var recorder := AudioEffectRecord.new()
	AudioServer.add_bus_effect(bus_index, recorder)
	recorder.set_recording_active(true)
	await action.call()
	await create_timer(0.3).timeout
	recorder.set_recording_active(false)
	var data := recorder.get_recording().data
	AudioServer.remove_bus_effect(bus_index, 0)
	var peak := 0
	for i in range(0, data.size() - 1, 2): peak = maxi(peak, absi(data.decode_s16(i)))
	return peak

func click(button: MouseButton, at := Vector2.ZERO) -> Node:
	var motion := InputEventMouseMotion.new()
	motion.position = at
	root.push_input(motion, true)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button
		event.pressed = pressed
		event.position = at
		root.push_input(event, true)
	return await settle()

func bus(name: String) -> Array:
	var i := AudioServer.get_bus_index(name)
	return [not AudioServer.is_bus_mute(i), roundi(AudioServer.get_bus_volume_linear(i) * 100)]

func _initialize() -> void: run.call_deferred()

func run() -> void:
	await process_frame
	var music: AudioStreamPlayer = root.get_node("SoundManager/Music")
	var speech: AudioStreamPlayer = root.get_node("SoundManager/Speech")
	check("factory volumes", bus("Music") == [true, 80] and bus("Speech") == [true, 100]
		and bus("Effects") == [true, 100] and bus("City") == [true, 100])

	await goto("spash_screen")
	for i in 100:
		if music.playing: break
		await create_timer(0.05).timeout # the sounds are read behind the scenes
	check("the music starts at the opening, looping", music.playing and music.stream.loop and music.stream.get_length() > 60)
	var stream := music.stream
	var s := await click(MOUSE_BUTTON_LEFT)
	check("the theme keeps the size of the gem in every scroll bar", ["VScrollBar", "HScrollBar"].all(func(bar):
		return s.get_theme_stylebox("grabber", bar).get("Gem") is Texture2D))
	check("the theme gives sound to every kind of button", [s.get_node("%Play"), TextureButton.new(), CheckBox.new()].all(func(b):
		if not b.is_inside_tree(): s.add_child(b)
		var click = b.get_theme_sound("pressed_sound")
		return click is AudioStreamWAV and click.get_length() > 0))
	check("the music goes on unchanged in the menu", s.name == "MainMenu" and music.playing and music.stream == stream)

	check("without a click, no effect", await effects_peak(settle) == 0)
	var at: Vector2 = s.get_node("%Options").get_global_rect().get_center()
	check("clicking the button makes a sound on the Effects bus", await effects_peak(click.bind(MOUSE_BUTTON_LEFT, at)) > 1000
		and s.has_node("OptionsDialog"))
	var options := s.get_node("OptionsDialog")
	await press(options, "%Game")
	check("the game settings are in the main menu too", options.has_node("GameSettings"))
	await press(options.get_node("GameSettings"), "%Cancel")
	await press(options, "%Sound")
	var sound := options.get_node("SoundOptions")
	await press(sound, "%Music/Toggle")
	for i in 3: await press(sound, "%Speech/Down")
	await press(sound, "%Effects/Up")
	check("changes apply immediately", bus("Music") == [false, 80] and bus("Speech") == [true, 97] and bus("Effects") == [true, 100]
		and sound.get_node("%Music/Toggle").text == "Music is off" and sound.get_node("%Speech/Volume").text == "97%")
	await click(MOUSE_BUTTON_RIGHT)
	check("the right button cancels only the sound options", s.has_node("OptionsDialog") and not options.has_node("SoundOptions")
		and bus("Music") == [true, 80] and bus("Speech") == [true, 100])
	await press(options, "%Sound")
	sound = options.get_node("SoundOptions")
	await press(sound, "%City/Toggle")
	await press(sound, "%Music/Down")
	await press(sound, "%Ok")
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("user://settings.json"))["Sound"]
	check("OK saves", bus("City") == [false, 100] and saved.City.On == false and saved.Music.Volume == 79)

	s = await goto("enter_family_name")
	s.get_node("%FamilyNameInput").text = "Kiya"
	s = await press(s, "%ContinueButton")
	s = await press(s, "%ChooseAMission")
	s = await press(s.get_node("ConfirmDialog"), "%Yes")
	await press(s, "%IndividualMissions")
	var lengths := {}
	for id in [0, 37, 38, 52]:
		s.get_node("%MissionList").Select(id)
		await settle()
		s = await press(s, "%Play")
		if speech.playing: lengths[speech.stream.get_length()] = id
		if id == 0:
			check("the narration starts before the text", speech.playing and not s.get_node("Screen").visible)
			await create_timer(1.3).timeout
			check("the text appears and the music fades", s.get_node("Screen").visible and not music.playing and speech.playing)
		s = await click(MOUSE_BUTTON_RIGHT)
		check("leaving briefing %d silences the narration and brings the music back" % id, s.name == "ExploreHistory" and not speech.playing
			and music.playing and is_equal_approx(music.volume_linear, 1))
		await press(s, "%IndividualMissions")
	check("each mission has its own narration", lengths.size() == 4)

	# In the city: its own music, the background of what is in view and the noises of its places.
	s = await goto("family_home")
	var pak := FileAccess.open(OS.get_environment("PHARAOH_DIR") + "/mission1.pak", FileAccess.READ)
	pak.seek(pak.get_32())
	var save := FileAccess.open("user://Save/Kiya/mission.sav", FileAccess.WRITE)
	save.store_buffer(pak.get_buffer(1 << 20))
	save.close()
	s = await press(s, "%LoadSavedGame")
	s.get_node("LoadGameDialog/%SaveList").Select(0)
	s = await press(s.get_node("LoadGameDialog"), "%Proceed")
	var background: AudioStreamPlayer = s.get_node("%Audio/%Background") if s.has_node("%Audio/%Background") else s.get_node("Audio/Background")
	for i in 100:
		if music.playing and background.playing: break
		await create_timer(0.05).timeout
	check("the city has music, which gives way to the next at its end", music.playing and not music.stream.loop and music.stream != stream)
	check("what is in view has its background, which goes on", background.playing and background.stream.loop)
	await create_timer(1).timeout
	check("the background grows until it is heard", is_equal_approx(background.volume_linear, 1))
	s.get_node("%Interface").Paused = true
	await create_timer(1.5).timeout
	check("the background is silent while the city stands still, but not the music", background.volume_linear < 0.01 and music.playing)
	s.get_node("%Interface").Paused = false
	await create_timer(1.5).timeout
	check("and comes back", is_equal_approx(background.volume_linear, 1))
	quit(1 if failures else 0)
