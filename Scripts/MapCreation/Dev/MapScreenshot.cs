namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// Dev tool: renders built-in combat maps to PNG through the REAL runtime path
/// (<see cref="CombatMapRuntime"/>, the same builder a run uses) so a map's look can be
/// reviewed — and regressions in art, parallax or draw order caught — without playing to it.
/// `Tools/render_map_preview.py` is the fast offline approximation; this is the ground truth.
///
///     Godot --path . res://Scenes/MapCreation/MapScreenshot.tscn -- --out=/abs/dir [--map=wulin] [--deal=seed1,seed2]
///
/// For each map it saves `&lt;map&gt;_spawn.png` (the opening screen, with Pomegraknight standing
/// at the spawn for scale and contrast) and `_mid` / `_high` / `_far` views that exercise
/// camera parallax. Needs a real window (it cannot run `--headless`); it quits by itself.
///
/// `--film=N` also films the opening screen: N frames, every `--every=K`th saved as
/// `&lt;map&gt;_film_0001.png` … (a map's living parts: its water, its clouds). Run it with Godot's
/// `--fixed-fps 60`, so a frame is a sixtieth of a second whatever a save costs (caveat v0.15.6).
/// With `--pan` the film's camera travels the map's floor from west to east (the foreground's parallax);
/// `--from=far` films another of the views instead of the opening screen. `--hero=x,y` stands the protagonist
/// at that place instead of the spawn (metres from the battlefield's top left: a body in a map's water).
/// `--drain` swaps every piece of the map's art to one plain grey material, as a whole-map look does
/// (`MapVisualBuilder.Restyle`: the VOID): what a map shows when its own effects are taken away.
/// `--walk=east` (or `west`) lets the protagonist LIVE through the film and walk that way on the map's own
/// collision, the camera with it: how a body stands on the ground it is drawn on (a slope, a step, a turned cart).
/// </summary>
public partial class MapScreenshot : Node2D
{
    private const string CharacterScene = "res://Scenes/Pomegraknight.tscn";

    public override async void _Ready()
    {
        string outDir = null, only = null, deal = null;
        _film = 0;
        _every = 4;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=")) outDir = arg.Substring("--out=".Length);
            else if (arg.StartsWith("--map=")) only = arg.Substring("--map=".Length);
            else if (arg.StartsWith("--deal=")) deal = arg.Substring("--deal=".Length);
            else if (arg.StartsWith("--film=")) int.TryParse(arg.Substring("--film=".Length), out _film);
            else if (arg.StartsWith("--every=")) int.TryParse(arg.Substring("--every=".Length), out _every);
            else if (arg == "--pan") _pan = true;
            else if (arg.StartsWith("--from=")) _from = arg.Substring("--from=".Length);
            else if (arg == "--drain") _drain = true;
            else if (arg.StartsWith("--walk=")) _walk = arg.Substring("--walk=".Length) == "west" ? -1 : 1;
            else if (arg.StartsWith("--hero="))
            {
                string[] at = arg.Substring("--hero=".Length).Split(',');
                if (at.Length == 2 && float.TryParse(at[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hx)
                    && float.TryParse(at[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hy))
                    _hero = new Vector2(hx, hy) * MapGrid.PixelsPerCell;
            }
        }
        if (string.IsNullOrWhiteSpace(outDir))
        {
            GD.PushError("MapScreenshot: pass an output directory:  -- --out=/absolute/dir");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(outDir);

        string[] paths = Directory.GetFiles(ProjectSettings.GlobalizePath("res://Maps"), "*.json");
        Array.Sort(paths, StringComparer.Ordinal);
        int shots = 0;
        foreach (string path in paths)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (only != null && !name.Contains(only)) continue;
            MapDocument doc = MapJson.Load(path, out _);
            if (doc == null) continue;
            // --deal=<seed>: the map's rule zones dealt as a fight deals them (MapCreation.gdd §6);
            // several seeds, comma-separated, give a picture each (<map>_<seed>_<view>.png).
            if (deal != null)
            {
                foreach (string seed in deal.Split(','))
                    shots += await Capture(Fableland.MapCreation.Data.RuleResolver.ForPlay(doc, new Fableland.Map.DetRandom(seed), out _), name + "_" + seed, outDir);
                continue;
            }
            shots += await Capture(doc, name, outDir);
        }

        GD.Print($"MapScreenshot: wrote {shots} image(s) to {outDir}");
        GetTree().Quit();
    }

    private int _film, _every = 4;
    private bool _pan;
    private string _from;
    private bool _drain;
    private Vector2? _hero;
    private int _walk;
    private readonly VirtualPad _pad = new();

    // the walker's pad is stepped here, once per loop, before the body that reads it (a parent runs first)
    public override void _Process(double delta) => _pad.StepProcess();

    public override void _PhysicsProcess(double delta) => _pad.StepPhysics();

    private async System.Threading.Tasks.Task<int> Capture(MapDocument doc, string name, string outDir)
    {
        foreach (Node child in GetChildren()) child.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        var canvas = new ColorRect { Name = "Canvas", MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(canvas);
        AddChild(world);
        AddChild(hazards);

        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
        Vector2 size = new(build.WidthPx, build.HeightPx);
        canvas.Position = -size;
        canvas.Size = size * 3f;
        try { canvas.Color = new Color(doc.Canvas?.Color ?? "#87CEEB"); } catch { canvas.Color = Colors.Black; }

        Vector2 spawn = build.CharacterSpawns.Count > 0 ? build.CharacterSpawns[0] : size * 0.5f;
        build.AnchorParallax(spawn);
        if (_drain)
            MapVisualBuilder.Restyle(build.ParallaxLayers, new ShaderMaterial
            {
                Shader = new Shader { Code = "shader_type canvas_item; void fragment() { COLOR.rgb = vec3(dot(COLOR.rgb, vec3(0.299, 0.587, 0.114))); }" },
            });

        var camera = new Camera2D
        {
            Zoom = Units.ViewZoomVector,
            LimitLeft = 0, LimitTop = 0,
            LimitRight = Mathf.CeilToInt(size.X), LimitBottom = Mathf.CeilToInt(size.Y),
        };
        AddChild(camera);
        camera.MakeCurrent();

        // The protagonist, frozen, purely as a scale and contrast reference (alive in a film with --walk).
        Node2D walker = null;
        if (ResourceLoader.Load<PackedScene>(CharacterScene)?.Instantiate() is Node2D hero)
        {
            walker = hero;
            hero.ProcessMode = ProcessModeEnum.Disabled;
            hero.Position = _hero ?? spawn;
            AddChild(hero);
            if (hero.GetNodeOrNull<Camera2D>("Camera2D") is Camera2D heroCamera) heroCamera.Enabled = false;
            camera.MakeCurrent();
        }

        var views = new List<(string Tag, Vector2 At)>
        {
            ("spawn", spawn),
            ("mid", new Vector2(size.X * 0.5f, size.Y * 0.62f)),
            ("high", new Vector2(size.X * 0.5f, size.Y * 0.25f)),
            ("far", new Vector2(size.X * 0.88f, size.Y * 0.70f)),
        };

        int written = 0;
        foreach ((string tag, Vector2 at) in views)
        {
            camera.GlobalPosition = at;
            camera.ResetSmoothing();
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

            Image image = GetViewport().GetTexture().GetImage();
            string file = Path.Combine(outDir, $"{name}_{tag}.png");
            Error error = image.SavePng(file);
            if (error == Error.Ok) written++;
            else GD.PushError($"MapScreenshot: could not write {file}: {error}");
        }

        // --film: the opening screen over time; with --pan the camera travels the map's floor from its west end to
        // its east (what slides past what: the far layers, the foreground)
        if (_film > 0)
        {
            camera.GlobalPosition = views.Find(v => v.Tag == _from) is { Tag: not null } view ? view.At : spawn;
            camera.ResetSmoothing();
            if (_walk != 0 && walker is CharacterController body)
            {
                InputDefaults.Ensure();
                body.SetSpawnPoint(body.GlobalPosition);
                body.UseControls(_pad);
                body.ProcessMode = ProcessModeEnum.Inherit;
                _pad.Facing = _walk;
                _pad.Hold(_walk > 0 ? ControlAction.MoveRight : ControlAction.MoveLeft);
            }
            int saved = 0;
            for (int frame = 0; frame < _film; frame++)
            {
                if (_walk != 0 && walker != null)
                {
                    camera.GlobalPosition = walker.GlobalPosition;      // the limits clamp it
                    camera.ResetSmoothing();
                }
                if (_pan)
                {
                    float t = _film > 1 ? frame / (float)(_film - 1) : 0f;
                    camera.GlobalPosition = new Vector2(Mathf.Lerp(0f, size.X, t * t * (3f - 2f * t)), size.Y);   // the limits clamp it
                    camera.ResetSmoothing();
                }
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (frame % Mathf.Max(1, _every) != 0) continue;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                string file = Path.Combine(outDir, $"{name}_film_{++saved:0000}.png");
                if (GetViewport().GetTexture().GetImage().SavePng(file) == Error.Ok) written++;
            }
        }
        return written;
    }
}
