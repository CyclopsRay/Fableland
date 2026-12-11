namespace Fableland.Combat.Dev;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Fableland.Audio;
using Fableland.Data;
using Fableland.Vfx;

/// <summary>
/// The Toxic status, headless (KNOWLEDGE.md, Hazards / statuses; <c>Data/Balance/Shared/Statuses.json</c>),
/// on a real fighter (Pomegraknight), a real foe (a level-1 crab) and the soul:
///
///     Godot --headless --path . res://Scenes/Combat/StatusCheck.tscn      # exit 0 = clean
///
/// 1. The rule: the file's numbers, the stack's own arithmetic (its cap, a tenth rounded up every
///    0.2 s, exactly 0 at the end), the feedback vocabulary, and a row in the VFX and audio tables
///    for every status loop and every kind of hurt tick.
/// 2. The caps on bodies: Toxic stops at its file's cap whatever is added; OnFire and Frozen at 99.
/// 3. Left alone, the stack runs down to exactly 0 and its body loses the stacks that left, times
///    its defence multiplier.
/// 4. The acid's rate, through <c>Hazard.Deliver</c>: 2 stacks every 0.25 s for 3 s never pass the
///    cap; a heavier dose sits exactly on it; the soul in the same acid takes nothing.
/// 5. While a body has any stack it deals less damage (the file's share, taken off its
///    damage-dealt bonuses: it cancels OnFire's), as a number and as a crab's real blow.
/// 6. Feedback: the Toxic bit, one <c>status.toxic</c> loop that starts and stops once, hurt ticks
///    tagged <c>toxic</c>.
/// 7. Death clears it, and so does a respawn after the acid went on dosing the body that lay in it.
/// 8. A body that cannot be hurt takes no stack, and a stack it already wears costs it nothing.
/// 9. The tint: Frozen's first, then Burning's or OnFire's, then Toxic's, then the body's own.
///
/// A fighter's statuses run in <c>_Process</c>, a foe's in <c>_PhysicsProcess</c>: a fighter is
/// read after two process frames and timed on this node's own process clock, a foe tick by tick.
/// Expectations come from the file, the tables and the bodies themselves, so retuning a number
/// moves one line (the first), and breaking a rule fails the line that names it.
/// </summary>
public partial class StatusCheck : Node2D
{
    private readonly List<string> _problems = new();
    private readonly List<Cue> _cues = new();
    private readonly List<Cue> _starts = new();
    private readonly List<Cue> _stops = new();
    private readonly List<HitCue> _hits = new();
    private Action<Cue> _onCue;
    private int _checks;

    private const int SpeedUp = 8;
    private const float FloorY = 1280f;                        // 20 m
    private static readonly float StageWidth = Units.Px(80f);
    private static float M(float metres) => Units.Px(metres);
    private static string Mm(float px) => (px / Units.PixelsPerMeter).ToString("0.00");
    /// <summary>A fighter's centre when it stands on the floor.</summary>
    private static float BodyY => FloorY - M(1f);
    private static float FighterX => M(10f);
    // The crab walks until a wall turns it: its pen keeps it on the floor and away from the fighter.
    private static float PenLeft => M(34f);
    private static float PenRight => M(50f);
    private static float PenCentre => (PenLeft + PenRight) * 0.5f;
    private static Vector2 SoulHome => new(M(66f), FloorY - M(6f));
    /// <summary>The check's acid lies over the whole stage, the floor's inside included (a soul passes it).</summary>
    private static Rect2 AcidBox => new(0f, FloorY - M(20f), StageWidth, M(32f));

    /// <summary>The file: what every body below is held to.</summary>
    private static ToxicNumbers Numbers => Balance.Load<StatusesNumbers>(StatusesNumbers.Path).Toxic;
    private static float Cap => Numbers.MaxStack;
    private static float Share => Numbers.DealtPenaltyShare;
    /// <summary>The stack's own clock: a tenth of it leaves this often (DecayingDebuff).</summary>
    private const float DecaySeconds = 0.2f;

    private Node2D _stage;
    private VirtualPad _pad;
    // This node's process clock, in game seconds: what a fighter's statuses are timed on.
    private double _clock;
    private double _frameMax;

    public override void _Process(double delta)
    {
        _pad?.StepProcess();
        _clock += delta;
        if (delta > _frameMax) _frameMax = delta;
    }

    public override void _PhysicsProcess(double delta) => _pad?.StepPhysics();

    public override async void _Ready()
    {
        InputDefaults.Ensure();
        CueBus.Raised += OnCue;
        CueBus.LoopStarted += OnStart;
        CueBus.LoopStopped += OnStop;
        CueBus.HitLanded += OnHit;

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            ProbeRule();
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(2);          // every stage starts at the same point of a tick
            await ProbeCaps();
            await ProbeDecay();
            await ProbeAcidRate();
            await ProbeWeakerBlow();
            await ProbeFeedback();
            await ProbeDeathAndRespawn();
            await ProbeUnhurtable();
            await ProbeTint();
        }
        catch (Exception e)
        {
            _problems.Add("status check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }

        CueBus.Raised -= OnCue;
        CueBus.LoopStarted -= OnStart;
        CueBus.LoopStopped -= OnStop;
        CueBus.HitLanded -= OnHit;
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"StatusCheck: OK ({_checks} checks)" : $"StatusCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------- helpers

    private void OnCue(Cue cue) { _cues.Add(cue); _onCue?.Invoke(cue); }
    private void OnStart(Cue cue) => _starts.Add(cue);
    private void OnStop(Cue cue) => _stops.Add(cue);
    private void OnHit(HitCue hit) => _hits.Add(hit);

    private void ClearLog() { _cues.Clear(); _starts.Clear(); _stops.Clear(); _hits.Clear(); }
    private static int Count(List<Cue> log, string owner, string action) => log.Count(c => c.Owner == owner && c.Action == action);

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>Two process frames: the signal comes before the bodies' own <c>_Process</c>, so
    /// after two of them every body has run one whole frame since the caller's last line.</summary>
    private async Task Frames(int count = 2)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private float Tick => (float)GetPhysicsProcessDeltaTime();
    private int TicksFor(float seconds) => Mathf.RoundToInt(seconds / Tick);

    private async Task<bool> Until(Func<bool> done, int maxTicks)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    private static bool Near(float a, float b, float within = 0.0005f) => Mathf.Abs(a - b) <= within;
    private static bool Alive(GodotObject node) => node != null && GodotObject.IsInstanceValid(node) && !((Node)node).IsQueuedForDeletion();
    private static bool Has(FeedbackState state, FeedbackState bit) => (state & bit) != 0;

    /// <summary>The stack's rule, said once more in whole numbers: every step a tenth of it,
    /// rounded up, leaves. From 16: 14, 12, 10, 9, 8 … 1, 0.</summary>
    private static List<float> DecayOf(int from)
    {
        var steps = new List<float>();
        for (int stack = from; stack > 0;)
        {
            stack -= (stack + 9) / 10;
            steps.Add(stack);
        }
        return steps;
    }

    private static void Note(List<float> seen, float value)
    {
        if (seen.Count == 0 || seen[^1] != value) seen.Add(value);
    }

    /// <summary>True when <paramref name="seen"/> is <paramref name="steps"/> in order, down to 0,
    /// with none or some left out (a long frame can take two steps at once).</summary>
    private static bool WalksDown(List<float> seen, List<float> steps)
    {
        int at = 0;
        foreach (float value in seen)
        {
            while (at < steps.Count && steps[at] != value) at++;
            if (at == steps.Count) return false;
            at++;
        }
        return seen.Count > 0 && seen[^1] == 0f;
    }

    private static string Show(IEnumerable<float> values) => string.Join(" ", values.Select(v => v.ToString("0.##")));

    // ---------------------------------------------------------------- the stage

    private Node2D Stage()
    {
        _pad = null;
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        Box(stage, new Rect2(0f, FloorY, StageWidth, M(3f)));
        Box(stage, new Rect2(-M(1f), FloorY - M(20f), M(1f), M(23f)));
        Box(stage, new Rect2(StageWidth, FloorY - M(20f), M(1f), M(23f)));
        Box(stage, new Rect2(PenLeft - M(1f), FloorY - M(6f), M(1f), M(6f)));
        Box(stage, new Rect2(PenRight, FloorY - M(6f), M(1f), M(6f)));
        _stage = stage;
        return stage;
    }

    private async Task Strike()
    {
        _onCue = null;
        _pad = null;
        _stage.QueueFree();
        _stage = null;
        await Ticks(4);
    }

    private static void Box(Node2D parent, Rect2 rect)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
        parent.AddChild(body);
    }

    /// <summary>Pomegraknight standing on the floor, idle on a pad of ours.</summary>
    private CharacterController Fighter()
    {
        var body = ResourceLoader.Load<PackedScene>("res://Scenes/Pomegraknight.tscn").Instantiate<CharacterController>();
        _stage.AddChild(body);
        var at = new Vector2(FighterX, BodyY);
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        _pad = new VirtualPad();
        body.UseControls(_pad);
        body.ShowDebugRanges = false;
        return body;
    }

    /// <summary>A level-1 crab in its pen. <paramref name="hp"/> above 0 gives it that much, for a
    /// probe that lays more on it than a crab's 70 HP can take.</summary>
    private CrabFoe Crab(float hp = 0f)
    {
        var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = 3 };
        _stage.AddChild(crab);
        crab.GlobalPosition = new Vector2(PenCentre, FloorY - M(0.7f));
        crab.Init(1);
        if (hp > 0f) crab.OverrideMaxHp(hp);
        return crab;
    }

    private SoulFoe Soul()
    {
        var soul = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/SoulFoe.tscn").Instantiate<SoulFoe>();
        soul.Rng = new RandomNumberGenerator { Seed = 7 };
        _stage.AddChild(soul);
        soul.GlobalPosition = SoulHome;
        soul.Init(1);
        return soul;
    }

    /// <summary>The check's own acid over the whole stage: <paramref name="stack"/> Toxic stacks
    /// every 0.25 s on whatever stands in it.</summary>
    private StatusCheckAcid Acid(float stack)
    {
        var acid = new StatusCheckAcid { Name = "Acid", Stack = stack, BoxSize = AcidBox.Size, TickInterval = 0.25f };
        _stage.AddChild(acid);
        acid.GlobalPosition = AcidBox.GetCenter();
        return acid;
    }

    private static Color TintOf(CharacterController body) => body.GetNode<Sprite2D>("Sprite2D").SelfModulate;
    private static Color TintOf(BaseFoe foe) => foe.GetNode<Sprite2D>("Sprite2D").Modulate;

    // ---------------------------------------------------------------- 1. the rule

    /// <summary>The file, the stack's arithmetic, the feedback vocabulary and the tables: no body needed.</summary>
    private void ProbeRule()
    {
        ToxicNumbers file = Numbers;
        Expect(file.MaxStack == 16 && Near(file.DealtPenaltyShare, 0.2f),
            $"numbers: Shared/Statuses.json's toxic is the owner's cap of 16 and the integrator's share of 0.2 (it reads {file.MaxStack} and {file.DealtPenaltyShare}; a retune moves this line with the file)");
        Expect(ToxicStatus.MaxStack == file.MaxStack && Near(ToxicStatus.DealtBonus, -file.DealtPenaltyShare) && ToxicStatus.DealtBonus <= 0f,
            $"numbers: ToxicStatus plays the file — cap {ToxicStatus.MaxStack} for {file.MaxStack}, a damage-dealt bonus of {ToxicStatus.DealtBonus} for minus {file.DealtPenaltyShare}");

        DecayingDebuff toxic = ToxicStatus.NewStack();
        var plain = new DecayingDebuff();
        Expect(toxic.MaxStack == file.MaxStack && plain.MaxStack == 99f && DecayingDebuff.DefaultMaxStack == 99f,
            $"stack: Toxic's own cap is the file's, a status that names none keeps 99 ({toxic.MaxStack} / {plain.MaxStack})");
        toxic.AddStack(10f);
        toxic.AddStack(10f);
        plain.AddStack(60f);
        plain.AddStack(60f);
        Expect(toxic.Stack == file.MaxStack && plain.Stack == 99f, $"stack: two doses past the cap stop at it ({toxic.Stack} of {file.MaxStack}, {plain.Stack} of 99)");

        var steps = new List<float>();
        float dealt = 0f;
        for (int i = 0; i < 200 && toxic.Active; i++)
        {
            dealt += toxic.Tick(DecaySeconds);
            steps.Add(toxic.Stack);
        }
        List<float> wanted = DecayOf(file.MaxStack);
        Expect(steps.SequenceEqual(wanted), $"stack: every {DecaySeconds} s a tenth of it, rounded up, leaves ({Show(steps)}; wanted {Show(wanted)})");
        Expect(dealt == file.MaxStack && toxic.Stack == 0f && !toxic.Active, $"stack: it reaches exactly 0 and what left is its damage ({dealt} of {file.MaxStack}, {toxic.Stack} left)");

        toxic.AddStack(file.MaxStack);
        float early = toxic.Tick(DecaySeconds * 0.95f);
        float whole = toxic.Tick(60f);
        Expect(early == 0f && whole == file.MaxStack && toxic.Stack == 0f,
            $"stack: nothing leaves before its {DecaySeconds} s, and one long frame deals every step it spans ({early}, then {whole})");

        // The feedback vocabulary.
        Expect(HurtTickMeter.Tags.Length == Enum.GetValues<HurtSource>().Length && HurtTickMeter.Tags[(int)HurtSource.Toxic] == "toxic",
            $"feedback: every HurtSource has its tag, and Toxic's is 'toxic' ({string.Join(", ", HurtTickMeter.Tags)})");
        bool own = System.Numerics.BitOperations.PopCount((uint)FeedbackState.Toxic) == 1;
        foreach (string name in Enum.GetNames<FeedbackState>())       // by name: two names on one bit are one value
            if (name != nameof(FeedbackState.Toxic) && Has(Enum.Parse<FeedbackState>(name), FeedbackState.Toxic)) own = false;
        Expect(own && Has(StatusLoops.Mask, FeedbackState.Toxic) && StatusLoops.Actions.Contains("status.toxic"),
            "feedback: Toxic is a FeedbackState bit of its own, and one of the status loops");

        // The tables: what a director looks up for the loop and for the tick.
        foreach (string action in StatusLoops.Actions)
        {
            VfxDef aura = VfxTable.Cues.Resolve(CueOwners.Any, null, action);
            SfxDef sound = SfxTable.ForCue(CueOwners.Any, null, action);
            Expect(aura != null && aura.Archetype == VfxArchetype.StatusLoop && aura.Stage == VfxTable.StatusIndex(action) && sound != null && sound.Loop,
                $"tables: {action} has a status-loop row in the VFX table, told its own index, and a looping row in the audio table");
        }
        Expect(StatusLoops.Actions.Select(VfxTable.StatusIndex).Distinct().Count() == StatusLoops.Actions.Length,
            "tables: every status loop has an aura index of its own");
        Expect(VfxTable.Cues.Resolve(CueOwners.Any, null, "status.toxic")?.Element == VfxElement.Poison, "tables: the toxic aura is drawn in the medium's poison colours");
        VfxDef hurt = VfxTable.Cues.Resolve(CueOwners.Any, null, HurtTickMeter.Action);
        foreach (string tag in HurtTickMeter.Tags)
            Expect(hurt != null && !ReferenceEquals(VfxTable.ForTag(hurt, tag), hurt), $"tables: a hurt tick tagged '{tag}' has a sting of its own in the VFX table");
        Expect(hurt != null && VfxTable.ForTag(hurt, "toxic").Element == VfxElement.Poison, "tables: the toxic sting is drawn in the medium's poison colours");
        Expect(SfxTable.ForCue(CueOwners.Any, null, HurtTickMeter.Action) != null, "tables: a hurt tick has a row in the audio table (a toxic one plays its plain case)");
    }

    // ---------------------------------------------------------------- 2. the caps

    /// <summary>On a fighter and on a crab: forty doses of 1 in one tick, then one of 999, leave the
    /// file's cap; OnFire and Frozen, dosed the same, stop at 99.</summary>
    private async Task ProbeCaps()
    {
        Stage();
        CharacterController player = Fighter();
        CrabFoe crab = Crab();
        await Ticks(4);
        Expect(player.ToxicStack == 0f && !player.HasToxicStatus && crab.ToxicStack == 0f, "cap: premise — a new body has no Toxic stack");
        for (int i = 0; i < 40; i++)
        {
            player.AddToxicStack(1f);
            crab.AddToxicStack(1f);
        }
        Expect(player.ToxicStack == Cap && player.HasToxicStatus, $"cap: forty doses of 1 leave a fighter {Cap} stacks ({player.ToxicStack})");
        Expect(crab.ToxicStack == Cap, $"cap: forty doses of 1 leave a foe {Cap} stacks ({crab.ToxicStack})");
        player.AddToxicStack(999f);
        crab.AddToxicStack(999f);
        Expect(player.ToxicStack == Cap && crab.ToxicStack == Cap, $"cap: a dose of 999 on a full stack changes nothing ({player.ToxicStack}, {crab.ToxicStack})");

        player.AddFireStack(999f);
        player.AddFrozenStack(999f);
        crab.AddFireStack(999f);
        crab.AddFrozenStack(999f);
        Expect(player.OnFireStack == 99f && player.FrozenStack == 99f, $"cap: a fighter's OnFire and Frozen still stop at 99 ({player.OnFireStack}, {player.FrozenStack})");
        Expect(crab.OnFireStack == 99f && crab.FrozenStack == 99f, $"cap: a foe's OnFire and Frozen still stop at 99 ({crab.OnFireStack}, {crab.FrozenStack})");
        Expect(player.ToxicStack == Cap && crab.ToxicStack == Cap, "cap: the other two statuses leave the Toxic stack alone");
        await Strike();
    }

    // ---------------------------------------------------------------- 3. left alone

    /// <summary>A full stack left alone: down the rule's steps to exactly 0, in the rule's time, and
    /// the body loses what left times its defence multiplier — a fighter with none and with 100
    /// defence, a crab with none and under Frozen's +30.</summary>
    private async Task ProbeDecay()
    {
        var steps = new List<float> { Cap };
        steps.AddRange(DecayOf((int)Cap));
        float whole = (steps.Count - 1) * DecaySeconds;

        foreach (float defence in new[] { 0f, 100f })
        {
            Stage();
            CharacterController player = Fighter();
            await Ticks(4);
            await Frames();
            if (defence > 0f) player.SetDefenseSource("check", defence);
            float share = 100f / (100f + defence);
            float hp = player.CurrentHP;
            player.AddToxicStack(999f);
            var seen = new List<float>();
            double began = _clock;
            _frameMax = 0.0;
            bool gone = await Until(() => { Note(seen, player.ToxicStack); return player.ToxicStack <= 0f; }, TicksFor(12f));
            double took = _clock - began;
            float lost = hp - player.CurrentHP;
            string who = defence > 0f ? $"a fighter with {defence} defence" : "a fighter";
            Expect(gone && player.ToxicStack == 0f && !player.HasToxicStatus && WalksDown(seen, steps),
                $"decay: left alone, {who}'s stack walks the rule's steps down to exactly 0 ({Show(seen)})");
            Expect(gone && took >= whole - 0.001 && took <= whole + 2.0 * _frameMax + Tick,
                $"decay: {who}'s {Cap} stacks are gone after {whole:0.0} s ({took:0.000} s, frames up to {_frameMax:0.000} s)");
            Expect(Near(lost, Cap * share, 0.001f), $"decay: {who} loses the stacks that left times the defence multiplier — {Cap} × {share:0.###} = {Cap * share:0.###} (lost {lost:0.###})");
            await Strike();
        }

        // A crab, tick by tick: every step is seen, 12 ticks apart.
        {
            Stage();
            Fighter();
            CrabFoe crab = Crab();
            await Ticks(4);
            float hp = crab.CurrentHp;
            crab.AddToxicStack(999f);
            var seen = new List<float> { crab.ToxicStack };
            int ticks = 0;
            while (crab.ToxicStack > 0f && ticks < TicksFor(12f))
            {
                await Ticks(1);
                ticks++;
                Note(seen, crab.ToxicStack);
            }
            float lost = hp - crab.CurrentHp;
            Expect(seen.SequenceEqual(steps), $"decay: left alone, a foe's stack takes every step of the rule down to exactly 0 ({Show(seen)})");
            Expect(Mathf.Abs(ticks - TicksFor(whole)) <= 2, $"decay: a foe's {Cap} stacks are gone after {whole:0.0} s ({ticks} ticks, {TicksFor(whole)} wanted)");
            Expect(Near(lost, Cap, 0.001f), $"decay: a foe loses the stacks that left ({Cap}; lost {lost:0.###})");
            await Strike();
        }

        // A crab under Frozen's defence for the whole of it: every tick of both statuses is mitigated.
        {
            Stage();
            Fighter();
            CrabFoe crab = Crab();
            await Ticks(4);
            const float frozen = 30f;
            float hp = crab.CurrentHp;
            crab.AddFrozenStack(frozen);
            crab.AddToxicStack(999f);
            bool covered = true;
            bool gone = await Until(() =>
            {
                if (crab.ToxicStack > 0f && crab.FrozenStack <= 0f) covered = false;
                return crab.ToxicStack <= 0f && crab.FrozenStack <= 0f;
            }, TicksFor(12f));
            await Ticks(1);
            float lost = hp - crab.CurrentHp;
            float wanted = (frozen + Cap) * (100f / 130f);
            Expect(gone && covered, "decay: premise — Frozen outlasts Toxic on the crab, so every Toxic tick is under its +30 defence");
            Expect(Near(lost, wanted, 0.01f), $"decay: a foe under Frozen loses both stacks times 100/130 — {wanted:0.###} (lost {lost:0.###})");
            await Strike();
        }
    }

    // ---------------------------------------------------------------- 4. the acid's rate

    /// <summary>The owner's rate through <c>Hazard.Deliver</c>: 2 stacks every 0.25 s for 3 s on a
    /// fighter, a crab and a soul standing in one acid. Then a dose no decay keeps up with.</summary>
    private async Task ProbeAcidRate()
    {
        // 1. Two stacks every 0.25 s.
        {
            Stage();
            CharacterController player = Fighter();
            CrabFoe crab = Crab();
            SoulFoe soul = Soul();
            await Ticks(4);
            float soulHp = soul.CurrentHp;
            float peakPlayer = 0f, peakCrab = 0f, dose = -1f;
            int onPlayer = 0, onCrab = 0, onSoul = 0;
            bool soulInside = true;
            _onCue = cue =>
            {
                if (cue.Owner != CueOwners.Hazard || cue.Action != "tick") return;
                dose = cue.Magnitude;
                if (cue.Position.DistanceTo(player.GlobalPosition) < 1f) { onPlayer++; peakPlayer = Mathf.Max(peakPlayer, player.ToxicStack); }
                else if (Alive(crab) && cue.Position.DistanceTo(crab.GlobalPosition) < 1f) { onCrab++; peakCrab = Mathf.Max(peakCrab, crab.ToxicStack); }
                else if (Alive(soul) && cue.Position.DistanceTo(soul.GlobalPosition) < 1f) onSoul++;
            };
            Acid(2f);
            bool begun = await Until(() => onPlayer > 0 && onCrab > 0, 30);
            for (int i = 0; i < TicksFor(3f); i++)
            {
                await Ticks(1);
                peakPlayer = Mathf.Max(peakPlayer, player.ToxicStack);
                if (Alive(crab)) peakCrab = Mathf.Max(peakCrab, crab.ToxicStack);
                if (Alive(soul) && !AcidBox.HasPoint(soul.GlobalPosition)) soulInside = false;
            }
            Expect(begun && (onPlayer is 12 or 13) && (onCrab is 12 or 13) && Near(dose, 2f),
                $"acid: premise — 3 s in it is twelve or thirteen doses of 2 stacks on each body ({onPlayer} on the fighter, {onCrab} on the crab, {dose} a dose)");
            Expect(peakPlayer >= 2f && peakPlayer <= Cap, $"acid: 2 stacks every 0.25 s for 3 s never pass {Cap} on a fighter (its most: {peakPlayer})");
            Expect(peakCrab >= 10f && peakCrab <= 12f && peakCrab <= Cap,
                $"acid: 2 stacks every 0.25 s for 3 s never pass {Cap} on a foe, and settle where the decay meets them, 10 to 12 (its most: {peakCrab})");
            GD.Print($"  status   the acid's rate   2 stacks every 0.25 s for 3 s: a fighter held {peakPlayer} at most, a crab {peakCrab} (cap {Cap}). "
                     + "That rate adds 8 a second; a stack of 10 or less loses 5 a second and one above 10 loses 10, so it settles at 10 to 11 and the cap is not reached");

            soul.AddToxicStack(999f);
            Expect(Alive(soul) && soulInside && onSoul == 0 && soul.ToxicStack == 0f && !Has(soul.FeedbackState, FeedbackState.Toxic) && Near(soul.CurrentHp, soulHp),
                $"acid: the soul in the same acid takes no stack, from the acid or from a dose of its own ({onSoul} doses, {(Alive(soul) ? soul.ToxicStack : -1f)} stacks, inside it: {soulInside})");
            await Strike();
        }

        // 2. Forty stacks every 0.25 s: the stack sits on the cap, never over it.
        {
            Stage();
            CharacterController player = Fighter();
            CrabFoe crab = Crab();
            await Ticks(4);
            float peakPlayer = 0f, peakCrab = 0f;
            int doses = 0;
            _onCue = cue =>
            {
                if (cue.Owner != CueOwners.Hazard || cue.Action != "tick") return;
                doses++;
                peakPlayer = Mathf.Max(peakPlayer, player.ToxicStack);
                if (Alive(crab)) peakCrab = Mathf.Max(peakCrab, crab.ToxicStack);
            };
            Acid(40f);
            for (int i = 0; i < TicksFor(1.5f); i++)
            {
                await Ticks(1);
                peakPlayer = Mathf.Max(peakPlayer, player.ToxicStack);
                if (Alive(crab)) peakCrab = Mathf.Max(peakCrab, crab.ToxicStack);
            }
            Expect(doses >= 8 && peakPlayer == Cap && peakCrab == Cap,
                $"acid: under 40 stacks every 0.25 s both bodies sit on {Cap}, never over it (fighter {peakPlayer}, crab {peakCrab}, {doses} doses)");
            await Strike();
        }
    }

    // ---------------------------------------------------------------- 5. a weaker blow

    /// <summary>The damage-dealt multiplier of a fighter and of a crab: 1, then 1 − the share while
    /// Toxic lasts (not twice for two doses), 1 again after; 1 with OnFire's +0.2 beside it and
    /// OnFire's 1.2 once Toxic is gone; never below 0. And a crab's body blow on a fighter.</summary>
    private async Task ProbeWeakerBlow()
    {
        float weak = 1f - Share;

        // A fighter: read two process frames after each change.
        {
            Stage();
            CharacterController player = Fighter();
            await Ticks(4);
            await Frames();
            Expect(Near(player.DamageDealtScale, 1f), $"blow: premise — a fighter with no status deals ×1 ({player.DamageDealtScale})");
            player.AddToxicStack(999f);
            await Frames();
            Expect(player.HasToxicStatus && Near(player.DamageDealtScale, weak), $"blow: a toxic fighter deals ×{weak:0.##} ({player.DamageDealtScale})");
            player.AddToxicStack(999f);
            await Frames();
            Expect(player.HasToxicStatus && Near(player.DamageDealtScale, weak), $"blow: a second dose does not weaken a fighter twice ({player.DamageDealtScale})");
            player.SetDamageDealtBonus("check", -0.9f);
            Expect(player.HasToxicStatus && player.DamageDealtScale == 0f, $"blow: penalties past the whole blow leave ×0, never a blow that heals ({player.DamageDealtScale})");
            player.ClearDamageDealtBonus("check");
            bool gone = await Until(() => !player.HasToxicStatus, TicksFor(12f));
            await Frames();
            Expect(gone && Near(player.DamageDealtScale, 1f), $"blow: when Toxic ends a fighter deals ×1 again ({player.DamageDealtScale})");

            player.AddToxicStack(999f);
            player.AddFireStack(30f);
            await Frames();
            Expect(player.HasToxicStatus && player.HasOnFireStatus && Near(player.DamageDealtScale, 1.2f - Share),
                $"blow: with OnFire's +0.2 beside it a toxic fighter deals ×{1.2f - Share:0.##} ({player.DamageDealtScale})");
            gone = await Until(() => !player.HasToxicStatus, TicksFor(12f));
            await Frames();
            Expect(gone && player.HasOnFireStatus && Near(player.DamageDealtScale, 1.2f),
                $"blow: when Toxic ends first, OnFire's ×1.2 is left as it was ({player.DamageDealtScale}, on fire: {player.HasOnFireStatus})");
            await Strike();
        }

        // A crab: read two ticks after each change.
        {
            Stage();
            Fighter();
            CrabFoe crab = Crab(1000f);
            await Ticks(4);
            Expect(Near(crab.DamageDealtScale, 1f), $"blow: premise — a foe with no status deals ×1 ({crab.DamageDealtScale})");
            crab.AddToxicStack(999f);
            await Ticks(2);
            Expect(crab.ToxicStack > 0f && Near(crab.DamageDealtScale, weak), $"blow: a toxic foe deals ×{weak:0.##} ({crab.DamageDealtScale})");
            crab.AddToxicStack(999f);
            await Ticks(2);
            Expect(crab.ToxicStack > 0f && Near(crab.DamageDealtScale, weak), $"blow: a second dose does not weaken a foe twice ({crab.DamageDealtScale})");
            bool gone = await Until(() => crab.ToxicStack <= 0f, TicksFor(12f));
            await Ticks(2);
            Expect(gone && Near(crab.DamageDealtScale, 1f), $"blow: when Toxic ends a foe deals ×1 again ({crab.DamageDealtScale})");

            crab.AddToxicStack(999f);
            crab.AddFireStack(30f);
            await Ticks(2);
            Expect(crab.ToxicStack > 0f && crab.OnFireStack > 0f && Near(crab.DamageDealtScale, 1.2f - Share),
                $"blow: with OnFire's +0.2 beside it a toxic foe deals ×{1.2f - Share:0.##} ({crab.DamageDealtScale})");
            gone = await Until(() => crab.ToxicStack <= 0f, TicksFor(12f));
            await Ticks(2);
            Expect(gone && crab.OnFireStack > 0f && Near(crab.DamageDealtScale, 1.2f),
                $"blow: when Toxic ends first on a foe, OnFire's ×1.2 is left as it was ({crab.DamageDealtScale})");
            await Strike();
        }

        // The number at work: a crab's body blow on a fighter, clean and toxic.
        float full = Balance.Section<FoeBodyNumbers>(CrabNumbers.Path, "body").Damage * FoeStats.ForLevel(1).AtkMult;
        float clean = await CrabBlow(toxic: false);
        float sick = await CrabBlow(toxic: true);
        Expect(Near(clean, full, 0.001f), $"blow: premise — a level-1 crab's body blow takes {full} HP off a fighter (took {clean})");
        Expect(Near(sick, full * weak, 0.001f), $"blow: a toxic crab's body blow takes {full} × {weak:0.##} = {full * weak:0.##} HP (took {sick})");
    }

    /// <summary>What one body blow of a crab takes off a fighter set down beside it (−1: none landed).</summary>
    private async Task<float> CrabBlow(bool toxic)
    {
        Stage();
        CharacterController player = Fighter();
        CrabFoe crab = Crab();
        await Ticks(4);
        if (toxic)
        {
            crab.AddToxicStack(999f);
            await Ticks(2);
        }
        _hits.Clear();
        float hp = player.CurrentHP;
        float side = crab.GlobalPosition.X < PenCentre ? 1f : -1f;      // on the open side of its pen
        player.GlobalPosition = crab.GlobalPosition + new Vector2(side * M(1f), -M(0.3f));
        bool struck = await Until(() => _hits.Any(h => h.Victim == player), TicksFor(1f));
        float lost = hp - player.CurrentHP;
        bool still = !toxic || crab.ToxicStack > 0f;
        await Strike();
        return struck && still ? lost : -1f;
    }

    // ---------------------------------------------------------------- 6. feedback

    /// <summary>The Toxic bit from the first stack; one <c>status.toxic</c> loop for as long as it
    /// lasts, whatever is added meanwhile; its damage told as hurt ticks tagged <c>toxic</c>.</summary>
    private async Task ProbeFeedback()
    {
        Stage();
        CharacterController player = Fighter();
        CrabFoe crab = Crab();
        await Ticks(4);
        await Frames();
        ClearLog();
        float playerHp = player.CurrentHP, crabHp = crab.CurrentHp;
        Expect(!Has(player.FeedbackState, FeedbackState.Toxic) && !Has(crab.FeedbackState, FeedbackState.Toxic), "feedback: premise — no Toxic bit on a body with no stack");
        player.AddToxicStack(999f);
        crab.AddToxicStack(999f);
        Expect((player.FeedbackState & StatusLoops.Mask) == FeedbackState.Toxic && (crab.FeedbackState & StatusLoops.Mask) == FeedbackState.Toxic,
            $"feedback: a body with a stack has the Toxic bit and no other status's, fighter and foe ({player.FeedbackState & StatusLoops.Mask} / {crab.FeedbackState & StatusLoops.Mask})");
        bool started = await Until(() => Count(_starts, "pomegraknight", "status.toxic") > 0 && Count(_starts, "crab", "status.toxic") > 0, 120);
        Expect(started, $"feedback: status.toxic starts as a loop on a fighter and on a foe ({Count(_starts, "pomegraknight", "status.toxic")} / {Count(_starts, "crab", "status.toxic")})");
        await Ticks(30);
        player.AddToxicStack(5f);
        crab.AddToxicStack(5f);
        bool gone = await Until(() => !player.HasToxicStatus && crab.ToxicStack <= 0f, TicksFor(12f));
        await Frames();
        await Ticks(2);
        Expect(gone && Count(_starts, "pomegraknight", "status.toxic") == 1 && Count(_stops, "pomegraknight", "status.toxic") == 1,
            $"feedback: a fighter's status.toxic starts once and stops once, a second dose included ({Count(_starts, "pomegraknight", "status.toxic")} / {Count(_stops, "pomegraknight", "status.toxic")})");
        Expect(gone && Count(_starts, "crab", "status.toxic") == 1 && Count(_stops, "crab", "status.toxic") == 1,
            $"feedback: a foe's status.toxic starts once and stops once, a second dose included ({Count(_starts, "crab", "status.toxic")} / {Count(_stops, "crab", "status.toxic")})");
        Expect(!Has(player.FeedbackState, FeedbackState.Toxic) && !Has(crab.FeedbackState, FeedbackState.Toxic), "feedback: the Toxic bit goes with the last stack");
        int others = _starts.Count(c => (c.Owner == "pomegraknight" || c.Owner == "crab") && c.Action != "status.toxic");
        Expect(others == 0, $"feedback: Toxic starts no other status's loop on its body ({others}: {string.Join(", ", _starts.Where(c => c.Action != "status.toxic").Select(c => c.ToString()).Distinct())})");

        foreach ((string owner, float lost) in new[] { ("pomegraknight", playerHp - player.CurrentHP), ("crab", crabHp - crab.CurrentHp) })
        {
            List<Cue> hurts = _cues.Where(c => c.Owner == owner && c.Action == HurtTickMeter.Action).ToList();
            float told = hurts.Sum(c => c.Magnitude);
            Expect(hurts.Count >= 3 && hurts.All(c => c.Tag == "toxic"),
                $"feedback: {owner}'s Toxic damage is told as hurt ticks tagged 'toxic' ({hurts.Count}: {string.Join(", ", hurts.Select(c => c.Tag).Distinct())})");
            Expect(lost > Cap && told <= lost + 0.01f && told > lost * 0.5f, $"feedback: {owner}'s hurt ticks carry {told:0.#} of the {lost:0.#} it lost");
        }
        Expect(_hits.Count == 0 && !player.InHitStop && !crab.InHitStop, "feedback: damage over time is not a hit and stops nobody");
        await Strike();
    }

    // ---------------------------------------------------------------- 7. death and respawn

    /// <summary>A kill empties the stack and stops its loop at once. The acid goes on dosing the body
    /// that lies in it; the respawn starts her clean.</summary>
    private async Task ProbeDeathAndRespawn()
    {
        Stage();
        CharacterController player = Fighter();
        await Ticks(4);
        await Frames();
        ClearLog();
        Color rest = TintOf(player);
        player.AddToxicStack(999f);
        bool started = await Until(() => Count(_starts, "pomegraknight", "status.toxic") > 0, 120);
        await Frames();
        Expect(started && player.ToxicStack > 0f && Near(player.DamageDealtScale, 1f - Share), "death: premise — she is toxic, her loop runs and her blow is weaker");

        player.TakeHit(new HitInfo(99999f), player.GlobalPosition);
        Expect(player.IsDefeated && player.ToxicStack == 0f && !player.HasToxicStatus, $"death: a kill empties the Toxic stack ({player.ToxicStack} left)");
        Expect(Count(_stops, "pomegraknight", "status.toxic") == 1, $"death: a body that dies stops its status.toxic loop ({Count(_stops, "pomegraknight", "status.toxic")})");

        player.AddToxicStack(999f);
        Expect(player.ToxicStack == Cap, $"respawn: premise — a body lying dead in the acid still takes its doses, as it takes fire's ({player.ToxicStack})");
        player.Respawn();
        Expect(player.ToxicStack == 0f && !player.HasToxicStatus && !Has(player.FeedbackState, FeedbackState.Toxic), $"respawn: she comes back with no Toxic stack ({player.ToxicStack})");
        await Frames();
        await Ticks(2);
        Expect(Near(player.DamageDealtScale, 1f) && TintOf(player).IsEqualApprox(rest) && Count(_starts, "pomegraknight", "status.toxic") == 1,
            $"respawn: she deals ×1, wears her own tint and no loop starts again (×{player.DamageDealtScale}, {Count(_starts, "pomegraknight", "status.toxic")} start(s))");
        await Strike();
    }

    // ---------------------------------------------------------------- 8. a body that cannot be hurt

    /// <summary>A status is refused to an invincible body, and a running one costs it nothing
    /// (KNOWLEDGE v0.15.8): a fighter, and a foe once its mission is resolved.</summary>
    private async Task ProbeUnhurtable()
    {
        Stage();
        CharacterController player = Fighter();
        CrabFoe crab = Crab();
        await Ticks(4);
        await Frames();
        player.SetInvincible("check", true);
        crab.Invincible = true;
        player.AddToxicStack(999f);
        crab.AddToxicStack(999f);
        Expect(player.ToxicStack == 0f && !player.HasToxicStatus, $"unhurtable: an invincible fighter takes no Toxic stack ({player.ToxicStack})");
        Expect(crab.ToxicStack == 0f, $"unhurtable: an invincible foe takes no Toxic stack ({crab.ToxicStack})");

        player.SetInvincible("check", false);
        crab.Invincible = false;
        player.AddToxicStack(999f);
        crab.AddToxicStack(999f);
        Expect(player.ToxicStack == Cap && crab.ToxicStack == Cap, "unhurtable: premise — hurtable again, both take the dose");
        player.SetInvincible("check", true);
        crab.Invincible = true;
        float playerHp = player.CurrentHP, crabHp = crab.CurrentHp;
        bool gone = await Until(() => !player.HasToxicStatus && crab.ToxicStack <= 0f, TicksFor(12f));
        await Ticks(2);
        Expect(gone && Near(player.CurrentHP, playerHp), $"unhurtable: a stack that runs down on an invincible fighter costs it nothing (lost {playerHp - player.CurrentHP:0.###})");
        Expect(gone && Near(crab.CurrentHp, crabHp), $"unhurtable: a stack that runs down on an invincible foe costs it nothing (lost {crabHp - crab.CurrentHp:0.###})");
        await Strike();
    }

    // ---------------------------------------------------------------- 9. the tint

    /// <summary>One owner of the tint: each status alone gives the body its colour; together,
    /// Frozen's shows before Burning's or OnFire's, and those before Toxic's; when the one on
    /// show ends the next shows, and the body's own at the end.</summary>
    private async Task ProbeTint()
    {
        Stage();

        // A fighter: Sprite.SelfModulate, written in _Process.
        async Task<Color> OnFighter(Action<CharacterController> statuses)
        {
            CharacterController body = Fighter();
            await Ticks(3);
            statuses(body);
            await Frames();
            Color tint = TintOf(body);
            body.QueueFree();
            await Ticks(2);
            return tint;
        }
        Color rest = await OnFighter(_ => { });
        Color frozen = await OnFighter(b => b.AddFrozenStack(20f));
        Color fire = await OnFighter(b => b.AddFireStack(20f));
        Color burning = await OnFighter(b => b.SetBurning(5f));
        Color toxic = await OnFighter(b => b.AddToxicStack(999f));
        Expect(!frozen.IsEqualApprox(rest) && !fire.IsEqualApprox(rest) && !frozen.IsEqualApprox(fire) && burning.IsEqualApprox(fire),
            "tint: premise — on a fighter Frozen and OnFire each have a tint of their own, and Burning wears OnFire's");
        Expect(toxic.IsEqualApprox(ToxicStatus.Tint) && !toxic.IsEqualApprox(rest) && !toxic.IsEqualApprox(frozen) && !toxic.IsEqualApprox(fire) && toxic.G > toxic.R && toxic.G > toxic.B,
            $"tint: a toxic fighter wears Toxic's own tint, a green ({toxic})");
        Expect((await OnFighter(b => { b.AddToxicStack(999f); b.AddFireStack(20f); })).IsEqualApprox(fire), "tint: on a fighter OnFire's tint shows before Toxic's");
        Expect((await OnFighter(b => { b.AddToxicStack(999f); b.SetBurning(5f); })).IsEqualApprox(fire), "tint: on a fighter Burning's tint shows before Toxic's");
        Expect((await OnFighter(b => { b.AddToxicStack(999f); b.AddFrozenStack(20f); })).IsEqualApprox(frozen), "tint: on a fighter Frozen's tint shows before Toxic's");
        Expect((await OnFighter(b => { b.AddFrozenStack(20f); b.AddFireStack(20f); b.AddToxicStack(999f); })).IsEqualApprox(frozen), "tint: on a fighter with all three, Frozen's tint shows");
        {
            CharacterController body = Fighter();
            await Ticks(3);
            body.AddToxicStack(999f);
            body.SetBurning(0.3f);
            await Frames();
            bool first = TintOf(body).IsEqualApprox(fire);
            bool burnedOut = await Until(() => !Has(body.FeedbackState, FeedbackState.Burning), TicksFor(3f));
            await Frames();
            bool then = body.HasToxicStatus && TintOf(body).IsEqualApprox(toxic);
            bool gone = await Until(() => !body.HasToxicStatus, TicksFor(12f));
            await Frames();
            Expect(first && burnedOut && then && gone && TintOf(body).IsEqualApprox(rest),
                $"tint: on a fighter, when the burn ends Toxic's tint shows, and when Toxic ends her own (burn first {first}, then toxic {then}, at the end {TintOf(body)})");
            body.QueueFree();
            await Ticks(2);
        }

        // A crab: Sprite.Modulate, written every physics tick.
        async Task<Color> OnCrab(Action<CrabFoe> statuses)
        {
            CrabFoe crab = Crab(1000f);
            await Ticks(3);
            statuses(crab);
            await Ticks(2);
            Color tint = TintOf(crab);
            crab.QueueFree();
            await Ticks(2);
            return tint;
        }
        Color crabRest = await OnCrab(_ => { });
        Color crabFrozen = await OnCrab(c => c.AddFrozenStack(20f));
        Color crabFire = await OnCrab(c => c.AddFireStack(20f));
        Color crabBurning = await OnCrab(c => c.SetBurning(5f));
        Color crabToxic = await OnCrab(c => c.AddToxicStack(999f));
        Expect(!crabFrozen.IsEqualApprox(crabRest) && !crabFire.IsEqualApprox(crabRest) && !crabFrozen.IsEqualApprox(crabFire) && crabBurning.IsEqualApprox(crabFire),
            "tint: premise — on a foe Frozen and OnFire each have a tint of their own, and Burning wears OnFire's");
        Expect(crabToxic.IsEqualApprox(ToxicStatus.Tint) && !crabToxic.IsEqualApprox(crabRest) && !crabToxic.IsEqualApprox(crabFrozen) && !crabToxic.IsEqualApprox(crabFire),
            $"tint: a toxic foe wears Toxic's own tint ({crabToxic})");
        Expect((await OnCrab(c => { c.AddToxicStack(999f); c.AddFireStack(20f); })).IsEqualApprox(crabFire), "tint: on a foe OnFire's tint shows before Toxic's");
        Expect((await OnCrab(c => { c.AddToxicStack(999f); c.SetBurning(5f); })).IsEqualApprox(crabFire), "tint: on a foe Burning's tint shows before Toxic's");
        Expect((await OnCrab(c => { c.AddToxicStack(999f); c.AddFrozenStack(20f); })).IsEqualApprox(crabFrozen), "tint: on a foe Frozen's tint shows before Toxic's");
        {
            CrabFoe crab = Crab(1000f);
            await Ticks(3);
            crab.AddToxicStack(999f);
            crab.SetBurning(0.3f);
            await Ticks(2);
            bool first = TintOf(crab).IsEqualApprox(crabFire);
            bool burnedOut = await Until(() => !Has(crab.FeedbackState, FeedbackState.Burning), TicksFor(3f));
            await Ticks(2);
            bool then = crab.ToxicStack > 0f && TintOf(crab).IsEqualApprox(crabToxic);
            bool gone = await Until(() => crab.ToxicStack <= 0f, TicksFor(12f));
            await Ticks(2);
            Expect(first && burnedOut && then && gone && TintOf(crab).IsEqualApprox(crabRest),
                $"tint: on a foe, when the burn ends Toxic's tint shows, and when Toxic ends its own (burn first {first}, then toxic {then}, at the end {TintOf(crab)})");
        }
        await Strike();
    }
}

/// <summary>
/// The check's own acid: a hazard box that lays Toxic stacks through <c>Hazard.Deliver</c>, the way
/// a map hazard lays OnFire. It has no scene and the game places it nowhere; the acid itself is a
/// liquid (Liquids.gdd) with numbers of its own.
/// </summary>
public partial class StatusCheckAcid : Hazard
{
    /// <summary>Toxic stacks a tick.</summary>
    public float Stack = 2f;

    protected override Color TintFill => new(0.45f, 0.85f, 0.25f, 0.5f);
    protected override Color TintEdge => new(0.6f, 1f, 0.35f, 0.9f);

    protected override void ApplyTick(Node2D body) => Deliver(body, 0f, Vector2.Zero, toxicStack: Stack);
}
