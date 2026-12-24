extends SceneTree
# From the family to the briefing, the saved games, the standalone maps and the high scores.

const CAMPAIGNS := ["PredynasticPeriod", "ArchaicPeriod", "OldKingdom", "MiddleKingdom", "NewKingdom",
	"ValleyOfTheKings", "AncientConquerors", "RamsesII", "CleopaptrasCapital"]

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

func press(node: Node, button: String) -> Node:
	node.get_node("%" + button).pressed.emit()
	return await settle()

func right_click() -> Node:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_RIGHT
	event.pressed = true
	root.push_input(event)
	return await settle()

func write(path: String, bytes: PackedByteArray) -> void:
	FileAccess.open(path, FileAccess.WRITE).store_buffer(bytes)

func _initialize() -> void: run.call_deferred()

func run() -> void:
	var s := await goto("enter_family_name")
	s.get_node("%FamilyNameInput").text = "Kiya"
	s = await press(s, "ContinueButton")

	s = await press(s, "ChooseAMission")
	await right_click()
	check("the right button closes only the dialog", current_scene.name == "FamilyHome" and not s.has_node("ConfirmDialog"))
	await press(s, "ChooseAMission")
	s = await press(s.get_node("ConfirmDialog"), "Yes")
	check("Play is disabled with nothing selected", s.get_node("%Play").disabled)
	for b in CAMPAIGNS:
		await press(s, b)
		check("%s opens its own campaign, unlocked" % b,
			s.get_node("%MissionTitle").text == s.get_node("%" + b).text and not s.get_node("%Play").disabled)

	s = await goto("family_home")
	s = await press(s, "ResumeFamilyHistory")
	await press(s, "ArchaicPeriod")
	check("future campaign locked with an explanation", s.get_node("%Play").disabled and s.get_node("%MissionDesc").text != "")

	# Winning the last Predynastic mission (2) unlocks the first Archaic one (3).
	var dat := FileAccess.get_file_as_bytes("user://Save/Kiya.dat")
	dat[2 * 64 + 60] = 1
	write("user://Save/Kiya.dat", dat)
	s = await goto("explore_history")
	await press(s, "ArchaicPeriod")
	check("winning the previous one unlocks the next", not s.get_node("%Play").disabled)
	await press(s, "RamsesII")
	check("the others stay locked", s.get_node("%Play").disabled)

	await press(s, "IndividualMissions")
	check("the list has 53 missions", s.get_node("%ContentScrollBar").max_value == 53 - 12)
	await press(s, "PredynasticPeriod")
	s = await press(s, "Play")
	check("Play opens the briefing", s.name == "MissionBriefing" and s.get_node("%Title").text == "Nubt (Naqada)"
		and s.get_node("%Subtitle").text == "A Village is Born" and s.get_node("%Description").text != "")
	await press(s, "Continue")
	check("Continue says the city does not exist", s.has_node("ConfirmDialog"))
	await right_click()
	s = await right_click()
	check("the right button returns to Explore History", s.name == "ExploreHistory")

	for f in ["a.sav", "b.SAV", "._a.sav"]:
		write("user://Save/Kiya/" + f, PackedByteArray([1]))
	s = await goto("family_home")
	await press(s, "LoadSavedGame")
	var dialog := s.get_node("LoadGameDialog")
	var saves: ItemList = dialog.get_node("%SaveList")
	check("lists only the saves", saves.item_count == 2 and saves.get_item_text(0) == "a")
	check("Proceed and Delete require a selection", dialog.get_node("%Proceed").disabled and dialog.get_node("%Delete").disabled)
	saves.select(0)
	saves.item_selected.emit(0)
	await press(dialog, "Proceed")
	check("Proceed reaches the launcher", dialog.has_node("ConfirmDialog"))
	await right_click()
	await press(dialog, "Delete")
	await press(dialog.get_node("ConfirmDialog"), "Yes")
	check("Delete removes only the chosen save", saves.item_count == 1
		and not FileAccess.file_exists("user://Save/Kiya/a.sav") and FileAccess.file_exists("user://Save/Kiya/b.SAV"))
	await right_click()
	check("the right button closes only Load Game", current_scene == s and not s.has_node("LoadGameDialog"))

	s = await press(s, "CustomMissions")
	var maps: ItemList = s.get_node("%MapList")
	check("lists %d maps" % maps.item_count, maps.item_count > 0 and s.get_node("%Play").disabled)
	maps.select(0)
	maps.item_selected.emit(0)
	check("selecting shows the map", s.get_node("%MapTitle").text == maps.get_item_text(0) and not s.get_node("%Play").disabled)
	await press(s, "Play")
	check("Play on a map reaches the launcher", s.has_node("ConfirmDialog"))

	s = await goto("greatest_families")
	check("without high scores, says so", s.get_node("%Empty").visible and s.get_node("%Scores").get_child_count() == 0)
	var score := PackedByteArray()
	score.resize(76)
	score.encode_s32(0, 1234)
	score[8] = 75  # family "K"
	score.encode_s32(64, 2)
	write("user://Save/highscore.jas", score)
	s = await goto("greatest_families")
	var cells := s.get_node("%Scores").get_children().map(func(c): return c.text)
	check("shows the high score", cells.slice(4) == ["Nubt (Naqada)", "K", "Normal", "1234"])
	quit(1 if failures else 0)
