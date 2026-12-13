using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fableland.Data;

/// <summary>
/// How a fighter's movement feels under the hand (Docs/Gameplay.gdd §A.2.4), played headless on
/// geometry built here, with the real Pomegraknight (exit 0 = clean):
///
///   jump     — a held Jump is the whole jump (8 m of the model, 1 s), every tick of its rise at
///              plain gravity; a tap tops out at the file's share of it (0.6) on one steeper arc,
///              every tick of its rise after the release at the release gravity the share gives;
///              a later release (a click a tenth of a second long, a longer hold) tops out where
///              that gravity takes it from the release, between the tap and the whole jump and
///              never lower than a shorter one; no tick of any released rise decelerates harder;
///              at the top plain gravity takes over.
///   who      — the keyboard's tap is the low jump; a VirtualPad's tap that has not opted in is
///              still the whole jump (a boss's brain, most checks); an air jump obeys the same
///              rule; a stroke in water is never cut.
///   lip      — a lip within the tolerance is stepped over at a run, in a dash, at the top of a
///              slope and at the top of a jump; one a little taller stops the body; a wall does.
///   corner   — a ceiling corner clipped within the tolerance is passed, from either side, by a
///              move of just that overlap; one clipped by more ends the rise; so does one with a
///              wall where the body would have to go.
///   one-way  — a one-way platform is still passed from below and still holds from above.
///
/// <code>HOME=/scratch Godot --headless --path . res://Scenes/Dev/MoveFeelCheck.tscn</code>
/// </summary>
public partial class MoveFeelCheck : Node
{
    private const string FighterScene = "res://Scenes/Pomegraknight.tscn";
    private const int SpeedUp = 8;
    private const float Tick = 1f / 60f;
    private static readonly float FloorY = Units.Px(40f);
    /// <summary>"Within a few pixels": a twentieth of a metre, 3.2 px.</summary>
    private static readonly float Near = Units.Px(0.05f);
    /// <summary>What a whole jump rises, counted the way a body moves (its speed is cut first each
    /// tick, the launch tick moves it at the launch speed): the model's 8 m and half a tick more.</summary>
    private static readonly float ModelRise =
        Units.JumpSpeed * Units.JumpSpeed / (2f * Units.Gravity) + Units.JumpSpeed * Tick * 0.5f;

    private readonly List<string> _problems = new();
    private int _checks;
    private readonly List<VirtualPad> _pads = new();
    private BodyNumbers _file;

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    public override async void _Ready()
    {
        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            _file = Balance.Section<BodyNumbers>(SharedFighterNumbers.Path, "body");
            await Ticks(1);
            ProbeSources();
            await ProbeJump();
            await ProbeWho();
            await ProbeAirJump();
            await ProbeStroke();
            await ProbeLip();
            await ProbeSlopeLip();
            await ProbeLedge();
            await ProbeCorner();
            await ProbeOneWay();
        }
        catch (Exception e)
        {
            _problems.Add("the move-feel check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            Input.ActionRelease("jump");
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"MoveFeelCheck: OK ({_checks} checks)" : $"MoveFeelCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ── harness ───────────────────────────────────────────────────────────

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task<bool> Until(Func<bool> done, int limit)
    {
        for (int i = 0; i < limit; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    private static string M(float px) => (px / Units.PixelsPerMeter).ToString("0.00");

    /// <summary>A floor 80 m long with its top at <see cref="FloorY"/>, between two walls.</summary>
    private Node2D BuildStage()
    {
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        AddBox(stage, new Rect2(0f, FloorY, Units.Px(80f), Units.Px(4f)));
        AddBox(stage, new Rect2(-Units.Px(1f), FloorY - Units.Px(40f), Units.Px(1f), Units.Px(44f)));
        AddBox(stage, new Rect2(Units.Px(80f), FloorY - Units.Px(40f), Units.Px(1f), Units.Px(44f)));
        return stage;
    }

    private static void AddBox(Node2D stage, Rect2 rect, bool oneWay = false)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(oneWay ? Units.LayerPlatform : Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size }, OneWayCollision = oneWay });
        stage.AddChild(body);
    }

    /// <summary>Ground whose top climbs from <paramref name="foot"/> to <paramref name="top"/> (a slope).</summary>
    private static void AddRamp(Node2D stage, Vector2 foot, Vector2 top)
    {
        var body = new StaticBody2D { CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new ConvexPolygonShape2D { Points = new[] { foot, top, new Vector2(top.X, foot.Y) } } });
        stage.AddChild(body);
    }

    private sealed class Fighter
    {
        public CharacterController Body;
        public VirtualPad Pad;        // null: the body reads the keyboard
        public float HalfW, Height;
        public float Left => Body.GlobalPosition.X - HalfW;
        public float Right => Body.GlobalPosition.X + HalfW;
    }

    /// <summary>The real fighter, standing with its feet on <paramref name="surfaceY"/> at
    /// <paramref name="x"/>. <paramref name="hand"/>: a pad whose releases count, as a player's do
    /// (true), a pad as a boss brain has it (false), or no pad at all — the keyboard (null).</summary>
    private async Task<Fighter> Spawn(Node2D stage, float x, float surfaceY, bool? hand)
    {
        var body = ResourceLoader.Load<PackedScene>(FighterScene).Instantiate<CharacterController>();
        stage.AddChild(body);
        body.ShowDebugRanges = false;
        var f = new Fighter { Body = body };
        CollisionShape2D shape = body.GetChildren().OfType<CollisionShape2D>().FirstOrDefault(s => s.Shape is RectangleShape2D);
        Expect(shape != null, "the fighter has a box for a body (the check's geometry is cut for one)");
        Vector2 size = shape != null ? ((RectangleShape2D)shape.Shape).Size * shape.Scale.Abs() : new Vector2(Units.Px(1.5f), Units.Px(2f));
        f.HalfW = size.X * 0.5f;
        f.Height = size.Y;
        Vector2 at = new(x, surfaceY - (body.Feet.Y - body.GlobalPosition.Y) - 1f);
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        if (hand.HasValue)
        {
            f.Pad = new VirtualPad { Facing = 1f, ReleaseCutsJump = hand.Value };
            body.UseControls(f.Pad);
            _pads.Add(f.Pad);
        }
        await Ticks(2);   // IsOnFloor is the last move's answer: let it move before asking
        bool landed = await Until(() => body.IsOnFloor(), 60);
        Expect(landed, $"the fighter set down at {M(x)} m stands on something (the stage's premise)");
        await Ticks(4);
        return f;
    }

    private async Task Strike(Node2D stage)
    {
        _pads.Clear();
        stage.QueueFree();
        await Ticks(2);
    }

    private sealed class Jump
    {
        public float Rise;          // the most the feet rose over where they launched, px
        public float AtRelease;     // how far they had risen when Jump was let go, px
        public float ReleaseSpeed;  // their upward speed on the last tick Jump was held, px/s: what the release took over
        public float HardestBrake;  // the most upward speed lost in one tick of the rise, px/s²
        public float HeldBrake;     // the most lost in one tick while Jump was still held, px/s²
        public float CutLeast = float.MaxValue, CutMost;   // the least and the most lost in one tick of the rise after the release, px/s²
        public float FirstFall;     // the body's downward speed on the first tick it came down, px/s
        public int AirTicks;        // ticks from the launch to the landing (0: it never landed)
        public bool Cut;            // the body said its rise was cut short
        public bool Launched;
        public bool Released => CutMost > 0f;
    }

    /// <summary>
    /// Presses Jump at the start of this tick — held for <paramref name="holdTicks"/> ticks (0 or
    /// less: for good), or as a tap when the fighter has a pad and <paramref name="tap"/> is set —
    /// and follows the body until it lands (or <paramref name="limit"/> ticks). A hold of one tick
    /// and a tap are the same press: the release is seen on the tick after the launch.
    /// <paramref name="flick"/>: the key goes down and up again before the tick runs (the keyboard
    /// only: a click shorter than a tick).
    /// </summary>
    private async Task<Jump> JumpOnce(Fighter f, int holdTicks, bool tap = false, int limit = 150, bool flick = false)
    {
        var jump = new Jump();
        CharacterController body = f.Body;
        float from = body.Feet.Y, last = from, lastSpeed = float.NaN;
        // The last tick Jump is held: the release is seen on the tick after it (never before the launch's).
        int lastHeld = tap || flick ? 1 : holdTicks > 0 ? holdTicks : int.MaxValue;
        Press(f, tap);
        if (flick) Release(f);
        bool left = false;
        for (int t = 1; t <= limit; t++)
        {
            await Ticks(1);
            if (!tap && t == holdTicks) Release(f);
            float y = body.Feet.Y;
            if (t == lastHeld) jump.AtRelease = from - y;
            jump.Rise = Mathf.Max(jump.Rise, from - y);
            jump.Cut |= body.JumpCutShort;
            // Upward, px/s, from where the feet got to — save on the launch tick, which also lifts the body off the
            // floor's contact margin (up to a tenth of a pixel, a twentieth of a gravity on the next tick's reading):
            // its speed is the one the body moved at.
            float speed = t == 1 ? -body.Velocity.Y : (last - y) / Tick;
            if (t == lastHeld) jump.ReleaseSpeed = speed;
            if (speed > 0f && !float.IsNaN(lastSpeed))
            {
                float lost = (lastSpeed - speed) / Tick;
                jump.HardestBrake = Mathf.Max(jump.HardestBrake, lost);
                if (t <= lastHeld) jump.HeldBrake = Mathf.Max(jump.HeldBrake, lost);
                else
                {
                    jump.CutLeast = Mathf.Min(jump.CutLeast, lost);
                    jump.CutMost = Mathf.Max(jump.CutMost, lost);
                }
            }
            if (speed < 0f && lastSpeed >= 0f) jump.FirstFall = -speed;
            last = y;
            lastSpeed = speed;
            if (!body.IsOnFloor()) left = true;
            else if (left) { jump.AirTicks = t - 1; break; }
        }
        jump.Launched = left;
        Release(f);
        await Ticks(24);   // past the jump cooldown, at rest again
        return jump;
    }

    private static void Press(Fighter f, bool tap)
    {
        if (f.Pad == null) Input.ActionPress("jump");
        else if (tap) f.Pad.Tap(ControlAction.Jump);
        else f.Pad.Hold(ControlAction.Jump);
    }

    private static void Release(Fighter f)
    {
        if (f.Pad == null) Input.ActionRelease("jump");
        else f.Pad.Hold(ControlAction.Jump, false);
    }

    // ── the sources: who says a release counts ────────────────────────────

    private void ProbeSources()
    {
        Expect(PlayerControls.Instance.ReleaseCutsJump, "who: the keyboard's releases must count (a player's tap is the low jump)");
        Expect(!new VirtualPad().ReleaseCutsJump, "who: a new VirtualPad's releases must not count (a brain's tap is the whole jump) until its driver says so");
        var pad = new VirtualPad { ReleaseCutsJump = true };
        Expect(new MirroredControls(pad).ReleaseCutsJump && !new MirroredControls(new VirtualPad()).ReleaseCutsJump,
            "who: mirrored controls must answer as the controls they mirror");
        Expect(_file.JumpTapHeightShare > 0f && _file.JumpTapHeightShare < 1f
               && _file.LipToleranceM > 0f && _file.CeilingCornerToleranceM > 0f,
            $"numbers: Shared/Fighter.json must turn the rules on (tap share {_file.JumpTapHeightShare}, lip {_file.LipToleranceM} m, corner {_file.CeilingCornerToleranceM} m)");
    }

    /// <summary>
    /// The release gravity Gameplay.gdd §A.2.4 states, px/s²: the one gravity that takes a jump let go on the tick after
    /// its launch to the file's share of the whole jump, counted as the body moves (the launch tick at the whole launch
    /// speed v; after it, each tick's speed cut first): (v²/2g) / (share·(v²/2g + v·dt/2) − v·dt/2) gravities.
    /// </summary>
    private float ReleaseGravity(float g)
    {
        float v = Units.JumpSpeed, arc = v * v / (2f * g), half = v * Tick * 0.5f;
        return g * arc / (_file.JumpTapHeightShare * (arc + half) - half);
    }

    /// <summary>Where a rise let go at <paramref name="speed"/> (px/s up) tops out over where it was let go, px: tick
    /// by tick, its speed cut by <paramref name="heavy"/> first and the body moved after, until the speed is spent.</summary>
    private float RiseAfterRelease(float speed, float heavy)
    {
        float rise = 0f;
        for (int i = 0; i < 600; i++)
        {
            speed -= heavy * Tick;
            if (speed <= 0f) break;
            rise += speed * Tick;
        }
        return rise;
    }

    // ── jump height by hold ───────────────────────────────────────────────

    private async Task ProbeJump()
    {
        Node2D stage = BuildStage();
        Fighter f = await Spawn(stage, Units.Px(40f), FloorY, hand: true);
        float share = _file.JumpTapHeightShare, g = f.Body.Gravity;

        float heavy = ReleaseGravity(g), slack = g * 0.01f;

        Jump full = await JumpOnce(f, 0);
        Expect(full.Launched && Mathf.Abs(full.Rise - ModelRise) < Near,
            $"jump: a held Jump must be the whole jump, unchanged — it rose {M(full.Rise)} m, the model's is {M(ModelRise)} m");
        Expect(full.AirTicks >= 59 && full.AirTicks <= 61, $"jump: a held jump from the ground must take 1 s (60 ticks, give or take the landing's) — it took {full.AirTicks}");
        Expect(!full.Cut, "jump: a jump held to its top must never be cut short");
        Expect(Mathf.Abs(full.HardestBrake - g) < slack,
            $"jump: every tick of a held rise must be plain gravity — the hardest lost {full.HardestBrake / g:0.000} g");

        // A tap: one steeper arc to the share, at the release gravity from the release to the top.
        Jump tap = await JumpOnce(f, 1);
        Expect(tap.Launched && Mathf.Abs(tap.Rise - share * full.Rise) < Near,
            $"jump: a tap must top out at {share:0.##} of the whole jump ({M(share * full.Rise)} m) — it rose {M(tap.Rise)} m ({tap.Rise / full.Rise:0.000})");
        Expect(tap.Cut, "jump: a tap's rise must be cut short (the body says so)");
        Expect(tap.Released && Mathf.Abs(tap.CutLeast - heavy) < slack && Mathf.Abs(tap.CutMost - heavy) < slack,
            $"jump: a tap's rise must be one arc — every tick from the release to the top at the release gravity ({heavy / g:0.000} g, from the share) — " +
            (tap.Released ? $"it lost {tap.CutLeast / g:0.000} to {tap.CutMost / g:0.000} g a tick" : "no tick of it rose after the release"));

        // A later release: the height at the release, and what the release gravity takes from the speed it had then.
        Jump click = await JumpOnce(f, 6);
        Jump middle = await JumpOnce(f, 15);
        foreach ((Jump j, string what) in new[] { (click, "a click a tenth of a second long"), (middle, "a quarter-second hold") })
        {
            float top = j.AtRelease + RiseAfterRelease(j.ReleaseSpeed, heavy);
            Expect(Mathf.Abs(j.Rise - top) < Near,
                $"jump: {what}, let go at {M(j.AtRelease)} m and {M(j.ReleaseSpeed)} m/s, must top out where the release gravity takes it ({M(top)} m) — it rose {M(j.Rise)} m ({j.Rise / full.Rise:0.000})");
        }
        Expect(click.Rise > tap.Rise + Near && click.Rise < middle.Rise,
            $"jump: a click a tenth of a second long is a later release — higher than the tap, lower than a longer hold ({click.Rise / full.Rise:0.000} of the whole jump)");
        Expect(middle.Rise > share * full.Rise + 0.1f * full.Rise && middle.Rise < full.Rise - 0.05f * full.Rise,
            $"jump: a quarter-second hold must land between the tap and the whole jump — it rose {M(middle.Rise)} m ({middle.Rise / full.Rise:0.000})");

        // Never lower for holding longer, never higher than the whole jump, each where the rule puts it, and no tick of
        // any released rise harder than the release gravity.
        int[] holds = { 1, 3, 6, 8, 9, 10, 12, 15, 18, 22, 26, 30 };
        float before = 0f, hardest = Mathf.Max(Mathf.Max(tap.HardestBrake, click.HardestBrake), middle.HardestBrake);
        float fall = Mathf.Max(Mathf.Max(tap.FirstFall, click.FirstFall), Mathf.Max(middle.FirstFall, full.FirstFall));
        float heldHardest = Mathf.Max(Mathf.Max(tap.HeldBrake, click.HeldBrake), middle.HeldBrake);
        bool rising = true, capped = true, onRule = true;
        string ladder = "", off = "";
        foreach (int hold in holds)
        {
            Jump j = await JumpOnce(f, hold);
            if (j.Rise < before - 0.5f) rising = false;
            if (j.Rise > full.Rise + 0.5f) capped = false;
            float top = j.AtRelease + RiseAfterRelease(j.ReleaseSpeed, heavy);
            if (Mathf.Abs(j.Rise - top) >= Near) { onRule = false; off += $" {hold}: {M(j.Rise)} m, the rule {M(top)} m;"; }
            hardest = Mathf.Max(hardest, j.HardestBrake);
            heldHardest = Mathf.Max(heldHardest, j.HeldBrake);
            fall = Mathf.Max(fall, j.FirstFall);
            before = j.Rise;
            ladder += $" {hold}:{j.Rise / full.Rise:0.00}";
        }
        Expect(rising, $"jump: a longer hold must never jump lower than a shorter one (ticks held : share of the whole jump —{ladder})");
        Expect(capped, $"jump: no hold may jump higher than the whole jump ({ladder})");
        Expect(onRule, $"jump: every release must top out where the release gravity takes it from the release —{off}");
        Expect(before > full.Rise - Near, $"jump: a hold to the top (30 ticks) must be the whole jump — it rose {M(before)} m");
        Expect(hardest <= heavy + slack,
            $"jump: no tick of a released rise may decelerate harder than the release gravity ({heavy / g:0.00} g) — the hardest lost {hardest / g:0.00} g");
        Expect(heldHardest <= g + slack, $"jump: while Jump is held the rise must be plain gravity — a held tick lost {heldHardest / g:0.00} g");
        Expect(heavy > g + slack, $"jump: the release gravity from the share ({heavy / g:0.000} g) must be heavier than gravity: the premise of the lines above");
        // The heavier gravity takes the rise away and no more: at the top the body starts to fall from rest, as an uncut jump does.
        Expect(fall > 0f && fall <= g * Tick * 1.5f,
            $"jump: a cut jump's top must hand over to gravity — the fastest first tick of a fall was {fall:0} px/s, one tick of gravity is {g * Tick:0}");

        GD.Print($"  move     jump      held {M(full.Rise)} m in {full.AirTicks} ticks · tap {M(tap.Rise)} m ({tap.Rise / full.Rise:0.000}) in {tap.AirTicks} ticks · " +
                 $"0.1 s click {M(click.Rise)} m ({click.Rise / full.Rise:0.000}) · 0.25 s hold {M(middle.Rise)} m (let go at {M(middle.AtRelease)}) · " +
                 $"release gravity {heavy / g:0.000} g, hardest tick {hardest / g:0.00} g");
        GD.Print($"  move     jump      ticks held : share —{ladder}");
        await Strike(stage);
    }

    private async Task ProbeWho()
    {
        // A pad that has not opted in — a boss's brain, most checks: its tap is the whole jump.
        Node2D stage = BuildStage();
        Fighter brain = await Spawn(stage, Units.Px(40f), FloorY, hand: false);
        Jump tapped = await JumpOnce(brain, 0, tap: true);
        Expect(tapped.Launched && Mathf.Abs(tapped.Rise - ModelRise) < Near && !tapped.Cut,
            $"who: a VirtualPad's tap that has not opted in must still be the whole jump ({M(ModelRise)} m) — it rose {M(tapped.Rise)} m" + (tapped.Cut ? ", cut short" : ""));
        Jump oneTick = await JumpOnce(brain, 1);
        Expect(Mathf.Abs(oneTick.Rise - ModelRise) < Near, $"who: on that pad a one-tick hold is the whole jump too — it rose {M(oneTick.Rise)} m");
        await Strike(stage);

        // The same pad, opted in: its tap is the low jump (what the other probes lean on).
        stage = BuildStage();
        Fighter hand = await Spawn(stage, Units.Px(40f), FloorY, hand: true);
        Jump low = await JumpOnce(hand, 0, tap: true);
        Expect(Mathf.Abs(low.Rise - _file.JumpTapHeightShare * ModelRise) < Near && low.Cut,
            $"who: an opted-in pad's tap must be the low jump ({M(_file.JumpTapHeightShare * ModelRise)} m) — it rose {M(low.Rise)} m");
        await Strike(stage);

        // The keyboard itself: a body nobody handed a pad reads the player's keys.
        stage = BuildStage();
        Fighter keys = await Spawn(stage, Units.Px(40f), FloorY, hand: null);
        Expect(keys.Body.Controls is PlayerControls, "who: a player-side body with no pad reads the keyboard (the probe's premise)");
        Jump key = await JumpOnce(keys, 1);
        Expect(key.Launched && Mathf.Abs(key.Rise - _file.JumpTapHeightShare * ModelRise) < Near,
            $"who: a tap of the real Jump key must be the low jump ({M(_file.JumpTapHeightShare * ModelRise)} m) — it rose {M(key.Rise)} m");
        Jump keyHeld = await JumpOnce(keys, 0);
        Expect(Mathf.Abs(keyHeld.Rise - ModelRise) < Near, $"who: the real Jump key held must be the whole jump — it rose {M(keyHeld.Rise)} m");
        // Down and up again between two ticks: the press still launches, and the release is a level
        // the next tick reads — an edge would have come and gone before there was a jump to cut.
        Jump flick = await JumpOnce(keys, 0, flick: true);
        Expect(flick.Launched && Mathf.Abs(flick.Rise - _file.JumpTapHeightShare * ModelRise) < Near,
            $"who: a click of the real Jump key shorter than a tick must be the low jump ({M(_file.JumpTapHeightShare * ModelRise)} m) — " +
            (flick.Launched ? $"it rose {M(flick.Rise)} m" : "it did not jump"));
        GD.Print($"  move     who       brain's tap {M(tapped.Rise)} m · opted-in pad's tap {M(low.Rise)} m · the key tapped {M(key.Rise)} m, held {M(keyHeld.Rise)} m");
        await Strike(stage);
    }

    private async Task ProbeAirJump()
    {
        Node2D stage = BuildStage();
        Fighter f = await Spawn(stage, Units.Px(40f), FloorY, hand: true);
        f.Body.SetExtraJumps("check.air", 1);
        float share = _file.JumpTapHeightShare;

        float[] rose = new float[2];
        for (int i = 0; i < 2; i++)
        {
            bool tap = i == 0;
            f.Pad.Hold(ControlAction.Jump);
            await Ticks(1);
            // To the top of the ground jump, held all the way; then let go and press again in the air.
            float last = f.Body.Feet.Y;
            bool atTop = false;
            for (int t = 0; t < 60 && !atTop; t++)
            {
                await Ticks(1);
                atTop = f.Body.Feet.Y >= last;
                last = f.Body.Feet.Y;
            }
            f.Pad.Hold(ControlAction.Jump, false);
            await Ticks(2);
            Expect(atTop && !f.Body.IsOnFloor() && f.Body.JumpsRemaining >= 1,
                $"air jump: the body is at the top of a ground jump with a jump in hand (the probe's premise; {f.Body.JumpsRemaining} left)");
            float from = f.Body.Feet.Y, top = from;
            int spent = f.Body.JumpsRemaining;
            if (tap) f.Pad.Tap(ControlAction.Jump); else f.Pad.Hold(ControlAction.Jump);
            bool landed = false;
            for (int t = 0; t < 200 && !landed; t++)
            {
                await Ticks(1);
                top = Mathf.Min(top, f.Body.Feet.Y);
                if (t == 1) Expect(f.Body.JumpsRemaining == spent - 1, "air jump: the press in the air spent a jump (the probe's premise)");
                landed = f.Body.IsOnFloor();
            }
            f.Pad.Hold(ControlAction.Jump, false);
            rose[i] = from - top;
            await Ticks(24);
        }
        Expect(Mathf.Abs(rose[0] - share * ModelRise) < Near,
            $"air jump: a tapped air jump must top out at {share:0.##} of a whole jump above where it was pressed ({M(share * ModelRise)} m) — it rose {M(rose[0])} m");
        Expect(Mathf.Abs(rose[1] - ModelRise) < Near, $"air jump: a held air jump must be a whole jump ({M(ModelRise)} m) — it rose {M(rose[1])} m");
        GD.Print($"  move     air jump  tapped {M(rose[0])} m ({rose[0] / ModelRise:0.000}) · held {M(rose[1])} m, above where it was pressed");
        await Strike(stage);
    }

    /// <summary>A jump launched inside a soft volume stays what it was: in water, where tapping is
    /// how a swimmer climbs, and in a volume a body does not swim in (a kit's: Cleopastar's star).</summary>
    private async Task ProbeStroke()
    {
        var lines = new List<string>();
        foreach ((bool swum, string what) in new[] { (true, "water"), (false, "a volume that is not swum in") })
        {
            float[] rose = new float[2];
            bool cut = false;
            for (int i = 0; i < 2; i++)
            {
                Node2D stage = BuildStage();
                Vector2 pool = new(Units.Px(40f), FloorY - Units.Px(10f));
                var volume = new SoftVolume { Position = pool, StagnationIndex = 0.55f, GravityScale = 0.35f, SinkSpeed = Units.Px(3f), Drag = 5f, Swimmable = swum };
                volume.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(Units.Px(14f), Units.Px(20f)) } });
                stage.AddChild(volume);
                Fighter f = await Spawn(stage, Units.Px(40f), FloorY, hand: i == 0);
                f.Body.SetExtraJumps("check.stroke", 1);     // a body that does not swim keeps no jump past its coyote time
                f.Body.GlobalPosition = pool;               // into the middle of it
                await Ticks(20);
                Expect(!f.Body.IsOnFloor() && f.Body.JumpsRemaining >= 1, $"stroke: the body is adrift in {what} with a jump in hand (the probe's premise)");
                float from = f.Body.GlobalPosition.Y, top = from;
                f.Pad.Tap(ControlAction.Jump);
                for (int t = 0; t < 30; t++)
                {
                    await Ticks(1);
                    top = Mathf.Min(top, f.Body.GlobalPosition.Y);
                    cut |= f.Body.JumpCutShort;
                }
                rose[i] = from - top;
                await Strike(stage);
            }
            Expect(rose[1] > Units.Px(1f), $"stroke: a tap in {what} lifts the body (the probe's premise; {M(rose[1])} m)");
            Expect(Mathf.Abs(rose[0] - rose[1]) < 1f && !cut,
                $"stroke: a jump tapped in {what} must stay as it was — a hand whose releases count rose {M(rose[0])} m, a brain's {M(rose[1])} m" + (cut ? " (cut short)" : ""));
            lines.Add($"in {what} {M(rose[0])} m (a brain's: {M(rose[1])} m)");
        }
        GD.Print("  move     stroke    a tap lifts " + string.Join(" · ", lines));
    }

    // ── tolerance: a lip in the ground ────────────────────────────────────

    private sealed class Crossing
    {
        public bool Passed;         // the whole body got beyond the lip's face
        public float FeetBeyond;    // where its feet were on the first tick beyond, px (y)
        public int Steps;           // lips it was lifted over on the way
        public float SlowestTick;   // its least advance in one tick from full speed to beyond the face, px
        public float StartTick;     // its advance per tick as it came to the lip, px
        public float StoppedAt;     // where its leading edge ended, px (x)
        public bool Blocked;        // it says a wall stopped it
    }

    /// <summary>Sends the fighter right, at a run (Right held) or in a dash (a 30 m/s shove along
    /// the floor), at something whose face is at <paramref name="faceX"/>, for at most
    /// <paramref name="limit"/> ticks.</summary>
    private async Task<Crossing> Cross(Fighter f, float faceX, bool dash, int limit = 150)
    {
        var c = new Crossing { SlowestTick = float.MaxValue };
        CharacterController body = f.Body;
        int steps = body.LipsSteppedOver;
        if (dash) body.AddImpulse(new Vector2(Units.Px(30f), 0f));
        else f.Pad.Hold(ControlAction.MoveRight);
        float last = body.GlobalPosition.X;
        bool atSpeed = false;
        for (int t = 0; t < limit; t++)
        {
            await Ticks(1);
            float x = body.GlobalPosition.X, dx = x - last;
            last = x;
            if (!atSpeed && f.Right > faceX - Units.Px(1f)) { atSpeed = true; c.StartTick = dx; }
            if (atSpeed && !c.Passed) c.SlowestTick = Mathf.Min(c.SlowestTick, dx);
            if (!c.Passed && f.Left > faceX + 2f)
            {
                c.Passed = true;
                c.FeetBeyond = body.Feet.Y;
                break;
            }
        }
        c.Steps = body.LipsSteppedOver - steps;
        c.StoppedAt = f.Right;
        c.Blocked = body.BlockedByWall;
        f.Pad.Hold(ControlAction.MoveRight, false);
        return c;
    }

    private async Task ProbeLip()
    {
        float tolerance = Units.Px(_file.LipToleranceM);
        float faceX = Units.Px(20f);
        var lines = new List<string>();

        // (height of the lip, in a dash, must pass)
        (float H, bool Dash, bool Pass, string What)[] cases =
        {
            (Units.Px(0.1f), false, true, "a 0.1 m lip at a run"),
            (tolerance, false, true, "a lip of exactly the tolerance at a run"),
            (tolerance + Units.Px(1f / 32f), false, false, "a lip a thirty-second of a metre over the tolerance at a run"),
            (Units.Px(0.1f), true, true, "a 0.1 m lip in a dash"),
            (tolerance + Units.Px(1f / 32f), true, false, "a lip a thirty-second of a metre over the tolerance in a dash"),
            (Units.Px(3f), false, false, "a 3 m wall at a run"),
            (Units.Px(3f), true, false, "a 3 m wall in a dash"),
        };
        foreach ((float h, bool dash, bool pass, string what) in cases)
        {
            Node2D stage = BuildStage();
            AddBox(stage, new Rect2(faceX, FloorY - h, Units.Px(30f), h));
            Fighter f = await Spawn(stage, faceX - Units.Px(dash ? 3f : 5f), FloorY, hand: false);
            Crossing c = await Cross(f, faceX, dash);
            if (pass)
            {
                Expect(c.Passed, $"lip: {what} must not stop the body — it stopped with its leading edge {M(faceX - c.StoppedAt)} m short of it");
                Expect(c.Steps == 1, $"lip: {what} must be stepped over once ({c.Steps} steps)");
                Expect(!c.Passed || Mathf.Abs(c.FeetBeyond - (FloorY - h)) < 1.5f,
                    $"lip: beyond {what} the body must stand on it — its feet were {c.FeetBeyond - (FloorY - h):0.0} px off its top");
                Expect(!c.Passed || c.SlowestTick > 0.6f * c.StartTick,
                    $"lip: {what} must not cost the body its speed — its slowest tick covered {c.SlowestTick:0.0} px, it came at {c.StartTick:0.0} px a tick");
            }
            else
            {
                Expect(!c.Passed && c.StoppedAt < faceX + 1f,
                    $"lip: {what} must stop the body — " + (c.Passed ? "it passed" : $"its leading edge got {c.StoppedAt - faceX:0.0} px past the face"));
                Expect(c.Steps == 0, $"lip: {what} must not be stepped over ({c.Steps} steps)");
                Expect(c.Blocked || dash, $"lip: stopped by {what}, the body must say a wall blocks it");
            }
            lines.Add($"{M(h)} m {(dash ? "dash" : "run")} {(c.Passed ? "over" : "stopped")}");
            await Strike(stage);
        }
        GD.Print("  move     lip       " + string.Join(" · ", lines) + $"   (tolerance {_file.LipToleranceM} m)");
    }

    /// <summary>The owner's case: a slope whose top joins the level ground a few pixels low.</summary>
    private async Task ProbeSlopeLip()
    {
        var lines = new List<string>();
        foreach ((float bump, bool pass) in new[] { (Units.Px(1f / 16f), true), (Units.Px(_file.LipToleranceM) + Units.Px(1f / 16f), false) })
        {
            Node2D stage = BuildStage();
            Vector2 foot = new(Units.Px(20f), FloorY), top = new(Units.Px(28f), FloorY - Units.Px(4f));   // one up in two along
            AddRamp(stage, foot, top);
            AddBox(stage, new Rect2(top.X, top.Y - bump, Units.Px(20f), Units.Px(4f) + bump));              // level ground, its edge `bump` above the slope's top
            Fighter f = await Spawn(stage, foot.X - Units.Px(3f), FloorY, hand: false);
            Crossing c = await Cross(f, top.X, dash: false, limit: 240);
            string what = $"a {M(bump)} m bump where a slope meets level ground";
            if (pass)
            {
                Expect(c.Passed && c.Steps >= 1, $"slope: {what} must not stop a body running up — " +
                    (c.Passed ? $"it got by without a step ({c.Steps})" : $"it stopped {M(top.X - c.StoppedAt)} m short of the top"));
                Expect(!c.Passed || Mathf.Abs(c.FeetBeyond - (top.Y - bump)) < 1.5f, $"slope: past the bump the body must stand on the level ground ({c.FeetBeyond - (top.Y - bump):0.0} px off)");
            }
            else
            {
                Expect(!c.Passed && c.Steps == 0, $"slope: {what} must stop a body running up (it takes a jump) — " + (c.Passed ? "it passed" : $"{c.Steps} steps"));
            }
            lines.Add($"{M(bump)} m bump {(c.Passed ? "run over" : "stops")}");
            await Strike(stage);
        }
        GD.Print("  move     slope     at the top of a 1:2 slope: " + string.Join(" · ", lines));
    }

    /// <summary>The same forgiveness in the air: a jump that comes a few pixels short of a ledge.</summary>
    private async Task ProbeLedge()
    {
        var lines = new List<string>();
        float tolerance = Units.Px(_file.LipToleranceM);
        foreach ((float shortBy, bool pass) in new[] { (tolerance * 0.5f, true), (tolerance + Units.Px(1f / 16f), false) })
        {
            Node2D stage = BuildStage();
            float faceX = Units.Px(40f), ledgeTop = FloorY - ModelRise - shortBy;
            AddBox(stage, new Rect2(faceX, ledgeTop, Units.Px(10f), FloorY - ledgeTop));
            Fighter f = await Spawn(stage, faceX - Units.Px(2f), FloorY, hand: false);
            int steps = f.Body.LipsSteppedOver;
            f.Pad.Hold(ControlAction.MoveRight);
            await Ticks(20);                                 // against the face
            f.Pad.Tap(ControlAction.Jump);
            await Ticks(4);
            await Until(() => f.Body.IsOnFloor(), 120);
            await Ticks(4);
            bool onLedge = f.Body.IsOnFloor() && Mathf.Abs(f.Body.Feet.Y - ledgeTop) < 1.5f && f.Right > faceX + 1f;
            int stepped = f.Body.LipsSteppedOver - steps;
            string what = $"a ledge {M(shortBy)} m above the top of a jump";
            if (pass) Expect(onLedge && stepped == 1, $"ledge: {what} must be reached — " + (onLedge ? $"{stepped} steps" : $"the body ended with its feet {M(FloorY - f.Body.Feet.Y)} m up"));
            else Expect(!onLedge && stepped == 0 && Mathf.Abs(f.Body.Feet.Y - FloorY) < 1.5f, $"ledge: {what} must not be reached — " + (onLedge ? "the body stands on it" : $"{stepped} steps"));
            lines.Add($"{M(shortBy)} m short {(onLedge ? "reached" : "not reached")}");
            f.Pad.Hold(ControlAction.MoveRight, false);
            await Strike(stage);
        }
        GD.Print("  move     ledge     a jump that tops out " + string.Join(" · ", lines));
    }

    // ── tolerance: a ceiling corner ───────────────────────────────────────

    private async Task ProbeCorner()
    {
        float tolerance = Units.Px(_file.CeilingCornerToleranceM);
        float headroom = Units.Px(1.5f);
        var lines = new List<string>();

        // (how far the ceiling covers the body, which side it is on, a wall this close on the other side or 0, must pass)
        (float Over, float Side, float WallGap, bool Pass, string What)[] cases =
        {
            (Units.Px(0.15f), -1f, 0f, true, "a ceiling corner 0.15 m over the body's left"),
            (Units.Px(0.15f), 1f, 0f, true, "a ceiling corner 0.15 m over the body's right"),
            (tolerance, -1f, 0f, true, "a ceiling corner exactly the tolerance over the body"),
            (tolerance + Units.Px(1f / 32f), -1f, 0f, false, "a ceiling corner a thirty-second of a metre past the tolerance"),
            (Units.Px(0.75f), -1f, 0f, false, "a ceiling over half the body"),
            (Units.Px(0.15f), -1f, Units.Px(1f / 16f), false, "a ceiling corner 0.15 m over the body with a wall 0.06 m from its other side"),
        };
        foreach ((float over, float side, float wallGap, bool pass, string what) in cases)
        {
            Node2D stage = BuildStage();
            float x = Units.Px(40f);
            Fighter f = await Spawn(stage, x, FloorY, hand: false);
            x = f.Body.GlobalPosition.X;
            float under = FloorY - f.Height - headroom;                      // the ceiling's underside
            float edge = side < 0f ? f.Left + over : f.Right - over;         // its corner
            AddBox(stage, side < 0f ? new Rect2(edge - Units.Px(6f), under - Units.Px(1f), Units.Px(6f), Units.Px(1f))
                                    : new Rect2(edge, under - Units.Px(1f), Units.Px(6f), Units.Px(1f)));
            if (wallGap > 0f)
                AddBox(stage, side < 0f ? new Rect2(f.Right + wallGap, FloorY - Units.Px(12f), Units.Px(1f), Units.Px(12f))
                                        : new Rect2(f.Left - wallGap - Units.Px(1f), FloorY - Units.Px(12f), Units.Px(1f), Units.Px(12f)));
            await Ticks(3);
            int passed = f.Body.CeilingCornersPassed;
            Jump j = await JumpOnce(f, 0, tap: true);
            int corners = f.Body.CeilingCornersPassed - passed;
            float moved = f.Body.GlobalPosition.X - x;
            if (pass)
            {
                Expect(j.Rise > ModelRise - Near, $"corner: {what} must not end the jump — it rose {M(j.Rise)} m of {M(ModelRise)} m");
                Expect(corners == 1, $"corner: {what} must be passed once ({corners})");
                Expect(moved * -side > over - 0.5f && moved * -side < over + 1f,
                    $"corner: past {what} the body must have moved aside by that overlap ({over:0.0} px), away from it — it moved {moved * -side:0.0} px");
            }
            else
            {
                Expect(Mathf.Abs(j.Rise - headroom) < Units.Px(1f / 32f), $"corner: {what} must end the rise at the ceiling ({M(headroom)} m) — it rose {M(j.Rise)} m");
                Expect(corners == 0 && Mathf.Abs(moved) < 0.5f, $"corner: under {what} the body must not be moved aside ({corners} passed, moved {moved:0.0} px)");
            }
            lines.Add($"{M(over)} m {(side < 0f ? "left" : "right")}{(wallGap > 0f ? " walled" : "")} {(corners > 0 ? $"passed ({Mathf.Abs(moved):0.0} px aside)" : "stops")}");
            await Strike(stage);
        }
        GD.Print("  move     corner    " + string.Join(" · ", lines) + $"   (tolerance {_file.CeilingCornerToleranceM} m)");
    }

    // ── a one-way platform keeps its two rules ────────────────────────────

    private async Task ProbeOneWay()
    {
        // From below: a platform whose end covers the body like a clipped ceiling corner is no ceiling.
        Node2D stage = BuildStage();
        Fighter f = await Spawn(stage, Units.Px(40f), FloorY, hand: false);
        float x = f.Body.GlobalPosition.X, top = FloorY - Units.Px(4f);
        AddBox(stage, new Rect2(f.Left + Units.Px(0.15f) - Units.Px(6f), top, Units.Px(6f), Units.Px(0.25f)), oneWay: true);
        await Ticks(3);
        int corners = f.Body.CeilingCornersPassed, steps = f.Body.LipsSteppedOver;
        Jump j = await JumpOnce(f, 0, tap: true);
        Expect(j.Rise > ModelRise - Near, $"one-way: a body must still rise through a one-way platform from below — it rose {M(j.Rise)} m of {M(ModelRise)} m");
        Expect(f.Body.CeilingCornersPassed == corners && Mathf.Abs(f.Body.GlobalPosition.X - x) < 0.5f,
            $"one-way: a one-way platform is no ceiling: its end must not move a rising body aside (moved {f.Body.GlobalPosition.X - x:0.0} px)");
        Expect(f.Body.IsOnFloor() && Mathf.Abs(f.Body.Feet.Y - top) < 1.5f,
            $"one-way: coming down, the body must land on the platform's end and be held — its feet are {M(FloorY - f.Body.Feet.Y)} m up, the platform is {M(FloorY - top)} m up");
        await Ticks(40);
        Expect(Mathf.Abs(f.Body.Feet.Y - top) < 1.5f, "one-way: the platform must go on holding the body");
        await Strike(stage);

        // From above: a lip lying on a platform is stepped over, and the platform still holds, before and after.
        stage = BuildStage();
        top = FloorY - Units.Px(3f);
        float lip = Units.Px(0.1f), lipX = Units.Px(34f);
        AddBox(stage, new Rect2(Units.Px(24f), top, Units.Px(24f), Units.Px(0.25f)), oneWay: true);
        AddBox(stage, new Rect2(lipX, top - lip, Units.Px(2f), lip));
        f = await Spawn(stage, Units.Px(29f), top, hand: false);
        Expect(Mathf.Abs(f.Body.Feet.Y - top) < 1.5f, "one-way: the body stands on the platform (the probe's premise)");
        steps = f.Body.LipsSteppedOver;
        f.Pad.Hold(ControlAction.MoveRight);
        float lowest = f.Body.Feet.Y;
        bool beyond = false;
        for (int t = 0; t < 200 && !beyond; t++)
        {
            await Ticks(1);
            lowest = Mathf.Max(lowest, f.Body.Feet.Y);
            beyond = f.Left > lipX + Units.Px(2f) + Units.Px(1f);
        }
        f.Pad.Hold(ControlAction.MoveRight, false);
        await Ticks(20);
        lowest = Mathf.Max(lowest, f.Body.Feet.Y);
        Expect(beyond && f.Body.LipsSteppedOver - steps == 1, $"one-way: a lip lying on a platform must be stepped over ({f.Body.LipsSteppedOver - steps} steps" + (beyond ? ")" : ", and the body did not get past it)"));
        Expect(lowest < top + 1.5f && Mathf.Abs(f.Body.Feet.Y - top) < 1.5f,
            $"one-way: stepping over a lip must never put the body down through the platform — its feet got {lowest - top:0.0} px below its top");
        GD.Print($"  move     one-way   rises through from below ({M(j.Rise)} m, not moved aside) and lands on it · a lip on it is stepped over and it still holds");
        await Strike(stage);
    }
}
