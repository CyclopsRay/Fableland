namespace Fableland.MapCreation.Editor;

using System.Collections.Generic;
using Fableland.MapCreation.Data;

/// <summary>
/// MapObjects.gdd §10 — one gesture on objects is one undo step (§7.7). The command holds a copy
/// of the layer's object list before and after the gesture and swaps it in: whatever an object
/// carries (props, geometry, parent, motion) is restored without a field-by-field list that
/// could forget one. Object lists are small (a map holds a few hundred at most).
/// </summary>
public sealed class ObjectsCommand : IEditorCommand
{
    private readonly EditorState _state;
    private readonly int _layerIndex;
    private readonly List<PlacedObject> _before;
    private readonly List<PlacedObject> _after;
    private readonly HashSet<string> _selectionBefore;
    private readonly HashSet<string> _selectionAfter;

    public string Name { get; }

    /// <summary><paramref name="before"/> is a copy taken when the gesture began; the layer's
    /// current list is the "after".</summary>
    public ObjectsCommand(EditorState state, int layerIndex, List<PlacedObject> before, HashSet<string> selectionBefore, string name)
    {
        _state = state;
        _layerIndex = layerIndex;
        _before = before;
        _after = ObjectEditing.CloneAll(Layer?.Objects);
        _selectionBefore = new HashSet<string>(selectionBefore ?? new HashSet<string>());
        _selectionAfter = new HashSet<string>(state.ObjectSelection);
        Name = name;
    }

    private MapLayerData Layer =>
        _state.Document?.Layers != null && _layerIndex >= 0 && _layerIndex < _state.Document.Layers.Count
            ? _state.Document.Layers[_layerIndex] : null;

    public void Do() => Apply(_after, _selectionAfter);
    public void Undo() => Apply(_before, _selectionBefore);

    private void Apply(List<PlacedObject> objects, HashSet<string> selection)
    {
        MapLayerData layer = Layer;
        if (layer == null) return;
        layer.Objects = objects.Count == 0 ? null : ObjectEditing.CloneAll(objects);
        _state.ObjectSelection.Clear();
        foreach (string id in selection) _state.ObjectSelection.Add(id);
    }

    /// <summary>Whether a gesture changed anything (an unchanged click pushes no step).</summary>
    public static bool Changed(List<PlacedObject> before, List<PlacedObject> after)
    {
        if ((before?.Count ?? 0) != (after?.Count ?? 0)) return true;
        string a = System.Text.Json.JsonSerializer.Serialize(before ?? new List<PlacedObject>());
        string b = System.Text.Json.JsonSerializer.Serialize(after ?? new List<PlacedObject>());
        return a != b;
    }
}
