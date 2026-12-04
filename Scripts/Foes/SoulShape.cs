using Godot;

/// <summary>
/// The soul as a plain shape drawn by code, until its picture exists (KingdomOfHorror.gdd §4, Look):
/// a pale cyan round ghost with two dark eyes, a wavering tail and a bold dark outline, the house
/// style's. It swells and reddens before a burst (<see cref="Swell"/>, 0 → 1).
///
/// Presentation only. Every size comes from <see cref="Radius"/>, the soul's hit circle, so the
/// picture never drifts from the hitbox (T60 §1). It hangs under the soul's <c>Sprite2D</c>, so
/// the foe's tints (the red telegraph, frost, burning, evolution) reach it through the parent's
/// modulate, and its hit flash through <c>UseParentMaterial</c>, as they reach any foe's sprite.
/// Its time only moves when the owner calls <see cref="Advance"/>: a stunned or hit-stopped soul
/// holds its frame, as every body does.
/// </summary>
public partial class SoulShape : Node2D
{
    /// <summary>The hit circle, px. Nothing is drawn until the owner sets it.</summary>
    public float Radius;
    /// <summary>+1 looks right, −1 left; the tail trails behind.</summary>
    public float Facing = 1f;
    /// <summary>0 at rest, 1 at the moment of the blast.</summary>
    public float Swell;

    private float _time;

    private static readonly Color Pale = new("d4f8ff");
    private static readonly Color Cyan = new("8ee4f4");
    private static readonly Color Ink = new("161c28");
    private static readonly Color Hot = new("ff4d4d");

    public override void _Ready() => UseParentMaterial = true;

    /// <summary>Move its own clock (the bob and the tail's waver) and redraw.</summary>
    public void Advance(float dt)
    {
        _time += dt;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Radius <= 0f) return;
        float swell = Mathf.Clamp(Swell, 0f, 1f);
        float r = Radius * (1f + 0.6f * swell);                                  // a burst coming: up to 1.6×
        Vector2 c = new(0f, Mathf.Sin(_time * 2.6f) * Radius * 0.08f * (1f - swell));   // it floats; a swelling one holds
        float outline = Units.ViewPx(3f);
        float f = Facing < 0f ? -1f : 1f;
        Color body = Pale.Lerp(Hot, swell);
        Color tailColour = Cyan.Lerp(Hot.Darkened(0.25f), swell);

        DrawCircle(c, r * 1.4f, new Color(tailColour, 0.22f));                  // the glow
        Vector2[] tail = Tail(c, r, f);
        DrawCircle(c, r + outline, Ink);                                         // the outline: head…
        var stroke = new Vector2[tail.Length + 1];
        tail.CopyTo(stroke, 0);
        stroke[^1] = tail[0];
        DrawPolyline(stroke, Ink, outline * 2f, antialiased: true);              // …and tail
        DrawColoredPolygon(tail, tailColour);
        DrawCircle(c, r, body);

        // Two dark eyes, looking the way it faces, each with a glint.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 eye = c + new Vector2(f * r * 0.16f + side * r * 0.3f, -r * 0.12f);
            DrawSetTransform(eye, 0f, new Vector2(0.72f, 1f));
            DrawCircle(Vector2.Zero, r * 0.17f, Ink);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            DrawCircle(eye + new Vector2(-r * 0.04f, -r * 0.07f), r * 0.045f, body);
        }
    }

    /// <summary>The tail: from inside the head, back and down, tapering, its tip wavering.</summary>
    private Vector2[] Tail(Vector2 c, float r, float f)
    {
        Vector2 along = new Vector2(-0.85f * f, 0.55f).Normalized();
        Vector2 across = new(-along.Y, along.X);
        int steps = 8;
        var points = new Vector2[2 * (steps + 1)];
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector2 spine = c + along * (0.25f * r + 1.55f * r * t)
                          + across * (Mathf.Sin(_time * 5f - t * 3f) * 0.22f * r * t);
            float half = 0.62f * r * Mathf.Pow(1f - t, 1.2f) + 0.05f * r;
            points[i] = spine + across * half;
            points[points.Length - 1 - i] = spine - across * half;
        }
        return points;
    }
}
