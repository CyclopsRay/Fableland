namespace Fableland.MapCreation.Editor;

using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// MapObjects.gdd §10a — a kind drawn to fit a box: its art with its parts at rest (the windmill
/// with its sails), a greybox from its colliders, a marker as its lettered ring, a tile kind from
/// its sprite. With <see cref="ShowColliders"/> every collider is drawn over it in the overlay
/// colours of §10, with sockets and the pivot — the palette's large preview. A strip of coloured
/// dots along the bottom says what it does (<see cref="ObjectFacts"/>).
/// </summary>
public partial class ObjectKindPicture : Control
{
    private ObjectKind _kind;
    private bool _colliders;
    private bool _dots;

    /// <summary>The largest magnification (small things are not blown up past it).</summary>
    public float MaxScale = 1.5f;

    public ObjectKind Kind { get => _kind; set { _kind = value; QueueRedraw(); } }
    public bool ShowColliders { get => _colliders; set { _colliders = value; QueueRedraw(); } }
    public bool ShowFactDots { get => _dots; set { _dots = value; QueueRedraw(); } }

    /// <summary>The scale the kind was last drawn at (screen px per kind px) — the checks read it.</summary>
    public float DrawnScale { get; private set; }

    private static readonly Dictionary<string, Rect2> _usedRects = new();

    public ObjectKindPicture()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
    }

    public override void _Draw()
    {
        DrawnScale = 0f;
        if (_kind == null || Size.X < 4f || Size.Y < 4f) return;
        if (_kind.IsMarker) { DrawMarker(); DrawDots(); return; }

        var looks = new List<(Texture2D Tex, Rect2 Source, Rect2 Local, ObjectFrame Frame)>();
        var colliders = new List<SampledCollider>();
        var sockets = new List<Vector2>();
        Rect2? box = null;
        void Grow(Rect2 r) => box = box is Rect2 b ? b.Merge(r) : r;

        ObjectGeometry geometry = ObjectKindRegistry.GeometryOf(_kind);
        if (Root() is (Texture2D rootTex, Rect2 rootSource, Rect2 rootLocal))
        {
            looks.Add((rootTex, rootSource, rootLocal, ObjectFrame.Identity));
            Grow(rootLocal);
        }
        if (geometry != null)
        {
            foreach (SampledCollider c in geometry.Colliders) colliders.Add(c);
            AddParts(geometry.Parts, ObjectFrame.Identity, looks, colliders, Grow, new CopyMotion(_kind, null), "");
        }
        if (_kind.Sockets != null) foreach (SocketDef s in _kind.Sockets) sockets.Add(new Vector2(s.Point.X, s.Point.Y));
        if (looks.Count == 0 || _colliders)
            foreach (SampledCollider c in colliders)
                foreach (MapPoint p in c.Outline()) Grow(new Rect2(p.X, p.Y, 0f, 0f));
        if (box is not Rect2 bounds) { DrawDots(); return; }

        float pad = _colliders ? 10f : 3f;
        float dotsRoom = _dots ? 9f : 0f;
        Vector2 room = new(Size.X - 2f * pad, Size.Y - 2f * pad - dotsRoom);
        float scale = Mathf.Min(MaxScale, Mathf.Min(room.X / Mathf.Max(1f, bounds.Size.X), room.Y / Mathf.Max(1f, bounds.Size.Y)));
        DrawnScale = scale;
        Vector2 offset = new Vector2(pad + (room.X - bounds.Size.X * scale) * 0.5f, pad + room.Y - bounds.Size.Y * scale) - bounds.Position * scale;
        var view = new Transform2D(0f, new Vector2(scale, scale), 0f, offset);

        foreach ((Texture2D tex, Rect2 source, Rect2 local, ObjectFrame frame) in looks)
        {
            DrawSetTransformMatrix(view * FrameTransform(frame));
            DrawTextureRectRegion(tex, local, source);
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        if (looks.Count == 0 || _colliders)
            foreach (SampledCollider c in colliders) DrawCollider(c, view, filled: looks.Count == 0 || _colliders, outline: _colliders);
        if (_colliders)
        {
            foreach (Vector2 s in sockets) DrawCircle(view * s, 3f, new Color("FFD24A"));
            Vector2 pivot = view * Vector2.Zero;
            DrawLine(pivot - new Vector2(6f, 0f), pivot + new Vector2(6f, 0f), Colors.White, 1.5f);
            DrawLine(pivot - new Vector2(0f, 6f), pivot + new Vector2(0f, 6f), Colors.White, 1.5f);
            DrawScaleBar(scale);
        }
        DrawDots();
    }

    private static Transform2D FrameTransform(ObjectFrame f) =>
        new(Mathf.DegToRad(f.RotDeg), new Vector2(f.Flip ? -1f : 1f, 1f), 0f, new Vector2(f.Origin.X, f.Origin.Y));

    /// <summary>The kind's own picture in its frame: its art, or its tile's sprite on the footprint.</summary>
    private (Texture2D, Rect2, Rect2)? Root()
    {
        if (_kind.IsAdapter)
        {
            TileDef def = _kind.AdapterTile;
            if (string.IsNullOrWhiteSpace(def.SpriteSlot) || ResourceLoader.Load<Texture2D>(def.SpriteSlot) is not Texture2D tex) return null;
            float cell = MapGrid.PixelsPerCell;
            var foot = new Rect2(-def.FootprintW * cell * 0.5f, -def.FootprintH * cell, def.FootprintW * cell, def.FootprintH * cell);
            if (def.SpriteFillFootprint) return (tex, new Rect2(Vector2.Zero, tex.GetSize()), foot);
            Rect2 used = UsedRect(def.SpriteSlot, tex);
            float s = Mathf.Min(foot.Size.X / used.Size.X, foot.Size.Y / used.Size.Y);
            Vector2 size = used.Size * s;
            return (tex, used, new Rect2(new Vector2(-size.X * 0.5f, -size.Y), size));
        }
        return Art(_kind.Art);
    }

    private static (Texture2D, Rect2, Rect2)? Art(ObjectArt art)
    {
        if (art == null || string.IsNullOrWhiteSpace(art.Sprite) || ResourceLoader.Load<Texture2D>(art.Sprite) is not Texture2D tex) return null;
        Vector2 size = tex.GetSize();
        float frameW = size.X / art.FrameCount;
        MapPoint pivot = art.PivotPoint;
        return (tex, new Rect2(0f, 0f, frameW, size.Y), new Rect2(-pivot.X, -pivot.Y, frameW, size.Y));
    }

    private static Rect2 UsedRect(string path, Texture2D tex)
    {
        if (_usedRects.TryGetValue(path, out Rect2 r)) return r;
        Rect2I used = tex.GetImage()?.GetUsedRect() ?? new Rect2I(0, 0, tex.GetWidth(), tex.GetHeight());
        if (used.Size.X <= 0 || used.Size.Y <= 0) used = new Rect2I(0, 0, tex.GetWidth(), tex.GetHeight());
        return _usedRects[path] = used;
    }

    private static void AddParts(IReadOnlyList<PartGeometry> parts, ObjectFrame parent,
        List<(Texture2D, Rect2, Rect2, ObjectFrame)> looks, List<SampledCollider> colliders, System.Action<Rect2> grow,
        CopyMotion kind, string prefix)
    {
        foreach (PartGeometry part in parts)
        {
            ObjectFrame frame = ObjectPlacement.PartFrame(parent, part.Def, 0, kind, prefix + part.Def.Name);   // the kind as drawn, at 0
            if (Art(part.Def.Art) is (Texture2D tex, Rect2 source, Rect2 local))
            {
                looks.Add((tex, source, local, frame));
                Transform2D t = FrameTransform(frame);
                Rect2 world = new(t * local.Position, Vector2.Zero);
                world = world.Expand(t * new Vector2(local.End.X, local.Position.Y)).Expand(t * local.End).Expand(t * new Vector2(local.Position.X, local.End.Y));
                grow(world);
            }
            foreach (SampledCollider c in part.Colliders) colliders.Add(frame.Apply(c));
            AddParts(part.Parts, frame, looks, colliders, grow, kind, prefix + part.Def.Name + "/");
        }
    }

    private void DrawCollider(SampledCollider c, Transform2D view, bool filled, bool outline)
    {
        Color color = OverlayColor(c);
        MapPoint[] pts = c.Outline();
        if (pts.Length < 2) return;
        var screen = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) screen[i] = view * new Vector2(pts[i].X, pts[i].Y);
        if (filled && c.IsClosed && c.Role != ColliderRoles.Art && screen.Length >= 3 && Geometry2D.TriangulatePolygon(screen).Length > 0)
            DrawColoredPolygon(screen, color with { A = outline ? 0.35f : 0.6f });
        if (!outline && c.IsClosed) return;
        var line = new Vector2[screen.Length + (c.IsClosed ? 1 : 0)];
        System.Array.Copy(screen, line, screen.Length);
        if (c.IsClosed) line[^1] = screen[0];
        DrawPolyline(line, color, c.IsClosed ? 1.5f : 3f, antialiased: true);
    }

    /// <summary>§10's overlay colours (standable green, solid stone, soft leaf, water blue, …).</summary>
    public static Color OverlayColor(SampledCollider c)
    {
        if (c.Role == ColliderRoles.OneWay) return new Color("5DBB63");
        if (c.Role == ColliderRoles.Solid)
        {
            foreach (string tag in ColliderTags.Standable) if (c.HasTag(tag)) return new Color("5DBB63");
            return new Color("8C8577");
        }
        return MapObjectArt.RoleColor(c);
    }

    private void DrawMarker()
    {
        Vector2 c = new(Size.X * 0.5f, (Size.Y - (_dots ? 9f : 0f)) * 0.5f);
        float r = Mathf.Min(Size.X, Size.Y) * 0.3f;
        DrawCircle(c, r, new Color(0.12f, 0.1f, 0.08f, 0.85f));
        DrawArc(c, r, 0f, Mathf.Tau, 32, new Color("F2D16B"), 2f, true);
        Font font = GetThemeDefaultFont();
        int size = Mathf.Max(10, (int)(r * 1.1f));
        string letter = _kind.Marker.Substring(0, 1).ToUpperInvariant();
        Vector2 text = font.GetStringSize(letter, HorizontalAlignment.Left, -1, size);
        DrawString(font, c + new Vector2(-text.X * 0.5f, text.Y * 0.3f), letter, HorizontalAlignment.Left, -1, size, new Color("F2D16B"));
    }

    private void DrawDots()
    {
        if (!_dots || _kind == null) return;
        float x = 3f, y = Size.Y - 6f;
        foreach (ObjectFactFilter f in ObjectFacts.BadgesOf(ObjectFacts.Of(_kind)))
        {
            DrawCircle(new Vector2(x + 3f, y), 3.2f, new Color(f.Color));
            x += 8f;
        }
    }

    /// <summary>A one-metre bar in the corner of the large preview, so sizes can be read by eye.</summary>
    private void DrawScaleBar(float scale)
    {
        float m = MapGrid.PixelsPerCell * scale;
        if (m < 6f) return;
        Vector2 a = new(Size.X - 10f - m, 8f);
        DrawLine(a, a + new Vector2(m, 0f), Colors.White, 2f);
        DrawLine(a + new Vector2(0f, -3f), a + new Vector2(0f, 3f), Colors.White, 1.5f);
        DrawLine(a + new Vector2(m, -3f), a + new Vector2(m, 3f), Colors.White, 1.5f);
        DrawString(GetThemeDefaultFont(), a + new Vector2(m * 0.5f - 8f, 16f), "1 m", HorizontalAlignment.Left, -1, 11, Colors.White);
    }
}
