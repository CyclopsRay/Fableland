namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Debug;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>Windowed developer capture. Pass -- --out=/absolute/directory. See Docs/WulinMaps/README.md.</summary>
public partial class WulinShots : Node2D
{
    private readonly Camera2D _camera = new() { Zoom = Units.ViewZoomVector };
    private string _folder;
    private Button _toggle;
    private static readonly Color Ink = new("122333"), Footing = new("57ffac"),
        Walker = new("c72f37"), Flyer = new("553ac1");

    public override async void _Ready()
    {
        try
        {
            foreach (string arg in OS.GetCmdlineUserArgs())
                if (arg.StartsWith("--out=")) _folder = arg[6..];
            if (!OS.IsDebugBuild() || !Path.IsPathRooted(_folder))
                throw new ArgumentException("Use a debug build with -- --out=/absolute/directory");
            Directory.CreateDirectory(_folder);
            foreach (Node child in DebugManager.Instance.GetChildren())
                if (child is Button button && button.Text == "DBG") _toggle = button;
            AddChild(_camera);
            _camera.MakeCurrent();
            GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.Viewport;
            GetWindow().ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore;
            await Capture("S1", "bm_wangyue_lou");
            await Capture("L1", "bm_yinzhu_ge");
            await Capture("H1", "bm_huaisong_guan");
            GetTree().Quit();
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }

    private async Task Capture(string code, string id)
    {
        var doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath($"res://Maps/{id}.json"));
        var play = RuleResolver.ForPlay(doc, new DetRandom($"shots:{id}"), out _, nodeLevel: 3);
        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        AddChild(world);
        AddChild(hazards);
        var build = CombatMapRuntime.Build(play, world, hazards, new MapFight(3, new DetRandom($"shots:{id}:fight")));
        var spawn = build.CharacterSpawns[0];
        build.AnchorParallax(spawn);
        var hero = GD.Load<PackedScene>("res://Scenes/Pomegraknight.tscn").Instantiate<Node2D>();
        hero.ProcessMode = ProcessModeEnum.Disabled;
        hero.Position = spawn;
        world.AddChild(hero);
        if (hero.GetNodeOrNull<Camera2D>("Camera2D") is Camera2D cam) cam.Enabled = false;
        _camera.MakeCurrent();
        build.Motion.Start();
        var size = new Vector2(build.WidthPx, build.HeightPx);
        DebugManager.Instance.Hide();
        GetWindow().ContentScaleSize = new Vector2I(1152, 648);
        if (code == "S1")
        {
            // The arch's crown is at 24 m; the east frame shows the court's white gables and the willow.
            await Save("BM-play-S1-crossing", new Vector2(Units.Px(24), size.Y-Units.Px(10.125f)));
            await Save("BM-play-S1-bank", new Vector2(Units.Px(18), size.Y-Units.Px(14)));
            await Save("BM-play-S1-top", new Vector2(Units.Px(18), Units.Px(10.125f)));
            await Save("BM-play-S1-east", new Vector2(size.X-Units.Px(18), size.Y-Units.Px(14)));
        }
        if (code == "L1")
        {
            await Save("BM-play-L1-crag", new Vector2(size.X/2, size.Y-Units.Px(15.5f)));
            await Save("BM-play-L1-spire", new Vector2(size.X/2, Units.Px(16)));
        }
        // The normal sky follows a single screen. Frame just its artwork for a full-height view.
        // All other layers, including every physics object, keep their game transforms.
        GetWindow().ContentScaleSize = (Vector2I)(size * Units.ViewZoom);
        foreach (var layer in build.ParallaxLayers)
        {
            if (layer.Name != "Sky") continue;
            layer.SetProcess(false);
            layer.Position = Vector2.Zero;
            Rect2 bounds = default;
            foreach (Sprite2D sprite in layer.FindChildren("*", "Sprite2D", true, false))
            {
                var rect = sprite.GlobalTransform * sprite.GetRect();
                bounds = bounds.HasArea() ? bounds.Merge(rect) : rect;
            }
            if (!bounds.HasArea()) throw new InvalidOperationException($"Empty sky on {id}");
            var fit = size / bounds.Size;
            layer.Scale = Vector2.One * Mathf.Max(fit.X, fit.Y);
            // Keep the moon on the east side and the falls on the west side.
            float anchorX = code == "S1" ? 0.92f : code == "H1" ? 0f : 0.5f;
            layer.Position = -bounds.Position * layer.Scale + (size - bounds.Size * layer.Scale) * new Vector2(anchorX, 0.5f);
        }
        await Save($"BM-full-{code}", size/2);
        DebugManager.Instance.Show();
        _toggle.EmitSignal(BaseButton.SignalName.Pressed);
        await Settle();
        // Leave the map unobstructed. Park the debug controls over the bottom apron.
        DebugManager.Instance.SetProcess(false);
        int column = 0;
        foreach (Node child in DebugManager.Instance.GetChildren())
            if (child is Button button && button.Visible)
                button.Position = new Vector2(12 + column++ * 64, GetWindow().ContentScaleSize.Y - 62);
        var dbg = DebugManager.Instance.Collisions;
        if (dbg == null || dbg.DrawnStill == 0) throw new InvalidOperationException($"DBG unavailable on {id}");
        GD.Print($"WulinShots {id}: {dbg.Entries.Count} shapes, {dbg.DrawnStill} static, {build.EnemySpawns.Count} nests");
        var overlay = new CanvasLayer { Layer = 1 };
        var marks = new Node2D();
        overlay.AddChild(marks);
        AddChild(overlay);
        marks.Draw += () => Mark(marks, dbg, build);
        await Save($"BM-dbg-{code}", size/2, true);
        _toggle.EmitSignal(BaseButton.SignalName.Pressed);
        DebugManager.Instance.SetProcess(true);
        overlay.QueueFree();
        world.QueueFree();
        hazards.QueueFree();
        await Settle();
    }

    private void Mark(Node2D on, CollisionOverlay dbg, CombatMapBuild build)
    {
        var view = GetViewport().CanvasTransform;
        void Edge(Vector2 a, Vector2 b)
        {
            on.DrawLine(view * a, view * b, Ink, 7f, true);
            on.DrawLine(view * a, view * b, Footing, 4f, true);
        }
        // Make the soft boundaries readable even against green ink.
        foreach (var e in dbg.Entries)
        {
            if (!e.Active || e.Kind != CollisionOverlay.KindSoft || e.Closed == null) continue;
            var outline = Array.ConvertAll(e.Closed, p => view * (e.Transform * p));
            on.DrawPolyline(outline, Ink, 4f, true);
            on.DrawPolyline(outline, new Color("ffd55c"), 2.25f, true);
        }
        // Terrain in these three maps consists of aligned rectangles. Only
        // highlight an exposed upper edge. DBG still draws all the buried cells.
        var bottoms = new HashSet<Vector2>();
        foreach (var e in dbg.Entries)
            if (e.Active && e.Kind == CollisionOverlay.KindSolid && e.Form == "rect")
                bottoms.Add((e.Transform * new Vector2(0, e.A.Y/2)).Round());
        foreach (var e in dbg.Entries)
        {
            if (!e.Active || e.LeftOut) continue;
            if (e.Kind == CollisionOverlay.KindStandable && e.Form == "segment")
                Edge(e.Transform * e.A, e.Transform * e.B);
            if (e.Kind == CollisionOverlay.KindSolid && e.Form == "rect"
                && !bottoms.Contains((e.Transform * new Vector2(0, -e.A.Y/2)).Round()))
                Edge(e.Transform * (-e.A/2), e.Transform * (new Vector2(e.A.X, -e.A.Y)/2));
        }
        int ground = 0, air = 0;
        foreach (var nest in build.EnemySpawns)
        {
            bool fly = nest.Foe == "gull";
            string label = fly ? $"F{++air}" : $"G{++ground}";
            Vector2 at = view * nest.Position;
            var color = fly ? Flyer : Walker;
            on.DrawCircle(at, 8, Ink);
            on.DrawCircle(at, 6, Colors.White);
            on.DrawCircle(at, 4, color);
            Vector2 tag = at - new Vector2(0, 26);
            on.DrawRect(new Rect2(tag.X-20, tag.Y-13, 40, 26), Colors.White);
            on.DrawRect(new Rect2(tag.X-18, tag.Y-11, 36, 22), color);
            on.DrawString(ThemeDB.FallbackFont, tag - new Vector2(18,-6), label, HorizontalAlignment.Center, 36, 16, Colors.White);
        }
    }

    private async Task Settle()
    {
        for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    private async Task Save(string name, Vector2 centre, bool debug = false)
    {
        _camera.GlobalPosition = centre;
        _camera.ForceUpdateScroll();
        await Settle();
        using var image = GetViewport().GetTexture().GetImage();
        var file = Path.Combine(_folder, name);
        Error err = debug ? image.SavePng(file + ".png") : image.SaveJpg(file + ".jpg", 0.94f);
        if (err != Error.Ok) throw new IOException($"Write failed {file}: {err}");
        GD.Print($"WulinShots {file} {image.GetSize()}");
    }
}
