namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Map;
using Fableland.Run;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// The Liquid Lab (Liquids.gdd §12, v0.20; the owner: "Build test environment to test if they works"): every liquid
/// on one map (`Maps/Dev/liquid_lab.json`, written by `Tools/realm_maps/build_liquid_lab.py`), still and flowing,
/// in front of the Vanilla Kingdom's generated sea.
///
///     Godot --path . res://Scenes/Liquids/LiquidLab.tscn
///
/// plays it in the real arena (a Collection fight: crabs come, so a foe can be led into the acid). West to east:
/// the tank running over into the pool (flowing and still water), the mire (swamp water, a soft volume), the vat
/// (acid, its spout on a clock: Toxic), the forge (lava) and the cistern (deep water to swim in).
///
///     Godot --path . --fixed-fps 60 res://Scenes/Liquids/LiquidLab.tscn -- --shots=/abs/dir [--only=acid] [--frames=240]
///
/// films each station instead (no arena, the map's own clock running, a fighter dropped in): `&lt;station&gt;_NNNN.png`,
/// every fourth frame, and two wide stills. Needs a window; it quits by itself. Its headless check is
/// `res://Scenes/Liquids/LiquidLabCheck.tscn`.
/// </summary>
public partial class LiquidLab : Node2D
{
    public const string Map = "res://Maps/Dev/liquid_lab.json";
    private const string PlayerScene = "res://Scenes/Pomegraknight.tscn";
    /// <summary>The h of the lab's top edge (its builder's BOTTOM + HEIGHT): a height h is this many metres minus h down.</summary>
    public const float TopH = 22f;

    public static float M(float metres) => Units.Px(metres);
    public static float H(float h) => Units.Px(TopH - h);

    /// <summary>A station: where the camera looks (x, h in metres), how close, and where a fighter is dropped (NaN: none).</summary>
    private readonly record struct Station(string Name, float X, float Hh, float Zoom, float DropX, float DropH);

    private static readonly Station[] Stations =
    {
        new("water", 12f, 1.5f, 1.5f, 14f, 3f),
        new("swamp", 28f, 1f, 1.8f, 28f, 3f),
        new("acid", 41f, 1.5f, 1.5f, 39f, 3f),
        new("lava", 53f, 1.5f, 1.5f, float.NaN, 0f),
        new("cistern", 64f, -1f, 1.5f, 66f, 3f),
    };

    public override async void _Ready()
    {
        string shots = null, only = null;
        int frames = 240;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--shots=")) shots = arg["--shots=".Length..].Trim('"');
            else if (arg.StartsWith("--only=")) only = arg["--only=".Length..];
            else if (arg.StartsWith("--frames=")) int.TryParse(arg["--frames=".Length..], out frames);
        }
        if (shots == null || DisplayServer.GetName() == "headless")
        {
            var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
            arena.DebugMission = MissionType.Collection;
            arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(Map);
            AddChild(arena);
            return;
        }
        try { await Shots(shots, only, frames); }
        catch (Exception e) { GD.PushError("LiquidLab: shots threw: " + e); }
        GetTree().Quit();
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task Shots(string dir, string only, int frames)
    {
        Directory.CreateDirectory(dir);
        InputDefaults.Ensure();
        if (Fableland.Debug.DebugManager.Instance is { } debug) debug.Visible = false;
        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        AddChild(world);
        AddChild(hazards);
        MapDocument doc = CombatMapCatalog.LoadDocument(ProjectSettings.GlobalizePath(Map));
        if (doc == null)
        {
            GD.PushError("LiquidLab: the lab map does not load");
            return;
        }
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards, new MapFight(1, new DetRandom("lab:shots")));
        if (!string.IsNullOrEmpty(doc.Canvas?.Color)) RenderingServer.SetDefaultClearColor(new Color(doc.Canvas.Color));
        Vector2 size = new(build.WidthPx, build.HeightPx);
        Vector2 spawn = build.CharacterSpawns.Count > 0 ? build.CharacterSpawns[0] : size / 2f;
        build.AnchorParallax(spawn);
        var camera = new Camera2D
        {
            Zoom = Units.ViewZoomVector, LimitLeft = 0, LimitTop = 0,
            LimitRight = Mathf.CeilToInt(size.X), LimitBottom = Mathf.CeilToInt(size.Y),
        };
        AddChild(camera);
        camera.MakeCurrent();
        await Ticks(3);
        build.Motion.Start();
        await Ticks(90);                                        // the tank runs over, the first pours start

        int written = 0;
        async Task<bool> Save(string name)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir, name + ".png")) == Error.Ok;
        }

        // two wide stills: the west half and the east half, as the game frames them
        foreach ((string name, float x) in new[] { ("wide_west", 18f), ("wide_east", 54f) })
        {
            if (only != null) break;
            camera.Zoom = Units.ViewZoomVector;
            camera.GlobalPosition = new Vector2(M(x), H(2f));
            camera.ResetSmoothing();
            await Ticks(4);
            if (await Save(name)) written++;
        }

        foreach (Station s in Stations)
        {
            if (only != null && s.Name != only) continue;
            camera.Zoom = Units.ViewZoomVector * s.Zoom;
            camera.GlobalPosition = new Vector2(M(s.X), H(s.Hh));
            camera.ResetSmoothing();
            CharacterController hero = null;
            for (int frame = 0; frame < frames; frame++)
            {
                await Ticks(1);
                if (frame == 40 && !float.IsNaN(s.DropX))
                {
                    hero = ResourceLoader.Load<PackedScene>(PlayerScene).Instantiate<CharacterController>();
                    world.AddChild(hero);
                    var at = new Vector2(M(s.DropX), H(s.DropH));
                    hero.GlobalPosition = at;
                    hero.SetSpawnPoint(at);
                    hero.Invincible = true;
                    hero.ShowDebugRanges = false;
                    hero.QueueRedraw();
                    if (hero.GetNodeOrNull<Camera2D>("Camera2D") is Camera2D own) own.Enabled = false;
                    camera.MakeCurrent();
                }
                if (frame % 4 == 0 && await Save($"{s.Name}_{frame / 4:0000}")) written++;
            }
            if (hero != null)
            {
                hero.QueueFree();
                await Ticks(3);
            }
        }
        GD.Print($"LiquidLab: wrote {written} picture(s) to {dir}");
    }
}
