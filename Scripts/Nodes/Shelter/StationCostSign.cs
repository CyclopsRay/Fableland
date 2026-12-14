using Godot;

namespace Fableland.Shelter;

/// <summary>
/// The sign that using a station will cost the day's stamina (NODES §5.0; the owner, 2026-12-14: "some
/// stars and dusts circling it"): a ring of dust turning slowly round the station, and stars riding it
/// faster, each brightening the dust in its wake. It is worn only while the station can be used and
/// would take stamina; a station that cannot pay, or has been used, wears none and is drawn pale
/// (<see cref="StationPale"/>).
///
/// Drawn in code, in the room's flat look. The ring is tilted toward the viewer, so its far half passes
/// BEHIND the station and its near half in front: the far half is drawn by a child that shows behind
/// its parent, the station (<see cref="BackHalf"/>). The stars tell the player something and are always
/// all there; the dust is decoration and thins with the particles setting
/// (<see cref="FeedbackSettings.Particles"/>). Off screen it costs nothing: an enabler stops this node's
/// processing, and nothing asks for a redraw but its own <c>_Process</c>.
/// </summary>
public partial class StationCostSign : Node2D
{
    /// <summary>The stars in the ring: the sign itself, at every particles setting.</summary>
    public const int Stars = 6;

    /// <summary>Dust motes round the ring at the full particles setting.</summary>
    public const int FullDust = 30;

    /// <summary>How many dust motes are drawn at a particles setting (0.25 – 1): decoration thins, and at
    /// the lowest setting there is still a mote for each star to trail.</summary>
    public static int DustFor(float particles) =>
        Mathf.Max(Stars, Mathf.RoundToInt(FullDust * Mathf.Clamp(particles, 0.25f, 1f)));

    /// <summary>One turn of the ring, in seconds.</summary>
    private const float TurnSeconds = 7f;

    private Vector2 _centre;
    private float _radiusX, _radiusY;
    private float _time;
    private BackHalf _back;
    private int _dust = FullDust;

    /// <summary>The ring's clock (seconds): it runs only while the sign is on screen.</summary>
    public float Clock => _time;

    /// <summary>The dust motes drawn now, after the particles setting.</summary>
    public int Dust => _dust;

    /// <summary>The ring's middle and half-widths, in the station's own space (read-only, for checks).</summary>
    public Rect2 Ring => new(_centre - new Vector2(_radiusX, _radiusY), new Vector2(_radiusX, _radiusY) * 2f);

    /// <summary>The sign for a station <paramref name="widthPx"/> wide whose picture stands
    /// <paramref name="heightPx"/> tall on the floor.</summary>
    public static StationCostSign Create(float widthPx, float heightPx)
    {
        float m = Units.PixelsPerMeter;
        var sign = new StationCostSign
        {
            Name = "CostSign",
            Visible = false,
            // Round the station's middle, wide enough to clear it and deep enough to read as a ring.
            _centre = new Vector2(0f, -Mathf.Max(heightPx * 0.62f, 1.2f * m)),
            _radiusX = widthPx * 0.5f + 0.3f * m,
            _radiusY = 0.85f * m,
        };
        sign._back = new BackHalf { Name = "Far", ShowBehindParent = true, Visible = false, Sign = sign };
        // Off screen, nothing runs: the enabler switches this node's processing with what the camera sees.
        var onScreen = new VisibleOnScreenEnabler2D
        {
            Name = "OnScreen",
            Rect = new Rect2(sign._centre - new Vector2(sign._radiusX + m, sign._radiusY + 2f * m), new Vector2(sign._radiusX + m, sign._radiusY + 2f * m) * 2f),
            EnableNodePath = new NodePath(".."),
        };
        sign.AddChild(onScreen);
        return sign;
    }

    /// <summary>The half of the ring that passes behind the station: a sibling drawn behind it.</summary>
    public Node2D Far => _back;

    public override void _EnterTree()
    {
        FeedbackSettings.Changed += ReadSettings;
        ReadSettings();
    }

    public override void _ExitTree() => FeedbackSettings.Changed -= ReadSettings;

    private void ReadSettings()
    {
        _dust = DustFor(FeedbackSettings.Particles);
        Redraw();
    }

    /// <summary>Wear the sign, or take it off. Off, it is hidden and asks for nothing.</summary>
    public void Wear(bool on)
    {
        if (Visible == on) return;
        Visible = on;
        if (_back != null) _back.Visible = on;
        Redraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _time += (float)delta;
        Redraw();
    }

    private void Redraw()
    {
        QueueRedraw();
        _back?.QueueRedraw();
    }

    public override void _Draw() => DrawHalf(this, far: false);

    /// <summary>The far half's canvas item: it only lends its place in the drawing order.</summary>
    public partial class BackHalf : Node2D
    {
        public StationCostSign Sign;
        public override void _Draw() => Sign?.DrawHalf(this, far: true);
    }

    private static readonly Color StarGold = new(1f, 0.88f, 0.42f);
    private static readonly Color StarCore = new(1f, 0.99f, 0.90f);
    private static readonly Color DustGold = new(1f, 0.93f, 0.66f);

    /// <summary>Where a point of the ring is at an angle, and how near the viewer (−1 far … 1 near).</summary>
    private Vector2 OnRing(float angle, out float near)
    {
        near = Mathf.Sin(angle);
        // Tilted a little, like a hoop held at an angle: the right side rides higher.
        var flat = new Vector2(Mathf.Cos(angle) * _radiusX, near * _radiusY);
        return _centre + flat.Rotated(-0.10f);
    }

    /// <summary>Where star <paramref name="i"/> rides the ring now (an angle). Unevenly spaced, so the
    /// ring reads as stars and not as a dial.</summary>
    private float StarAngle(int i) => Mathf.Tau * _time / TurnSeconds + Mathf.Tau * i / Stars + 0.30f * Mathf.Sin(i * 2.4f);

    private void DrawHalf(CanvasItem on, bool far)
    {
        float m = Units.PixelsPerMeter;
        // The dust: motes strung round the whole ring, turning at a third of the stars' pace, so the stars
        // pass through them. A mote just behind a star is in its wake: bigger and brighter.
        float drift = Mathf.Tau * _time / (TurnSeconds * 3f);
        for (int k = 0; k < _dust; k++)
        {
            float angle = drift + Mathf.Tau * k / _dust + 0.12f * Mathf.Sin(k * 12.9898f);
            Vector2 at = OnRing(angle, out float near);
            if ((near < 0f) != far) continue;
            float wake = 0f;
            for (int i = 0; i < Stars; i++)
            {
                float behind = Mathf.PosMod(StarAngle(i) - angle, Mathf.Tau);      // how far the star is ahead of it
                if (behind < 0.75f) wake = Mathf.Max(wake, 1f - behind / 0.75f);
            }
            float depth = 0.5f + 0.5f * near;
            float wobble = 1f + 0.07f * Mathf.Sin(k * 78.233f + _time * 0.9f);       // a little off the line
            Vector2 spot = _centre + (at - _centre) * wobble;
            float twinkle = 0.65f + 0.35f * Mathf.Sin(_time * 3.1f + k * 2.7f);
            float radius = Mathf.Lerp(0.035f, 0.085f, wake) * m * Mathf.Lerp(0.75f, 1f, depth);
            float alpha = Mathf.Lerp(0.38f * twinkle, 0.95f, wake) * Mathf.Lerp(0.6f, 1f, depth);
            on.DrawCircle(spot, radius, new Color(DustGold, alpha));
        }
        for (int i = 0; i < Stars; i++)
        {
            Vector2 at = OnRing(StarAngle(i), out float near);
            if ((near < 0f) != far) continue;
            float depth = 0.5f + 0.5f * near;                       // 0 far … 1 near
            float twinkle = 0.82f + 0.18f * Mathf.Sin(_time * 4.3f + i * 1.9f);
            float size = Mathf.Lerp(0.24f, 0.36f, depth) * m * twinkle;
            DrawStar(on, at, size, _time * 0.9f + i, Mathf.Lerp(0.72f, 1f, depth));
        }
    }

    // One star's outline and its heart, written over for each star drawn: nothing is allocated per frame.
    private static readonly Vector2[] StarPoints = new Vector2[8];
    private static readonly Vector2[] StarHeart = new Vector2[8];

    /// <summary>A four-pointed star: a gold body and a pale heart.</summary>
    private static void DrawStar(CanvasItem on, Vector2 at, float size, float spin, float alpha)
    {
        Vector2[] points = StarPoints, heart = StarHeart;
        // It rocks rather than spins: a star's points stay near upright.
        float rock = 0.22f * Mathf.Sin(spin);
        for (int k = 0; k < 8; k++)
        {
            float angle = rock + Mathf.Tau * k / 8f;
            float reach = k % 2 == 0 ? size : size * 0.30f;
            var dir = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
            points[k] = at + dir * reach;
            heart[k] = at + dir * reach * 0.5f;
        }
        on.DrawCircle(at, size * 1.15f, new Color(StarGold, 0.16f * alpha));
        on.DrawColoredPolygon(points, new Color(StarGold, alpha));
        on.DrawColoredPolygon(heart, new Color(StarCore, alpha));
    }
}
