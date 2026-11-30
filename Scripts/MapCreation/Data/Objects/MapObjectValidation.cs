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
            RepairMotions(o, where, warnings);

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

    /// <summary>§7 — a copy's say over its kind's motion. A clock offset that is not a number is 0; a
    /// struck motion where nothing may be struck (the whole object, or a part that carries more than
    /// art) is dropped, since the run poses it by its strike and the checks by the clock; a part path
    /// the kind does not have is kept (a later kind may have it) and not built.</summary>
    private static void RepairMotions(PlacedObject o, string where, List<string> warnings)
    {
        if (!float.IsFinite(o.PhaseSec))
        {
            warnings.Add($"{where}: object '{o.Id}' had a PhaseSec that is not a number; set to 0");
            o.PhaseSec = 0f;
        }
        if (ObjectMotion.IsStruck(o.Motion))
        {
            warnings.Add($"{where}: object '{o.Id}' had a struck motion of its own; a whole object cannot be struck, dropped");
            o.Motion = null;
        }
        if (o.PartMotions == null) return;
        ObjectKindRegistry.EnsureLoaded();
        ObjectKind kind = ObjectKindRegistry.IsLoaded && ObjectKindRegistry.TryGet(o.Kind, out ObjectKind k) ? k : null;
        foreach (string path in new List<string>(o.PartMotions.Keys))
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                warnings.Add($"{where}: object '{o.Id}' gave a part motion with no part; dropped");
                o.PartMotions.Remove(path);
                continue;
            }
            if (kind == null) continue;   // an unknown kind is reported below
            PartDef part = ObjectPlacement.FindPart(kind, path);
            if (part == null)
            {
                warnings.Add($"{where}: object '{o.Id}' moves part '{path}', which '{o.Kind}' does not have; kept, not built");
                continue;
            }
            if (ObjectMotion.IsStruck(o.PartMotions[path]) && (part.Colliders is { Count: > 0 } || part.Sockets is { Count: > 0 } || part.Parts is { Count: > 0 }))
            {
                warnings.Add($"{where}: object '{o.Id}' made part '{path}' struck, but it carries more than art; dropped");
                o.PartMotions.Remove(path);
            }
        }
        if (o.PartMotions.Count == 0) o.PartMotions = null;
    }

    /// <summary>§7 — what is wrong with a copy's say over its kind's motion, for the content check (a
    /// shipped map must have none): its own motions are well-formed, name parts the kind has and are
    /// struck only where that is allowed, and every part that follows another still has a leader that
    /// moves on the clock, of its type, in this copy. Empty when all is well.</summary>
    public static List<string> MotionProblems(PlacedObject o, ObjectKind kind)
    {
        var problems = new List<string>();
        if (o == null || kind == null) return problems;
        string who = $"object '{o.Id}' ({o.Kind})";
        if (!float.IsFinite(o.PhaseSec)) problems.Add($"{who}: PhaseSec is not a number");
        foreach (string problem in ObjectMotion.Problems(o.Motion)) problems.Add($"{who}: its motion: {problem}");
        if (ObjectMotion.IsStruck(o.Motion)) problems.Add($"{who}: a whole object cannot be struck");
        if (o.PartMotions != null)
            foreach ((string path, MotionDef m) in o.PartMotions)
            {
                PartDef part = ObjectPlacement.FindPart(kind, path);
                if (part == null) { problems.Add($"{who}: moves part '{path}', which its kind does not have"); continue; }
                foreach (string problem in ObjectMotion.Problems(m)) problems.Add($"{who}: part '{path}': {problem}");
                if (ObjectMotion.IsStruck(m) && (part.Colliders is { Count: > 0 } || part.Sockets is { Count: > 0 } || part.Parts is { Count: > 0 }))
                    problems.Add($"{who}: part '{path}' is struck but carries more than art");
            }
        void Followers(List<PartDef> parts, string prefix)
        {
            if (parts == null) return;
            foreach (PartDef part in parts)
            {
                if (part == null) continue;
                string path = prefix + part.Name;
                MotionDef own = o.PartMotions != null && o.PartMotions.TryGetValue(path, out MotionDef given) ? given : part.Motion;
                if (own?.Follows != null)
                {
                    // A leader this copy stopped (a null part motion) stops its follower: that is a say, not a fault.
                    string leader = prefix + own.Follows;
                    MotionDef lead = null;
                    bool copyGives = o.PartMotions != null && o.PartMotions.TryGetValue(leader, out lead);
                    if (!copyGives) lead = ObjectPlacement.FindPart(kind, leader)?.Motion;
                    if (!(copyGives && lead == null))
                        foreach (string problem in ObjectKindRegistry.FollowerProblems(own, lead)) problems.Add($"{who}: part '{path}' {problem}");
                }
                Followers(part.Parts, path + "/");
            }
        }
        Followers(kind.Parts, "");
        return problems;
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
