namespace Fableland.MapCreation.Editor;

using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// MapObjects.gdd §10 — objects on the editor canvas: their art at their frames (after each
/// layer's tiles, in list order, dimmed off the current layer as tiles are), the overlays in the
/// role colours, the selection with its rotate handle, sockets while dragging, and the ghost of
/// the kind about to be placed. Where things are comes only from <see cref="ObjectPlacement"/>.
/// </summary>
public partial class GridView
{
    /// <summary>How a kind looks on the canvas: a picture region drawn into a rect of its own
    /// frame (px from the pivot), or nothing (a greybox or a marker is drawn from its shapes).</summary>
    private sealed class ObjectLook
    {
        public Texture2D Texture;
        public Rect2 Source;
        public Rect2 Local;
        public Image Alpha;
    }

    private readonly Dictionary<string, ObjectLook> _objectLooks = new();

    /// <summary>Screen pixels between the top of a selected object and its rotate handle.</summary>
    public const float RotateHandleGap = 34f;
    public const float RotateHandleRadius = 9f;

    /// <summary>Where the cursor is, in world pixels — from the last mouse event this view saw
    /// (not the OS cursor), so a scripted check drives the canvas exactly as a hand does.</summary>
    public Vector2 MouseWorld => ScreenToWorld(_lastMouse);

    private Vector2 _lastMouse;

    /// <summary>The rect the Objects tool is dragging for a box selection (world px), or null.</summary>
    public Rect2? ObjectBox;

    /// <summary>Sockets are drawn while the Objects tool drags a single object (§10 Attach).</summary>
    public bool ShowSockets;

    private Transform2D ViewTransform => new(0f, new Vector2(_zoom, _zoom), 0f, _pan);

    /// <summary>The fight time the canvas shows moving parts at (the motion preview, §10).</summary>
    private double T => State?.MotionTime ?? 0;

    private static Transform2D FrameTransform(ObjectFrame f) =>
        new(Mathf.DegToRad(f.RotDeg), new Vector2(f.Flip ? -1f : 1f, 1f), 0f, new Vector2(f.Origin.X, f.Origin.Y));

    private ObjectLook LookOf(ObjectKind kind)
    {
        if (kind == null) return null;
        if (_objectLooks.TryGetValue(kind.Id, out ObjectLook cached)) return cached;
        ObjectLook look = null;
        if (kind.IsAdapter)
        {
            TileDef def = kind.AdapterTile;
            SpriteTexture tex = TextureFor(def.SpriteSlot);
            if (tex?.Texture != null)
            {
                float cell = MapGrid.PixelsPerCell;
                var foot = new Rect2(-def.FootprintW * cell * 0.5f, -def.FootprintH * cell, def.FootprintW * cell, def.FootprintH * cell);
                Rect2 source = def.SpriteFillFootprint ? new Rect2(Vector2.Zero, tex.Texture.GetSize()) : tex.SourceRect;
                Rect2 local = foot;
                if (!def.SpriteFillFootprint)
                {
                    float scale = Mathf.Min(foot.Size.X / source.Size.X, foot.Size.Y / source.Size.Y);
                    Vector2 size = source.Size * scale;
                    local = new Rect2(new Vector2(-size.X * 0.5f, -size.Y), size);
                }
                look = new ObjectLook { Texture = tex.Texture, Source = source, Local = local };
            }
        }
        else if (kind.Art != null)
        {
            Texture2D texture = string.IsNullOrWhiteSpace(kind.Art.Sprite) ? null : ResourceLoader.Load<Texture2D>(kind.Art.Sprite);
            if (texture != null)
            {
                Vector2 size = texture.GetSize();
                float frameW = size.X / kind.Art.FrameCount;
                MapPoint pivot = kind.Art.PivotPoint;
                look = new ObjectLook
                {
                    Texture = texture,
                    Source = new Rect2(0f, 0f, frameW, size.Y),
                    Local = new Rect2(-pivot.X, -pivot.Y, frameW, size.Y),
                };
            }
        }
        _objectLooks[kind.Id] = look;
        return look;
    }

    /// <summary>Pans so <paramref name="world"/> sits in the middle of the canvas (zoom kept).</summary>
    public void CenterOn(Vector2 world)
    {
        _pan = Size * 0.5f - world * _zoom;
        ViewChanged?.Invoke();
        QueueRedraw();
    }

    /// <summary>Forget cached looks (after a kind's file changed).</summary>
    public void ForgetObjectLooks() => _objectLooks.Clear();

    private void DrawLayerObjects(int layerIndex, MapLayerData layer)
    {
        if (layer?.Objects == null || layer.Objects.Count == 0) return;
        bool isCurrent = layerIndex == (State?.CurrentLayerIndex ?? -1);
        float alpha = layer.Opacity * (isCurrent ? 1f : 0.35f);
        Color modulate = string.IsNullOrEmpty(layer.Tint) ? Colors.White : ColorFromHex(layer.Tint, Colors.White);
        modulate.A *= alpha;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        foreach (PlacedObject o in layer.Objects)
        {
            if (o == null) continue;
            if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind))
            {
                Vector2 at = WorldToScreen(new Vector2(o.X, o.Y));
                DrawRect(new Rect2(at - new Vector2(8f, 8f), new Vector2(16f, 16f)), MagentaFallback);
                continue;
            }
            DrawObject(o, kind, ObjectPlacement.FrameOf(o, index, T), modulate, isCurrent);
        }
    }

    private void DrawObject(PlacedObject o, ObjectKind kind, ObjectFrame frame, Color modulate, bool isCurrent)
    {
        if (kind.IsMarker)
        {
            if (isCurrent) DrawMarker(o, kind, frame, modulate.A);
            return;
        }
        ObjectLook look = LookOf(kind);
        if (look != null)
        {
            DrawSetTransformMatrix(ViewTransform * FrameTransform(frame));
            DrawTextureRectRegion(look.Texture, look.Local, look.Source, modulate);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
        else
        {
            foreach (SampledCollider local in ObjectPlacement.LocalColliders(o, kind))
                DrawCollider(frame.Apply(local), modulate.A, filled: true);
        }

        ObjectGeometry geometry = ObjectKindRegistry.GeometryOf(kind);
        if (geometry != null) DrawPartArt(geometry.Parts, frame, modulate, look == null, new CopyMotion(kind, o), "");
    }

    /// <summary>A copy's parts at the preview time, each moved as THIS copy runs it (its clock, its
    /// own part motions, §7).</summary>
    private void DrawPartArt(IReadOnlyList<PartGeometry> parts, ObjectFrame parent, Color modulate, bool drawColliders,
        CopyMotion copy, string prefix)
    {
        foreach (PartGeometry part in parts)
        {
            string path = prefix + part.Def.Name;
            MotionDef m = copy.Part(part.Def, path);
            ObjectFrame frame = ObjectPlacement.PartFrameAt(parent, part.Def, m, copy.At(m, T));
            if (part.Def.Art?.Sprite is string sprite && ResourceLoader.Load<Texture2D>(sprite) is Texture2D texture)
            {
                MapPoint pivot = part.Def.Art.PivotPoint;
                Vector2 size = texture.GetSize();
                float frameW = size.X / part.Def.Art.FrameCount;
                // A flicker stretches the art along the part's own y about its pivot (a look, §7).
                float stretch = copy.Stretch(m, T);
                DrawSetTransformMatrix(ViewTransform * FrameTransform(frame) * new Transform2D(0f, new Vector2(1f, stretch), 0f, Vector2.Zero));
                DrawTextureRectRegion(texture, new Rect2(-pivot.X, -pivot.Y, frameW, size.Y), new Rect2(0f, 0f, frameW, size.Y), modulate);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
            else if (drawColliders)
            {
                foreach (SampledCollider c in part.Colliders) DrawCollider(frame.Apply(c), modulate.A, filled: true);
            }
            DrawPartArt(part.Parts, frame, modulate, drawColliders, copy, path + "/");
        }
    }

    /// <summary>A collider in world pixels, in its role colour (§10 overlays).</summary>
    private void DrawCollider(SampledCollider world, float alpha, bool filled, float fillAlpha = 0.55f)
    {
        Color color = OverlayColor(world);
        color.A *= alpha;
        MapPoint[] outline = world.Outline();
        if (outline.Length < 2) return;
        var screen = new Vector2[outline.Length + (world.IsClosed ? 1 : 0)];
        for (int i = 0; i < outline.Length; i++) screen[i] = WorldToScreen(new Vector2(outline[i].X, outline[i].Y));
        if (world.IsClosed) screen[^1] = screen[0];
        if (filled && world.IsClosed && world.Role != ColliderRoles.Art && outline.Length >= 3)
        {
            var fill = color with { A = color.A * fillAlpha };
            var polygon = new Vector2[outline.Length];
            System.Array.Copy(screen, polygon, outline.Length);
            if (Geometry2D.TriangulatePolygon(polygon).Length > 0) DrawColoredPolygon(polygon, fill);
        }
        DrawPolyline(screen, color, world.IsClosed ? 2f : Mathf.Max(3f, 6f * _zoom), antialiased: true);
    }

    /// <summary>The overlay colours of §10: standable green, solid stone, soft leaf, water blue,
    /// hazard orange, screen violet, trigger gold.</summary>
    private static Color OverlayColor(SampledCollider c)
    {
        if (c.Role == ColliderRoles.OneWay) return new Color("5DBB63");
        if (c.Role == ColliderRoles.Solid)
        {
            foreach (string tag in ColliderTags.Standable) if (c.HasTag(tag)) return new Color("5DBB63");
            return new Color("8C8577");
        }
        return MapObjectArt.RoleColor(c);
    }

    private void DrawMarker(PlacedObject o, ObjectKind kind, ObjectFrame frame, float alpha)
    {
        MapPoint p = ObjectPlacement.MarkerPoint(o, kind, null);
        // A child marker's point comes through its parent; recompute through the layer index.
        if (o.Parent != null && State?.CurrentLayer != null)
            p = ObjectPlacement.MarkerPoint(o, kind, ObjectPlacement.Index(State.CurrentLayer), T);
        Vector2 point = WorldToScreen(new Vector2(p.X, p.Y));
        Vector2 feet = WorldToScreen(new Vector2(frame.Origin.X, frame.Origin.Y));
        Color color = kind.Marker switch
        {
            ObjectMarkers.Spawn => new Color("FFFFFF"),
            ObjectMarkers.Respawn => new Color("9AD0FF"),
            ObjectMarkers.Nest => new Color("FF7A6B"),
            ObjectMarkers.Perch => new Color("FFB347"),
            ObjectMarkers.Basin => new Color("FF7A1C"),
            _ => new Color("FFE15A"),
        };
        color.A *= alpha;
        float r = Mathf.Max(7f, 22f * _zoom);
        DrawLine(feet, point, color, 2f);
        DrawCircle(point, r, new Color(0f, 0f, 0f, 0.55f * alpha));
        DrawArc(point, r, 0f, Mathf.Tau, 24, color, 2f);
        string letter = kind.Marker switch { ObjectMarkers.Spawn => "S", ObjectMarkers.Respawn => "R", ObjectMarkers.Nest => "N", ObjectMarkers.Perch => "P", ObjectMarkers.Basin => "B", _ => "G" };
        Font font = ThemeDB.FallbackFont;
        int size = (int)Mathf.Max(10f, r * 1.2f);
        Vector2 ext = font.GetStringSize(letter, HorizontalAlignment.Left, -1, size);
        DrawString(font, point + new Vector2(-ext.X * 0.5f, ext.Y * 0.32f), letter, HorizontalAlignment.Left, -1, size, color);
    }

    /// <summary>Overlays (the "Show effect areas" toggle) for the current layer's objects:
    /// every collider in its role colour, every socket as a dot, every pivot as a cross.</summary>
    private void DrawObjectOverlays(MapLayerData layer)
    {
        if (layer?.Objects == null) return;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        foreach (PlacedObject o in layer.Objects)
        {
            if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
            foreach ((SampledCollider c, _) in ObjectPlacement.WorldColliders(o, kind, index, T))
                DrawCollider(c, 1f, filled: true, fillAlpha: 0.28f);
            ObjectFrame frame = ObjectPlacement.FrameOf(o, index, T);
            Vector2 pivot = WorldToScreen(new Vector2(frame.Origin.X, frame.Origin.Y));
            DrawLine(pivot - new Vector2(5f, 0f), pivot + new Vector2(5f, 0f), Colors.White, 1.5f);
            DrawLine(pivot - new Vector2(0f, 5f), pivot + new Vector2(0f, 5f), Colors.White, 1.5f);
        }
        DrawSockets(layer, null);
    }

    /// <summary>Every socket on the layer as a dot (white ring), except on <paramref name="skip"/>.</summary>
    private void DrawSockets(MapLayerData layer, HashSet<string> skip)
    {
        foreach ((PlacedObject owner, string socket, Vector2 world) in SocketsOf(layer))
        {
            if (skip != null && skip.Contains(owner.Id)) continue;
            Vector2 s = WorldToScreen(world);
            DrawCircle(s, 5f, new Color(0.1f, 0.1f, 0.12f, 0.9f));
            DrawArc(s, 5f, 0f, Mathf.Tau, 16, Colors.White, 1.5f);
        }
    }

    /// <summary>All sockets of the layer's objects in world px: (owner, `name` or `part/name`, point).</summary>
    public List<(PlacedObject Owner, string Socket, Vector2 World)> SocketsOf(MapLayerData layer)
    {
        var result = new List<(PlacedObject, string, Vector2)>();
        if (layer?.Objects == null) return result;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        foreach (PlacedObject o in layer.Objects)
        {
            if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || kind.IsMarker) continue;
            ObjectFrame frame = ObjectPlacement.FrameOf(o, index, T);
            if (kind.Sockets != null)
                foreach (SocketDef s in kind.Sockets)
                {
                    MapPoint p = frame.Apply(s.Point);
                    result.Add((o, s.Name, new Vector2(p.X, p.Y)));
                }
            AddPartSockets(kind.Parts, frame, "", o, result, T, new CopyMotion(kind, o));
        }
        return result;
    }

    private static void AddPartSockets(List<PartDef> parts, ObjectFrame parent, string prefix, PlacedObject owner,
        List<(PlacedObject, string, Vector2)> result, double t, CopyMotion copy)
    {
        if (parts == null) return;
        foreach (PartDef part in parts)
        {
            ObjectFrame frame = ObjectPlacement.PartFrame(parent, part, t, copy, prefix + part.Name);
            if (part.Sockets != null)
                foreach (SocketDef s in part.Sockets)
                {
                    MapPoint p = frame.Apply(s.Point);
                    result.Add((owner, prefix + part.Name + "/" + s.Name, new Vector2(p.X, p.Y)));
                }
            AddPartSockets(part.Parts, frame, prefix + part.Name + "/", owner, result, t, copy);
        }
    }

    /// <summary>The corners of an object's box (its art's rect, else its colliders' bounds) in
    /// screen px, in its frame — turned with it.</summary>
    public Vector2[] ObjectScreenBox(PlacedObject o, ObjectKind kind, ObjectFrame frame)
    {
        Rect2 local = LocalBox(o, kind);
        Transform2D t = ViewTransform * FrameTransform(frame);
        return new[]
        {
            t * local.Position, t * new Vector2(local.End.X, local.Position.Y),
            t * local.End, t * new Vector2(local.Position.X, local.End.Y),
        };
    }

    /// <summary>An object's box in its own frame (px from the pivot).</summary>
    public Rect2 LocalBox(PlacedObject o, ObjectKind kind)
    {
        ObjectLook look = LookOf(kind);
        if (look != null) return look.Local;
        if (kind.IsMarker) return new Rect2(-24f, -96f, 48f, 96f);
        bool any = false;
        Rect2 box = default;
        foreach (SampledCollider c in ObjectPlacement.LocalColliders(o, kind))
            foreach (MapPoint p in c.Outline())
            {
                var v = new Vector2(p.X, p.Y);
                box = any ? box.Expand(v) : new Rect2(v, Vector2.Zero);
                any = true;
            }
        return any ? box.Grow(2f) : new Rect2(-16f, -32f, 32f, 32f);
    }

    /// <summary>Where a selected object's rotate handle is, in screen px: above the middle of the
    /// top of its box, in the object's own "up".</summary>
    public Vector2 RotateHandleOf(PlacedObject o, ObjectKind kind, ObjectFrame frame)
    {
        Rect2 local = LocalBox(o, kind);
        Transform2D t = ViewTransform * FrameTransform(frame);
        Vector2 top = t * new Vector2(local.GetCenter().X, local.Position.Y);
        Vector2 up = (t * new Vector2(local.GetCenter().X, local.Position.Y - 10f) - top).Normalized();
        if (!up.IsFinite() || up == Vector2.Zero) up = Vector2.Up;
        return top + up * RotateHandleGap;
    }

    private void DrawObjectSelection(MapLayerData layer)
    {
        if (layer?.Objects == null || State == null) return;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        Color accent = State.AccentOf(State.CurrentLayerIndex);
        int selected = 0;
        foreach (PlacedObject o in layer.Objects)
        {
            if (o == null || !State.ObjectSelection.Contains(o.Id) || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
            selected++;
            ObjectFrame frame = ObjectPlacement.FrameOf(o, index);
            Vector2[] box = ObjectScreenBox(o, kind, frame);
            for (int i = 0; i < 4; i++) DrawDashedLine(box[i], box[(i + 1) % 4], accent, 2f, 6f);
            if (o.Parent != null && index.TryGetValue(o.Parent, out PlacedObject parent))
            {
                MapPoint pp = ObjectPlacement.FrameOf(parent, index).Origin;
                DrawDashedLine(WorldToScreen(new Vector2(frame.Origin.X, frame.Origin.Y)), WorldToScreen(new Vector2(pp.X, pp.Y)),
                    new Color(1f, 1f, 1f, 0.7f), 1.5f, 4f);
            }
            if (State.ObjectSelection.Count == 1)
            {
                Vector2 handle = RotateHandleOf(o, kind, frame);
                Vector2 top = (box[0] + box[1]) * 0.5f;
                DrawLine(top, handle, accent, 1.5f);
                DrawCircle(handle, RotateHandleRadius, new Color(0.08f, 0.08f, 0.1f, 0.85f));
                DrawArc(handle, RotateHandleRadius, 0f, Mathf.Tau, 20, accent, 2f);
            }
        }
        if (ShowSockets) DrawSockets(layer, State.ObjectSelection);
        if (ObjectBox is Rect2 b)
        {
            Rect2 r = new(WorldToScreen(b.Position), b.Size * _zoom);
            DrawRect(r, accent with { A = 0.12f });
            DrawRect(r, accent, filled: false, width: 1.5f);
        }
    }

    /// <summary>The ghost of the kind the palette has armed, at the snapped cursor (dropped to the
    /// surface below while Shift is held).</summary>
    // ---------------------------------------------------------------- dropping a library tile (§10a)

    /// <summary>The kind being dragged from the library over the canvas, drawn as the ghost.</summary>
    public string DragKind { get; private set; }

    /// <summary>The library's drag data: <c>{ "object_kind": id }</c>.</summary>
    public const string DragKey = "object_kind";

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        string kind = KindOf(data);
        if (kind == null) return false;
        DragKind = kind;
        _lastMouse = atPosition;
        QueueRedraw();
        return true;
    }

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        DragKind = null;
        DropKind(KindOf(data), atPosition);
    }

    /// <summary>Places a kind where a library tile was let go (the checks call it as a drop would).</summary>
    public PlacedObject DropKind(string kindId, Vector2 screenPos)
    {
        if (kindId == null || State == null) return null;
        _lastMouse = screenPos;
        State.ActiveTool = EditorState.EditorTool.Objects;
        PlacedObject placed = Tools.ObjectTool.PlaceKind(State, kindId, ScreenToWorld(screenPos));
        State.RaiseStateChanged();
        return placed;
    }

    private static string KindOf(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is var d && d.ContainsKey(DragKey) ? (string)d[DragKey] : null;

    public override void _Notification(int what)
    {
        if (what == NotificationDragEnd || what == NotificationMouseExit)
        {
            if (DragKind == null) return;
            DragKind = null;
            QueueRedraw();
        }
    }

    private void DrawObjectGhost(MapLayerData layer)
    {
        string ghostKind = DragKind ?? (State?.ActiveTool == EditorState.EditorTool.Objects ? State.ObjectBrushKind : null);
        if (string.IsNullOrEmpty(ghostKind) || !ObjectKindRegistry.TryGet(ghostKind, out ObjectKind kind)) return;
        if (DragKind == null && !_lastCursorCell.HasValue) return;
        MapPoint at = Tools.ObjectTool.PlacePoint(State, layer, MouseWorld);
        var ghost = new PlacedObject { Id = "~ghost", Kind = kind.Id, X = at.X, Y = at.Y };
        DrawObject(ghost, kind, ObjectPlacement.FrameOf(ghost, null), new Color(1f, 1f, 1f, 0.55f), isCurrent: true);
        Vector2 pivot = WorldToScreen(new Vector2(at.X, at.Y));
        DrawCircle(pivot, 3f, Colors.White);
    }

    /// <summary>Is the cursor (world px) over an opaque pixel of this object's art?</summary>
    public bool ArtOpaqueAt(PlacedObject o, ObjectKind kind, ObjectFrame frame, Vector2 world)
    {
        ObjectLook look = LookOf(kind);
        if (look == null) return false;
        Vector2 local = FrameTransform(frame).AffineInverse() * world;
        if (!look.Local.HasPoint(local)) return false;
        look.Alpha ??= look.Texture.GetImage();
        if (look.Alpha == null || look.Alpha.IsEmpty()) return true;
        Vector2 uv = (local - look.Local.Position) / look.Local.Size;
        int x = Mathf.Clamp((int)(look.Source.Position.X + uv.X * look.Source.Size.X), 0, look.Alpha.GetWidth() - 1);
        int y = Mathf.Clamp((int)(look.Source.Position.Y + uv.Y * look.Source.Size.Y), 0, look.Alpha.GetHeight() - 1);
        return look.Alpha.GetPixel(x, y).A > 0.25f;
    }
}
