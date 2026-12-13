namespace Fableland.Hazards.Dev;

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Debug;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Realms;
using Fableland.Run;

/// <summary>
/// Dev tool: the tsunami crossing a shipped map in the real Arena, at the game's zoom, with a fighter for size
/// (Gameplay.gdd §A.6.1, MapObjects.gdd §9). It fires the map's tsunami event at once (no calm wait) and saves:
/// the warning, the wave arriving at its edge, the wave mid-map, the wave leaving, and the whole map mid-crossing.
/// <code>open -g -n -W --stdout LOG --stderr LOG --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" \
///      --resolution 1152x648 res://Scenes/Hazard/TsunamiShots.tscn -- --out=/abs/dir [--map=vk_sunset_beach] [--tag=after] [--perch]</code>
/// `--perch` stands the fighter on the lifeguard tower's roof (above Sunset Beach's safe line) instead of on the sand
/// in the wave's path. Needs a window (it cannot run headless); run it under a scratch HOME. It quits by itself.
/// </summary>
public partial class TsunamiShots : Node
{
    private string _out, _tag = "shot", _map = "vk_sunset_beach";
    private bool _perch, _frames;
    private GameManager _arena;
    private Camera2D _camera;
    private readonly List<string> _written = new();

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=")) _out = arg["--out=".Length..];
            if (arg.StartsWith("--tag=")) _tag = arg["--tag=".Length..];
            if (arg.StartsWith("--map=")) _map = arg["--map=".Length..];
            if (arg == "--perch") _perch = true;
            if (arg == "--frames") _frames = true;
        }
        if (string.IsNullOrEmpty(_out))
        {
            GD.PushError("TsunamiShots: pass  -- --out=/absolute/dir  [--map=id] [--tag=name] [--perch] [--frames]");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_out);
        _arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        _arena.DebugMission = MissionType.Collection;
        _arena.DebugCombatMapPath = ProjectSettings.GlobalizePath($"res://Maps/{_map}.json");
        _arena.PreCombatCountdownSeconds = 60f;      // a long grace: no foe walks into the pictures
        AddChild(_arena);
        await Ticks(12);
        if (DebugManager.Instance != null) DebugManager.Instance.Visible = false;
        if (_arena.GetNodeOrNull<CanvasLayer>("Hud") is { } hud) hud.Visible = false;

        Vector2 size = _arena.AuthoredMapSize;
        CharacterController player = _arena.PlayerBody;
        MapEventRunner runner = _arena.GetNode("World").FindChild("MapEvent_tsunami", true, false) as MapEventRunner;
        if (size == Vector2.Zero || player == null || runner == null)
        {
            GD.PushError($"TsunamiShots: the map {_map} has no tsunami event, or the arena did not build it (size {size}, player {player != null}, runner {runner != null})");
            GetTree().Quit(3);
            return;
        }
        float floorY = MapDocumentQueries.MainFloorY(CombatMapCatalog.LoadDocument(_arena.DebugCombatMapPath), size.Y);
        // The fighter: on the sand ahead of the lifeguard tower, or on the ridge of the tower's roof (10.6 m: its eaves
        // are at 8.9 m, under Sunset Beach's 9 m safe line; the ridge is the Claim goal's point). A body's point is its
        // middle, a metre over its feet.
        Vector2 stand = _perch ? new Vector2(Units.Px(46.36f), floorY - Units.Px(10.58f) - Units.Px(1f))
                               : new Vector2(Units.Px(40f), floorY - Units.Px(1.2f));
        BodyPlacement.Teleport(player, stand);
        player.SetSpawnPoint(stand);
        // On the perch the fighter is held still: on the sloped roof a body slides to the eaves, and the storm's wind
        // pushes one who does not lean against it off the roof (real in play: the pictures show where the wave reaches).
        if (_perch)
        {
            BodyPlacement.Teleport(player, stand - new Vector2(0f, Units.Px(0.3f)));
            for (int i = 0; i < 60 && !player.IsOnFloor(); i++) await Ticks(1);
            player.SetPhysicsProcess(false);
        }

        _camera = new Camera2D { Zoom = Units.ViewZoomVector };
        AddChild(_camera);
        _camera.MakeCurrent();
        float viewW = GetViewport().GetVisibleRect().Size.X / Units.ViewZoom;
        float cy = floorY - Units.Px(5f);   // the floor three quarters down the screen, the safe line and the sea in view

        // Before anything: the map as the calm leaves it (the reference for the realm's look), the east end and the fighter.
        await Ticks(30);
        await Shot("0_calm_east", new Vector2(size.X - viewW * 0.5f, cy));
        await Shot("0_calm", new Vector2(player.GlobalPosition.X, cy));

        for (int i = 0; i < 600 && !runner.Fire(); i++) await Ticks(1);
        // The warning: the sky greying, the shake ramping (picture at 1.2 s).
        await Seconds(1.2f);
        await Shot("1_warning", new Vector2(player.GlobalPosition.X, cy));

        // The wave: found in the arena's hazards, pictured where its front is.
        TsunamiHazard wave = null;
        for (int i = 0; i < 600 && wave == null; i++)
        {
            foreach (Node n in _arena.HazardLayer.GetChildren())
                if (n is TsunamiHazard t && IsInstanceValid(t)) wave = t;
            if (wave == null) await Ticks(1);
        }
        if (wave == null) { GD.PushError("TsunamiShots: no wave came"); GetTree().Quit(4); return; }
        float edge = FrontOf(wave) > size.X * 0.5f ? size.X : 0f;     // the edge it comes from
        float dir = edge > 0f ? -1f : 1f;
        await Until(wave, dir < 0 ? size.X - Units.Px(6f) : Units.Px(6f), dir);
        await Shot("2_arriving", new Vector2(dir < 0 ? size.X - viewW * 0.5f : viewW * 0.5f, cy));
        if (_perch)
        {
            // the crest passing under the fighter on the tower's roof
            float crestBack = wave.Length * TsunamiArt.Load().Crest.X;
            await Until(wave, player.GlobalPosition.X + dir * crestBack, dir);
            await Shot("3_under_the_perch", new Vector2(player.GlobalPosition.X, cy - Units.Px(2f)));
        }
        await Until(wave, size.X * 0.5f + dir * -Units.Px(4f), dir);
        await Shot("3_mid", new Vector2(size.X * 0.5f, cy));
        if (_frames)
        {
            // the wave's own life: six moments a tenth of a second apart, each framed on the wave
            for (int k = 0; k < 6; k++)
            {
                if (k > 0) await Ticks(6);
                if (!IsInstanceValid(wave)) break;
                _camera.GlobalPosition = new Vector2(wave.PictureBox.GetCenter().X, cy);
                _camera.ForceUpdateScroll();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Image full = GetViewport().GetTexture().GetImage();
                Transform2D view = GetViewport().CanvasTransform;
                Rect2 box = wave.PictureBox;
                Vector2 a = view * (box.Position - new Vector2(Units.Px(1f), Units.Px(1.5f)));
                Vector2 b = view * new Vector2(box.End.X + Units.Px(1f), wave.Course.FloorY + Units.Px(1.5f));
                var region = new Rect2I((int)Mathf.Max(0f, a.X), (int)Mathf.Max(0f, a.Y), (int)(b.X - a.X), (int)(b.Y - a.Y));
                region = region.Intersection(new Rect2I(0, 0, full.GetWidth(), full.GetHeight()));
                string file = Path.Combine(_out, $"{_tag}_frame_{k}.png");
                if (full.GetRegion(region).SavePng(file) == Error.Ok) _written.Add(Path.GetFileName(file));
            }
        }
        // the whole map at the same moment: how big the wave is against it
        await ShotWhole("5_whole_map", size);
        await Until(wave, dir < 0 ? Units.Px(8f) : size.X - Units.Px(8f), dir);
        await Shot("4_leaving", new Vector2(dir < 0 ? viewW * 0.5f : size.X - viewW * 0.5f, cy));
        GD.Print($"TsunamiShots: wrote {_written.Count} pictures: {string.Join(", ", _written)}");
        GetTree().Quit();
    }

    /// <summary>Where the wave's leading edge is (its face, the side it travels toward).</summary>
    private static float FrontOf(TsunamiHazard wave) => wave.FrontX;

    private async Task Until(TsunamiHazard wave, float frontX, float dir)
    {
        for (int i = 0; i < 1200 && IsInstanceValid(wave); i++)
        {
            float f = FrontOf(wave);
            if (dir < 0 ? f <= frontX : f >= frontX) return;
            await Ticks(1);
        }
    }

    private async Task Ticks(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task Seconds(float s) => await Ticks(Mathf.CeilToInt(s * Engine.PhysicsTicksPerSecond));

    private async Task Shot(string name, Vector2 centre)
    {
        _camera.Zoom = Units.ViewZoomVector;
        _camera.GlobalPosition = centre;
        _camera.ForceUpdateScroll();
        await Save(name);
    }

    private async Task ShotWhole(string name, Vector2 mapSize)
    {
        Vector2 view = GetViewport().GetVisibleRect().Size;
        float fit = Mathf.Min(view.X / mapSize.X, view.Y / mapSize.Y) * 0.98f;
        _camera.Zoom = new Vector2(fit, fit);
        _camera.GlobalPosition = mapSize * 0.5f;
        _camera.ForceUpdateScroll();
        await Save(name);
    }

    private async Task Save(string name)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        string file = Path.Combine(_out, $"{_tag}_{name}.png");
        if (image.SavePng(file) == Error.Ok) _written.Add(Path.GetFileName(file));
        else GD.PushError($"TsunamiShots: could not write {file}");
    }
}
