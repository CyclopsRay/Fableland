namespace Fableland.Obstacles.Dev;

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
/// </summary>
public partial class ObstacleShots : Node2D
{
    private const string Castle = "res://Maps/horror_pumpkings_castle.json";
    private const int SpeedUp = 4;
    private string _out;
    private Camera2D _camera;

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--out=")) _out = arg["--out=".Length..];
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
