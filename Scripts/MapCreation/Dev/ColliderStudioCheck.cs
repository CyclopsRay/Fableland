namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Editor;

/// <summary>
/// MapObjects.gdd §11's proof, as a check: the miller's hut rigged BOTH WAYS gives one file. The
/// shipped `vk.miller_hut` was rigged by `objectkit.py` (Top edge over sprite x 17–333); here the
/// collider studio opens on a bare copy of the kind and its Top edge tool is dragged over the same
/// range — the roof must come out point for point the same, and the studio's Trace must equal
/// objectkit's (`Tools/map_objects/fixtures/miller_hut_trace.json`). Then the studio's other tools
/// each make a shape that samples, Mirror mirrors, a socket is placed, the drop-test body lands on
/// the roof, and Save writes a file the registry reads back. `-- --shots=<dir>` (in a window) saves
/// pictures of the studio.
///
///     HOME=/scratch Godot --headless --path . res://Scenes/MapCreation/ColliderStudioCheck.tscn    # exit 0 = clean
/// </summary>
public partial class ColliderStudioCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;
    private string _shots;

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg.Substring(8);
        if (_shots != null) Directory.CreateDirectory(_shots);
        if (Fableland.Debug.DebugManager.Instance != null) Fableland.Debug.DebugManager.Instance.Visible = false;
        try { await Run(); }
        catch (Exception e) { _problems.Add("the studio check threw: " + e); }
        foreach (string p in _problems) GD.Print("FAIL  " + p);
        GD.Print(_problems.Count == 0 ? $"ColliderStudioCheck: OK ({_checks} checks)" : $"ColliderStudioCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Run()
    {
        bool found = ObjectKindRegistry.TryGet("vk.miller_hut", out ObjectKind rigged);
        Expect(found && rigged.Colliders.Count == 1, "the shipped miller's hut (rigged by objectkit.py) has its roof");
        if (!found) return;

        // A bare copy: the same art and pivot, no colliders, saved to a scratch file.
        ObjectKind bare = ObjectKindJson.Parse(ObjectKindJson.Write(rigged));
        bare.Colliders = new List<ColliderDef>();
        string scratch = Path.Combine(OS.GetUserDataDir(), "studio_check", "miller_hut.object.json");
        bare.SourcePath = scratch;

        var host = new Control();
        host.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(host);
        ColliderStudio studio = ColliderStudio.Open(host, bare);
        await Frames(3);
        Expect(studio.CanSave(out string why), "a dev run can save kinds: " + why);

        // Top edge over the same sprite range objectkit was given (17–333 → kind x −154 … 162).
        studio.SetTool(ColliderStudio.StudioTool.TopEdge);
        studio.Press(new Vector2(17f - 171f, -300f));
        studio.Release(new Vector2(333f - 171f, -300f));
        studio.Annotate(ColliderRoles.OneWay, "rooftop", "roof");
        Expect(studio.Kind.Colliders.Count == 1, "the Top edge drag made one collider");
        if (studio.Kind.Colliders.Count == 1)
            Expect(Same(studio.Kind.Colliders[0], rigged.Colliders[0]),
                "the studio's Top edge must give objectkit.py's roof line point for point (role, tags, name included)");
        await Shot("top_edge");

        // Trace (alpha ≥ 128, simplify 3 px) must equal objectkit's trace.
        studio.Threshold = 128;
        studio.Tolerance = 3f;
        ColliderDef traced = studio.Trace();
        float[][] fixture = JsonSerializer.Deserialize<float[][]>(File.ReadAllText(ProjectSettings.GlobalizePath("res://Tools/map_objects/fixtures/miller_hut_trace.json")));
        Expect(traced?.Points != null && SamePoints(traced.Points, fixture),
            $"the studio's Trace must give objectkit.py's outline ({traced?.Points?.Length ?? 0} points vs {fixture.Length})");
        studio.Annotate(ColliderRoles.Art, null, "outline");
        Expect(ColliderSampling.Sample(traced, null, out string traceError) != null, "the traced outline samples: " + traceError);

        // Every other tool makes a shape that samples; Mirror mirrors.
        int before = studio.Kind.Colliders.Count;
        Drag(studio, ColliderStudio.StudioTool.Rect, new Vector2(-40f, -60f), new Vector2(40f, -10f));
        Drag(studio, ColliderStudio.StudioTool.Circle, new Vector2(120f, -40f), new Vector2(140f, -40f));
        Drag(studio, ColliderStudio.StudioTool.Capsule, new Vector2(-150f, -120f), new Vector2(-130f, -40f));
        Pen(studio, ColliderStudio.StudioTool.Polygon, new Vector2(-30f, -120f), new Vector2(30f, -120f), new Vector2(0f, -160f));
        Pen(studio, ColliderStudio.StudioTool.Polyline, new Vector2(-60f, -20f), new Vector2(60f, -30f));
        Pen(studio, ColliderStudio.StudioTool.Bezier, new Vector2(-80f, -200f), new Vector2(80f, -200f));
        Expect(studio.Kind.Colliders.Count == before + 6, $"rect, circle, capsule, polygon, polyline and bezier each made a shape ({studio.Kind.Colliders.Count - before})");
        foreach (ColliderDef c in studio.Kind.Colliders.GetRange(before, studio.Kind.Colliders.Count - before))
            Expect(ColliderSampling.Sample(c, null, out string err) != null, $"a studio {c.Shape} samples: {err}");

        // The basic shapes as the owner asked (2026-12-01): a dragged box is an ellipse, Shift makes
        // it a circle; Shift makes a rectangle square; a polygon is its clicked points, closed.
        int shapes = studio.Kind.Colliders.Count;
        Drag(studio, ColliderStudio.StudioTool.Ellipse, new Vector2(100f, -100f), new Vector2(160f, -60f));
        ColliderDef oval = studio.Kind.Colliders[^1];
        Expect(studio.Kind.Colliders.Count == shapes + 1 && oval.Shape == ColliderShapes.Ellipse && oval.Size?[0] == 60f && oval.Size?[1] == 40f &&
               oval.Center?[0] == 130f && oval.Center?[1] == -80f, $"a dragged box makes an ellipse in it ({oval.Shape} {oval.Size?[0]}×{oval.Size?[1]})");
        Drag(studio, ColliderStudio.StudioTool.Ellipse, new Vector2(100f, -100f), new Vector2(160f, -80f), shift: true);
        ColliderDef round = studio.Kind.Colliders[^1];
        Expect(round.Shape == ColliderShapes.Circle && round.Radius == 30f && round.Center?[0] == 130f && round.Center?[1] == -70f,
            $"Shift makes the ellipse a circle ({round.Shape} r {round.Radius} at {round.Center?[0]}, {round.Center?[1]})");
        Drag(studio, ColliderStudio.StudioTool.Rect, new Vector2(0f, 0f), new Vector2(-50f, -20f), shift: true);
        ColliderDef square = studio.Kind.Colliders[^1];
        Expect(square.Shape == ColliderShapes.Rect && square.Size?[0] == 50f && square.Size?[1] == 50f && square.Center?[0] == -25f && square.Center?[1] == -25f,
            $"Shift makes the rectangle a square, grown from where the drag began ({square.Size?[0]}×{square.Size?[1]})");
        studio.SetTool(ColliderStudio.StudioTool.Polygon);
        foreach (Vector2 p in new[] { new Vector2(0f, -300f), new Vector2(40f, -300f), new Vector2(60f, -330f), new Vector2(20f, -360f) }) studio.Press(p);
        studio.FinishPen();
        ColliderDef many = studio.Kind.Colliders[^1];
        Expect(many.Shape == ColliderShapes.Polygon && many.Points?.Length == 4, "clicked points and Enter close a four-sided polygon");
        foreach (ColliderDef c in studio.Kind.Colliders.GetRange(shapes, studio.Kind.Colliders.Count - shapes))
            Expect(ColliderSampling.Sample(c, null, out string err2) != null, $"a studio {c.Shape} samples: {err2}");
        studio.Kind.Colliders.RemoveRange(shapes, studio.Kind.Colliders.Count - shapes);

        studio.Select(before);   // the rect at x −40 … 40, centre (0, −35)
        int count = studio.Kind.Colliders.Count;
        ColliderDef rect = studio.Kind.Colliders[before];
        rect.Center = new[] { 30f, -35f };
        studio.MirrorSelected();
        Expect(studio.Kind.Colliders.Count == count + 1 && studio.Kind.Colliders[^1].Center?[0] == -30f, "Mirror adds the shape mirrored across the pivot");

        // A socket, then keep only the roof and the socket for the save.
        studio.SetTool(ColliderStudio.StudioTool.Socket);
        studio.Press(new Vector2(0f, -262f));
        Expect(studio.Kind.Sockets.Exists(s => s.Name == "goal" && s.At[1] == -262f), "the Socket tool places a named socket");
        studio.Select(1);
        await Shot("shapes");
        studio.Kind.Colliders.RemoveRange(1, studio.Kind.Colliders.Count - 1);
        studio.Select(0);

        // The drop test: a 2 m body dropped over the roof lands on it.
        studio.SetTool(ColliderStudio.StudioTool.Test);
        studio.StartTest(new Vector2(-10f, -380f));
        for (int i = 0; i < 90; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        Vector2? feet = studio.TestFeet;
        Expect(feet != null && studio.TestOnFloor && feet.Value.Y > -270f && feet.Value.Y < -245f,
            $"the test body lands on the roof (feet at {feet?.Y:0.#} px, on floor {studio.TestOnFloor})");
        await Shot("drop_test");
        studio.StopTest();

        // Save → the file reads back as the same kind.
        Expect(studio.Save(), "Save writes the kind");
        ObjectKind back = File.Exists(scratch) ? ObjectKindJson.Parse(File.ReadAllText(scratch)) : null;
        Expect(back != null && back.Colliders.Count == 1 && Same(back.Colliders[0], rigged.Colliders[0]) && back.Sockets?.Count == 1,
            "the saved file holds the roof (as objectkit wrote it) and the socket");
        Expect(back != null && ObjectKindRegistry.ValidateKind(back, ProjectSettings.GlobalizePath("res://")).Count == 0,
            "the saved kind validates");
        host.QueueFree();
        await Frames(1);
    }

    private static void Drag(ColliderStudio s, ColliderStudio.StudioTool tool, Vector2 a, Vector2 b, bool shift = false)
    {
        s.SetTool(tool);
        s.Press(a);
        s.Release(b, shift);
    }

    private static void Pen(ColliderStudio s, ColliderStudio.StudioTool tool, params Vector2[] points)
    {
        s.SetTool(tool);
        foreach (Vector2 p in points) s.Press(p);
        s.FinishPen();
    }

    private static bool Same(ColliderDef a, ColliderDef b) =>
        a.Role == b.Role && a.Shape == b.Shape && a.Name == b.Name &&
        string.Join(",", a.Tags ?? new List<string>()) == string.Join(",", b.Tags ?? new List<string>()) &&
        SamePoints(a.Points, b.Points);

    private static bool SamePoints(float[][] a, float[][] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
            if (Math.Abs(a[i][0] - b[i][0]) > 0.001f || Math.Abs(a[i][1] - b[i][1]) > 0.001f) return false;
        return true;
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Shot(string name)
    {
        if (_shots == null) return;
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage()?.SavePng(Path.Combine(_shots, name + ".png"));
    }
}
