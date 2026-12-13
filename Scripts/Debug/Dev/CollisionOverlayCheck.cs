using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Editor;
using Fableland.MapCreation.Runtime;
using Fableland.Run;
using Fableland.Shelter;

namespace Fableland.Debug.Dev;

/// <summary>
/// The DBG collision overlay, headless (Docs/DEBUG_MODE.md §13; the owner, 2026-12-13: "When DBG is on, all
/// item in game shows their collision box (different area have different color, we can use the setting in the
/// map creator)").
///
///  1. The table: the overlay's colours are the editor's (its palette's filters say the same), a fighter's and
///     a foe's are its spawn and nest markers', and no two kinds share a colour.
///  2. DBG off: no overlay in the tree, nothing listed, nothing drawn.
///  3. DBG on over a staged map with one of each kind (tiles, objects with tagged colliders, a screen, a
///     fighter, a foe's body, a projectile, a trigger, every form of shape): one entry per collider, each with
///     its kind and colour; a tagged collider has the colour the editor draws that collider in; a body's shape
///     follows it every frame; a freed node leaves at once; a new one arrives by itself; nothing of any
///     collider is changed and a falling body lands as it did; the debug layer hidden hides it; DBG off
///     empties the list at once.
///  4. A real fight on a shipped map: the overlay is the arena's, and lists its ground, platforms, water and
///     bodies. The editor's Playtest: the overlay is the editor's. A shelter's room: its walls.
///
/// With <c>-- --shots=/abs/dir</c> in a window it saves the fight and the Playtest with DBG on, and the staged
/// map (<c>collision_fight.png</c>, <c>collision_playtest.png</c>, <c>collision_staged.png</c>).
///
///     Godot --headless --path . res://Scenes/Dev/CollisionOverlayCheck.tscn      # exit 0 = clean
/// </summary>
public partial class CollisionOverlayCheck : Node
{
    private const int SpeedUp = 4;
    private readonly List<string> _problems = new();
    private int _checks;
    private string _shots;
    private bool _list;

    // the follow probe: a body moved every physics tick, read after the overlay in the same frame
    private Node2D _mover;
    private Vector2 _moverStep;
    private CollisionOverlay.Entry _watched;
    private float _watchError, _watchTravel;
    private Vector2 _watchLast;
    private int _watchFrames;

    public override void _Ready() => CallDeferred(MethodName.Begin);

    public override void _PhysicsProcess(double delta)
    {
        if (_mover != null && IsInstanceValid(_mover)) _mover.GlobalPosition += _moverStep;
    }

    public override void _Process(double delta)
    {
        // Runs after the overlay (its priority is 1000, this node's 2000): what the overlay shows this frame
        // against where the shape is this frame.
        if (_watched == null || !IsInstanceValid(_watched.Node)) return;
        Vector2 at = _watched.Node.GlobalPosition;
        _watchError = Mathf.Max(_watchError, _watched.Transform.Origin.DistanceTo(at));
        if (_watchFrames > 0) _watchTravel += at.DistanceTo(_watchLast);
        _watchLast = at;
        _watchFrames++;
    }

    private async void Begin()
    {
        GetTree().CurrentScene = null;      // each stage below is the scene on show in its turn
        ProcessPriority = 2000;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--shots=", StringComparison.Ordinal)) _shots = arg["--shots=".Length..].Trim('"');
            if (arg == "--list") _list = true;
        }
        if (DisplayServer.GetName() == "headless") _shots = null;
        if (_shots != null) Directory.CreateDirectory(_shots);

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(2);
            SetDebug(false);
            CheckTheTable();
            await CheckOffIsNothing();
            await CheckAStagedMap();
            await CheckARealFight();
            await CheckTheEditorsPlaytest();
            await CheckAShelterRoom();
        }
        catch (Exception e)
        {
            _problems.Add("the check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            SetDebug(false);
        }

        foreach (string p in _problems) GD.Print("FAIL  " + p);
        GD.Print(_problems.Count == 0
            ? $"CollisionOverlayCheck: OK ({_checks} checks)"
            : $"CollisionOverlayCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ── 1. The table ─────────────────────────────────────────────────────────────────

    private void CheckTheTable()
    {
        // The palette's filters hold the §10 colours as words of their own (ObjectFacts, pure data): the
        // overlay's table, which asks MapObjectArt, must say the same for the kinds both name.
        (string Kind, string Filter)[] shared =
        {
            (CollisionOverlay.KindStandable, "standable"), (CollisionOverlay.KindSolid, "solid"), (CollisionOverlay.KindSoft, "soft"),
            (CollisionOverlay.KindWater, "water"), (CollisionOverlay.KindHazard, "hazard"), (CollisionOverlay.KindScreen, "hides"),
            (CollisionOverlay.KindTrigger, "interactive"),
        };
        foreach ((string kind, string filterId) in shared)
        {
            ObjectFactFilter filter = Array.Find(ObjectFacts.Filters, f => f.Id == filterId);
            Expect(filter != null && CollisionOverlay.ColorOf(kind) == new Color(filter.Color),
                $"table: '{kind}' is the editor's colour for it (the palette's '{filterId}' filter is {filter?.Color}, the overlay draws {CollisionOverlay.ColorOf(kind).ToHtml(false)})");
        }
        Expect(CollisionOverlay.ColorOf(CollisionOverlay.KindPlayer) == MapObjectArt.MarkerColor(ObjectMarkers.Spawn)
               && CollisionOverlay.ColorOf(CollisionOverlay.KindFoe) == MapObjectArt.MarkerColor(ObjectMarkers.Nest),
            "table: a fighter's box is the editor's spawn marker's colour, a foe's its nest marker's");
        Expect(CollisionOverlay.Kinds.Count == 11, $"table: eleven kinds ({CollisionOverlay.Kinds.Count})");

        float closest = float.MaxValue;
        string pair = "";
        for (int i = 0; i < CollisionOverlay.Kinds.Count; i++)
        for (int j = i + 1; j < CollisionOverlay.Kinds.Count; j++)
        {
            Color a = CollisionOverlay.Kinds[i].Color, b = CollisionOverlay.Kinds[j].Color;
            float d = new Vector3(a.R - b.R, a.G - b.G, a.B - b.B).Length();
            if (d < closest) { closest = d; pair = CollisionOverlay.Kinds[i].Id + " / " + CollisionOverlay.Kinds[j].Id; }
        }
        Expect(closest > 0.2f, $"table: different areas have different colours (the two closest, {pair}, are {closest:0.00} apart)");

        // A layer's kind, and "none" for a layer that is none.
        Expect(CollisionOverlay.KindOfLayer(Units.LayerPlayer) == CollisionOverlay.KindPlayer
               && CollisionOverlay.KindOfLayer(Units.LayerFoes) == CollisionOverlay.KindFoe
               && CollisionOverlay.KindOfLayer(Units.LayerGround) == CollisionOverlay.KindSolid
               && CollisionOverlay.KindOfLayer(Units.LayerPlatform) == CollisionOverlay.KindStandable
               && CollisionOverlay.KindOfLayer(Units.LayerProjectile) == CollisionOverlay.KindProjectile
               && CollisionOverlay.KindOfLayer(Units.LayerHazard) == CollisionOverlay.KindHazard
               && CollisionOverlay.KindOfLayer(9) == CollisionOverlay.KindOther,
            "table: each of the six collision layers has its kind, and any other layer is 'other'");
        GD.Print($"  table    11 kinds, the editor's seven colours as its palette names them; the closest two ({pair}) {closest:0.00} apart");
    }

    // ── 2. DBG off ───────────────────────────────────────────────────────────────────

    private async Task CheckOffIsNothing()
    {
        Node2D stage = Stage("OffStage");
        stage.AddChild(Body(new StaticBody2D(), Units.LayerGround, new RectangleShape2D { Size = new Vector2(400f, 40f) }, new Vector2(0f, 300f)));
        await Frames(8);
        Expect(DebugManager.Instance != null && !DebugManager.Instance.Enabled, "off: the check's premise, DBG is off");
        Expect(DebugManager.Instance?.Collisions == null && CollisionOverlay.InTree == 0 && Overlays().Count == 0,
            $"off: with DBG off, eight frames into a scene with a collider, there is no overlay (in the tree: {CollisionOverlay.InTree}, found {Overlays().Count})");
        await Free(stage);
        GD.Print("  off      DBG off: no overlay node, so nothing listed and nothing drawn");
    }

    // ── 3. A staged map with one of each kind ────────────────────────────────────────

    private const string TaggedKind = """
        {
          "id": "check.dbg_tagged", "displayName": "DBG check", "realm": "core", "category": "structure",
          "colliders": [
            { "role": "solid", "shape": "rect", "center": [0, -64], "size": [128, 128], "tags": ["rooftop"] },
            { "role": "solid", "shape": "rect", "center": [200, -64], "size": [128, 128], "tags": ["wall"] },
            { "role": "soft", "shape": "rect", "center": [400, -64], "size": [128, 128], "tags": ["crown"] },
            { "role": "soft", "shape": "circle", "center": [600, -64], "radius": 64, "tags": ["water"] },
            { "role": "oneway", "shape": "polyline", "points": [[720, -128], [800, -160], [880, -128]], "tags": ["roof"] },
            { "role": "solid", "shape": "polygon", "points": [[960, 0], [960, -128], [1024, -128], [1024, -64], [1088, -64], [1088, 0]], "tags": ["step"] },
            { "role": "screen", "shape": "rect", "center": [1200, -64], "size": [64, 128], "tags": ["column"] },
            { "role": "soft", "shape": "rect", "center": [1400, -64], "size": [128, 128], "tags": ["crown", "skyCover"] },
            { "role": "hazard", "shape": "rect", "center": [1600, -32], "size": [128, 64], "scene": "res://Scenes/FireHazard.tscn", "tags": ["fire"] }
          ]
        }
        """;

    private async Task CheckAStagedMap()
    {
        float cell = MapGrid.PixelsPerCell;
        ObjectKindRegistry.EnsureLoaded();
        ObjectKindRegistry.Register(ObjectKindJson.Parse(TaggedKind));
        Expect(ObjectKindRegistry.TryGet("check.dbg_tagged", out ObjectKind tagged), "staged: the check's tagged kind is registered");
        if (tagged == null) return;

        // The map: a floor of ground tiles, a platform, a bush, a sea, a freeze pit; the tagged object.
        MapDocument doc = MapDocument.CreateNew("DBG overlay check");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        field.GridW = 60;
        field.GridH = 30;
        for (int x = 0; x < 60; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.stone", X = x, Y = 24 });
        field.Tiles.Add(new PlacedTile { DefId = "platform.wood", X = 4, Y = 18 });
        field.Tiles.Add(new PlacedTile { DefId = "softvolume.bush1x1", X = 9, Y = 23 });
        field.Tiles.Add(new PlacedTile { DefId = "softvolume.ln_water", X = 40, Y = 6 });
        field.Tiles.Add(new PlacedTile { DefId = "hazard.freezepit", X = 12, Y = 22 });
        field.Objects = new List<PlacedObject> { new() { Id = "t1", Kind = "check.dbg_tagged", X = 14f * cell, Y = 16f * cell } };

        Node2D stage = Stage("StagedMap");
        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        stage.AddChild(world);
        stage.AddChild(hazards);
        CombatMapRuntime.Build(doc, world, hazards);

        // What a map does not hold: bodies, a projectile, a trigger, and the forms of shape a map never builds.
        float floor = 24f * cell;
        var fighter = ResourceLoader.Load<PackedScene>("res://Scenes/Pomegraknight.tscn").Instantiate<CharacterController>();
        fighter.ShowDebugRanges = false;
        stage.AddChild(fighter);
        fighter.GlobalPosition = new Vector2(3f * cell, floor - cell);
        var foe = (CharacterBody2D)Body(new CharacterBody2D(), Units.LayerFoes, new CapsuleShape2D { Radius = 28f, Height = 110f }, new Vector2(30f * cell, floor - 60f));
        var projectile = (Area2D)Body(new Area2D(), Units.LayerProjectile, new CircleShape2D { Radius = 16f }, new Vector2(32f * cell, floor - 200f));
        var trigger = (Area2D)Body(new Area2D { CollisionMask = 1 }, 0, new RectangleShape2D { Size = new Vector2(96f, 96f) }, new Vector2(34f * cell, floor - 48f));
        var sensor = (Area2D)Body(new Area2D { CollisionMask = 3, Monitorable = false }, 0, new RectangleShape2D { Size = new Vector2(60f * cell, 30f * cell) }, new Vector2(30f * cell, 15f * cell));
        var hitTarget = (Area2D)Body(new Area2D(), Units.LayerFoes, new CircleShape2D { Radius = 24f }, new Vector2(36f * cell, floor - 40f));
        var ramp = (StaticBody2D)Body(new StaticBody2D(), Units.LayerGround,
            new ConcavePolygonShape2D { Segments = new[] { new Vector2(-64f, 0f), new Vector2(64f, -64f), new Vector2(64f, -64f), new Vector2(128f, -64f) } }, new Vector2(20f * cell, floor));
        var rail = (StaticBody2D)Body(new StaticBody2D(), Units.LayerPlatform, new SegmentShape2D { A = new Vector2(-64f, 0f), B = new Vector2(64f, 0f) }, new Vector2(24f * cell, floor - 128f));
        rail.GetChild<CollisionShape2D>(0).OneWayCollision = true;
        var lift = (AnimatableBody2D)Body(new AnimatableBody2D { SyncToPhysics = false }, Units.LayerPlatform, new RectangleShape2D { Size = new Vector2(128f, 16f) }, new Vector2(27f * cell, floor - 200f));
        var letGo = (StaticBody2D)Body(new StaticBody2D(), 0, new RectangleShape2D { Size = new Vector2(128f, 32f) }, new Vector2(38f * cell, floor - 200f));
        letGo.GetChild<CollisionShape2D>(0).OneWayCollision = true;
        var asleep = (StaticBody2D)Body(new StaticBody2D(), Units.LayerGround, new RectangleShape2D { Size = new Vector2(64f, 64f) }, new Vector2(7f * cell, floor - 300f));
        asleep.GetChild<CollisionShape2D>(0).Disabled = true;
        var lShape = new StaticBody2D { Name = "LShape", Position = new Vector2(46f * cell, floor), CollisionLayer = 0, CollisionMask = 0 };
        lShape.SetCollisionLayerValue(Units.LayerGround, true);
        var lPolygon = new CollisionPolygon2D { Polygon = new[] { new Vector2(0f, 0f), new Vector2(0f, -128f), new Vector2(64f, -128f), new Vector2(64f, -64f), new Vector2(128f, -64f), new Vector2(128f, 0f) } };
        lShape.AddChild(lPolygon);
        // a static body as the engine makes one: on layer 1, which is the Player's only by its number
        var plain = new StaticBody2D { Name = "DefaultLayer", Position = new Vector2(52f * cell, floor - 300f) };
        plain.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(48f, 48f) } });
        var orphanHost = new Node2D { Name = "NoOwner", Position = new Vector2(50f * cell, floor - 300f) };
        var orphan = new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(48f, 48f) } };
        orphanHost.AddChild(orphan);
        // a pooled projectile at rest, as Pixolotl's bubbles wait: hidden, not watching, not to be watched, switched off
        var pooled = (Area2D)Body(new Area2D { CollisionMask = 2, Monitoring = false, Monitorable = false, Visible = false, ProcessMode = ProcessModeEnum.Disabled },
            Units.LayerProjectile, new CircleShape2D { Radius = 20f }, Vector2.Zero);
        foreach (Node node in new Node[] { foe, projectile, trigger, sensor, hitTarget, ramp, rail, lift, letGo, asleep, lShape, orphanHost, pooled, plain }) stage.AddChild(node);
        await Ticks(4);

        // What every collider is before DBG looks at it, and how a body falls.
        List<Node2D> expected = Colliders();
        Dictionary<ulong, string> before = Fingerprint(expected);
        Vector2 dropOff = await Drop(stage, new Vector2(17f * cell, floor - 6f * cell));

        SetDebug(true);
        CollisionOverlay overlay = await OverlayOver(stage);
        Expect(overlay != null, "staged: DBG on puts an overlay over the scene on show");
        if (overlay == null) { await Free(stage); return; }
        overlay.Refresh();

        // One entry per collider.
        expected = Colliders();
        var listed = new HashSet<Node>();
        int twice = 0;
        foreach (CollisionOverlay.Entry e in overlay.Entries) if (!listed.Add(e.Node)) twice++;
        int missing = 0;
        foreach (Node2D node in expected) if (!listed.Contains(node)) missing++;
        Expect(expected.Count >= 80 && overlay.Entries.Count == expected.Count && twice == 0 && missing == 0,
            $"staged: one entry per collider ({expected.Count} colliders in the tree, {overlay.Entries.Count} entries, {twice} listed twice, {missing} missing)");
        Expect(overlay.EntryOf(stage) == null && overlay.EntryOf(fighter) == null && overlay.EntryOf(null) == null,
            "staged: a node that is no shape has no entry");

        // Each has its kind, and the colour the table gives that kind.
        int offTable = 0;
        foreach (CollisionOverlay.Entry e in overlay.Entries)
            if (e.Color != CollisionOverlay.ColorOf(e.Kind) || e.Color == Colors.Magenta) offTable++;
        Expect(offTable == 0, $"staged: every entry's colour is its kind's in the table ({offTable} are not)");

        void Is(Node shape, string kind, string form, bool active, bool moves, string what)
        {
            CollisionOverlay.Entry e = overlay.EntryOf(shape);
            Expect(e != null && e.Kind == kind && e.Form == form && e.Active == active && e.Moves == moves,
                $"staged: {what} is {kind}, a {form}, {(active ? "live" : "off")}, {(moves ? "followed" : "still")} " +
                (e == null ? "(not listed)" : $"(listed as {e.Kind}, {e.Form}, {(e.Active ? "live" : "off")}, {(e.Moves ? "followed" : "still")})"));
        }
        Node Shape(Node owner) => owner == null ? null : First<CollisionShape2D>(owner);

        // the map's tiles
        Node groundTile = null, platformTile = null, bush = null, sea = null, pit = null;
        foreach (Node child in world.GetNode("AuthoredMapPhysics").GetChildren())
        {
            if (child is StaticBody2D body && body.Name.ToString().StartsWith("Ground", StringComparison.Ordinal)) groundTile ??= body;
            if (child is StaticBody2D plat && plat.Name.ToString().StartsWith("Platform", StringComparison.Ordinal)) platformTile ??= plat;
            if (child is SoftVolume volume && !volume.HasMeta(MapObjectPhysics.ObjectMeta))
            {
                if (volume.MediumKind == "water") sea ??= volume; else bush ??= volume;
            }
        }
        foreach (Node child in hazards.GetChildren()) if (child is Hazard hazard && !hazard.HasMeta(MapObjectPhysics.ObjectMeta)) pit ??= hazard;
        Is(Shape(groundTile), CollisionOverlay.KindSolid, "rect", true, false, "a ground tile");
        Is(Shape(platformTile), CollisionOverlay.KindStandable, "rect", true, false, "a platform tile");
        Is(Shape(bush), CollisionOverlay.KindSoft, "rect", true, true, "a bush tile");
        Is(Shape(sea), CollisionOverlay.KindWater, "rect", true, true, "a sea tile (its tuning says water, it carries no tag)");
        Is(Shape(pit), CollisionOverlay.KindHazard, "rect", true, true, "a freeze pit");
        // bodies, a projectile, triggers
        Is(Shape(fighter), CollisionOverlay.KindPlayer, "rect", true, true, "the fighter's body");
        Is(Shape(foe), CollisionOverlay.KindFoe, "capsule", true, true, "a foe's body");
        Is(Shape(hitTarget), CollisionOverlay.KindFoe, "circle", true, true, "an area on the Foes layer (a thing to hit)");
        Is(Shape(projectile), CollisionOverlay.KindProjectile, "circle", true, true, "a projectile");
        Is(Shape(trigger), CollisionOverlay.KindTrigger, "rect", true, true, "an area that only senses");
        Is(Shape(sensor), CollisionOverlay.KindTrigger, "rect", true, true, "a map-wide sensing area");
        // forms and states
        Is(Shape(ramp), CollisionOverlay.KindSolid, "concave", true, false, "a ramp of segments");
        Is(Shape(rail), CollisionOverlay.KindStandable, "segment", true, false, "a one-way rail");
        Is(Shape(lift), CollisionOverlay.KindStandable, "rect", true, true, "a moving platform");
        Is(Shape(letGo), CollisionOverlay.KindStandable, "rect", false, false, "a one-way on no layer (a cloud that let go)");
        Is(Shape(asleep), CollisionOverlay.KindSolid, "rect", false, false, "a ground shape switched off");
        Is(lPolygon, CollisionOverlay.KindSolid, "polygon", true, false, "a CollisionPolygon2D on ground");
        Is(orphan, CollisionOverlay.KindOther, "rect", false, true, "a shape with no owner");
        Is(Shape(plain), CollisionOverlay.KindOther, "rect", true, false, "a static body left on the engine's default layer 1 (no fighter)");
        Expect(groundTile is StaticBody2D { CollisionLayer: 5 }, $"staged: the premise, a ground tile is on layers 1 and 3 as the map builds it ({(groundTile as StaticBody2D)?.CollisionLayer}): layer 1 on a static body is not read as the Player's");
        Expect(overlay.EntryOf(Shape(pooled)) == null, "staged: a pooled projectile at rest (hidden, taking no part in physics) is put away: not listed");

        // The tagged object: each node built from a collider has the colour the EDITOR draws that collider in
        // (ObjectKindPicture.OverlayColor on the kind's own collider), found by the tags the builder left on it.
        int tagChecks = 0, screens = 0, skyZones = 0;
        var kindsByTag = new Dictionary<string, string>();
        foreach (SampledCollider c in ObjectKindRegistry.GeometryOf(tagged).Colliders)
        {
            string tags = string.Join(",", c.Tags);
            Color editor = ObjectKindPicture.OverlayColor(c);
            int found = 0;
            foreach (CollisionOverlay.Entry e in overlay.Entries)
            {
                bool sameRole = c.Role switch
                {
                    ColliderRoles.Solid or ColliderRoles.OneWay => e.Owner is StaticBody2D,
                    ColliderRoles.Soft => e.Owner is SoftVolume,
                    ColliderRoles.Hazard => e.Owner is Hazard,
                    ColliderRoles.Screen => e.Node is MapHidingZone,
                    _ => false,
                };
                if (!sameRole) continue;
                bool ofObject = (e.Owner ?? e.Node).HasMeta(MapObjectPhysics.ObjectMeta);
                if (!ofObject) continue;
                // a hazard and a screen carry no tags: there is one of each in this object
                if (c.Role is ColliderRoles.Hazard or ColliderRoles.Screen ? e.Tags.Length > 0 : e.Tags != tags) continue;
                found++;
                kindsByTag[tags] = e.Kind;
                Expect(e.Color == editor, $"staged: the {c.Role} tagged '{tags}' is drawn in the editor's colour for it ({editor.ToHtml(false)}; the overlay has {e.Color.ToHtml(false)}, kind {e.Kind})");
                tagChecks++;
            }
            Expect(found >= 1, $"staged: the {c.Role} tagged '{tags}' was built and is listed ({found} shapes)");
        }
        string K(string tags) => kindsByTag.TryGetValue(tags, out string kind) ? kind : "(none)";
        Expect(K("rooftop") == CollisionOverlay.KindStandable && K("wall") == CollisionOverlay.KindSolid,
            $"staged: a solid tagged rooftop is standable, as the editor shows it; a solid tagged wall is solid ({K("rooftop")}, {K("wall")})");
        Expect(K("crown") == CollisionOverlay.KindSoft && K("water") == CollisionOverlay.KindWater,
            $"staged: a soft collider tagged crown is soft, one tagged water is water ({K("crown")}, {K("water")})");
        Expect(K("roof") == CollisionOverlay.KindStandable && K("step") == CollisionOverlay.KindSolid && K("fire") == CollisionOverlay.KindHazard && K("column") == CollisionOverlay.KindScreen,
            $"staged: a one-way is standable, a solid polygon tagged step is solid, a hazard is a hazard, a screen is a screen ({K("roof")}, {K("step")}, {K("fire")}, {K("column")})");
        foreach (CollisionOverlay.Entry e in overlay.Entries)
            if (e.Node is MapHidingZone zone) { if (zone.SkyOnly) skyZones++; else screens++; }
        Expect(screens == 1 && skyZones == 0, $"staged: the screen is listed once; sky cover is its soft crown, not a second shape ({screens} screens, {skyZones} sky covers)");

        // Where each is drawn is where it is.
        float worst = 0f;
        foreach (CollisionOverlay.Entry e in overlay.Entries) worst = Mathf.Max(worst, Apart(e.Transform, e.Node.GlobalTransform));
        Expect(worst < 0.01f, $"staged: every shape is drawn where it is (the worst is {worst:0.000} px off)");

        // What is drawn: every listed shape, the still ones and the movers apart.
        await Frames(3);
        int still = 0, movers = 0;
        foreach (CollisionOverlay.Entry e in overlay.Entries) { if (e.Moves) movers++; else still++; }
        Expect(overlay.DrawnStill == still && overlay.DrawnMoving == movers,
            $"staged: every listed shape is drawn ({overlay.DrawnStill} of {still} still, {overlay.DrawnMoving} of {movers} moving)");
        await Shot("collision_staged");

        // A body's shape follows it, every frame, and only the movers are drawn again for it.
        int stillPasses = overlay.StillPasses, movingPasses = overlay.MovingPasses, refreshes = overlay.Refreshes;
        Watch(overlay.EntryOf(Shape(foe)), foe, new Vector2(6f, 0f));
        await Ticks(40);
        await Frames(2);
        (float error, float travel, int frames) = Unwatch();
        Expect(travel > Units.Px(2f) && frames >= 5 && error < 0.01f,
            $"staged: a body's shape follows it every frame (over {frames} frames it went {travel / Units.PixelsPerMeter:0.0} m; its box was at most {error:0.000} px behind)");
        Expect(overlay.MovingPasses - movingPasses >= 5 && overlay.StillPasses == stillPasses,
            $"staged: while only a body moves, the movers are drawn again ({overlay.MovingPasses - movingPasses} passes in {frames} frames, {overlay.Refreshes - refreshes} lists) and the still shapes are not ({overlay.StillPasses - stillPasses} passes)");
        Watch(overlay.EntryOf(Shape(lift)), lift, new Vector2(0f, -3f));
        await Ticks(30);
        await Frames(2);
        (error, travel, frames) = Unwatch();
        Expect(travel > Units.Px(0.5f) && error < 0.01f, $"staged: a moving platform's shape follows it ({travel / Units.PixelsPerMeter:0.0} m, {error:0.000} px behind)");

        // A freed node leaves at once; one out of the tree by the next list; a new one arrives by itself.
        int count = overlay.Entries.Count;
        Node gone = Shape(projectile);
        projectile.QueueFree();
        await Frames(3);
        Expect(overlay.EntryOf(gone) == null && overlay.Entries.Count == count - 1,
            $"staged: a freed node leaves the list within three frames ({count} entries before, {overlay.Entries.Count} after)");
        Node parted = Shape(hitTarget);
        stage.RemoveChild(hitTarget);
        bool left = await UntilReal(() => overlay.EntryOf(parted) == null, 3.0);
        Expect(left && overlay.Entries.Count == count - 2, $"staged: a node taken out of the tree leaves by the next list ({overlay.Entries.Count} entries)");
        hitTarget.Free();
        // A collider that arrives asks for a list of its own: it does not wait for the quarter second. The
        // premise is held by the clock: the arrival's gap since the last list has passed, the next is not due.
        bool between = false;
        for (int attempt = 0; attempt < 5 && !between; attempt++)
        {
            overlay.Refresh();
            ulong listedAt = Time.GetTicksMsec();
            await UntilReal(() => Time.GetTicksMsec() >= listedAt + CollisionOverlay.ArrivalGapMs + 15, 1.0);
            between = Time.GetTicksMsec() < listedAt + CollisionOverlay.RefreshMs - 80;
        }
        Expect(between, "staged: the premise, a moment between two lists with the arrival's gap behind it");
        int early = overlay.EarlyLists, lists = overlay.Refreshes;
        var late = (StaticBody2D)Body(new StaticBody2D(), Units.LayerGround, new RectangleShape2D { Size = new Vector2(64f, 64f) }, new Vector2(54f * cell, floor - 300f));
        stage.AddChild(late);
        await Frames(3);
        Expect(overlay.EntryOf(Shape(late))?.Kind == CollisionOverlay.KindSolid && overlay.Entries.Count == count - 1 && overlay.EarlyLists == early + 1,
            $"staged: a collider made later is listed within three frames, by a list its arrival asked for ({overlay.EarlyLists - early} early lists, {overlay.Refreshes - lists} lists, {overlay.Entries.Count} entries)");
        pooled.Visible = true;
        pooled.ProcessMode = ProcessModeEnum.Inherit;
        pooled.Monitoring = true;
        pooled.Monitorable = true;
        pooled.Position = new Vector2(33f * cell, floor - 260f);
        bool rented = await UntilReal(() => overlay.EntryOf(Shape(pooled)) is { Kind: CollisionOverlay.KindProjectile, Active: true }, 3.0);
        Expect(rented && overlay.Entries.Count == count, "staged: the pooled projectile, once sent out, is listed as a projectile");
        pooled.Free();
        await Frames(3);

        // It reads; it changes nothing. (The check's own moves are put back first.)
        late.Free();
        await Ticks(3);
        Dictionary<ulong, string> after = Fingerprint(Colliders());
        int compared = 0, changed = 0;
        string firstChange = "";
        foreach ((ulong id, string was) in before)
        {
            if (!after.TryGetValue(id, out string now)) continue;       // the two the check itself took away
            compared++;
            if (now == was) continue;
            changed++;
            if (firstChange.Length == 0) firstChange = $"{was} became {now}";
        }
        Expect(compared == before.Count - 2 && changed == 0,
            $"staged: no collider's layers, mask, switches, shape or place changed while the overlay watched ({compared} of {before.Count} compared, {changed} changed: {firstChange})");
        Vector2 dropOn = await Drop(stage, new Vector2(17f * cell, floor - 6f * cell));
        Expect(dropOff.DistanceTo(dropOn) < 0.001f && Mathf.Abs(dropOn.Y - (floor - 32f)) < 2f,
            $"staged: a body dropped with DBG on comes to rest where it did with DBG off ({dropOff} off, {dropOn} on)");

        // The debug layer hidden (a capture tool's "the frames are of the game") hides the overlay too.
        DebugManager.Instance.Visible = false;
        await Frames(3);
        Expect(DebugManager.Instance.Collisions == null && CollisionOverlay.InTree == 0, "staged: with the debug layer hidden there is no overlay");
        DebugManager.Instance.Visible = true;
        overlay = await OverlayOver(stage);
        Expect(overlay != null && overlay.Entries.Count == count - 2, $"staged: the layer shown again, the overlay is back with its list ({overlay?.Entries.Count})");

        // DBG off: the list empties at once, the node goes with the frame.
        SetDebug(false);
        Expect(DebugManager.Instance.Collisions == null && overlay != null && overlay.Entries.Count == 0,
            $"staged: DBG off empties the list at once ({overlay?.Entries.Count} entries left)");
        await Frames(3);
        Expect(CollisionOverlay.InTree == 0 && Overlays().Count == 0, "staged: three frames after DBG off no overlay is left in the tree");

        GD.Print($"  staged   {count} colliders, one entry each, kind and colour by the table; {tagChecks} tagged shapes in the editor's colours; a body's box {error:0.000} px behind at worst; freed, parted and new nodes kept up with; nothing changed, a drop lands the same; DBG off clears it");
        await Free(stage);
    }

    // ── 4. A real fight, the editor's Playtest, a shelter's room ──────────────────────

    private async Task CheckARealFight()
    {
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Slaughter;
        arena.DebugNodeLevel = 1;
        arena.DebugFoeLevel = 1;
        arena.DebugCombatMapPath = ProjectSettings.GlobalizePath("res://Maps/vk_harbour_quay.json");
        arena.PreCombatCountdownSeconds = 0.2f;
        GetTree().Root.AddChild(arena);
        GetTree().CurrentScene = arena;
        await Until(() => arena.Spawner != null && arena.Spawner.SpawnGateOpen, 60 * SpeedUp * 4);
        CharacterController player = arena.PlayerBody;
        player?.SetInvincible("check", true);
        bool foes = await Until(() => Foes(arena) > 0, 60 * SpeedUp * 12);
        Expect(player != null && foes, $"fight: the premise, a fighter and a foe on the harbour quay ({Foes(arena)} foes)");

        SetDebug(true);
        CollisionOverlay overlay = await OverlayOver(arena);
        Expect(overlay != null && overlay.GetParent() == arena, "fight: the overlay is the arena's own child");
        if (overlay == null) { await Free(arena); return; }
        var clock = Stopwatch.StartNew();
        overlay.Refresh();
        double refreshMs = clock.Elapsed.TotalMilliseconds;

        List<Node2D> expected = Colliders();
        Expect(overlay.Entries.Count == expected.Count && expected.Count > 50, $"fight: one entry per collider of the fight ({expected.Count} colliders, {overlay.Entries.Count} entries)");
        Expect(overlay.CountOf(CollisionOverlay.KindSolid) >= 10 && overlay.CountOf(CollisionOverlay.KindStandable) >= 5,
            $"fight: the map's ground and its platforms are listed ({overlay.CountOf(CollisionOverlay.KindSolid)} solid, {overlay.CountOf(CollisionOverlay.KindStandable)} standable)");
        Expect(overlay.CountOf(CollisionOverlay.KindWater) >= 1, $"fight: the harbour's water is listed ({overlay.CountOf(CollisionOverlay.KindWater)})");
        CollisionOverlay.Entry own = player == null ? null : overlay.EntryOf(First<CollisionShape2D>(player));
        Expect(own != null && own.Kind == CollisionOverlay.KindPlayer && own.Active, $"fight: the fighter's body is listed as the player's ({own?.Kind})");
        int foeBodies = 0;
        foreach (CollisionOverlay.Entry e in overlay.Entries)
            if (e.Kind == CollisionOverlay.KindFoe && e.Owner is BaseFoe) foeBodies++;
        Expect(foeBodies >= 1, $"fight: a foe's body is listed as a foe's ({foeBodies})");
        int unformed = 0;
        foreach (CollisionOverlay.Entry e in overlay.Entries) if (e.Form is null or "none") unformed++;
        Expect(unformed == 0, $"fight: every collider of a real map has a form the overlay draws ({unformed} have none)");

        // Follow the fighter for real: it is walked by the check, the overlay keeps its box on it.
        if (own != null)
        {
            Watch(own, player, new Vector2(4f, 0f));
            await Frames(30);
            (float error, float travel, int frames) = Unwatch();
            Expect(travel > Units.Px(1f) && error < 0.01f, $"fight: the fighter's box follows the fighter ({travel / Units.PixelsPerMeter:0.0} m in {frames} frames, {error:0.000} px behind)");
        }

        // What it costs: a list, and a frame between two lists.
        int anchorsMoving = 0;
        var owners = new HashSet<Node>();
        foreach (CollisionOverlay.Entry e in overlay.Entries) if (e.Moves && owners.Add(e.Owner ?? e.Node)) anchorsMoving++;
        await Frames(4);
        await Shot("collision_fight");
        List(overlay, "fight");
        GD.Print($"  fight    vk_harbour_quay, Slaughter: {overlay.Summary()}; a list takes {refreshMs:0.00} ms (four a second), a frame asks {anchorsMoving} owners where they are");

        SetDebug(false);
        await Free(arena);
    }

    private async Task CheckTheEditorsPlaytest()
    {
        string user = ProjectSettings.GlobalizePath("user://");
        bool scratch = !user.Contains("/Library/Application Support/Godot/app_userdata/Fableland") || OS.GetEnvironment("HOME").Contains("scratch");
        Expect(scratch, "playtest: the check opens the editor on a map it writes to user://maps_1m: run it under a scratch HOME");
        if (!scratch) return;
        MapDocument demo = MapJson.Load(ProjectSettings.GlobalizePath("res://Maps/Dev/objects_demo.json"), out _);
        Expect(demo != null, "playtest: the demo map loads");
        if (demo == null) return;
        demo.Id = "collision_overlay_check";
        string saved = UserMapStore.SavePath(user, demo.Id);
        MapJson.Save(demo, saved);
        try
        {
            EditorLaunch.MapId = demo.Id;
            var editor = ResourceLoader.Load<PackedScene>("res://Scenes/MapCreation/MapEditor.tscn").Instantiate<MapEditor>();
            GetTree().Root.AddChild(editor);
            GetTree().CurrentScene = editor;
            await Frames(4);

            // The editor alone has no collider: DBG on shows nothing over it.
            SetDebug(true);
            CollisionOverlay overlay = await OverlayOver(editor);
            Expect(overlay != null && overlay.GetParent() == editor, "playtest: the overlay is the editor's own child");
            if (overlay == null) { await Free(editor); return; }
            overlay.Refresh();
            Expect(overlay.Entries.Count == 0, $"playtest: the editor itself has no collider to show ({overlay.Entries.Count})");

            typeof(MapEditor).GetMethod("EnterPreview", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(editor, null);
            await Ticks(6);
            await Frames(2);
            overlay = await OverlayOver(editor);
            overlay?.Refresh();
            List<Node2D> expected = Colliders();
            Expect(overlay != null && overlay.Entries.Count == expected.Count && expected.Count > 20,
                $"playtest: one entry per collider of the map being played ({expected.Count} colliders, {overlay?.Entries.Count} entries)");
            if (overlay != null)
            {
                Expect(overlay.CountOf(CollisionOverlay.KindSolid) >= 1 && overlay.CountOf(CollisionOverlay.KindStandable) >= 5
                       && overlay.CountOf(CollisionOverlay.KindWater) >= 1 && overlay.CountOf(CollisionOverlay.KindSoft) >= 1
                       && overlay.CountOf(CollisionOverlay.KindScreen) == 1 && overlay.CountOf(CollisionOverlay.KindPlayer) >= 1,
                    $"playtest: the demo's ground, one-ways, water, crowns, its column and Pomegraknight are listed ({overlay.Summary()})");
                await Frames(6);
                await Shot("collision_playtest");
                List(overlay, "playtest");
                GD.Print($"  playtest objects_demo in the editor's Playtest: {overlay.Summary()}");
            }

            typeof(MapEditor).GetMethod("ExitPreview", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(editor, null);
            bool emptied = overlay != null && await UntilReal(() => overlay.Entries.Count == 0, 3.0);
            Expect(emptied, $"playtest: back in the editor the list is empty again ({overlay?.Entries.Count})");
            SetDebug(false);
            await Free(editor);
        }
        finally
        {
            EditorLaunch.MapId = null;
            if (File.Exists(saved)) File.Delete(saved);
        }
    }

    private async Task CheckAShelterRoom()
    {
        ShelterRoom room = ShelterRoom.Build(ShelterTable.Default, Colors.White, ShelterKind.Hub);
        GetTree().Root.AddChild(room);
        GetTree().CurrentScene = room;
        await Ticks(2);
        SetDebug(true);
        CollisionOverlay overlay = await OverlayOver(room);
        overlay?.Refresh();
        Expect(overlay != null && overlay.Entries.Count == 4 && overlay.CountOf(CollisionOverlay.KindSolid) == 4,
            $"shelter: a room's floor, walls and ceiling are four solids ({overlay?.Summary()})");
        GD.Print($"  shelter  a room: {overlay?.Summary()}");
        SetDebug(false);
        await Free(room);
    }

    // ── helpers ──────────────────────────────────────────────────────────────────────

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<bool> Until(Func<bool> done, int maxTicks)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    /// <summary>Waits on frames for something paced in real time (the overlay's list): at most this long.</summary>
    private async Task<bool> UntilReal(Func<bool> done, double seconds)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000.0);
        for (int i = 0; i < 200000 && Time.GetTicksMsec() < end; i++)
        {
            if (done()) return true;
            await Frames(1);
        }
        return done();
    }

    /// <summary>Debug mode on or off, as its button turns it.</summary>
    private static void SetDebug(bool on)
    {
        DebugManager debug = DebugManager.Instance;
        if (debug == null || debug.Enabled == on) return;
        foreach (Node child in debug.GetChildren())
            if (child is Button button && button.Text.StartsWith("DBG", StringComparison.Ordinal))
            {
                button.EmitSignal(BaseButton.SignalName.Pressed);
                return;
            }
    }

    /// <summary>A stage that is the scene on show.</summary>
    private Node2D Stage(string name)
    {
        var stage = new Node2D { Name = name };
        GetTree().Root.AddChild(stage);
        GetTree().CurrentScene = stage;
        return stage;
    }

    private async Task Free(Node scene)
    {
        if (GetTree().CurrentScene == scene) GetTree().CurrentScene = null;
        scene.QueueFree();
        await Frames(3);
    }

    /// <summary>A body or an area on one layer (0: none) with one shape.</summary>
    private static CollisionObject2D Body(CollisionObject2D body, int layer, Shape2D shape, Vector2 at)
    {
        body.Position = at;
        body.CollisionLayer = 0;
        if (body is not Area2D) body.CollisionMask = 0;
        if (layer > 0) body.SetCollisionLayerValue(layer, true);
        body.AddChild(new CollisionShape2D { Shape = shape });
        return body;
    }

    private static T First<T>(Node under) where T : Node
    {
        foreach (Node child in under.GetChildren()) if (child is T found) return found;
        return null;
    }

    /// <summary>The overlay over <paramref name="scene"/>, with a list made: waits a few frames for it.</summary>
    private async Task<CollisionOverlay> OverlayOver(Node scene)
    {
        for (int i = 0; i < 12; i++)
        {
            CollisionOverlay overlay = DebugManager.Instance?.Collisions;
            if (overlay != null && overlay.GetParent() == scene && overlay.Refreshes > 0) return overlay;
            await Frames(1);
        }
        return null;
    }

    /// <summary>Every overlay node in the tree, found by walking it.</summary>
    private List<CollisionOverlay> Overlays()
    {
        var found = new List<CollisionOverlay>();
        void Walk(Node node)
        {
            if (node is CollisionOverlay overlay && !overlay.IsQueuedForDeletion()) found.Add(overlay);
            foreach (Node child in node.GetChildren()) Walk(child);
        }
        Walk(GetTree().Root);
        return found;
    }

    /// <summary>Every collider in play, by a walk of the check's own: shape nodes, polygon nodes, screens.
    /// Not in play: a thing put away, which is hidden and takes no part in physics (a pooled bubble at rest).</summary>
    private List<Node2D> Colliders()
    {
        var found = new List<Node2D>();
        void Walk(Node node)
        {
            if ((node is CollisionShape2D or CollisionPolygon2D && !PutAway(node.GetParent())) || node is MapHidingZone { SkyOnly: false })
                found.Add((Node2D)node);
            foreach (Node child in node.GetChildren()) Walk(child);
        }
        Walk(GetTree().Root);
        return found;
    }

    private static bool PutAway(Node owner)
    {
        if (owner is not CollisionObject2D body || body.IsVisibleInTree()) return false;
        if (body.ProcessMode == ProcessModeEnum.Disabled) return true;
        if (body.CollisionLayer == 0 && body.CollisionMask == 0) return true;
        return body is Area2D area && !(area.Monitoring && area.CollisionMask != 0) && !(area.Monitorable && area.CollisionLayer != 0);
    }

    /// <summary>What physics reads of each collider, by node: its owner's layers and mask, its switches, its
    /// shape and the shape's size, and — for what nothing moves — its place.</summary>
    private static Dictionary<ulong, string> Fingerprint(List<Node2D> colliders)
    {
        var prints = new Dictionary<ulong, string>();
        foreach (Node2D node in colliders)
        {
            var owner = node.GetParent() as CollisionObject2D;
            string own = node switch
            {
                CollisionShape2D s => $"{s.Disabled}/{s.OneWayCollision}/{s.Shape?.GetInstanceId()}/{s.Shape?.GetRect()}",
                CollisionPolygon2D p => $"{p.Disabled}/{p.OneWayCollision}/{p.Polygon.Length}",
                _ => "zone",
            };
            bool still = owner is StaticBody2D and not AnimatableBody2D;
            Transform2D t = node.GlobalTransform;
            string place = still ? $"{t.Origin.X:0.00},{t.Origin.Y:0.00},{t.X.X:0.000},{t.Y.Y:0.000}" : "moves";
            prints[node.GetInstanceId()] = $"{node.Name}|{owner?.CollisionLayer}|{owner?.CollisionMask}|{own}|{place}";
        }
        return prints;
    }

    private static float Apart(Transform2D a, Transform2D b) =>
        Mathf.Max(a.Origin.DistanceTo(b.Origin), Mathf.Max(a.X.DistanceTo(b.X), a.Y.DistanceTo(b.Y)));

    /// <summary>Drops a box from <paramref name="from"/> and says where it rests two game seconds later.</summary>
    private async Task<Vector2> Drop(Node2D stage, Vector2 from)
    {
        var box = new RigidBody2D { Position = from, CollisionLayer = 0, CollisionMask = 0, GravityScale = 1f };
        box.SetCollisionMaskValue(Units.LayerGround, true);
        box.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(64f, 64f) } });
        stage.AddChild(box);
        await Ticks(120);
        Vector2 rest = box.GlobalPosition;
        box.Free();
        await Ticks(2);
        return rest;
    }

    private void Watch(CollisionOverlay.Entry entry, Node2D mover, Vector2 step)
    {
        _watchError = 0f;
        _watchTravel = 0f;
        _watchFrames = 0;
        _watched = entry;
        _mover = mover;
        _moverStep = step;
    }

    private (float Error, float Travel, int Frames) Unwatch()
    {
        _mover = null;
        _watched = null;
        return (_watchError, _watchTravel, _watchFrames);
    }

    /// <summary>With <c>-- --list</c>: every entry that is not plain ground or a platform, by its owner's path.</summary>
    private void List(CollisionOverlay overlay, string where)
    {
        if (!_list) return;
        foreach (CollisionOverlay.Entry e in overlay.Entries)
        {
            if (e.Active && e.Kind is CollisionOverlay.KindSolid or CollisionOverlay.KindStandable) continue;
            Node owner = e.Owner ?? e.Node;
            GD.Print($"    {where}: {e.Kind,-10} {e.Form,-8} {(e.Active ? "live" : "off "),-4} {(e.Moves ? "followed" : "still   ")} at {e.Transform.Origin / Units.PixelsPerMeter:0.0} m  {owner.GetType().Name} {owner.GetPath()}  [{e.Tags}]");
        }
    }

    private static int Foes(Node arena)
    {
        int n = 0;
        foreach (Node node in arena.GetTree().GetNodesInGroup("foe"))
            if (node is BaseFoe foe && !foe.IsQueuedForDeletion() && arena.IsAncestorOf(foe)) n++;
        return n;
    }

    private async Task Shot(string name)
    {
        if (_shots == null) return;
        for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        image.SavePng(Path.Combine(_shots, name + ".png"));
    }
}
