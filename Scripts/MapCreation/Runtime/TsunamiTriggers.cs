namespace Fableland.MapCreation.Runtime;

using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// The 1 × 1 tsunami trigger tile (`hazard.tsunami_trigger`, Gameplay.gdd §A.6.1), built the same way in a run
/// (<see cref="CombatMapRuntime"/>) and in the editor's Playtest: a <see cref="TsunamiTrigger"/> on the tile's
/// footprint whose wave crosses the whole map — from the side the map's own tsunami event names and up to its safe
/// line when the map has one (MapObjects.gdd §9), else from the east and up to the file's safe line — on the map's
/// main floor, reaching down to its bottom edge. The trigger joins the arena's storm by itself.
/// </summary>
public static class TsunamiTriggers
{
    /// <summary>The trigger for an event-trigger tile, or null (logged) when its scene is not a trigger.</summary>
    public static TsunamiTrigger ForTile(MapHazardPlacement placement, MapDocument document, float widthPx, float heightPx, string logTag)
    {
        string scenePath = MapHazardFactory.SceneOf(placement?.Def);
        PackedScene scene = string.IsNullOrWhiteSpace(scenePath) ? null : ResourceLoader.Load<PackedScene>(scenePath);
        if (scene == null)
        {
            GD.PushError($"[{logTag}] trigger scene for '{placement?.Def?.Id}' is unavailable.");
            return null;
        }
        Node instance = scene.Instantiate();
        if (instance is not TsunamiTrigger trigger)
        {
            GD.PushWarning($"[{logTag}] no event controller is registered for trigger '{placement.Def.Id}'.");
            instance.Free();
            return null;
        }
        Rect2 bounds = MapCollision.BoundsOf(placement.Specs);
        trigger.BoxSize = bounds.Size;
        trigger.Position = placement.Origin + bounds.GetCenter();
        trigger.Course = CourseFor(document, widthPx, heightPx);
        return trigger;
    }

    /// <summary>A map's tsunami: across its battlefield, on its main floor, down to its bottom edge, from its event's side
    /// and up to its event's safe line (the file's when it names none).</summary>
    public static TsunamiCourse CourseFor(MapDocument document, float widthPx, float heightPx)
    {
        MapEventData tsunami = null;
        if (document?.Events != null)
            foreach (MapEventData e in document.Events)
                if (e?.Type == "tsunami") { tsunami = e; break; }
        float floor = MapDocumentQueries.MainFloorY(document, heightPx);
        return TsunamiCourse.From(tsunami?.From, 0f, widthPx, floor, tsunami?.SafeAboveM, heightPx);
    }
}
