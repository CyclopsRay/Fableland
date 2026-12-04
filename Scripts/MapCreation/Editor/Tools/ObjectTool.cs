namespace Fableland.MapCreation.Editor.Tools;

using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Editor;

/// <summary>
/// MapObjects.gdd §10 — the Objects mode's mouse gestures. With a kind armed in the object
/// palette a click drops one at the cursor (snapped; Shift drops it onto the surface below).
/// Otherwise a click picks the topmost object whose art is opaque under the cursor (or whose
/// collider is, with the overlay on); Ctrl/Shift adds to the selection; dragging moves the
/// selection (snapped; Shift drops a lone object onto the surface), and letting go of a lone
/// object on a socket attaches it there; the round handle above a lone selection turns it
/// (Shift: 15° steps); a drag on empty canvas selects by box. Each gesture is ONE undo step
/// (<see cref="ObjectsCommand"/>). Keys (flip, nudge, order, duplicate, delete, Tab) live in
/// <see cref="MapEditor"/>, which owns keyboard routing.
/// </summary>
public sealed class ObjectTool : ToolBase
{
    private enum Gesture { None, Move, Rotate, Box }

    private Gesture _gesture;
    private List<PlacedObject> _before;
    private HashSet<string> _selectionBefore;
    private Vector2 _pressWorld;
    private readonly Dictionary<string, Vector2> _startPos = new();
    private float _startRot;
    private float _pressAngle;
    private bool _additive;

    /// <summary>Screen px within which a dragged object's pivot attaches to a socket.</summary>
    public const float AttachRadius = 14f;

    public ObjectTool(EditorState state, GridView view) : base(state, view) { }

    /// <summary>Where an armed kind would be dropped for the cursor at <paramref name="world"/>:
    /// snapped, or (Shift held) slid down onto the first surface below.</summary>
    public static MapPoint PlacePoint(EditorState state, MapLayerData layer, Vector2 world)
    {
        MapPoint at = ObjectEditing.Snap(new MapPoint(world.X, world.Y), state.ObjectSnapIndex);
        if (Input.IsKeyPressed(Key.Shift) && ObjectEditing.SurfaceBelow(layer, at) is float y) at = new MapPoint(at.X, y);
        return at;
    }

    /// <summary>Places a kind at the cursor's world point — snapped, or (Shift) onto the surface
    /// below — selects it, and records it as one undo step. A click with an armed kind and a
    /// library tile dropped on the canvas both come here.</summary>
    public static PlacedObject PlaceKind(EditorState state, string kindId, Vector2 world)
    {
        MapLayerData layer = state.CurrentLayer;
        if (layer == null || string.IsNullOrEmpty(kindId) || !ObjectKindRegistry.TryGet(kindId, out _)) return null;
        List<PlacedObject> before = ObjectEditing.CloneAll(layer.Objects);
        var selectionBefore = new HashSet<string>(state.ObjectSelection);
        MapPoint at = PlacePoint(state, layer, world);
        var placed = new PlacedObject { Id = ObjectEditing.NewId(layer), Kind = kindId, X = at.X, Y = at.Y };
        // A kind with settings (a haunted vine): the next copy gets what its ⚙ last set with nothing selected.
        if (state.KindSettings.TryGetValue(kindId, out Dictionary<string, string> settings) && ObjectKindRegistry.TryGet(kindId, out ObjectKind kind))
            ObstacleSettings.Apply(placed, Fableland.Data.ObstacleSpec.FromProps(settings, ObstacleSettings.Defaults(kind)));
        layer.Objects ??= new List<PlacedObject>();
        layer.Objects.Add(placed);
        state.ObjectSelection.Clear();
        state.ObjectSelection.Add(placed.Id);
        state.Commands.Push(new ObjectsCommand(state, state.CurrentLayerIndex, before, selectionBefore, $"Place {kindId}"));
        return placed;
    }

    public override void OnPressed(Vector2I cell, InputEventMouseButton ev)
    {
        MapLayerData layer = State.CurrentLayer;
        if (layer == null) return;
        Vector2 world = View.ScreenToWorld(ev.Position);
        _pressWorld = world;
        // Editing happens at rest: a click stops the motion preview (§10) and shows t = 0.
        if (State.MotionTime != 0) { State.MotionTime = 0; State.MotionPlaying = false; }
        _before = ObjectEditing.CloneAll(layer.Objects);
        _selectionBefore = new HashSet<string>(State.ObjectSelection);
        _additive = ev.CtrlPressed || ev.MetaPressed || ev.ShiftPressed;

        // Place.
        if (!string.IsNullOrEmpty(State.ObjectBrushKind) && ObjectKindRegistry.TryGet(State.ObjectBrushKind, out _))
        {
            _before = null;
            PlaceKind(State, State.ObjectBrushKind, world);
            return;
        }

        // The rotate handle of a lone selection.
        List<PlacedObject> selected = State.SelectedObjects();
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        if (selected.Count == 1 && ObjectKindRegistry.TryGet(selected[0].Kind, out ObjectKind selKind))
        {
            Vector2 handle = View.RotateHandleOf(selected[0], selKind, ObjectPlacement.FrameOf(selected[0], index));
            if (handle.DistanceTo(ev.Position) <= GridView.RotateHandleRadius + 4f)
            {
                _gesture = Gesture.Rotate;
                _startRot = selected[0].Rot;
                MapPoint p = ObjectPlacement.FrameOf(selected[0], index).Origin;
                _pressAngle = Mathf.RadToDeg((world - new Vector2(p.X, p.Y)).Angle());
                return;
            }
        }

        // Pick.
        PlacedObject hit = PickTopmost(layer, world, cycleFrom: null);
        if (hit == null)
        {
            if (!_additive) State.ObjectSelection.Clear();
            _gesture = Gesture.Box;
            View.ObjectBox = new Rect2(world, Vector2.Zero);
            return;
        }
        if (_additive)
        {
            if (!State.ObjectSelection.Remove(hit.Id)) State.ObjectSelection.Add(hit.Id);
        }
        else if (!State.ObjectSelection.Contains(hit.Id))
        {
            State.ObjectSelection.Clear();
            State.ObjectSelection.Add(hit.Id);
        }
        _gesture = Gesture.Move;
        _startPos.Clear();
        foreach (PlacedObject o in State.SelectedObjects()) _startPos[o.Id] = new Vector2(o.X, o.Y);
        View.ShowSockets = State.ObjectSelection.Count == 1;
    }

    public override void OnDragged(Vector2I cell)
    {
        MapLayerData layer = State.CurrentLayer;
        if (layer == null) return;
        Vector2 world = View.MouseWorld;
        switch (_gesture)
        {
            case Gesture.Move:
                MoveSelection(layer, world);
                break;
            case Gesture.Rotate:
            {
                List<PlacedObject> sel = State.SelectedObjects();
                if (sel.Count != 1) break;
                Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
                ObjectFrame frame = ObjectPlacement.FrameOf(sel[0], index);
                ObjectFrame socket = ObjectPlacement.AttachFrame(sel[0], index);
                Vector2 from = new(frame.Origin.X, frame.Origin.Y);
                // The turn follows the cursor round the pivot from where the handle was grabbed;
                // a mirrored socket frame turns the other way.
                float delta = Mathf.RadToDeg((world - from).Angle()) - _pressAngle;
                float own = _startRot + (socket.Flip ? -delta : delta);
                if (Input.IsKeyPressed(Key.Shift)) own = Mathf.Round(own / 15f) * 15f;
                sel[0].Rot = MapObjectValidation.NormalizeDegrees(Mathf.Round(own * 10f) / 10f);
                break;
            }
            case Gesture.Box:
                View.ObjectBox = new Rect2(_pressWorld, world - _pressWorld).Abs();
                break;
        }
        View.QueueRedraw();
    }

    public override void OnReleased(Vector2I cell)
    {
        MapLayerData layer = State.CurrentLayer;
        Gesture gesture = _gesture;
        _gesture = Gesture.None;
        View.ShowSockets = false;
        if (layer == null) return;

        if (gesture == Gesture.Box && View.ObjectBox is Rect2 box)
        {
            View.ObjectBox = null;
            Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
            if (layer.Objects != null && box.Size.Length() > 2f)
                foreach (PlacedObject o in layer.Objects)
                {
                    MapPoint p = ObjectPlacement.FrameOf(o, index).Origin;
                    if (box.HasPoint(new Vector2(p.X, p.Y))) State.ObjectSelection.Add(o.Id);
                }
            return;
        }

        if (gesture == Gesture.Move)
        {
            List<PlacedObject> sel = State.SelectedObjects();
            if (sel.Count == 1 && TrySocketUnder(layer, sel[0], out PlacedObject owner, out string socket))
            {
                sel[0].Parent = owner.Id;
                sel[0].Socket = socket;
                sel[0].X = 0f;
                sel[0].Y = 0f;
                sel[0].Rot = 0f;
            }
            Commit(sel.Count == 1 && sel[0].Parent != null && !_before.Exists(b => b.Id == sel[0].Id && b.Parent == sel[0].Parent)
                ? $"Attach {sel[0].Kind}" : "Move objects");
            return;
        }
        if (gesture == Gesture.Rotate) Commit("Turn object");
    }

    public override void OnDeactivated()
    {
        View.ObjectBox = null;
        View.ShowSockets = false;
        _gesture = Gesture.None;
    }

    private void MoveSelection(MapLayerData layer, Vector2 world)
    {
        Vector2 delta = world - _pressWorld;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        bool drop = Input.IsKeyPressed(Key.Shift) && _startPos.Count == 1;
        foreach (PlacedObject o in State.SelectedObjects())
        {
            if (!_startPos.TryGetValue(o.Id, out Vector2 start)) continue;
            if (o.Parent != null && State.ObjectSelection.Contains(o.Parent)) continue;   // rides its parent
            if (o.Parent == null)
            {
                MapPoint p = ObjectEditing.Snap(new MapPoint(start.X + delta.X, start.Y + delta.Y), State.ObjectSnapIndex);
                if (drop && ObjectEditing.SurfaceBelow(layer, p, new List<PlacedObject> { o }) is float y) p = new MapPoint(p.X, y);
                o.X = Mathf.Clamp(p.X, 0f, layer.GridW * MapGrid.PixelsPerCell);
                o.Y = Mathf.Clamp(p.Y, 0f, layer.GridH * MapGrid.PixelsPerCell);
            }
            else
            {
                // A child keeps an offset in its socket's frame: turn the world drag into it.
                ObjectFrame socket = ObjectPlacement.AttachFrame(o, index);
                MapPoint local = new MapPoint(delta.X, delta.Y).Rotated(-socket.RotDeg);
                if (socket.Flip) local = new MapPoint(-local.X, local.Y);
                MapPoint p = ObjectEditing.Snap(new MapPoint(start.X + local.X, start.Y + local.Y), State.ObjectSnapIndex);
                o.X = p.X;
                o.Y = p.Y;
            }
        }
    }

    /// <summary>Is the dragged object's pivot on another object's socket?</summary>
    private bool TrySocketUnder(MapLayerData layer, PlacedObject moved, out PlacedObject owner, out string socket)
    {
        owner = null;
        socket = null;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        MapPoint pivot = ObjectPlacement.FrameOf(moved, index).Origin;
        Vector2 at = View.WorldToScreen(new Vector2(pivot.X, pivot.Y));
        float best = AttachRadius;
        foreach ((PlacedObject o, string s, Vector2 world) in View.SocketsOf(layer))
        {
            if (o == moved || IsDescendant(o, moved, index)) continue;
            float d = View.WorldToScreen(world).DistanceTo(at);
            if (d > best) continue;
            best = d;
            owner = o;
            socket = s;
        }
        return owner != null;
    }

    private static bool IsDescendant(PlacedObject candidate, PlacedObject of, Dictionary<string, PlacedObject> index)
    {
        for (PlacedObject at = candidate; at?.Parent != null && index.TryGetValue(at.Parent, out PlacedObject p); at = p)
            if (p == of) return true;
        return false;
    }

    /// <summary>The topmost object under <paramref name="world"/>: by opaque art, or by collider with
    /// the overlay on. With <paramref name="cycleFrom"/> set, the next one down the stack (Tab).</summary>
    public PlacedObject PickTopmost(MapLayerData layer, Vector2 world, PlacedObject cycleFrom)
    {
        List<PlacedObject> stack = StackAt(layer, world);
        if (stack.Count == 0) return null;
        if (cycleFrom == null) return stack[0];
        int i = stack.IndexOf(cycleFrom);
        return stack[(i + 1) % stack.Count];
    }

    /// <summary>Every object under the point, topmost first.</summary>
    public List<PlacedObject> StackAt(MapLayerData layer, Vector2 world) => StackAt(State, View, layer, world);

    /// <summary>Every object under the point, topmost first: by opaque art, or by collider with the
    /// overlay on (markers and art-less greyboxes always). The Eraser and the Eyedropper ask it too
    /// (v0.16.11), so every tool sees the same object under the cursor.</summary>
    public static List<PlacedObject> StackAt(EditorState state, GridView view, MapLayerData layer, Vector2 world)
    {
        var stack = new List<PlacedObject>();
        if (layer?.Objects == null || view == null) return stack;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        var byCollider = new HashSet<PlacedObject>(ObjectEditing.PickByCollider(layer, new MapPoint(world.X, world.Y), 6f / view.Zoom));
        for (int i = layer.Objects.Count - 1; i >= 0; i--)
        {
            PlacedObject o = layer.Objects[i];
            if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
            bool art = view.ArtOpaqueAt(o, kind, ObjectPlacement.FrameOf(o, index), world);
            bool shapes = byCollider.Contains(o) && (state.ShowEffectAreas || kind.Art == null || kind.IsMarker);
            if (art || shapes) stack.Add(o);
        }
        return stack;
    }

    private void Commit(string name)
    {
        MapLayerData layer = State.CurrentLayer;
        if (layer == null || _before == null) return;
        if (!ObjectsCommand.Changed(_before, layer.Objects)) { _before = null; return; }
        State.Commands.Push(new ObjectsCommand(State, State.CurrentLayerIndex, _before, _selectionBefore, name));
        _before = null;
    }
}
