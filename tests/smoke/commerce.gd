extends SceneTree
# The overseer of commerce and the map of the kingdom, in the fifth mission, the first with other cities to trade with.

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

func press(at: Vector2, button: MouseButton) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = at
	motion.global_position = at
	root.push_input(motion, true)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button
		event.pressed = pressed
		event.position = at
		event.global_position = at
		root.push_input(event, true)

## Tries the chosen building over the city until one is paid. Returns where on the screen.
func place(ui: Control) -> Vector2:
	var before: String = ui.get_node("%Funds").text
	for y in range(120, 700, 60):
		for x in range(60, 780, 60):
			press(Vector2(x, y), MOUSE_BUTTON_LEFT)
			if ui.get_node("%Funds").text != before: return Vector2(x, y)
	return Vector2.ZERO

# The list of cities beside the map, which only an option shows.
func kingdom() -> void:
	var settings := root.get_node("SettingsManager")
	settings.ListsPartners = true
	settings.AnimatesRoutes = true
	var ui := await open(4)
	var dialogs: Node = ui.get_node("%Dialogs")
	ui.OpenKingdom()
	await settle()
	var map: Control = dialogs.get_child(0)
	var list: Control = map.get_node("%List")
	var cards := func(): return list.get_node("%Cities").get_children()
	var names := func(): return cards.call().map(func(card): return card.get_node("%Name").text)
	var all: Array = names.call()
	var sorted := all.duplicate()
	sorted.sort()
	check("the cities to trade with are listed by name", list.visible and all.size() > 1 and all == sorted)
	check("with the funds", list.get_node("%Funds").text.length() > 3)
	list.get_node("%Reversed").button_pressed = true
	sorted.reverse()
	check("or the other way", names.call() == sorted)
	list.get_node("%Reversed").button_pressed = false

	var choose := func(name: String, item: int) -> void:
		list.get_node("%" + name).select(item)
		list.get_node("%" + name).item_selected.emit(item)
	choose.call("State", 1)
	check("no route is open yet", cards.call().is_empty() and list.get_node("%Nobody").visible)
	choose.call("State", 0)
	choose.call("Good", 1)
	choose.call("Side", 1)
	check("only those that sell something", cards.call().all(func(card): return card.get_node("%Sells").get_child_count() > 0) and cards.call().size() <= all.size())
	choose.call("Good", 0)
	choose.call("Side", 0)
	check("and all again", names.call() == all)

	var nekhen := func(): return cards.call()[all.find("Nekhen")]
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	nekhen.call().gui_input.emit(click)
	check("a click chooses a city", map.get_node("%Name").text == "Nekhen" and nekhen.call().get_node("%Name").theme_type_variation == "YellowLabel")
	check("nothing goes along a closed route", map.get_node("%Routes").get_child_count() == 0)
	nekhen.call().get_node("%Open").pressed.emit()
	await settle()
	map.get_child(-1).get_node("%Yes").pressed.emit()
	await settle()
	map.get_child(-1).get_node("%Yes").pressed.emit()
	await settle()
	check("its route opens from the list", not nekhen.call().get_node("%Open").visible and nekhen.call().get_node("%Profit").visible)
	check("and something goes along it", map.get_node("%Routes").get_child_count() == 1)
	var ours: Control
	for mark in map.get_node("%Marks").get_children():
		if mark is TextureButton and mark.get_child(0).text == "Men-nefer": ours = mark
	var way: Curve2D = map.get_node("%Routes").get_child(0).curve
	check("towards our city", way.get_point_position(way.point_count - 1).distance_to(ours.position) < way.get_point_position(0).distance_to(ours.position))

	nekhen.call().get_node("%Sells").get_child(0).gui_input.emit(click)
	await settle()
	check("a click on a product tells what to do with it", map.get_child(-1).name == "TradeDialog")
	press(Vector2(200, 200), MOUSE_BUTTON_RIGHT)
	await settle()
	check("which the right button closes, and not the map", dialogs.get_child_count() == 1 and map.get_child(-1).name != "TradeDialog")
	list.get_node("%Prices").button_pressed = true
	check("the prices take the place of the list", list.get_node("%PriceList").visible and not list.get_node("%List").visible)
	map.get_node("%Fold").button_pressed = false
	check("the list may be hidden", not list.visible)
	map.get_node("%Fold").button_pressed = true

	var view: ScrollContainer = map.get_node("%View")
	view.scroll_vertical = 100
	var before := view.scroll_vertical
	settings.StaysAtEdge = true # the mouse of a test is in a corner
	drag(Vector2(200, 200), Vector2(200, 160))
	await settle()
	check("the right button drags the map", view.scroll_vertical == before + 40 and dialogs.get_child_count() == 1)
	drag(Vector2(200, 200), Vector2(200, 200))
	await settle()
	check("and closes it if it stays", dialogs.get_child_count() == 0)
	settings.ListsPartners = false
	settings.AnimatesRoutes = false
	settings.StaysAtEdge = false

func drag(from: Vector2, to: Vector2) -> void:
	for pressed in [true, false]:
		var button := InputEventMouseButton.new()
		button.button_index = MOUSE_BUTTON_RIGHT
		button.pressed = pressed
		button.position = from if pressed else to
		root.push_input(button, true)
		if not pressed or from == to: continue
		var motion := InputEventMouseMotion.new()
		motion.button_mask = MOUSE_BUTTON_MASK_RIGHT
		motion.position = to
		root.push_input(motion, true)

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

	ui.get_node("%Categories/Storage").pressed.emit()
	for item in ui.get_node("%BuildMenu").get_children():
		if item.get_node("Name").text == "Storage Yard": item.pressed.emit()
	var yard := await place(ui)
	check("a storage yard is built", yard != Vector2.ZERO)
	ui.Select(-1)
	ui.Paused = true
	for news in dialogs.get_children(): news.free() # the city may have something to tell
	press(yard, MOUSE_BUTTON_RIGHT)
	await settle()
	var panel: Control = dialogs.get_child(0)
	check("it takes special orders", panel.get_node("%Orders").visible)
	panel.get_node("%Orders").pressed.emit()
	await settle()
	var orders: Control = dialogs.get_child(1)
	var row: Control = orders.get_node("%List/Row12")
	var text := func(): return row.get_node("Order/Text").text
	var middle: Rect2 = orders.get_node("Panel").get_global_rect()
	check("they are in the middle and fit", absf(middle.get_center().y - orders.size.y / 2) < 2 and middle.end.y <= orders.size.y)
	check("they replace the panel, with all accepted", not panel.visible and text.call() == "Accept all")
	row.get_node("Lower").pressed.emit()
	check("the arrows change how much", text.call() == "Fill up to 3/4 of Yard")
	row.get_node("Order").pressed.emit()
	check("a click goes to get it", text.call() == "Get up to 3/4 of Yard")
	row.get_node("Order").pressed.emit()
	check("and then to get rid of it", text.call() == "Empty" and not row.get_node("Lower").visible)
	orders.get_node("%RefuseAll").pressed.emit()
	check("or nothing is accepted", text.call() == "Don't Accept")
	orders.get_node("%Close").pressed.emit()
	await settle()
	middle = panel.get_node("%Panel").get_global_rect()
	check("the panel is in the middle too", absf(middle.get_center().y - panel.size.y / 2) < 2 and middle.end.y <= panel.size.y)
	check("the panel comes back", dialogs.get_child_count() == 1 and panel.visible)
	check("and offers the overseers who know more", panel.get_node("%Overseers").get_child_count() >= 2)
	panel.get_node("%Overseers").get_child(1).pressed.emit()
	await settle()
	check("one of them takes its place", dialogs.get_child_count() == 1 and dialogs.get_child(0).name == "Overseers")
	dialogs.get_child(0).free()

	await kingdom()
	ui = await open(0)
	ui.get_node("%WorldMap").pressed.emit()
	await settle()
	check("the first mission has no map", not ui.HasDialog and ui.get_node("%Warnings").get_child_count() == 1)
	quit(1 if failures else 0)
