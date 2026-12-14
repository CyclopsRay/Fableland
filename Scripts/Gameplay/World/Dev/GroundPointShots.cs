using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// Pictures of the ground point rule (2026-12-14) for the owner — a WINDOW, never headless (it waits for drawn frames):
///
///     open -g -n -W -a Godot_mono.app --args --path . --resolution 1152x648 res://Scenes/Dev/GroundPointShots.tscn -- --out=DIR --tag=after
///
/// With DBG's collision overlay on, at one framing each, the same moments in the build it runs in (run it on a build
/// from before the rule with `--tag=before` for the other half of each pair):
///   windmill — a fighter set down on the balcony's middle while no sail covers the spot under its feet, then the sails
///              turning: in the gap, and a moment after a sail's cloth reaches the spot under its feet;
///   crown    — a fighter on the ground under the market's tub tree, its crown over its head and not its feet, holding Up
///              for a second.
/// It reads only what both builds have (soft volumes, the feedback state, the overlap rule), so the file can be copied
/// onto an older checkout as it is.
/// </summary>
public partial class GroundPointShots : Node
{
    private const string FighterScene = "res://Scenes/Pomegraknight.tscn";
    private const float Inset = 0.05f * 64f;     // the ground point over the soles (Shared/SoftVolume.json), px
    private string _out, _tag = "after";
    private VirtualPad _pad;
    private Label _label;

    public override void _Process(double delta) => _pad?.StepProcess();
    public override void _PhysicsProcess(double delta) => _pad?.StepPhysics();

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=")) _out = arg.Substring("--out=".Length);
            else if (arg.StartsWith("--tag=")) _tag = arg.Substring("--tag=".Length);
        }
        try
        {
            if (string.IsNullOrEmpty(_out)) throw new Exception("give --out=DIR");
            Directory.CreateDirectory(_out);
            var layer = new CanvasLayer { Layer = 10 };
            _label = new Label { Position = new Vector2(16f, 12f) };
            _label.AddThemeFontSizeOverride("font_size", 18);
            _label.AddThemeColorOverride("font_outline_color", Colors.Black);
            _label.AddThemeConstantOverride("outline_size", 6);
            layer.AddChild(_label);
            AddChild(layer);
            await Windmill();
            await Crown();
        }
        catch (Exception e)
        {
            GD.Print("shots threw: " + e);
        }
        GetTree().Quit();
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Ticks(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private static IEnumerable<Node> Walk(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            yield return child;
            foreach (Node grand in Walk(child)) yield return grand;
        }
    }

    private (Node2D World, CombatMapBuild Build) Map(string id)
    {
        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath("res://Maps/" + id + ".json"), out _);
        var world = new Node2D { Name = "map_" + id };
        var hazards = new Node2D { Name = "hazards_" + id };
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
        if (build.CharacterSpawns.Count > 0) build.AnchorParallax(build.CharacterSpawns[0]);
        return (world, build);
    }

    private CharacterController Fighter(Node2D world, Vector2 soles, Camera2D camera)
    {
        var fighter = ResourceLoader.Load<PackedScene>(FighterScene).Instantiate<CharacterController>();
        world.AddChild(fighter);
        if (fighter.GetNodeOrNull<Camera2D>("Camera2D") is { } own) own.Enabled = false;
        camera.MakeCurrent();
        _pad = new VirtualPad { Facing = 1f };
        fighter.UseControls(_pad);
        fighter.GlobalPosition = soles + new Vector2(0f, -64f - 2f);
        fighter.Velocity = Vector2.Zero;
        return fighter;
    }

    private string State(CharacterController fighter, double clock, string what)
    {
        bool inside = (fighter.FeedbackState & FeedbackState.Submerged) != 0;
        return $"{_tag.ToUpperInvariant()} — {what}\nin a soft volume: {(inside ? "YES" : "no")} · standing: {(fighter.IsOnFloor() ? "yes" : "NO")}" +
               (clock >= 0 ? $" · sails' clock {clock.ToString("0.00", CultureInfo.InvariantCulture)} s" : "");
    }

    private async Task Shot(string name, string text)
    {
        _label.Text = text;
        GetTree().Paused = true;
        for (int f = 0; f < 3; f++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image picture = GetViewport().GetTexture().GetImage();
        string file = Path.Combine(_out, $"{name}_{_tag}.png");
        picture.SavePng(file);
        GD.Print($"shot: {file} :: {text.Replace('\n', ' ')}");
        GetTree().Paused = false;
    }

    // ── the windmill's balcony ─────────────────────────────────────────────────

    private async Task Windmill()
    {
        (Node2D world, CombatMapBuild build) = Map("vk_windmill_hill");
        await Ticks(3);
        List<SoftVolume> sails = Walk(world).OfType<SoftVolume>()
            .Where(v => v.HasMeta(MapObjectPhysics.ObjectMeta) && v.GetMeta(MapObjectPhysics.ObjectMeta).AsString() == "mill/sails").ToList();
        StaticBody2D mill = Walk(world).OfType<StaticBody2D>()
            .First(b => b.HasMeta(MapObjectPhysics.ObjectMeta) && b.GetMeta(MapObjectPhysics.ObjectMeta).AsString() == "mill" && b.GetCollisionLayerValue(Units.LayerPlatform));
        Vector2 hub = sails[0].GlobalPosition;
        float balconyY = 0f;
        foreach (Node child in mill.GetChildren())
            if (child is CollisionShape2D { Shape: SegmentShape2D seg } shape && shape.HasMeta("map_tags") && shape.GetMeta("map_tags").AsString().Contains("balcony"))
                balconyY = (shape.GlobalTransform * seg.A).Y;
        var spot = new Vector2(hub.X, balconyY - Inset);
        // the spot under the feet on the balcony's middle: when is it free, when does a sail's cloth reach it
        double free = -1.0, cover = -1.0;
        bool last = true;
        for (int i = 0; i < 18 * 60 && cover < 0.0; i++)
        {
            double t = i / 60.0;
            build.Motion.SetTime(t);
            bool covered = sails.Any(s => s.Covers(spot));
            if (!covered && last && i > 0) free = t;
            if (covered && !last && free >= 0.0) cover = t;
            last = covered;
        }
        var camera = new Camera2D { Position = hub + new Vector2(0f, Units.Px(2.6f)), Zoom = Vector2.One * 0.85f };
        AddChild(camera);
        var overlay = new Fableland.Debug.CollisionOverlay { Name = "DbgOverlay" };
        AddChild(overlay);
        build.Motion.Stop();
        build.Motion.SetTime(free + 0.3);
        CharacterController fighter = Fighter(world, new Vector2(hub.X, balconyY), camera);
        await Ticks(30);
        overlay.Refresh();
        build.Motion.Start();
        double startAt = free + 0.3;
        int gapTicks = Mathf.RoundToInt((float)(cover - startAt - 0.4) * 60f);
        await Ticks(Math.Max(gapTicks, 1));
        await Frames(2);
        await Shot("windmill_1_gap", State(fighter, build.Motion.Time, "on the balcony's middle; no sail over the spot under its feet"));
        int toTaken = Mathf.RoundToInt((float)(cover + 0.12 - build.Motion.Time) * 60f);
        await Ticks(Math.Max(toTaken, 1));
        await Frames(2);
        await Shot("windmill_2_sail_over_feet", State(fighter, build.Motion.Time, "a moment after the sail's cloth reached the spot under its feet"));
        await Ticks(150);
        await Frames(2);
        await Shot("windmill_3_carried", State(fighter, build.Motion.Time, "2.5 s later: the sail carries it round (nothing pulls it out of the cloth)"));
        build.Motion.Stop();
        fighter.QueueFree();
        overlay.QueueFree();
        camera.QueueFree();
        world.QueueFree();
        _pad = null;
        await Ticks(3);
    }

    // ── a crown over a fighter's head ────────────────────────────────────────────

    private async Task Crown()
    {
        (Node2D world, CombatMapBuild build) = Map("vk_market_day");
        await Ticks(3);
        SoftVolume crown = Walk(world).OfType<SoftVolume>()
            .First(v => v.HasMeta(MapObjectPhysics.ObjectMeta) && v.GetMeta(MapObjectPhysics.ObjectMeta).AsString() == "o16");
        // the ground under the crown: drop a ray from under the crown's middle
        Rect2 box = new(crown.GlobalPosition, Vector2.Zero);
        foreach (Node child in crown.GetChildren())
            if (child is CollisionShape2D { Shape: not null } s)
            {
                Rect2 r = s.Shape.GetRect();
                box = box.Expand(s.GlobalTransform * r.Position).Expand(s.GlobalTransform * r.End);
            }
        float x = box.GetCenter().X + Units.Px(0.5f);
        var query = PhysicsRayQueryParameters2D.Create(new Vector2(x, box.End.Y + 4f), new Vector2(x, box.End.Y + Units.Px(8f)), 1u << (Units.LayerGround - 1));
        var hit = world.GetWorld2D().DirectSpaceState.IntersectRay(query);
        float groundY = hit.Count > 0 ? hit["position"].AsVector2().Y : box.End.Y + Units.Px(1f);
        var camera = new Camera2D { Position = new Vector2(x, groundY - Units.Px(2.5f)), Zoom = Vector2.One * 1.1f };
        AddChild(camera);
        var overlay = new Fableland.Debug.CollisionOverlay { Name = "DbgOverlay" };
        AddChild(overlay);
        CharacterController fighter = Fighter(world, new Vector2(x, groundY), camera);
        await Ticks(40);
        overlay.Refresh();
        await Frames(2);
        await Shot("crown_1_under", State(fighter, -1.0, "on the ground under the tub tree; its crown over its head, not its feet"));
        _pad.Hold(ControlAction.MoveUp);
        await Ticks(60);
        await Frames(2);
        await Shot("crown_2_holding_up", State(fighter, -1.0, "the same fighter after holding Up (swim up) for a second"));
        _pad.ReleaseHolds();
        fighter.QueueFree();
        overlay.QueueFree();
        camera.QueueFree();
        world.QueueFree();
        _pad = null;
        await Ticks(3);
    }
}
