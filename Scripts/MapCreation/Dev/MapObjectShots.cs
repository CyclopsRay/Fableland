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
///       [--times=0,0.5,1 [--strike]]
///
/// Spots are metres (x from the west edge, h above the map's floor line = its `bottom`, given as
/// --floor=metres-from-top). Without --spots it shoots the overview only. --plain leaves the
/// collision drawing off (the art as a player sees it). --times shoots the overview with the motion
/// clock held at each time (a time-lapse); --strike strikes every object at 0 s first, so a struck
/// part (a rung bell) swings in it.
/// </summary>
public partial class MapObjectShots : Node2D
{
    public override async void _Ready()
    {
        string map = null, outDir = null, spotsArg = "", timesArg = "";
        float floorFromTop = -1f;
        bool plain = false, strike = false;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--map=")) map = arg.Substring(6);
            else if (arg.StartsWith("--out=")) outDir = arg.Substring(6);
            else if (arg.StartsWith("--spots=")) spotsArg = arg.Substring(8);
            else if (arg.StartsWith("--floor=")) floorFromTop = float.Parse(arg.Substring(8), CultureInfo.InvariantCulture);
            else if (arg == "--plain") plain = true;
            else if (arg == "--strike") strike = true;
            else if (arg.StartsWith("--times=")) timesArg = arg.Substring(8);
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

        // Goal points drawn as rings, where they are at the moment shown (they ride moving parts).
        AddChild(new GoalRings { Document = doc, Motion = playtest.Motion, ZIndex = 50 });

        // The whole map.
        Vector2 view = GetViewport().GetVisibleRect().Size;   // the window (--resolution): a bigger one shows more detail
        var overview = new Camera2D { Zoom = Vector2.One * Mathf.Min(view.X / width, view.Y / height) * 0.98f, Position = new Vector2(width, height) * 0.5f };
        AddChild(overview);
        overview.MakeCurrent();
        await Frames(6);
        Save(outDir, $"overview_{tag}");

        // A time-lapse of the map's motion (MapObjects.gdd §7): the clock held at each time.
        if (strike && timesArg.Length > 0)
        {
            playtest.Motion.Stop();
            playtest.Motion.SetTime(0);
            foreach (PlacedObject o in field.Objects) playtest.Motion.Strike(o.Id);
        }
        foreach (string time in timesArg.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            double t = double.Parse(time, CultureInfo.InvariantCulture);
            playtest.Motion.Stop();
            playtest.Motion.SetTime(t);
            await Frames(3);
            Save(outDir, $"time_{t:00.00}_{tag}");
        }
        playtest.Motion.Start();

        // The fighter, dropped on each spot.
        Camera2D follow = body?.GetNodeOrNull<Camera2D>("Camera2D");
        // A spot is label:x:h[:ticks[:target]] — drop the fighter at (x, h) metres, strike the named
        // hit target (a bell, a tree, a crate: MapObjects.gdd §8) if one is given, wait `ticks`
        // physics ticks (default 90; "-" keeps the fighter where the last spot left it), shoot.
        foreach (string spot in spotsArg.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] p = spot.Split(':');
            if (p.Length < 3 || body == null) continue;
            int ticks = p.Length > 3 && int.TryParse(p[3], out int n) ? n : 90;
            if (p[1] != "-")
            {
                float x = Units.Px(float.Parse(p[1], CultureInfo.InvariantCulture));
                float h = Units.Px(float.Parse(p[2], CultureInfo.InvariantCulture));
                body.GlobalPosition = new Vector2(x, floorY - h - Units.Px(2.5f));
                body.Velocity = Vector2.Zero;
            }
            if (p.Length > 4 && FindNamed(playtest, p[4]) is ICombatTarget target)
                target.TakeHit(new HitInfo { Damage = 40f }, target.GlobalPosition);
            follow?.MakeCurrent();
            follow?.ResetSmoothing();
            for (int i = 0; i < ticks; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            follow?.ResetSmoothing();
            await Frames(3);
            Save(outDir, $"{p[0]}_{tag}");
        }
        GD.Print($"MapObjectShots: done ({outDir})");
        GetTree().Quit();
    }

    private static Node FindNamed(Node root, string name)
    {
        if (root.Name.ToString() == name) return root;
        foreach (Node c in root.GetChildren())
            if (FindNamed(c, name) is Node found) return found;
        return null;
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

/// <summary>Yellow rings on every goal marker's point at the motion's current time.</summary>
public partial class GoalRings : Node2D
{
    public MapDocument Document;
    public Runtime.MapObjectMotion Motion;

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        MapLayerData field = MapDocumentQueries.Battlefield(Document);
        if (field?.Objects == null) return;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
        foreach (PlacedObject o in field.Objects)
        {
            if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || kind.Marker != ObjectMarkers.Goal) continue;
            MapPoint p = ObjectPlacement.MarkerPoint(o, kind, index, Motion?.Time ?? 0);
            DrawCircle(new Vector2(p.X, p.Y), 34f, new Color(1f, 0.88f, 0.3f, 0.35f));
            DrawArc(new Vector2(p.X, p.Y), 34f, 0f, Mathf.Tau, 32, new Color(1f, 0.88f, 0.3f), 6f);
        }
    }
}
