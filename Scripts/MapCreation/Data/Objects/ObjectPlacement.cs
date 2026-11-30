namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>
/// A placed thing's frame: local (kind) point p → world = Rotate(Rot)·Mirror(Flip)·p + Origin —
/// mirror first, then turn, then move: the order Godot's Node2D transform uses (scale, rotation,
/// translation), so a node hierarchy and this arithmetic agree.
/// </summary>
public readonly record struct ObjectFrame(MapPoint Origin, float RotDeg, bool Flip)
{
    public static readonly ObjectFrame Identity = new(MapPoint.Zero, 0f, false);

    public MapPoint Apply(MapPoint local) => (Flip ? new MapPoint(-local.X, local.Y) : local).Rotated(RotDeg) + Origin;

    /// <summary>A frame given in this frame's local terms, expressed in the world. A mirror turns
    /// the inner frame's sense of rotation around.</summary>
    public ObjectFrame Then(ObjectFrame inner) =>
        new(Apply(inner.Origin), RotDeg + (Flip ? -inner.RotDeg : inner.RotDeg), Flip ^ inner.Flip);

    /// <summary>A collider authored in this frame, in world terms.</summary>
    public SampledCollider Apply(SampledCollider local) =>
        (Flip ? local.Flipped() : local).Transformed(RotDeg, Origin);
}

/// <summary>
/// MapObjects.gdd §5 — the ONE placement answer for objects, as `TilePlacement` is for tiles: a
/// placed object's world frame (its parents and their motion included), its colliders, sockets,
/// parts and marker point in world pixels. The editor, the Playtest, the arena, the cards and the
/// checks ask here; `mapkit.py` and `render_map_preview.py` mirror it. Pure C# — no Godot.
/// </summary>
public static class ObjectPlacement
{
    /// <summary>Parents deeper than this are a data error (a ring is already broken on load).</summary>
    private const int MaxDepth = 16;

    /// <summary>The object's own frame — pivot, turn and mirror — at fight time
    /// <paramref name="timeSec"/>, through its chain of parents (§7). <paramref name="layer"/>
    /// resolves a parent id; null treats the object as a root.</summary>
    public static ObjectFrame FrameOf(PlacedObject o, IReadOnlyDictionary<string, PlacedObject> layer, double timeSec = 0)
    {
        if (o == null) return ObjectFrame.Identity;
        ObjectFrame own = OwnFrame(o, timeSec);
        if (o.Parent == null || layer == null) return own;
        return ParentFrame(o, layer, timeSec, 0).Then(own);
    }

    /// <summary>The frame an object's own X, Y, Rot are given in: the identity for a root, its
    /// parent's socket frame for a child (§5). The editor turns a drag into it.</summary>
    public static ObjectFrame AttachFrame(PlacedObject o, IReadOnlyDictionary<string, PlacedObject> layer, double timeSec = 0) =>
        o?.Parent == null || layer == null ? ObjectFrame.Identity : ParentFrame(o, layer, timeSec, 0);

    /// <summary>The frame a child is attached in: its parent's socket (or pivot), with the socket's
    /// part and that part's motion.</summary>
    private static ObjectFrame ParentFrame(PlacedObject child, IReadOnlyDictionary<string, PlacedObject> layer, double t, int depth)
    {
        if (depth > MaxDepth || !layer.TryGetValue(child.Parent, out PlacedObject parent)) return ObjectFrame.Identity;
        ObjectFrame parentFrame = OwnFrame(parent, t);
        if (parent.Parent != null) parentFrame = ParentFrame(parent, layer, t, depth + 1).Then(parentFrame);
        if (!ObjectKindRegistry.TryGet(parent.Kind, out ObjectKind kind)) return parentFrame;
        return SocketFrame(kind, parentFrame, child.Socket, t, MotionOf(parent, kind));
    }

    private static ObjectFrame OwnFrame(PlacedObject o, double t)
    {
        var frame = new ObjectFrame(new MapPoint(o.X, o.Y), o.Rot, o.FlipX);
        // A whole-object motion moves it about its pivot (a boat's bob, a cloud's drift).
        MotionDef motion = MotionOf(o);
        if (motion != null) frame = frame.Then(ObjectMotion.Pose(motion, t));
        return frame;
    }

    /// <summary>The motion that moves a whole placed object (§7): its own <see cref="PlacedObject.Motion"/>,
    /// else its kind's <see cref="ObjectKind.Motion"/> (a boat's bob); null when it stands still.</summary>
    public static MotionDef MotionOf(PlacedObject o) =>
        o == null ? null : o.Motion ?? (ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) ? kind.Motion : null);

    private static MotionDef MotionOf(PlacedObject o, ObjectKind kind) => o?.Motion ?? kind?.Motion;

    /// <summary>The frame of a socket (`name` or `part/name`) inside an object whose frame is
    /// <paramref name="objectFrame"/>. An unknown socket is the object's pivot.</summary>
    public static ObjectFrame SocketFrame(ObjectKind kind, ObjectFrame objectFrame, string socket, double t, MotionDef objectMotion = null)
    {
        if (string.IsNullOrEmpty(socket)) return objectFrame;
        int slash = socket.LastIndexOf('/');
        if (slash < 0)
            return TryFindSocket(kind.Sockets, socket, out SocketDef s)
                ? objectFrame.Then(new ObjectFrame(s.Point, 0f, false)) : objectFrame;

        string partPath = socket.Substring(0, slash), name = socket.Substring(slash + 1);
        if (!TryFindPart(kind.Parts, partPath, objectFrame, t, out PartDef part, out ObjectFrame partFrame)) return objectFrame;
        return TryFindSocket(part.Sockets, name, out SocketDef ps) ? partFrame.Then(new ObjectFrame(ps.Point, 0f, false)) : partFrame;
    }

    /// <summary>Finds a part by its path (`sails`, `crane/net`) and its world frame at time t.</summary>
    public static bool TryFindPart(List<PartDef> parts, string path, ObjectFrame parentFrame, double t,
        out PartDef found, out ObjectFrame frame)
    {
        found = null;
        frame = parentFrame;
        string[] names = path.Split('/');
        List<PartDef> level = parts;
        foreach (string name in names)
        {
            PartDef next = null;
            if (level != null)
                foreach (PartDef p in level)
                    if (p?.Name == name) { next = p; break; }
            if (next == null) return false;
            frame = PartFrame(frame, next, t);
            found = next;
            level = next.Parts;
        }
        return found != null;
    }

    /// <summary>A part's world frame: its origin in the parent's frame, moved by its motion at t.</summary>
    public static ObjectFrame PartFrame(ObjectFrame parentFrame, PartDef part, double t)
    {
        var rest = new ObjectFrame(part.Origin, 0f, false);
        ObjectFrame posed = part.Motion != null ? rest.Then(ObjectMotion.Pose(part.Motion, t)) : rest;
        return parentFrame.Then(posed);
    }

    private static bool TryFindSocket(List<SocketDef> sockets, string name, out SocketDef socket)
    {
        socket = null;
        if (sockets == null) return false;
        foreach (SocketDef s in sockets)
            if (s?.Name == name) { socket = s; return true; }
        return false;
    }

    /// <summary>The marker point of a marker object (§5): its kind's `point` socket in the world —
    /// one metre above where it stands, a 2 m body's centre — or its pivot when the kind has none.</summary>
    public static MapPoint MarkerPoint(PlacedObject o, ObjectKind kind, IReadOnlyDictionary<string, PlacedObject> layer, double t = 0)
    {
        ObjectFrame frame = FrameOf(o, layer, t);
        if (kind != null && TryFindSocket(kind.Sockets, ObjectMarkers.PointSocket, out SocketDef point))
            return frame.Apply(point.Point);
        return frame.Origin;
    }

    /// <summary>Every collider of a placed object in world pixels — the kind's own (or a greybox
    /// instance's geometry), then each part's — at time t. Colliders that failed to sample are
    /// skipped (the registry reported them).</summary>
    public static List<(SampledCollider Collider, string PartPath)> WorldColliders(PlacedObject o, ObjectKind kind,
        IReadOnlyDictionary<string, PlacedObject> layer, double t = 0)
    {
        var result = new List<(SampledCollider, string)>();
        if (o == null || kind == null) return result;
        ObjectFrame frame = FrameOf(o, layer, t);
        foreach (SampledCollider local in LocalColliders(o, kind))
            result.Add((frame.Apply(local), null));
        ObjectGeometry geometry = ObjectKindRegistry.GeometryOf(kind);
        if (geometry != null) AddParts(geometry.Parts, frame, t, "", result);
        return result;
    }

    private static void AddParts(IReadOnlyList<PartGeometry> parts, ObjectFrame parentFrame, double t, string prefix,
        List<(SampledCollider, string)> result)
    {
        foreach (PartGeometry part in parts)
        {
            ObjectFrame frame = PartFrame(parentFrame, part.Def, t);
            string path = prefix + part.Def.Name;
            foreach (SampledCollider c in part.Colliders) result.Add((frame.Apply(c), path));
            AddParts(part.Parts, frame, t, path + "/", result);
        }
    }

    /// <summary>The kind-frame colliders of an object's root: the kind's sampled colliders, or for a
    /// greybox instance with its own <see cref="PlacedObject.Geometry"/>, that geometry sampled with
    /// the kind's role (and the kind's tags unless the instance names its own).</summary>
    public static IReadOnlyList<SampledCollider> LocalColliders(PlacedObject o, ObjectKind kind)
    {
        ObjectGeometry geometry = ObjectKindRegistry.GeometryOf(kind);
        if (geometry == null) return Array.Empty<SampledCollider>();
        if (!kind.Greybox || o?.Geometry == null || kind.Colliders.Count == 0) return geometry.Colliders;

        ColliderDef template = kind.Colliders[0];
        ColliderDef def = InstanceGeometry(template, o.Geometry);
        SampledCollider sampled = ColliderSampling.Sample(def, template.Role, out _);
        return sampled == null ? Array.Empty<SampledCollider>() : new[] { sampled };
    }

    /// <summary>A greybox instance's geometry completed from its kind's collider: the role,
    /// tuning, scene and (unless the instance names some) tags come from the kind.</summary>
    public static ColliderDef InstanceGeometry(ColliderDef template, ColliderDef geometry) => new()
    {
        Role = template.Role,
        Shape = geometry.Shape,
        Name = geometry.Name ?? template.Name,
        Points = geometry.Points, Center = geometry.Center, Size = geometry.Size,
        Radius = geometry.Radius, Height = geometry.Height, Angle = geometry.Angle,
        StartDeg = geometry.StartDeg, EndDeg = geometry.EndDeg, Thickness = geometry.Thickness,
        Filled = geometry.Filled, Closed = geometry.Closed,
        Expr = geometry.Expr, X0 = geometry.X0, X1 = geometry.X1, FillTo = geometry.FillTo,
        Tags = geometry.Tags ?? template.Tags,
        Tuning = geometry.Tuning ?? template.Tuning,
        Soft = geometry.Soft ?? template.Soft,
        Scene = geometry.Scene ?? template.Scene,
    };

    /// <summary>Whether an object's frame changes with fight time (§7): it has a motion of its
    /// own, or rides a moving part's socket, or its parent moves.</summary>
    public static bool Moves(PlacedObject o, IReadOnlyDictionary<string, PlacedObject> layer, int depth = 0)
    {
        if (o == null || depth > MaxDepth) return false;
        if (MotionOf(o) != null) return true;
        if (o.Parent == null || layer == null || !layer.TryGetValue(o.Parent, out PlacedObject parent)) return false;
        if (ObjectKindRegistry.TryGet(parent.Kind, out ObjectKind kind) && SocketOnMovingPart(kind, o.Socket)) return true;
        return Moves(parent, layer, depth + 1);
    }

    /// <summary>Whether a socket path (`part/…/name`) passes through a part that has a motion.</summary>
    public static bool SocketOnMovingPart(ObjectKind kind, string socket)
    {
        if (kind == null || string.IsNullOrEmpty(socket) || socket.IndexOf('/') < 0) return false;
        List<PartDef> level = kind.Parts;
        foreach (string name in socket.Substring(0, socket.LastIndexOf('/')).Split('/'))
        {
            PartDef part = level?.Find(p => p?.Name == name);
            if (part == null) return false;
            if (part.Motion != null) return true;
            level = part.Parts;
        }
        return false;
    }

    /// <summary>Whether a kind moves at all: as a whole (<see cref="ObjectKind.Motion"/>) or by a part.</summary>
    public static bool KindMoves(ObjectKind kind) => kind != null && (kind.Motion != null || HasMovingParts(kind.Parts));

    /// <summary>Whether a kind has any part that moves (the editor offers its motion preview then).</summary>
    public static bool HasMovingParts(List<PartDef> parts)
    {
        if (parts == null) return false;
        foreach (PartDef p in parts) if (p != null && (p.Motion != null || HasMovingParts(p.Parts))) return true;
        return false;
    }

    /// <summary>A lookup of a layer's objects by id, for <see cref="FrameOf"/>.</summary>
    public static Dictionary<string, PlacedObject> Index(MapLayerData layer)
    {
        var byId = new Dictionary<string, PlacedObject>(StringComparer.Ordinal);
        if (layer?.Objects == null) return byId;
        foreach (PlacedObject o in layer.Objects)
            if (o != null && !string.IsNullOrEmpty(o.Id)) byId[o.Id] = o;
        return byId;
    }

    /// <summary>Headless guard: flip/turn order, parenting through a flipped parent, part frames.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add(what); }
        static bool Near(MapPoint a, MapPoint b) => a.DistanceTo(b) < 0.01f;

        var frame = new ObjectFrame(new MapPoint(100f, 200f), 90f, true);
        // Mirror (10, 0) → (−10, 0); a quarter turn clockwise → (0, −10); then move.
        Check(Near(frame.Apply(new MapPoint(10f, 0f)), new MapPoint(100f, 190f)), "a frame must mirror, then turn, then move");

        var parent = new ObjectFrame(new MapPoint(0f, 0f), 30f, true);
        var child = new ObjectFrame(new MapPoint(5f, 7f), 20f, false);
        MapPoint p = new(3f, -4f);
        Check(Near(parent.Then(child).Apply(p), parent.Apply(child.Apply(p))), "composing frames must equal applying them in turn");
        Check(parent.Then(child).Flip && Math.Abs(parent.Then(child).RotDeg - 10f) < 0.001f,
            "a child of a mirrored parent turns the other way");

        var placed = new PlacedObject { Id = "o1", Kind = "core.box", X = 640f, Y = 320f, Rot = 0f };
        ObjectFrame root = FrameOf(placed, null);
        Check(Near(root.Origin, new MapPoint(640f, 320f)) && !root.Flip, "a root's frame is its pivot");
        return failures;
    }
}
