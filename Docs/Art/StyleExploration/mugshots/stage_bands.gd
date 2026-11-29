extends SceneTree
# A fighter's HUD portrait in every HP band, in the real renderer: the real Arena on a beach
# map, live crabs beside her, and real damage taking her down band by band — full, high, mid,
# low, critical, dead (Scripts/Data/MugshotTable.cs). One screenshot per band.
#
# It is NOT part of the project (this folder is under a .gdignore): run it from outside, in a
# background window, under a scratch HOME so no save, map or log lands in the real user://.
# One run per fighter (a run ends with her death, and a debug arena has three lives):
#
#   open -g -n -W --env HOME=<scratch>/home --env FABLELAND_SAVE_DIR=<scratch>/saves \
#        -a /Applications/Godot_mono.app --args --path "$PWD" --resolution 1152x648 \
#        -s Docs/Art/StyleExploration/mugshots/stage_bands.gd -- --out=<dir> --scratch=<scratch>/home \
#        [--fighter=Pomegraknight] [--map=beach_sea_level]
#
# Then `hud_strip.py <dir> <out.png>` lays the six portraits side by side.
# How it reaches the game: KNOWLEDGE v0.12.16 (GDScript sees a C# node's exports and public
# methods; the DBG button swaps the fighter; the overlay is hidden).

var out_dir := ""
var scratch := ""
var fighter := "Pomegraknight"
var map := "beach_sea_level"
var arena: Node
var player: Node2D

# World sizes are metres: Units.PixelsPerMeter, which GDScript cannot read from C# (64 since
# v0.12.23). Change it here if the game's scale changes again.
const M := 64.0

# [band, the share of HP to stand at] — inside each band, away from its edges
const STEPS := [["full", 1.0], ["high", 0.85], ["mid", 0.6], ["low", 0.35], ["critical", 0.1], ["dead", 0.0]]


func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--out="):
			out_dir = a.substr(6)
		elif a.begins_with("--scratch="):
			scratch = a.substr(10)
		elif a.begins_with("--fighter="):
			fighter = a.substr(10)
		elif a.begins_with("--map="):
			map = a.substr(6)
	_go()


func _frames(n: int) -> void:
	for i in n:
		await process_frame


func _shot(name: String) -> void:
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	img.save_png(out_dir.path_join(name + ".png"))
	print("shot: saved ", name, " ", img.get_width(), "x", img.get_height())


func _press_debug() -> void:
	var dbg := root.get_node_or_null("DebugManager")
	if dbg == null:
		return
	for b in dbg.find_children("*", "Button", true, false):
		if b.text.begins_with("DBG"):
			b.emit_signal("pressed")
			return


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
	arena.DebugFoeLevel = 1
	arena.PreCombatCountdownSeconds = 900.0     # nothing spawns by itself: the crabs are placed
	root.add_child(arena)
	await _frames(8)

	_press_debug()
	var swapped = arena.DebugSwapProtagonist(fighter)
	_press_debug()
	await _frames(6)
	var dbg := root.get_node_or_null("DebugManager")
	if dbg != null:
		dbg.visible = false
	player = get_first_node_in_group("player")
	if player == null or str(player.name) != fighter:
		print("shot: could not stage ", fighter, " (swapped ", swapped, ")")
		quit(4)
		return
	player.ShowDebugRanges = false
	player.queue_redraw()                       # a _draw nobody asks for again keeps its last picture
	var hud := arena.get_node(arena.HudPath)
	var entities: Node = arena.get_node(arena.EntitiesPath)
	await create_timer(1.0).timeout

	# two live crabs, one each side: the fight the damage belongs to
	var floor_y: float = player.global_position.y + 1.0 * M      # a fighter is 2 m tall, centred
	for dx in [4.7 * M, -6.6 * M]:
		var foe: Node2D = load("res://Scenes/Foes/CrabFoe.tscn").instantiate()
		entities.add_child(foe)
		foe.global_position = Vector2(player.global_position.x + dx, floor_y - 0.7 * M)
		foe.Init(1)
	await create_timer(0.4).timeout

	for step in STEPS:
		var band: String = step[0]
		var share: float = step[1]
		# Real hits, until she stands where the band wants her: armour, i-frames and the
		# crabs' own blows all move the number, so read it back and strike again.
		var tries := 0
		while player.CurrentHP > share * player.MaxHP + 0.5 and tries < 40:
			player.TakeDamage(player.CurrentHP - share * player.MaxHP, Vector2.ZERO)
			await _frames(4)
			tries += 1
		if share >= 1.0 and player.CurrentHP < player.MaxHP:
			player.Heal(player.MaxHP)           # a crab got a blow in before the first picture
			await _frames(2)
		await _frames(3)
		print("shot: ", fighter, " ", band, " hp ", player.CurrentHP, "/", player.MaxHP,
			" -> portrait ", hud.PortraitPath, " tint ", hud.PortraitTint)
		await _shot("%s_%s" % [fighter.replace(" ", ""), band])
	quit(0)
