extends SceneTree
# A realm's reference slice in the real renderer: the real Arena on one of its maps,
# Pomegraknight for scale, and a foe in every state — posed, then alive.
#
# It is NOT part of the project (this folder has a .gdignore): run it from outside, in a
# background window, under a scratch HOME so no save, map or log lands in the real user://.
#
#   open -g -n -W --env HOME=<scratch>/home --env FABLELAND_SAVE_DIR=<scratch>/saves \
#        -a /Applications/Godot_mono.app --args --path "$PWD" --resolution 1152x648 \
#        -s Docs/Art/StyleExploration/vkb/stage_slice.gd -- --out=<dir> --scratch=<scratch>/home [--map=beach_sea_level]
#
# How it reaches the game (KNOWLEDGE v0.12.16): GDScript sees a C# node's [Export] members and
# public methods, so the Arena is given a map and a long grace period (nothing spawns while
# the picture is composed), the DBG button swaps the fighter, and the overlay is hidden.
# Posed foes have their processing off and their clip sought to one moment; live ones are
# simply spawned and left to their own script.

var out_dir := ""
var scratch := ""
var map := "beach_sea_level"
var foe_scene := "res://Scenes/Foes/CrabFoe.tscn"
var arena: Node
var player: Node2D
var entities: Node

# [label, clip, seconds into the clip, lift in px] — one pose per state, left to right
const POSES := [
	["patrol", "patrol", 0.0, 0.0],
	["aggro", "aggro", 0.0, 0.0],
	["jump", "jump", 0.2, -46.0],
	["fall", "fall", 0.0, -30.0],
	["land", "land", 0.0, 0.0],
	["death", "death", 0.0, 0.0],
	["death (husk)", "death", 0.3, 0.0],
	["spawn_burst", "spawn_burst", 0.0, 0.0],
	["spawn_burst", "spawn_burst", 0.2, 0.0],
]


func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--out="):
			out_dir = a.substr(6)
		elif a.begins_with("--scratch="):
			scratch = a.substr(10)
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


func _foe(x: float, y: float, live: bool) -> Node2D:
	var foe: Node2D = load(foe_scene).instantiate()
	entities.add_child(foe)
	foe.global_position = Vector2(x, y)
	if not live:
		foe.process_mode = Node.PROCESS_MODE_DISABLED
	return foe


func _pose(foe: Node2D, clip: String, at: float) -> void:
	var anim: AnimationPlayer = foe.get_node("AnimationPlayer")
	anim.process_mode = Node.PROCESS_MODE_ALWAYS
	anim.play(clip)
	anim.seek(at, true)
	anim.pause()


func _label(text: String, x: float, y: float) -> void:
	var l := Label.new()
	l.text = text
	l.add_theme_font_size_override("font_size", 13)
	l.add_theme_color_override("font_color", Color("#1E3141"))
	l.position = Vector2(x - 50, y)
	l.size = Vector2(100, 18)
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.z_index = 30
	entities.add_child(l)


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
	entities = arena.get_node(arena.EntitiesPath)
	var hud := arena.get_node_or_null(arena.HudPath)
	print("shot: staged ", player.name, " (swapped ", swapped, ") at ", player.global_position, " on ", map)
	await create_timer(1.0).timeout

	# 1. the opening screen as the game shows it, then without the HUD
	await _shot("1_opening_with_hud")
	if hud != null:
		hud.visible = false
	await _shot("2_opening")

	# 2. the foe's states, lined up beside her. She steps left of centre: the camera stops at
	#    the map's edge, which leaves the right two thirds of the screen for the line.
	player.global_position.x = 400.0
	await create_timer(1.6).timeout
	var floor_y: float = player.global_position.y + 32.0      # a fighter's feet: 2 m tall, centred
	var x0: float = player.global_position.x
	var staged: Array = []
	var x := x0 + 84.0
	var k := 0
	for p in POSES:
		var foe := _foe(x, floor_y - 22.0 + p[3], false)
		_pose(foe, p[1], p[2])
		_label(p[0], x, floor_y - (118.0 if k % 2 == 0 else 100.0))
		staged.append(foe)
		x += 76.0
		k += 1
	await _frames(4)
	await _shot("3_foe_states")
	for f in staged:
		f.queue_free()
	for l in entities.get_children():
		if l is Label:
			l.queue_free()
	await _frames(3)

	# 3. alive: one in sight of her turns and chases, one out of sight patrols
	var chaser := _foe(x0 + 120.0, floor_y - 22.0, true)
	chaser.Init(3)
	var walker := _foe(x0 + 380.0, floor_y - 22.0, true)
	walker.Init(1)
	await create_timer(0.38).timeout
	await _shot("4_live_chase_and_patrol")
	if is_instance_valid(chaser):
		chaser.queue_free()
	await create_timer(0.5).timeout
	if is_instance_valid(walker):
		walker.Execute()                        # dies: the husk plays its death clip
	await _frames(2)
	await _shot("5_live_death")
	await create_timer(0.22).timeout
	await _shot("6_live_death_husk")
	await create_timer(0.8).timeout

	# 4. a mother (level 5) dies and two are born of her
	var mother := _foe(x0 + 300.0, floor_y - 22.0, true)
	mother.Init(5)
	mother.set("BabyCrabScene", load(foe_scene))
	await create_timer(0.3).timeout
	if is_instance_valid(mother):
		mother.Execute()
	await _frames(3)
	await _shot("7_spawn_burst")
	await create_timer(0.16).timeout
	await _shot("8_spawn_burst_pop")
	await create_timer(0.6).timeout
	await _shot("9_newborn_walk")
	quit(0)
