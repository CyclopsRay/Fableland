using System.Collections.Generic;
using Fableland.Data;
using Fableland.Missions;
using Godot;

namespace Fableland.UI;

/// <summary>
/// The pointers at the screen's edge (Docs/HUD.gdd §7; the owner, 2026-12-13: "if the goal (wonder page, or
/// other goals) is out of the screen, show a pointer to it at the edge. The BOSS also needs a pointer").
/// Every frame the HUD is handed where the fight's goal marks are on the screen; each one that is off it
/// gets a chip at the edge, on the line from the middle of the screen to the mark, with an arrowhead toward
/// it. A mark on the screen gets none: the thing itself is in view. A chip never sits on a part of the HUD
/// (the mission panel and the boss bar, the status cluster, the hearts and rules): it slides inward off it.
///
/// A goal's chip is small and in its kind's colour (a core's gold, the core to defend in blue, an objective
/// in orange, a wave's last foe in red). The boss's is larger, ringed in the boss mark's red, and wears the
/// boss's face as the boss bar does — turned left, under the darker palette (<see cref="BossLook"/>).
///
/// NOTE(art): placeholder, drawn in code. When the HUD's pictures are drawn for a realm (HUD.gdd §5), the
/// chips become skin pictures like the rest.
/// </summary>
public partial class GoalPointers : Control
{
    /// <summary>A goal mark as the HUD takes it: where it is on the screen, what it is, and — for a boss in
    /// a hero's body — whose faces it wears.</summary>
    public readonly record struct Target(Vector2 Screen, GoalMarkKind Kind, string FaceId = null);

    /// <summary>A pointer as drawn: where its chip is, which way its arrow points, and what it points at.</summary>
    public readonly record struct Pointer(Vector2 At, Vector2 Toward, GoalMarkKind Kind, string FaceId, float Radius);

    /// <summary>A mark this far past the screen's edge still counts as in view: the thing has a size.</summary>
    public const float InViewSlack = 14f;
    /// <summary>How far in from the edge a chip's centre sits.</summary>
    public const float GoalInset = 34f, BossInset = 46f;
    public const float GoalRadius = 15f, BossRadius = 23f;
    private const float Gap = 5f;

    private readonly List<Pointer> _pointers = new();
    private readonly List<Target> _targets = new();
    private readonly List<Rect2> _keepOut = new();
    private float _time;
    // Drawn every frame while a pointer shows: the shapes' corners are kept, not made anew each time.
    private readonly Vector2[] _three = new Vector2[3], _five = new Vector2[5], _eight = new Vector2[8];
    private string _faceOf = "\0";          // whose face _face is; a sentinel until the first asked for
    private Texture2D _face;

    /// <summary>The pointers on show (read-only, for checks).</summary>
    public IReadOnlyList<Pointer> Shown => _pointers;
    /// <summary>Every mark handed in this frame, in view or not (read-only, for checks).</summary>
    public IReadOnlyList<Target> Targets => _targets;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Mugshots.Smooth(this);
    }

    public override void _Process(double delta)
    {
        if (_pointers.Count == 0) return;
        _time += (float)delta;
        QueueRedraw();
    }

    /// <summary>The marks of this frame, as places on the screen, and the parts of the HUD no chip may
    /// cover. Passing none clears the pointers.</summary>
    public void Show(IReadOnlyList<Target> targets, IReadOnlyList<Rect2> keepOut)
    {
        bool had = _pointers.Count > 0;
        _pointers.Clear();
        _targets.Clear();
        _keepOut.Clear();
        if (keepOut != null) _keepOut.AddRange(keepOut);
        if (targets != null)
        {
            _targets.AddRange(targets);
            Rect2 screen = new(Vector2.Zero, Size);
            foreach (Target target in targets)
                if (Place(screen, target) is Pointer pointer) _pointers.Add(pointer);
            Spread(screen);
        }
        if (had || _pointers.Count > 0) QueueRedraw();
    }

    /// <summary>The pointer for one mark, or null when the mark is in view (or the screen has no room).
    /// Pure: the layout check runs it without a tree.</summary>
    public Pointer? Place(Rect2 screen, Target target)
    {
        if (screen.Size.X < 200f || screen.Size.Y < 200f) return null;
        if (screen.Grow(InViewSlack).HasPoint(target.Screen)) return null;
        bool boss = target.Kind == GoalMarkKind.Boss;
        float radius = boss ? BossRadius : GoalRadius;
        Rect2 inner = screen.Grow(-(boss ? BossInset : GoalInset));
        Vector2 middle = screen.GetCenter();
        Vector2 way = target.Screen - middle;
        if (way.LengthSquared() < 1e-4f) return null;
        // Out along the line from the middle to the mark, as far as the inner frame.
        float reach = float.MaxValue;
        if (way.X > 0f) reach = Mathf.Min(reach, (inner.End.X - middle.X) / way.X);
        else if (way.X < 0f) reach = Mathf.Min(reach, (inner.Position.X - middle.X) / way.X);
        if (way.Y > 0f) reach = Mathf.Min(reach, (inner.End.Y - middle.Y) / way.Y);
        else if (way.Y < 0f) reach = Mathf.Min(reach, (inner.Position.Y - middle.Y) / way.Y);
        Vector2 at = middle + way * reach;

        // Off the HUD: a chip on a panel slides inward, away from the edge it sits on.
        for (int pass = 0; pass < 3; pass++)
        {
            bool moved = false;
            foreach (Rect2 panel in _keepOut)
            {
                if (!panel.Grow(radius + Gap).HasPoint(at)) continue;
                float left = at.X - inner.Position.X, right = inner.End.X - at.X;
                float top = at.Y - inner.Position.Y, bottom = inner.End.Y - at.Y;
                float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(top, bottom));
                if (nearest == top) at.Y = panel.End.Y + radius + Gap;
                else if (nearest == bottom) at.Y = panel.Position.Y - radius - Gap;
                else if (nearest == left) at.X = panel.End.X + radius + Gap;
                else at.X = panel.Position.X - radius - Gap;
                moved = true;
            }
            if (!moved) break;
        }
        Vector2 toward = (target.Screen - at).Normalized();
        return new Pointer(at, toward, target.Kind, target.FaceId, radius);
    }

    /// <summary>Two chips on one spot (two marks the same way): the later one steps along the edge.</summary>
    private void Spread(Rect2 screen)
    {
        for (int i = 1; i < _pointers.Count; i++)
        {
            for (int j = 0; j < i; j++)
            {
                Pointer a = _pointers[j], b = _pointers[i];
                float room = a.Radius + b.Radius + Gap;
                if (a.At.DistanceTo(b.At) >= room) continue;
                // Along the edge b sits on: across its arrow.
                Vector2 along = new(-b.Toward.Y, b.Toward.X);
                Vector2 moved = a.At + along * room;
                moved.X = Mathf.Clamp(moved.X, b.Radius + 4f, screen.Size.X - b.Radius - 4f);
                moved.Y = Mathf.Clamp(moved.Y, b.Radius + 4f, screen.Size.Y - b.Radius - 4f);
                _pointers[i] = b with { At = moved };
            }
        }
    }

    public static Color ColourOf(GoalMarkKind kind) => kind switch
    {
        GoalMarkKind.Core => new Color(0.99f, 0.80f, 0.28f),
        GoalMarkKind.Protect => new Color(0.42f, 0.76f, 1.00f),
        GoalMarkKind.Target => new Color(1.00f, 0.52f, 0.22f),
        GoalMarkKind.Foe => new Color(0.94f, 0.30f, 0.30f),
        _ => new Color("#D8323A"),
    };

    public override void _Draw()
    {
        float beat = 1f + 0.06f * Mathf.Sin(_time * 4.2f);
        foreach (Pointer pointer in _pointers)
        {
            bool boss = pointer.Kind == GoalMarkKind.Boss;
            float r = pointer.Radius * beat;
            Color colour = ColourOf(pointer.Kind);
            var dark = new Color(0.07f, 0.06f, 0.09f, 0.92f);
            // The arrowhead, past the chip, toward the mark.
            Vector2 tip = pointer.At + pointer.Toward * (r + (boss ? 15f : 12f));
            Vector2 across = new Vector2(-pointer.Toward.Y, pointer.Toward.X) * (boss ? 10f : 8f);
            Vector2 root = pointer.At + pointer.Toward * (r - 1f);
            Triangle(tip + pointer.Toward * 2.5f, root + across * 1.25f, root - across * 1.25f, dark);
            Triangle(tip, root + across, root - across, colour);
            // The chip: a dark disc ringed in its colour.
            DrawCircle(pointer.At, r + 2.5f, dark);
            DrawArc(pointer.At, r, 0f, Mathf.Tau, 40, colour, boss ? 3.4f : 2.8f, true);
            if (boss)
            {
                DrawArc(pointer.At, r + 2.4f, 0f, Mathf.Tau, 40, new Color("#FFF1A8"), 1.2f, true);
                DrawBossFace(pointer, r);
            }
            else DrawGlyph(pointer.Kind, pointer.At, r * 0.52f, colour);
        }
    }

    private void Triangle(Vector2 a, Vector2 b, Vector2 c, Color colour)
    {
        _three[0] = a; _three[1] = b; _three[2] = c;
        DrawColoredPolygon(_three, colour);
    }

    /// <summary>The face a boss's chip wears, looked up when the boss changes and not every frame.</summary>
    private Texture2D FaceOf(string id)
    {
        if (id == _faceOf) return _face;
        _faceOf = id;
        _face = string.IsNullOrEmpty(id) ? null : Mugshots.Load(Mugshots.IdentityPath(id));
        return _face;
    }

    /// <summary>The boss's face inside its chip, as on the boss bar: turned left, under the darker palette.
    /// A boss with no face of its own shows the boss mark's triangle.</summary>
    private void DrawBossFace(Pointer pointer, float r)
    {
        Texture2D face = FaceOf(pointer.FaceId);
        if (face == null)
        {
            float s = r * 0.5f;
            Triangle(pointer.At + new Vector2(-s, -s * 0.8f), pointer.At + new Vector2(s, -s * 0.8f), pointer.At + new Vector2(0f, s),
                ColourOf(GoalMarkKind.Boss));
            return;
        }
        DrawTextureRect(face, FaceRect(pointer.At, r), false, BossLook.Shade);
    }

    /// <summary>Where a boss's face is drawn in its chip: a square inside the ring, about the chip's middle.
    /// A boss looks left, so the picture is mirrored: the rect keeps its top-left corner and takes a
    /// negative width — Godot flips the picture and leaves it where it is. (Moving the corner to the right
    /// edge as well, as a mirrored quad would have it, draws the face beside the chip.)</summary>
    public static Rect2 FaceRect(Vector2 at, float r)
    {
        float half = r * 0.80f;
        var size = new Vector2(half * 2f, half * 2f);
        if (BossLook.FaceLooksLeft) size.X = -size.X;
        return new Rect2(at - Vector2.One * half, size);
    }

    private void DrawGlyph(GoalMarkKind kind, Vector2 at, float s, Color colour)
    {
        switch (kind)
        {
            case GoalMarkKind.Core:      // a four-pointed star: a wonder core
                _eight[0] = at + new Vector2(0f, -s * 1.25f); _eight[1] = at + new Vector2(s * 0.36f, -s * 0.36f);
                _eight[2] = at + new Vector2(s * 1.25f, 0f); _eight[3] = at + new Vector2(s * 0.36f, s * 0.36f);
                _eight[4] = at + new Vector2(0f, s * 1.25f); _eight[5] = at + new Vector2(-s * 0.36f, s * 0.36f);
                _eight[6] = at + new Vector2(-s * 1.25f, 0f); _eight[7] = at + new Vector2(-s * 0.36f, -s * 0.36f);
                DrawColoredPolygon(_eight, colour);
                break;
            case GoalMarkKind.Protect:   // a shield
                _five[0] = at + new Vector2(-s, -s); _five[1] = at + new Vector2(s, -s); _five[2] = at + new Vector2(s, s * 0.15f);
                _five[3] = at + new Vector2(0f, s * 1.2f); _five[4] = at + new Vector2(-s, s * 0.15f);
                DrawColoredPolygon(_five, colour);
                break;
            case GoalMarkKind.Target:    // cross-hairs
                DrawArc(at, s * 0.85f, 0f, Mathf.Tau, 24, colour, 2.2f, true);
                DrawLine(at + new Vector2(-s * 1.3f, 0f), at + new Vector2(s * 1.3f, 0f), colour, 2.2f, true);
                DrawLine(at + new Vector2(0f, -s * 1.3f), at + new Vector2(0f, s * 1.3f), colour, 2.2f, true);
                break;
            default:                     // a foe: a filled dot with two eyes
                DrawCircle(at, s, colour);
                DrawCircle(at + new Vector2(-s * 0.38f, -s * 0.1f), s * 0.2f, new Color(0.07f, 0.06f, 0.09f));
                DrawCircle(at + new Vector2(s * 0.38f, -s * 0.1f), s * 0.2f, new Color(0.07f, 0.06f, 0.09f));
                break;
        }
    }
}
