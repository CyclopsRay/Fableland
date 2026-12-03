using System.Collections.Generic;
using Godot;

/// <summary>
/// What Pixolotl's ultimate shows of the things it winds back (Pixolotl.gdd, Ultimate; the
/// owner, 2026-12-02): "their trail and the position when they cast a skill will be marked …
/// in a paper cutting style (for now, just randomly pick a colorful color and use that
/// frame's shape (no detail, only a color))" — and, 2026-12-03: "At the time the ult is
/// formed, and all foes are knocked over, the trail and their attack paper figure shows up.
/// When the foes rewind to the figure, it has a visual effect".
///
/// <list type="bullet">
/// <item><b>The trail.</b> As the bubble forms, the path each caught thing is about to walk
/// back is laid down as a ribbon of cut paper in one colour, and stays until it is over.</item>
/// <item><b>The figures.</b> All fight long this node notes each moment a body USES something
/// (<see cref="FeelTable.IsSkillMoment"/>, or lands a blow of its own), with the frame its
/// sprite showed: texture, cell, place, flip. As the bubble forms, every such moment of a
/// caught body that lies on the stretch it is about to be wound back over stands up at once:
/// that frame's shape, flat, in a colour drawn at random.</item>
/// <item><b>Reached.</b> When the tape carries the body back to a figure, the figure is
/// used up: it snaps bright, folds shut on its own middle like a flag turned edge-on, and
/// its paper goes off in fourteen scraps of the same colour.</item>
/// </list>
///
/// PRESENTATION: it listens to the cue bus and reads the tape; nothing it does can change a
/// fight. Fixed arrays, no allocation per frame; it draws only while a rewind of the ultimate
/// runs and for the fade after. Its randomness is its own, never a run's.
/// </summary>
public partial class RewindEchoView : Node2D
{
    public const string CueOwner = "pixolotl";      // never "Owner": that is Node's (KNOWLEDGE v0.10.1)
    public const string CatchAction = "ult.catch";
    public const string RewindAction = "ult.rewind";
    public const string ReleaseAction = "ult.release";

    private const int MaxMarks = 48;
    private const int MaxTrails = 24;
    private const int TrailPoints = 64;
    private const int Stride = 3;                 // a point of ribbon every 0.05 s
    private const float FadeSeconds = 0.7f;
    private const float UnfoldSeconds = 0.14f;    // a figure stands up, as a flag is hung
    private const float UnfoldStagger = 0.03f;    // … one after another, not in one blink
    /// <summary>A reached figure's whole effect: the snap, the fold, the scraps.</summary>
    public const float ReachSeconds = 0.6f;
    private const float SnapShare = 0.14f;        // of that, the bright snap before it folds
    private const int Scraps = 14;
    /// <summary>Every body's picture is its child of this name. Kept: a string turned into a
    /// path on every noted moment would be garbage in a fight (T40 §2).</summary>
    private static readonly NodePath SpritePath = "Sprite2D";

    private static readonly Color[] Paper =
    {
        new("f6a21e"), new("ff6fb5"), new("3ddbe8"), new("9b6bff"), new("7fd957"), new("f0531e"), new("ffd23d"),
    };

    private const string ShaderCode = @"shader_type canvas_item;

// A shape of cut paper: the colour it is drawn in, flat, wherever the picture is not empty.
varying vec4 paper;

void vertex() {
	paper = COLOR;
}

void fragment() {
	COLOR = vec4(paper.rgb, texture(TEXTURE, UV).a * paper.a);
}
";

    private struct Mark
    {
        public ulong Body;
        public float Serial;          // the body's place on its own tape when it did this
        public Texture2D Texture;
        public Rect2 Source;
        public Rect2 Dest;
        public Transform2D Pose;
        public int Paper;
        public bool Kept;
        public bool Shown;
        public bool Reached;          // its body has come back to it: the effect is playing
        public float Age;             // seconds since it stood up, or since it was reached
    }

    private struct Trail
    {
        public ulong Body;
        public int Count;
        public int Paper;
    }

    private readonly Mark[] _marks = new Mark[MaxMarks];
    private readonly Trail[] _trails = new Trail[MaxTrails];
    private readonly Vector2[][] _paths = new Vector2[MaxTrails][];
    private readonly Vector2[] _draw = new Vector2[TrailPoints];
    private readonly RandomNumberGenerator _random = new();
    private int _next;
    private int _trailCount;
    private int _reached;
    private Node2D _source;
    private bool _running;
    private float _fade;

    /// <summary>Figures on show now, one being used up included (checks read it).</summary>
    public int ShownFigures
    {
        get
        {
            int count = 0;
            for (int i = 0; i < MaxMarks; i++) if (_marks[i].Kept && _marks[i].Shown) count++;
            return count;
        }
    }
    /// <summary>Figures its body has come back to since the bubble formed (checks read it).</summary>
    public int ReachedFigures => _reached;
    /// <summary>Ribbons laid for the rewind on show (checks read it).</summary>
    public int Trails => _trailCount;
    /// <summary>Moments noted and still kept (checks read it).</summary>
    public int NotedMoments
    {
        get
        {
            int count = 0;
            for (int i = 0; i < MaxMarks; i++) if (_marks[i].Kept) count++;
            return count;
        }
    }

    public override void _EnterTree()
    {
        // Paired with _ExitTree — the bus is static and outlives everything (T10 §1).
        CueBus.Raised += OnCue;
        CueBus.HitLanded += OnHit;
        CueBus.LoopStarted += OnLoopStarted;
        CueBus.LoopStopped += OnLoopStopped;
    }

    public override void _ExitTree()
    {
        CueBus.Raised -= OnCue;
        CueBus.HitLanded -= OnHit;
        CueBus.LoopStarted -= OnLoopStarted;
        CueBus.LoopStopped -= OnLoopStopped;
    }

    public override void _Ready()
    {
        ZIndex = 9;                    // over bodies, under the effect marks
        ZAsRelative = false;
        Material = new ShaderMaterial { Shader = new Shader { Code = ShaderCode } };
        for (int i = 0; i < MaxTrails; i++) _paths[i] = new Vector2[TrailPoints];
        _random.Randomize();
        SetProcess(false);
    }

    // ── noting what bodies do ───────────────────────────────────────────────────────
    private void OnCue(Cue cue)
    {
        if (cue.Owner == CueOwner && cue.Action == CatchAction) { Begin(cue.Source); return; }
        if (cue.Owner == CueOwner && cue.Action == ReleaseAction) { End(cue.Source); return; }
        if (FeelTable.IsSkillMoment(cue.Action)) Note(cue.Source);
    }

    /// <summary>A blow a body lands itself (a crab's pinch) is its attack too.</summary>
    private void OnHit(HitCue hit)
    {
        if (!hit.Ranged) Note(hit.Attacker as Node2D);
    }

    private void OnLoopStarted(Cue cue)
    {
        if (cue.Owner == CueOwner && cue.Action == RewindAction)
        {
            // Its catch laid everything out already; only a rewind whose catch was not heard
            // (this node came to the tree in between) is laid out from here.
            if (!_running || !ReferenceEquals(cue.Source, _source)) Begin(cue.Source);
        }
        else if (FeelTable.IsSkillMoment(cue.Action)) Note(cue.Source);
    }

    private void OnLoopStopped(Cue cue)
    {
        if (cue.Owner == CueOwner && cue.Action == RewindAction) End(cue.Source);
    }

    /// <summary>Keep the frame this body shows now, with its place on its own tape.</summary>
    private void Note(Node2D source)
    {
        RewindTimeline tape = RewindTimeline.Current;
        if (tape == null || source is not CharacterBody2D body || body is not IRewindable { RewindKind: RewindKind.Body }) return;
        if (!IsInstanceValid(body) || !body.IsInsideTree() || tape.IsWinding(body)) return;
        var sprite = body.GetNodeOrNull<Sprite2D>(SpritePath);
        Texture2D texture = sprite?.Texture;
        if (texture == null) return;

        Rect2 source2;
        if (sprite.RegionEnabled) source2 = sprite.RegionRect;
        else
        {
            int columns = Mathf.Max(1, sprite.Hframes), rows = Mathf.Max(1, sprite.Vframes);
            Vector2 cell = texture.GetSize() / new Vector2(columns, rows);
            int frame = Mathf.Clamp(sprite.Frame, 0, columns * rows - 1);
            source2 = new Rect2(frame % columns * cell.X, frame / columns * cell.Y, cell);
        }
        Vector2 size = source2.Size;
        Vector2 corner = sprite.Offset - (sprite.Centered ? size * 0.5f : Vector2.Zero);
        var dest = new Rect2(corner, size);
        // A negative size draws the cell mirrored, as the sprite's flip does.
        if (sprite.FlipH) dest = new Rect2(new Vector2(dest.End.X, dest.Position.Y), new Vector2(-size.X, size.Y));

        // A slot whose figure is on show is not written over: the ring steps past it.
        for (int tries = 0; tries < MaxMarks && _marks[_next].Kept && _marks[_next].Shown; tries++) _next = (_next + 1) % MaxMarks;
        _marks[_next] = new Mark
        {
            Body = body.GetInstanceId(),
            Serial = tape.SerialOf(body),
            Texture = texture,
            Source = source2,
            Dest = dest,
            Pose = sprite.GlobalTransform,
            Paper = _random.RandiRange(0, Paper.Length - 1),
            Kept = true,
        };
        _next = (_next + 1) % MaxMarks;
    }

    // ── showing a rewind ────────────────────────────────────────────────────────────

    /// <summary>The bubble has formed: lay the trail of everything it caught, and stand up
    /// every figure of a caught body on the stretch the rewind will carry it back over.</summary>
    private void Begin(Node2D source)
    {
        RewindTimeline tape = RewindTimeline.Current;
        IReadOnlyList<Node2D> wound = tape?.WoundBy(source);
        if (wound == null) return;
        _source = source;
        _running = true;
        _fade = FadeSeconds;
        _trailCount = 0;
        _reached = 0;
        for (int i = 0; i < wound.Count && _trailCount < MaxTrails; i++)
        {
            Node2D node = wound[i];
            if (!IsInstanceValid(node)) continue;
            int count = tape.CopyPath(node, _paths[_trailCount], Stride);
            if (count < 2) continue;
            _trails[_trailCount] = new Trail { Body = node.GetInstanceId(), Count = count, Paper = _random.RandiRange(0, Paper.Length - 1) };
            _trailCount++;
        }

        int standing = 0;
        for (int i = 0; i < MaxMarks; i++)
        {
            ref Mark mark = ref _marks[i];
            mark.Shown = false;
            mark.Reached = false;
            if (!mark.Kept) continue;
            if (InstanceFromId(mark.Body) is not Node2D body) { mark.Kept = false; mark.Texture = null; continue; }   // its body is gone for good
            float reach = tape.ReachOf(source, body);
            if (reach <= 0f) continue;                                      // not one of this bubble's
            float now = tape.SerialOf(body);
            if (mark.Serial >= now || mark.Serial < now - reach) continue;  // not on the stretch it will walk back
            mark.Shown = true;
            mark.Age = -standing * UnfoldStagger;
            standing++;
        }
        SetProcess(true);
    }

    /// <summary>The rewind is over (or the bubble let go before it rolled): what is left fades.</summary>
    private void End(Node2D source)
    {
        if (!_running || !ReferenceEquals(source, _source)) return;
        _running = false;
        _fade = FadeSeconds;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        RewindTimeline tape = RewindTimeline.Current;
        bool playing = false;
        for (int i = 0; i < MaxMarks; i++)
        {
            ref Mark mark = ref _marks[i];
            if (!mark.Kept || !mark.Shown) continue;
            mark.Age += dt;
            if (mark.Reached)
            {
                if (mark.Age >= ReachSeconds) { mark.Shown = false; mark.Kept = false; mark.Texture = null; }   // used up
                else playing = true;
                continue;
            }
            // The tape has carried its body back to this moment.
            if (_running && tape != null && InstanceFromId(mark.Body) is Node2D body && tape.IsWinding(body)
                && tape.SerialOf(body) <= mark.Serial)
            {
                mark.Reached = true;
                mark.Age = 0f;
                _reached++;
                playing = true;
            }
        }

        if (_running)
        {
            // The bubble went without a word (its arena closed): fade all the same.
            if (!IsInstanceValid(_source)) { _running = false; _fade = FadeSeconds; }
        }
        else
        {
            _fade -= dt;
            if (_fade <= 0f && !playing)
            {
                _trailCount = 0;
                for (int i = 0; i < MaxMarks; i++)
                {
                    ref Mark mark = ref _marks[i];
                    mark.Shown = false;
                    mark.Reached = false;
                    // What a body did in the stretch that was wound back has not happened on
                    // its tape any more: a mark ahead of where it now stands is dropped, or a
                    // later rewind would meet it at the wrong moment.
                    if (mark.Kept && tape != null && InstanceFromId(mark.Body) is Node2D body && mark.Serial > tape.SerialOf(body))
                    {
                        mark.Kept = false;
                        mark.Texture = null;
                    }
                }
                _source = null;
                SetProcess(false);
            }
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        float alpha = _running ? 1f : Mathf.Clamp(_fade / FadeSeconds, 0f, 1f);
        float width = Units.ViewPx(5f);

        if (alpha > 0f)
        {
            for (int t = 0; t < _trailCount; t++)
            {
                int count = _trails[t].Count;
                Vector2[] path = _paths[t];
                for (int i = 0; i < TrailPoints; i++) _draw[i] = path[Mathf.Min(i, count - 1)];
                Color paper = Paper[_trails[t].Paper];
                DrawPolyline(_draw, new Color(paper, 0.5f * alpha), width);
                // Snips of the same paper along it: a garland's hem.
                for (int i = 0; i < count; i += 5)
                    DrawRect(new Rect2(path[i] - Vector2.One * width, Vector2.One * width * 2f), new Color(paper, 0.75f * alpha));
            }
        }

        Vector2 lift = new(Units.ViewPx(4f), Units.ViewPx(4f));
        for (int i = 0; i < MaxMarks; i++)
        {
            ref Mark mark = ref _marks[i];
            if (!mark.Kept || !mark.Shown || mark.Texture == null) continue;
            Color paper = Paper[mark.Paper];
            if (mark.Reached) { DrawReached(in mark, i, paper); continue; }
            if (alpha <= 0f) continue;

            // Standing: it opens upward from its feet, as a flag is hung.
            float open = Mathf.Clamp(mark.Age / UnfoldSeconds, 0f, 1f);
            if (open <= 0f) continue;
            float foot = mark.Dest.Position.Y + mark.Dest.Size.Y;
            Transform2D pose = mark.Pose * new Transform2D(Vector2.Right, new Vector2(0f, open), new Vector2(0f, foot * (1f - open)));
            // Its shadow first, a step down and to the right: paper lying on paper.
            DrawSetTransformMatrix(new Transform2D(pose.X, pose.Y, pose.Origin + lift));
            DrawTextureRectRegion(mark.Texture, mark.Dest, mark.Source, new Color(paper.Darkened(0.45f), 0.55f * alpha));
            DrawSetTransformMatrix(pose);
            DrawTextureRectRegion(mark.Texture, mark.Dest, mark.Source, new Color(paper, 0.9f * alpha));
        }
        DrawSetTransformMatrix(Transform2D.Identity);
    }

    /// <summary>A figure its body has come back to: a bright snap, a little larger; then it
    /// folds shut on its own middle and lifts away while its paper goes off in scraps — each a
    /// square of the same colour, tumbling, falling, thinning out.</summary>
    private void DrawReached(in Mark mark, int index, Color paper)
    {
        float p = Mathf.Clamp(mark.Age / ReachSeconds, 0f, 1f);
        Vector2 middle = mark.Dest.Position + mark.Dest.Size * 0.5f;

        float wide, tall, rise, seen;
        Color ink;
        if (p < SnapShare)
        {
            float k = p / SnapShare;
            wide = tall = 1f + 0.16f * Mathf.Sin(k * Mathf.Pi * 0.5f);
            rise = 0f;
            seen = 1f;
            ink = paper.Lerp(Colors.White, 0.5f);
        }
        else
        {
            float q = (p - SnapShare) / (1f - SnapShare);
            wide = 1.16f * Mathf.Cos(q * Mathf.Pi * 0.5f);         // edge-on at the end
            tall = 1.16f + 0.12f * q;
            rise = -Units.Px(0.5f) * q * q;
            seen = 1f - q * q;
            ink = paper.Lerp(Colors.White, 0.5f * (1f - Mathf.Min(1f, q * 2.5f)));
        }
        if (seen > 0f && Mathf.Abs(wide) > 0.01f)
        {
            var about = new Transform2D(new Vector2(wide, 0f), new Vector2(0f, tall), new Vector2(middle.X * (1f - wide), middle.Y * (1f - tall)));
            Transform2D pose = mark.Pose * about;
            DrawSetTransformMatrix(new Transform2D(pose.X, pose.Y, pose.Origin + new Vector2(0f, rise)));
            DrawTextureRectRegion(mark.Texture, mark.Dest, mark.Source, new Color(ink, 0.95f * seen));
        }

        // The scraps: from all over the figure, outward and up, then down.
        Vector2 centre = mark.Pose * middle;
        float seconds = mark.Age;
        float thin = 1f - Mathf.Clamp((p - 0.5f) / 0.5f, 0f, 1f);
        float gravity = Units.Px(9f);
        for (int k = 0; k < Scraps; k++)
        {
            int seed = index * 131 + k * 17;
            var inside = new Vector2(Mathf.Lerp(0.15f, 0.85f, Chance(seed)), Mathf.Lerp(0.1f, 0.9f, Chance(seed + 1)));
            Vector2 from = mark.Pose * (mark.Dest.Position + mark.Dest.Size * inside);
            Vector2 away = from - centre;
            away = away.LengthSquared() > 1f ? away.Normalized() : Vector2.Up;
            Vector2 speed = away * Units.Px(Mathf.Lerp(1.4f, 3.2f, Chance(seed + 2))) + new Vector2(0f, -Units.Px(Mathf.Lerp(1.5f, 3f, Chance(seed + 3))));
            float phase = Chance(seed + 4) * Mathf.Tau;
            Vector2 at = from + speed * seconds + new Vector2(Mathf.Sin(seconds * 13f + phase) * Units.ViewPx(3f), 0.5f * gravity * seconds * seconds);
            float turn = phase + seconds * Mathf.Lerp(6f, 13f, Chance(seed + 5)) * (k % 2 == 0 ? 1f : -1f);
            float edge = Mathf.Max(0.25f, Mathf.Abs(Mathf.Cos(seconds * Mathf.Lerp(9f, 16f, Chance(seed + 6)) + phase)));   // it tumbles: now flat, now edge-on
            float side = Units.ViewPx(Mathf.Lerp(6f, 11f, Chance(seed + 7)));
            Color tone = (k % 3) switch { 0 => paper, 1 => paper.Lightened(0.35f), _ => paper.Darkened(0.22f) };
            DrawSetTransform(at, turn, new Vector2(edge, 1f));
            DrawRect(new Rect2(-side * 0.5f, -side * 0.5f, side, side), new Color(tone, 0.95f * thin));
        }
    }

    /// <summary>A number in [0, 1) that is always the same for the same seed: a scrap flies the
    /// same way every frame without anything being kept for it.</summary>
    private static float Chance(int seed)
    {
        uint h = (uint)seed * 2654435761u;
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        return (h & 0xFFFFFF) / 16777216f;
    }

    /// <summary>Whether the shader compiled: one that fails declares nothing, and nothing else
    /// would say so (KNOWLEDGE v0.11.3). It has no uniforms, so it asks for its varying's twin:
    /// a shader of the same text with one uniform added.</summary>
    public static bool ShaderCompiles()
    {
        var shader = new Shader { Code = ShaderCode.Replace("varying vec4 paper;", "varying vec4 paper;\nuniform float probe = 1.0;") };
        foreach (Variant uniform in shader.GetShaderUniformList())
            if (uniform.AsGodotDictionary()["name"].AsString() == "probe") return true;
        return false;
    }
}
