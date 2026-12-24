extends SceneTree
# The overseer of commerce and the map of the kingdom, in the fifth mission, the first with other cities to trade with.

var failures := 0

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func settle() -> Node:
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
	var dialogs: Node = ui.get_node("%Dialogs")
	ui.get_node("%WorldMap").pressed.emit()
	await settle()
	var map: Control = dialogs.get_child(0)
	var cities := {}
	for mark in map.get_node("%Marks").get_children():
		if mark is TextureButton: cities[mark.get_child(0).text] = mark
	check("the map shows the cities", cities.size() == 5 and cities.has("Nekhen"))
	check("and stops time", ui.HasDialog)
	check("asks for a city", map.get_node("%About").text != "" and not map.get_node("%Offer").visible)
	cities["Men-nefer"].pressed.emit()
	check("ours has nothing to open", not map.get_node("%Offer").visible and map.get_node("%Name").text == "Men-nefer")
	cities["Nekhen"].pressed.emit()
	await settle()
	check("a partner shows its price", map.get_node("%Offer").visible and map.get_node("%Cost").text.begins_with("550"))
	check("and what it sells and buys", map.get_node("%SellsOffered").get_child_count() == 3 and map.get_node("%BuysOffered").get_child_count() == 1)

	map.get_node("%Open").pressed.emit()
	await settle()
	map.get_child(-1).get_node("%No").pressed.emit()
	await settle()
	check("the route may be refused", map.get_node("%Offer").visible)
	map.get_node("%Open").pressed.emit()
	await settle()
	map.get_child(-1).get_node("%Yes").pressed.emit()
	await settle()
	check("or opened", map.get_node("%Trades").visible and map.get_node("%SellsDone").get_child_count() == 3)
	check("a notice tells it", map.get_child(-1).has_node("%Yes"))
	map.get_child(-1).get_node("%Yes").pressed.emit()
	await settle()

	map.get_node("%Overseer").pressed.emit()
	await settle()
	check("the map leads to the overseer", dialogs.get_child_count() == 1)
	var window: Control = dialogs.get_child(0)
	var find := func(name: String): return window.find_child(name, true, false)
	var pottery := func(): return find.call("Goods").get_node("Good13")
	check("lists the goods of the city", pottery.call().get_node("Name").text == "Pottery")
	check("no longer needs a route for this one", pottery.call().get_node("Order").text == "Available for import")
	check("but does for others", find.call("Goods").get_node("Good12").get_node("Order").text.begins_with("Open trade route"))

	find.call("Prices").button_pressed = true
	await settle()
	check("shows the prices", int(pottery.call().get_node("Buyer").text) > int(pottery.call().get_node("Seller").text))
	find.call("Prices").button_pressed = false
	await settle()

	pottery.call().pressed.emit()
	await settle()
	var trade: Control = find.call("TradeDialog")
	var button: Button = trade.get_node("%Import")
	check("nobody buys it", not trade.get_node("%Export").visible and trade.get_node("%NoExport").visible)
	button.pressed.emit()
	check("first the overseer decides", not button.get_node("Raise").visible)
	button.pressed.emit()
	var level: String = button.get_node("Text").text
	button.get_node("Raise").pressed.emit()
	check("then the player", button.get_node("Raise").visible and button.get_node("Text").text != level)
	trade.get_node("%Stockpile").pressed.emit()
	trade.get_node("%Close").pressed.emit()
	await settle()
	check("the list follows", pottery.call().get_node("Order").text.begins_with("Importing to maintain") and pottery.call().get_node("Stockpiled").text != "")
	find.call("Map").pressed.emit()
	await settle()
	check("the overseer leads to the map", dialogs.get_child_count() == 1 and dialogs.get_child(0).has_node("%Marks"))
	dialogs.get_child(0).get_node("%Close").pressed.emit()
	await settle()
	check("which closes", not ui.HasDialog)

	ui = await open(0)
	ui.get_node("%WorldMap").pressed.emit()
	await settle()
	check("the first mission has no map", not ui.HasDialog and ui.get_node("%Warnings").get_child_count() == 1)
	quit(1 if failures else 0)
