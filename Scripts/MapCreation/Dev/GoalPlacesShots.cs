namespace Fableland.MapCreation.Dev;

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// Dev tool: a picture of a whole map with WHERE its goals stand (`GoalPlacesCheck`, MapCreation.gdd §9) - every
/// Level Goal point marked with the missions it serves (C claim, P protect, D destroy, B a boss's perch; a point on a
/// moving part with the path it rides), the player's spawn (S), the respawns (R) and the foe nests (N).
/// <code>Godot --path . --resolution 1600x900 res://Scenes/MapCreation/GoalPlacesShots.tscn -- --out=/abs/dir --map=kh_hollow_yard,vk_windmill_hill [--file=/abs/old.json]</code>
/// `--map` names shipped maps by id (the file under res://Maps); `--file` shoots a map file anywhere (a map as it
/// was, from git). Needs a window (it cannot run headless); run it under a scratch HOME. It quits by itself.
/// </summary>
public partial class GoalPlacesShots : Node2D
{
    private string _out;
    private Camera2D _camera;

    public override async void _Ready()
    {
        var files = new List<string>();
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=")) _out = arg["--out=".Length..];
            if (arg.StartsWith("--map="))
                foreach (string id in arg["--map=".Length..].Split(',', System.StringSplitOptions.RemoveEmptyEntries))
                    files.Add(ProjectSettings.GlobalizePath($"res://Maps/{id.Trim()}.json"));
            if (arg.StartsWith("--file=")) files.Add(arg["--file=".Length..]);
        }
        if (string.IsNullOrEmpty(_out) || files.Count == 0)
        {
            GD.PushError("GoalPlacesShots: pass  -- --out=/absolute/dir --map=id[,id]  (or --file=/abs/map.json)");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_out);
        _camera = new Camera2D();
        AddChild(_camera);
        _camera.MakeCurrent();

        foreach (string path in files)
        {
            MapDocument doc = CombatMapCatalog.LoadDocument(path);
            if (doc == null) { GD.PushError($"GoalPlacesShots: {path} does not load"); continue; }
            if (!string.IsNullOrEmpty(doc.Canvas?.Color)) RenderingServer.SetDefaultClearColor(new Color(doc.Canvas.Color));
            var world = new Node2D { Name = "World" };
            var hazards = new Node2D { Name = "Hazards" };
            AddChild(world);
            AddChild(hazards);
            CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
            Vector2 spawn = build.CharacterSpawns.Count > 0 ? build.CharacterSpawns[0] : new Vector2(build.WidthPx, build.HeightPx) / 2f;
            build.AnchorParallax(spawn);

            Vector2 size = GetViewportRect().Size;
            float fit = Mathf.Min(size.X / build.WidthPx, size.Y / build.HeightPx) * 0.97f;
            _camera.Zoom = new Vector2(fit, fit);
            _camera.GlobalPosition = new Vector2(build.WidthPx, build.HeightPx) / 2f;
            var marks = new Marks(doc, build, fit) { ZIndex = 4000, ZAsRelative = false };
            AddChild(marks);
            await Ticks(4);
            _camera.ForceUpdateScroll();
            await Ticks(2);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Image image = GetViewport().GetTexture().GetImage();
            string file = Path.Combine(_out, Path.GetFileNameWithoutExtension(path) + "_goals.jpg");
            image.SaveJpg(file, 0.9f);
            GD.Print($"GoalPlacesShots: wrote {file}");

            marks.QueueFree();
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

    /// <summary>The markers, drawn over everything at a size the whole-map zoom keeps readable.</summary>
    private sealed partial class Marks : Node2D
    {
        private readonly MapDocument _doc;
        private readonly CombatMapBuild _build;
        private readonly float _zoom;

        public Marks(MapDocument doc, CombatMapBuild build, float zoom)
        {
            _doc = doc;
            _build = build;
            _zoom = zoom;
        }

        public override void _Draw()
        {
            float u = 1f / _zoom;                      // one screen pixel, in world pixels
            Font font = ThemeDB.FallbackFont;
            int fontSize = Mathf.RoundToInt(15f * u);
            void Label(Vector2 at, string text, Color color)
            {
                Vector2 o = at + new Vector2(9f * u, -7f * u);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (dx != 0 || dy != 0)
                            DrawString(font, o + new Vector2(dx, dy) * 1.5f * u, text, HorizontalAlignment.Left, -1, fontSize, Colors.Black);
                DrawString(font, o, text, HorizontalAlignment.Left, -1, fontSize, color);
            }

            // the map's edge
            DrawRect(new Rect2(Vector2.Zero, new Vector2(_build.WidthPx, _build.HeightPx)), new Color(1f, 1f, 1f, 0.6f), false, 2f * u);

            // the goals: each point once, with every mission it serves
            var seen = new List<(Vector2 P, string Missions)>();
            foreach ((string goal, string letter) in new[] { (CombatMapGoals.Claim, "C"), (CombatMapGoals.Protect, "P"), (CombatMapGoals.Destroy, "D"), (CombatMapGoals.Boss, "B") })
            {
                if (_doc.Goals is { Count: > 0 } && !_doc.Goals.Contains(goal)) continue;
                foreach (Vector2 p in _build.LevelGoalsFor(goal))
                {
                    int i = seen.FindIndex(s => s.P.DistanceTo(p) < 0.5f);
                    if (i < 0) seen.Add((p, letter));
                    else seen[i] = (seen[i].P, seen[i].Missions + letter);
                }
            }
            MapLayerData field = MapDocumentQueries.Battlefield(_doc);
            Dictionary<string, PlacedObject> index = ObjectPlacement.Index(field);
            foreach ((Vector2 p, string missions) in seen)
            {
                Color c = missions.Contains('B') ? new Color(0.75f, 0.45f, 1f) : missions.Contains('P') ? new Color(0.35f, 0.75f, 1f)
                    : missions.Contains('D') ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.85f, 0.2f);
                if (_build.LevelGoalAnchorAt(p) != null) DrawRide(field, index, p, c, u);
                Vector2 feet = p + new Vector2(0f, Units.Px(1f));
                DrawRect(new Rect2(p.X - Units.Px(0.75f), p.Y - Units.Px(1f), Units.Px(1.5f), Units.Px(2f)), new Color(c, 0.9f), false, 2f * u);
                DrawCircle(p, 6f * u, c);
                DrawLine(feet + new Vector2(-Units.Px(0.75f), 0f), feet + new Vector2(Units.Px(0.75f), 0f), c, 3f * u);
                Label(p, missions, c);
            }

            // the player's spawn, the respawns, the nests
            foreach (Vector2 s in _build.CharacterSpawns)
            {
                DrawArc(s, 14f * u, 0f, Mathf.Tau, 24, new Color(0.3f, 1f, 0.4f), 4f * u);
                Label(s, "S", new Color(0.3f, 1f, 0.4f));
            }
            foreach (Vector2 r in _build.RespawnSpawns)
            {
                DrawRect(new Rect2(r - new Vector2(5f, 5f) * u, new Vector2(10f, 10f) * u), new Color(0.6f, 1f, 0.6f), false, 2f * u);
                Label(r + new Vector2(0f, 14f * u), "R", new Color(0.6f, 1f, 0.6f));
            }
            foreach (CombatMapSpawnPoint n in _build.EnemySpawns)
            {
                Vector2 q = n.Position;
                DrawColoredPolygon(new[] { q + new Vector2(0f, -9f) * u, q + new Vector2(8f, 6f) * u, q + new Vector2(-8f, 6f) * u }, new Color(1f, 0.55f, 0.1f));
                Label(q + new Vector2(0f, 14f * u), "N" + (n.Foe != null ? " " + n.Foe : ""), new Color(1f, 0.65f, 0.25f));
            }
            Label(new Vector2(Units.Px(1f), Units.Px(1.5f)), $"{_doc.Id}: C claim · P protect · D destroy · B perch · S spawn · R respawn · N nest", Colors.White);
        }

        /// <summary>The path a goal on a moving part rides in a minute.</summary>
        private void DrawRide(MapLayerData field, Dictionary<string, PlacedObject> index, Vector2 p, Color c, float u)
        {
            foreach (PlacedObject o in field.Objects ?? new List<PlacedObject>())
            {
                if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
                if (kind.Marker != ObjectMarkers.Goal && kind.Marker != ObjectMarkers.Perch) continue;
                MapPoint at0 = ObjectPlacement.MarkerPoint(o, kind, index);
                if (new Vector2(at0.X, at0.Y).DistanceTo(p) >= 0.5f) continue;
                var path = new List<Vector2>();
                for (double t = 0; t < 60.0; t += 0.25)
                {
                    MapPoint at = ObjectPlacement.MarkerPoint(o, kind, index, t);
                    path.Add(new Vector2(at.X, at.Y));
                }
                DrawPolyline(path.ToArray(), new Color(c, 0.7f), 2f * u);
                return;
            }
        }
    }
}
