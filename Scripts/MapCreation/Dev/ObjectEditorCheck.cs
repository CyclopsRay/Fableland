namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Editor;
using Fableland.MapCreation.Runtime;

/// <summary>
/// MapObjects.gdd §10 — the editor's Objects mode, driven the way a hand drives it: the real
/// MapEditor scene is opened on the demo map, and key presses and mouse clicks, drags and releases
/// are pushed into its viewport. Every step is checked (place, pick, snapped drag, drop onto a
/// surface, flip, nudge, turn by the handle, duplicate, delete, reorder, box select, Tab through a
/// stack, attach to a socket, detach, undo back to the map as it was). With `--shots=<dir>` (in a
/// window) it also saves a picture after each step.
///
///     HOME=/scratch Godot --headless --path . res://Scenes/MapCreation/ObjectEditorCheck.tscn     # exit 0 = clean
///     open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" --resolution 1600x900 \
///       res://Scenes/MapCreation/ObjectEditorCheck.tscn -- --shots=/abs/dir
///
/// It writes the demo map into `user://maps_1m` to open it, so ALWAYS run it under a scratch HOME.
/// </summary>
public partial class ObjectEditorCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;
    private string _shots;
    private int _shotIndex;
    private MapEditor _editor;
    private GridView _view;
    private EditorState _state;

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg.Substring(8);
        if (_shots != null) Directory.CreateDirectory(_shots);
        if (Fableland.Debug.DebugManager.Instance != null) Fableland.Debug.DebugManager.Instance.Visible = false;

        try { await Run(); }
        catch (Exception e) { _problems.Add("the editor check threw: " + e); }

        foreach (string p in _problems) GD.Print("FAIL  " + p);
        GD.Print(_problems.Count == 0 ? $"ObjectEditorCheck: OK ({_checks} checks)" : $"ObjectEditorCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Run()
    {
        string user = ProjectSettings.GlobalizePath("user://");
        Expect(!user.Contains("/Library/Application Support/Godot/app_userdata/Fableland") || OS.GetEnvironment("HOME").Contains("scratch"),
            "the editor check must run under a scratch HOME (it writes user://maps_1m)");
        MapDocument demo = MapJson.Load(ProjectSettings.GlobalizePath("res://Maps/Dev/objects_demo.json"), out _);
        Expect(demo != null, "the demo map does not load");
        if (demo == null) return;
        demo.Id = "objects_editor_check";
        MapJson.Save(demo, UserMapStore.SavePath(user, demo.Id));
        MapDocument original = MapJson.Load(UserMapStore.SavePath(user, demo.Id), out _);

        EditorLaunch.MapId = demo.Id;
        _editor = ResourceLoader.Load<PackedScene>("res://Scenes/MapCreation/MapEditor.tscn").Instantiate<MapEditor>();
        AddChild(_editor);
        await Frames(3);
        _view = FindChild<GridView>(_editor);
        _state = _view?.State;
        Expect(_view != null && _state != null, "the editor has no canvas");
        if (_state == null) return;
        MapLayerData field = _state.CurrentLayer;
        Expect(field?.Role == MapLayerData.RoleBattlefield && field.Objects?.Count == 22, "the editor opened the demo map on its battlefield");
        _view.ZoomReset();
        CenterOn(new Vector2(Units.Px(22f), Units.Px(16f)));
        await Frames(2);

        // O: the Objects mode, its palette in the dock.
        await Key(Godot.Key.O);
        Expect(_state.ActiveTool == EditorState.EditorTool.Objects, "O enters the Objects mode");
        await Shot("objects_mode");

        // Place: arm a kind, click.
        _state.ObjectBrushKind = "vk.castle_tub_tree";
        _state.ObjectSnapIndex = 2;   // ¼ m
        _state.RaiseStateChanged();
        await Click(new Vector2(Units.Px(19.1f), Units.Px(21.95f)));
        string tubId = field.Objects[^1].Id;
        PlacedObject placed = Obj(tubId);
        Expect(field.Objects.Count == 23 && placed.Kind == "vk.castle_tub_tree", "a click places the armed kind");
        Expect(Math.Abs(placed.X - Units.Px(19f)) < 0.01f && Math.Abs(placed.Y - Units.Px(22f)) < 0.01f,
            $"a placed object snaps to ¼ m (at {placed.X / 64f:0.###}, {placed.Y / 64f:0.###} m)");
        Expect(_state.ObjectSelection.Count == 1 && _state.ObjectSelection.Contains(tubId), "a placed object is selected");
        await Shot("placed");

        // Shift: drop onto the surface below — the sloped plank.
        _state.ObjectBrushKind = "core.goal";
        await Hold(Godot.Key.Shift, true);
        await Click(new Vector2(Units.Px(18f), Units.Px(6f)));
        await Hold(Godot.Key.Shift, false);
        PlacedObject dropped = field.Objects[^1];
        float plank = Units.Px(22f - 9.75f);
        Expect(dropped.Kind == "core.goal" && Math.Abs(dropped.Y - plank) < 1.5f, $"Shift drops a placed object onto the plank below (y {dropped.Y:0.#}, plank {plank:0.#})");
        await Key(Godot.Key.Escape);
        Expect(_state.ObjectBrushKind == null, "Esc puts the armed kind down");

        // Pick and drag (snapped).
        placed = Obj(tubId);
        await Click(new Vector2(placed.X, placed.Y - Units.Px(2.5f)));
        Expect(_state.ObjectSelection.Count == 1 && _state.ObjectSelection.Contains(tubId), "a click on an object's art picks it");
        int stepsBefore = UndoDepth();
        await Drag(new Vector2(placed.X, placed.Y - Units.Px(2.5f)), new Vector2(placed.X + Units.Px(2.1f), placed.Y - Units.Px(2.5f)));
        Expect(Math.Abs(Obj(tubId).X - Units.Px(21f)) < 0.01f, $"dragging moves the object by the snapped distance (x {Obj(tubId).X / 64f:0.###} m)");
        Expect(UndoDepth() == stepsBefore + 1, "one drag is one undo step");
        await Shot("moved");

        // F flips; arrows nudge 1 px, Shift+arrow ¼ m.
        await Key(Godot.Key.F);
        Expect(Obj(tubId).FlipX, "F flips the selection");
        float x0 = Obj(tubId).X;
        await Key(Godot.Key.Right);
        await Key(Godot.Key.Right, shift: true);
        Expect(Math.Abs(Obj(tubId).X - (x0 + 17f)) < 0.01f, "arrows nudge 1 px, Shift+arrow a quarter metre");

        // Turn by the handle (Shift: 15° steps).
        placed = Obj(tubId);
        ObjectKindRegistry.TryGet(placed.Kind, out ObjectKind tub);
        Vector2 handle = _view.RotateHandleOf(placed, tub, ObjectPlacement.FrameOf(placed, ObjectPlacement.Index(field)));
        Vector2 pivot = new(placed.X, placed.Y);
        Vector2 turned = pivot + (_view.ScreenToWorld(handle) - pivot).Rotated(Mathf.DegToRad(40f));
        await Hold(Godot.Key.Shift, true);
        await DragScreen(handle, _view.WorldToScreen(turned));
        await Hold(Godot.Key.Shift, false);
        Expect(Math.Abs(Obj(tubId).Rot - 45f) < 0.01f, $"the handle turns the object, in 15° steps with Shift (turned {Obj(tubId).Rot:0.#}°)");
        await Shot("turned");

        // Duplicate, reorder, delete.
        await Key(Godot.Key.D, ctrl: true);
        string copyId = field.Objects[^1].Id;
        Expect(field.Objects.Count == 25 && Obj(copyId).Kind == "vk.castle_tub_tree" && copyId != tubId &&
               Math.Abs(Obj(copyId).X - Obj(tubId).X - 64f) < 0.01f, "Ctrl+D duplicates the selection a metre over");
        await Key(Godot.Key.Bracketleft);
        Expect(field.Objects[^2].Id == copyId, "[ sends the selection one step back in the draw order");
        await Key(Godot.Key.Delete);
        Expect(field.Objects.Count == 24 && Obj(copyId) == null, "Delete removes the selection");

        // Box select, then Tab through a stack (the dome under the pool, picked by collider).
        await Drag(new Vector2(Units.Px(30.5f), Units.Px(1f)), new Vector2(Units.Px(47.5f), Units.Px(22.4f)));
        Expect(_state.ObjectSelection.Count >= 3, $"a drag on empty canvas selects by box ({_state.ObjectSelection.Count} selected)");
        _state.ShowEffectAreas = true;
        _state.RaiseStateChanged();
        CenterOn(new Vector2(Units.Px(50f), Units.Px(16f)));
        await Frames(1);
        await Click(new Vector2(Units.Px(60.5f), Units.Px(21.5f)));
        string first = One();
        await Key(Godot.Key.Tab);
        Expect(first != null && One() != null && One() != first, "Tab picks the next object under the cursor");
        await Shot("overlays");

        // Attach a goal to the tower's balcony socket by dragging it there; then detach.
        string goalId = field.Objects.Find(o => o.Kind == "core.goal" && o.Parent == null && o.Prop("for") == "claim,protect")?.Id;
        string towerId = field.Objects.Find(o => o.Kind == "vk.castle_tower")?.Id;
        Expect(goalId != null && towerId != null, "the demo map has its annex goal and its tower");
        if (goalId != null && towerId != null)
        {
            CenterOn(new Vector2(Units.Px(34f), Units.Px(16f)));
            await Frames(1);
            ObjectKindRegistry.TryGet("vk.castle_tower", out ObjectKind towerKind);
            SocketDef goalSocket = towerKind.Sockets.Find(s => s.Name == "goal");
            MapPoint socket = ObjectPlacement.FrameOf(Obj(towerId), ObjectPlacement.Index(field)).Apply(goalSocket.Point);
            PlacedObject goal = Obj(goalId);
            Vector2 from = new(goal.X, goal.Y - Units.Px(1f));
            await Click(from);
            await Drag(from, new Vector2(socket.X + 3f, socket.Y - Units.Px(1f) + 2f), shot: "attaching");
            goal = Obj(goalId);
            Expect(goal.Parent == towerId && goal.Socket == "goal" && goal.X == 0f && goal.Y == 0f,
                $"dropping an object on a socket attaches it (parent '{goal.Parent}', socket '{goal.Socket}')");
            await Shot("attached");
            ObjectActions.Detach(_state);
            goal = Obj(goalId);
            Expect(goal.Parent == null && Math.Abs(goal.X - socket.X) < 0.05f && Math.Abs(goal.Y - socket.Y) < 0.05f,
                "Detach leaves it where it stood");
        }

        // Undo everything: the map is what it was.
        while (_state.Commands.CanUndo) _state.Commands.Undo();
        _state.RaiseStateChanged();
        List<string> diff = MapJson.Differences(original, _state.Document);
        diff.RemoveAll(d => d.Contains("ModifiedUtc"));
        Expect(diff.Count == 0 && ObjectsSame(original, _state.Document), "undoing every step gives back the map as it was" +
            (diff.Count > 0 ? ": " + string.Join(", ", diff) : ""));

        _editor.QueueFree();
        await Frames(1);
    }

    // ---------------------------------------------------------------- driving

    private static T FindChild<T>(Node root) where T : class
    {
        if (root is T t) return t;
        foreach (Node child in root.GetChildren())
            if (FindChild<T>(child) is T found) return found;
        return null;
    }

    private void CenterOn(Vector2 world) => _view.CenterOn(world);

    /// <summary>The object with this id on the battlefield now (an undo step swaps in copies).</summary>
    private PlacedObject Obj(string id) => _state.CurrentLayer?.Objects?.Find(o => o.Id == id);

    // Mouse events go straight to the canvas's own input handler, in its local pixels: in a
    // headless run Godot does not route synthetic mouse events through the root window's GUI
    // (keys it does), and the hit-testing of a full-window canvas is not what is under test.
    private async Task Click(Vector2 world)
    {
        Vector2 at = _view.WorldToScreen(world);
        bool shift = Input.IsKeyPressed(Godot.Key.Shift);
        Mouse(new InputEventMouseMotion { Position = at });
        Mouse(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at, ButtonMask = MouseButtonMask.Left, ShiftPressed = shift });
        Mouse(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, ShiftPressed = shift });
        await Frames(1);
    }

    private Task Drag(Vector2 fromWorld, Vector2 toWorld, string shot = null) =>
        DragScreen(_view.WorldToScreen(fromWorld), _view.WorldToScreen(toWorld), shot);

    private async Task DragScreen(Vector2 a, Vector2 b, string shot = null)
    {
        bool shift = Input.IsKeyPressed(Godot.Key.Shift);
        Mouse(new InputEventMouseMotion { Position = a });
        Mouse(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = a, ButtonMask = MouseButtonMask.Left, ShiftPressed = shift });
        for (int i = 1; i <= 8; i++)
            Mouse(new InputEventMouseMotion { Position = a.Lerp(b, i / 8f), ButtonMask = MouseButtonMask.Left, Relative = (b - a) / 8f });
        await Frames(1);
        if (shot != null) await Shot(shot);
        Mouse(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = b, ShiftPressed = shift });
        await Frames(1);
    }

    private void Mouse(InputEvent e) => _view._GuiInput(e);

    private async Task Key(Godot.Key key, bool shift = false, bool ctrl = false)
    {
        Push(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true, ShiftPressed = shift, CtrlPressed = ctrl });
        Push(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false, ShiftPressed = shift, CtrlPressed = ctrl });
        await Frames(1);
    }

    private async Task Hold(Godot.Key key, bool down)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        await Frames(1);
    }

    /// <summary>Keys go through the Input singleton, as the OS would deliver them.</summary>
    private void Push(InputEvent e) => Input.ParseInputEvent(e);

    private string One() => _state.ObjectSelection.Count == 1 ? new List<string>(_state.ObjectSelection)[0] : null;

    private int UndoDepth() => _state.Commands.UndoDepth;

    private static bool ObjectsSame(MapDocument a, MapDocument b)
    {
        string Json(MapDocument d) => System.Text.Json.JsonSerializer.Serialize(MapDocumentQueries.Battlefield(d)?.Objects ?? new List<PlacedObject>());
        return Json(a) == Json(b);
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Shot(string name)
    {
        if (_shots == null) return;
        _view.QueueRedraw();
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        string file = Path.Combine(_shots, $"{++_shotIndex:00}_{name}.png");
        image?.SavePng(file);
    }
}
