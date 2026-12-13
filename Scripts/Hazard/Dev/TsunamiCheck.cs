namespace Fableland.Hazards.Dev;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Debug;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Playtest;
using Fableland.MapCreation.Runtime;
using Fableland.Missions;
using Fableland.Realms;
using Fableland.Run;

/// <summary>
/// Headless check of the tsunami (Gameplay.gdd §A.6.1, MapObjects.gdd §9):
/// <code>HOME=/scratch Godot --headless --path . res://Scenes/Hazard/TsunamiCheck.tscn</code>
/// 1. <b>Its numbers are the file's</b> (<c>Hazards/Tsunami.json</c>): the wave's length, speed, damage share,
///    no-control time, shove and lift, the event's defaults and the storm's timing are read from it, and the art's
///    measures load.
/// 2. <b>Sunset Beach in the real Arena</b>: the wave comes after the event's calm seconds; the warning fades the
///    sky from the MAP's canvas, tints the map, ramps the rumble and turns the wind to blow from the event's side;
///    the wave starts beyond the east edge, runs west across the whole map at its speed and is freed beyond the west
///    edge; its picture's box is its hitbox's, its top the safe line, its bottom the map's bottom edge; its foot
///    stands on the ground it samples (and dips with the shore); a body under the safe line is hit once (on the
///    sand, just under the line, in the sea) and a body above it never; a crab's shove carries the file's distance;
///    the sky and the map come back to the map's own colours; the event is quiet for its cooldown after the wave
///    and comes again after its calm.
/// 3. <b>A trigger tile in a run, and a wave from the west</b>: a map built as a run builds it
///    (<see cref="CombatMapRuntime"/>) with a 1 x 1 trigger tile and a `From: west` event: the tile joins the
///    arena's storm by itself, a fighter stepping on it starts it, the wave comes from the west mirrored (picture,
///    hitbox, shove, wind) and is freed beyond the east edge; the fighter loses the file's share of its max HP,
///    has no control for the file's time and is shoved east.
/// 4. <b>The editor's Playtest</b>: a trigger tile joins its storm with the map's course; the same storm greys and
///    restores the Playtest's own canvas.
/// 5. <b>The legacy arena</b> (no map): its scene's button gets a course across the canvas on the legacy ground.
/// Never awaits a render signal; every wait is bounded. Exits 0 when everything holds.
/// </summary>
public partial class TsunamiCheck : Node
{
    private const int SpeedUp = 8;
    private const float Tick = 1f / 60f;
    private const string SunsetBeach = "res://Maps/vk_sunset_beach.json";

    private readonly List<string> _problems = new();
    private int _checks;
    private readonly List<(Node2D Victim, float Damage, Vector2 Knockback, int Tick)> _hits = new();
    private int _tick;

    public override async void _Ready()
    {
        int tps = Engine.PhysicsTicksPerSecond;
        double scale = Engine.TimeScale;
        Engine.PhysicsTicksPerSecond = tps * SpeedUp;
        Engine.TimeScale = SpeedUp;
        CueBus.HitLanded += OnHit;
        try
        {
            Numbers();
            await ArenaSunsetBeach();
            await TileFromTheWest();
            await PlaytestStorm();
            await LegacyArena();
        }
        catch (Exception e)
        {
            Expect(false, $"the check threw: {e}");
        }
        finally
        {
            CueBus.HitLanded -= OnHit;
            Engine.PhysicsTicksPerSecond = tps;
            Engine.TimeScale = scale;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"TsunamiCheck: OK ({_checks} checks)"
            : $"TsunamiCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    public override void _PhysicsProcess(double delta) => _tick++;

    private void OnHit(HitCue hit)
    {
        if (hit.AttackOwner == CueOwners.Hazard && hit.AttackAction == "tsunami")
            _hits.Add((hit.Victim, hit.Damage, hit.Knockback, _tick));
    }

    private int HitsOn(Node2D body) { int n = 0; foreach (var h in _hits) if (h.Victim == body) n++; return n; }

    // ---------------------------------------------------------------- 1. the numbers

    private void Numbers()
    {
        TsunamiNumbers n = TsunamiNumbers.Load();
        Expect(n != null && n.Id == "Tsunami" && n.Kind == "hazard", "numbers: Hazards/Tsunami.json does not load as the tsunami's file");
        Expect(BalanceRegistry.Hazards.Count == 1 && BalanceRegistry.Hazards[0].Path == TsunamiNumbers.Path,
            "numbers: the tsunami's file has no registry row (BalanceRegistry.Hazards)");
        Expect(EnvironmentEventDefs.TryGet("tsunami", out EnvironmentStormNumbers storm) && ReferenceEquals(storm, n.Storm),
            "numbers: the storm the arena reads is not the file's storm section");
        var problems = new List<string>(n.Validate());
        Expect(problems.Count == 0, "numbers: the file breaks its own rules: " + string.Join("; ", problems));
        TsunamiArt art = TsunamiArt.Load();
        Expect(art.Problem == null && art.Picture != null, $"art: the wave's picture or its measures do not load ({art.Problem})");
        Expect(art.Top.Count >= 3 && art.Top[0].X == 0f && art.Top[^1].X == 1f, "art: the silhouette does not run from the face (u 0) to the end of the wash (u 1)");
        float crest = 1f;
        foreach (Vector2 p in art.Top) crest = Mathf.Min(crest, p.Y);
        Expect(Mathf.IsZeroApprox(crest), $"art: the silhouette's top does not reach the picture's top (v {crest:0.###}): the safe line would not be the wave's top");
        var uniforms = new HashSet<string>();
        foreach (Variant u in WaterFx.SurgeMaterial().Shader.GetShaderUniformList()) uniforms.Add(u.AsGodotDictionary()["name"].AsString());
        Expect(uniforms.Contains("age") && uniforms.Contains("ground_tex") && uniforms.Contains("ground_n"),
            "art: the wave's water shader (WaterFx surge) does not compile or lost its settings");
        GD.Print($"  tsunami  numbers  wave {n.Wave.LengthM} m at {n.Wave.SpeedMps} m/s, {n.Wave.DamageShare:P0} of max HP, {n.Wave.NoControlSec} s, shove {n.Wave.ShoveM} m; " +
                 $"safe line {n.Event.SafeAboveM} m, cooldown {n.Event.CooldownSec} s; storm {n.Storm.WarningSec} s warning");
    }

    // ---------------------------------------------------------------- 2. Sunset Beach in the arena

    private async Task ArenaSunsetBeach()
    {
        const string T = "arena";
        TsunamiNumbers n = TsunamiNumbers.Load();
        MapDocument doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath(SunsetBeach));
        MapEventData e = doc?.Events?.Find(x => x?.Type == "tsunami");
        if (!Expect(e != null && e.Trigger?.CalmSeconds != null, $"{T}: Sunset Beach has no tsunami event with a calm trigger (the premise)")) return;

        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Collection;
        arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(SunsetBeach);
        arena.PreCombatCountdownSeconds = 600f;   // nothing spawns: the calm is the map's, the bodies are the check's
        AddChild(arena);
        try
        {
            MapEventRunner runner = null;
            for (int i = 0; i < 120 && (runner?.Trigger == null || !runner.Trigger.Joined); i++)
            {
                await Ticks(1);
                runner ??= arena.GetNode("World").FindChild("MapEvent_tsunami", true, false) as MapEventRunner;
            }
            if (!Expect(runner?.Trigger != null && runner.Trigger.Joined, $"{T}: the map's tsunami event never joined the arena's storm")) return;
            var env = GetTree().GetFirstNodeInGroup("arena_environment") as ArenaEnvironmentController;
            var canvas = arena.GetNodeOrNull<ColorRect>("Background");
            var world = arena.GetNodeOrNull<Node2D>("World");
            if (!Expect(env != null && canvas != null && world != null, $"{T}: the arena has no environment, canvas or world")) return;
            Vector2 size = arena.AuthoredMapSize;
            float floor = MapDocumentQueries.MainFloorY(doc, size.Y);
            float safe = floor - Units.Px(e.SafeAboveM ?? n.Event.SafeAboveM);
            Color mapCanvas = new(doc.Canvas.Color);
            Expect(runner.Course.Direction < 0f && Near(runner.Course.SafeY, safe, 0.5f) && Near(runner.Course.BottomY, size.Y, 0.5f)
                   && Near(runner.Course.RightX, size.X, 0.5f) && Near(runner.Course.LeftX, 0f, 0.5f),
                $"{T}: the event's course is not the map's (from the east, safe line {safe:0}, bottom {size.Y:0}, across 0..{size.X:0}): {runner.Course}");

            // The bodies. The fighter waits frozen high in the sky (never under the line, never hurt: the calm is
            // counted on it); probes nobody pushes stand where the rule is asked; a crab stands on the sand.
            CharacterController player = arena.PlayerBody;
            BodyPlacement.Teleport(player, new Vector2(Units.Px(30f), safe - Units.Px(6f)));
            player.SetPhysicsProcess(false);
            float hpBefore = ((ICombatTarget)player).CurrentHp;
            CharacterBody2D above = Probe(arena, "AboveTheLine", new Vector2(Units.Px(50f), safe - Units.Px(0.3f)));
            CharacterBody2D under = Probe(arena, "UnderTheLine", new Vector2(Units.Px(33f), safe + Units.Px(0.3f)));
            CharacterBody2D sand = Probe(arena, "OnTheSand", new Vector2(Units.Px(20f), floor));
            CharacterBody2D sea = Probe(arena, "InTheSea", new Vector2(Units.Px(69.5f), floor + Units.Px(3.5f)));
            var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
            arena.Entities.AddChild(crab);
            crab.GlobalPosition = new Vector2(Units.Px(55f), floor - Units.Px(0.6f));
            crab.Init(1);
            crab.SetPhysicsProcess(false);   // it stands: a crab left alone walks west into the campfire and burns

            // The calm: it comes after CalmSeconds without a protagonist hurt.
            int start = _tick;
            bool quietEver = false;
            for (int i = 0; i < Seconds(e.Trigger.CalmSeconds.Value + 3f) && runner.Fired == 0; i++)
            {
                await Ticks(1);
                if (runner.Fired == 0) quietEver |= runner.Quiet;
            }
            float calm = (_tick - start) * Tick;
            Expect(runner.Fired == 1 && Mathf.Abs(calm - e.Trigger.CalmSeconds.Value) < 0.5f && !quietEver,
                $"{T}: the wave must come after {e.Trigger.CalmSeconds} calm seconds (fired {runner.Fired}, after {calm:0.00} s, quiet before it: {quietEver})");
            Expect(Mathf.IsEqualApprox(((ICombatTarget)player).CurrentHp, hpBefore), $"{T}: the fighter was hurt during the calm (the premise)");
            Expect(env.StormUnderWay && !runner.Trigger.Armed, $"{T}: the storm did not rise when the event fired");
            Expect(Mathf.IsEqualApprox(env.WindDirection, -1f), $"{T}: a wave from the east must turn the wind west ({env.WindDirection})");

            // The warning: from the map's canvas toward the storm's sky; the map tinted; the rumble ramping.
            await Ticks(Seconds(n.Storm.WarningSec * 0.5f));
            Color sky = new(n.Storm.SkyColor);
            float t = 0.5f;
            Color expected = mapCanvas.Lerp(sky, t);
            Expect(Dist(canvas.Color, expected) < 0.08f,
                $"{T}: halfway through the warning the sky must be halfway from the map's canvas {mapCanvas.ToHtml(false)} to {n.Storm.SkyColor} (is {canvas.Color.ToHtml(false)}, expected about {expected.ToHtml(false)})");
            Expect(world.Modulate.R < 0.95f && world.Modulate.B < 0.98f, $"{T}: the map is not tinted during the warning ({world.Modulate})");
            ShakeCamera2D cam = ShakeCamera2D.Instance;
            float rumble = cam?.SustainedTrauma ?? -1f;
            float rampAt = n.Storm.ShakeTrauma * Mathf.Clamp(n.Storm.WarningSec * 0.5f / n.Storm.ShakeRampSec, 0f, 1f);
            Expect(cam != null && Mathf.Abs(rumble - rampAt) < 0.05f, $"{T}: the rumble must be ramping ({rumble:0.00}, expected about {rampAt:0.00})");

            // The wave: WarningSec after the fire, beyond the east edge.
            TsunamiHazard wave = null;
            for (int i = 0; i < Seconds(n.Storm.WarningSec + 1f) && wave == null; i++) { await Ticks(1); wave = env.Wave; }
            if (!Expect(wave != null, $"{T}: no wave came after the warning")) return;
            float came = (_tick - start) * Tick - calm;
            Expect(Mathf.Abs(came - n.Storm.WarningSec) < 0.1f, $"{T}: the wave must come {n.Storm.WarningSec} s after the warning began ({came:0.00} s)");
            float startFront = size.X + Units.Px(n.Wave.StartBeyondM);
            Expect(wave.Direction < 0f && Mathf.Abs(wave.FrontX - startFront) <= Units.Px(n.Wave.SpeedMps) * Tick * 2f + 1f,
                $"{T}: the wave must start with its face {n.Wave.StartBeyondM} m beyond the east edge (x {startFront:0}; it is at {wave.FrontX:0}, running {wave.Direction})");
            Expect(Near(wave.Length, Units.Px(n.Wave.LengthM), 0.5f) && Near(wave.Speed, Units.Px(n.Wave.SpeedMps), 0.01f),
                $"{T}: the wave's length and speed are not the file's ({wave.Length:0} px, {wave.Speed:0} px/s)");
            Contract(T, wave, safe, size.Y, -1f);
            float midShake = cam?.SustainedTrauma ?? -1f;
            float rampWave = n.Storm.ShakeTrauma * Mathf.Clamp(n.Storm.WarningSec / n.Storm.ShakeRampSec, 0f, 1f);
            Expect(midShake < n.Storm.ShakeTrauma - 0.05f && midShake >= rampWave - 0.05f,
                $"{T}: when the wave comes the rumble must go on ramping (at {midShake:0.00}, from about {rampWave:0.00} toward {n.Storm.ShakeTrauma})");

            // Its foot stands on the ground it found: the sand, and deeper where the shore goes down into the sea.
            await Ticks(2);
            float? onSand = wave.GroundTopAt(Units.Px(20f));
            Expect(wave.GroundSamples > 0 && onSand.HasValue && Near(onSand.Value, floor, 2f),
                $"{T}: the wave's foot did not find the sand at x 20 m (samples {wave.GroundSamples}, ground {onSand?.ToString("0") ?? "none"}, floor {floor:0})");
            float deepest = floor;
            for (float x = 62f; x <= 69.5f; x += 0.25f) deepest = Mathf.Max(deepest, wave.GroundTopAt(Units.Px(x)) ?? floor);
            Expect(deepest > floor + Units.Px(2f),
                $"{T}: the wave's foot does not go down with the shore between x 62 and 69.5 m (deepest ground {deepest:0}, floor {floor:0})");

            // Its speed, and the crossing: west across the whole map, freed beyond the far edge.
            float f0 = wave.FrontX;
            await Ticks(60);
            if (!IsInstanceValid(wave)) { Expect(false, $"{T}: the wave was freed within a second"); return; }
            float measured = (f0 - wave.FrontX) / (60 * Tick);
            Expect(Near(measured, Units.Px(n.Wave.SpeedMps), Units.Px(0.2f)), $"{T}: the wave runs at {measured / Units.PixelsPerMeter:0.00} m/s, not the file's {n.Wave.SpeedMps}");
            float minFront = wave.FrontX, lastBack = wave.BackX;
            int freedAt = -1, waveStart = _tick;
            bool finished = false;
            wave.Finished += () => finished = true;
            for (int i = 0; i < Seconds(12f) && !finished; i++)
            {
                if (IsInstanceValid(wave) && !wave.IsQueuedForDeletion()) { minFront = Mathf.Min(minFront, wave.FrontX); lastBack = wave.BackX; }
                await Ticks(1);
            }
            freedAt = _tick;
            float freeAt = -Units.Px(n.Wave.FreeBeyondM);
            Expect(finished && minFront < 0f && lastBack <= freeAt + Units.Px(n.Wave.SpeedMps) * Tick * 2f && lastBack >= freeAt - Units.Px(n.Wave.SpeedMps) * Tick * 2f,
                $"{T}: the wave must cross the whole map and be freed with its wash {n.Wave.FreeBeyondM} m beyond the west edge (freed {finished}, its face reached {minFront:0}, its wash last at {lastBack:0}, expected {freeAt:0})");

            // Who it hit: everything under the safe line once, nothing above it.
            Expect(HitsOn(crab) == 1, $"{T}: the crab on the sand must be hit once ({HitsOn(crab)})");
            Expect(_hitProbes.Contains(under) && _hitProbes.Contains(sand) && _hitProbes.Contains(sea),
                $"{T}: a body under the safe line must be hit: just under the line {_hitProbes.Contains(under)}, on the sand {_hitProbes.Contains(sand)}, in the sea {_hitProbes.Contains(sea)}");
            Expect(!_hitProbes.Contains(above), $"{T}: a body 0.3 m above the safe line was hit");
            foreach (var h in _hits)
                if (h.Victim == crab)
                {
                    float v0 = Mathf.Sqrt(2f * crab.ExternalDamping * Units.Px(n.Wave.ShoveM));
                    float carry = h.Knockback.LengthSquared() / (2f * crab.ExternalDamping) / Units.PixelsPerMeter;
                    float lift = Mathf.RadToDeg(Mathf.Atan2(-h.Knockback.Y, Mathf.Abs(h.Knockback.X)));
                    Expect(h.Knockback.X < 0f && Mathf.Abs(carry - n.Wave.ShoveM) < 0.05f && Mathf.Abs(lift - n.Wave.ShoveRiseDeg) < 0.2f,
                        $"{T}: the crab's shove must carry the file's {n.Wave.ShoveM} m west, {n.Wave.ShoveRiseDeg} degrees up (it is {h.Knockback}, {carry:0.00} m, {lift:0.0} degrees; v0 {v0:0})");
                }

            // The restore: the map's own canvas and tint come back.
            for (int i = 0; i < Seconds(n.Storm.RestoreSec + 0.5f) && env.StormUnderWay; i++) await Ticks(1);
            Expect(!env.StormUnderWay && Dist(canvas.Color, mapCanvas) < 0.005f && Dist(world.Modulate, Colors.White) < 0.005f,
                $"{T}: after the storm the sky must be the map's canvas {mapCanvas.ToHtml(false)} again (is {canvas.Color.ToHtml(false)}) and the map untinted ({world.Modulate})");
            Expect(cam == null || Mathf.IsZeroApprox(cam.SustainedTrauma), $"{T}: the rumble outlived the storm ({cam?.SustainedTrauma})");

            // The cooldown: quiet for CooldownSec after the wave left, then the calm again.
            float cooldown = e.CooldownSec ?? n.Event.CooldownSec;
            for (int i = 0; i < Seconds(cooldown + e.Trigger.CalmSeconds.Value + 3f) && runner.Fired < 2; i++)
            {
                await Ticks(1);
                if ((_tick - freedAt) * Tick < cooldown - 0.5f && !runner.Quiet)
                {
                    Expect(false, $"{T}: the event must be quiet for {cooldown} s after its wave ({(_tick - freedAt) * Tick:0.0} s)");
                    break;
                }
            }
            float again = (_tick - freedAt) * Tick;
            Expect(runner.Fired == 2 && Mathf.Abs(again - (cooldown + e.Trigger.CalmSeconds.Value)) < 0.6f,
                $"{T}: the next wave must come {cooldown} s of quiet and {e.Trigger.CalmSeconds} calm seconds after the first was freed (fired {runner.Fired}, after {again:0.0} s)");
            GD.Print($"  tsunami  arena    Sunset Beach: came after {calm:0.0} calm s, crossed {size.X / Units.PixelsPerMeter:0} m west in {(freedAt - waveStart) * Tick + 1f:0.0} s, " +
                     $"hit {_hitProbes.Count} bodies under the line and the crab, none above; restored; again {again:0.0} s after");
        }
        finally
        {
            arena.QueueFree();
            await Ticks(4);
        }
    }

    // ---------------------------------------------------------------- 3. a trigger tile in a run, from the west

    private async Task TileFromTheWest()
    {
        const string T = "tile";
        TsunamiNumbers n = TsunamiNumbers.Load();
        MapDocument doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath(SunsetBeach));
        doc.Events = new List<MapEventData> { new() { Type = "tsunami", From = TsunamiCourse.West, CooldownSec = 20f } };   // no calm, no safe line: the tile and the file's
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        field.Tiles.Add(new PlacedTile { DefId = "hazard.tsunami_trigger", X = 10, Y = 23 });

        var stage = new Node2D { Name = "TileStage" };
        var canvas = new ColorRect { Name = "Background", Color = new Color(doc.Canvas.Color), Size = new Vector2(100f, 100f) };
        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        var entities = new Node2D { Name = "Entities" };
        stage.AddChild(canvas);
        stage.AddChild(world);
        stage.AddChild(hazards);
        stage.AddChild(entities);
        var env = new ArenaEnvironmentController { Name = "Environment", CanvasPath = "../Background", WorldVisualPath = "../World", HazardsPath = "../Hazards", TsunamiTriggerPath = "" };
        stage.AddChild(env);
        AddChild(stage);
        try
        {
            CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
            TsunamiTrigger tile = null;
            for (int i = 0; i < 30 && (tile == null || !tile.Joined); i++)
            {
                await Ticks(1);
                foreach (Node node in hazards.GetChildren()) if (node is TsunamiTrigger t) tile = t;
            }
            if (!Expect(tile != null && tile.Joined && tile.Armed && env.Calm,
                $"{T}: a trigger tile built as a run builds it must join the arena's storm by itself (found {tile != null}, joined {tile?.Joined}, armed {tile?.Armed})")) return;
            float floor = MapDocumentQueries.MainFloorY(doc, build.HeightPx);
            float safe = floor - Units.Px(n.Event.SafeAboveM);
            Expect(tile.Course is TsunamiCourse c && c.Direction > 0f && Near(c.SafeY, safe, 0.5f),
                $"{T}: the tile's wave must come from the map's event's side (west) up to the file's safe line ({tile.Course})");

            // A fighter steps on it.
            await Ticks(Seconds(0.5f));
            Expect(env.Calm && !env.StormUnderWay, $"{T}: the storm rose before anyone stepped on the tile (the premise)");
            var fighter = ResourceLoader.Load<PackedScene>("res://Scenes/Pomegraknight.tscn").Instantiate<CharacterController>();
            fighter.Position = new Vector2(tile.Position.X, floor - Units.Px(1.2f));
            entities.AddChild(fighter);
            for (int i = 0; i < Seconds(1f) && !env.StormUnderWay; i++) await Ticks(1);
            Expect(env.StormUnderWay && !tile.Armed, $"{T}: a fighter on the trigger tile did not start the storm");
            Expect(Mathf.IsEqualApprox(env.WindDirection, 1f), $"{T}: a wave from the west must turn the wind east ({env.WindDirection})");

            TsunamiHazard wave = null;
            for (int i = 0; i < Seconds(n.Storm.WarningSec + 1f) && wave == null; i++) { await Ticks(1); wave = env.Wave; }
            if (!Expect(wave != null, $"{T}: no wave came from the tile's storm")) return;
            float startFront = -Units.Px(n.Wave.StartBeyondM);
            Expect(wave.Direction > 0f && Mathf.Abs(wave.FrontX - startFront) <= Units.Px(n.Wave.SpeedMps) * Tick * 2f + 1f,
                $"{T}: a wave from the west must start with its face {n.Wave.StartBeyondM} m beyond the west edge (x {startFront:0}; it is at {wave.FrontX:0}, running {wave.Direction})");
            Contract(T, wave, safe, build.HeightPx, 1f);

            float maxHp = fighter.MaxHP, hp0 = ((ICombatTarget)fighter).CurrentHp;
            bool finished = false;
            float lastBack = wave.BackX;
            wave.Finished += () => finished = true;
            bool stunnedSeen = false, stunnedLate = false, stunnedEarly = true;
            int hitTick = -1;
            for (int i = 0; i < Seconds(12f) && !finished; i++)
            {
                if (IsInstanceValid(wave) && !wave.IsQueuedForDeletion()) lastBack = wave.BackX;
                await Ticks(1);
                if (hitTick < 0 && HitsOn(fighter) > 0) hitTick = _tick;
                if (hitTick > 0 && IsInstanceValid(fighter))
                {
                    bool stunned = ((IFeedbackBody)fighter).FeedbackState.HasFlag(FeedbackState.Stunned);
                    float since = (_tick - hitTick) * Tick;
                    if (since < 0.1f) stunnedSeen |= stunned;
                    if (since > n.Wave.NoControlSec - 0.25f && since < n.Wave.NoControlSec - 0.1f) stunnedEarly &= stunned;
                    if (since > n.Wave.NoControlSec + 0.25f && since < n.Wave.NoControlSec + 0.5f) stunnedLate |= stunned;
                }
            }
            float freeAt = build.WidthPx + Units.Px(n.Wave.FreeBeyondM);
            Expect(finished && Mathf.Abs(lastBack - freeAt) <= Units.Px(n.Wave.SpeedMps) * Tick * 2f,
                $"{T}: a wave from the west must be freed with its wash {n.Wave.FreeBeyondM} m beyond the east edge (freed {finished}, wash last at {lastBack:0}, expected {freeAt:0})");
            Expect(HitsOn(fighter) == 1, $"{T}: the fighter must be hit once ({HitsOn(fighter)})");
            foreach (var h in _hits)
                if (h.Victim == fighter)
                {
                    Expect(Mathf.Abs(h.Damage - maxHp * n.Wave.DamageShare) < 0.01f,
                        $"{T}: the fighter must lose the file's {n.Wave.DamageShare:P0} of its max HP {maxHp} ({h.Damage:0.##})");
                    float carry = h.Knockback.LengthSquared() / (2f * fighter.ExternalDamping) / Units.PixelsPerMeter;
                    Expect(h.Knockback.X > 0f && h.Knockback.Y < 0f && Mathf.Abs(carry - n.Wave.ShoveM) < 0.05f,
                        $"{T}: a wave from the west must shove the fighter east the file's {n.Wave.ShoveM} m ({h.Knockback}, {carry:0.00} m)");
                }
            Expect(stunnedSeen && stunnedEarly && !stunnedLate,
                $"{T}: the fighter must have no control for the file's {n.Wave.NoControlSec} s (stunned at the hit {stunnedSeen}, still just before {stunnedEarly}, still after {stunnedLate})");
            Expect(hp0 > 0f, $"{T}: the fighter was dead before the wave (the premise)");
            GD.Print($"  tsunami  tile     a trigger tile in a run: joined by itself, started by a fighter, its wave from the west mirrored and freed past the east edge; " +
                     $"the fighter lost {maxHp * n.Wave.DamageShare:0} of {maxHp:0} HP");
        }
        finally
        {
            stage.QueueFree();
            await Ticks(4);
        }
    }

    // ---------------------------------------------------------------- 4. the editor's Playtest

    private async Task PlaytestStorm()
    {
        const string T = "playtest";
        TsunamiNumbers n = TsunamiNumbers.Load();
        MapDocument doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath(SunsetBeach));
        MapDocumentQueries.Battlefield(doc).Tiles.Add(new PlacedTile { DefId = "hazard.tsunami_trigger", X = 60, Y = 23 });   // and a trigger tile
        var playtest = new MapPlaytestController();
        playtest.Initialize(doc);
        AddChild(playtest);
        try
        {
            MapEventRunner runner = null;
            for (int i = 0; i < 60 && (runner?.Trigger == null || !runner.Trigger.Joined); i++)
            {
                await Ticks(1);
                runner ??= playtest.FindChild("MapEvent_tsunami", true, false) as MapEventRunner;
            }
            var canvas = playtest.FindChild("Background", true, false) as ColorRect;
            var env = playtest.FindChild("Environment", true, false) as ArenaEnvironmentController;
            if (!Expect(runner?.Trigger != null && runner.Trigger.Joined && canvas != null && env != null,
                $"{T}: the Playtest has no joined tsunami event, canvas or environment")) return;
            TsunamiTrigger tile = null;
            foreach (Node node in playtest.FindChildren("*", "", true, false))   // a C# class is no Godot type to filter on
                if (node is TsunamiTrigger t && t != runner.Trigger) tile = t;
            Expect(tile != null && tile.Joined && tile.Course is TsunamiCourse tc && tc.Direction < 0f && Near(tc.SafeY, runner.Course.SafeY, 0.5f),
                $"{T}: the Playtest's trigger tile must join its storm with the map's course (found {tile != null}, joined {tile?.Joined}, {tile?.Course})");
            Color authored = canvas.Color;
            Expect(runner.Fire(), $"{T}: the event did not fire");
            await Ticks(Seconds(n.Storm.WarningSec * 0.75f));
            Expect(Dist(canvas.Color, authored) > 0.05f, $"{T}: the warning did not grey the Playtest's sky ({canvas.Color.ToHtml(false)})");
            TsunamiHazard wave = null;
            for (int i = 0; i < Seconds(2f) && wave == null; i++) { await Ticks(1); wave = env.Wave; }
            Expect(wave != null && wave.Direction < 0f, $"{T}: no wave from the east came in the Playtest");
            for (int i = 0; i < Seconds(12f) && env.StormUnderWay; i++) await Ticks(1);
            Expect(!env.StormUnderWay && Dist(canvas.Color, authored) < 0.005f,
                $"{T}: after the storm the Playtest's sky must be its own again ({canvas.Color.ToHtml(false)} vs {authored.ToHtml(false)})");
            for (int i = 0; i < Seconds(n.Storm.CooldownSec + 0.5f) && !runner.Trigger.Armed; i++) await Ticks(1);
            Expect(runner.Trigger.Armed && env.Calm, $"{T}: the trigger is not armed again after the storm's cooldown");
            GD.Print($"  tsunami  playtest its trigger tile joins with the map's course; the storm greys and restores the Playtest's own sky; the triggers re-arm after {n.Storm.CooldownSec} s");
        }
        finally
        {
            playtest.QueueFree();
            await Ticks(4);
        }
    }

    // ---------------------------------------------------------------- 5. the legacy arena's button

    /// <summary>The Arena with no map (the legacy ground): its scene's button is given a course by the arena (east, the
    /// whole canvas, the legacy ground), and its wave starts beyond the canvas's east edge, on that ground.</summary>
    private async Task LegacyArena()
    {
        const string T = "legacy";
        TsunamiNumbers n = TsunamiNumbers.Load();
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Collection;
        arena.DebugCombatMapPath = "";
        arena.PreCombatCountdownSeconds = 600f;
        AddChild(arena);
        try
        {
            await Ticks(6);
            var button = arena.GetNodeOrNull<TsunamiTrigger>("Hazards/TsunamiButton");
            var canvas = arena.GetNodeOrNull<ColorRect>("Background");
            var env = GetTree().GetFirstNodeInGroup("arena_environment") as ArenaEnvironmentController;
            if (!Expect(button != null && canvas != null && env != null && !arena.UsesAuthoredMap, $"{T}: the legacy arena has no button, canvas or storm")) return;
            float right = canvas.Position.X + canvas.Size.X;
            Expect(button.Course is TsunamiCourse c && c.Direction < 0f && Near(c.RightX, right, 0.5f) && Near(c.FloorY, ArenaBuilder.GroundTopY, 0.5f)
                   && Near(c.SafeY, ArenaBuilder.GroundTopY - Units.Px(n.Event.SafeAboveM), 0.5f),
                $"{T}: the button's wave must run from the canvas's east edge on the legacy ground up to the file's safe line ({button.Course})");
            Expect(button.Joined && button.Fire(), $"{T}: the button does not start the storm");
            TsunamiHazard wave = null;
            for (int i = 0; i < Seconds(n.Storm.WarningSec + 1f) && wave == null; i++) { await Ticks(1); wave = env.Wave; }
            Expect(wave != null && Mathf.Abs(wave.FrontX - (right + Units.Px(n.Wave.StartBeyondM))) <= Units.Px(n.Wave.SpeedMps) * Tick * 2f + 1f
                   && Near(wave.GlobalPosition.Y, ArenaBuilder.GroundTopY, 0.5f),
                $"{T}: the legacy wave must start beyond the canvas's east edge on the legacy ground (front {wave?.FrontX:0}, foot {wave?.GlobalPosition.Y:0})");
            GD.Print($"  tsunami  legacy   the legacy arena's button: its wave from beyond the canvas's east edge, on the legacy ground");
        }
        finally
        {
            arena.QueueFree();
            await Ticks(4);
        }
    }

    // ---------------------------------------------------------------- shared

    /// <summary>The picture's box is the hitbox's; its top is the safe line, its bottom the map's bottom edge; the
    /// picture faces the way it runs.</summary>
    private void Contract(string T, TsunamiHazard wave, float safe, float bottom, float dir)
    {
        Rect2 hit = wave.HitBox, pic = wave.PictureBox;
        Expect(wave.Picture != null, $"{T}: the wave has no picture");
        Expect(Near(hit.Position.X, pic.Position.X, 1f) && Near(hit.End.X, pic.End.X, 1f) && Near(hit.Position.Y, pic.Position.Y, 1f) && Near(hit.End.Y, pic.End.Y, 1f),
            $"{T}: the picture's box {pic} must be the hitbox's {hit}");
        Expect(Near(hit.Position.Y, safe, 1f), $"{T}: the wave's top must be the safe line ({hit.Position.Y:0} vs {safe:0})");
        Expect(Near(hit.End.Y, bottom, 1f), $"{T}: the wave must reach down to the map's bottom edge ({hit.End.Y:0} vs {bottom:0})");
        Expect(Near(hit.Size.X, wave.Length, 1f), $"{T}: the hitbox must be the wave's length ({hit.Size.X:0} vs {wave.Length:0})");
        Vector2[] quad = wave.Picture?.Polygon;
        Vector2[] uv = wave.Picture?.UV;
        Expect(quad != null && uv != null && quad.Length == 4 && Mathf.IsZeroApprox(quad[0].X) && Mathf.IsZeroApprox(uv[0].X) && Mathf.Sign(quad[1].X) == -Mathf.Sign(dir) && uv[1].X > 0f,
            $"{T}: the picture's face (u 0) must lead and its wash trail behind the way the wave runs ({dir})");
        float front = wave.FrontX;
        Expect(dir < 0f ? Near(hit.Position.X, front, 1f) : Near(hit.End.X, front, 1f), $"{T}: the hitbox's front is not the wave's face ({hit} vs {front:0})");
    }

    private readonly HashSet<Node> _hitProbes = new();
    private readonly List<int> _probeHits = new();

    /// <summary>A body that only stands: 1 m wide, 2 m tall, its feet at <paramref name="feet"/>; on the Foes layer,
    /// in no group (nothing pushes it). It counts the waves that hit it.</summary>
    private CharacterBody2D Probe(GameManager arena, string name, Vector2 feet)
    {
        var probe = new CharacterBody2D { Name = name, CollisionLayer = 0, CollisionMask = 0 };
        probe.SetCollisionLayerValue(Units.LayerFoes, true);
        probe.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(Units.Px(1f), Units.Px(2f)) }, Position = new Vector2(0f, -Units.Px(1f)) });
        arena.Entities.AddChild(probe);
        probe.GlobalPosition = feet;
        int index = _probeHits.Count;
        _probeHits.Add(0);
        _probeWatch.Add((probe, index));
        return probe;
    }

    private readonly List<(CharacterBody2D Probe, int Index)> _probeWatch = new();
    private readonly HashSet<ulong> _counted = new();

    public override void _Process(double delta)
    {
        // a wave's hit on a probe is asked of the wave (it remembers every body it touched), once per wave and body
        if (GetTree().GetFirstNodeInGroup("arena_environment") is ArenaEnvironmentController env && env.Wave is TsunamiHazard wave)
            foreach ((CharacterBody2D probe, int index) in _probeWatch)
            {
                if (!IsInstanceValid(probe) || !wave.HasHit(probe)) continue;
                ulong key = wave.GetInstanceId() ^ (probe.GetInstanceId() << 1);
                if (!_counted.Add(key)) continue;
                _hitProbes.Add(probe);
                _probeHits[index]++;
            }
    }

    private static int Seconds(float s) => Mathf.CeilToInt(s / Tick);
    private static bool Near(float a, float b, float tol) => Mathf.Abs(a - b) <= tol;
    private static float Dist(Color a, Color b) => Mathf.Max(Mathf.Max(Mathf.Abs(a.R - b.R), Mathf.Abs(a.G - b.G)), Mathf.Abs(a.B - b.B));

    private async Task Ticks(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private bool Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
        return ok;
    }
}
