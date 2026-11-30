namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>
/// What an object does — derived from its colliders, parts, behaviours and marker, never typed
/// (MapObjects.gdd §10a). The palette's quick filters and the badges on its tiles read these, so a
/// kind rigged again in the studio is filed again by itself.
/// </summary>
[Flags]
public enum ObjectFact
{
    None = 0,
    /// <summary>A one-way, or a solid with a top flatter than 45° at least ¼ m wide.</summary>
    Standable = 1 << 0,
    /// <summary>Blocks bodies and shots.</summary>
    Solid = 1 << 1,
    /// <summary>A soft volume that is not water: a crown, hay, a net, a current.</summary>
    Soft = 1 << 2,
    /// <summary>A soft volume tagged `water`.</summary>
    Water = 1 << 3,
    /// <summary>A screen: hides a body from every foe (§6).</summary>
    Screen = 1 << 4,
    /// <summary>A crown tagged `skyCover`: hides a body from gulls (§6).</summary>
    SkyCover = 1 << 5,
    /// <summary>A part (or the whole kind) moves (§7).</summary>
    Moving = 1 << 6,
    /// <summary>Behaviours (§8) or a trigger.</summary>
    Interactive = 1 << 7,
    Hazard = 1 << 8,
    Marker = 1 << 9,
    Greybox = 1 << 10,
    /// <summary>Drawn, never collides (grass, a fruit, the art-box greybox).</summary>
    ArtOnly = 1 << 11,
}

/// <summary>A quick filter of the palette: a kind passes when it has any fact of <see cref="Mask"/>.
/// <see cref="Color"/> is the §10 overlay colour of that fact (hex), so the filter, the badge and
/// the overlay on the canvas agree.</summary>
public sealed record ObjectFactFilter(string Id, string Label, ObjectFact Mask, string Color, string Tip);

public static class ObjectFacts
{
    /// <summary>The palette's quick filters, in their order on screen.</summary>
    public static readonly ObjectFactFilter[] Filters =
    {
        new("standable", "Stand", ObjectFact.Standable, "5DBB63", "Standable — a one-way, or a solid top you land on"),
        new("solid", "Solid", ObjectFact.Solid, "8C8577", "Solid — blocks bodies and shots"),
        new("soft", "Soft", ObjectFact.Soft, "9CCB5A", "Soft — a crown, hay, a net or a current you move through"),
        new("water", "Water", ObjectFact.Water, "4FA3E0", "Water — you swim in it"),
        new("hides", "Hides", ObjectFact.Screen | ObjectFact.SkyCover, "9B6BD6", "Hides you — a screen (from every foe) or sky cover (from gulls)"),
        new("moving", "Moves", ObjectFact.Moving, "3EC1C9", "Moving — it or a part turns, bobs, swings, travels or flickers"),
        new("interactive", "Acts", ObjectFact.Interactive, "E8C33A", "Interactive — a behaviour (springboard, temporary, shake, bell, breakable) or a trigger"),
        new("hazard", "Hazard", ObjectFact.Hazard, "F08A24", "Hazard — hurts"),
        new("marker", "Marker", ObjectFact.Marker, "F2D16B", "Marker — spawn, respawn, nest, goal, perch"),
        new("greybox", "Grey", ObjectFact.Greybox, "B8B2A6", "Greybox — a placeholder you size per placement"),
        new("artonly", "Art", ObjectFact.ArtOnly, "D8D2C4", "Art only — drawn, never collides"),
    };

    private static readonly Dictionary<ObjectKind, ObjectFact> _cache = new(ReferenceEqualityComparer.Instance);
    private static int _generation = -1;

    /// <summary>What <paramref name="kind"/> does (cached until the kinds change).</summary>
    public static ObjectFact Of(ObjectKind kind)
    {
        if (kind == null) return ObjectFact.None;
        if (_generation != ObjectKindRegistry.Generation) { _cache.Clear(); _generation = ObjectKindRegistry.Generation; }
        if (_cache.TryGetValue(kind, out ObjectFact cached)) return cached;
        ObjectFact facts = Derive(kind);
        _cache[kind] = facts;
        return facts;
    }

    private static ObjectFact Derive(ObjectKind kind)
    {
        ObjectFact f = ObjectFact.None;
        if (kind.IsMarker) f |= ObjectFact.Marker;
        if (kind.Greybox) f |= ObjectFact.Greybox;
        if (kind.Behaviours is { Count: > 0 }) f |= ObjectFact.Interactive;
        if (kind.Extra != null && kind.Extra.ContainsKey("motion")) f |= ObjectFact.Moving;

        bool collides = false;
        void Collider(SampledCollider c)
        {
            if (c == null || c.Role == ColliderRoles.Art) return;
            collides = true;
            switch (c.Role)
            {
                case ColliderRoles.OneWay: f |= ObjectFact.Standable; break;
                case ColliderRoles.Solid:
                    f |= ObjectFact.Solid;
                    if (HasFloor(c)) f |= ObjectFact.Standable;
                    break;
                case ColliderRoles.Soft:
                    f |= c.HasTag("water") ? ObjectFact.Water : ObjectFact.Soft;
                    if (c.HasTag("skyCover")) f |= ObjectFact.SkyCover;
                    break;
                case ColliderRoles.Screen: f |= ObjectFact.Screen; break;
                case ColliderRoles.Hazard: f |= ObjectFact.Hazard; break;
                case ColliderRoles.Trigger: f |= ObjectFact.Interactive; break;
            }
        }
        void Parts(IReadOnlyList<PartGeometry> parts)
        {
            foreach (PartGeometry p in parts)
            {
                if (p.Def?.Motion != null) f |= ObjectFact.Moving;
                foreach (SampledCollider c in p.Colliders) Collider(c);
                Parts(p.Parts);
            }
        }
        if (kind.Motion != null) f |= ObjectFact.Moving;   // the whole object moves (a boat's bob)
        ObjectGeometry g = ObjectKindRegistry.GeometryOf(kind);
        if (g != null)
        {
            foreach (SampledCollider c in g.Colliders) Collider(c);
            Parts(g.Parts);
        }
        if (!collides && !kind.IsMarker) f |= ObjectFact.ArtOnly;
        return f;
    }

    /// <summary>A collider has a floor: a segment flatter than 45° and at least ¼ m long that a
    /// body lands on from above — any such segment of an open chain; on a closed shape one whose
    /// outside is above it and inside below it (the top of a box, not its underside).</summary>
    public static bool HasFloor(SampledCollider c)
    {
        if (c == null) return false;
        if (c.Form == SampledForm.Circle) return c.Radius >= 4f;
        MapPoint[] pts = c.Outline();
        if (pts.Length < 2) return false;
        float minLen = MapGrid.PixelsPerCell * 0.25f;
        int n = c.IsClosed ? pts.Length : pts.Length - 1;
        for (int i = 0; i < n; i++)
        {
            MapPoint a = pts[i], b = pts[(i + 1) % pts.Length];
            float dx = b.X - a.X, dy = b.Y - a.Y;
            if (Math.Abs(dy) > Math.Abs(dx) || dx * dx + dy * dy < minLen * minLen) continue;
            if (!c.IsClosed) return true;
            var mid = new MapPoint((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
            if (!MapGeometry.Contains(pts, new MapPoint(mid.X, mid.Y - 3f)) && MapGeometry.Contains(pts, new MapPoint(mid.X, mid.Y + 3f)))
                return true;
        }
        return false;
    }

    /// <summary>A kind passes every filter (each: any fact of its mask).</summary>
    public static bool Passes(ObjectFact facts, IReadOnlyList<ObjectFact> filters)
    {
        if (filters == null) return true;
        foreach (ObjectFact mask in filters)
            if (mask != ObjectFact.None && (facts & mask) == 0) return false;
        return true;
    }

    /// <summary>The filters <paramref name="facts"/> answers, in screen order (its badges).</summary>
    public static List<ObjectFactFilter> BadgesOf(ObjectFact facts)
    {
        var list = new List<ObjectFactFilter>();
        foreach (ObjectFactFilter filter in Filters) if ((facts & filter.Mask) != 0) list.Add(filter);
        return list;
    }

    /// <summary>"standable · solid · hides you (sky cover)" — the facts in words.</summary>
    public static string Words(ObjectFact facts)
    {
        var words = new List<string>();
        if ((facts & ObjectFact.Standable) != 0) words.Add("standable");
        if ((facts & ObjectFact.Solid) != 0) words.Add("solid");
        if ((facts & ObjectFact.Soft) != 0) words.Add("soft");
        if ((facts & ObjectFact.Water) != 0) words.Add("water");
        if ((facts & ObjectFact.Screen) != 0) words.Add("hides you (screen)");
        if ((facts & ObjectFact.SkyCover) != 0) words.Add("hides you (sky cover)");
        if ((facts & ObjectFact.Moving) != 0) words.Add("moving");
        if ((facts & ObjectFact.Interactive) != 0) words.Add("interactive");
        if ((facts & ObjectFact.Hazard) != 0) words.Add("hazard");
        if ((facts & ObjectFact.Marker) != 0) words.Add("marker");
        if ((facts & ObjectFact.Greybox) != 0) words.Add("greybox");
        if ((facts & ObjectFact.ArtOnly) != 0) words.Add("art only");
        return string.Join(" · ", words);
    }

    /// <summary>The behaviours and motions a kind carries, in words: "springboard · sails rotate".</summary>
    public static string Doings(ObjectKind kind)
    {
        var words = new List<string>();
        if (kind?.Behaviours != null) foreach (BehaviourDef b in kind.Behaviours) if (!string.IsNullOrEmpty(b?.Type)) words.Add(b.Type);
        void Parts(List<PartDef> parts)
        {
            if (parts == null) return;
            foreach (PartDef p in parts)
            {
                if (p?.Motion != null && !string.IsNullOrEmpty(p.Motion.Type)) words.Add($"{p.Name} {p.Motion.Type}");
                Parts(p?.Parts);
            }
        }
        if (kind?.Motion != null && !string.IsNullOrEmpty(kind.Motion.Type)) words.Add(kind.Motion.Type);   // the whole object: "bob"
        Parts(kind?.Parts);
        if (kind?.Marker != null) words.Add("marker: " + kind.Marker);
        return string.Join(" · ", words);
    }

    /// <summary>Every collider tag of a kind, parts included (search, the preview).</summary>
    public static SortedSet<string> ColliderTagsOf(ObjectKind kind)
    {
        var tags = new SortedSet<string>(StringComparer.Ordinal);
        void Add(List<ColliderDef> colliders)
        {
            if (colliders == null) return;
            foreach (ColliderDef c in colliders) if (c?.Tags != null) foreach (string t in c.Tags) tags.Add(t);
        }
        void Parts(List<PartDef> parts)
        {
            if (parts == null) return;
            foreach (PartDef p in parts) { Add(p?.Colliders); Parts(p?.Parts); }
        }
        Add(kind?.Colliders);
        Parts(kind?.Parts);
        return tags;
    }
}
