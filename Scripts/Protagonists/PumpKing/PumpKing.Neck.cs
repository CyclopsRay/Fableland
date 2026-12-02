using Godot;

/// <summary>
/// His head on his body (v0.15 round 2; the plan in <c>Docs/Art/PumpKingHead.md</c>, built). The
/// head is a sprite of its own over a headless coat, one still per pump stage; until round 2 it
/// was centred at one point and grown about its centre, so it sank into the coat with every pump,
/// stood still while the coat moved, and was drawn over the collar. Now:
///
///  A. it is placed by its JAW on a seat and grows about it — up and out, never down. The seat is
///     inside the collar's neck hole (<see cref="NeckSeatDepth"/> deeper than v0.15's, which sat on
///     its rim), the same at every stage;
///  B. the seat rides the collar: every clip keys <see cref="NeckSway"/> on every frame, measured on
///     the sheets (<c>Tools/pumpking_head/neck_rig.py keys</c>; the stun loop's by addclip.py);
///  C. the collar's front — the body's own frame, clipped to a band under the collar's top — is
///     drawn over the head's base, so the shirt points and lapels hold it and the collar's back
///     stays behind it. A copy of the body's frame, so it is right on every frame of every clip;
///     no art of its own, and the hit flash lends it its material like any sprite of the body;
///  D. a little life: the head is left behind by a change of the body's speed (a stiff spring,
///     at most <see cref="NeckLagMaxPx"/>), tilts with that lag about its jaw (at most
///     <see cref="NeckTiltMaxDeg"/>) and squashes on a landing. Only the body's movement through
///     the world moves it: what the clips key (B) it follows exactly. A hit-stop holds it; it
///     runs on the body's own clock.
///
/// Read-only for checks: <see cref="NeckSeat"/> (where the jaw belongs, B's), <see cref="NeckJaw"/>
/// (where the jaw is), <see cref="NeckHeadTop"/>.
/// </summary>
public partial class PumpKing
{
    /// <summary>Each stage's jaw in its still (<see cref="NeckRegions"/>): the middle of its lowest
    /// opaque row, px from the region's top-left (<c>neck_rig.py jaws</c>).</summary>
    private static readonly Vector2[] NeckJaws =
    {
        new Vector2(79.5f, 170f),
        new Vector2(79.5f, 170f),
        new Vector2(81f, 170f),
        new Vector2(82f, 169f),
        new Vector2(81.5f, 170f),
        new Vector2(83.5f, 169f),
    };

    /// <summary>How far below v0.15's seat (the jaw on the collar's rim) the jaw sits, in px of his
    /// reference sheet: down in the neck hole, behind the shirt points (A, C).</summary>
    public const float NeckSeatDepth = 10f;
    /// <summary>The collar's top at rest, px of the reference sheet from the idle frame's middle
    /// (<c>neck_rig.py</c>: idle frame 0's silhouette top over its middle).</summary>
    private static readonly Vector2 CollarTopRest = new(6f, -113f);
    /// <summary>The collar's front (C), px of the reference sheet from the collar's top: a band
    /// from here…</summary>
    public const float CollarBandTop = 9f;
    /// <summary>…to here…</summary>
    public const float CollarBandBottom = 44f;
    /// <summary>…this far either side of the collar's middle…</summary>
    public const float CollarBandHalfWidth = 46f;
    /// <summary>…its top edge fading in over this much, so the collar passes from behind the head
    /// to in front of it without a line.</summary>
    public const float CollarBandSoft = 5f;

    /// <summary>The most the head is left behind, world px (D).</summary>
    public const float NeckLagMaxPx = 3f;
    /// <summary>The most it tilts, degrees, about its jaw (D).</summary>
    public const float NeckTiltMaxDeg = 5f;
    private const float NeckSpringHz = 5f;          // stiff: settles in a fifth of a second
    private const float NeckDamping = 0.6f;
    private const float NeckInertia = 0.18f;        // lag speed, px/s per px/s of change of the body's speed
    private const float LandSquash = 0.07f;         // a landing's squash, share of its size
    private const float LandSquashSeconds = 0.14f;
    private static readonly float LandSquashFromSpeed = Units.Px(4f);   // landings softer than this do not squash

    private int _headStage;
    private Vector2 _seatRest;
    private Vector2 _neckLag;
    private Vector2 _neckLagVel;
    private float _neckTilt;
    private float _squash;
    private Vector2 _lastVelocity;
    private float _fallSpeed;
    private bool _wasOnFloor = true;
    private Sprite2D _collarMask;
    private Sprite2D _collarFront;

    /// <summary>Where his jaw belongs, body-local: the seat at rest moved by the collar's keys,
    /// mirrored with the body. B alone: the clips move it exactly.</summary>
    public Vector2 NeckSeat { get; private set; }
    /// <summary>Where his jaw is, body-local: the seat plus D's lag (its tilt and squash pivot on
    /// it). A holds it on the seat at every stage.</summary>
    public Vector2 NeckJaw { get; private set; }
    /// <summary>The top of his head, body-local y (the BOSS's mark rides it).</summary>
    public float NeckHeadTop { get; private set; }
    /// <summary>D's state now: the lag (px), the tilt (radians), the squash (0–1).</summary>
    public (Vector2 Lag, float Tilt, float Squash) NeckLife => (_neckLag, _neckTilt, _squash);
    /// <summary>The collar's front, while the head is on: the copy of the body's frame (C).</summary>
    public Sprite2D CollarFront => _collarFront;

    private void BuildNeckRig()
    {
        Vector2 rest = SpriteRestScale;
        Rect2 r0 = NeckRegions[0];
        // v0.15's seat was where the stage-0 jaw stood with the head centred at its scene place;
        // the seat is that jaw, NeckSeatDepth deeper, on the body's middle (it mirrors with him).
        float jaw0 = _neckRest.Y + (NeckJaws[0].Y - r0.Size.Y * 0.5f) * _neckBaseScale.Y;
        _seatRest = new Vector2(0f, jaw0 + NeckSeatDepth * rest.Y);

        // C: a mask the size of the band that draws nothing and clips its child to itself; the
        // child is the body's frame, laid exactly over the body. After the head: on top of it.
        int w = Mathf.CeilToInt(2f * CollarBandHalfWidth * rest.X);
        int h = Mathf.CeilToInt((CollarBandBottom - CollarBandTop) * rest.Y);
        float soft = Mathf.Max(1f, CollarBandSoft * rest.Y);
        Image band = Image.CreateEmpty(Mathf.Max(1, w), Mathf.Max(1, h), false, Image.Format.Rgba8);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                band.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp((y + 0.5f) / soft, 0f, 1f)));
        _collarMask = new Sprite2D
        {
            Name = "CollarFrontMask",
            Texture = ImageTexture.CreateFromImage(band),
            ClipChildren = ClipChildrenMode.Only,
        };
        _collarFront = new Sprite2D { Name = "CollarFront", Texture = Sprite.Texture };
        _collarMask.AddChild(_collarFront);
        AddChild(_collarMask);
        MoveChild(_collarMask, _neckHead.GetIndex() + 1);
        // The clip changes the body's frame after this body's _Process (the player is a child):
        // the copy follows the change itself, or it would show the frame before for a frame.
        Sprite.TextureChanged += () => { if (_collarFront != null) _collarFront.Texture = Sprite.Texture; };
    }

    /// <summary>The head on its seat: by its jaw, at its stage's size, with D's lag, tilt and squash
    /// about the jaw. Called whenever the collar's key, the stage or the frame changes.</summary>
    private void PlaceNeckHead()
    {
        if (_neckHead == null || Sprite == null) return;
        bool flip = Sprite.FlipH;
        Vector2 rest = SpriteRestScale;

        Vector2 sway = _neckSway * rest;
        if (flip) sway.X = -sway.X;
        NeckSeat = new Vector2(flip ? -_seatRest.X : _seatRest.X, _seatRest.Y) + sway;
        NeckJaw = NeckSeat + _neckLag;

        int i = Mathf.Clamp(_headStage, 0, NeckRegions.Length - 1);
        float squashX = 1f + LandSquash * _squash, squashY = 1f - LandSquash * _squash;
        Vector2 scale = _neckBaseScale * HeadScales[i];
        _neckHead.Scale = new Vector2(scale.X * squashX, scale.Y * squashY);
        _neckHead.FlipH = flip;
        _neckHead.Rotation = _neckTilt;
        // The jaw in the still, from its middle, as drawn (flipped with the body, squashed).
        Vector2 jaw = (NeckJaws[i] - NeckRegions[i].Size * 0.5f) * _neckHead.Scale;
        if (flip) jaw.X = -jaw.X;
        _neckHead.Position = NeckJaw - jaw.Rotated(_neckTilt);
        NeckHeadTop = NeckJaw.Y - NeckJaws[i].Y * _neckHead.Scale.Y;

        if (_collarMask == null) return;
        Vector2 collar = CollarTopRest * rest;
        if (flip) collar.X = -collar.X;
        collar += sway;
        _collarMask.Position = collar + new Vector2(0f, (CollarBandTop + CollarBandBottom) * 0.5f * rest.Y);
        _collarFront.Position = Sprite.Position - _collarMask.Position;
    }

    /// <summary>Dress the head and the collar's front like the body, on every frame he lives.
    /// The soul is headless (v0.15): Shift burst the head, and one the magazine regrows in flight
    /// shows only when he is back in his coat.</summary>
    private void SyncNeckHead()
    {
        _neckHead.Visible = _neckShown && Sprite.Visible && CurrentState != PKState.Soul;
        _neckHead.SelfModulate = Sprite.SelfModulate;
        if (_collarMask != null)
        {
            _collarMask.Visible = _neckHead.Visible;
            _collarFront.Scale = Sprite.Scale;
            _collarFront.Offset = Sprite.Offset;
            _collarFront.Centered = Sprite.Centered;
            _collarFront.FlipH = Sprite.FlipH;
            _collarFront.SelfModulate = Sprite.SelfModulate;
        }
        PlaceNeckHead();
    }

    /// <summary>D: the head's lag behind a change of the body's speed, its tilt and its landing
    /// squash. On the body's own clock; a hit-stop holds it.</summary>
    private void TickNeck(float worldDelta)
    {
        if (CurrentState == PKState.Soul || !_neckShown)
        {
            // No head on: nothing to carry over to the one that comes back.
            _neckLag = _neckLagVel = Vector2.Zero;
            _neckTilt = _squash = 0f;
            _lastVelocity = Velocity;
            return;
        }
        if (InHitStop) return;
        float dt = GetActDelta(worldDelta);
        if (dt <= 0f) return;

        Vector2 velocity = Velocity;
        _neckLagVel -= (velocity - _lastVelocity) * NeckInertia;
        _lastVelocity = velocity;
        // In steps of a 240th of a second at most: a frame can stand for several physics ticks
        // (headless, or a slow machine), and one long explicit step of a stiff spring rings.
        float w = Mathf.Tau * NeckSpringHz;
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 240f));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            _neckLagVel += (-w * w * _neckLag - 2f * NeckDamping * w * _neckLagVel) * h;
            _neckLag += _neckLagVel * h;
            float lag = _neckLag.Length();
            if (lag > NeckLagMaxPx)
            {
                _neckLag *= NeckLagMaxPx / lag;
                Vector2 outward = _neckLag / NeckLagMaxPx;
                float away = _neckLagVel.Dot(outward);
                if (away > 0f) _neckLagVel -= outward * away;   // the collar stops it
            }
        }
        if (_neckLag.LengthSquared() < 1e-6f && _neckLagVel.LengthSquared() < 1e-4f) _neckLag = _neckLagVel = Vector2.Zero;
        // Left behind to one side, it leans back that way, about the jaw.
        _neckTilt = Mathf.DegToRad(NeckTiltMaxDeg) * Mathf.Clamp(_neckLag.X / NeckLagMaxPx, -1f, 1f);

        bool onFloor = IsOnFloor();
        if (!onFloor) _fallSpeed = Mathf.Max(0f, velocity.Y);
        if (onFloor && !_wasOnFloor && _fallSpeed >= LandSquashFromSpeed) _squash = 1f;
        _wasOnFloor = onFloor;
        _squash = Mathf.Max(0f, _squash - dt / LandSquashSeconds);
    }
}
