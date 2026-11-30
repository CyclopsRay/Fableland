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
/// MapObjects.gdd §5, §7 — how ONE placed copy runs its kind's motions. Its clock runs
/// <see cref="PlacedObject.PhaseSec"/> ahead of the fight's for every motion of it — its own, its
/// kind's and its parts' — except a STRUCK one, which keeps the time since its strike. A part moves by
/// the copy's own motion for it (<see cref="PlacedObject.PartMotions"/>, by part path) or else by the
/// kind's; a motion that <see cref="MotionDef.Follows"/> a sibling takes that sibling's as THIS copy
/// runs it, on its own axis (the crane's trolley over the net a map gave its own loop). With no
/// <see cref="Placed"/> it is the kind as drawn (the catalogue, the palette). Pure C#.
/// </summary>
public readonly record struct CopyMotion(ObjectKind Kind, PlacedObject Placed)
{
    /// <summary>The copy of a placed object, its kind looked up (null when the kind is unknown).</summary>
    public static CopyMotion Of(PlacedObject o) =>
        new(o != null && ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) ? kind : null, o);

    /// <summary>Seconds this copy's motions run ahead of the fight clock.</summary>
    public double Shift => Placed == null || !float.IsFinite(Placed.PhaseSec) ? 0.0 : Placed.PhaseSec;

    /// <summary>The time <paramref name="m"/> is posed at, at fight time <paramref name="t"/>: this
    /// copy's clock — or, for a struck motion, t itself (the time since its strike).</summary>
    public double At(MotionDef m, double t) => ObjectMotion.IsStruck(m) ? t : t + Shift;

    /// <summary>The motion of the whole copy: its own, else its kind's (a boat's bob); null when still.</summary>
    public MotionDef Whole => Placed?.Motion ?? Kind?.Motion;

    /// <summary>The motion of <paramref name="part"/> (at <paramref name="path"/> from the kind's root:
    /// `net`, `arm/net`; null = its name) in this copy, or null when it stands still.</summary>
    public MotionDef Part(PartDef part, string path = null)
    {
        if (part == null) return null;
        path ??= part.Name;
        MotionDef m = Replaced(path, out MotionDef own) ? own : part.Motion;
        if (m?.Follows == null) return m;
        // A follower: its leader beside it, as this copy runs it, on the follower's own axis. A leader
        // that is still, struck or itself a follower leaves it still (the registry and the content
        // check refuse those).
        int slash = path.LastIndexOf('/');
        string leaderPath = (slash < 0 ? "" : path.Substring(0, slash + 1)) + m.Follows;
        MotionDef lead = Replaced(leaderPath, out MotionDef ownLead) ? ownLead : ObjectPlacement.FindPart(Kind, leaderPath)?.Motion;
        if (lead == null || lead.Follows != null || ObjectMotion.IsStruck(lead)) return null;
        return lead.FollowedOn(m.Axis);
    }

    /// <summary>A part's art stretch at fight time t (a flicker's, §7) on this copy's clock.</summary>
    public float Stretch(MotionDef m, double t) => ObjectMotion.Stretch(m, At(m, t));

    private bool Replaced(string path, out MotionDef motion)
    {
        motion = null;
        return Placed?.PartMotions != null && Placed.PartMotions.TryGetValue(path, out motion);
    }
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
        // The parent's parts move on the PARENT's clock (its PhaseSec, its part motions).
        return SocketFrame(new CopyMotion(kind, parent), parentFrame, child.Socket, t);
    }

    private static ObjectFrame OwnFrame(PlacedObject o, double t)
    {
        var frame = new ObjectFrame(new MapPoint(o.X, o.Y), o.Rot, o.FlipX);
        // A whole-object motion moves it about its pivot (a boat's bob, a cloud's drift), on its clock.
        CopyMotion copy = CopyMotion.Of(o);
        MotionDef motion = copy.Whole;
        if (motion != null) frame = frame.Then(ObjectMotion.Pose(motion, copy.At(motion, t)));
        return frame;
    }

    /// <summary>The motion that moves a whole placed object (§7): its own <see cref="PlacedObject.Motion"/>,
    /// else its kind's <see cref="ObjectKind.Motion"/> (a boat's bob); null when it stands still.</summary>
    public static MotionDef MotionOf(PlacedObject o) => o == null ? null : CopyMotion.Of(o).Whole;

    /// <summary>The frame of a socket (`name` or `part/name`) inside a copy whose frame is
    /// <paramref name="objectFrame"/>, its parts posed on that copy's clock at fight time t. An
    /// unknown socket is the object's pivot.</summary>
    public static ObjectFrame SocketFrame(CopyMotion copy, ObjectFrame objectFrame, string socket, double t)
    {
        if (string.IsNullOrEmpty(socket) || copy.Kind == null) return objectFrame;
        int slash = socket.LastIndexOf('/');
        if (slash < 0)
            return TryFindSocket(copy.Kind.Sockets, socket, out SocketDef s)
                ? objectFrame.Then(new ObjectFrame(s.Point, 0f, false)) : objectFrame;

        string partPath = socket.Substring(0, slash), name = socket.Substring(slash + 1);
        if (!TryFindPart(copy, partPath, objectFrame, t, out PartDef part, out ObjectFrame partFrame)) return objectFrame;
        return TryFindSocket(part.Sockets, name, out SocketDef ps) ? partFrame.Then(new ObjectFrame(ps.Point, 0f, false)) : partFrame;
    }

    /// <summary>Finds a part of a copy's kind by its path (`sails`, `crane/net`) and its world frame
    /// at fight time t, each part on the way posed as that copy runs it.</summary>
    public static bool TryFindPart(CopyMotion copy, string path, ObjectFrame objectFrame, double t,
        out PartDef found, out ObjectFrame frame)
    {
        found = null;
        frame = objectFrame;
        if (copy.Kind == null || string.IsNullOrEmpty(path)) return false;
        List<PartDef> level = copy.Kind.Parts;
        string at = "";
        foreach (string name in path.Split('/'))
        {
            PartDef next = level?.Find(p => p?.Name == name);
            if (next == null) return false;
            at = at.Length == 0 ? name : at + "/" + name;
            frame = PartFrame(frame, next, t, copy, at);
            found = next;
            level = next.Parts;
        }
        return found != null;
    }

    /// <summary>The kind's part at a path from its root (`net`, `arm/net`), or null.</summary>
    public static PartDef FindPart(ObjectKind kind, string path)
    {
        if (kind == null || string.IsNullOrEmpty(path)) return null;
        PartDef found = null;
        List<PartDef> level = kind.Parts;
        foreach (string name in path.Split('/'))
        {
            found = level?.Find(p => p?.Name == name);
            if (found == null) return null;
            level = found.Parts;
        }
        return found;
    }

    /// <summary>A part's world frame at fight time t: its origin in the parent's frame, moved by its
    /// motion as <paramref name="copy"/> runs it (<see cref="CopyMotion.Part"/>, on the copy's clock).
    /// <paramref name="path"/> is the part's path from the kind's root (null: a top-level part).</summary>
    public static ObjectFrame PartFrame(ObjectFrame parentFrame, PartDef part, double t, CopyMotion copy, string path = null)
    {
        MotionDef m = copy.Part(part, path);
        return PartFrameAt(parentFrame, part, m, copy.At(m, t));
    }

    /// <summary>A part's world frame moved by a motion already resolved for its copy, posed at
    /// <paramref name="at"/> — the copy's clock for that motion (<see cref="CopyMotion.At"/>), or the
    /// time since a strike. What a builder captures once and poses every tick.</summary>
    public static ObjectFrame PartFrameAt(ObjectFrame parentFrame, PartDef part, MotionDef motion, double at)
    {
        var rest = new ObjectFrame(part.Origin, 0f, false);
        ObjectFrame posed = motion != null ? rest.Then(ObjectMotion.Pose(motion, at)) : rest;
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
        if (geometry != null) AddParts(geometry.Parts, frame, t, "", new CopyMotion(kind, o), result);
        return result;
    }

    private static void AddParts(IReadOnlyList<PartGeometry> parts, ObjectFrame parentFrame, double t, string prefix,
        CopyMotion copy, List<(SampledCollider, string)> result)
    {
        foreach (PartGeometry part in parts)
        {
            string path = prefix + part.Def.Name;
            ObjectFrame frame = PartFrame(parentFrame, part.Def, t, copy, path);
            foreach (SampledCollider c in part.Colliders) result.Add((frame.Apply(c), path));
            AddParts(part.Parts, frame, t, path + "/", copy, result);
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
        if (SocketOnMovingPart(CopyMotion.Of(parent), o.Socket)) return true;
        return Moves(parent, layer, depth + 1);
    }

    /// <summary>Whether a socket path (`part/…/name`) passes through a part that moves in this copy.</summary>
    public static bool SocketOnMovingPart(CopyMotion copy, string socket)
    {
        if (copy.Kind == null || string.IsNullOrEmpty(socket) || socket.IndexOf('/') < 0) return false;
        List<PartDef> level = copy.Kind.Parts;
        string at = "";
        foreach (string name in socket.Substring(0, socket.LastIndexOf('/')).Split('/'))
        {
            PartDef part = level?.Find(p => p?.Name == name);
            if (part == null) return false;
            at = at.Length == 0 ? name : at + "/" + name;
            if (copy.Part(part, at) != null) return true;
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

        // A copy's say over its kind's motion (§7): its clock, its parts' own motions, followers, struck parts.
        var loop = new MotionDef { Type = ObjectMotion.Path, Points = new[] { new[] { -200f, 100f }, new[] { -200f, -100f }, new[] { 0f, 200f } },
                                   PeriodSec = 12f, HoldSec = 1f, Mode = "pingpong", Easing = "smooth" };
        var kind = new ObjectKind
        {
            Id = "test.crane",
            Parts = new List<PartDef>
            {
                new() { Name = "trolley", At = new[] { 500f, -600f }, Motion = new MotionDef { Type = ObjectMotion.Path, Follows = "net", Axis = "x" } },
                new() { Name = "net", At = new[] { 500f, -350f }, Motion = loop },
                new() { Name = "bell", At = new[] { 0f, -900f }, Motion = new MotionDef { Type = ObjectMotion.Pendulum, AmplitudeDeg = 18f, PeriodSec = 0.8f, SettleSec = 2f } },
            },
        };
        PartDef trolleyDef = kind.Parts[0], netDef = kind.Parts[1], bellDef = kind.Parts[2];
        var plain = new CopyMotion(kind, new PlacedObject { Id = "a", Kind = kind.Id });
        var ahead = new CopyMotion(kind, new PlacedObject { Id = "b", Kind = kind.Id, PhaseSec = 2.5f });
        MapPoint NetAt(CopyMotion c, double t) => PartFrame(ObjectFrame.Identity, netDef, t, c, "net").Origin;
        MapPoint TrolleyAt(CopyMotion c, double t) => PartFrame(ObjectFrame.Identity, trolleyDef, t, c, "trolley").Origin;
        bool shifted = true, over = true;
        for (double t = 0; t < 12.0; t += 0.25)
        {
            shifted &= Near(NetAt(ahead, t), NetAt(plain, t + 2.5)) && Near(TrolleyAt(ahead, t), TrolleyAt(plain, t + 2.5));
            over &= Math.Abs(TrolleyAt(ahead, t).X - NetAt(ahead, t).X) < 0.01f && Math.Abs(TrolleyAt(ahead, t).Y + 600f) < 0.01f;
        }
        Check(shifted, "a copy's PhaseSec poses every motion of it that much later on the kind's clock");
        Check(over, "a follower (the trolley) stays over its leader (the net) on its own axis");
        Check(Math.Abs(PartFrame(ObjectFrame.Identity, bellDef, 0.2, ahead, "bell").RotDeg - PartFrame(ObjectFrame.Identity, bellDef, 0.2, plain, "bell").RotDeg) < 1e-4f,
            "a struck part keeps the time since its strike, whatever the copy's PhaseSec");

        var slower = new MotionDef { Type = ObjectMotion.Path, Points = loop.Points, PeriodSec = 20f, Mode = "pingpong" };
        var ownLoop = new CopyMotion(kind, new PlacedObject { Id = "c", Kind = kind.Id, PartMotions = new Dictionary<string, MotionDef> { ["net"] = slower } });
        bool follows = true, differs = false;
        for (double t = 0; t < 20.0; t += 0.5)
        {
            follows &= Math.Abs(TrolleyAt(ownLoop, t).X - NetAt(ownLoop, t).X) < 0.01f;
            differs |= !Near(NetAt(ownLoop, t), NetAt(plain, t));
        }
        Check(follows && differs && ObjectMotion.PeriodOf(ownLoop.Part(trolleyDef)) == 20.0,
            "a copy's own loop for the net moves the net, and the trolley that follows it, on that loop");

        var stopped = new CopyMotion(kind, new PlacedObject { Id = "d", Kind = kind.Id, PartMotions = new Dictionary<string, MotionDef> { ["net"] = null } });
        Check(stopped.Part(netDef) == null && stopped.Part(trolleyDef) == null && Near(NetAt(stopped, 3.0), netDef.Origin),
            "a copy's null part motion stops the part at its rest place, and what follows it");
        var railOnly = new CopyMotion(kind, new PlacedObject { Id = "e", Kind = kind.Id,
            PartMotions = new Dictionary<string, MotionDef> { ["trolley"] = new MotionDef { Type = ObjectMotion.Bob, Amplitude = new[] { 10f, 0f }, PeriodSec = 2f } } });
        Check(railOnly.Part(trolleyDef)?.Type == ObjectMotion.Bob && railOnly.Part(netDef) == loop,
            "a copy's own motion for a follower replaces the following; its leader keeps the kind's");

        // What the content check refuses of a copy's say (MapObjectValidation.MotionProblems).
        int ProblemsOf(Dictionary<string, MotionDef> parts) =>
            MapObjectValidation.MotionProblems(new PlacedObject { Id = "g", Kind = kind.Id, PhaseSec = 1f, PartMotions = parts }, kind).Count;
        var bob = new MotionDef { Type = ObjectMotion.Bob, Amplitude = new[] { 0f, 8f }, PeriodSec = 2f };
        Check(ProblemsOf(null) == 0 && ProblemsOf(new() { ["net"] = slower }) == 0 && ProblemsOf(new() { ["net"] = null }) == 0,
              "a copy's own loop, or a stopped net (its trolley stops too), is a well-formed say");
        Check(ProblemsOf(new() { ["hook"] = slower }) == 1, "a copy that moves a part its kind does not have is refused");
        Check(ProblemsOf(new() { ["net"] = bob }) == 1, "a copy whose net bobs leaves its trolley following a bob on a path's axis: refused");
        Check(ProblemsOf(new() { ["trolley"] = new MotionDef { Type = ObjectMotion.Path, Follows = "bell", Axis = "x" } }) == 1,
              "a follower of a struck part is refused");

        var bobbing = new PlacedObject { Id = "f", Kind = "test.unregistered", X = 100f, Y = 100f, PhaseSec = 1f,
                                         Motion = new MotionDef { Type = ObjectMotion.Bob, Amplitude = new[] { 0f, 12f }, PeriodSec = 4f } };
        Check(Near(FrameOf(bobbing, null, 0).Origin, new MapPoint(100f, 112f)), "a copy's PhaseSec shifts its whole-object motion too");
        return failures;
    }
}
