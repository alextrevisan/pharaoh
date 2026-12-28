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
	if root.has_node("LoadingScreen"):
		while root.has_node("LoadingScreen"): await process_frame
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

func texts(node: Node, names: Array) -> Array:
	return names.map(func(n): return node.get_node("%" + n).text)

func goals(briefing: Node) -> Array:
	return briefing.get_node("%Goals").get_children().filter(func(b): return b.visible).map(func(b): return b.get_node("Text").text.replace("  ", " ").strip_edges())

func _initialize() -> void: run.call_deferred()

## The campaigns of the screen that the family has not come to.
func yellow(screen: Node) -> Array:
	return CAMPAIGNS.filter(func(b): return screen.get_node("%" + b).has_theme_font_override("font"))

func run() -> void:
	var s := await goto("enter_family_name")
	s.get_node("%FamilyNameInput").text = "Kiya"
	s = await press(s, "ContinueButton")

	s = await press(s, "ChooseAMission")
	await right_click()
	check("the right button closes only the dialog", current_scene.name == "FamilyHome" and not s.has_node("ConfirmDialog"))
	await press(s, "ChooseAMission")
	s = await press(s.get_node("ConfirmDialog"), "Yes")
	check("opens on the first campaign", s.get_node("%CampaignTitle").text == "Predynastic Period" and not s.get_node("%Play").disabled)
	for b in CAMPAIGNS:
		await press(s, b)
		check("%s opens its own campaign, unlocked" % b,
			s.get_node("%CampaignTitle").text == s.get_node("%" + b).text and not s.get_node("%Play").disabled)

	s = await goto("family_home")
	s = await press(s, "ResumeFamilyHistory")
	check("only the campaigns to come are yellow", yellow(s) == CAMPAIGNS.slice(1))
	check("the history is that of the family", s.get_node("%Title").text == "Kiya family" and not s.get_node("%IndividualMissions").visible)
	await press(s, "ArchaicPeriod")
	check("a future campaign cannot begin", not s.get_node("%Play").visible)
	check("a future campaign is locked with an explanation", s.get_node("%Play").disabled and s.get_node("%CampaignText").text != "")

	# Winning the last Predynastic mission (2) unlocks the first Archaic one (3).
	var dat := FileAccess.get_file_as_bytes("user://Save/Kiya.dat")
	dat[2 * 64 + 60] = 1
	write("user://Save/Kiya.dat", dat)
	s = await goto("explore_history")
	await press(s, "ArchaicPeriod")
	check("winning the previous one unlocks the next", s.get_node("%Play").visible and yellow(s) == CAMPAIGNS.slice(2))
	await press(s, "RamsesII")
	check("the others stay locked", s.get_node("%Play").disabled)

	# With the first two of the Archaic period won, the history goes on from the third.
	for won in [3, 4]: dat[won * 64 + 60] = 1
	write("user://Save/Kiya.dat", dat)
	s = await goto("family_home")
	s = await press(s, "ResumeFamilyHistory")
	check("the history says which mission is next", s.get_node("%CampaignTitle").text == "Archaic Period" and s.get_node("%CampaignText").text.begins_with("Timna"))
	s = await press(s, "Play")
	check("and goes on to it", s.name == "MissionBriefing" and s.get_node("%Title").text == "Timna")

	# The Old Kingdom starts on the map, with two cities to pick.
	dat[6 * 64 + 60] = 1
	write("user://Save/Kiya.dat", dat)
	s = await goto("family_home")
	s = await press(s, "ResumeFamilyHistory")
	check("resumes at the last campaign reached", s.get_node("%CampaignTitle").text == "Old Kingdom" and not s.get_node("%Play").disabled)
	s = await press(s, "Play")
	var cities := s.get_node("%Cities").get_children()
	check("the campaign asks where to go", s.name == "ChooseCity" and s.get_node("%Title").text == "The Birth of the Old Kingdom"
		and cities[1].position == Vector2(457, 287) and not s.get_node("%Continue").visible)
	cities[1].button_pressed = true
	cities[1].pressed.emit()
	check("the city tells what awaits there", s.get_node("%Description").text == "Abu (Elephantine): Procure new wealth")
	s = await press(s, "Continue")
	check("the city picked is the next mission", s.name == "MissionBriefing" and s.get_node("%Title").text.contains("Abu"))
	s = await goto("explore_history")

	await press(s, "IndividualMissions")
	var missions = s.get_node("%MissionList")
	check("the list has 53 missions", missions.Items.size() == 53 and missions.Selected == 0)
	missions.Select(52)
	await settle()
	var panel := s.get_node("%Objectives")
	check("the last mission shows its name and year and scrolls the list", panel.get_node("%Title").text == "Actium"
		and panel.get_node("%Year").text == "35 BC" and s.get_node("%MissionListScrollBar").value > 0)
	check("objectives start hidden", not panel.get_node("%Details").visible and s.get_node("%MissionDesc").text != "")
	await press(s, "ShowObjectives")
	missions.Select(21)
	await settle()
	check("the button shows the objectives, also when changing missions", panel.get_node("%Details").visible
		and s.get_node("%ShowObjectives").text == "Show Prior Results" and s.get_node("%MissionDesc").text == "")
	check("objectives of Dunqul Oasis", texts(panel, ["Subtitle", "Year", "Climate", "Land", "Military", "MissionDifficulty", "Culture", "Prosperity", "Kingdom", "People", "Housing", "Years", "Monument1"])
		== ["The Kushite Threat", "2246 BC", "Arid climate", "Very large land", "Some military activity", "Somewhat easy mission",
		"20  Culture", "20  Prosperity", "80  Kingdom", "3500  People", "", "", "Small Obelisk"])
	var difficulty := panel.get_node("%Difficulty")
	check("difficulty starts at Normal", difficulty.get_node("%Level").text == "Difficulty Level Normal")
	for i in 4: await press(difficulty, "Up")
	check("difficulty stops at Very hard", difficulty.get_node("%Level").text == "Difficulty Level Very hard")
	missions.Select(27)
	s = await press(s, "Play")
	check("the briefing has no marks of the file", not "@" in s.get_node("%Description").text)
	check("the briefing keeps the difficulty", s.get_node("%Difficulty").get_node("%Level").text == "Difficulty Level Very hard")
	check("the briefing shows the six goals", goals(s) == ["Population of 7500", "6 Stately Manors", "Culture rating of 60",
		"Prosperity rating of 60", "Monument rating of 33", "Kingdom rating of 85"] and not s.get_node("%Hint").visible)
	s = await right_click()
	await press(s, "PredynasticPeriod")
	s = await press(s, "Play")
	check("Play opens the briefing", s.name == "MissionBriefing" and s.get_node("%Title").text == "Nubt"
		and s.get_node("%Subtitle").text == "A Village is Born" and s.get_node("%Description").text != "")
	check("the Nubt briefing shows the goal and the hint", goals(s) == ["6 Meager Shanties"]
		and s.get_node("%Hint/Text").text == "Create an area of housing, and watch immigrants arrive")
	root.get_node("SettingsManager").GameSpeed = 30
	s = await press(s, "Continue")
	check("Continue opens the city", s.name == "City")
	check("a mission starts at the usual speed", root.get_node("SettingsManager").GameSpeed == 70)
	s = await goto("mission_briefing")
	s = await right_click()
	check("the right button returns to Explore History", s.name == "ExploreHistory")

	for f in ["a.sav", "b.SAV", "._a.sav"]:
		write("user://Save/Kiya/" + f, PackedByteArray([1]))
	s = await goto("family_home")
	await press(s, "LoadSavedGame")
	var dialog := s.get_node("LoadGameDialog")
	var saves = dialog.get_node("%SaveList")
	check("lists only the saves", saves.Items.size() == 2 and saves.Items[0] == "a")
	check("Proceed and Delete require a selection", dialog.get_node("%Proceed").disabled and dialog.get_node("%Delete").disabled)
	saves.Select(0)
	await press(dialog, "Proceed")
	check("Proceed reaches the launcher", dialog.has_node("ConfirmDialog"))
	await right_click()
	await press(dialog, "Delete")
	await press(dialog.get_node("ConfirmDialog"), "Yes")
	check("Delete deletes only the chosen save", saves.Items.size() == 1
		and not FileAccess.file_exists("user://Save/Kiya/a.sav") and FileAccess.file_exists("user://Save/Kiya/b.SAV"))
	await right_click()
	check("the right button closes only Load Game", current_scene == s and not s.has_node("LoadGameDialog"))

	s = await press(s, "CustomMissions")
	var maps = s.get_node("%MapList")
	check("lists %d maps" % maps.Items.size(), maps.Items.size() > 0 and not s.get_node("%Play").disabled)
	maps.Select(1)
	check("selecting shows the map", s.get_node("%Objectives").get_node("%Title").text == maps.Items[1])
	check("the map has a picture", s.get_node("%MapImage").texture != null)
	maps.Select(maps.Items.find("Sandbox"))
	await settle()
	var map := s.get_node("%Objectives")
	check("open play explains that there are no goals", map.get_node("%OpenPlay").text != "" and not map.get_node("%WinConditions").visible)
	s = await press(s, "Play")
	check("Play on the map opens the city", s.name == "City")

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
	check("shows the high score", cells == ["Nubt (Naqada)", "K", "Normal", "1234"])
	quit(1 if failures else 0)
