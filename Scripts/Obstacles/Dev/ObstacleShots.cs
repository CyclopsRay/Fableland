namespace Fableland.Obstacles.Dev;

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// Dev tool: pictures of the obstacles in PumpKing's castle as a fight plays it (KingdomOfHorror.gdd §8),
/// for a hand-off. Builds the shipped castle at foe level 6, adds a haunted tree in the wood, starts the
/// map's clock and saves: the gate's vine closed, then cut; the terrace vine with a pumpkin ripening; the
/// tree with one in its crown; the whole castle. Needs a window (it cannot run <c>--headless</c>):
/// <code>Godot --path . --resolution 1280x720 res://Scenes/Obstacles/ObstacleShots.tscn -- --out=/abs/dir</code>
/// Run it under a scratch <c>HOME</c>. It quits by itself.
///
/// With <c>--family</c> it shows the haunted vine's family instead (§5.2a): a Kingdom of Horror map as a
/// fight builds it (its Vine Zones dealt from <c>--seed</c>), and the four plants standing in a row on
/// its ground at <c>--lineup=x,y</c> (metres: the first root and the floor's row) beside a 2 m fighter.
/// It saves the row as sprouts, growing, grown and cut down, and the whole map; <c>--look=x,y</c> adds a
/// picture at the game's zoom centred there (what the zones dealt, a gate's vine):
/// <code>… ObstacleShots.tscn -- --out=/abs/dir --family --map=horror_pumpkings_castle --lineup=12,76 --apart=4.5</code>
/// <code>… ObstacleShots.tscn -- --out=/abs/dir --family --map=kh_mire_to_gate --seed=2 --look=45,22</code>
/// </summary>
public partial class ObstacleShots : Node2D
{
    private const string Castle = "res://Maps/horror_pumpkings_castle.json";
    private const int SpeedUp = 4;
    private string _out;
    private Camera2D _camera;

    public override async void _Ready()
    {
        bool family = false;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=")) _out = arg["--out=".Length..];
            if (arg == "--family") family = true;
        }
        if (family)
        {
            await Family();
            return;
        }
        MapDocument doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath(Castle));
        if (string.IsNullOrEmpty(_out) || doc == null)
        {
            GD.PushError("ObstacleShots: pass  -- --out=/absolute/dir  (and the castle must load)");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_out);
        if (!string.IsNullOrEmpty(doc.Canvas?.Color)) RenderingServer.SetDefaultClearColor(new Color(doc.Canvas.Color));
        Engine.PhysicsTicksPerSecond *= SpeedUp;
        Engine.TimeScale = SpeedUp;

        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards, new MapFight(6, new DetRandom("shots")));
        if (build.CharacterSpawns.Count > 0) build.AnchorParallax(build.CharacterSpawns[0]);
        var tree = new HauntedTree { Name = "WoodTree", Position = new Vector2(Units.Px(10.5f), Units.Px(76f)) };
        tree.Configure(new ObstacleSpec(), 6, new DetRandom("shots:tree"));
        tree.FightOpen = () => build.Motion.Running;
        world.AddChild(tree);
        _camera = new Camera2D { Zoom = Units.ViewZoomVector };
        AddChild(_camera);
        _camera.MakeCurrent();
        build.Motion.Start();

        HauntedVine gate = null, terrace = null;
        await Ticks(5);
        foreach (Node n in GetTree().GetNodesInGroup(HauntedObstacle.Group))
        {
            if (n is HauntedVine v && v.Name.ToString().StartsWith("gate_vine")) gate = v;
            if (n is HauntedVine t && t.Name.ToString().StartsWith("terrace_vine")) terrace = t;
        }

        await Shot("gate_closed", new Vector2(65f, 46f));
        gate?.CutDown();
        await Ticks(20);
        await Shot("gate_cut", new Vector2(65f, 46f));
        while (terrace != null && terrace.Ripening == null && terrace.Age < 20f) await Ticks(1);
        await Ticks(60);
        await Shot("vine_pumpkin", new Vector2(39.5f, 61f));
        while (tree.Ripening == null && tree.Age < 20f) await Ticks(1);
        await Ticks(60);
        await Shot("tree", new Vector2(11f, 70f));
        _camera.Zoom = new Vector2(0.12f, 0.12f);
        await Shot("castle", new Vector2(60f, 42f));
        GetTree().Quit();
    }

    // ── The vine's family, standing in a map (§5.2a) ─────────────────────────────────────
    private const string FighterStill = "res://Assets/Sprites/Protagonists/Pomegraknight/pome_idle/idle1.png";

    private async Task Family()
    {
        string map = "kh_hanging_wood", seed = "0";
        Vector2 lineup = Vector2.Zero;
        bool placed = false;
        float apart = 5f;
        var looks = new List<Vector2>();
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--map=")) map = arg["--map=".Length..];
            if (arg.StartsWith("--seed=")) seed = arg["--seed=".Length..];
            if (arg.StartsWith("--apart=")) apart = float.Parse(arg["--apart=".Length..], CultureInfo.InvariantCulture);
            if (arg.StartsWith("--look="))
            {
                string[] xy = arg["--look=".Length..].Split(',');
                looks.Add(new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture)));
            }
            if (arg.StartsWith("--lineup="))
            {
                string[] xy = arg["--lineup=".Length..].Split(',');
                lineup = new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
                placed = true;
            }
        }
        MapDocument doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath($"res://Maps/{map}.json"));
        if (string.IsNullOrEmpty(_out) || doc == null)
        {
            GD.PushError("ObstacleShots: pass  -- --out=/absolute/dir --family [--map=<id> --lineup=x,y --seed=n]  (and the map must load)");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_out);
        if (!string.IsNullOrEmpty(doc.Canvas?.Color)) RenderingServer.SetDefaultClearColor(new Color(doc.Canvas.Color));
        Engine.PhysicsTicksPerSecond *= SpeedUp;
        Engine.TimeScale = SpeedUp;

        // The map as a fight builds it: its Vine Zones dealt from this seed, as the arena deals them.
        MapDocument play = RuleResolver.ForPlay(doc, new DetRandom("shots:" + seed), out List<ResolvedSpawn> dealt, 3);
        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(play, world, hazards, new MapFight(1, new DetRandom("shots")));
        if (build.CharacterSpawns.Count > 0) build.AnchorParallax(build.CharacterSpawns[0]);
        foreach (ResolvedSpawn spawn in dealt)
            GD.Print($"ObstacleShots: the zones dealt {spawn.DefId} at ({spawn.X}, {spawn.Y})"
                     + (spawn.Object?.Props != null && spawn.Object.Props.TryGetValue(ObstacleSpec.LengthKey, out string l) ? $", {l} m" : ""));

        // The four plants in a row, smallest first, each at the middle of its span, and a 2 m fighter for size.
        var row = new List<HauntedVine>();
        if (placed)
        {
            for (int i = 0; i < HauntedVineFamily.Plants.Count; i++)
            {
                VinePlant plant = HauntedVineFamily.Plants[i];
                ObstacleBodyNumbers span = plant.Numbers.Body;
                var spec = new ObstacleSpec { Direction = GrowDirection.Up, LengthM = (span.MinLengthM + span.MaxLengthM) * 0.5f, ThicknessM = 1f, Speed = GrowthSpeed.Medium };
                HauntedVine body = HauntedVines.For(spec);
                body.Name = "row_" + plant.Id;
                body.Position = new Vector2(Units.Px(lineup.X + apart * i), Units.Px(lineup.Y));
                body.Configure(spec, 1, new DetRandom("shots:" + plant.Id));
                body.FightOpen = () => build.Motion.Running;
                world.AddChild(body);
                row.Add(body);
                GD.Print($"ObstacleShots: {plant.Name}, {spec.LengthM:0.##} m, at x {lineup.X + apart * i:0.#} m");
            }
            if (ResourceLoader.Exists(FighterStill))
            {
                Texture2D still = ResourceLoader.Load<Texture2D>(FighterStill);
                Rect2I used = still.GetImage().GetUsedRect();
                float scale = Units.Px(2f) / used.Size.Y;
                world.AddChild(new Sprite2D
                {
                    Name = "Fighter", Texture = still, Centered = false, Scale = new Vector2(scale, scale),
                    Position = new Vector2(Units.Px(lineup.X - 3f) - (used.Position.X + used.Size.X * 0.5f) * scale, Units.Px(lineup.Y) - used.End.Y * scale),
                });
            }
        }
        _camera = new Camera2D { Zoom = Units.ViewZoomVector };
        AddChild(_camera);
        _camera.MakeCurrent();
        var middle = new Vector2(lineup.X + apart * (HauntedVineFamily.Plants.Count - 1) * 0.5f - 1f, lineup.Y - 7f);
        if (placed)
        {
            await Ticks(5);
            await Shot("family_sprouts", middle);
            build.Motion.Start();
            // Growing: when the tallest is a third of the way up.
            for (int t = 0; t < 60 * 30 && row[^1].GrownPx < row[^1].FullPx * 0.33f; t++) await Ticks(1);
            await Shot("family_growing", middle);
            for (int t = 0; t < 60 * 60 && !row.TrueForAll(b => b.Stage == HauntedObstacle.Phase.Standing); t++) await Ticks(1);
            await Ticks(30);
            await Shot("family_grown", middle);
        }
        else build.Motion.Start();
        // The whole map, once everything the zones dealt has had time to grow.
        await Ticks(60 * 22);
        for (int i = 0; i < looks.Count; i++) await Shot($"family_look{(looks.Count > 1 ? (i + 1).ToString() : "")}", looks[i]);
        Vector2 size = new(doc.Layers.Find(l => l?.Role == MapLayerData.RoleBattlefield)?.GridW ?? 64, doc.Layers.Find(l => l?.Role == MapLayerData.RoleBattlefield)?.GridH ?? 32);
        Vector2 window = GetViewport().GetVisibleRect().Size;
        float fit = Mathf.Min(window.X / Units.Px(size.X), window.Y / Units.Px(size.Y));
        _camera.Zoom = new Vector2(fit, fit);
        await Shot("family_map", size * 0.5f);
        if (placed)
        {
            _camera.Zoom = Units.ViewZoomVector;
            foreach (HauntedVine body in row) body.CutDown();
            await Ticks(20);
            await Shot("family_cut", middle);
        }
        GetTree().Quit();
    }

    private async Task Ticks(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task Shot(string name, Vector2 centreM)
    {
        _camera.GlobalPosition = new Vector2(Units.Px(centreM.X), Units.Px(centreM.Y));
        _camera.ForceUpdateScroll();
        await Ticks(3);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        string file = Path.Combine(_out, name + ".png");
        image.SavePng(file);
        GD.Print($"ObstacleShots: wrote {file}");
    }
}
