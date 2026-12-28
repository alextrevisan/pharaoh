extends SceneTree
# The language of the interface, chosen in the options of the main menu.

var failures := 0

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func settle() -> Node:
	for i in 4: await process_frame
	return current_scene

func choose(options: Node, language: String) -> void:
	var list: OptionButton = options.get_node("%Language")
	for i in list.item_count:
		if list.get_item_text(i) == language:
			list.select(i)
			list.item_selected.emit(i)

func _initialize() -> void: run.call_deferred()

func run() -> void:
	var settings := root.get_node("SettingsManager")
	change_scene_to_file("res://Ui/main_menu.tscn")
	var s := await settle()
	s.get_node("%Options").pressed.emit()
	await settle()
	var options := s.get_child(-1)
	var game: Button = options.get_node("%Game")
	check("the game starts in English", settings.Language == "en" and options.get_node("%Language").text == "English")
	var color: Label = options.get_node("%CrtColorLabel")
	check("and says its own texts", game.atr(game.text) == "Game settings" and color.text.begins_with("CRT Color"))

	choose(options, "Português (Brasil)")
	await settle()
	check("another language changes the open window", game.atr(game.text) == "Opções do jogo" and color.text.begins_with("Cor do CRT"))
	check("the choice is kept", settings.Language == "pt_BR" and FileAccess.get_file_as_string("user://settings.json").contains("pt_BR"))

	var font: Font = game.get_theme_font("font")
	var has_all := true
	for letter in "ãõçáéíóúâêôàÃÕÇÁÉ": has_all = has_all and font.has_char(letter.unicode_at(0))
	check("the letters of the game have the marks that it needs", has_all)

	game.pressed.emit()
	await settle()
	var tabs: TabContainer = options.get_child(-1).find_children("*", "TabContainer", true, false)[0]
	check("the tabs too", tabs.atr(tabs.get_tab_title(0)) == "Trabalhadores")

	check("without a file of the player, the original's texts are in English", game.atr("Back") == "Back")
	DirAccess.make_dir_recursive_absolute("user://languages")
	var file := FileAccess.open("user://languages/pt_BR.po", FileAccess.WRITE)
	file.store_string('msgctxt "text/2/0"\nmsgid "Back"\nmsgstr "Atrás"\n\nmsgctxt "message/200/title"\nmsgid "Any"\nmsgstr "Vila de teste"\n\nmsgctxt "text/2/1"\nmsgid "Proceed"\nmsgstr "Prosseguir"\n')
	file.close()
	choose(options, "Português (Brasil)")
	await settle()
	var back: Button = options.get_node("%Back")
	check("with it, the scenes change too", back.atr(back.text) == "Atrás")
	var briefing: Node = load("res://Ui/mission_briefing.tscn").instantiate()
	root.add_child(briefing)
	await settle()
	check("and the missions", briefing.get_node("%Title").text == "Vila de teste")
	briefing.free()
	var registry: Node = load("res://Ui/family_registry.tscn").instantiate()
	root.add_child(registry)
	await settle()
	var proceed: Button = registry.get_node("%Proceed")
	check("longer words stay in the panel", proceed.atr(proceed.text) == "Prosseguir" and registry.get_node("%Panel").get_global_rect().encloses(proceed.get_global_rect()))
	registry.free()
	DirAccess.remove_absolute("user://languages/pt_BR.po")

	choose(options, "English")
	await settle()
	check("and back", game.atr(game.text) == "Game settings" and color.text.begins_with("CRT Color"))
	quit(1 if failures > 0 else 0)
