extends SceneTree
# Walks through the family screens using the interface. Run it with run.sh, which uses a temporary save folder.

var failures := 0

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func goto(scene: String) -> Node:
	change_scene_to_file("res://Ui/%s.tscn" % scene)
	return await settle()

func settle() -> Node:
	for i in 4: await process_frame
	if root.has_node("LoadingScreen"):
		while root.has_node("LoadingScreen"): await process_frame
		for i in 4: await process_frame
	return current_scene

func press(node: Node, button: String) -> Node:
	node.get_node("%" + button).pressed.emit()
	return await settle()

func create(name: String) -> Node:
	var s := await goto("enter_family_name")
	s.get_node("%FamilyNameInput").text = name
	return await press(s, "ContinueButton")

func _initialize() -> void: run.call_deferred()

func run() -> void:
	var s := await goto("family_registry")
	check("without a family, Proceed and Delete are disabled", s.get_node("%Proceed").disabled and s.get_node("%DeleteFamily").disabled)
	s = await press(s, "Proceed")
	check("Proceed without a selection stays on the screen", s.name == "FamilyRegistry")

	for bad in ["../outside", "a/b", "   ", "."]:
		s = await create(bad)
		check("name refused: '%s'" % bad, s.name == "EnterFamilyName")
	check("nothing created outside Save", not DirAccess.dir_exists_absolute("user://outside"))

	s = await create("Kiya")
	check("a valid name opens the family", s.name == "FamilyHome" and s.get_node("%Title").text == "Kiya family")
	s = await create("Kiya")
	check("a repeated name is reported", s.name == "EnterFamilyName" and s.get_node("%Title").text.begins_with("This name"))

	s = await goto("family_registry")
	var list = s.get_node("%FamilyList")
	list.Select(0)
	check("selecting enables the buttons", not s.get_node("%Proceed").disabled and not s.get_node("%DeleteFamily").disabled)
	await press(s, "DeleteFamily")
	await press(s.get_node("ConfirmDialog"), "No")
	check("No keeps the family", list.Items.size() == 1)
	await press(s, "DeleteFamily")
	await press(s.get_node("ConfirmDialog"), "Yes")
	check("Yes deletes the family", list.Items.size() == 0 and s.get_node("%Proceed").disabled)

	s = await goto("main_menu")
	for b in s.get_node("Screen").get_children():
		check("%s has an action or is disabled" % b.name, b.disabled or b.pressed.get_connections().size() > 0)
	quit(1 if failures else 0)
