extends SceneTree
# The choices in the menus of the city: what they say, that they are kept, and what they change.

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

func warnings() -> Array: return ui.get_node("%Warnings").get_children().map(func(w): return w.Text)
func dialog() -> Node: return ui.get_node("%Dialogs").get_child(0)

func pick(menu: String, item: int) -> void:
	ui.get_node(menu).index_pressed.emit(item)
	await settle()

func says(menu: String, item: int, text: String) -> bool: return ui.get_node(menu).get_item_text(item) == text

# Whether resting the mouse over a button shows a tooltip.
func has_tip() -> bool:
	var button: Control = ui.get_node("%Categories/Roads")
	move(Vector2(200, 300))
	await create_timer(0.1).timeout
	move(button.get_global_rect().get_center())
	await create_timer(0.8).timeout
	return root.find_children("*", "PopupPanel", true, false).any(func(tip): return tip.visible and tip.theme_type_variation == "TooltipPanel")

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
	ui = city.get_node("%Interface")
	city.get_node("%Camera").notification(Node.NOTIFICATION_WM_MOUSE_EXIT)
	var settings := root.get_node("SettingsManager")
	settings.GameSpeed = 100

	for choice in [["%Options", 4, "Cities - Egyptian", "Cities - Classical", "UsesClassicalNames"], ["%Options", 6, "Autosave - ON", "Autosave - OFF", "Autosaves"],
		["%Options", 7, "Pyramid Speedup - OFF", "Pyramid Speedup - ON", "GodsMayBuild"], ["%Help", 2, "Warnings - ON", "Warnings - OFF", "ShowsWarnings"]]:
		var before: bool = settings.get(choice[4])
		var was_usual := says(choice[0], choice[1], choice[2])
		await pick(choice[0], choice[1])
		check("%s changes" % choice[2], was_usual and says(choice[0], choice[1], choice[3]) and settings.get(choice[4]) != before)
		check("and is kept", FileAccess.get_file_as_string("user://settings.json").contains('"%s":%s' % [choice[4], str(not before).to_lower()]))
		await pick(choice[0], choice[1])
		check("and changes back", says(choice[0], choice[1], choice[2]) and settings.get(choice[4]) == before)

	check("full help tells what a button does", says("%Help", 1, "Mouse help - FULL") and await has_tip())
	await pick("%Help", 1)
	check("no help", says("%Help", 1, "Mouse help - OFF") and not await has_tip())
	await pick("%Help", 1)
	check("some help is not for the buttons", says("%Help", 1, "Mouse help - SOME") and not await has_tip())
	await pick("%Help", 1)
	check("full help again", says("%Help", 1, "Mouse help - FULL") and await has_tip())

	for ending in ["%Cancel", "%Ok"]:
		await pick("%Options", 3)
		var kinds := dialog().get_node("%Kinds")
		check("no message is only at the top unless asked for", kinds.get_child_count() == 12 and not kinds.get_children().any(func(kind): return kind.button_pressed))
		kinds.get_node("Population").button_pressed = true
		kinds.get_node("Employees").button_pressed = true
		dialog().get_node(ending).pressed.emit()
		await settle()
		check("%s of the kinds of messages" % ending, settings.OnlyAtTop == ((1 << 2 | 1 << 12) if ending == "%Ok" else 0) and not ui.HasDialog)
	ui.Announce(101)
	await settle()
	check("a chosen message shows at the top", not ui.HasDialog and warnings() == ["Population milestone reached"])
	ui.Announce(326)
	await settle()
	check("the others open", ui.HasDialog and warnings().size() == 1)
	dialog().queue_free()
	await settle()

	for i in 100:
		if FileAccess.file_exists("user://Save/Kiya/autosave.sav"): break
		await create_timer(0.25).timeout
	check("the city is saved in %s" % ui.get_node("%Date").text, FileAccess.file_exists("user://Save/Kiya/autosave.sav") and ui.get_node("%Date").text == "Jul")

	await pick("%File", 4)
	var list := dialog()
	check("the list to delete games", list.get_node("%Title").text == "Delete a file" and not list.get_node("%Delete").visible and list.get_node("%Proceed").disabled)
	list.get_node("%SaveList").Select(list.get_node("%SaveList").Items.find("autosave"))
	list.get_node("%Proceed").pressed.emit()
	await settle()
	check("asks first", FileAccess.file_exists("user://Save/Kiya/autosave.sav"))
	list.find_child("Yes", true, false).pressed.emit()
	await settle()
	check("and deletes", not FileAccess.file_exists("user://Save/Kiya/autosave.sav"))
	quit(1 if failures else 0)
