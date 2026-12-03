namespace Fableland.MapCreation.Editor.Tools;

using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Editor;

/// <summary>
/// GDD §7.2 row "Eyedropper (I)": click an object to pick its kind up — the Objects tool takes it,
/// armed, as a click on its library tile would (v0.16.11: the eyedropper had seen only tiles) — or
/// an occupied cell to make its tile the current brush (<see cref="EditorState.BrushDefId"/>).
/// Empty = no-op. No document mutation, so no command; the router (MapEditor) raises
/// <see cref="EditorState.StateChanged"/> once after this returns so the library can follow.
/// </summary>
public sealed class EyedropperTool : ToolBase
{
    public EyedropperTool(EditorState state, GridView view) : base(state, view) { }

    public override void OnPressed(Vector2I cell, InputEventMouseButton ev)
    {
        var layer = State.CurrentLayer;
        var objects = ObjectTool.StackAt(State, View, layer, View.MouseWorld);
        if (objects.Count > 0 && ObjectKindRegistry.TryGet(objects[0].Kind, out ObjectKind kind))
        {
            State.ObjectBrushKind = kind.Id;
            State.ActiveTool = EditorState.EditorTool.Objects;
            return;
        }
        var occ = State.OccupancyOf(State.CurrentLayerIndex);
        var tile = occ.TileAt(cell.X, cell.Y);
        if (tile == null) return;
        State.BrushDefId = tile.DefId;
    }
}
