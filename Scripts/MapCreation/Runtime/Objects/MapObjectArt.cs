namespace Fableland.MapCreation.Runtime;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// MapObjects.gdd §3, §5 — an object's look, for everything that draws a map in play (the Playtest,
/// the arena, the map cards, the screenshot tool — all through <see cref="MapVisualBuilder"/>).
/// One host node per object at its world frame (<see cref="ObjectPlacement"/>): the sprite hangs
/// off it by its pivot, parts at their places, a flip is the host's mirror. A kind without a
/// picture (a greybox) is drawn from its colliders in the overlay colours of §10. An object with a
/// screen collider draws above the fighters (§6, the closeview rule per object).
/// </summary>
public static class MapObjectArt
{
    /// <summary>Group on the host of every object's art.</summary>
    public const string ObjectArtGroup = "map_object_art";

    /// <summary>Adds the art of a layer's objects to its parallax node, in list order (after the
    /// layer's tiles, so objects stand in front of the terrain they are placed on).</summary>
    public static void AddLayerObjects(MapLayerData layer, MapParallaxLayer node, string logTag, MapObjectMotion motion = null)
    {
        if (layer?.Objects == null || node == null) return;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        foreach (PlacedObject o in layer.Objects)
        {
            if (o == null) continue;
            if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind))
            {
                GD.PushWarning($"[{logTag}] skipped object '{o.Id}' of unknown kind '{o.Kind}'.");
                continue;
            }
            if (kind.IsMarker) continue;    // markers are gameplay points, with nothing to show in play
            Node2D host = Create(o, kind, ObjectPlacement.FrameOf(o, index), motion);
            if (host == null) continue;
            if (motion != null && ObjectPlacement.Moves(o, index))
            {
                PlacedObject placed = o;
                motion.Add(host, t => ObjectPlacement.FrameOf(placed, index, t), mirror: true);   // it rides
            }
            if (IsHazardKind(kind)) host.AddToGroup(MapVisualBuilder.HazardArtGroup);
            node.AddVisual(host);
        }
    }

    /// <summary>One object's art under a host at <paramref name="frame"/>.</summary>
    public static Node2D Create(PlacedObject o, ObjectKind kind, ObjectFrame frame, MapObjectMotion motion = null)
    {
        var host = new Node2D
        {
            Name = string.IsNullOrEmpty(o.Id) ? "Object" : o.Id,
            Position = ObjectCollision.ToVector(frame.Origin),
            RotationDegrees = frame.RotDeg,
            Scale = frame.Flip ? new Vector2(-1f, 1f) : Vector2.One,
        };
        host.AddToGroup(ObjectArtGroup);
        host.SetMeta(MapObjectPhysics.ObjectMeta, o.Id);

        if (kind.IsAdapter) AddAdapterArt(host, kind.AdapterTile);
        else if (kind.Art != null) AddSprite(host, kind.Art);
        else if (AddLiquid(host, o, kind)) { }      // a soft volume drawn as a liquid (prop `liquid`)
        else if (!IsHiddenHelper(o, kind) && !DrawsItself(kind)) AddGreybox(host, ObjectPlacement.LocalColliders(o, kind));

        ObjectGeometry geometry = ObjectKindRegistry.GeometryOf(kind);
        if (geometry != null)
            AddParts(host, geometry.Parts, drawColliders: kind.Art == null && !kind.IsAdapter, motion, o.Id, new CopyMotion(kind, o), "");

        if (HasScreen(o, kind)) host.ZIndex = MapVisualBuilder.CloseviewZIndex;
        return host;
    }

    private static void AddParts(Node2D parent, IReadOnlyList<PartGeometry> parts, bool drawColliders, MapObjectMotion motion,
        string objectId, CopyMotion copy, string prefix)
    {
        foreach (PartGeometry part in parts)
        {
            PartDef def = part.Def;
            string path = prefix + def.Name;
            // The part's motion as this copy runs it (its own for the part, its clock, §7): its pose at
            // the fight's start; a moving part is then posed by its motion driver.
            MotionDef m = copy.Part(def, path);
            ObjectFrame pose = ObjectPlacement.PartFrameAt(ObjectFrame.Identity, def, m, copy.At(m, 0));
            var node = new Node2D
            {
                Name = "Part_" + def.Name,
                Position = ObjectCollision.ToVector(pose.Origin),
                RotationDegrees = pose.RotDeg,
                Scale = new Vector2(1f, copy.Stretch(m, 0)),
            };
            node.SetMeta("map_part", def.Name);
            if (def.Art != null) AddSprite(node, def.Art);
            else if (drawColliders) AddGreybox(node, part.Colliders);
            parent.AddChild(node);
            if (motion != null && m != null)
            {
                // A part's pose in its parent's frame at fight time, on this copy's clock — except a
                // struck part (the bell), posed by the time since its object was struck.
                Func<double, ObjectFrame> posed = ObjectMotion.IsStruck(m)
                    ? t => ObjectPlacement.PartFrameAt(ObjectFrame.Identity, def, m, motion.SinceStrike(objectId, t))
                    : t => ObjectPlacement.PartFrameAt(ObjectFrame.Identity, def, m, copy.At(m, t));
                Func<double, float> stretch = m.Type == ObjectMotion.Flicker && m.Stretch != 0f ? t => copy.Stretch(m, t) : null;
                motion.Add(node, posed, mirror: false, stretch);
            }
            AddParts(node, part.Parts, drawColliders, motion, objectId, copy, path + "/");
        }
    }

    private static void AddSprite(Node2D host, ObjectArt art)
    {
        Texture2D texture = string.IsNullOrWhiteSpace(art.Sprite) ? null : ResourceLoader.Load<Texture2D>(art.Sprite);
        if (texture == null)
        {
            GD.PushWarning($"[MapObjectArt] sprite '{art.Sprite}' does not load; drawn as a box.");
            host.AddChild(new Polygon2D { Polygon = ColliderSampling_Box(), Color = Colors.Magenta });
            return;
        }
        MapPoint pivot = art.PivotPoint;
        var sprite = new Sprite2D
        {
            Texture = texture,
            Centered = false,
            Position = new Vector2(-pivot.X, -pivot.Y),
            Hframes = art.FrameCount,
        };
        host.AddChild(sprite);
        if (art.FrameCount > 1 && art.Fps > 0f) sprite.AddChild(new MapObjectFrames { Fps = art.Fps, FrameCount = art.FrameCount });
    }

    private static Vector2[] ColliderSampling_Box() =>
        new[] { new Vector2(-32f, -64f), new Vector2(32f, -64f), new Vector2(32f, 0f), new Vector2(-32f, 0f) };

    /// <summary>A tile-kind adapter (§12) looks exactly as its tile does in a format-3 map: the
    /// tile pipeline draws it in its footprint, and the footprint's base middle is the pivot.</summary>
    private static void AddAdapterArt(Node2D host, TileDef def)
    {
        var tile = new PlacedTile { DefId = def.Id, X = 0, Y = 0 };
        Node2D visual = MapVisualBuilder.CreateTileVisual(tile, def, null, def.FootprintW, def.FootprintH);
        if (visual == null) return;
        float cell = MapGrid.PixelsPerCell;
        visual.Position = new Vector2(-def.FootprintW * cell * 0.5f, -def.FootprintH * cell);
        host.AddChild(visual);
    }

    /// <summary>Prop <see cref="DrawProp"/> = <see cref="DrawNone"/> on a greybox instance: a helper under
    /// painted art (a seabed, the water of a painted sea, a bank's exact slope) collides as any greybox but
    /// is not drawn in play. The editor still draws it, so it can be found and moved.</summary>
    public const string DrawProp = "draw", DrawNone = "none";

    public static bool IsHiddenHelper(PlacedObject o, ObjectKind kind) =>
        kind != null && kind.Greybox && o?.Prop(DrawProp) == DrawNone;

    /// <summary>A kind whose behaviour lays a body that draws itself — a haunted vine, a haunted tree
    /// (<c>Fableland.Obstacles.ObstacleArt</c>). Its greybox shape is its body at full length: the
    /// editor draws that, so a copy can be seen and set; in play it would stand as a flat box behind
    /// the painted plant.</summary>
    public static bool DrawsItself(ObjectKind kind)
    {
        if (kind?.Behaviours == null) return false;
        foreach (BehaviourDef b in kind.Behaviours)
            if (b?.Type is "hauntedVine" or "hauntedTree") return true;
        return false;
    }

    /// <summary>Liquids.gdd §7a — a greybox soft volume whose copy names a liquid (prop <see cref="ObjectMarkers.PropLiquid"/>:
    /// Water, Swamp, …) is drawn as that liquid at rest, over each of its soft colliders' boxes: the shared surface,
    /// with waves, and a ring where a body crosses it. What the volume does is its collider's; this is its look.
    /// The prop wins over <see cref="DrawProp"/>: a helper hidden under painted water shows once it names a liquid.</summary>
    private static bool AddLiquid(Node2D host, PlacedObject o, ObjectKind kind)
    {
        string liquid = o?.Prop(ObjectMarkers.PropLiquid)?.Trim();
        if (string.IsNullOrEmpty(liquid) || kind == null || !kind.Greybox) return false;
        bool any = false;
        foreach (SampledCollider c in ObjectPlacement.LocalColliders(o, kind))
        {
            if (c.Role != ColliderRoles.Soft || !c.IsClosed) continue;
            Vector2[] outline = ObjectCollision.ToVectors(c.Outline());
            if (outline.Length < 3) continue;
            Vector2 lo = outline[0], hi = outline[0];
            foreach (Vector2 p in outline)
            {
                lo = new Vector2(Mathf.Min(lo.X, p.X), Mathf.Min(lo.Y, p.Y));
                hi = new Vector2(Mathf.Max(hi.X, p.X), Mathf.Max(hi.Y, p.Y));
            }
            var still = new Fableland.Presentation.Liquids.StillLiquid(liquid, new Rect2(lo, hi - lo));
            // the pool's picture ends at the ground it lies on, and the water before a ground face beside it is this
            // pool's too: one sheet (MapCreation.gdd §1.3, Liquids.gdd §8.4)
            GroundFace.Bed(still, new Rect2(lo, hi - lo), host.Position);
            GroundFace.Join(still, liquid, new Rect2(lo, hi - lo), host.Position);
            host.AddChild(still);
            any = true;
        }
        return any;
    }

    /// <summary>A kind with no picture, drawn from its colliders: flat shapes in the role colours.</summary>
    private static void AddGreybox(Node2D host, IReadOnlyList<SampledCollider> colliders)
    {
        foreach (SampledCollider c in colliders)
        {
            Color color = RoleColor(c);
            Vector2[] outline = ObjectCollision.ToVectors(c.Outline());
            if (c.IsClosed && c.Role != ColliderRoles.Art)
                host.AddChild(new Polygon2D { Polygon = outline, Color = color with { A = color.A * 0.55f } });
            var line = new Line2D
            {
                Points = outline,
                Closed = c.IsClosed,
                Width = c.IsClosed ? 3f : 8f,
                DefaultColor = color,
                JointMode = Line2D.LineJointMode.Round,
            };
            host.AddChild(line);
        }
    }

    /// <summary>MapObjects.gdd §10's overlay colours: standable green, solid stone, soft leaf,
    /// water blue, hazard orange, screen violet, trigger gold. THE table of collider colours: the
    /// greyboxes in play, the editor (through <see cref="OverlayColor(SampledCollider)"/>) and the DBG
    /// collision overlay (Docs/DEBUG_MODE.md §13) all read it, so they cannot disagree.</summary>
    public static Color RoleColor(SampledCollider c) => RoleColor(c.Role, c.HasTag);

    /// <summary>The same table for a collider known only by its role and its tags: a collider as it
    /// was built, which is a node and no longer a <see cref="SampledCollider"/> (the DBG overlay).
    /// <paramref name="hasTag"/> may be null (no tags).</summary>
    public static Color RoleColor(string role, Func<string, bool> hasTag)
    {
        if (role == ColliderRoles.Soft && hasTag != null && (hasTag("water") || hasTag("lift"))) return new Color("4FA3E0");
        return role switch
        {
            ColliderRoles.Solid => new Color("8C8577"),
            ColliderRoles.OneWay => new Color("5DBB63"),
            ColliderRoles.Soft => new Color("9CCB5A"),
            ColliderRoles.Hazard => new Color("F08A24"),
            ColliderRoles.Screen => new Color("9B6BD6"),
            ColliderRoles.Trigger => new Color("E8C33A"),
            _ => new Color("D8D2C4"),
        };
    }

    /// <summary>The colour a collider is outlined in over a map (§10's overlays): its role's, except
    /// that a solid tagged as a surface to stand on (<see cref="ColliderTags.Standable"/>) is standable
    /// green, as a one-way is. One answer for the editor's canvas, its palette pictures, the collider
    /// studio and the DBG collision overlay in play.</summary>
    public static Color OverlayColor(SampledCollider c) => OverlayColor(c.Role, c.HasTag);

    /// <summary><see cref="OverlayColor(SampledCollider)"/> for a collider known by its role and tags.</summary>
    public static Color OverlayColor(string role, Func<string, bool> hasTag)
    {
        if (role == ColliderRoles.Solid && hasTag != null)
            foreach (string tag in ColliderTags.Standable)
                if (hasTag(tag)) return RoleColor(ColliderRoles.OneWay, null);
        return RoleColor(role, hasTag);
    }

    /// <summary>The colour of a marker in the editor (§10): where the fighters come in is white, where
    /// they come back pale blue, a nest red, a perch amber, a basin orange, a goal yellow. The DBG
    /// collision overlay takes a fighter's colour from the spawn's and a foe's from the nest's.</summary>
    public static Color MarkerColor(string marker) => marker switch
    {
        ObjectMarkers.Spawn => new Color("FFFFFF"),
        ObjectMarkers.Respawn => new Color("9AD0FF"),
        ObjectMarkers.Nest => new Color("FF7A6B"),
        ObjectMarkers.Perch => new Color("FFB347"),
        ObjectMarkers.Basin => new Color("FF7A1C"),
        _ => new Color("FFE15A"),
    };

    /// <summary>MapObjects.gdd §7a — true if an object's own picture is drawn in play, as <see cref="Create"/> draws it:
    /// its sprite, its tile's art, its liquid or its greybox. False for a hidden helper and for a kind that draws itself:
    /// nothing of theirs is seen, so their colliders take no part in the overlap rule.</summary>
    public static bool DrawsRoot(PlacedObject o, ObjectKind kind)
    {
        if (kind == null) return false;
        if (kind.IsAdapter || kind.Art != null) return true;
        if (kind.Greybox && !string.IsNullOrEmpty(o?.Prop(ObjectMarkers.PropLiquid)?.Trim())) return true;
        return !IsHiddenHelper(o, kind) && !DrawsItself(kind);
    }

    /// <summary>True if the object draws above the fighters (§6: a screen collider on it or on a part).</summary>
    public static bool HasScreen(PlacedObject o, ObjectKind kind)
    {
        foreach (SampledCollider c in ObjectPlacement.LocalColliders(o, kind))
            if (c.Role == ColliderRoles.Screen) return true;
        ObjectGeometry geometry = ObjectKindRegistry.GeometryOf(kind);
        return geometry != null && PartsHave(geometry.Parts, ColliderRoles.Screen);
    }

    private static bool PartsHave(IReadOnlyList<PartGeometry> parts, string role)
    {
        foreach (PartGeometry p in parts)
        {
            foreach (SampledCollider c in p.Colliders) if (c.Role == role) return true;
            if (PartsHave(p.Parts, role)) return true;
        }
        return false;
    }

    private static bool IsHazardKind(ObjectKind kind)
    {
        foreach (ColliderDef c in kind.Colliders) if (c?.Role == ColliderRoles.Hazard) return true;
        return false;
    }
}

/// <summary>Plays a kind's looping frames (§3 `frames`/`fps`) on its parent sprite.</summary>
public partial class MapObjectFrames : Node
{
    public float Fps { get; set; } = 8f;
    public int FrameCount { get; set; } = 1;
    private double _time;

    public override void _Process(double delta)
    {
        if (GetParent() is not Sprite2D sprite || FrameCount < 2) return;
        _time += delta;
        sprite.Frame = (int)(_time * Fps) % FrameCount;
    }
}
