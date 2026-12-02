using System.Collections.Generic;
using Godot;

/// <summary>
/// What Pixolotl's ultimate shows of the things it winds back (Pixolotl.gdd, Ultimate; the
/// owner, 2026-12-02): "their trail and the position when they cast a skill will be marked …
/// in a paper cutting style (for now, just randomly pick a colorful color and use that
/// frame's shape (no detail, only a color))".
///
/// <list type="bullet">
/// <item><b>The trail.</b> When the rewind starts, the path each caught thing is about to walk
/// back is laid down as a ribbon of cut paper in one colour, and stays until it is over.</item>
/// <item><b>The figures.</b> All fight long this node notes each moment a body USES something
/// (<see cref="FeelTable.IsSkillMoment"/>, or lands a blow of its own), with the frame its
/// sprite showed: texture, cell, place, flip. As the rewind carries that body back past such
/// a moment, the frame's shape appears there, flat, in a colour drawn at random.</item>
/// </list>
///
/// PRESENTATION: it listens to the cue bus and reads the tape; nothing it does can change a
/// fight. Fixed arrays, no allocation per frame; it draws only while a rewind of the ultimate
/// runs and for the fade after. Its randomness is its own, never a run's.
/// </summary>
public partial class RewindEchoView : Node2D
{
    public const string CueOwner = "pixolotl";      // never "Owner": that is Node's (KNOWLEDGE v0.10.1)
    public const string RewindAction = "ult.rewind";

    private const int MaxMarks = 48;
    private const int MaxTrails = 24;
    private const int TrailPoints = 64;
    private const int Stride = 3;                 // a point of ribbon every 0.05 s
    private const float FadeSeconds = 0.7f;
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
    private Node2D _source;
    private bool _running;
    private float _fade;

    /// <summary>Figures on show now (checks read it).</summary>
    public int ShownFigures
    {
        get
        {
            int count = 0;
            for (int i = 0; i < MaxMarks; i++) if (_marks[i].Kept && _marks[i].Shown) count++;
            return count;
        }
    }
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
        if (FeelTable.IsSkillMoment(cue.Action)) Note(cue.Source);
    }

    /// <summary>A blow a body lands itself (a crab's pinch) is its attack too.</summary>
    private void OnHit(HitCue hit)
    {
        if (!hit.Ranged) Note(hit.Attacker as Node2D);
    }

    private void OnLoopStarted(Cue cue)
    {
        if (cue.Owner == CueOwner && cue.Action == RewindAction) Begin(cue.Source);
        else if (FeelTable.IsSkillMoment(cue.Action)) Note(cue.Source);
    }

    private void OnLoopStopped(Cue cue)
    {
        if (cue.Owner != CueOwner || cue.Action != RewindAction || !ReferenceEquals(cue.Source, _source)) return;
        _running = false;
        _fade = FadeSeconds;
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
    private void Begin(Node2D source)
    {
        RewindTimeline tape = RewindTimeline.Current;
        IReadOnlyList<Node2D> wound = tape?.WoundBy(source);
        if (wound == null) return;
        _source = source;
        _running = true;
        _fade = FadeSeconds;
        _trailCount = 0;
        for (int i = 0; i < MaxMarks; i++) _marks[i].Shown = false;
        for (int i = 0; i < wound.Count && _trailCount < MaxTrails; i++)
        {
            Node2D node = wound[i];
            if (!IsInstanceValid(node)) continue;
            int count = tape.CopyPath(node, _paths[_trailCount], Stride);
            if (count < 2) continue;
            _trails[_trailCount] = new Trail { Body = node.GetInstanceId(), Count = count, Paper = _random.RandiRange(0, Paper.Length - 1) };
            _trailCount++;
        }
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (_running)
        {
            Reveal();
            // The bubble went without stopping its loop (its arena closed): fade all the same.
            if (!IsInstanceValid(_source)) _running = false;
        }
        else
        {
            _fade -= (float)delta;
            if (_fade <= 0f)
            {
                _trailCount = 0;
                for (int i = 0; i < MaxMarks; i++) _marks[i].Shown = false;
                _source = null;
                SetProcess(false);
            }
        }
        QueueRedraw();
    }

    /// <summary>A figure appears when the tape has carried its body back to that moment.</summary>
    private void Reveal()
    {
        RewindTimeline tape = RewindTimeline.Current;
        if (tape == null) return;
        for (int i = 0; i < MaxMarks; i++)
        {
            ref Mark mark = ref _marks[i];
            if (!mark.Kept || mark.Shown) continue;
            if (InstanceFromId(mark.Body) is not Node2D body || !tape.IsWinding(body)) continue;
            if (tape.SerialOf(body) <= mark.Serial) mark.Shown = true;
        }
    }

    public override void _Draw()
    {
        if (_trailCount == 0 && !_running && _fade <= 0f) return;
        float alpha = _running ? 1f : Mathf.Clamp(_fade / FadeSeconds, 0f, 1f);
        float width = Units.ViewPx(5f);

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

        Vector2 lift = new(Units.ViewPx(4f), Units.ViewPx(4f));
        for (int i = 0; i < MaxMarks; i++)
        {
            ref Mark mark = ref _marks[i];
            if (!mark.Kept || !mark.Shown || mark.Texture == null) continue;
            Color paper = Paper[mark.Paper];
            // Its shadow first, a step down and to the right: paper lying on paper.
            DrawSetTransformMatrix(new Transform2D(mark.Pose.X, mark.Pose.Y, mark.Pose.Origin + lift));
            DrawTextureRectRegion(mark.Texture, mark.Dest, mark.Source, new Color(paper.Darkened(0.45f), 0.55f * alpha));
            DrawSetTransformMatrix(mark.Pose);
            DrawTextureRectRegion(mark.Texture, mark.Dest, mark.Source, new Color(paper, 0.9f * alpha));
        }
        DrawSetTransformMatrix(Transform2D.Identity);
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
