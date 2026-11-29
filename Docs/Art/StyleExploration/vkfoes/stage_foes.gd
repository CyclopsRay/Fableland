extends SceneTree
# The Vanilla Kingdom's foes in the real renderer: the real Arena on a beach map,
# Pomegraknight for scale, and a foe posed clip by clip, frame by frame — then alive.
#
# It is NOT part of the project (StyleExploration/ has a .gdignore): run it from outside, in a
# background window, under a scratch HOME so no save, map or log lands in the real user://.
#
#   open -g -n -W --env HOME=<scratch>/home --env FABLELAND_SAVE_DIR=<scratch>/saves \
#        -a /Applications/Godot_mono.app --args --path "$PWD" --resolution 1152x648 \
#        -s Docs/Art/StyleExploration/vkfoes/stage_foes.gd -- --out=<dir> --scratch=<scratch>/home \
#        --do=strips,states,boss,live [--map=beach_sea_level]
#
#   --do=film (with Godot's own --write-movie <dir>/f.png --fixed-fps 30) walks live foes past
#   the camera for a few seconds and quits; the frames become a clip.
#
# How it reaches the game (KNOWLEDGE v0.12.16): GDScript sees a C# node's [Export] members and
# public methods, so the Arena is given a map and a long grace period (nothing spawns while
# the picture is composed), the DBG button swaps the fighter, and the overlay is hidden.
# Posed foes have their processing off and their clip sought to one moment; live ones are
# simply spawned and left to their own script.

const CRAB := "res://Scenes/Foes/CrabFoe.tscn"
const BOSS := "res://Scenes/Missions/BossCrab.tscn"
const GULL := "res://Scenes/Foes/SeagullFoe.tscn"

var out_dir := ""
var scratch := ""
var map := "beach_sea_level"
var todo: Array = ["strips", "states", "boss", "live"]
var arena: Node
var player: Node2D
var entities: Node
var floor_y := 0.0
var x0 := 0.0
var ppm := 32.0
var u := 1.0      # world pixels per pixel of the 32 px/m layout these numbers were typed in


func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--out="):
			out_dir = a.substr(6)
		elif a.begins_with("--scratch="):
			scratch = a.substr(10)
		elif a.begins_with("--map="):
			map = a.substr(6)
		elif a.begins_with("--do="):
			todo = Array(a.substr(5).split(","))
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


# A foe's centre stands `foot` px above the floor (its collision's half height, times its scale).
func _foe(scene: String, x: float, lift: float, live: bool) -> Node2D:
	var foe: Node2D = load(scene).instantiate()
	entities.add_child(foe)
	var shape: CollisionShape2D = foe.get_node("CollisionShape2D")
	var half: float = shape.shape.size.y * 0.5 * foe.scale.y
	foe.global_position = Vector2(x, floor_y - half - lift)
	if not live:
		foe.process_mode = Node.PROCESS_MODE_DISABLED
	return foe


func _pose(foe: Node2D, clip: String, at: float) -> void:
	var anim: AnimationPlayer = foe.get_node("AnimationPlayer")
	anim.process_mode = Node.PROCESS_MODE_ALWAYS
	anim.play(clip)
	anim.seek(at, true)
	anim.pause()


func _label(text: String, x: float, y: float, size := 13) -> void:
	var l := Label.new()
	l.text = text
	l.add_theme_font_size_override("font_size", int(size * u))
	l.add_theme_color_override("font_color", Color("#1E3141"))
	l.position = Vector2(x - 70 * u, y)
	l.size = Vector2(140 * u, 18 * u)
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.z_index = 30
	entities.add_child(l)


func _clear(staged: Array) -> void:
	for f in staged:
		if is_instance_valid(f):
			f.queue_free()
	for l in entities.get_children():
		if l is Label:
			l.queue_free()
	await _frames(3)


# One clip, `n` moments of it side by side: what the clip does over one pass.
func _strip(scene: String, clip: String, n: int, gap: float, title: String, shot: String) -> void:
	var staged: Array = []
	var probe: Node2D = _foe(scene, x0 + 90.0 * u, 0.0, false)
	var anim: AnimationPlayer = probe.get_node("AnimationPlayer")
	if not anim.has_animation(clip):
		print("shot: no clip ", clip, " in ", scene)
		probe.queue_free()
		return
	var length: float = anim.get_animation(clip).length
	probe.queue_free()
	var x := x0 + 90.0 * u
	for k in n:
		var at := length * k / n
		var foe := _foe(scene, x, 0.0, false)
		_pose(foe, clip, at)
		_label("%.2f s" % at, x, floor_y - 2.6 * ppm)
		staged.append(foe)
		x += gap * u
	_label(title, x0 + 90.0 * u + gap * u * (n - 1) * 0.5, floor_y - 3.6 * ppm, 16)
	await _frames(4)
	await _shot(shot)
	await _clear(staged)


# The same for a flyer: `n` moments of a clip, hanging `up` metres above the floor.
func _strip_air(scene: String, clip: String, n: int, up: float, title: String, shot: String) -> void:
	var staged: Array = []
	var probe: Node2D = _foe(scene, x0 + 90.0 * u, up * ppm, false)
	var anim: AnimationPlayer = probe.get_node("AnimationPlayer")
	if not anim.has_animation(clip):
		print("shot: no clip ", clip, " in ", scene)
		probe.queue_free()
		return
	var length: float = anim.get_animation(clip).length
	probe.queue_free()
	var x := x0 + 90.0 * u
	for k in n:
		var at := length * k / n
		var foe := _foe(scene, x, up * ppm, false)
		_pose(foe, clip, at)
		_label("%.2f s" % at, x, floor_y - (up + 1.9) * ppm)
		staged.append(foe)
		x += 86.0 * u
	_label(title, x0 + 90.0 * u + 86.0 * u * (n - 1) * 0.5, floor_y - (up + 2.8) * ppm, 16)
	await _frames(4)
	await _shot(shot)
	await _clear(staged)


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
	if hud != null:
		hud.visible = false
	print("shot: staged ", player.name, " (swapped ", swapped, ") at ", player.global_position, " on ", map)
	await create_timer(1.0).timeout

	# She steps left of centre: the camera stops at the map's edge, which leaves the right two
	# thirds of the screen for the line.
	player.global_position.x = 12.5 * 32.0 * (2.0 if player.get_node("CollisionShape2D").shape.size.y >= 96.0 else 1.0)
	await create_timer(1.6).timeout
	var body: CollisionShape2D = player.get_node("CollisionShape2D")
	ppm = 32.0 if body.shape.size.y < 96.0 else 64.0           # a fighter is 2 m tall
	u = ppm / 32.0
	floor_y = player.global_position.y + body.shape.size.y * 0.5
	x0 = player.global_position.x
	print("shot: floor ", floor_y, " px/m ", ppm)

	if "clean" in todo:
		# The stage with nobody on it but her, twice as close: the ground a concept sheet's
		# candidates are laid on (Tools/foe_art/concept_sheet.py reads the .json beside it).
		var cam := root.get_viewport().get_camera_2d()
		var was := cam.zoom
		var off := cam.offset
		cam.zoom = was * 2.0
		cam.offset = off + Vector2(7.0 * ppm, 0)       # she stands at the left; the floor to her right is the stage
		await create_timer(1.2).timeout
		var feet: Vector2 = player.get_global_transform_with_canvas() * Vector2(0, body.shape.size.y * 0.5)
		await _shot("clean_2x")
		var info := {"zoom": cam.zoom.x, "pixelsPerMetre": ppm, "floorY": feet.y, "playerX": feet.x,
			"width": root.get_viewport().get_visible_rect().size.x}
		var f := FileAccess.open(out_dir.path_join("clean_2x.json"), FileAccess.WRITE)
		f.store_string(JSON.stringify(info))
		f.close()
		print("shot: clean ", info)
		cam.zoom = was
		cam.offset = off
		await create_timer(0.6).timeout

	if "strips" in todo:
		await _strip(CRAB, "patrol", 8, 84.0, "patrol - one pass of the walk, 0.56 s", "strip_crab_patrol")
		await _strip(CRAB, "aggro", 8, 84.0, "aggro - one pass of the chase, 0.36 s", "strip_crab_aggro")

	if "states" in todo:
		var poses := [["patrol", 0.0, 0.0], ["aggro", 0.25, 0.0], ["jump", 0.3, 1.4], ["fall", 0.1, 0.9],
			["land", 0.15, 0.0], ["death", 0.5, 0.0], ["death", 1.2, 0.0], ["spawn_burst", 0.0, 0.0], ["spawn_burst", 0.5, 0.0]]
		var staged: Array = []
		var x := x0 + 84.0 * u
		var k := 0
		for p in poses:
			var foe := _foe(CRAB, x, p[2] * ppm, false)
			_pose(foe, p[0], p[1])
			_label(p[0], x, floor_y - (3.7 if k % 2 == 0 else 3.1) * ppm)
			staged.append(foe)
			x += 76.0 * u
			k += 1
		await _frames(4)
		await _shot("states_crab")
		await _clear(staged)

	if "boss" in todo:
		var staged: Array = []
		var crab := _foe(CRAB, x0 + 110.0 * u, 0.0, false)
		_pose(crab, "patrol", 0.0)
		_label("crab", x0 + 110.0 * u, floor_y - 2.6 * ppm)
		var boss := _foe(BOSS, x0 + 260.0 * u, 0.0, false)
		boss.scale = Vector2(2, 2)          # its script does this in _Ready, which a posed (disabled) node still runs
		_pose(boss, "patrol", 0.0)
		_label("boss crab (the crab, twice the size)", x0 + 260.0 * u, floor_y - 5.2 * ppm)
		var angry := _foe(BOSS, x0 + 470.0 * u, 0.0, false)
		_pose(angry, "aggro", 0.09)
		_label("boss crab, chasing", x0 + 470.0 * u, floor_y - 5.2 * ppm)
		staged = [crab, boss, angry]
		await _frames(4)
		await _shot("boss_beside_crab")
		await _clear(staged)

	if "live" in todo:
		var chaser := _foe(CRAB, x0 + 150.0 * u, 0.0, true)
		chaser.Init(3)
		var walker := _foe(CRAB, x0 + 420.0 * u, 0.0, true)
		walker.Init(1)
		await create_timer(0.45).timeout
		await _shot("live_chase_and_patrol")
		if is_instance_valid(chaser):
			chaser.queue_free()
		if is_instance_valid(walker):
			walker.queue_free()
		await _frames(3)
		var big := _foe(BOSS, x0 + 330.0 * u, 0.0, true)
		big.Init(3)
		await create_timer(0.6).timeout
		await _shot("live_boss")
		if is_instance_valid(big):
			big.queue_free()
		await _frames(3)

	if "gull" in todo:
		await _strip_air(GULL, "fly", 8, 3.2, "seagull: fly - one wing beat, 0.48 s", "strip_gull_fly")
		# one pose per state, in the air; below them the poop falling and the puddle it leaves
		var poses := [["fly", 0.12, 0.0], ["aggro", 0.0, 0.0], ["telegraph", 0.2, 0.0], ["telegraph", 0.6, 0.0],
			["dash", 0.2, 40.0], ["death", 0.4, 0.0], ["death", 1.1, 0.0]]
		var staged: Array = []
		var x := x0 + 90.0 * u
		var k := 0
		for q in poses:
			var foe := _foe(GULL, x, 3.0 * ppm, false)
			_pose(foe, q[0], q[1])
			if q[2] != 0.0:
				foe.get_node("Sprite2D").rotation = deg_to_rad(q[2])     # SeagullFoe aims the dive; a posed one is aimed here
			_label(q[0], x, floor_y - (5.3 if k % 2 == 0 else 4.8) * ppm)
			staged.append(foe)
			x += 86.0 * u
			k += 1
		var blob: Node2D = load("res://Scenes/Foes/Poop.tscn").instantiate()
		blob.process_mode = Node.PROCESS_MODE_DISABLED
		entities.add_child(blob)
		blob.global_position = Vector2(x0 + 520.0 * u, floor_y - 1.6 * ppm)
		staged.append(blob)
		_label("poop, falling", x0 + 520.0 * u, floor_y - 2.6 * ppm)
		var splat_scene = load("res://Scenes/Foes/PoopSplat.tscn")
		if splat_scene != null:
			var splat: Node2D = splat_scene.instantiate()
			entities.add_child(splat)
			splat.global_position = Vector2(x0 + 640.0 * u, floor_y)
			staged.append(splat)
			_label("its puddle", x0 + 640.0 * u, floor_y - 1.4 * ppm)
		await _frames(4)
		await _shot("states_gull")
		await _clear(staged)

	if "gullfilm" in todo:
		# live seagulls for the movie writer: three that see her drop on her, two dash at her.
		# A seagull sees along the way it flies and picks that at random, so each side gets its own.
		for side in [-1.0, 1.0]:
			for h in [3.2, 3.8]:
				var g := _foe(GULL, x0 + side * 6.5 * ppm, h * ppm, true)
				g.Init(3)
			var d := _foe(GULL, x0 + side * 9.0 * ppm, 4.4 * ppm, true)
			d.Init(6)
		for tick in 18:
			await create_timer(0.5).timeout
			var seen := []
			for n in entities.get_children():
				if n is Area2D:
					var art := n.get_node_or_null("PoopSplat")
					seen.append("%s at %s%s" % [n.name, n.global_position.round(),
						"" if art == null else " puddle at %s a=%.2f" % [art.global_position.round(), art.modulate.a]])
				elif n is CharacterBody2D and n.has_node("AnimationPlayer") and n.scene_file_path == GULL:
					seen.append("gull %s rot %.0f" % [n.get_node("AnimationPlayer").current_animation, rad_to_deg(n.get_node("Sprite2D").rotation)])
			print("shot: t=%.1f floor=%.0f " % [tick * 0.5, floor_y], seen)

	if "jumpfilm" in todo:
		# The jump, fall and land clips in motion: three crabs kept on the spot (their walk plays
		# in place) and launched straight up in turns, about 2.5 m. A level-6 crab plays the same
		# clips when it uses its Jump skill (about 1 m when she stands on its ground).
		var cam := root.get_viewport().get_camera_2d()
		var was := cam.zoom
		var off := cam.offset
		cam.zoom = was * 2.0
		cam.offset = off + Vector2(4.5 * ppm, -1.0 * ppm)
		var crabs := []
		for k in 3:
			var c := _foe(CRAB, x0 + (2.4 + 2.4 * k) * ppm, 0.0, true)
			c.Init(1)
			c.SetMoveSpeedScale("stage", 0.0)
			crabs.append(c)
		await create_timer(0.8).timeout
		var feet: Vector2 = player.get_global_transform_with_canvas() * Vector2(0, body.shape.size.y * 0.5)
		print("shot: jumpfilm floor on screen at ", feet.y)
		for round in 3:
			for c in crabs:
				if is_instance_valid(c):
					c.AddImpulse(Vector2(0, -22.5 * ppm))
				await create_timer(0.3).timeout
			await create_timer(1.1).timeout
		cam.zoom = was
		cam.offset = off

	if "film" in todo:
		# live foes for the movie writer: a patroller walks through the frame, a chaser comes at her
		var walker := _foe(CRAB, x0 + 260.0 * u, 0.0, true)
		walker.Init(1)
		var chaser := _foe(CRAB, x0 + 620.0 * u, 0.0, true)
		chaser.Init(3)
		await create_timer(4.0).timeout

	quit(0)
