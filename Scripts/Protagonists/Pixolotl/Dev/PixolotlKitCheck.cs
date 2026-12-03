namespace Fableland.Protagonists.Dev;

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Fableland.Data;
using Fableland.Missions;
using Godot;

/// <summary>
/// Pixolotl's v0.15 kit on the real body, each rule on a stage of its own (40-QA.md §2):
///
///     Godot --headless --path . res://Scenes/Dev/PixolotlKitCheck.tscn      # exit 0 = clean
///
/// - <b>speed</b>: she walks at 7 m/s.
/// - <b>platform</b>: a volley under a one-way platform — every bubble lives, two rise through it.
/// - <b>wall</b>: a volley beside solid ground — the two bubbles that reach it pop there, once
///   each, and say so (<c>pixolotl / ba.bubble.pop</c>, tag <c>terrain</c>).
/// - <b>reach</b>: a foe whose top passes 0.75 m under a level bubble — outside the drawn bubble
///   (0.45 m), inside its foe trigger (1 m) — is hit once, by a ranged hit named
///   <c>pixolotl / ba.bubble</c>.
/// - <b>arrival</b> (the owner's, 2026-12-02 and -03): switched in, she wears a bubble that
///   soaks 75 % of what would reach her HP, falling in a straight line to 0 over 3 s; an
///   ordinary hit and a shove leave it up; the first crowd control — a stun of 0.3 s or more,
///   a trap, a silence — does not land: the bubble takes it and bursts for a bubble's 20 on
///   the foe it touches, not the one 6 m away, and the next one lands; left alone it bursts
///   the same way at the end of its 3 s.
/// - <b>float</b>: her jump still peaks at 8 m, but she floats down (about 0.75 s instead of
///   0.5); holding Down she drops at full gravity; on the ground her sprite hovers.
/// - <b>ult</b> (the owner's design, 2026-12-02): with less than a full ring the press does
///   nothing; with it, the ring is spent and a bubble grows for 1.5 s, following her; as it
///   forms, foes within 8 m (counting their hit circles) take 20 and are held — one 11 m away
///   is not — and she gets back half of what the last 3 s cost her; their HP is then held (a
///   blow is banked and lands at the release) while the tape winds them back. Things that
///   move are the boss check's (<c>ProbeTheTape</c>, part 6).
///
/// In a window with <c>-- --shots=/abs/dir</c> it saves a picture of each stage at the moments
/// that show it (<c>stage_NN.png</c>), under a camera of its own: the captures in
/// <c>Docs/_handoff/pixo/</c> are made this way.
/// </summary>
public partial class PixolotlKitCheck : Node2D
{
    private const string ScenePath = "res://Scenes/Pixolotl.tscn";
    private const string DummyScene = "res://Scenes/Missions/DestroyObjective.tscn";
    private const int HeadlessSpeedUp = 6;

    private readonly List<string> _problems = new();
    private readonly List<VirtualPad> _pads = new();
    private readonly List<Cue> _cues = new();
    private readonly List<HitCue> _hits = new();
    private int _checks;
    private string _shots;
    private Camera2D _eye;
    private Node2D _stage;

    private static float FloorY => Units.Px(10f);
    private static float M(float metres) => Units.Px(metres);

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    public override void _EnterTree()
    {
        CueBus.Raised += OnCue;
        CueBus.HitLanded += OnHit;
    }

    public override void _ExitTree()
    {
        CueBus.Raised -= OnCue;
        CueBus.HitLanded -= OnHit;
    }

    private void OnCue(Cue cue) => _cues.Add(cue);
    private void OnHit(HitCue hit) => _hits.Add(hit);

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
        bool headless = DisplayServer.GetName() == "headless";
        if (headless) _shots = null;
        if (_shots != null)
        {
            Directory.CreateDirectory(_shots);
            RenderingServer.SetDefaultClearColor(new Color(0.16f, 0.17f, 0.22f));
            _eye = new Camera2D { Zoom = Units.ViewZoomVector * 1.6f };
            AddChild(_eye);
        }

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        if (headless)
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * HeadlessSpeedUp;
            Engine.TimeScale = HeadlessSpeedUp;
        }
        try
        {
            await ProbeSpeed();
            await ProbePlatform();
            await ProbeWall();
            await ProbeReach();
            await ProbeArrival();
            await ProbeFloat();
            await ProbeUlt();
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"PixolotlKitCheck: OK ({_checks} checks)"
            : $"PixolotlKitCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------- movement

    private async Task ProbeSpeed()
    {
        await NewStage();
        Floor(0f, 80f);
        (Pixolotl her, VirtualPad pad) = await Spawn(new Vector2(M(10f), FloorY - M(1f)));
        Expect(Mathf.IsEqualApprox(her.MoveSpeed, M(7f)), $"speed: her move speed is {her.MoveSpeed / M(1f):0.##} m/s, not 7");
        pad.Hold(ControlAction.MoveRight);
        await Ticks(90);
        float vx = her.Velocity.X / M(1f);
        Expect(Mathf.Abs(vx - 7f) < 0.05f, $"speed: walking right she moves at {vx:0.##} m/s, not 7");
        pad.ReleaseAll();
        Retire(her, pad);
    }

    // ---------------------------------------------------------------- bubbles

    /// <summary>A volley under a one-way platform 2.5 m above her fire point: nothing pops, and
    /// the two steep bubbles (65° and 115°) are above it 1.2 s later.</summary>
    private async Task ProbePlatform()
    {
        await NewStage();
        Floor(0f, 80f);
        Vector2 at = new(M(40f), FloorY - M(1f));
        float fireY = at.Y - M(0.625f);
        float platformY = fireY - M(2.5f);
        Platform(at.X - M(4f), platformY, M(8f));
        (Pixolotl her, VirtualPad pad) = await Spawn(at);
        Look(at + new Vector2(0f, -M(3f)));
        int pops = CountPops("terrain");
        pad.Tap(ControlAction.Attack);
        await Ticks(30);
        await Shot("platform_00");
        await Ticks(42);
        await Shot("platform_01");
        List<PixolotlBubble> live = LiveBubbles();
        int above = 0;
        foreach (PixolotlBubble bubble in live)
            if (bubble.GlobalPosition.Y < platformY - bubble.VisualDiameterPx * 0.5f
                && Mathf.Abs(bubble.GlobalPosition.X - at.X) < M(4f)) above++;   // over the platform, not beside it
        Expect(live.Count == 6, $"platform: {live.Count} of the volley's 6 bubbles are alive 1.2 s after it");
        Expect(above == 2, $"platform: {above} bubbles rose through the one-way platform, not 2");
        Expect(CountPops("terrain") == pops, "platform: a bubble popped on the platform");
        await Ticks(60);
        await Shot("platform_02");
        Retire(her, pad);
    }

    /// <summary>A volley beside a 3 m solid wall 3 m to her left: the level and the 155° bubble
    /// pop there; the other four fly on.</summary>
    private async Task ProbeWall()
    {
        await NewStage();
        Floor(0f, 80f);
        Vector2 at = new(M(40f), FloorY - M(1f));
        Block(new Rect2(at.X - M(4f), FloorY - M(5f), M(1f), M(5f)));
        (Pixolotl her, VirtualPad pad) = await Spawn(at);
        Look(at + new Vector2(-M(1f), -M(2f)));
        int before = CountPops("terrain");
        pad.Tap(ControlAction.Attack);
        await Ticks(34);
        await Shot("wall_00");
        await Ticks(26);
        await Shot("wall_01");
        int popped = CountPops("terrain") - before;
        Expect(popped == 2, $"wall: {popped} bubbles popped on the wall, not 2");
        Expect(LiveBubbles().Count == 4, $"wall: {LiveBubbles().Count} bubbles fly on, not 4");
        bool sized = true;
        foreach (Cue cue in _cues)
            if (cue.Action == "ba.bubble.pop" && cue.Tag == "terrain")
                sized &= cue.Owner == "pixolotl" && cue.OwnerClass == CueOwners.Projectile
                         && Mathf.IsEqualApprox(cue.Size, Units.Px(PixolotlNumbers.File.Shots.Bubble.VisualDiameterM) * 0.5f);
        Expect(sized, "wall: a pop cue is not pixolotl / projectile on the bubble's drawn radius");
        Retire(her, pad);
    }

    /// <summary>She stands on a 0.5 m step; a dummy on the floor 6 m right of her has its top
    /// 0.75 m under the level bubble's path. It is hit once — by the bubble's reach, not by its
    /// picture.</summary>
    private async Task ProbeReach()
    {
        await NewStage();
        Floor(0f, 80f);
        Vector2 at = new(M(40f), FloorY - M(0.5f) - M(1f));
        Block(new Rect2(at.X - M(3f), FloorY - M(0.5f), M(6f), M(0.5f)));
        var dummy = ResourceLoader.Load<PackedScene>(DummyScene).Instantiate<DestroyObjective>();
        _stage.AddChild(dummy);
        dummy.GlobalPosition = new Vector2(at.X + M(6f), FloorY - M(0.6875f));
        dummy.OverrideMaxHp(100000f);
        (Pixolotl her, VirtualPad pad) = await Spawn(at);
        PixolotlNumbers def = her.Numbers;
        Look(at + new Vector2(M(3f), -M(1f)));
        await Ticks(20);
        float pathY = at.Y - M(0.625f);
        float top = dummy.GlobalPosition.Y - M(0.6875f);
        float gap = (top - pathY) / M(1f);
        Expect(gap > def.Shots.Bubble.VisualDiameterM * 0.5f && gap < def.Shots.Bubble.FoeDiameterM * 0.5f,
            $"reach: the stage is wrong — the dummy's top is {gap:0.##} m under the path");
        int hits = _hits.Count;
        float hp = dummy.CurrentHp;
        pad.Tap(ControlAction.Attack);
        await Ticks(50);
        await Shot("reach_00");
        await Ticks(30);
        int landed = 0;
        bool named = true;
        for (int i = hits; i < _hits.Count; i++)
        {
            if (!ReferenceEquals(_hits[i].Victim, dummy)) continue;
            landed++;
            named &= _hits[i].AttackOwner == "pixolotl" && _hits[i].AttackAction == "ba.bubble" && _hits[i].Ranged;
        }
        Expect(landed == 1, $"reach: the dummy was hit {landed} times by the volley, not once");
        Expect(named, "reach: the bubble's hit is not a ranged pixolotl / ba.bubble");
        Expect(Mathf.IsEqualApprox(hp - dummy.CurrentHp, def.Shots.Bubble.Damage),
            $"reach: the dummy lost {hp - dummy.CurrentHp:0.#} HP, not {def.Shots.Bubble.Damage}");
        Retire(her, pad);
    }

    // ---------------------------------------------------------------- arrival

    /// <summary>Her Tab arrival (the owner, 2026-12-02 and -03): a bubble that soaks 75 % of a
    /// blow as it forms and nothing after 3 s; it takes the first crowd control — a real stun,
    /// a trap or a silence, never an ordinary hit or a shove — which does not land, and bursts
    /// for a bubble's 20; left alone it bursts the same way at the end of its 3 s.</summary>
    private async Task ProbeArrival()
    {
        await NewStage();
        Floor(0f, 80f);
        Vector2 at = new(M(40f), FloorY - M(1f));
        DestroyObjective near = Dummy(new Vector2(at.X + M(1.8f), FloorY - M(0.6875f)));
        DestroyObjective far = Dummy(new Vector2(at.X + M(6f), FloorY - M(0.6875f)));
        (Pixolotl her, VirtualPad pad) = await Spawn(at);
        Look(at + new Vector2(M(1.5f), -M(1f)));
        PixolotlNumbers def = PixolotlNumbers.File;
        int cues = _cues.Count;
        her.NotifySwitchedIn();
        await Ticks(6);
        await Shot("arrival_00");
        Expect(her.ArrivalBubbleUp, "arrival: no bubble round her after a switch-in");
        Expect(Raised("arrival", cues) == 1, "arrival: the arrival cue was not raised once");

        // As it forms: three quarters of a blow soaked. An ordinary hit (its flinch is 0.2 s)
        // and a shove do not burst it.
        float soak = her.ArrivalSoak;
        Expect(soak > 0.70f && soak <= def.Arrival.SoakStartShare, $"arrival: just formed, the bubble soaks {soak:P0}, not about {def.Arrival.SoakStartShare:P0}");
        float hp = her.CurrentHP;
        her.TakeHit(new HitInfo(40f, Vector2.Zero), at + new Vector2(-M(1f), 0f));
        float lost = hp - her.CurrentHP;
        Expect(Mathf.Abs(lost - 40f * (1f - soak)) < 0.6f, $"arrival: a 40 blow took {lost:0.#} HP through a bubble soaking {soak:P0}, not {40f * (1f - soak):0.#}");
        await Frames(3);
        Expect(her.ArrivalBubbleUp && Raised("arrival.pop", cues) == 0, "arrival: an ordinary hit burst the bubble");

        // Half-way: half the soak.
        await Until(() => her.ArrivalSoak <= def.Arrival.SoakStartShare * 0.5f, 240);
        soak = her.ArrivalSoak;
        await Shot("arrival_01");
        Expect(Mathf.Abs(soak - def.Arrival.SoakStartShare * 0.5f) < 0.03f, $"arrival: half-way through, the bubble soaks {soak:P0}, not {def.Arrival.SoakStartShare * 0.5f:P0}");
        hp = her.CurrentHP;
        her.TakeHit(new HitInfo(40f, new Vector2(M(6f), -M(3f))), at + new Vector2(-M(1f), 0f));     // a shove
        lost = hp - her.CurrentHP;
        Expect(Mathf.Abs(lost - 40f * (1f - soak)) < 0.8f, $"arrival: half-way, a 40 blow took {lost:0.#} HP, not {40f * (1f - soak):0.#}");
        await Frames(3);
        Expect(her.ArrivalBubbleUp && Raised("arrival.pop", cues) == 0, "arrival: a shove burst the bubble — a shove is not crowd control");

        // Crowd control: a real stun. The bubble takes it — the stun does not land, the hit's
        // damage does (soaked) — and bursts for a bubble's damage on what it touches.
        await Ticks(55);                                   // her i-frames after the shove
        float nearHp = near.CurrentHp, farHp = far.CurrentHp;
        soak = her.ArrivalSoak;
        hp = her.CurrentHP;
        her.TakeHit(new HitInfo(10f, Vector2.Zero, 0.5f), at + new Vector2(-M(1f), 0f));
        lost = hp - her.CurrentHP;
        Expect(!her.ArrivalBubbleUp && her.ArrivalSoak == 0f, "arrival: a 0.5 s stun did not spend the bubble at once");
        Expect((her.FeedbackState & FeedbackState.Stunned) == 0, "arrival: the stun landed on her — the bubble takes the first crowd control (the owner, 2026-12-03)");
        Expect(soak > 0.05f && Mathf.Abs(lost - 10f * (1f - soak)) < 0.3f, $"arrival: the stunning blow's own 10 must still land, soaked {soak:P0}: it took {lost:0.##} HP");
        await Frames(3);
        await Shot("arrival_02");
        Expect(RaisedTagged("arrival.pop", "cc", cues) == 1 && Raised("arrival.pop", cues) == 1, "arrival: the burst was not raised once, tagged cc");
        Expect(Mathf.IsEqualApprox(nearHp - near.CurrentHp, def.Arrival.PopDamage),
            $"arrival: the foe touching the bubble lost {nearHp - near.CurrentHp:0.#} HP, not {def.Arrival.PopDamage}");
        Expect(Mathf.IsEqualApprox(farHp, far.CurrentHp), "arrival: the burst reached a foe 6 m away");
        bool named = false;
        foreach (HitCue hit in _hits)
            named |= ReferenceEquals(hit.Victim, near) && hit.AttackOwner == "pixolotl" && hit.AttackAction == "arrival.pop" && hit.Ranged;
        Expect(named, "arrival: the burst's hit is not a ranged pixolotl / arrival.pop");
        // One crowd control only: the next stun lands, and nothing soaks its blow.
        await Ticks(40);
        hp = her.CurrentHP;
        her.TakeHit(new HitInfo(30f, Vector2.Zero, 0.5f), at);
        Expect(Mathf.Abs(hp - her.CurrentHP - 30f) < 0.01f, $"arrival: after the burst a 30 blow took {hp - her.CurrentHP:0.#} HP");
        Expect((her.FeedbackState & FeedbackState.Stunned) != 0, "arrival: with the bubble gone a 0.5 s stun must land — it takes one crowd control only");
        await Ticks(40);

        // A trap is crowd control too: taken, and the next one lands.
        cues = _cues.Count;
        her.NotifySwitchedIn();
        await Frames(2);
        her.ApplyTrapped(0.4f);
        Expect(!her.Trapped && !her.ArrivalBubbleUp, $"arrival: the bubble must take a trap (trapped {her.Trapped}, bubble still up {her.ArrivalBubbleUp})");
        await Frames(3);
        Expect(RaisedTagged("arrival.pop", "cc", cues) == 1, "arrival: taking a trap did not burst the bubble");
        her.ApplyTrapped(0.2f);
        Expect(her.Trapped, "arrival: with the bubble gone a trap must land");
        await Ticks(40);

        // And a silence.
        cues = _cues.Count;
        her.NotifySwitchedIn();
        await Frames(2);
        her.SetSilenced("kit-check", true);
        Expect(!her.Silenced && !her.ArrivalBubbleUp, $"arrival: the bubble must take a silence (silenced {her.Silenced}, bubble still up {her.ArrivalBubbleUp})");
        await Frames(3);
        Expect(RaisedTagged("arrival.pop", "cc", cues) == 1, "arrival: taking a silence did not burst the bubble");
        her.SetSilenced("kit-check", true);
        Expect(her.Silenced, "arrival: with the bubble gone a silence must land");
        her.SetSilenced("kit-check", false);

        // Left alone it bursts at the end of its 3 s, with the same 20 on what it touches.
        cues = _cues.Count;
        nearHp = near.CurrentHp;
        farHp = far.CurrentHp;
        her.NotifySwitchedIn();
        await Ticks(Mathf.CeilToInt(def.Arrival.BubbleSec * 60f) - 12);
        Expect(her.ArrivalBubbleUp && Raised("arrival.pop", cues) == 0, "arrival: an untouched bubble burst before its 3 s were over");
        await Ticks(20);
        await Frames(2);
        await Shot("arrival_03");
        Expect(!her.ArrivalBubbleUp && RaisedTagged("arrival.pop", "end", cues) == 1 && Raised("arrival.pop", cues) == 1,
            "arrival: an untouched bubble must burst once at the end of its time, tagged end (the owner, 2026-12-03)");
        Expect(Mathf.IsEqualApprox(nearHp - near.CurrentHp, def.Arrival.PopDamage) && Mathf.IsEqualApprox(farHp, far.CurrentHp),
            $"arrival: the end-of-time burst took {nearHp - near.CurrentHp:0.#} HP from the foe touching the bubble (a bubble's {def.Arrival.PopDamage:0}) and {farHp - far.CurrentHp:0.#} from the one 6 m away");
        Expect(her.ArrivalSoak == 0f, "arrival: with no bubble she still soaks damage");
        GD.Print($"  pixolotl arrival soak {def.Arrival.SoakStartShare:P0} → 0 over {def.Arrival.BubbleSec:0.#} s · takes one stun of {def.Arrival.CcStunSec:0.##} s or more, trap or silence and bursts · bursts at its end too · {def.Arrival.PopDamage:0} damage");
        Retire(her, pad);
    }

    // ---------------------------------------------------------------- float

    private async Task ProbeFloat()
    {
        await NewStage();
        Floor(0f, 80f);
        Vector2 at = new(M(40f), FloorY - M(1f));
        (Pixolotl her, VirtualPad pad) = await Spawn(at, settle: 40);
        Look(at + new Vector2(0f, -M(3f)));
        float lift = -her.GetNode<Sprite2D>("Sprite2D").Position.Y / M(1f);
        PixolotlNumbers def = PixolotlNumbers.File;
        Expect(lift >= def.Passive.Float.HoverHeightM - def.Passive.Float.HoverBobM - 0.01f && lift <= def.Passive.Float.HoverHeightM + def.Passive.Float.HoverBobM + 0.01f,
            $"float: standing, her sprite rides {lift:0.###} m over her feet, not {def.Passive.Float.HoverHeightM} ± {def.Passive.Float.HoverBobM}");
        var shadow = her.GetNodeOrNull<Polygon2D>("HoverShadow");
        Expect(shadow != null && shadow.Visible, "float: no shadow under her hover");
        await Shot("float_00");

        (float peak, float up, float down) = await Jump(her, pad, holdDown: false);
        Expect(Mathf.Abs(peak - 8f) < 0.35f, $"float: her jump peaks at {peak:0.##} m, not 8");
        Expect(Mathf.Abs(up - 0.5f) < 0.06f, $"float: she rises for {up:0.###} s, not 0.5");
        float expected = Mathf.Sqrt(2f * 8f / (64f * def.Passive.Float.FallGravityMult));
        Expect(Mathf.Abs(down - expected) < 0.1f, $"float: she comes down in {down:0.###} s, not {expected:0.###}");
        (_, _, float dropped) = await Jump(her, pad, holdDown: true);
        Expect(Mathf.Abs(dropped - 0.5f) < 0.08f, $"float: holding Down she comes down in {dropped:0.###} s, not 0.5");
        GD.Print($"  pixolotl float   peak {peak:0.##} m · up {up:0.###} s · down {down:0.###} s (Down held {dropped:0.###} s) · hover {lift:0.###} m");
        Retire(her, pad);
    }

    // ---------------------------------------------------------------- ult

    /// <summary>Her ultimate on standing targets (the owner's design, 2026-12-02): the cast and
    /// the bubble that follows her, who is caught, the catch's 20, her heal, the HP that is held
    /// while they are wound back, and the release. What it does to things that MOVE — walked
    /// back along their paths, HP wound down — is the boss check's (<c>ProbeTheTape</c>).</summary>
    private async Task ProbeUlt()
    {
        await NewStage();
        Floor(0f, 80f);
        Vector2 at = new(M(40f), FloorY - M(1f));
        (Pixolotl her, VirtualPad pad) = await Spawn(at);
        Look(at + new Vector2(M(1f), -M(1.5f)));
        if (_eye != null) _eye.Zoom = Units.ViewZoomVector * 0.9f;
        PixolotlNumbers def = PixolotlNumbers.File;
        RewindTimeline tape = RewindTimeline.Current;
        Expect(tape != null, "ult: her body did not make sure of the field's tape");

        // A tap is read in her next PROCESS frame, and under the headless speed-up one frame can
        // span several physics ticks: wait for frames, not ticks, before judging a press.
        pad.Tap(ControlAction.Ult);
        await Frames(3);
        Expect(GetTree().Root.FindChild("PixolotlTimeBubble", true, false) == null, "ult: an empty ring started the bubble");

        await Ticks(200);                                  // 3 s and more of tape behind her
        float hpWhole = her.CurrentHP;
        her.TakeHit(new HitInfo(60f, Vector2.Zero, 0f), at);     // no flinch: a press made while stunned is lost
        float hpHurt = her.CurrentHP;

        her.GainUltCharge(her.MaxUltCharge);
        int cues = _cues.Count, hits = _hits.Count;
        pad.Tap(ControlAction.Ult);
        await Frames(2);
        await Until(() => her.UltCharge == 0f, 60);
        var bubble = GetTree().Root.FindChild("PixolotlTimeBubble", true, false) as PixolotlTimeBubble;
        Expect(her.UltCharge == 0f, $"ult: the ring was not spent ({her.UltCharge:0} left)");
        Expect(Raised("ult.cast", cues) == 1, "ult: ult.cast was not raised once");
        Expect(her.GetNode<AnimationPlayer>("AnimationPlayer").AssignedAnimation == "super", "ult: she does not play her super clip");
        Expect(bubble != null && bubble.Stage == PixolotlTimeBubble.Phase.Casting, "ult: no bubble is being cast");
        if (bubble == null) { Retire(her, pad); return; }

        // She walks left during the cast and the bubble must land where she is THEN: the foes
        // are set out from where she has come to rest, however far that was — 3 m off, 8.5 m
        // off (its hit circle reaches inside 8 m) and 11 m off.
        pad.Hold(ControlAction.MoveLeft);
        await Ticks(12);
        pad.ReleaseAll();
        await Ticks(14);
        Vector2 lands = her.GlobalPosition;
        Expect(at.X - lands.X > M(0.5f), $"ult: she walked {(at.X - lands.X) / M(1f):0.##} m during the cast (the probe's premise)");
        DestroyObjective near = Dummy(new Vector2(lands.X + M(3f), FloorY - M(0.6875f)));
        DestroyObjective edge = Dummy(new Vector2(lands.X - M(8.5f), FloorY - M(0.6875f)));
        DestroyObjective far = Dummy(new Vector2(lands.X + M(11f), FloorY - M(0.6875f)));
        float nearHp = near.CurrentHp, edgeHp = edge.CurrentHp, farHp = far.CurrentHp;
        await Ticks(6);
        await Shot("ult_00");
        float grown = bubble.GrownRadius;
        Expect(bubble.GlobalPosition.DistanceTo(her.FeedbackCenter) < M(0.05f),
            $"ult: during the cast the bubble is {bubble.GlobalPosition.DistanceTo(her.FeedbackCenter) / M(1f):0.##} m off her — it must stay centred on her");
        Expect(grown > M(1f) && grown < bubble.Radius, $"ult: half a second in, the bubble is {grown / M(1f):0.#} m, between her body and {def.Ult.RadiusM} m");
        Expect(Mathf.IsEqualApprox(nearHp, near.CurrentHp), "ult: the cast hurt a foe before the bubble formed");

        await Until(() => bubble.Stage != PixolotlTimeBubble.Phase.Casting, 120);
        await Shot("ult_01");
        float cast = 0f;
        for (int i = cues; i < _cues.Count; i++) if (_cues[i].Owner == "pixolotl" && _cues[i].Action == "ult.cast") cast = _cues[i].Magnitude;
        Expect(Mathf.IsEqualApprox(cast, def.Ult.CastSec), $"ult: the cast says {cast:0.##} s, not {def.Ult.CastSec}");
        Expect(Raised("ult.catch", cues) == 1, "ult: ult.catch was not raised once when the bubble formed");
        foreach ((DestroyObjective dummy, float before, string name) in new[] { (near, nearHp, "the near foe"), (edge, edgeHp, "the foe at the edge") })
        {
            Expect(Mathf.IsEqualApprox(before - dummy.CurrentHp, def.Ult.CatchDamage), $"ult: the catch took {before - dummy.CurrentHp:0.#} HP from {name}, not {def.Ult.CatchDamage}");
            Expect(dummy.FindChild("PixolotlSeal", false, false) != null, $"ult: {name} wears no time bubble");
            Expect(!dummy.IsPhysicsProcessing() && tape != null && tape.IsWinding(dummy), $"ult: {name} is not held by the tape");
        }
        Expect(Mathf.IsEqualApprox(farHp, far.CurrentHp) && far.IsPhysicsProcessing() && far.FindChild("PixolotlSeal", false, false) == null,
            "ult: a foe 11 m away was caught");
        Expect(her.IsPhysicsProcessing() && !her.ControlsLocked, "ult: she is affected by her own ultimate");
        float healed = her.CurrentHP - hpHurt;
        Expect(Mathf.Abs(healed - def.Ult.HealShare * (hpWhole - hpHurt)) < 0.6f,
            $"ult: she lost {hpWhole - hpHurt:0.#} HP in the last 3 s and got {healed:0.#} back, not {def.Ult.HealShare:P0} of it");

        // The stun, then the rewind: their HP is held, and what lands meanwhile is banked.
        Expect(bubble.Stage == PixolotlTimeBubble.Phase.Caught && !near.HpHeld, "ult: through the 0.5 s stun their HP is not held yet");
        await Until(() => bubble.Stage == PixolotlTimeBubble.Phase.Rewinding, 60);
        await Ticks(10);
        await Shot("ult_02");
        Expect(near.HpHeld && edge.HpHeld && !far.HpHeld, "ult: the HP of what is wound back must be held");
        float held = near.CurrentHp;
        float dealt = near.TakeHit(new HitInfo(50f, Vector2.Zero).FromRanged("pixolotl", "ba.bubble"), at);
        Expect(dealt > 0f && Mathf.IsEqualApprox(near.CurrentHp, held) && Mathf.IsEqualApprox(near.HpBanked, -50f),
            $"ult: a 50 blow on held HP dealt {dealt:0.#}, moved the HP by {held - near.CurrentHp:0.#} and banked {near.HpBanked:0.#}");
        await Until(() => bubble.Stage == PixolotlTimeBubble.Phase.Over, 400);
        await Frames(2);
        await Shot("ult_03");
        Expect(Raised("ult.release", cues) == 1, "ult: ult.release was not raised once");
        Expect(Mathf.IsEqualApprox(held - near.CurrentHp, 50f) && !near.HpHeld,
            $"ult: when the rewind ended the banked 50 must land at once ({held - near.CurrentHp:0.#} landed)");
        foreach ((DestroyObjective dummy, string name) in new[] { (near, "the near foe"), (edge, "the foe at the edge") })
            Expect(dummy.IsPhysicsProcessing() && dummy.FindChild("PixolotlSeal", false, false) == null && tape != null && !tape.IsWinding(dummy),
                $"ult: {name} is still held after the release");
        int catches = 0;
        for (int i = hits; i < _hits.Count; i++)
            if (_hits[i].AttackOwner == "pixolotl" && _hits[i].Ranged && _hits[i].AttackAction == "ult.catch") catches++;
        Expect(catches == 2, $"ult: {catches} catch hits, not 2");
        await Ticks(40);
        Expect(GetTree().Root.FindChild("PixolotlTimeBubble", true, false) == null, "ult: the bubble's node outlived its fade");
        Retire(her, pad);
    }

    /// <summary>One ground jump: its peak above where she stood (m), and the seconds up and down.</summary>
    private async Task<(float Peak, float Up, float Down)> Jump(Pixolotl her, VirtualPad pad, bool holdDown)
    {
        await Ticks(10);
        float ground = her.GlobalPosition.Y;
        float top = ground;
        int ticks = 0, apex = 0;
        bool left = false;
        pad.Tap(ControlAction.Jump);
        for (; ticks < 240; ticks++)
        {
            await Ticks(1);
            if (her.GlobalPosition.Y < top) { top = her.GlobalPosition.Y; apex = ticks; }
            if (!her.IsOnFloor()) left = true;
            pad.Hold(ControlAction.MoveDown, holdDown && left && ticks > apex + 1 && apex > 0);
            if (left && her.IsOnFloor()) break;
        }
        pad.ReleaseAll();
        float tick = 1f / Engine.PhysicsTicksPerSecond * (float)Engine.TimeScale;
        return ((ground - top) / M(1f), (apex + 1) * tick, (ticks - apex) * tick);
    }

    // ---------------------------------------------------------------- stage and helpers

    private DestroyObjective Dummy(Vector2 at)
    {
        var dummy = ResourceLoader.Load<PackedScene>(DummyScene).Instantiate<DestroyObjective>();
        _stage.AddChild(dummy);
        dummy.GlobalPosition = at;
        dummy.OverrideMaxHp(100000f);
        return dummy;
    }

    private int Raised(string action, int from)
    {
        int count = 0;
        for (int i = from; i < _cues.Count; i++)
            if (_cues[i].Owner == "pixolotl" && _cues[i].Action == action) count++;
        return count;
    }

    private int RaisedTagged(string action, string tag, int from)
    {
        int count = 0;
        for (int i = from; i < _cues.Count; i++)
            if (_cues[i].Owner == "pixolotl" && _cues[i].Action == action && _cues[i].Tag == tag) count++;
        return count;
    }


    /// <summary>A clean stage. The bubbles of the last one are freed and GONE before she is made
    /// again: a body that enters adopts every bubble still in the group (a Tab switch keeps
    /// them), so one made in the same frame would adopt 18 bubbles about to be freed.</summary>
    private async Task NewStage()
    {
        foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble")) node.QueueFree();
        _stage?.QueueFree();
        await Ticks(2);
        _stage = new Node2D { Name = "Stage" };
        AddChild(_stage);
    }

    private void Floor(float fromM, float toM) =>
        Block(new Rect2(M(fromM), FloorY, M(toM - fromM), M(4f)));

    private void Block(Rect2 rect)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
        body.AddChild(Slab(new Rect2(-rect.Size * 0.5f, rect.Size), new Color(0.36f, 0.33f, 0.42f)));
        _stage.AddChild(body);
    }

    private void Platform(float x, float y, float width)
    {
        var body = new StaticBody2D { Position = new Vector2(x + width * 0.5f, y + M(0.15f)), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerPlatform, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(width, M(0.3f)) }, OneWayCollision = true });
        body.AddChild(Slab(new Rect2(-width * 0.5f, -M(0.15f), width, M(0.3f)), new Color(0.62f, 0.48f, 0.3f)));
        _stage.AddChild(body);
    }

    private static Polygon2D Slab(Rect2 rect, Color colour) => new()
    {
        Color = colour,
        ZIndex = -1,
        Polygon = new[] { rect.Position, new Vector2(rect.End.X, rect.Position.Y), rect.End, new Vector2(rect.Position.X, rect.End.Y) },
    };

    private async Task<(Pixolotl, VirtualPad)> Spawn(Vector2 at, int settle = 20)
    {
        var body = ResourceLoader.Load<PackedScene>(ScenePath).Instantiate<Pixolotl>();
        // Her Shift garland is strung over her body (and is Shift's own art, pixo-rewind's):
        // kept out of the pictures, matched by name so this check does not depend on the class.
        if (_shots != null) _stage.ChildEnteredTree += child =>
        {
            if (child.GetType().Name == "PapelPicadoTrail" && child is CanvasItem marker) marker.Modulate = Colors.Transparent;
        };
        _stage.AddChild(body);
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        var pad = new VirtualPad();
        body.UseControls(pad);
        _pads.Add(pad);
        body.ShowDebugRanges = false;
        _eye?.MakeCurrent();
        await Ticks(settle);
        return (body, pad);
    }

    private void Retire(CharacterController body, VirtualPad pad)
    {
        _pads.Remove(pad);
        body.QueueFree();
    }

    private void Look(Vector2 at)
    {
        if (_eye != null) _eye.GlobalPosition = at;
    }

    private List<PixolotlBubble> LiveBubbles()
    {
        var live = new List<PixolotlBubble>();
        foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble"))
            if (node is PixolotlBubble bubble && bubble.Active && !bubble.IsQueuedForDeletion()) live.Add(bubble);
        return live;
    }

    private int CountPops(string tag)
    {
        int count = 0;
        foreach (Cue cue in _cues)
            if (cue.Owner == "pixolotl" && cue.Action == "ba.bubble.pop" && cue.Tag == tag) count++;
        return count;
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Until(System.Func<bool> done, int atMostTicks)
    {
        for (int i = 0; i < atMostTicks && !done(); i++) await Ticks(1);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>With <c>--shots</c>, in a window: save what the eye sees now.</summary>
    private async Task Shot(string name)
    {
        if (_shots == null) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image screen = GetViewport().GetTexture().GetImage();
        screen?.SavePng(Path.Combine(_shots, name + ".png"));
    }
}
