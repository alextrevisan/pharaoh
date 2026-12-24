extends SceneTree
# Install with only the Data folder: the screens open and explain what is missing. run.sh prepares the folder.

var failures := 0

func check(name: String, ok: bool) -> void:
	print("%s %s" % ["ok  " if ok else "FAIL", name])
	if not ok: failures += 1

func goto(scene: String) -> Node:
	change_scene_to_file("res://Ui/%s.tscn" % scene)
	for i in 4: await process_frame
	return current_scene

func _initialize() -> void: run.call_deferred()

func run() -> void:
	var s := await goto("explore_history")
	var text: String = s.get_node("%CampaignText").text
	check("Explore History lists the missing files",
		"campaign.txt" in text and "Pharaoh_MM.txt" in text and "Pharaoh_Text.txt" in text)
	for b in ["PredynasticPeriod", "RamsesII", "IndividualMissions", "Campaigns"]:
		s.get_node("%" + b).pressed.emit()
	check("without campaigns, Play stays disabled", s.get_node("%Play").disabled)
	s = await goto("custom_missions")
	check("without maps, explains it", s.get_node("%MapDescription").text != "" and s.get_node("%Play").disabled)
	s = await goto("greatest_families")
	check("high scores use the fallback text", s.get_node("%Empty").text == "There are no high scores.")
	quit(1 if failures else 0)
