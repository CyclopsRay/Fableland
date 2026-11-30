namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>
/// "Loading repairs, never trusts" (MapCreation.gdd §2.3) for a layer's objects (MapObjects.gdd §5).
/// Every correction is a warning; nothing an author placed is thrown away for a reason a later
/// build could undo — an object of an unknown kind is KEPT (the builders skip it, the content
/// check fails a shipped map that has one), so a build without that kind cannot delete it by saving.
/// </summary>
public static class MapObjectValidation
{
    public static void Repair(MapLayerData layer, List<string> warnings)
    {
        if (layer?.Objects == null) return;
        string where = string.IsNullOrEmpty(layer.Name) ? layer.Role : layer.Name;

        layer.Objects.RemoveAll(o => o == null);
        float maxX = layer.GridW * MapGrid.PixelsPerCell, maxY = layer.GridH * MapGrid.PixelsPerCell;

        // Ids: present and unique within the layer — parents and events point at them.
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (PlacedObject o in layer.Objects)
        {
            if (string.IsNullOrWhiteSpace(o.Id) || !ids.Add(o.Id))
            {
                string old = o.Id;
                o.Id = NextFreeId(ids);
                ids.Add(o.Id);
                warnings.Add($"{where}: object '{o.Kind}' had {(string.IsNullOrWhiteSpace(old) ? "no id" : $"the duplicate id '{old}'")}; now '{o.Id}'");
            }
        }

        var byId = new Dictionary<string, PlacedObject>(StringComparer.Ordinal);
        foreach (PlacedObject o in layer.Objects) byId[o.Id] = o;

        foreach (PlacedObject o in layer.Objects)
        {
            if (!float.IsFinite(o.X) || !float.IsFinite(o.Y) || !float.IsFinite(o.Rot))
            {
                warnings.Add($"{where}: object '{o.Id}' had a position or turn that is not a number; set to 0");
                if (!float.IsFinite(o.X)) o.X = 0f;
                if (!float.IsFinite(o.Y)) o.Y = 0f;
                if (!float.IsFinite(o.Rot)) o.Rot = 0f;
            }
            o.Rot = NormalizeDegrees(o.Rot);

            if (o.Parent != null && (!byId.ContainsKey(o.Parent) || o.Parent == o.Id))
            {
                warnings.Add($"{where}: object '{o.Id}' is attached to '{o.Parent}', which is not on this layer; detached");
                o.Parent = null;
                o.Socket = null;
            }

            // The one placement rule left (§5): a root object's pivot stays inside its layer.
            if (o.Parent == null && (o.X < 0f || o.Y < 0f || o.X > maxX || o.Y > maxY))
            {
                float x = Math.Clamp(o.X, 0f, maxX), y = Math.Clamp(o.Y, 0f, maxY);
                warnings.Add($"{where}: object '{o.Id}' had its pivot at ({o.X:0.#}, {o.Y:0.#}), outside the layer; now ({x:0.#}, {y:0.#})");
                o.X = x;
                o.Y = y;
            }
        }

        // No cycles: a child cannot (through its parents) be its own parent.
        foreach (PlacedObject o in layer.Objects)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { o.Id };
            PlacedObject at = o;
            while (at.Parent != null && byId.TryGetValue(at.Parent, out PlacedObject parent))
            {
                if (!seen.Add(parent.Id))
                {
                    warnings.Add($"{where}: object '{o.Id}' is in a ring of attachments; detached from '{o.Parent}'");
                    o.Parent = null;
                    o.Socket = null;
                    break;
                }
                at = parent;
            }
        }

        ObjectKindRegistry.EnsureLoaded();
        if (ObjectKindRegistry.IsLoaded)
        {
            foreach (PlacedObject o in layer.Objects)
                if (!ObjectKindRegistry.TryGet(o.Kind, out _))
                    warnings.Add($"{where}: object '{o.Id}' is of unknown kind '{o.Kind}'; kept, not built");
        }
    }

    /// <summary>The first `o<n>` not in use.</summary>
    public static string NextFreeId(ICollection<string> used)
    {
        for (int n = 1; ; n++)
        {
            string id = "o" + n;
            if (!used.Contains(id)) return id;
        }
    }

    public static float NormalizeDegrees(float degrees)
    {
        float d = degrees % 360f;
        if (d > 180f) d -= 360f;
        if (d <= -180f) d += 360f;
        return d == 0f ? 0f : d;   // no −0 in the file
    }
}
