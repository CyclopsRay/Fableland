using Godot;

/// <summary>
/// Pixolotl's passive on show (Pixolotl.gdd, Tiempo de Papel Picado): the last seconds of her
/// path strung overhead as a garland, with a cut-paper flag hung every 0.3 s of her own time.
/// It is her tape made visible — the route her Shift will carry her back along, flag by flag,
/// and where the string ends is as far as she can go. It reads the path from the field's tape
/// (<see cref="RewindTimeline"/>) and owns nothing of the fight: no collision, no state.
///
/// One node, one draw: a polyline and at most a dozen textured flags, into arrays kept for its
/// whole life (T40 §2). The flag is drawn once in code — there is no art for it yet.
/// NOTE(art): a painted papel picado sheet would replace <see cref="BuildFlag"/>.
/// </summary>
public partial class PapelPicadoTrail : Node2D
{
    private const int Stride = 3;                 // a point of string every 3 ticks (0.05 s)
    private const int MaxPoints = 64;             // the 3 s tape at that stride, and a few over
    private const int MaxFlags = 16;
    private const int FlagW = 40, FlagH = 48;     // the flag's texture
    private const float FlagScale = 1.4f;         // drawn 0.9 m × 1.05 m: a third of a fighter's height on screen
    private const float HangSeconds = 0.12f;      // a new flag unfolds
    private const float TailSeconds = 0.35f;      // the oldest end thins out

    private static readonly Color StringColour = new("ffe2a8");
    private static readonly Color[] Paper =
    {
        new("f6a21e"),    // marigold
        new("ff6fb5"),    // her pink
        new("f0781e"),    // deep marigold
        new("3ddbe8"),    // her cyan
    };

    private struct Flag
    {
        public Vector2 Pos;
        public float Playhead;
        public int Paper;
        public bool Hung;
    }

    private static ImageTexture _flagTexture;

    private Pixolotl _owner;
    private readonly Vector2[] _path = new Vector2[MaxPoints];
    private readonly Color[] _tint = new Color[MaxPoints];
    private readonly Flag[] _flags = new Flag[MaxFlags];
    private int _next;
    private int _points;
    private float _sway;

    /// <summary>Flags on the garland now (checks read it).</summary>
    public int FlagCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < MaxFlags; i++) if (_flags[i].Hung) count++;
            return count;
        }
    }

    public void Bind(Pixolotl owner) => _owner = owner;

    public override void _Ready()
    {
        TopLevel = true;                          // drawn in world space, whatever holds it
        GlobalPosition = Vector2.Zero;
        _flagTexture ??= BuildFlag();
    }

    /// <summary>Hang a flag where she is, at this point of the tape.</summary>
    public void Hang(Vector2 at, float playhead)
    {
        _flags[_next] = new Flag { Pos = at, Playhead = playhead, Paper = _next % Paper.Length, Hung = true };
        _next = (_next + 1) % MaxFlags;
    }

    public override void _Process(double delta)
    {
        if (_owner == null || !IsInstanceValid(_owner)) { QueueFree(); return; }
        _sway += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        RewindTimeline tape = RewindTimeline.Current;
        if (tape == null || _owner == null || !IsInstanceValid(_owner) || !_owner.IsInsideTree()) return;

        float tapeTicks = tape.TapeSeconds * RewindTimeline.TicksPerSecond;
        float now = tape.SerialOf(_owner);
        Vector2 lift = new(0f, -Units.Px(1.15f));    // strung overhead, as papel picado is

        // ── the string ──
        _points = tape.CopyPath(_owner, _path, Stride);
        if (_points >= 2)
        {
            float behind = (_points - 1) * Stride;
            for (int i = 0; i < MaxPoints; i++)
            {
                int k = Mathf.Min(i, _points - 1);
                if (i < _points) _path[i] += lift;
                else _path[i] = _path[_points - 1];
                float age = k * Stride;
                float alpha = Mathf.Lerp(0.85f, 0.35f, age / tapeTicks)
                    * Mathf.Clamp((behind - age) / (TailSeconds * RewindTimeline.TicksPerSecond), 0f, 1f)
                    * Mathf.Clamp(age / 6f, 0f, 1f);          // it leaves her hand thin
                _tint[i] = new Color(StringColour, i < _points ? alpha : 0f);
            }
            DrawPolylineColors(_path, _tint, Units.ViewPx(2f));
        }

        // ── the flags ──
        for (int i = 0; i < MaxFlags; i++)
        {
            ref Flag flag = ref _flags[i];
            if (!flag.Hung) continue;
            float age = now - flag.Playhead;
            // Wound back past the moment it was hung, or fallen off the tape's end.
            if (age < 0f || age > tapeTicks) { flag.Hung = false; continue; }

            float seconds = age * RewindTimeline.TickSeconds;
            float unfold = Mathf.Clamp(seconds / HangSeconds, 0f, 1f);
            float alpha = Mathf.Lerp(0.95f, 0.4f, age / tapeTicks)
                * Mathf.Clamp((tapeTicks - age) / (TailSeconds * RewindTimeline.TicksPerSecond), 0f, 1f);
            float swing = Mathf.Sin(_sway * 2.6f + i * 1.7f) * 0.09f;
            DrawSetTransform(flag.Pos + lift, swing, new Vector2(FlagScale, FlagScale * unfold));
            DrawTexture(_flagTexture, new Vector2(-FlagW * 0.5f, 0f), new Color(Paper[flag.Paper], alpha));
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// <summary>One white flag of cut paper, tinted as it is drawn: a scalloped hem, a flower
    /// cut from the middle, a row of diamonds under the string, three beads above the hem.</summary>
    private static ImageTexture BuildFlag()
    {
        Image image = Image.CreateEmpty(FlagW, FlagH, false, Image.Format.Rgba8);
        var paper = new Color(1f, 1f, 1f, 1f);
        var hole = new Color(1f, 1f, 1f, 0f);
        var flower = new Vector2(FlagW * 0.5f, 22f);

        for (int y = 0; y < FlagH; y++)
        {
            for (int x = 0; x < FlagW; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                bool solid = y < FlagH - 8;
                if (!solid)
                {
                    // Five scallops along the hem.
                    float cell = FlagW / 5f;
                    float cx = (Mathf.Floor(p.X / cell) + 0.5f) * cell;
                    solid = p.DistanceTo(new Vector2(cx, FlagH - 8f)) <= cell * 0.5f;
                }

                bool cut = false;
                // The flower: its heart and eight petals.
                if (p.DistanceTo(flower) < 3.2f) cut = true;
                for (int petal = 0; petal < 8 && !cut; petal++)
                {
                    float angle = petal * Mathf.Tau / 8f;
                    Vector2 centre = flower + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 8.6f;
                    if (p.DistanceTo(centre) < 2.5f) cut = true;
                }
                // Diamonds under the string.
                for (int d = 0; d < 5 && !cut; d++)
                {
                    float cx = 6f + d * 7f;
                    if (Mathf.Abs(p.X - cx) + Mathf.Abs(p.Y - 6f) < 2.6f) cut = true;
                }
                // Beads above the hem.
                for (int b = 0; b < 3 && !cut; b++)
                {
                    if (p.DistanceTo(new Vector2(9f + b * 11f, 36.5f)) < 2f) cut = true;
                }

                image.SetPixel(x, y, solid && !cut ? paper : hole);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }
}
