namespace Fableland.MapCreation.Dev;

using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// Dev tool: pictures of the Kingdom of Horror's four greybox maps (KingdomOfHorrorMaps.gdd §3) for a hand-off.
/// Each map is built as a fight builds it - its Vine Zones dealt (node level 3), its obstacles at foe level 3,
/// the map's clock started so the sprouts grow - with Pomegraknight standing at the spawn for scale, then saved
/// twice: the whole map, and one screen at play zoom on the map's idea.
/// <code>Godot --path . --resolution 1280x720 res://Scenes/MapCreation/KhMapShots.tscn -- --out=/abs/dir</code>
/// Needs a window (it cannot run <c>--headless</c>); run it under a scratch <c>HOME</c>. It quits by itself.
/// </summary>
public partial class KhMapShots : Node2D
{
    private const int SpeedUp = 4;
    private const string HeroScene = "res://Scenes/Pomegraknight.tscn";

    /// <summary>Map id, the h of its bottom edge, and where its play-zoom screen looks (x, h in metres).</summary>
    private static readonly (string Id, float BottomH, Vector2 Idea)[] Maps =
    {
        ("kh_drowned_path", -5f, new Vector2(32f, 7f)),     // the Hollow Giant, the gate's vine in its arch, the boughs over it
        ("kh_hanging_wood", -4f, new Vector2(33f, 12f)),    // the Great Lantern under its bough, the walkways either side
        ("kh_hollow_yard", -5f, new Vector2(21f, 9f)),      // the mechanism dragon on its wall, the tree under its arch
        ("kh_mire_to_gate", -4f, new Vector2(56f, 15f)),    // the Grinning Gate, its vine, the cage and the bridge up to its crown
    };

    private string _out;
    private float _seconds = 8f;
    private Camera2D _camera;

    public override async void _Ready()
    {
        // `--map=Drafts/kh_hollow_yard_redo:-4:33:12` (repeatable) shoots that map instead of the pool's four:
        // its path under res://Maps/ without ".json", the h of its bottom edge, where the play screen looks.
        var asked = new System.Collections.Generic.List<(string Id, float BottomH, Vector2 Idea)>();
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=")) _out = arg["--out=".Length..];
            // `--at=SECONDS`: how long the fight has run when the pictures are taken (8: the sprouts have grown).
            if (arg.StartsWith("--at=") && float.TryParse(arg["--at=".Length..], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float at)) _seconds = Mathf.Max(0.1f, at);
            if (!arg.StartsWith("--map=")) continue;
            string[] f = arg["--map=".Length..].Split(':');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (f.Length == 4 && float.TryParse(f[1], System.Globalization.NumberStyles.Float, inv, out float b)
                && float.TryParse(f[2], System.Globalization.NumberStyles.Float, inv, out float ix)
                && float.TryParse(f[3], System.Globalization.NumberStyles.Float, inv, out float ih))
                asked.Add((f[0], b, new Vector2(ix, ih)));
            else GD.PushError($"KhMapShots: --map=ID:bottomH:x:h, not '{arg}'");
        }
        if (string.IsNullOrEmpty(_out))
        {
            GD.PushError("KhMapShots: pass  -- --out=/absolute/dir");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_out);
        Engine.PhysicsTicksPerSecond *= SpeedUp;
        Engine.TimeScale = SpeedUp;
        _camera = new Camera2D { Zoom = Units.ViewZoomVector };
        AddChild(_camera);
        _camera.MakeCurrent();

        foreach ((string id, float bottomH, Vector2 idea) in asked.Count > 0 ? asked.ToArray() : Maps)
        {
            MapDocument doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath($"res://Maps/{id}.json"));
            if (doc == null) { GD.PushError($"KhMapShots: {id} does not load"); continue; }
            if (!string.IsNullOrEmpty(doc.Canvas?.Color)) RenderingServer.SetDefaultClearColor(new Color(doc.Canvas.Color));
            MapDocument play = RuleResolver.ForPlay(doc, new DetRandom($"shots:{id}"), out _, nodeLevel: 3);

            var world = new Node2D { Name = "World" };
            var hazards = new Node2D { Name = "Hazards" };
            AddChild(world);
            AddChild(hazards);
            CombatMapBuild build = CombatMapRuntime.Build(play, world, hazards, new MapFight(3, new DetRandom($"shots:{id}:fight")));
            Vector2 spawn = build.CharacterSpawns.Count > 0 ? build.CharacterSpawns[0] : new Vector2(build.WidthPx, build.HeightPx) / 2f;
            build.AnchorParallax(spawn);
            if (ResourceLoader.Load<PackedScene>(HeroScene)?.Instantiate() is Node2D hero)
            {
                hero.ProcessMode = ProcessModeEnum.Disabled;   // frozen: only for scale
                hero.Position = spawn - new Vector2(0f, Units.Px(1f));
                world.AddChild(hero);
                if (hero.GetNodeOrNull<Camera2D>("Camera2D") is Camera2D heroCamera) heroCamera.Enabled = false;
                _camera.MakeCurrent();
            }
            build.Motion.Start();
            await Ticks(Mathf.RoundToInt(60f * _seconds));     // eight seconds of the fight, unless told: the sprouts have grown

            float top = bottomH + build.HeightPx / Units.PixelsPerMeter;
            Vector2 size = GetViewportRect().Size;
            float fit = Mathf.Min(size.X / build.WidthPx, size.Y / build.HeightPx) * 0.97f;
            _camera.Zoom = new Vector2(fit, fit);
            string file = id.Replace('/', '_');
            await Shot($"{file}_whole", new Vector2(build.WidthPx, build.HeightPx) / 2f);
            _camera.Zoom = Units.ViewZoomVector;
            await Shot($"{file}_play", new Vector2(Units.Px(idea.X), Units.Px(top - idea.Y)));

            world.QueueFree();
            hazards.QueueFree();
            await Ticks(3);
        }
        GetTree().Quit();
    }

    private async Task Ticks(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task Shot(string name, Vector2 centrePx)
    {
        _camera.GlobalPosition = centrePx;
        _camera.ForceUpdateScroll();
        await Ticks(3);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        string file = Path.Combine(_out, name + ".jpg");
        image.SaveJpg(file, 0.9f);
        GD.Print($"KhMapShots: wrote {file}");
    }
}
