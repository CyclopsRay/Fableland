extends SceneTree
# A realm's backdrop in the real renderer: the real Arena on one of its maps, Pomegraknight
# for scale, the opening screen and then the same fighter walked across the map — so the
# layers are seen sliding against each other (parallax), which no still of the layer set shows.
#
# It is NOT part of the project (Docs/Art/Realms/ has a .gdignore): run it from outside, in a
# background window, under a scratch HOME so no save, map or log lands in the real user://.
#
#   open -g -n -W --env HOME=<scratch>/home --env FABLELAND_SAVE_DIR=<scratch>/saves \
#        -a /Applications/Godot_mono.app --args --path "$PWD" --resolution 1152x648 \
#        -s Docs/Art/Realms/stage_backdrop.gd -- --out=<dir> --scratch=<scratch>/home \
#        [--map=beach_sea_level] [--stops=0.2,0.5,0.8] [--tag=before]
#
# It writes <tag>_<map>_opening_hud.png, <tag>_<map>_opening.png and one
# <tag>_<map>_at_<percent>.png per stop (a stop is a fraction of the map's width; the fighter
# is set down on the highest ground of that column). The pilot's stage_slice.gd
# (Docs/Art/StyleExploration/vkb/) is the same idea with a foe in the picture; KNOWLEDGE
# v0.12.16 says how GDScript reaches the C# Arena.

const CELL := 64.0          # one map cell on screen: 2 m at 32 px/m, and 1 m at 64 px/m

var out_dir := ""
var scratch := ""
var map := "beach_sea_level"
var tag := "shot"
var stops: Array = [0.2, 0.5, 0.8]
var arena: Node
var player: Node2D


func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--out="):
			out_dir = a.substr(6)
		elif a.begins_with("--scratch="):
			scratch = a.substr(10)
		elif a.begins_with("--map="):
			map = a.substr(6)
		elif a.begins_with("--tag="):
			tag = a.substr(6)
		elif a.begins_with("--stops="):
			stops = []
			for s in a.substr(8).split(","):
				stops.append(float(s))
	_go()


func _frames(n: int) -> void:
	for i in n:
		await process_frame


func _shot(name: String) -> void:
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	var path := out_dir.path_join("%s_%s_%s.png" % [tag, map, name])
	img.save_png(path)
	print("shot: saved ", path, " ", img.get_width(), "x", img.get_height())


func _press_debug() -> void:
	var dbg := root.get_node_or_null("DebugManager")
	if dbg == null:
		return
	for b in dbg.find_children("*", "Button", true, false):
		if b.text.begins_with("DBG"):
			b.emit_signal("pressed")
			return


# The battlefield's size in cells and, per column, the row of its highest ground cell.
func _ground_profile() -> Dictionary:
	var text := FileAccess.get_file_as_string("res://Maps/%s.json" % map)
	var doc = JSON.parse_string(text)
	var result := {"w": 0, "h": 0, "top": {}}
	if doc == null:
		return result
	for layer in doc["Layers"]:
		if layer["Role"] != "battlefield":
			continue
		result["w"] = int(layer["GridW"])
		result["h"] = int(layer["GridH"])
		for t in layer["Tiles"]:
			if not str(t["DefId"]).begins_with("ground."):
				continue
			var x := int(t["X"])
			var y := int(t["Y"])
			if not result["top"].has(x) or y < result["top"][x]:
				result["top"][x] = y
	return result


func _go() -> void:
	await process_frame
	var user_dir := OS.get_user_data_dir()
	if scratch == "" or not user_dir.begins_with(scratch):
		print("shot: REFUSING to run - user:// is not under the scratch home: ", user_dir)
		quit(3)
		return
	DirAccess.make_dir_recursive_absolute(out_dir)

	arena = load("res://Scenes/Arena.tscn").instantiate()
	arena.DebugMission = 3                      # MissionType.Slaughter
	arena.DebugCombatMapPath = "res://Maps/%s.json" % map
	arena.DebugFoeLevel = 2
	arena.PreCombatCountdownSeconds = 900.0     # the grace period: nothing spawns while we look
	root.add_child(arena)
	await _frames(8)

	_press_debug()
	var swapped = arena.DebugSwapProtagonist("Pomegraknight")
	_press_debug()
	await _frames(6)
	var dbg := root.get_node_or_null("DebugManager")
	if dbg != null:
		dbg.visible = false
	player = get_first_node_in_group("player")
	if player == null:
		print("shot: no player staged")
		quit(4)
		return
	player.ShowDebugRanges = false
	player.queue_redraw()                       # a _draw nobody asks for again keeps its last picture
	player.set("Invincible", true)
	var hud := arena.get_node_or_null(arena.HudPath)
	print("shot: staged ", player.name, " (swapped ", swapped, ") at ", player.global_position, " on ", map)
	await create_timer(1.0).timeout

	await _shot("opening_hud")
	if hud != null:
		hud.visible = false
	await _shot("opening")

	var profile := _ground_profile()
	var spawn_y: float = player.global_position.y
	for stop in stops:
		var col := clampi(int(round(float(profile["w"]) * float(stop))), 1, int(profile["w"]) - 2)
		var y := spawn_y
		if profile["top"].has(col):
			y = float(profile["top"][col]) * CELL - CELL    # a little above the ground's top: she drops onto it
		player.global_position = Vector2((float(col) + 0.5) * CELL, y)
		player.set("velocity", Vector2.ZERO)
		await create_timer(2.2).timeout                     # the camera's smoothing, and her landing
		await _shot("at_%02d" % int(round(float(stop) * 100.0)))
	quit(0)
