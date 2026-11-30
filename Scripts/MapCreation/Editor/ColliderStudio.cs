namespace Fableland.MapCreation.Editor;

using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// MapObjects.gdd §11 — the collider studio: an object kind's art at zoom over a checkerboard, its
/// pivot, a 1 m and a 1 px grid, and the tools to draw its colliders and sockets on it — polygon,
/// polyline and bezier pens, circle, rect, capsule, vertex edit (drag; Ctrl+click a segment inserts,
/// Delete removes), mirror across the pivot, and from the art: Top edge (drag across an x range)
/// and Trace (the alpha outline at a threshold, simplified at a tolerance) — the same rule as
/// `objectkit.py` (<see cref="ArtOutline"/>), so both write the same file. Points snap to whole
/// pixels, and optionally to the art's alpha edge and to other shapes' vertices. Test drops a 2 m
/// body (Pomegraknight's box) on the kind. Save writes `.object.json` in `res://` when the game runs
/// from the project; an exported build cannot (and says so).
/// </summary>
public partial class ColliderStudio : Control
{
    public enum StudioTool { Edit, Polygon, Polyline, Bezier, Circle, Rect, Capsule, TopEdge, Socket, Test, Ellipse }

    /// <summary>The tool grid, basic shapes first (owner, 2026-12-01: "ovals (Shift: circle),
    /// rectangles (Shift: square), and dots + Enter for a many-sided shape"); the circle tool
    /// stays for old habits and the checks, the ellipse with Shift makes circles now.</summary>
    private static readonly (StudioTool Tool, string Icon)[] ToolGrid =
    {
        (StudioTool.Edit, "edit"), (StudioTool.Rect, "rect"), (StudioTool.Ellipse, "ellipse"),
        (StudioTool.Polygon, "polygon"), (StudioTool.Polyline, "polyline"), (StudioTool.Bezier, "bezier"),
        (StudioTool.Capsule, "capsule"), (StudioTool.TopEdge, "topedge"), (StudioTool.Socket, "socket"),
        (StudioTool.Test, "test"),
    };

    public ObjectKind Kind { get; private set; }
    public string SavePath { get; private set; }
    public StudioTool Tool { get; private set; } = StudioTool.Edit;
    public int Selected { get; private set; } = -1;
    public int Threshold = 128;
    public float Tolerance = 3f;
    public bool SnapAlpha;
    public bool SnapVertices = true;

    /// <summary>Raised when the studio closes; true when it saved.</summary>
    public event Action<bool> Closed;

    private Texture2D _texture;
    private byte[] _alpha;
    private int _w, _h;
    private Vector2 _pan;
    private float _zoom = 1f;
    private Control _canvas;
    private ItemList _shapes;
    private OptionButton _role;
    private LineEdit _tags, _name, _socketName;
    private Label _status;
    private SpinBox _vx, _vy;
    private readonly List<Vector2> _pen = new();
    private Vector2? _dragFrom;
    private int _dragVertex = -1;
    private bool _saved;
    private Vector2 _mouse;

    // the drop test
    private Node2D _testWorld;
    private CharacterBody2D _testBody;
    private static readonly Vector2 TestBodySize = new(96f, 128f);   // Pomegraknight's box (1.5 × 2 m)
    private static readonly Vector2 TestOrigin = new(-200000f, -200000f);

    public static ColliderStudio Open(Control host, ObjectKind kind)
    {
        var studio = new ColliderStudio();
        studio.Setup(kind);
        host.AddChild(studio);
        return studio;
    }

    private void Setup(ObjectKind source)
    {
        Kind = ObjectKindJson.Parse(ObjectKindJson.Write(source));   // work on a copy
        Kind.SourcePath = source.SourcePath;
        Kind.Colliders ??= new List<ColliderDef>();
        Kind.Sockets ??= new List<SocketDef>();
        SavePath = source.SourcePath;
        _texture = string.IsNullOrWhiteSpace(Kind.Art?.Sprite) ? null : ResourceLoader.Load<Texture2D>(Kind.Art.Sprite);
        if (_texture?.GetImage() is Image image && !image.IsEmpty())
        {
            image = (Image)image.Duplicate();
            if (image.IsCompressed()) image.Decompress();
            image.Convert(Image.Format.Rgba8);
            _w = image.GetWidth();
            _h = image.GetHeight();
            byte[] rgba = image.GetData();
            _alpha = new byte[_w * _h];
            for (int i = 0; i < _alpha.Length; i++) _alpha[i] = rgba[i * 4 + 3];
        }
    }

    /// <summary>For a check or a save elsewhere: where Save writes.</summary>
    public void SetSavePath(string absPath) => SavePath = absPath;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var bg = new ColorRect { Color = new Color(0.1f, 0.1f, 0.12f, 0.97f), MouseFilter = MouseFilterEnum.Ignore };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var root = new HBoxContainer();
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 6);
        AddChild(root);

        var tools = new VBoxContainer { CustomMinimumSize = new Vector2(132f, 0f) };
        root.AddChild(tools);
        tools.AddChild(new Label { Text = "Collider studio" });
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 3);
        grid.AddThemeConstantOverride("v_separation", 3);
        tools.AddChild(grid);
        var group = new ButtonGroup();
        foreach ((StudioTool t, string icon) in ToolGrid)
        {
            Button b = EditorIcons.Button(icon, ToolLabel(t), toggle: true, side: 40f);
            b.ButtonGroup = group;
            b.ButtonPressed = t == Tool;
            StudioTool tool = t;
            b.Pressed += () => SetTool(tool);
            _toolButtons[t] = b;
            grid.AddChild(b);
        }
        Button mirror = EditorIcons.Button("mirror", "Mirror (M) — a copy of the shape across the pivot", side: 40f);
        mirror.Pressed += MirrorSelected;
        grid.AddChild(mirror);
        Button trace = EditorIcons.Button("trace", "Trace — the art's outline as a polygon", side: 40f);
        trace.Pressed += () => Trace();
        grid.AddChild(trace);
        _hint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(128f, 0f), Modulate = new Color(1f, 0.9f, 0.6f) };
        _hint.AddThemeFontSizeOverride("font_size", 12);
        tools.AddChild(_hint);
        tools.AddChild(new HSeparator());
        tools.AddChild(Slider("alpha ≥", 1, 255, 1, Threshold, v => Threshold = (int)v));
        tools.AddChild(Slider("simplify px", 0, 12, 0.5, Tolerance, v => Tolerance = (float)v));
        var snapA = new CheckBox { Text = "snap: alpha edge", ButtonPressed = SnapAlpha };
        snapA.Toggled += on => SnapAlpha = on;
        tools.AddChild(snapA);
        var snapV = new CheckBox { Text = "snap: vertices", ButtonPressed = SnapVertices };
        snapV.Toggled += on => SnapVertices = on;
        tools.AddChild(snapV);

        _canvas = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true, MouseFilter = MouseFilterEnum.Stop };
        _canvas.Draw += DrawCanvas;
        _canvas.GuiInput += CanvasInput;
        root.AddChild(_canvas);

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(260f, 0f) };
        root.AddChild(side);
        // A word-wrapped label needs a width of its own, or its height runs away (one word a line).
        side.AddChild(new Label { Text = $"{Kind.DisplayName}\n{Kind.Id}", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(250f, 0f) });
        _shapes = new ItemList { CustomMinimumSize = new Vector2(0f, 150f) };
        _shapes.ItemSelected += i => { Selected = (int)i; SyncInspector(); _canvas.QueueRedraw(); };
        side.AddChild(_shapes);
        _role = new OptionButton();
        foreach (string r in ColliderRoles.All) _role.AddItem(r);
        _role.ItemSelected += i => Edit(c => c.Role = ColliderRoles.All[i]);
        side.AddChild(Row("role", _role));
        _tags = new LineEdit { PlaceholderText = "rooftop, crabSafe …" };
        _tags.TextSubmitted += t => Edit(c => c.Tags = ParseTags(t));
        _tags.FocusExited += () => Edit(c => c.Tags = ParseTags(_tags.Text));
        side.AddChild(Row("tags", _tags));
        _name = new LineEdit { PlaceholderText = "name" };
        _name.TextSubmitted += t => Edit(c => c.Name = string.IsNullOrWhiteSpace(t) ? null : t.Trim());
        side.AddChild(Row("name", _name));
        _vx = new SpinBox { MinValue = -4096, MaxValue = 4096, Step = 0.5, AllowGreater = true, AllowLesser = true };
        _vy = new SpinBox { MinValue = -4096, MaxValue = 4096, Step = 0.5, AllowGreater = true, AllowLesser = true };
        _vx.ValueChanged += _ => MoveVertexNumeric();
        _vy.ValueChanged += _ => MoveVertexNumeric();
        side.AddChild(Row("vertex x", _vx));
        side.AddChild(Row("vertex y", _vy));
        AddButton(side, "Delete shape", "", DeleteSelected);
        side.AddChild(new HSeparator());
        _socketName = new LineEdit { PlaceholderText = "socket name (goal, item, nest, attach:…)", Text = "goal" };
        side.AddChild(_socketName);
        side.AddChild(new HSeparator());
        AddButton(side, "Save", "writes the kind's .object.json", () => Save());
        AddButton(side, "Close", "", Close);
        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color(1f, 1f, 1f, 0.8f), CustomMinimumSize = new Vector2(250f, 0f) };
        side.AddChild(_status);

        RefreshList();
        _hint.Text = ToolHint(Tool);
        Say(CanSave(out string why) ? $"Saves to {SavePath}" : why);
    }

    // ---------------------------------------------------------------- UI helpers

    private static string ToolLabel(StudioTool t) => t switch
    {
        StudioTool.Edit => "Vertex edit (V)",
        StudioTool.Polygon => "Polygon (P) — click points, Enter closes",
        StudioTool.Polyline => "Polyline pen (L)",
        StudioTool.Bezier => "Bezier pen (B)",
        StudioTool.Circle => "Circle (from its centre)",
        StudioTool.Ellipse => "Ellipse (E) — Shift: circle",
        StudioTool.Rect => "Rectangle (R) — Shift: square",
        StudioTool.Capsule => "Capsule (K)",
        StudioTool.TopEdge => "Top edge (T)",
        StudioTool.Socket => "Socket (S)",
        _ => "Test body (X)",
    };

    private static void AddButton(Container box, string text, string tip, Action run)
    {
        var b = new Button { Text = text, TooltipText = tip };
        b.Pressed += run;
        box.AddChild(b);
    }

    private static HBoxContainer Row(string label, Control field)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(64f, 0f) });
        field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(field);
        return row;
    }

    private static VBoxContainer Slider(string label, double min, double max, double step, double value, Action<double> set)
    {
        var box = new VBoxContainer();
        var text = new Label { Text = $"{label} {value}" };
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value };
        s.ValueChanged += v => { set(v); text.Text = $"{label} {v}"; };
        box.AddChild(text);
        box.AddChild(s);
        return box;
    }

    private static List<string> ParseTags(string text)
    {
        var tags = new List<string>();
        foreach (string t in (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) tags.Add(t);
        return tags.Count == 0 ? null : tags;
    }

    private void Say(string text) { if (_status != null) _status.Text = text; }

    public void SetTool(StudioTool tool)
    {
        Tool = tool;
        _pen.Clear();
        _dragFrom = null;
        if (tool != StudioTool.Test) StopTest();
        if (_toolButtons.TryGetValue(tool, out Button b)) b.SetPressedNoSignal(true);
        if (_hint != null) _hint.Text = ToolHint(tool);
        _canvas?.QueueRedraw();
    }

    private readonly Dictionary<StudioTool, Button> _toolButtons = new();
    private Label _hint;

    /// <summary>How to use the tool in hand, under the tool grid.</summary>
    private static string ToolHint(StudioTool t) => t switch
    {
        StudioTool.Edit => "Click a shape; drag its points. Ctrl+click adds a point, Del removes one.",
        StudioTool.Rect => "Drag a box. Shift: a square.",
        StudioTool.Ellipse => "Drag a box. Shift: a circle.",
        StudioTool.Circle => "Drag from the centre out.",
        StudioTool.Polygon => "Click the corners. Enter (or a click on the first point) closes the shape. Backspace takes the last point back, Esc drops it.",
        StudioTool.Polyline => "Click the points of a line. Enter ends it.",
        StudioTool.Bezier => "Click the anchors. Enter ends; drag the handles in Edit.",
        StudioTool.Capsule => "Drag a box taller than wide.",
        StudioTool.TopEdge => "Drag across the art: its top edge becomes a line.",
        StudioTool.Socket => "Click where the named socket goes.",
        _ => "Click to drop a 2 m body onto the shapes.",
    };

    // ---------------------------------------------------------------- frames

    private bool _fitted;

    private void FitView()
    {
        if (_canvas == null || _canvas.Size.X < 8f || _canvas.Size.Y < 8f) return;
        _fitted = true;
        Vector2 size = _texture != null ? _texture.GetSize() : new Vector2(256f, 256f);
        _zoom = Mathf.Min(_canvas.Size.X / (size.X + 128f), _canvas.Size.Y / (size.Y + 128f));
        if (_zoom <= 0f) _zoom = 1f;
        Vector2 pivot = PivotPx();
        Vector2 center = (size * 0.5f - pivot);   // the art's middle, in the kind frame
        _pan = _canvas.Size * 0.5f - center * _zoom;
        _canvas.QueueRedraw();
    }

    private Vector2 PivotPx() => Kind.Art?.Pivot is { Length: 2 } p ? new Vector2(p[0], p[1]) : Vector2.Zero;

    /// <summary>Canvas pixels → the kind's frame (px from the pivot).</summary>
    public Vector2 ToKind(Vector2 canvas) => (canvas - _pan) / _zoom;
    public Vector2 ToCanvas(Vector2 kind) => kind * _zoom + _pan;

    /// <summary>A kind-frame point snapped: to whole pixels, then (when on) to a vertex of another
    /// shape or to the nearest alpha edge within 6 screen px.</summary>
    public Vector2 SnapPoint(Vector2 k)
    {
        Vector2 snapped = new(Mathf.Round(k.X * 2f) / 2f, Mathf.Round(k.Y * 2f) / 2f);
        float reach = 6f / _zoom;
        if (SnapVertices)
            for (int i = 0; i < Kind.Colliders.Count; i++)
                foreach (Vector2 v in Vertices(Kind.Colliders[i]))
                    if (v.DistanceTo(k) <= reach) return v;
        if (SnapAlpha && _alpha != null)
        {
            Vector2 pivot = PivotPx();
            int px = (int)Mathf.Round(k.X + pivot.X), py = (int)Mathf.Round(k.Y + pivot.Y);
            int r = Math.Max(1, (int)reach);
            float best = float.MaxValue;
            for (int y = py - r; y <= py + r; y++)
            for (int x = px - r; x <= px + r; x++)
            {
                if (!IsEdge(x, y)) continue;
                float d = new Vector2(x, y).DistanceTo(new Vector2(px, py));
                if (d < best) { best = d; snapped = new Vector2(x - pivot.X, y - pivot.Y); }
            }
        }
        return snapped;
    }

    private bool Opaque(int x, int y) => x >= 0 && y >= 0 && x < _w && y < _h && _alpha[y * _w + x] >= Threshold;
    private bool IsEdge(int x, int y) => Opaque(x, y) && (!Opaque(x - 1, y) || !Opaque(x + 1, y) || !Opaque(x, y - 1) || !Opaque(x, y + 1));

    // ---------------------------------------------------------------- shapes

    private static IEnumerable<Vector2> Vertices(ColliderDef c)
    {
        if (c?.Points != null) foreach (float[] p in c.Points) yield return new Vector2(p[0], p[1]);
        if (c?.Center is { Length: 2 }) yield return new Vector2(c.Center[0], c.Center[1]);
    }

    private void Add(ColliderDef c)
    {
        c.Role ??= c.Shape == ColliderShapes.Polyline ? ColliderRoles.OneWay : ColliderRoles.Solid;
        Kind.Colliders.Add(c);
        Selected = Kind.Colliders.Count - 1;
        RefreshList();
    }

    /// <summary>The selected shape's role, tags and name, as the inspector sets them.</summary>
    public void Annotate(string role, string tags, string name)
    {
        Edit(c =>
        {
            if (role != null) c.Role = role;
            if (tags != null) c.Tags = ParseTags(tags);
            if (name != null) c.Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        });
    }

    public void Select(int index)
    {
        Selected = Math.Clamp(index, -1, Kind.Colliders.Count - 1);
        RefreshList();
    }

    private void Edit(Action<ColliderDef> change)
    {
        if (Selected < 0 || Selected >= Kind.Colliders.Count) return;
        change(Kind.Colliders[Selected]);
        RefreshList();
    }

    private void DeleteSelected()
    {
        if (Selected < 0 || Selected >= Kind.Colliders.Count) return;
        Kind.Colliders.RemoveAt(Selected);
        Selected = Math.Min(Selected, Kind.Colliders.Count - 1);
        RefreshList();
    }

    /// <summary>§11 "mirror a shape across the pivot": a mirrored copy of the selected shape.</summary>
    public void MirrorSelected()
    {
        if (Selected < 0 || Selected >= Kind.Colliders.Count) return;
        ColliderDef copy = ObjectKindJson.Parse(ObjectKindJson.Write(new ObjectKind { Id = "x.x", Colliders = new List<ColliderDef> { Kind.Colliders[Selected] } })).Colliders[0];
        if (copy.Points != null)
        {
            var pts = new float[copy.Points.Length][];
            for (int i = 0; i < pts.Length; i++)
            {
                int from = copy.Shape is ColliderShapes.Polygon ? copy.Points.Length - 1 - i : i;
                pts[i] = new[] { -copy.Points[from][0], copy.Points[from][1] };
            }
            copy.Points = pts;
        }
        if (copy.Center is { Length: 2 }) copy.Center = new[] { -copy.Center[0], copy.Center[1] };
        copy.Angle = -copy.Angle;
        if (copy.Shape == ColliderShapes.Arc) (copy.StartDeg, copy.EndDeg) = (180f - copy.EndDeg, 180f - copy.StartDeg);
        Add(copy);
    }

    /// <summary>§11 Trace: the art's outline (objectkit.py's rule) as a polygon of the selected role.</summary>
    public ColliderDef Trace()
    {
        if (_alpha == null) { Say("no art to trace"); return null; }
        (List<(double, double)> pts, double tol) = ArtOutline.TraceWithinBudget(_alpha, _w, _h, Threshold, Tolerance);
        if (pts.Count < 3) { Say("nothing opaque at this threshold"); return null; }
        Vector2 pivot = PivotPx();
        var c = new ColliderDef { Shape = ColliderShapes.Polygon, Points = ArtOutline.ToKindFrame(pts, pivot.X, pivot.Y), Role = ColliderRoles.Solid };
        Add(c);
        Say(tol > Tolerance
            ? $"traced: {pts.Count} points (simplified at {tol:0.#} px to stay within {ColliderSampling.MaxPolygonVertices})"
            : $"traced: {pts.Count} points");
        return c;
    }

    /// <summary>§11 Top edge over the kind-frame x range [x0, x1): objectkit.py's rule.</summary>
    public ColliderDef TopEdge(float kindX0, float kindX1)
    {
        if (_alpha == null) { Say("no art"); return null; }
        Vector2 pivot = PivotPx();
        int x0 = (int)Mathf.Floor(Mathf.Min(kindX0, kindX1) + pivot.X), x1 = (int)Mathf.Ceil(Mathf.Max(kindX0, kindX1) + pivot.X);
        List<(double, double)> pts = ArtOutline.TopEdge(_alpha, _w, _h, x0, x1, 0, _h, Threshold, 2.0);
        if (pts.Count < 2) { Say("no top edge there"); return null; }
        var c = new ColliderDef { Shape = ColliderShapes.Polyline, Points = ArtOutline.ToKindFrame(pts, pivot.X, pivot.Y), Role = ColliderRoles.OneWay };
        Add(c);
        Say($"top edge: {pts.Count} points");
        return c;
    }

    private void RefreshList()
    {
        if (_shapes == null) return;
        _shapes.Clear();
        foreach (ColliderDef c in Kind.Colliders)
        {
            string tags = c.Tags is { Count: > 0 } ? " · " + string.Join(",", c.Tags) : "";
            string error = ColliderSampling.Sample(c, null, out string why) == null ? $"  ⚠ {why}" : "";
            _shapes.AddItem($"{c.Role} {c.Shape}{(c.Name != null ? " '" + c.Name + "'" : "")}{tags}{error}");
        }
        foreach (SocketDef s in Kind.Sockets) _shapes.AddItem($"socket '{s.Name}'");
        if (Selected >= 0 && Selected < _shapes.ItemCount) _shapes.Select(Selected);
        SyncInspector();
        _canvas?.QueueRedraw();
    }

    private void SyncInspector()
    {
        if (Selected < 0 || Selected >= Kind.Colliders.Count) return;
        ColliderDef c = Kind.Colliders[Selected];
        _role.Select(Math.Max(0, Array.IndexOf(ColliderRoles.All, c.Role)));
        _tags.Text = c.Tags != null ? string.Join(", ", c.Tags) : "";
        _name.Text = c.Name ?? "";
    }

    private void MoveVertexNumeric()
    {
        if (_dragVertex < 0 || Selected < 0 || Selected >= Kind.Colliders.Count) return;
        ColliderDef c = Kind.Colliders[Selected];
        if (c.Points != null && _dragVertex < c.Points.Length) c.Points[_dragVertex] = new[] { (float)_vx.Value, (float)_vy.Value };
        _canvas.QueueRedraw();
    }

    // ---------------------------------------------------------------- input

    private void CanvasInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm)
        {
            _mouse = mm.Position;
            if ((mm.ButtonMask & MouseButtonMask.Middle) != 0) { _pan += mm.Relative; _canvas.QueueRedraw(); return; }
            if (_dragVertex >= 0 && (mm.ButtonMask & MouseButtonMask.Left) != 0) DragVertex(SnapPoint(ToKind(mm.Position)));
            _canvas.QueueRedraw();
            return;
        }
        if (e is not InputEventMouseButton mb) return;
        _mouse = mb.Position;
        if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp) { ZoomAt(mb.Position, 1.15f); return; }
        if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown) { ZoomAt(mb.Position, 1f / 1.15f); return; }
        if (mb.ButtonIndex != MouseButton.Left) return;
        Vector2 k = SnapPoint(ToKind(mb.Position));
        if (mb.Pressed) Press(k, mb);
        else Release(k, mb.ShiftPressed);
        _canvas.QueueRedraw();
    }

    private void ZoomAt(Vector2 at, float factor)
    {
        Vector2 k = ToKind(at);
        _zoom = Mathf.Clamp(_zoom * factor, 0.1f, 16f);
        _pan = at - k * _zoom;
        _canvas.QueueRedraw();
    }

    public void Press(Vector2 k, InputEventMouseButton mb = null)
    {
        bool ctrl = mb != null && (mb.CtrlPressed || mb.MetaPressed);
        switch (Tool)
        {
            case StudioTool.Polygon:
            case StudioTool.Polyline:
            case StudioTool.Bezier:
                if (Tool == StudioTool.Polygon && _pen.Count >= 3 && k.DistanceTo(_pen[0]) <= 8f / _zoom) { FinishPen(); return; }
                if (mb?.DoubleClick == true) { FinishPen(); return; }
                _pen.Add(k);
                return;
            case StudioTool.Circle:
            case StudioTool.Rect:
            case StudioTool.Ellipse:
            case StudioTool.Capsule:
            case StudioTool.TopEdge:
                _dragFrom = k;
                return;
            case StudioTool.Socket:
                string name = string.IsNullOrWhiteSpace(_socketName.Text) ? "goal" : _socketName.Text.Trim();
                Kind.Sockets.RemoveAll(s => s.Name == name);
                Kind.Sockets.Add(new SocketDef { Name = name, At = new[] { k.X, k.Y } });
                RefreshList();
                return;
            case StudioTool.Test:
                StartTest(k);
                return;
            default:
                PickVertex(k, ctrl);
                return;
        }
    }

    /// <summary>A drag's far corner, squared when Shift is held (a square, a circle).</summary>
    private static Vector2 Squared(Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        float side = Mathf.Max(Mathf.Abs(d.X), Mathf.Abs(d.Y));
        return a + new Vector2(d.X < 0f ? -side : side, d.Y < 0f ? -side : side);
    }

    public void Release(Vector2 k, bool shift = false)
    {
        if (_dragFrom is Vector2 from)
        {
            _dragFrom = null;
            Vector2 a = from, b = shift && Tool is StudioTool.Rect or StudioTool.Ellipse ? Squared(from, k) : k;
            Vector2 c = (a + b) * 0.5f, size = (b - a).Abs();
            switch (Tool)
            {
                case StudioTool.Rect when size.X >= 1f && size.Y >= 1f:
                    Add(new ColliderDef { Shape = ColliderShapes.Rect, Center = new[] { c.X, c.Y }, Size = new[] { size.X, size.Y } });
                    break;
                case StudioTool.Ellipse when shift && size.X >= 2f:
                    Add(new ColliderDef { Shape = ColliderShapes.Circle, Center = new[] { c.X, c.Y }, Radius = Mathf.Round(size.X) / 2f });
                    break;
                case StudioTool.Ellipse when size.X >= 2f && size.Y >= 2f:
                    Add(new ColliderDef { Shape = ColliderShapes.Ellipse, Center = new[] { c.X, c.Y }, Size = new[] { size.X, size.Y } });
                    break;
                case StudioTool.Circle when a.DistanceTo(b) >= 1f:
                    Add(new ColliderDef { Shape = ColliderShapes.Circle, Center = new[] { a.X, a.Y }, Radius = Mathf.Round(a.DistanceTo(b) * 2f) / 2f });
                    break;
                case StudioTool.Capsule when size.X >= 2f && size.Y >= size.X:
                    Add(new ColliderDef { Shape = ColliderShapes.Capsule, Center = new[] { c.X, c.Y }, Radius = size.X * 0.5f, Height = size.Y });
                    break;
                case StudioTool.TopEdge when Mathf.Abs(b.X - a.X) >= 2f:
                    TopEdge(a.X, b.X);
                    break;
            }
        }
        _dragVertex = _dragVertex >= 0 && Tool == StudioTool.Edit ? _dragVertex : -1;
    }

    /// <summary>Ends the pen: a polygon (3+ points), a polyline or a bezier (2+ anchors).</summary>
    public void FinishPen()
    {
        if (Tool == StudioTool.Polygon && _pen.Count >= 3)
            Add(new ColliderDef { Shape = ColliderShapes.Polygon, Points = ToArray(_pen) });
        else if (Tool == StudioTool.Polyline && _pen.Count >= 2)
            Add(new ColliderDef { Shape = ColliderShapes.Polyline, Points = ToArray(_pen) });
        else if (Tool == StudioTool.Bezier && _pen.Count >= 2)
        {
            // Anchors with straight handles a third of the way along: drag them in Vertex edit.
            var pts = new List<Vector2> { _pen[0] };
            for (int i = 1; i < _pen.Count; i++)
            {
                Vector2 p0 = _pen[i - 1], p1 = _pen[i];
                pts.Add(p0.Lerp(p1, 1f / 3f));
                pts.Add(p0.Lerp(p1, 2f / 3f));
                pts.Add(p1);
            }
            Add(new ColliderDef { Shape = ColliderShapes.Bezier, Points = ToArray(pts) });
        }
        _pen.Clear();
    }

    private static float[][] ToArray(List<Vector2> pts)
    {
        var a = new float[pts.Count][];
        for (int i = 0; i < pts.Count; i++) a[i] = new[] { pts[i].X, pts[i].Y };
        return a;
    }

    private void PickVertex(Vector2 k, bool insert)
    {
        float reach = 8f / _zoom;
        for (int s = Kind.Colliders.Count - 1; s >= 0; s--)
        {
            ColliderDef c = Kind.Colliders[s];
            if (c.Points == null) continue;
            for (int i = 0; i < c.Points.Length; i++)
                if (new Vector2(c.Points[i][0], c.Points[i][1]).DistanceTo(k) <= reach)
                {
                    Selected = s;
                    _dragVertex = i;
                    _vx.SetValueNoSignal(c.Points[i][0]);
                    _vy.SetValueNoSignal(c.Points[i][1]);
                    RefreshList();
                    return;
                }
            if (!insert) continue;
            int edges = c.Shape == ColliderShapes.Polygon ? c.Points.Length : c.Points.Length - 1;
            for (int i = 0; i < edges; i++)
            {
                var a = new MapPoint(c.Points[i][0], c.Points[i][1]);
                var b = new MapPoint(c.Points[(i + 1) % c.Points.Length][0], c.Points[(i + 1) % c.Points.Length][1]);
                if (MapGeometry.DistanceToSegment(new MapPoint(k.X, k.Y), a, b) > reach) continue;
                var list = new List<float[]>(c.Points);
                list.Insert(i + 1, new[] { k.X, k.Y });
                c.Points = list.ToArray();
                Selected = s;
                _dragVertex = i + 1;
                RefreshList();
                return;
            }
        }
        _dragVertex = -1;
    }

    private void DragVertex(Vector2 k)
    {
        if (Selected < 0 || Selected >= Kind.Colliders.Count) return;
        ColliderDef c = Kind.Colliders[Selected];
        if (c.Points == null || _dragVertex >= c.Points.Length) return;
        c.Points[_dragVertex] = new[] { k.X, k.Y };
        _vx.SetValueNoSignal(k.X);
        _vy.SetValueNoSignal(k.Y);
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return;
        StudioTool? tool = key.Keycode switch
        {
            Key.V => StudioTool.Edit, Key.P => StudioTool.Polygon, Key.L => StudioTool.Polyline, Key.B => StudioTool.Bezier,
            Key.C or Key.E => StudioTool.Ellipse, Key.R => StudioTool.Rect, Key.K => StudioTool.Capsule, Key.T => StudioTool.TopEdge,
            Key.S when !key.CtrlPressed && !key.MetaPressed => StudioTool.Socket, Key.X => StudioTool.Test, _ => null,
        };
        if (tool != null) SetTool(tool.Value);
        else if (key.Keycode == Key.Enter || key.Keycode == Key.KpEnter) FinishPen();
        else if (key.Keycode == Key.M) MirrorSelected();
        else if (key.Keycode == Key.S && (key.CtrlPressed || key.MetaPressed)) Save();
        else if (key.Keycode == Key.Backspace && _pen.Count > 0) _pen.RemoveAt(_pen.Count - 1);   // the pen's last point back
        else if (key.Keycode == Key.Delete || key.Keycode == Key.Backspace)
        {
            if (_dragVertex >= 0 && Selected >= 0 && Kind.Colliders[Selected].Points is float[][] pts && pts.Length > 2)
            {
                var list = new List<float[]>(pts);
                list.RemoveAt(_dragVertex);
                Kind.Colliders[Selected].Points = list.ToArray();
                _dragVertex = -1;
                RefreshList();
            }
            else DeleteSelected();
        }
        else if (key.Keycode == Key.Escape) { if (_pen.Count > 0) _pen.Clear(); else Close(); }
        else return;
        GetViewport().SetInputAsHandled();
        _canvas.QueueRedraw();
    }

    // ---------------------------------------------------------------- the drop test

    /// <summary>Drops a 2 m body (Pomegraknight's 1.5 × 2 m box) with its feet at kind point
    /// <paramref name="feet"/>; it falls under the game's gravity onto the kind's colliders.</summary>
    public void StartTest(Vector2 feet)
    {
        StopTest();
        _testWorld = new Node2D { Name = "StudioTest", Position = TestOrigin };
        AddChild(_testWorld);
        // The draft, under an id of its own, so its colliders are sampled as drawn without the
        // registry's real kind changing before Save.
        ObjectKind draft = ObjectKindJson.Parse(ObjectKindJson.Write(Kind));
        draft.Id = "studio.draft";
        ObjectKindRegistry.Register(draft);
        var o = new PlacedObject { Id = "test", Kind = draft.Id };
        var doc = MapDocument.CreateNew("studio test");
        doc.Layers.RemoveAll(l => l.Role != MapLayerData.RoleBattlefield);
        MapLayerData field = MapDocumentQueries.Battlefield(doc);
        field.Objects = new List<PlacedObject> { o };
        MapObjectPhysics.Build(doc, _testWorld, null, "ColliderStudio");
        _testBody = new StudioTestBody { Position = feet - new Vector2(0f, TestBodySize.Y * 0.5f) };
        _testBody.SetCollisionMaskValue(Units.LayerGround, true);
        _testBody.SetCollisionMaskValue(Units.LayerPlatform, true);
        _testBody.CollisionLayer = 0;
        _testBody.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = TestBodySize } });
        _testWorld.AddChild(_testBody);
    }

    public void StopTest()
    {
        if (_testWorld != null && IsInstanceValid(_testWorld)) _testWorld.QueueFree();
        _testWorld = null;
        _testBody = null;
    }

    /// <summary>The test body's feet in the kind's frame, or null.</summary>
    public Vector2? TestFeet => _testBody != null && IsInstanceValid(_testBody)
        ? _testBody.Position + new Vector2(0f, TestBodySize.Y * 0.5f) : null;

    public bool TestOnFloor => _testBody != null && IsInstanceValid(_testBody) && _testBody.IsOnFloor();

    public override void _Process(double delta)
    {
        if (_testBody != null) _canvas?.QueueRedraw();
    }

    // ---------------------------------------------------------------- save

    public bool CanSave(out string why)
    {
        why = null;
        if (OS.HasFeature("template"))
        {
            why = "This build runs from an exported package: kinds can only be saved when the game runs from the project (a dev run).";
            return false;
        }
        if (string.IsNullOrEmpty(SavePath))
        {
            why = "This kind has no file (a tile-kind adapter): make it a kind first (objectkit.py new), then rig it here.";
            return false;
        }
        return true;
    }

    /// <summary>Writes the kind (§11): every collider must sample; then the registry reloads.</summary>
    public bool Save()
    {
        if (!CanSave(out string why)) { Say(why); return false; }
        foreach (string problem in ObjectKindRegistry.ValidateKind(Kind, ProjectSettings.GlobalizePath("res://")))
        {
            Say("Not saved — " + problem);
            return false;
        }
        try
        {
            ObjectKindJson.Save(Kind, SavePath);
        }
        catch (Exception e)
        {
            Say("Not saved — " + e.Message);
            return false;
        }
        _saved = true;
        if (SavePath.StartsWith(ObjectKindCatalog.AbsoluteRoot, StringComparison.Ordinal)) ObjectKindCatalog.Reload();
        Say($"Saved {Path.GetFileName(SavePath)} ({Kind.Colliders.Count} colliders, {Kind.Sockets.Count} sockets)");
        return true;
    }

    private void Close()
    {
        StopTest();
        Closed?.Invoke(_saved);
        QueueFree();
    }

    // ---------------------------------------------------------------- drawing

    private void DrawCanvas()
    {
        Control c = _canvas;
        if (!_fitted) FitView();   // the first draw with a real size frames the art
        // checkerboard
        float cell = 16f;
        for (float y = 0; y < c.Size.Y; y += cell)
        for (float x = 0; x < c.Size.X; x += cell)
            c.DrawRect(new Rect2(x, y, cell, cell), ((int)(x / cell) + (int)(y / cell)) % 2 == 0 ? new Color(0.22f, 0.22f, 0.25f) : new Color(0.27f, 0.27f, 0.3f));

        if (_texture != null)
            c.DrawTextureRect(_texture, new Rect2(ToCanvas(-PivotPx()), _texture.GetSize() * _zoom), false);

        // 1 m grid (and the 1 px grid when zoomed in), centred on the pivot
        Vector2 a = ToKind(Vector2.Zero), b = ToKind(c.Size);
        float step = _zoom >= 8f ? 1f : MapGrid.PixelsPerCell;
        for (float x = Mathf.Floor(a.X / step) * step; x <= b.X; x += step)
            c.DrawLine(ToCanvas(new Vector2(x, a.Y)), ToCanvas(new Vector2(x, b.Y)), new Color(1f, 1f, 1f, step > 1f ? 0.12f : 0.06f));
        for (float y = Mathf.Floor(a.Y / step) * step; y <= b.Y; y += step)
            c.DrawLine(ToCanvas(new Vector2(a.X, y)), ToCanvas(new Vector2(b.X, y)), new Color(1f, 1f, 1f, step > 1f ? 0.12f : 0.06f));

        for (int i = 0; i < Kind.Colliders.Count; i++)
        {
            ColliderDef def = Kind.Colliders[i];
            SampledCollider s = ColliderSampling.Sample(def, null, out _);
            Color color = s != null ? MapObjectArt.RoleColor(s) : Colors.Red;
            if (s != null && s.Role == ColliderRoles.Solid)
                foreach (string tag in ColliderTags.Standable) if (s.HasTag(tag)) color = new Color("5DBB63");
            if (s != null)
            {
                MapPoint[] outline = s.Outline();
                var pts = new Vector2[outline.Length + (s.IsClosed ? 1 : 0)];
                for (int k = 0; k < outline.Length; k++) pts[k] = ToCanvas(new Vector2(outline[k].X, outline[k].Y));
                if (s.IsClosed && outline.Length > 0) pts[^1] = pts[0];
                if (s.IsClosed && pts.Length >= 4)
                {
                    var poly = new Vector2[outline.Length];
                    Array.Copy(pts, poly, outline.Length);
                    if (Geometry2D.TriangulatePolygon(poly).Length > 0) c.DrawColoredPolygon(poly, color with { A = 0.25f });
                }
                if (pts.Length >= 2) c.DrawPolyline(pts, color, i == Selected ? 3f : 2f, true);
            }
            foreach (Vector2 v in Vertices(def))
                c.DrawRect(new Rect2(ToCanvas(v) - new Vector2(3f, 3f), new Vector2(6f, 6f)), i == Selected ? Colors.White : color);
        }
        foreach (SocketDef sock in Kind.Sockets)
        {
            Vector2 p = ToCanvas(new Vector2(sock.Point.X, sock.Point.Y));
            c.DrawCircle(p, 6f, new Color(0.1f, 0.1f, 0.12f));
            c.DrawArc(p, 6f, 0f, Mathf.Tau, 16, Colors.White, 2f);
            c.DrawString(ThemeDB.FallbackFont, p + new Vector2(9f, 5f), sock.Name, HorizontalAlignment.Left, -1, 13, Colors.White);
        }

        // the pivot
        Vector2 pv = ToCanvas(Vector2.Zero);
        c.DrawLine(pv - new Vector2(10f, 0f), pv + new Vector2(10f, 0f), new Color("FF5A5A"), 2f);
        c.DrawLine(pv - new Vector2(0f, 10f), pv + new Vector2(0f, 10f), new Color("FF5A5A"), 2f);

        // the pen and drags: the points so far, a rubber band to the cursor and — for a polygon —
        // the closing side back to the first point, which is ringed (a click on it closes)
        for (int i = 0; i < _pen.Count; i++)
        {
            c.DrawCircle(ToCanvas(_pen[i]), 4f, Colors.Yellow);
            if (i > 0) c.DrawLine(ToCanvas(_pen[i - 1]), ToCanvas(_pen[i]), Colors.Yellow, 2f);
        }
        if (_pen.Count > 0)
        {
            Vector2 cursor = ToCanvas(SnapPoint(ToKind(_mouse)));
            c.DrawDashedLine(ToCanvas(_pen[^1]), cursor, new Color(1f, 1f, 0.4f, 0.8f), 1.5f, 6f);
            if (Tool == StudioTool.Polygon && _pen.Count >= 2)
            {
                c.DrawDashedLine(cursor, ToCanvas(_pen[0]), new Color(1f, 1f, 0.4f, 0.4f), 1.5f, 6f);
                c.DrawArc(ToCanvas(_pen[0]), 8f, 0f, Mathf.Tau, 20, Colors.Yellow, 2f, true);
            }
        }
        if (_dragFrom is Vector2 from)
        {
            Vector2 to = SnapPoint(ToKind(_mouse));
            if (Input.IsKeyPressed(Key.Shift) && Tool is StudioTool.Rect or StudioTool.Ellipse) to = Squared(from, to);
            var box = new Rect2(ToCanvas(from), (to - from) * _zoom).Abs();
            if (Tool == StudioTool.Ellipse)
            {
                var ring = new Vector2[49];
                for (int i = 0; i <= 48; i++)
                {
                    float t = i / 48f * Mathf.Tau;
                    ring[i] = box.GetCenter() + new Vector2(Mathf.Cos(t) * box.Size.X * 0.5f, Mathf.Sin(t) * box.Size.Y * 0.5f);
                }
                c.DrawPolyline(ring, Colors.Yellow, 1.5f, true);
                c.DrawRect(box, new Color(1f, 1f, 0.4f, 0.35f), false, 1f);
            }
            else c.DrawRect(box, Colors.Yellow, false, 1.5f);
        }

        if (TestFeet is Vector2 feet)
        {
            Vector2 tl = ToCanvas(feet - new Vector2(TestBodySize.X * 0.5f, TestBodySize.Y));
            c.DrawRect(new Rect2(tl, TestBodySize * _zoom), new Color(1f, 0.45f, 0.3f, 0.55f));
            c.DrawRect(new Rect2(tl, TestBodySize * _zoom), new Color(1f, 0.6f, 0.4f), false, 2f);
        }
    }
}

/// <summary>The studio's drop-test body: falls under the game's gravity and lands like a fighter
/// (floor angle 45°, the fighter's floor snap).</summary>
public partial class StudioTestBody : CharacterBody2D
{
    public override void _Ready() => FloorSnapLength = Units.FloorSnapPx;

    public override void _PhysicsProcess(double delta)
    {
        Velocity = new Vector2(0f, IsOnFloor() ? 0f : Mathf.Min(Velocity.Y + Units.Gravity * (float)delta, Units.Px(30f)));
        MoveAndSlide();
    }
}
