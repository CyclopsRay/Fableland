namespace Fableland.MapCreation.Editor;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// MapObjects.gdd §10 — what the Objects mode does to the selection, each as ONE undo step:
/// flip, nudge, turn, move to numbers, duplicate, delete, bring forward / send back (list order is
/// draw order), drop onto the surface below, detach from a parent. The keys (`MapEditor`) and the
/// inspector's buttons both call these.
/// </summary>
public static class ObjectActions
{
    /// <summary>Runs <paramref name="change"/> on the current layer's objects and records it as
    /// one step when it changed anything.</summary>
    public static void Edit(EditorState state, string name, Action<MapLayerData, List<PlacedObject>> change)
    {
        MapLayerData layer = state.CurrentLayer;
        if (layer == null) return;
        List<PlacedObject> before = ObjectEditing.CloneAll(layer.Objects);
        var selection = new HashSet<string>(state.ObjectSelection);
        change(layer, state.SelectedObjects());
        if (layer.Objects is { Count: 0 }) layer.Objects = null;
        if (ObjectsCommand.Changed(before, layer.Objects))
            state.Commands.Push(new ObjectsCommand(state, state.CurrentLayerIndex, before, selection, name));
        state.RaiseStateChanged();
    }

    public static void Flip(EditorState state) =>
        Edit(state, "Flip objects", (_, sel) => { foreach (PlacedObject o in sel) o.FlipX = !o.FlipX; });

    public static void Nudge(EditorState state, float dx, float dy) =>
        Edit(state, "Nudge objects", (layer, sel) =>
        {
            foreach (PlacedObject o in sel)
            {
                if (o.Parent != null && state.ObjectSelection.Contains(o.Parent)) continue;
                o.X += dx;
                o.Y += dy;
                if (o.Parent == null)
                {
                    o.X = Math.Clamp(o.X, 0f, layer.GridW * MapGrid.PixelsPerCell);
                    o.Y = Math.Clamp(o.Y, 0f, layer.GridH * MapGrid.PixelsPerCell);
                }
            }
        });

    public static void Delete(EditorState state) =>
        Edit(state, "Delete objects", (layer, sel) =>
        {
            Remove(layer, new HashSet<string>(state.ObjectSelection));
            state.ObjectSelection.Clear();
        });

    /// <summary>Takes the objects <paramref name="gone"/> off the layer (no undo step of its own: the
    /// caller records one). A child of a removed object is detached where it stands, not removed with it.</summary>
    public static void Remove(MapLayerData layer, HashSet<string> gone)
    {
        if (layer?.Objects == null || gone == null || gone.Count == 0) return;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        foreach (PlacedObject o in layer.Objects)
        {
            if (gone.Contains(o.Id) || o.Parent == null || !gone.Contains(o.Parent)) continue;
            ObjectFrame frame = ObjectPlacement.FrameOf(o, index);
            o.Parent = null; o.Socket = null;
            o.X = frame.Origin.X; o.Y = frame.Origin.Y; o.Rot = MapObjectValidation.NormalizeDegrees(frame.RotDeg); o.FlipX = frame.Flip;
        }
        layer.Objects.RemoveAll(o => gone.Contains(o.Id));
    }

    public static void Duplicate(EditorState state) =>
        Edit(state, "Duplicate objects", (layer, sel) =>
        {
            var map = new Dictionary<string, string>();
            var copies = new List<PlacedObject>();
            foreach (PlacedObject o in sel)
            {
                PlacedObject copy = ObjectEditing.Clone(o);
                copy.Id = ObjectEditing.NewId(layer);
                map[o.Id] = copy.Id;
                if (copy.Parent == null) copy.X = Math.Min(copy.X + MapGrid.PixelsPerCell, layer.GridW * MapGrid.PixelsPerCell);
                layer.Objects.Add(copy);
                copies.Add(copy);
            }
            foreach (PlacedObject c in copies)   // a copied child of a copied parent rides the copy
                if (c.Parent != null && map.TryGetValue(c.Parent, out string parentCopy)) c.Parent = parentCopy;
            state.ObjectSelection.Clear();
            foreach (PlacedObject c in copies) state.ObjectSelection.Add(c.Id);
        });

    /// <summary>Moves the selection one step later (+1, drawn in front) or earlier (−1) in the list.</summary>
    public static void Reorder(EditorState state, int step) =>
        Edit(state, step > 0 ? "Bring forward" : "Send back", (layer, sel) =>
        {
            List<PlacedObject> list = layer.Objects;
            if (list == null) return;
            if (step > 0)
            {
                for (int i = list.Count - 2; i >= 0; i--)
                    if (state.ObjectSelection.Contains(list[i].Id) && !state.ObjectSelection.Contains(list[i + 1].Id))
                        (list[i], list[i + 1]) = (list[i + 1], list[i]);
            }
            else
            {
                for (int i = 1; i < list.Count; i++)
                    if (state.ObjectSelection.Contains(list[i].Id) && !state.ObjectSelection.Contains(list[i - 1].Id))
                        (list[i], list[i - 1]) = (list[i - 1], list[i]);
            }
        });

    public static void DropToSurface(EditorState state) =>
        Edit(state, "Drop to surface", (layer, sel) =>
        {
            foreach (PlacedObject o in sel)
            {
                if (o.Parent != null) continue;
                if (ObjectEditing.SurfaceBelow(layer, new MapPoint(o.X, o.Y), new List<PlacedObject> { o }) is float y) o.Y = y;
            }
        });

    public static void Detach(EditorState state) =>
        Edit(state, "Detach", (layer, sel) =>
        {
            Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
            foreach (PlacedObject o in sel)
            {
                if (o.Parent == null) continue;
                ObjectFrame frame = ObjectPlacement.FrameOf(o, index);
                o.Parent = null; o.Socket = null;
                o.X = frame.Origin.X; o.Y = frame.Origin.Y; o.Rot = MapObjectValidation.NormalizeDegrees(frame.RotDeg); o.FlipX = frame.Flip;
            }
        });

    public static void SelectAll(EditorState state)
    {
        state.ObjectSelection.Clear();
        if (state.CurrentLayer?.Objects != null)
            foreach (PlacedObject o in state.CurrentLayer.Objects) state.ObjectSelection.Add(o.Id);
        state.RaiseStateChanged();
    }
}

/// <summary>
/// MapObjects.gdd §10 — the selected object's bar at the top of the right column (owner,
/// 2026-12-01: "simplify the right part"): shown only while something is selected in the Objects
/// mode. A title (id · kind), X / Y in metres and the turn, one row of icon actions — flip,
/// duplicate, delete, forward, back, drop onto the surface, detach, edit its collision in the
/// studio — their names after a 1 s hover, and the parent's line only when it is attached.
/// </summary>
public sealed class ObjectInspector
{
    private readonly EditorState _state;
    private readonly Action<ObjectKind> _openStudio;
    private readonly VBoxContainer _root;
    private readonly Label _title;
    private readonly SpinBox _x, _y, _rot;
    private readonly Button _flip;
    private readonly Label _parent;
    private readonly Button _detach;
    private readonly Button _collision;
    private bool _syncing;

    public ObjectInspector(EditorState state, Control container, Action<ObjectKind> openStudio = null)
    {
        _state = state;
        _openStudio = openStudio;
        _root = new VBoxContainer { Visible = false };
        _root.AddThemeConstantOverride("separation", 3);
        container.AddChild(_root);
        _title = new Label { Text = "Object", ClipText = true, CustomMinimumSize = new Vector2(200f, 0f) };
        _title.AddThemeFontSizeOverride("font_size", 13);
        _title.AddThemeColorOverride("font_color", new Color("F2D16B"));
        _root.AddChild(_title);

        var numbers = new HBoxContainer();
        numbers.AddThemeConstantOverride("separation", 2);
        _root.AddChild(numbers);
        SpinBox Number(string label, double min, double max, double step, Action<double> apply)
        {
            var l = new Label { Text = label };
            l.AddThemeFontSizeOverride("font_size", 12);
            numbers.AddChild(l);
            var spin = new SpinBox { MinValue = min, MaxValue = max, Step = step, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, AllowGreater = true, AllowLesser = true };
            spin.GetLineEdit().AddThemeFontSizeOverride("font_size", 12);
            spin.ValueChanged += v => { if (!_syncing) apply(v); };
            numbers.AddChild(spin);
            return spin;
        }
        _x = Number("X", 0, 1024, 0.01, v => Set("Move object", o => o.X = (float)(v * MapGrid.PixelsPerCell)));
        _y = Number("Y", 0, 512, 0.01, v => Set("Move object", o => o.Y = (float)(v * MapGrid.PixelsPerCell)));
        _rot = Number("°", -180, 180, 0.5, v => Set("Turn object", o => o.Rot = MapObjectValidation.NormalizeDegrees((float)v)));

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 2);
        _root.AddChild(actions);
        Button Icon(string icon, string name, Action run, bool toggle = false)
        {
            Button b = EditorIcons.Button(icon, name, toggle, side: 31f);
            b.Pressed += run;
            actions.AddChild(b);
            return b;
        }
        _flip = Icon("flip", "Flip (F)", () => { if (!_syncing) ObjectActions.Flip(_state); });
        Icon("duplicate", "Duplicate (Ctrl+D)", () => ObjectActions.Duplicate(_state));
        Icon("delete", "Delete (Del)", () => ObjectActions.Delete(_state));
        Icon("forward", "Bring forward (])", () => ObjectActions.Reorder(_state, 1));
        Icon("back", "Send back ([)", () => ObjectActions.Reorder(_state, -1));
        Icon("drop", "Drop onto the surface below (Shift while dragging)", () => ObjectActions.DropToSurface(_state));
        _detach = Icon("detach", "Detach from its parent", () => ObjectActions.Detach(_state));
        _collision = Icon("collision", "Edit its collision (the collider studio)", () =>
        {
            List<PlacedObject> sel = _state.SelectedObjects();
            if (sel.Count == 1 && ObjectKindRegistry.TryGet(sel[0].Kind, out ObjectKind kind)) _openStudio?.Invoke(kind);
        });

        _parent = new Label { ClipText = true, CustomMinimumSize = new Vector2(200f, 0f) };
        _parent.AddThemeFontSizeOverride("font_size", 11);
        _root.AddChild(_parent);
        _root.AddChild(new HSeparator());
        _state.StateChanged += Refresh;
        Refresh();
    }

    private void Set(string name, Action<PlacedObject> apply) =>
        ObjectActions.Edit(_state, name, (_, sel) => { foreach (PlacedObject o in sel) apply(o); });

    /// <summary>Whether the bar shows (the checks).</summary>
    public bool Shown => _root.IsVisibleInTree();

    private void Refresh()
    {
        List<PlacedObject> sel = _state.SelectedObjects();
        _root.Visible = _state.ActiveTool == EditorState.EditorTool.Objects && sel.Count > 0;
        if (!_root.Visible) return;
        bool one = sel.Count == 1;
        _syncing = true;
        if (one)
        {
            string name = ObjectKindRegistry.TryGet(sel[0].Kind, out ObjectKind kind) ? kind.DisplayName : sel[0].Kind;
            _title.Text = $"{name} · {sel[0].Id}";
            _title.TooltipText = sel[0].Kind;
        }
        else _title.Text = $"{sel.Count} objects";
        foreach (SpinBox s in new[] { _x, _y, _rot }) s.Editable = one;
        _collision.Disabled = !one;
        if (one)
        {
            PlacedObject o = sel[0];
            _x.Value = o.X / MapGrid.PixelsPerCell;
            _y.Value = o.Y / MapGrid.PixelsPerCell;
            _rot.Value = o.Rot;
            _flip.SetPressedNoSignal(o.FlipX);
            _parent.Text = o.Parent == null ? "" : $"on {o.Parent}{(o.Socket != null ? " · " + o.Socket : "")} — X/Y are the offset";
            _parent.Visible = o.Parent != null;
            _detach.Disabled = o.Parent == null;
        }
        else
        {
            _parent.Visible = false;
            _detach.Disabled = true;
        }
        _syncing = false;
    }
}
