using System;
using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

namespace Fableland.Debug;

/// <summary>
/// DEBUG_MODE.md §13 — while DBG is on, every collider of the running scene is drawn over the world,
/// coloured by its kind of area in the map creator's own colours (the owner, 2026-12-13: "When DBG is on,
/// all item in game shows their collision box (different area have different color, we can use the setting
/// in the map creator)").
///
/// One node. <see cref="DebugManager"/> adds it to the scene on show while DBG is on and frees it when DBG
/// goes off: with DBG off there is no node, so nothing is listed, drawn or paid for. It only READS: a few
/// times a second, and at once when a collider enters the tree, it lists the tree's <c>CollisionShape2D</c>
/// and <c>CollisionPolygon2D</c> nodes (and the map's screens, which are polygons with no physics shape), and
/// every frame it follows the owners that can move. It asks the physics server nothing and writes to no
/// collider.
///
/// What a collider IS is read from what it was built as: its owner's class and collision layers, a one-way
/// shape, and the editor's tags a map object's collider carries (meta <c>map_tags</c>, set by
/// <c>MapObjectPhysics</c>). No object has code for this. Its colour is the editor's own
/// (<see cref="MapObjectArt.OverlayColor(string, Func{string, bool})"/>: the table the editor's canvas, its
/// palette and the collider studio draw with); a kind the editor has no colour for takes one from its
/// collision layer. <see cref="Kinds"/> is the whole table.
/// </summary>
public partial class CollisionOverlay : Node2D
{
    // ------------------------------------------------------------------ kinds and colours

    public const string KindStandable = "standable", KindSolid = "solid", KindSoft = "soft", KindWater = "water",
        KindHazard = "hazard", KindScreen = "screen", KindTrigger = "trigger", KindPlayer = "player", KindFoe = "foe",
        KindProjectile = "projectile", KindOther = "other";

    /// <summary>A kind of area: its name, where its colour comes from, the colour.</summary>
    public sealed record KindDef(string Id, string From, Color Color);

    private static KindDef[] _kinds;

    /// <summary>Every kind, in the legend's order. The first seven colours are the editor's (asked of its table,
    /// not copied); a fighter's and a foe's are the editor's spawn and nest markers'; a projectile's is this
    /// overlay's own, for collision layer 5; "other" is the editor's colour for a collider with no role.</summary>
    public static IReadOnlyList<KindDef> Kinds => _kinds ??= new[]
    {
        new KindDef(KindStandable, "editor: a one-way, or a solid tagged as a surface to stand on", Editor(ColliderRoles.OneWay)),
        new KindDef(KindSolid, "editor: solid", Editor(ColliderRoles.Solid)),
        new KindDef(KindSoft, "editor: soft", Editor(ColliderRoles.Soft)),
        new KindDef(KindWater, "editor: soft tagged water or lift", Editor(ColliderRoles.Soft, WaterTag)),
        new KindDef(KindHazard, "editor: hazard", Editor(ColliderRoles.Hazard)),
        new KindDef(KindScreen, "editor: screen", Editor(ColliderRoles.Screen)),
        new KindDef(KindTrigger, "editor: trigger", Editor(ColliderRoles.Trigger)),
        new KindDef(KindPlayer, "layer 1 Player: the editor's spawn marker", MapObjectArt.MarkerColor(ObjectMarkers.Spawn)),
        new KindDef(KindFoe, "layer 2 Foes: the editor's nest marker", MapObjectArt.MarkerColor(ObjectMarkers.Nest)),
        new KindDef(KindProjectile, "layer 5 Projectile: the overlay's own", new Color("FF4FD8")),
        new KindDef(KindOther, "no layer: the editor's colour for a collider with no role", Editor("")),
    };

    /// <summary>The colour of a kind (magenta for a name that is none: a bug to see).</summary>
    public static Color ColorOf(string kind)
    {
        foreach (KindDef def in Kinds) if (def.Id == kind) return def.Color;
        return Colors.Magenta;
    }

    /// <summary>The kind a collision layer (1-based, <c>Units.Layer…</c>) stands for.</summary>
    public static string KindOfLayer(int layer) => layer switch
    {
        Units.LayerPlayer => KindPlayer,
        Units.LayerFoes => KindFoe,
        Units.LayerGround => KindSolid,
        Units.LayerPlatform => KindStandable,
        Units.LayerProjectile => KindProjectile,
        Units.LayerHazard => KindHazard,
        _ => KindOther,
    };

    private const string WaterTag = "water";

    private static Color Editor(string role, string tag = null) =>
        MapObjectArt.OverlayColor(role, tag == null ? null : t => t == tag);

    // ------------------------------------------------------------------ the list

    /// <summary>One collider on the list: a shape node, what it is, and where it is drawn.</summary>
    public sealed class Entry
    {
        /// <summary>The CollisionShape2D, the CollisionPolygon2D or the map's hiding zone.</summary>
        public Node2D Node { get; internal set; }
        /// <summary>The body or area the shape belongs to; null for a hiding zone or a shape with no owner.</summary>
        public CollisionObject2D Owner { get; internal set; }
        public string Kind { get; internal set; }
        public Color Color { get; internal set; }
        /// <summary>False for a shape that is switched off, or whose owner takes no part in physics now (on no
        /// layer and looking at none, its node switched off, an area that neither watches nor can be watched):
        /// it is there and collides with nothing now (a cloud that let go, a pool not yet formed). Drawn faint,
        /// unfilled. One that is also hidden is put away (a pooled bubble at rest) and is not on the list at all.</summary>
        public bool Active { get; internal set; }
        /// <summary>Its owner can move, so it is followed every frame (anything but a plain StaticBody2D).</summary>
        public bool Moves { get; internal set; }
        /// <summary>Where the shape is drawn: the node's global transform, as of this frame.</summary>
        public Transform2D Transform { get; internal set; }
        /// <summary>rect, circle, capsule, segment, convex, concave, polygon, boundary, ray; "none" for a shape with no form.</summary>
        public string Form { get; internal set; }
        /// <summary>The editor's tags of the collider it was built from ("rooftop,crabSafe"), or "".</summary>
        public string Tags { get; internal set; } = "";
        public bool OneWay { get; internal set; }
        /// <summary>MapObjects.gdd §7a: the overlap rule leaves this collider out for the player now (a one-way under a
        /// sail, a sea under a boat's deck). Drawn dashed, unfilled, in <see cref="LeftOutColor"/>.</summary>
        public bool LeftOut { get; internal set; }

        internal Anchor Anchor;
        internal Transform2D Local = Transform2D.Identity;
        internal Shape2D Shape;
        internal Vector2 A, B;              // rect: A = size; segment: A, B; boundary: A = normal, B.X = distance
        internal float Radius;              // circle, capsule; ray: its length
        internal Vector2[] Points;          // convex, polygon, capsule: the outline; concave: segment pairs
        internal Vector2[] Closed;          // the outline with its first point again, for a polyline
        internal bool Fillable;
        internal bool Wide;                 // a sensing area this big is not filled (IsWide)
        internal bool TagsRead;
        internal int PointsAge;
        internal int Seen;
        internal ulong Stamp;
    }

    /// <summary>What shapes hang off: a body, an area, a hiding zone. Followed as one.</summary>
    internal sealed class Anchor
    {
        public Node2D Node;
        public CollisionObject2D Body;
        public bool SameView, Moves, Live, PutAway;
        public Transform2D Xf;
        public string Role;                 // the editor's role, when the owner alone says it
        public string Kind;                 // else the kind its layers say
        public string Tags = "";
        public bool Watery;
        public bool TagsRead;
        public int Seen;
        public readonly List<Entry> Entries = new();
    }

    private readonly List<Entry> _entries = new();
    private readonly List<Anchor> _anchors = new();
    private readonly Dictionary<Node, Entry> _entryOf = new();
    private readonly Dictionary<Node, Anchor> _anchorOf = new();
    private readonly Dictionary<string, int> _counts = new();
    private int _generation;
    private ulong _nextRefreshMs, _lastListMs;
    private bool _arrival;                  // a collider entered the tree since the last list
    private ulong _stillStamp, _legendStamp;
    private float _stillPx;                 // the stroke the still shapes were last drawn with
    private Node2D _moving;
    private CanvasLayer _legendLayer;
    private Control _legend;

    /// <summary>Every collider on show, in tree order: shapes, then polygons, then screens. Read-only.</summary>
    public IReadOnlyList<Entry> Entries => _entries;

    /// <summary>How many of the list's entries are of <paramref name="kind"/>.</summary>
    public int CountOf(string kind) => _counts.TryGetValue(kind, out int n) ? n : 0;

    /// <summary>The list's entry for a shape node, or null.</summary>
    public Entry EntryOf(Node shape) => shape != null && _entryOf.TryGetValue(shape, out Entry e) && _entries.Contains(e) ? e : null;

    /// <summary>How many times the list was made again, and how many shapes the last passes drew (the still
    /// ones, the moving ones): what a check reads, since a list has no pixels.</summary>
    public int Refreshes { get; private set; }
    public int DrawnStill { get; private set; }
    public int DrawnMoving { get; private set; }
    /// <summary>Draw passes so far: the still shapes are drawn again only when they change.</summary>
    public int StillPasses { get; private set; }
    public int MovingPasses { get; private set; }

    /// <summary>Overlays now in the tree, in the whole game: 0 while DBG is off.</summary>
    public static int InTree { get; private set; }

    /// <summary>The list is made again this often (real time, so a sped-up check pays no more).</summary>
    public const ulong RefreshMs = 250;

    /// <summary>…and sooner when a collider enters the tree: a shot's box is on it from its first frames, and
    /// a blow's short-lived area is seen at all. Never sooner than this after the last list.</summary>
    public const ulong ArrivalGapMs = 50;

    /// <summary>Lists made early, for a collider that arrived.</summary>
    public int EarlyLists { get; private set; }

    /// <summary>The colour of a collider the overlap rule leaves out for the player now (MapObjects.gdd §7a): the overlay's
    /// own, like a projectile's.</summary>
    public static readonly Color LeftOutColor = new("FFFFFF");

    /// <summary>How many blocks (bodies and volumes, not shapes) the overlap rule leaves out for the player now.</summary>
    public int LeftOutCount { get; private set; }

    // the owners the player's overlap rule left out at the last look (instance ids), to redraw only when they change
    private readonly HashSet<ulong> _leftOut = new();
    private readonly HashSet<ulong> _leftOutNow = new();
    private bool _remark;
    private readonly HashSet<ulong> _owners = new();

    /// <summary>Outline and fill as the editor's overlay draws them (GridView: 2 px, a 0.28 fill).</summary>
    public const float OutlinePx = 2f, FillAlpha = 0.28f;
    private const float FaintAlpha = 0.4f, TriggerFillAlpha = 0.10f;
    private const int PointsEvery = 4;      // point lists are read again once a second, sizes every time

    // ------------------------------------------------------------------ life

    public override void _EnterTree()
    {
        InTree++;
        GetTree().NodeAdded += OnNodeAdded;
    }

    public override void _ExitTree()
    {
        InTree--;
        GetTree().NodeAdded -= OnNodeAdded;
    }

    private void OnNodeAdded(Node node)
    {
        if (node is CollisionShape2D or CollisionPolygon2D) _arrival = true;
    }

    public override void _Ready()
    {
        // Over the world, whatever the scene's root is: its own frame, above every art layer of the world's
        // canvas. The HUD is a CanvasLayer over that canvas, so it stays on top.
        TopLevel = true;
        ZAsRelative = false;
        ZIndex = (int)RenderingServer.CanvasItemZMax;
        ProcessMode = ProcessModeEnum.Always;       // a paused fight keeps its boxes, and DBG can be turned on in it
        ProcessPriority = 1000;                     // after the frame's movers

        _moving = new Node2D { Name = "Moving" };
        _moving.Draw += DrawMoving;
        AddChild(_moving);

        // The legend is on the screen, not in the world: a layer over the world's canvas and under the HUD's.
        _legendLayer = new CanvasLayer { Name = "Legend", Layer = 0 };
        _legend = new Control { Name = "Kinds", MouseFilter = Control.MouseFilterEnum.Ignore };
        _legend.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _legend.Draw += DrawLegend;
        _legendLayer.AddChild(_legend);
        AddChild(_legendLayer);
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksMsec();
        bool early = _arrival && now < _nextRefreshMs && now >= _lastListMs + ArrivalGapMs;
        if (now >= _nextRefreshMs || early)
        {
            if (early) EarlyLists++;
            Refresh();
        }
        else Follow();
        MarkLeftOut();
        // A stroke is sized for the eye: when the camera's zoom has changed by a fifth since the still
        // shapes were drawn (a scene's camera taking over, a realm's view), they are drawn again.
        float px = ScreenPx();
        if (_stillPx > 0f && Mathf.Abs(px - _stillPx) > _stillPx * 0.2f) QueueRedraw();
    }

    /// <summary>Empties the list at once (DBG went off: the node itself goes at the frame's end).</summary>
    public void Clear()
    {
        _entries.Clear();
        _anchors.Clear();
        _entryOf.Clear();
        _anchorOf.Clear();
        _counts.Clear();
        Visible = false;
        SetProcess(false);
        if (_legendLayer != null) _legendLayer.Visible = false;
    }

    // ------------------------------------------------------------------ making the list

    /// <summary>Lists the tree's colliders again. Called a few times a second; a check may call it itself.</summary>
    public void Refresh()
    {
        if (!IsInsideTree()) return;
        _lastListMs = Time.GetTicksMsec();
        _nextRefreshMs = _lastListMs + RefreshMs;
        _arrival = false;
        Refreshes++;
        _generation++;
        _entries.Clear();
        _anchors.Clear();
        Viewport view = GetViewport();
        Node root = GetTree().Root;

        foreach (Node node in root.FindChildren("*", "CollisionShape2D", true, false))
            if (node is CollisionShape2D shape) Touch(shape, view);
        foreach (Node node in root.FindChildren("*", "CollisionPolygon2D", true, false))
            if (node is CollisionPolygon2D polygon) Touch(polygon, view);
        // A screen is a polygon a body hides in, with no physics shape (MapObjects.gdd §6). Sky cover is left
        // out: it is the soft crown already on the list.
        foreach (Node node in GetTree().GetNodesInGroup(MapHidingZone.Group))
            if (node is MapHidingZone { SkyOnly: false } zone) Touch(zone, view);

        Forget();
        Tally();
        _remark = true;                 // a new list: mark it afresh at the next look
    }

    /// <summary>MapObjects.gdd §7a — what the overlap rule leaves out for the player now, read off its fighter
    /// (<c>CharacterController.Overlap</c>): those colliders are marked, and drawn again only when the set changes.</summary>
    private void MarkLeftOut()
    {
        _leftOutNow.Clear();
        OverlapRule rule = CharacterController.LocalPlayer is { } player && IsInstanceValid(player) ? player.Overlap : null;
        if (rule != null)
        {
            foreach (CollisionObject2D c in rule.OmittedPlatforms) _leftOutNow.Add(c.GetInstanceId());
            foreach (SoftVolume v in rule.OmittedVolumes) _leftOutNow.Add(v.GetInstanceId());
        }
        if (!_remark && _leftOutNow.SetEquals(_leftOut)) return;
        _remark = false;
        _leftOut.Clear();
        _leftOut.UnionWith(_leftOutNow);
        bool still = false, moving = false;
        _owners.Clear();
        foreach (Entry e in _entries)
        {
            bool now = _leftOutNow.Count > 0 && e.Owner != null && IsInstanceValid(e.Owner) && _leftOutNow.Contains(e.Owner.GetInstanceId());
            if (now) _owners.Add(e.Owner.GetInstanceId());
            if (now == e.LeftOut) continue;
            e.LeftOut = now;
            if (e.Moves) moving = true;
            else still = true;
        }
        if (still) QueueRedraw();
        if (moving) _moving.QueueRedraw();
        if (_owners.Count != LeftOutCount) _legend.QueueRedraw();
        LeftOutCount = _owners.Count;
    }

    private void Touch(Node2D node, Viewport view)
    {
        Node2D anchorNode = node is MapHidingZone ? node : node.GetParent() as CollisionObject2D ?? node;
        if (!_anchorOf.TryGetValue(anchorNode, out Anchor anchor))
        {
            anchor = new Anchor { Node = anchorNode, Body = anchorNode as CollisionObject2D };
            anchor.SameView = anchorNode.GetViewport() == view;     // an off-screen viewport's map is not this world
            _anchorOf[anchorNode] = anchor;
        }
        if (!anchor.SameView) { anchor.Seen = _generation; return; }
        if (anchor.Seen != _generation)
        {
            anchor.Seen = _generation;
            anchor.Entries.Clear();
            ReadAnchor(anchor);
            if (!anchor.PutAway) _anchors.Add(anchor);
        }
        if (anchor.PutAway) return;     // a pooled thing at rest is not in the game: neither listed nor drawn

        if (!_entryOf.TryGetValue(node, out Entry entry))
        {
            entry = new Entry { Node = node, Owner = anchor.Body, Anchor = anchor };
            _entryOf[node] = entry;
        }
        entry.Seen = _generation;
        entry.Anchor = anchor;
        entry.Owner = anchor.Body;
        ReadEntry(entry, anchor);
        anchor.Entries.Add(entry);
        _entries.Add(entry);
    }

    /// <summary>What the owner says of its shapes: where it is, whether it moves, and its role or layer kind.</summary>
    private static void ReadAnchor(Anchor a)
    {
        a.Xf = a.Node.GlobalTransform;
        a.Role = null;
        a.Kind = KindOther;
        a.Watery = false;
        a.PutAway = false;
        CollisionObject2D body = a.Body;
        if (body == null)
        {
            // a hiding zone moves with its object; a shape with no owner collides with nothing
            a.Moves = true;
            a.Live = a.Node is MapHidingZone;
            if (a.Node is MapHidingZone) a.Role = ColliderRoles.Screen;
            return;
        }

        // Live: it is on a layer or looks at one, its node is not switched off, and an area watches or can
        // be watched. Off AND hidden is a thing put away (a pooled bubble at rest, parked at the origin).
        uint layer = body.CollisionLayer, mask = body.CollisionMask;
        a.Live = (layer | mask) != 0 && body.ProcessMode != ProcessModeEnum.Disabled;
        if (a.Live && body is Area2D area) a.Live = (mask != 0 && area.Monitoring) || (layer != 0 && area.Monitorable);
        a.PutAway = !a.Live && !body.IsVisibleInTree();
        if (a.PutAway) return;
        a.Moves = body is not StaticBody2D || body is AnimatableBody2D;
        if (!a.TagsRead)
        {
            a.TagsRead = true;
            a.Tags = TagsOf(body);
        }

        if (body is Hazard || On(layer, Units.LayerHazard)) a.Role = ColliderRoles.Hazard;
        else if (body is SoftVolume volume)
        {
            a.Role = ColliderRoles.Soft;
            a.Watery = volume.MediumKind == WaterTag;     // a sea laid as tiles carries no tag: its tuning says it
        }
        else if (body is StaticBody2D)
        {
            // the map's ground and walls, its one-way platforms; a shape may still say one-way itself.
            // A static body is never a fighter: its Player bit is the engine's default layer, which the
            // map's builders leave on beside Ground or Platform, so it is not read.
            if (On(layer, Units.LayerGround)) a.Role = ColliderRoles.Solid;
            else if (On(layer, Units.LayerPlatform)) a.Role = ColliderRoles.OneWay;
            else a.Kind = LayerKind(layer & ~(1u << (Units.LayerPlayer - 1)), KindOther);
        }
        else
        {
            // a body that moves, or an area: its layer says whose it is; an area on no layer only senses
            a.Kind = LayerKind(layer, body is Area2D ? KindTrigger : KindOther);
            if (a.Kind == KindTrigger) a.Role = ColliderRoles.Trigger;
        }
    }

    /// <summary>The kind of the first layer a body is on, in this order: a fighter's or a foe's body is that
    /// before it is anything else, then a projectile, then ground, a platform, a hazard.</summary>
    private static string LayerKind(uint layer, string none)
    {
        foreach (int l in LayerOrder) if (On(layer, l)) return KindOfLayer(l);
        return none;
    }

    private static readonly int[] LayerOrder =
    {
        Units.LayerPlayer, Units.LayerFoes, Units.LayerProjectile, Units.LayerGround, Units.LayerPlatform, Units.LayerHazard,
    };

    private static bool On(uint layers, int layer) => (layers & (1u << (layer - 1))) != 0;

    /// <summary>The editor's tags a built collider carries (MapObjectPhysics.Tag), or "".</summary>
    private static string TagsOf(Node node) => node.HasMeta(MapTagsMeta) ? node.GetMeta(MapTagsMeta).AsString() : "";

    private static readonly StringName MapTagsMeta = "map_tags";

    private void ReadEntry(Entry e, Anchor a)
    {
        e.Moves = a.Moves;
        bool disabled = false;
        if (e.Node is CollisionShape2D shape)
        {
            e.Local = shape.Transform;
            disabled = shape.Disabled;
            e.OneWay = shape.OneWayCollision;
            ReadShape(e, shape.Shape);
        }
        else if (e.Node is CollisionPolygon2D polygon)
        {
            e.Local = polygon.Transform;
            disabled = polygon.Disabled;
            e.OneWay = polygon.OneWayCollision;
            if (e.Points == null || ++e.PointsAge >= PointsEvery)
                SetPoints(e, polygon.Polygon, polygon.BuildMode == CollisionPolygon2D.BuildModeEnum.Solids ? "polygon" : "outline", anyShape: true);
        }
        else if (e.Node is MapHidingZone zone)
        {
            e.Local = Transform2D.Identity;
            if (e.Points == null || ++e.PointsAge >= PointsEvery) SetPoints(e, zone.Polygon, "polygon", anyShape: true);
        }
        if (e.Node == a.Node) e.Local = Transform2D.Identity;
        e.Transform = a.Xf * e.Local;
        e.Active = a.Live && !disabled && e.Form != "none";

        if (!e.TagsRead)
        {
            e.TagsRead = true;
            string own = TagsOf(e.Node);
            e.Tags = own.Length > 0 ? own : a.Tags;
        }

        // The editor's answer for a role and its tags; the kind is named after the colour it gave, so the
        // rule "this tag makes a solid standable" stays the editor's alone.
        string role = a.Role;
        if (a.Body is StaticBody2D && e.OneWay && role is null or ColliderRoles.Solid) role = ColliderRoles.OneWay;
        if (role != null)
        {
            string tags = e.Tags;
            bool watery = a.Watery;
            e.Color = MapObjectArt.OverlayColor(role, tag => HasTag(tags, tag) || (watery && tag == WaterTag));
            e.Kind = KindOfColor(e.Color, role);
        }
        else
        {
            e.Kind = a.Kind;
            e.Color = ColorOf(a.Kind);
        }
        e.Stamp = StampOf(e);
    }

    private static bool HasTag(string tags, string tag)
    {
        if (tags.Length == 0) return false;
        int at = 0;
        while ((at = tags.IndexOf(tag, at, StringComparison.Ordinal)) >= 0)
        {
            int end = at + tag.Length;
            if ((at == 0 || tags[at - 1] == ',') && (end == tags.Length || tags[end] == ',')) return true;
            at = end;
        }
        return false;
    }

    /// <summary>The kind whose colour the editor answered with; a role's own kind if it answered with none of them.</summary>
    private static string KindOfColor(Color color, string role)
    {
        foreach (KindDef def in Kinds)
            if (def.From.StartsWith("editor", StringComparison.Ordinal) && def.Id != KindOther && def.Color == color) return def.Id;
        return role switch
        {
            ColliderRoles.OneWay => KindStandable,
            ColliderRoles.Solid => KindSolid,
            ColliderRoles.Soft => KindSoft,
            ColliderRoles.Hazard => KindHazard,
            ColliderRoles.Screen => KindScreen,
            ColliderRoles.Trigger => KindTrigger,
            _ => KindOther,
        };
    }

    private static void ReadShape(Entry e, Shape2D shape)
    {
        bool same = ReferenceEquals(shape, e.Shape);
        e.Shape = shape;
        switch (shape)
        {
            case RectangleShape2D rect:
                e.Form = "rect";
                e.A = rect.Size;
                e.Wide = IsWide(e.A);
                break;
            case CircleShape2D circle:
                e.Form = "circle";
                e.Radius = circle.Radius;
                e.Wide = IsWide(new Vector2(e.Radius, e.Radius) * 2f);
                break;
            case CapsuleShape2D capsule:
            {
                float radius = capsule.Radius, height = capsule.Height;
                if (e.Form != "capsule" || radius != e.Radius || height != e.A.Y)
                {
                    e.Radius = radius;
                    e.A = new Vector2(radius * 2f, height);
                    SetPoints(e, CapsuleOutline(radius, height), "capsule", anyShape: false);
                }
                break;
            }
            case SegmentShape2D segment:
                e.Form = "segment";
                e.A = segment.A;
                e.B = segment.B;
                e.Wide = false;
                break;
            case ConvexPolygonShape2D convex:
                if (!same || e.Points == null || ++e.PointsAge >= PointsEvery) SetPoints(e, convex.Points, "convex", anyShape: false);
                break;
            case ConcavePolygonShape2D concave:
                if (!same || e.Points == null || ++e.PointsAge >= PointsEvery) SetPoints(e, concave.Segments, "concave", anyShape: false);
                break;
            case WorldBoundaryShape2D boundary:
                e.Form = "boundary";
                e.A = boundary.Normal;
                e.B = new Vector2(boundary.Distance, 0f);
                e.Wide = true;
                break;
            case SeparationRayShape2D ray:
                e.Form = "ray";
                e.Radius = ray.Length;
                e.Wide = false;
                break;
            default:
                e.Form = "none";
                break;
        }
    }

    /// <summary>A list of points as a form: its outline closed for a polyline, and whether it can be filled
    /// (a polygon that will not triangulate is drawn as its outline: Godot refuses to fill it, with an error).</summary>
    private static void SetPoints(Entry e, Vector2[] points, string form, bool anyShape)
    {
        e.PointsAge = 0;
        e.Form = form;
        points ??= Array.Empty<Vector2>();
        e.Points = points;
        if (form == "concave")
        {
            e.Closed = null;
            e.Fillable = false;
        }
        else
        {
            var closed = new Vector2[points.Length + (points.Length > 0 ? 1 : 0)];
            Array.Copy(points, closed, points.Length);
            if (points.Length > 0) closed[^1] = points[0];
            e.Closed = closed;
            e.Fillable = form != "outline" && points.Length >= 3 &&
                (anyShape ? Geometry2D.TriangulatePolygon(points).Length > 0 : Mathf.Abs(SignedArea(points)) > 0.5f);
        }
        if (points.Length < 2) { e.Form = "none"; e.Wide = false; return; }
        Vector2 lo = points[0], hi = points[0];
        foreach (Vector2 p in points) { lo = lo.Min(p); hi = hi.Max(p); }
        e.Wide = IsWide(hi - lo);
    }

    private static float SignedArea(Vector2[] points)
    {
        float sum = 0f;
        for (int i = 0; i < points.Length; i++) sum += points[i].Cross(points[(i + 1) % points.Length]);
        return sum * 0.5f;
    }

    /// <summary>More than 12 m each way (a third of a screen's width, over half its height): a sensing area
    /// that big is a whole map's or a whole pool's, and filling it would tint everything under it.</summary>
    private static bool IsWide(Vector2 size) => size.X > Units.Px(12f) && size.Y > Units.Px(12f);

    private static Vector2[] CapsuleOutline(float radius, float height)
    {
        const int Arc = 12;
        float half = Mathf.Max(0f, height * 0.5f - radius);
        var points = new Vector2[(Arc + 1) * 2];
        for (int i = 0; i <= Arc; i++)
        {
            float angle = Mathf.Pi * i / Arc;                       // the lower half-circle, right to left
            points[i] = new Vector2(Mathf.Cos(angle) * radius, half + Mathf.Sin(angle) * radius);
            points[Arc + 1 + i] = new Vector2(-Mathf.Cos(angle) * radius, -half - Mathf.Sin(angle) * radius);
        }
        return points;
    }

    /// <summary>Drops what the last pass did not see: a node freed, out of the tree, or with no shape left.</summary>
    private void Forget()
    {
        if (_entryOf.Count != _entries.Count)
        {
            var gone = new List<Node>();
            foreach ((Node node, Entry entry) in _entryOf) if (entry.Seen != _generation) gone.Add(node);
            foreach (Node node in gone) _entryOf.Remove(node);
        }
        if (_anchorOf.Count != _anchors.Count)
        {
            var gone = new List<Node>();
            foreach ((Node node, Anchor anchor) in _anchorOf) if (anchor.Seen != _generation) gone.Add(node);
            foreach (Node node in gone) _anchorOf.Remove(node);
        }
    }

    /// <summary>Counts the kinds and asks for a new picture of whatever changed.</summary>
    private void Tally()
    {
        _counts.Clear();
        ulong still = 14695981039346656037UL, legend = still;
        foreach (Entry e in _entries)
        {
            _counts[e.Kind] = CountOf(e.Kind) + 1;
            if (!e.Moves) still = Mix(Mix(still, e.Stamp), StampOf(e.Transform));
        }
        foreach (KindDef def in Kinds) legend = Mix(legend, (ulong)CountOf(def.Id));
        // The still shapes are drawn again only when one of them changed; the movers with every new list
        // (between two lists they are compared every frame: Follow).
        if (still != _stillStamp) { _stillStamp = still; QueueRedraw(); }
        _moving.QueueRedraw();
        if (legend != _legendStamp) { _legendStamp = legend; _legend.QueueRedraw(); }
    }

    private static ulong Mix(ulong hash, ulong value) => (hash ^ value) * 1099511628211UL;

    private static ulong Bits(float value) => (uint)BitConverter.SingleToInt32Bits(value);

    private static ulong StampOf(Transform2D t) =>
        Mix(Mix(Mix(Mix(Mix(Bits(t.X.X), Bits(t.X.Y)), Bits(t.Y.X)), Bits(t.Y.Y)), Bits(t.Origin.X)), Bits(t.Origin.Y));

    /// <summary>Everything of an entry that its picture depends on, but its place.</summary>
    private static ulong StampOf(Entry e)
    {
        ulong h = Mix(e.Color.ToRgba32(), (ulong)(e.Active ? 1 : 2) + (ulong)(e.Wide ? 4 : 0));
        h = Mix(h, (ulong)(e.Form?.GetHashCode() ?? 0));
        h = Mix(Mix(Mix(Mix(Mix(h, Bits(e.A.X)), Bits(e.A.Y)), Bits(e.B.X)), Bits(e.B.Y)), Bits(e.Radius));
        if (e.Points != null)
        {
            h = Mix(h, (ulong)e.Points.Length);
            foreach (Vector2 p in e.Points) h = Mix(Mix(h, Bits(p.X)), Bits(p.Y));
        }
        return Mix(h, StampOf(e.Local));
    }

    // ------------------------------------------------------------------ every frame

    /// <summary>Between two lists: whatever was freed leaves at once, and the owners that can move are asked
    /// where they are (one question an owner, however many shapes it carries).</summary>
    private void Follow()
    {
        bool moved = false, lost = false;
        foreach (Anchor a in _anchors)
        {
            if (!IsInstanceValid(a.Node)) { lost = true; continue; }
            if (!a.Moves) continue;
            if (!a.Node.IsInsideTree()) { lost = true; continue; }
            Transform2D xf = a.Node.GlobalTransform;
            if (xf == a.Xf) continue;
            a.Xf = xf;
            foreach (Entry e in a.Entries) e.Transform = xf * e.Local;
            moved = true;
        }
        if (!lost)
            foreach (Entry e in _entries)
                if (!IsInstanceValid(e.Node)) { lost = true; break; }
        if (lost)
        {
            Refresh();      // rare: a list made again is simpler than one mended, and as right
            return;
        }
        if (moved || GroundPointsChanged()) _moving.QueueRedraw();
    }

    private ulong _pointsStamp;

    /// <summary>True when a body went into a soft volume or out of every one since the last look (its diamond's fill),
    /// though nothing moved.</summary>
    private bool GroundPointsChanged()
    {
        ulong stamp = 14695981039346656037UL;
        foreach (Anchor a in _anchors)
        {
            if (!a.Moves || !IsInstanceValid(a.Body)) continue;
            int n = a.Body switch { CharacterController c => c.SoftVolumesInside.Count, BaseFoe f => f.SoftVolumesInside.Count, _ => -1 };
            if (n >= 0) stamp = Mix(Mix(stamp, a.Body.GetInstanceId()), (ulong)(n > 0 ? 1 : 0));
        }
        if (stamp == _pointsStamp) return false;
        _pointsStamp = stamp;
        return true;
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>One screen pixel in world pixels: a stroke is a size for the eye (Units.ViewPx at the resting zoom).</summary>
    private float ScreenPx()
    {
        float zoom = Mathf.Abs(GetCanvasTransform().X.X);
        return zoom > 0.01f ? 1f / zoom : Units.ViewPx(1f);
    }

    public override void _Draw()
    {
        StillPasses++;
        int drawn = 0;
        float px = _stillPx = ScreenPx();
        foreach (Entry e in _entries)
            if (!e.Moves && IsInstanceValid(e.Node) && DrawEntry(this, e, px)) drawn++;
        DrawSetTransformMatrix(Transform2D.Identity);
        DrawnStill = drawn;
    }

    private void DrawMoving()
    {
        MovingPasses++;
        int drawn = 0;
        float px = ScreenPx();
        foreach (Entry e in _entries)
            if (e.Moves && IsInstanceValid(e.Node) && DrawEntry(_moving, e, px)) drawn++;
        _moving.DrawSetTransformMatrix(Transform2D.Identity);
        DrawnMoving = drawn;
        DrawGroundPoints(px);
    }

    /// <summary>Ground points drawn in the last pass, and how many of them filled (their body in a soft volume).</summary>
    public int GroundPointsDrawn { get; private set; }
    public int GroundPointsIn { get; private set; }

    private readonly HashSet<ulong> _pointOwners = new();

    /// <summary>The ground point rule (2026-12-14): the point that decides whether a body is in a soft volume — the middle
    /// of the bottom of its box, a little up — as a small diamond on every fighter and foe, filled while it is in one.</summary>
    private void DrawGroundPoints(float px)
    {
        _pointOwners.Clear();
        int drawn = 0, inside = 0;
        float r = 7f * px;
        foreach (Entry e in _entries)
        {
            if (!e.Moves || e.Owner == null || !IsInstanceValid(e.Owner) || !_pointOwners.Add(e.Owner.GetInstanceId())) continue;
            Vector2 point;
            bool isIn;
            if (e.Owner is CharacterController c) { point = c.GroundPoint; isIn = c.SoftVolumesInside.Count > 0; }
            else if (e.Owner is BaseFoe f) { point = f.GroundPoint; isIn = f.SoftVolumesInside.Count > 0; }
            else continue;
            var diamond = new[] { point + new Vector2(0f, -r), point + new Vector2(r, 0f), point + new Vector2(0f, r), point + new Vector2(-r, 0f), point + new Vector2(0f, -r) };
            if (isIn) _moving.DrawColoredPolygon(diamond[..4], GroundPointColor);
            _moving.DrawPolyline(diamond, isIn ? Colors.White : GroundPointColor, 1.5f * px);
            drawn++;
            if (isIn) inside++;
        }
        GroundPointsDrawn = drawn;
        GroundPointsIn = inside;
    }

    /// <summary>The ground point's colour: a soft volume's, brighter.</summary>
    private static Color GroundPointColor => ColorOf(KindSoft).Lightened(0.35f) with { A = 1f };

    /// <summary>One shape, in its own frame: a translucent fill and an outline in its kind's colour.</summary>
    private static bool DrawEntry(CanvasItem on, Entry e, float px)
    {
        if (e.Form is null or "none") return false;
        Color line = e.Color;
        Color fill = e.Color with { A = e.Kind == KindTrigger ? TriggerFillAlpha : FillAlpha };
        if (!e.Active) { line.A = FaintAlpha; fill.A = 0f; }
        if (e.Kind == KindTrigger && e.Wide) fill.A = 0f;
        float width = OutlinePx * px;
        on.DrawSetTransformMatrix(e.Transform);
        if (e.LeftOut && DrawLeftOut(on, e, width)) return true;
        switch (e.Form)
        {
            case "rect":
            {
                var rect = new Rect2(-e.A * 0.5f, e.A);
                if (fill.A > 0f) on.DrawRect(rect, fill);
                on.DrawRect(rect, line, false, width);
                break;
            }
            case "circle":
                if (fill.A > 0f) on.DrawCircle(Vector2.Zero, e.Radius, fill);
                on.DrawArc(Vector2.Zero, e.Radius, 0f, Mathf.Tau, 32, line, width);
                break;
            case "segment":
                on.DrawLine(e.A, e.B, line, width * 1.5f);
                break;
            case "concave":
                if (e.Points.Length >= 2) on.DrawMultiline(e.Points, line, width);
                break;
            case "boundary":
            {
                // a half-plane: its edge, a hundred metres each way
                Vector2 normal = e.A, along = new(-normal.Y, normal.X);
                Vector2 foot = normal * e.B.X;
                on.DrawLine(foot - along * Units.Px(100f), foot + along * Units.Px(100f), line, width * 1.5f);
                break;
            }
            case "ray":
                on.DrawLine(Vector2.Zero, new Vector2(0f, e.Radius), line, width * 1.5f);
                break;
            default:    // capsule, convex, polygon, outline
                if (e.Fillable && fill.A > 0f) on.DrawColoredPolygon(e.Points, fill);
                if (e.Closed is { Length: >= 2 }) on.DrawPolyline(e.Closed, line, width);
                break;
        }
        return true;
    }

    /// <summary>A collider the overlap rule leaves out for the player: its outline dashed in <see cref="LeftOutColor"/>,
    /// no fill — there, and not the player's now. False for a form drawn as usual (a boundary, a ray).</summary>
    private static bool DrawLeftOut(CanvasItem on, Entry e, float width)
    {
        float dash = width * 4f;
        void Dashed(Vector2 a, Vector2 b) => on.DrawDashedLine(a, b, LeftOutColor, width * 1.5f, dash);
        switch (e.Form)
        {
            case "segment":
                Dashed(e.A, e.B);
                return true;
            case "rect":
            {
                Vector2 h = e.A * 0.5f;
                Vector2[] c = { new(-h.X, -h.Y), new(h.X, -h.Y), new(h.X, h.Y), new(-h.X, h.Y) };
                for (int i = 0; i < 4; i++) Dashed(c[i], c[(i + 1) % 4]);
                return true;
            }
            case "circle":
                for (int i = 0; i < 24; i += 2)
                    on.DrawArc(Vector2.Zero, e.Radius, Mathf.Tau * i / 24f, Mathf.Tau * (i + 1) / 24f, 4, LeftOutColor, width * 1.5f);
                return true;
            default:
                if (e.Closed is not { Length: >= 2 }) return false;
                for (int i = 1; i < e.Closed.Length; i++) Dashed(e.Closed[i - 1], e.Closed[i]);
                return true;
        }
    }

    /// <summary>The legend: the kinds on show, each with its colour and how many. Bottom right, clear of the
    /// HUD's cluster (bottom left), the mission's lines (top) and the DBG buttons (right, middle).</summary>
    private void DrawLegend()
    {
        if (_entries.Count == 0) return;      // a page with no colliders has nothing to explain
        Font font = ThemeDB.FallbackFont;
        const int Size = 11;
        const float Row = 14f, Pad = 6f, Swatch = 9f;
        var rows = new List<(KindDef Def, string Text)>();
        string title = $"DBG colliders  {_entries.Count}";
        float width = font.GetStringSize(title, HorizontalAlignment.Left, -1, Size).X;
        foreach (KindDef def in Kinds)
        {
            int count = CountOf(def.Id);
            if (count == 0) continue;
            string text = $"{def.Id}  {count}";
            rows.Add((def, text));
            width = Mathf.Max(width, Swatch + 5f + font.GetStringSize(text, HorizontalAlignment.Left, -1, Size).X);
        }
        if (LeftOutCount > 0)
        {
            // MapObjects.gdd §7a: a block drawn in front decides; the one it covers is left out for you now
            string text = $"left out for you  {LeftOutCount}";
            rows.Add((new KindDef("leftOut", "the overlap rule", LeftOutColor), text));
            width = Mathf.Max(width, Swatch + 5f + font.GetStringSize(text, HorizontalAlignment.Left, -1, Size).X);
        }
        if (CountOf(KindPlayer) + CountOf(KindFoe) > 0)
        {
            // the ground point rule (2026-12-14): the diamond under each body decides whether it is in a soft volume
            const string text = "ground point (filled: in a soft volume)";
            rows.Add((new KindDef("groundPoint", "the ground point rule", GroundPointColor), text));
            width = Mathf.Max(width, Swatch + 5f + font.GetStringSize(text, HorizontalAlignment.Left, -1, Size).X);
        }
        var size = new Vector2(width + Pad * 2f, Row * (rows.Count + 1) + Pad * 2f - 2f);
        Vector2 at = _legend.Size - size - new Vector2(10f, 10f);
        _legend.DrawRect(new Rect2(at, size), new Color(0.05f, 0.05f, 0.08f, 0.72f));
        _legend.DrawRect(new Rect2(at, size), new Color(1f, 1f, 1f, 0.25f), false, 1f);
        float y = at.Y + Pad + Size;
        _legend.DrawString(font, new Vector2(at.X + Pad, y), title, HorizontalAlignment.Left, -1, Size, new Color(1f, 1f, 1f, 0.9f));
        foreach ((KindDef def, string text) in rows)
        {
            y += Row;
            var swatch = new Rect2(at.X + Pad, y - Swatch, Swatch, Swatch);
            _legend.DrawRect(swatch, def.Color with { A = 0.55f });
            _legend.DrawRect(swatch, def.Color, false, 1f);
            _legend.DrawString(font, new Vector2(at.X + Pad + Swatch + 5f, y), text, HorizontalAlignment.Left, -1, Size, Colors.White);
        }
    }

    /// <summary>"137 colliders: 96 solid, 12 standable, …" — the list in a line, for a log.</summary>
    public string Summary()
    {
        var parts = new List<string>();
        foreach (KindDef def in Kinds)
            if (CountOf(def.Id) > 0) parts.Add($"{CountOf(def.Id)} {def.Id}");
        return $"{_entries.Count} colliders" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
    }
}
