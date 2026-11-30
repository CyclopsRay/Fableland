namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Playtest;

/// <summary>
/// Pictures of a map with objects PLAYING (MapObjects.gdd §15 proofs): the map is stood up in the
/// editor's real Playtest, the engine's own collision debug drawing is turned on (what you stand on
/// is drawn over the art), and the fighter is dropped on chosen spots and photographed once it has
/// settled. Needs a window (it renders):
///
///     open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" \
///       --log-file /abs/shots.log res://Scenes/MapCreation/MapObjectShots.tscn -- \
///       --map=res://Maps/Dev/objects_demo.json --out=/abs/dir [--spots=label:x:h;label:x:h] [--plain]
///
/// Spots are metres (x from the west edge, h above the map's floor line = its `bottom`, given as
/// --floor=metres-from-top). Without --spots it shoots the overview only. --plain leaves the
/// collision drawing off (the art as a player sees it).
/// </summary>
public partial class MapObjectShots : Node2D
{
    public override async void _Ready()
    {
        string map = null, outDir = null, spotsArg = "";
        float floorFromTop = -1f;
        bool plain = false;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--map=")) map = arg.Substring(6);
            else if (arg.StartsWith("--out=")) outDir = arg.Substring(6);
            else if (arg.StartsWith("--spots=")) spotsArg = arg.Substring(8);
            else if (arg.StartsWith("--floor=")) floorFromTop = float.Parse(arg.Substring(8), CultureInfo.InvariantCulture);
            else if (arg == "--plain") plain = true;
        }
        if (map == null || outDir == null)
        {
            GD.PushError("MapObjectShots: pass --map=res://… and --out=/abs/dir");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(outDir);
        GetTree().DebugCollisionsHint = !plain;
        if (Fableland.Debug.DebugManager.Instance != null) Fableland.Debug.DebugManager.Instance.Visible = false;   // its DBG button is in every shot otherwise

        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath(map), out List<string> warnings);
        foreach (string w in warnings) GD.PushWarning("MapObjectShots: " + w);
        if (doc == null) { GetTree().Quit(1); return; }
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        float width = field.GridW * MapGrid.PixelsPerCell, height = field.GridH * MapGrid.PixelsPerCell;
        float floorY = floorFromTop >= 0f ? Units.Px(floorFromTop) : height;

        var playtest = new MapPlaytestController();
        playtest.Initialize(doc);
        AddChild(playtest);
        await Frames(4);
        var body = playtest.GetNode("Entities").GetChildCount() > 0 ? playtest.GetNode("Entities").GetChild(0) as CharacterController : null;
        string tag = plain ? "plain" : "colliders";

        // The whole map.
        var overview = new Camera2D { Zoom = Vector2.One * Mathf.Min(1152f / width, 648f / height) * 0.98f, Position = new Vector2(width, height) * 0.5f };
        AddChild(overview);
        overview.MakeCurrent();
        await Frames(6);
        Save(outDir, $"overview_{tag}");

        // The fighter, dropped on each spot.
        Camera2D follow = body?.GetNodeOrNull<Camera2D>("Camera2D");
        foreach (string spot in spotsArg.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] p = spot.Split(':');
            if (p.Length < 3 || body == null) continue;
            float x = Units.Px(float.Parse(p[1], CultureInfo.InvariantCulture));
            float h = Units.Px(float.Parse(p[2], CultureInfo.InvariantCulture));
            body.GlobalPosition = new Vector2(x, floorY - h - Units.Px(2.5f));
            body.Velocity = Vector2.Zero;
            follow?.MakeCurrent();
            follow?.ResetSmoothing();
            for (int i = 0; i < 90; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            follow?.ResetSmoothing();
            await Frames(3);
            Save(outDir, $"{p[0]}_{tag}");
        }
        GD.Print($"MapObjectShots: done ({outDir})");
        GetTree().Quit();
    }

    private async System.Threading.Tasks.Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    private void Save(string dir, string name)
    {
        Image image = GetViewport().GetTexture().GetImage();
        string file = Path.Combine(dir, name + ".png");
        Error e = image.SavePng(file);
        GD.Print(e == Error.Ok ? $"MapObjectShots: {file}" : $"MapObjectShots: could not write {file}: {e}");
    }
}
