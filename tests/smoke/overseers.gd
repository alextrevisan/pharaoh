extends SceneTree
# The reports of the overseers, in the fifth mission, which asks for ratings, and in the first one, which does not.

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

func _initialize() -> void: run.call_deferred()

## Opens the mission through the saved game that it is, with only the interface free to use.
func open(mission: int) -> Control:
	var pak := FileAccess.open(OS.get_environment("PHARAOH_DIR") + "/mission1.pak", FileAccess.READ)
	pak.seek(mission * 4)
	pak.seek(pak.get_32())
	var save := FileAccess.open("user://Save/Kiya/mission.sav", FileAccess.WRITE)
	save.store_buffer(pak.get_buffer(1 << 20))
	save.close()
	change_scene_to_file("res://Ui/family_home.tscn")
	var s := await settle()
	s.get_node("%LoadSavedGame").pressed.emit()
	var dialog := s.get_node("LoadGameDialog")
	dialog.get_node("%SaveList").Select(0)
	dialog.get_node("%Proceed").pressed.emit()
	s = await settle()
	return s.get_node("%Interface")

func run() -> void:
	change_scene_to_file("res://Ui/enter_family_name.tscn")
	var s := await settle()
	s.get_node("%FamilyNameInput").text = "Kiya"
	s.get_node("%ContinueButton").pressed.emit()
	await settle()

	var ui := await open(4)
	ui.get_node("%OverseersButton").pressed.emit()
	await settle()
	var window: Control = ui.get_node("%Dialogs").get_child(0)
	var find := func(name: String): return window.find_child(name, true, false)
	check("the treasury opens first", find.call("LastBalance").text == "9000" and find.call("ThisBalance").text == "9000")
	check("time stops", ui.HasDialog)
	check("starts with the usual tax rate", find.call("Expected").text.begins_with("9%"))
	find.call("Raise").pressed.emit()
	check("the rate goes up", find.call("Expected").text.begins_with("10%"))
	for i in 12: find.call("Lower").pressed.emit()
	check("but not below zero", find.call("Expected").text.begins_with("0%"))
	check("overseers with no report have no tab", window.get_node("%Tabs/Chief").disabled)

	window.get_node("%Tabs/Workers").pressed.emit()
	await settle()
	var workers: Control = window.get_node("%Report").get_child(-1)
	check("every sector has a row", workers.get_node("%Sectors").get_child_count() == 9)
	check("the kingdom pays 30", workers.get_node("%Wages").text.begins_with("30"))
	workers.get_node("%Raise").pressed.emit()
	check("the wages go up", workers.get_node("%Wages").text.begins_with("31") and workers.get_node("%Wages").text.contains("30"))
	workers.get_node("%Sectors").get_child(3).pressed.emit()
	var levels: Node = workers.get_node("PriorityDialog/%Levels")
	check("only the first place is free", not levels.get_child(0).disabled and levels.get_child(1).disabled)
	levels.get_child(0).pressed.emit()
	await settle()
	check("the sector has a priority", workers.get_node("%Sectors").get_child(3).get_node("Priority").text == "1" and not workers.has_node("PriorityDialog"))

	window.get_node("%Tabs/Military").pressed.emit()
	await settle()
	var military: Control = window.get_node("%Report").get_child(-1)
	check("a city with no forts has no companies", military.get_node("%None").visible and military.get_node("%Companies").get_child_count() == 0)
	check("nobody needs its troops", military.get_node("%Service").text.begins_with("We have no requests") and not military.get_node("%Dispatch").visible)
	check("no army is on the way", military.get_node("%Threat").text.begins_with("We have no reports"))

	window.get_node("%Tabs/Political").pressed.emit()
	await settle()
	var political: Control = window.get_node("%Report").get_child(-1)
	check("the political overseer tells the standing", political.get_node("%Rating").text == "Kingdom Rating 50" and political.get_node("%Opinion").text != "")
	check("nobody asks for anything yet", political.get_node("%None").visible and political.get_node("%Requests").get_child_count() == 0)
	check("no salary without a mansion", political.get_node("%NoMansion").visible and not political.get_node("%Salary").visible)
	check("the family has its rank", political.get_node("%Rank").text == "Village Noble")
	political.get_node("%Gift").pressed.emit()
	await settle()
	var gifts: Control = political.get_child(-1)
	check("a poor family sends no gifts", gifts.get_node("%TooPoor").visible and not gifts.get_node("%Send").visible)
	gifts.get_node("%Cancel").pressed.emit()
	await settle()
	political.get_node("%Donate").pressed.emit()
	await settle()
	var donation: Control = political.get_child(-1)
	donation.get_node("%Amounts").get_child(4).pressed.emit()
	check("nobody gives more than the savings", donation.get_node("%Amount").text == "0")
	donation.get_node("%Give").pressed.emit()
	await settle()
	check("the donation closes the dialog", political.get_child(-1) != donation)

	window.get_node("%Tabs/Health").pressed.emit()
	await settle()
	var health: Control = window.get_node("%Report").get_child(-1)
	check("a village has no problems with health yet", health.get_node("%Health").text.begins_with("Your small settlement"))
	check("nobody takes care of it", health.get_node("%Rows").get_child(0).get_node("Working").text == "0" and health.get_node("%Rows").get_child(0).get_node("Coverage").text == "None")
	check("the hall is seen under a short report", window.get_node("Screen/Panel").size.y == 352)
	window.get_node("%Tabs/Learning").pressed.emit()
	await settle()
	check("the schools and the library", window.get_node("%Report").get_child(-1).get_node("%Rows").get_child(1).get_node("Name").text == "Library")
	window.get_node("%Tabs/Diversions").pressed.emit()
	await settle()
	check("five kinds of diversions", window.get_node("%Report").get_child(-1).get_node("%Rows").get_child(4).get_node("Name").text == "Zoos")

	window.get_node("%Tabs/Temples").pressed.emit()
	await settle()
	var temples: Control = window.get_node("%Report").get_child(-1)
	check("every god has a row", temples.get_node("%Gods").get_child_count() == 5 and temples.get_node("%Advice").text != "")
	check("the first god is named", temples.get_node("%Gods").get_child(0).get_node("%Name").text == "Osiris")
	temples.get_node("%Gods").get_child(0).pressed.emit()
	await settle()
	check("a click on it tells about the god", temples.get_node("GodInfo/%Text").text.begins_with("Osiris"))
	temples.get_node("GodInfo").free()
	temples.get_node("%Hold").pressed.emit()
	await settle()
	check("a festival needs a square", temples.get_child(-1).get_node("%Message").text.contains("Festival Square"))
	temples.get_child(-1).free()

	window.get_node("%Tabs/Monuments").pressed.emit()
	await settle()
	var monuments: Control = window.get_node("%Report").get_child(-1)
	check("the mission asks for a mastaba and for nothing to bury", monuments.get_node("%Monuments").get_child(0).visible and not monuments.get_node("%Monuments").get_child(1).visible and monuments.get_node("%Nothing").text != "")
	check("nobody began it", monuments.get_node("%Monuments").get_child(0).get_node("First").text.begins_with("Work on this mastaba"))

	window.get_node("%Tabs/Ratings").pressed.emit()
	await settle()
	check("the ratings of a new city", find.call("Kingdom").get_node("Value").text == "50" and find.call("Culture").get_node("Value").text == "0")
	check("with the goals", find.call("Culture").get_node("Goal").text.begins_with("15"))
	check("only what was achieved has a capital", find.call("KingdomColumn").get_node("Capital").visible and not find.call("CultureColumn").get_node("Capital").visible)
	var before: String = find.call("Text").text
	find.call("Culture").pressed.emit()
	check("each rating is explained", find.call("Text").text != before)
	window.get_node("%Leave").pressed.emit()
	await settle()
	check("the last tab leaves", not ui.HasDialog)

	ui = await open(10)
	ui.get_node("%Overseers").index_pressed.emit(12)
	await settle()
	monuments = ui.get_node("%Dialogs").get_child(0).get_node("%Report").get_child(-1)
	check("the pyramid wants five provisions", monuments.get_node("%Provisions").get_child_count() == 5)
	check("with how much is missing", monuments.get_node("%Provisions").get_child(0).get_node("Missing").text == "1000 Pottery" and monuments.get_node("%Provisions").get_child(4).get_node("Missing").text == "15 blocks of granite")
	monuments.get_node("%Provisions").get_child(0).pressed.emit()
	await settle()
	check("nothing goes from empty yards", monuments.get_child(-1).get_node("%Message").text.contains("enough goods"))
	ui.get_node("%Dialogs").get_child(0).get_node("%Leave").pressed.emit()
	await settle()

	ui = await open(0)
	ui.get_node("%Overseers").index_pressed.emit(3)
	await settle()
	check("the first mission has no ratings", not ui.HasDialog and ui.get_node("%Warnings").get_child_count() == 1)
	quit(1 if failures else 0)
