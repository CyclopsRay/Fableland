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
            var gone = new HashSet<string>(state.ObjectSelection);
            // A child of a deleted object is detached where it stands, not deleted with it.
            Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
            foreach (PlacedObject o in layer.Objects ?? new List<PlacedObject>())
            {
                if (gone.Contains(o.Id) || o.Parent == null || !gone.Contains(o.Parent)) continue;
                ObjectFrame frame = ObjectPlacement.FrameOf(o, index);
                o.Parent = null; o.Socket = null;
                o.X = frame.Origin.X; o.Y = frame.Origin.Y; o.Rot = MapObjectValidation.NormalizeDegrees(frame.RotDeg); o.FlipX = frame.Flip;
            }
            layer.Objects?.RemoveAll(o => gone.Contains(o.Id));
            state.ObjectSelection.Clear();
        });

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
/// The Objects mode's inspector, under the Layers panel: the selection's kind and id, X / Y in
/// metres, its turn, flip, parent and socket, and the actions of <see cref="ObjectActions"/>.
/// A typed number is one undo step.
/// </summary>
public sealed class ObjectInspector
{
    private readonly EditorState _state;
    private readonly VBoxContainer _root;
    private readonly Label _title;
    private readonly SpinBox _x, _y, _rot;
    private readonly CheckBox _flip;
    private readonly Label _parent;
    private readonly Button _detach;
    private bool _syncing;

    public ObjectInspector(EditorState state, Control container)
    {
        _state = state;
        _root = new VBoxContainer { Visible = false };
        _root.AddThemeConstantOverride("separation", 3);
        container.AddChild(_root);
        _root.AddChild(new HSeparator());
        _title = new Label { Text = "Object", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _root.AddChild(_title);

        SpinBox Number(string label, double min, double max, double step, Action<double> apply)
        {
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(34f, 0f) });
            var spin = new SpinBox { MinValue = min, MaxValue = max, Step = step, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, AllowGreater = true, AllowLesser = true };
            spin.ValueChanged += v => { if (!_syncing) apply(v); };
            row.AddChild(spin);
            _root.AddChild(row);
            return spin;
        }
        _x = Number("X m", 0, 1024, 0.01, v => Set("Move object", o => o.X = (float)(v * MapGrid.PixelsPerCell)));
        _y = Number("Y m", 0, 512, 0.01, v => Set("Move object", o => o.Y = (float)(v * MapGrid.PixelsPerCell)));
        _rot = Number("Rot °", -180, 180, 0.5, v => Set("Turn object", o => o.Rot = MapObjectValidation.NormalizeDegrees((float)v)));
        _flip = new CheckBox { Text = "Flip (F)" };
        _flip.Toggled += on => { if (!_syncing) Set("Flip object", o => o.FlipX = on); };
        _root.AddChild(_flip);

        var parentRow = new HBoxContainer();
        _parent = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
        parentRow.AddChild(_parent);
        _detach = new Button { Text = "Detach" };
        _detach.Pressed += () => ObjectActions.Detach(_state);
        parentRow.AddChild(_detach);
        _root.AddChild(parentRow);

        var actions = new GridContainer { Columns = 2 };
        void Action(string text, string tip, Action run)
        {
            var b = new Button { Text = text, TooltipText = tip, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            b.Pressed += run;
            actions.AddChild(b);
        }
        Action("Duplicate", "Ctrl+D", () => ObjectActions.Duplicate(_state));
        Action("Delete", "Del", () => ObjectActions.Delete(_state));
        Action("Forward", "] — draw in front", () => ObjectActions.Reorder(_state, 1));
        Action("Back", "[ — draw behind", () => ObjectActions.Reorder(_state, -1));
        Action("Drop", "onto the surface below (Shift while dragging)", () => ObjectActions.DropToSurface(_state));
        _root.AddChild(actions);
        _title.TooltipText = "click: place (a kind armed) or pick · drag: move (Shift: onto the surface below; onto a socket: attach)\n" +
                             "○ handle: turn (Shift: 15°) · F flip · arrows 1 px (Shift ¼ m) · Tab: next under the cursor\n" +
                             "Ctrl+D duplicate · Del delete · [ ] draw order · Esc: put the kind down / deselect";
        _title.MouseFilter = Control.MouseFilterEnum.Pass;
        _state.StateChanged += Refresh;
        Refresh();
    }

    private void Set(string name, Action<PlacedObject> apply) =>
        ObjectActions.Edit(_state, name, (_, sel) => { foreach (PlacedObject o in sel) apply(o); });

    private void Refresh()
    {
        _root.Visible = _state.ActiveTool == EditorState.EditorTool.Objects;
        if (!_root.Visible) return;
        List<PlacedObject> sel = _state.SelectedObjects();
        bool one = sel.Count == 1;
        _syncing = true;
        _title.Text = sel.Count switch
        {
            0 => string.IsNullOrEmpty(_state.ObjectBrushKind) ? "No object selected" : "Placing " + _state.ObjectBrushKind,
            1 => $"{sel[0].Id} · {sel[0].Kind}",
            _ => $"{sel.Count} objects",
        };
        foreach (SpinBox s in new[] { _x, _y, _rot }) s.Editable = one;
        _flip.Disabled = sel.Count == 0;
        if (one)
        {
            PlacedObject o = sel[0];
            _x.Value = o.X / MapGrid.PixelsPerCell;
            _y.Value = o.Y / MapGrid.PixelsPerCell;
            _rot.Value = o.Rot;
            _flip.ButtonPressed = o.FlipX;
            _parent.Text = o.Parent == null ? "no parent" : $"on {o.Parent}{(o.Socket != null ? " · " + o.Socket : "")} (X/Y: offset)";
            _detach.Disabled = o.Parent == null;
        }
        else
        {
            _parent.Text = "";
            _detach.Disabled = true;
        }
        _syncing = false;
    }
}
