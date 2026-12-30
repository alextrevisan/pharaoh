extends "messages.gd" # which opens saved games with other numbers in them
# The keys of the city, and who waits for orders: a ship and a company, that are put there.

const COMPANIES = 24
const WATER = Vector2i(62, 48)
const LAND = Vector2i(38, 52)
const AWAY = Vector2i(35, 55)
const POINTER = 102
const HOE = 130
const HOLD = 147 # of a warship
const COLUMN = 152

var terrain: TileMapLayer
var settings: Node

func hover(cell: Vector2i) -> Vector2:
	var at: Vector2 = root.canvas_transform * terrain.map_to_local(terrain.ToView(cell))
	var motion := InputEventMouseMotion.new()
	motion.position = at
	motion.global_position = at
	root.push_input(motion, true)
	city.get_node("%Camera").notification(Node.NOTIFICATION_WM_MOUSE_EXIT) # or the view would move with it at the edge
	return at

func button(cell: Vector2i, pressed: bool, which := MOUSE_BUTTON_LEFT) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = which
	event.pressed = pressed
	event.position = hover(cell)
	event.global_position = event.position
	root.push_input(event, true)

func click(cell: Vector2i, which := MOUSE_BUTTON_LEFT) -> void:
	button(cell, true, which)
	button(cell, false, which)
	await settle()

# Returns whether someone took it.
func key(code: Key, echo := false) -> bool:
	var event := InputEventKey.new()
	event.keycode = code & KEY_CODE_MASK
	event.ctrl_pressed = code & KEY_MASK_CTRL
	event.shift_pressed = code & KEY_MASK_SHIFT
	event.pressed = true
	event.echo = echo
	root.push_input(event, true)
	return root.is_input_handled()

func shown() -> String: return ui.get_node("%Overlays").text
func pointer() -> int: return root.get_node("GameCursor").Shown

func clear() -> void:
	for window in windows(): window.queue_free()
	for old in ui.get_node("%Warnings").get_children(): old.free()
	await settle()

func look_at(cell: Vector2i) -> void:
	terrain = city.get_node("%Terrain")
	city.get_node("%Camera").MoveTo(terrain.CenterOf(Vector2(cell)))
	await settle()

# Two numbers of a record in one of the chunks that were put there, as a quick save has them now. Those are not compressed.
func kept(wanted: int, place: int) -> Vector2i:
	await clear()
	key(KEY_F5)
	for i in 100:
		if "Game saved" in plaques(): break
		await create_timer(0.05).timeout
	await clear()
	var save := FileAccess.get_file_as_bytes("user://Save/Kiya/quicksave.sav")
	var at := 12 + 300 * 20 # as in open
	for chunk in range(7, wanted):
		var entry := 12 + chunk * 20
		at += 4 + save.decode_s32(at) if save.decode_s32(entry) else save.decode_s32(entry + 8) * save.decode_s32(entry + 12)
	return Vector2i(save.decode_s16(at + place), save.decode_s16(at + place + 2))

# As if the player had chosen these keys, by the name of what they do.
func choose_keys(keys: Dictionary) -> void:
	settings.SaveSettings()
	var saved := FileAccess.get_file_as_string("user://settings.json")
	var at := saved.find('"Keys":{')
	saved = saved.substr(0, at) + '"Keys":' + JSON.stringify(keys) + saved.substr(saved.find("}", at) + 1)
	FileAccess.open("user://settings.json", FileAccess.WRITE).store_string(saved)
	settings.LoadSettings()

func run() -> void:
	settings = root.get_node("SettingsManager")
	settings.GameSpeed = 10
	change_scene_to_file("res://Ui/enter_family_name.tscn")
	var s := await settle()
	s.get_node("%FamilyNameInput").text = "Kiya"
	s.get_node("%ContinueButton").pressed.emit()
	await settle()
	var figures := func(_year: int) -> Array:
		return figure(1, 78, WATER, [[4, 2, 7913], [56, 1, 20], [296, 2, 100], [300, 2, 100]]) + soldier(2, 1, LAND) + soldier(3, 2, AWAY)
	var companies := func(_year: int) -> Array: return company(1, LAND, -1) + company(2, AWAY, 0)
	Engine.time_scale = 0 # or the ship could go down before the game is paused
	await open({ FIGURES: figures, COMPANIES: companies })
	ui.Paused = true
	Engine.time_scale = 1
	await clear()
	await keys()
	await chosen_keys()
	await ship()
	await soldiers()
	await sunk()
	quit(1 if failures else 0)

func figure(number: int, type: int, cell: Vector2i, others: Array) -> Array:
	var at := number * 388
	return [[at + 10, 1, type], [at + 14, 1, 1], [at + 20, 2, cell.x], [at + 22, 2, cell.y], [at + 24, 2, cell.x], [at + 26, 2, cell.y], [at + 74, 2, cell.x * 15 + 7], [at + 76, 2, cell.y * 15 + 7], [at + 306, 2, -1]] + others.map(func(each): return [at + each[0], each[1], each[2]])

func soldier(number: int, company: int, cell: Vector2i) -> Array:
	return figure(number, 12, cell, [[4, 2, 4683], [96, 2, company], [296, 2, 100], [300, 2, 100]])

# One of infantry, with a soldier. It is away if it has a battle.
func company(number: int, cell: Vector2i, battle: int) -> Array:
	var at := number * 144
	return [[at, 1, 1], [at + 2, 1, number], [at + 4, 2, 12], [at + 8, 2, number + 1], [at + 40, 1, 1], [at + 42, 2, 1], [at + 44, 2, 60], [at + 46, 2, cell.x], [at + 48, 2, cell.y], [at + 66, 1, 1], [at + 130, 2, battle]]

func keys() -> void:
	await look_at(LAND)
	check("a key that does something is taken, even while it is held, and others are not", key(KEY_W) and key(KEY_W, true) and not key(KEY_J))
	check("a key that is held changes the overlay once", shown() == "Water")
	key(KEY_EQUAL, true)
	key(KEY_EQUAL, true)
	check("but goes on changing the speed", settings.GameSpeed == 30)
	key(KEY_P, true)
	check("and does not pause", ui.Paused)
	key(KEY_W | KEY_MASK_SHIFT)
	check("Shift makes no difference to a key that does not ask for it", shown() == "Overlays")
	key(KEY_X)
	var taxes := shown()
	key(KEY_SPACE)
	settings.ClosesBuildings = true
	key(KEY_X)
	var other := shown()
	key(KEY_X | KEY_MASK_SHIFT)
	check("X shows the taxes, unless it closes buildings", taxes == "Tax income" and other == "Overlays" and shown() == taxes)
	key(KEY_SPACE)

	ui.Open("options_dialog")
	check("with a window open no key is taken", not key(KEY_W) and shown() == "Overlays" and not key(KEY_ESCAPE) and windows().size() == 1)
	await clear()
	for each in [[KEY_S, "SaveGameDialog"], [KEY_O, "LoadGameDialog"]]:
		key(each[0] | KEY_MASK_CTRL)
		check("a key opens %s" % each[1], windows().size() == 1 and windows()[0].name == each[1])
		await clear()
	key(KEY_F9)
	check("there is nothing to load before the first quick save", plaques() == ["There is no quick save"] and not ui.HasDialog)
	await clear()
	key(KEY_F12 | KEY_MASK_CTRL)
	check("nothing is drawn here to take a picture of", plaques() == ["Taking a picture of the city...", "The picture could not be taken"])
	await clear()

	var turned := [terrain.Turn]
	for code in [KEY_HOME, KEY_END, KEY_END]:
		key(code)
		turned.append(terrain.Turn)
	check("the view turns both ways", turned == [0, 1, 0, 3])
	key(KEY_HOME)
	await clear()
	var camera: Camera2D = city.get_node("%Camera")
	var before := camera.position
	key(KEY_F4)
	check("a bookmark that was not set goes nowhere", camera.position == before)
	key(KEY_F4 | KEY_MASK_CTRL)
	check("and says so when it is", plaques() == ["Bookmark 4 is here"])
	await clear()

	# With a tool in hand, and in the middle of building.
	ui.Select(1)
	key(KEY_W)
	check("the overlays change with a tool in hand", shown() == "Water" and ui.Category == 1)
	key(KEY_W)
	var free := LAND
	button(free, true)
	key(KEY_ESCAPE)
	check("Escape gives up the road, but not the tool", ui.Category == 1)
	button(free, false)
	key(KEY_ESCAPE)
	check("then the tool", ui.Category == -1 and current_scene == city)
	free += Vector2i(0, 2)
	hover(free)
	var bare := terrain.get_cell_atlas_coords(terrain.ToView(free))
	ui.Select(1)
	await click(free)
	var road := terrain.get_cell_atlas_coords(terrain.ToView(free))
	key(KEY_Z | KEY_MASK_CTRL)
	await settle()
	check("a key undoes the road", road != bare and terrain.get_cell_atlas_coords(terrain.ToView(free)) == bare)
	ui.Select(-1)
	ui.get_node("%OverlaysButton").pressed.emit()
	key(KEY_W)
	check("the overlays change with their menu open", shown() == "Water" and ui.get_node("OverlayMenu").visible)
	key(KEY_W)
	key(KEY_ESCAPE)
	check("which Escape closes", not ui.get_node("OverlayMenu").visible and current_scene == city)

func chosen_keys() -> void:
	choose_keys({ "grid": "G", "kingdom": "M", "north": "N", "overseer:11": "V", "category:0": "B", "category:11": "J", "build:167": "E", "build:44": "A", "pause": "L", "slower": "L", "last_overlay": "I", "minimap_picture": "K" })
	key(KEY_G)
	var grid: bool = settings.ShowsGrid
	key(KEY_G)
	check("a key shows the grid and hides it", grid and not settings.ShowsGrid)
	key(KEY_M)
	check("this mission has nobody to trade with", plaques() == ["Not available in this assignment!"])
	await clear()
	key(KEY_HOME)
	key(KEY_N)
	check("a key looks from the north again", terrain.Turn == 0)
	key(KEY_V)
	check("a key opens an overseer", windows().size() == 1 and windows()[0].name == "Overseers" and windows()[0].get_node("%Tabs").get_child(11).button_pressed)
	await clear()
	key(KEY_J)
	var closed: int = ui.Category
	key(KEY_B)
	check("a key opens a menu, if there is something in it", closed == -1 and ui.Category == 0)
	key(KEY_A)
	check("what the mission does not allow has no key", ui.Category == 0)
	key(KEY_E)
	check("a key picks a building, without the menu", ui.Category == 10 and not ui.get_node("%BuildMenu").visible)
	var station := Vector2i(41, 54)
	await click(station)
	ui.Select(-1)
	await clear()
	hover(station)
	key(KEY_X)
	key(KEY_X)
	check("a key closes the building under the mouse, and opens it", plaques() == ["The building is disabled", "The building is enabled"] and shown() == "Overlays")
	await clear()
	var speed: int = settings.GameSpeed
	key(KEY_L)
	check("of two that have the same key the first one works", not ui.Paused and settings.GameSpeed == speed)
	key(KEY_L)
	key(KEY_W)
	key(KEY_I)
	key(KEY_SPACE)
	check("what has another key loses its own", shown() == "Overlays")
	key(KEY_K)
	for i in 100:
		if plaques().size() == 1: break
		await create_timer(0.05).timeout
	check("the map of the city is kept as a picture", plaques().size() == 1 and plaques()[0].begins_with("Picture saved in "))
	choose_keys({})
	await clear()

func ship() -> void:
	await look_at(WATER)
	await click(WATER, MOUSE_BUTTON_RIGHT)
	check("the right button opens the orders of a ship", windows().size() == 1 and windows()[0].name == "ShipPanel")
	windows()[0].get_node("%Orders/Hold").pressed.emit()
	await settle()
	check("which then waits for a place, with its name at the top", not ui.HasDialog and plaques().size() == 1)
	hover(WATER + Vector2i(2, 2))
	await settle()
	check("the pointer tells what it would do there", pointer() == HOLD)
	key(KEY_W)
	key(KEY_SPACE)
	key(KEY_X | KEY_MASK_SHIFT)
	check("the keys of the overlays do nothing to the map meanwhile", shown() == "Overlays" and plaques().size() == 1)
	check("although they are taken", key(KEY_W))
	key(KEY_EQUAL)
	key(KEY_P)
	key(KEY_P)
	check("the others go on working", settings.GameSpeed == 40 and ui.Paused)
	ui.DismissWarnings()
	await settle()
	check("the name stays when the warnings are sent away", plaques().size() == 1)
	ui.Open("options_dialog")
	await settle()
	check("over a window the pointer is the usual one", pointer() == POINTER)
	windows()[0].queue_free()
	await settle()
	ui.Select(2)
	await settle()
	check("and with a tool that of the tool", pointer() == HOE and plaques().size() == 1)
	ui.Select(-1)
	await settle()
	check("and then the ship waits again", pointer() == HOLD)

	await click(WATER + Vector2i(2, 2), MOUSE_BUTTON_RIGHT)
	check("the right button gives up, and opens nothing", plaques().is_empty() and pointer() == POINTER and not ui.HasDialog)
	key(KEY_W)
	check("and the overlays have their keys again", shown() == "Water")
	key(KEY_W)
	await click(WATER)
	check("the left button picks the ship", plaques().size() == 1 and not ui.HasDialog)
	key(KEY_ESCAPE)
	await settle()
	check("Escape gives up before it leaves the city", plaques().is_empty() and current_scene == city)
	await click(WATER)
	await click(WATER + Vector2i(1, 1))
	check("the next click ends that", plaques().is_empty() and pointer() == POINTER)
	check("and is where it goes", await kept(FIGURES, 388 + 36) == WATER + Vector2i(1, 1))

func soldiers() -> void:
	await look_at(LAND)
	settings.LightsCompany = true
	var figures: Node2D = city.get_node("%Figures")
	hover(LAND + Vector2i(2, 2))
	await settle()
	var others: int = figures.LitCount
	hover(LAND)
	await settle()
	check("the company under the mouse stands out", others == 0 and figures.LitCount == 1)
	await click(LAND)
	hover(LAND + Vector2i(2, 2))
	await settle()
	check("and so does the one that waits for orders, wherever the mouse is", figures.LitCount == 1 and plaques().size() == 1 and pointer() == COLUMN)
	key(KEY_W)
	check("the keys of the overlays do nothing for a company either", shown() == "Overlays")
	await click(LAND + Vector2i(2, 2))
	check("a click ends that", plaques().is_empty() and figures.LitCount == 0)
	check("and sends it there", await kept(COMPANIES, 144 + 46) == LAND + Vector2i(2, 2))
	await click(LAND, MOUSE_BUTTON_RIGHT)
	check("it stands out while its panel is open", windows().size() == 1 and windows()[0].name == "CompanyPanel" and figures.LitCount == 1)
	await clear()
	hover(LAND + Vector2i(2, 2))
	await settle()
	check("and not after it closes", figures.LitCount == 0)
	await click(AWAY)
	await click(LAND + Vector2i(1, 0))
	check("one that is away does not listen, and goes on waiting", plaques().size() == 1 and pointer() == COLUMN)
	await click(LAND, MOUSE_BUTTON_RIGHT)
	check("until the player gives up", plaques().is_empty() and not ui.HasDialog)
	await click(LAND)
	hover(Vector2i(42, 53))
	key(KEY_Q)
	await settle()
	check("building another of what is there gives up too", plaques().is_empty() and ui.Category == 1)
	ui.Select(-1)
	settings.ShowsTroops = true
	await click(LAND)
	var troops: Control = ui.get_node("%Panel/TroopsPanel")
	key(KEY_W)
	check("the control panel has its name instead of the plaque", troops.visible and plaques().is_empty() and shown() == "Overlays")
	troops.get_node("%Close").pressed.emit()
	key(KEY_W)
	check("and closing it there gives up too", not troops.visible and shown() == "Water")
	key(KEY_W)
	settings.ShowsTroops = false

# Without a wharf the ship goes down as soon as time passes.
func sunk() -> void:
	await look_at(WATER)
	await click(WATER)
	hover(WATER + Vector2i(2, 2))
	await settle()
	var waited := pointer() == HOLD
	var its_name := plaques()
	var middle: Vector2 = terrain.CenterOf(Vector2(WATER))
	var drawn: Array = city.get_node("%Figures").get_children().filter(func(sprite): return sprite.position.distance_to(middle) < 15)
	settings.GameSpeed = 100
	ui.Paused = false
	for i in 100:
		if not is_instance_valid(drawn[0]) or ui.HasDialog: break
		await create_timer(0.05).timeout
	ui.Paused = true
	await settle()
	check("a ship that sank waits for nothing", waited and drawn.size() == 1 and not is_instance_valid(drawn[0]) and pointer() == POINTER)
	key(KEY_W)
	check("but its name stays, and the overlays without their keys, until the player gives up", shown() == "Overlays" and its_name.size() == 1 and its_name[0] in plaques())
	key(KEY_ESCAPE)
	key(KEY_W)
	check("which gives them back", shown() == "Water" and current_scene == city)
