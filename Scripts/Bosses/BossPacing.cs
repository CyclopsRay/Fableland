namespace Fableland.Bosses;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Map;

/// <summary>
/// What a rule is to the dial and to the measure (FOES.gdd §8.4b). Only an <see cref="Attack"/> waits for the
/// dial; an attack and its follow-up are what the measure counts as attacking.
/// </summary>
public enum BossRuleKind
{
    /// <summary>Decided by its channel: an attack in the hands' (<see cref="BossBrain.Act"/>), a move in any other.</summary>
    Auto,
    /// <summary>Moves the body. Never waits; not an attack.</summary>
    Move,
    /// <summary>Starts an attack — a blow, a throw, a skill aimed at the player: it waits for the dial, counts toward
    /// its burst and its rest, and is measured as attacking.</summary>
    Attack,
    /// <summary>The second half of an attack already started (the Black Prison's recast, the Fire Tornado after
    /// Blush, a sun's flare, a laser from the Duat): measured as attacking, never held back (its first half chose
    /// the moment).</summary>
    FollowUp,
    /// <summary>Gets the boss out of trouble (Soul Form away from a player in its face, home to its perch): never held
    /// back, not an attack.</summary>
    Defence,
    /// <summary>Prepares (PumpKing's pumps, Pixolotl's Sobrecarga): never held back, not an attack.</summary>
    Upkeep,
    /// <summary>The rest itself: the hands' last resort while the dial holds attacks back. It presses nothing.</summary>
    Rest,
}

/// <summary>What the rule scheduler asks before a rule starts (<see cref="BossRuleSet.Gate"/>). The dial's
/// <see cref="BossRestGate"/> is the one gate; anything else that drives a rule set could add its own.</summary>
public interface IBossRuleGate
{
    /// <summary>A decision begins (a gate that draws, draws at most once a decision).</summary>
    void BeginDecision();

    /// <summary>Whether this rule, whose cooldown has run and whose condition holds, may start now.</summary>
    bool MayStart(BossRule rule);

    /// <summary>The least cooldown the rule gets as it starts (its own, if larger, stands).</summary>
    float CooldownFloor(BossRule rule);
}

/// <summary>
/// The dial's gate (FOES.gdd §8.4b; the owner, 2026-12-13: "BOSS的攻击欲望太强了"): resting is a decision the
/// dial makes for every boss, on top of its own rules. It holds back only <see cref="BossRuleKind.Attack"/> rules:
/// <list type="bullet">
/// <item>after <see cref="BossDial.Burst"/> attacks it rests until the field has been quiet — no attack under way
/// and no shot of its in the air at the player, the measure's own <see cref="BossAggressionMeter.Open"/> — for
/// <see cref="BossDial.RestSec"/>; a natural pause that long counts as a rest too;</item>
/// <item>one attack never starts twice within <see cref="BossDial.SameSkillGapSec"/> (a floor on the rule's own
/// cooldown);</item>
/// <item>an attack it could start, it starts on a share of its decisions (<see cref="BossDial.StartShare"/>), drawn
/// once a decision from the fight's stream — never <c>GD.Randf</c>.</item>
/// </list>
/// Pure C#: the clock is whoever calls <see cref="Tick"/> (the brain, once a physics tick).
/// </summary>
public sealed class BossRestGate : IBossRuleGate
{
    private readonly DetRandom _ready;
    private bool _rolled, _readyNow;

    public BossRestGate(BossDial dial, DetRandom ready)
    {
        Dial = dial ?? throw new ArgumentNullException(nameof(dial));
        _ready = ready ?? new DetRandom("boss-rest-gate");
    }

    /// <summary>The dial in force.</summary>
    public BossDial Dial { get; private set; }

    /// <summary>Attacks started since it last rested.</summary>
    public int BurstSoFar { get; private set; }

    /// <summary>Seconds the field has been quiet (the meter's opening, as the gate last heard).</summary>
    public float QuietSec { get; private set; }

    /// <summary>Its burst is spent and the rest not yet over: no attack starts.</summary>
    public bool Resting => !Dial.Unbound && BurstSoFar >= Dial.Burst;

    /// <summary>Rests taken (a spent burst waited out) and decisions on which it held an attack back by its
    /// start share — for tests and tuning.</summary>
    public int Rests { get; private set; }
    public int Hesitations { get; private set; }

    /// <summary>Another dial, from now on (a check turns it; a fight never does).</summary>
    public void Use(BossDial dial) => Dial = dial ?? throw new ArgumentNullException(nameof(dial));

    public void BeginDecision() => _rolled = false;

    public bool MayStart(BossRule rule)
    {
        if (Dial.Unbound || rule.Kind != BossRuleKind.Attack) return true;
        if (Resting) return false;
        if (!_rolled)
        {
            _rolled = true;
            _readyNow = Dial.StartShare >= 1f || _ready.NextDouble() < Dial.StartShare;
            if (!_readyNow) Hesitations++;
        }
        return _readyNow;
    }

    public float CooldownFloor(BossRule rule) =>
        !Dial.Unbound && rule.Kind == BossRuleKind.Attack ? Dial.SameSkillGapSec : 0f;

    /// <summary>A rule started (<see cref="BossRuleSet.RuleStarted"/>): an attack spends one of the burst.</summary>
    public void Started(BossRule rule)
    {
        if (rule.Kind != BossRuleKind.Attack) return;
        BurstSoFar++;
        QuietSec = 0f;
    }

    /// <summary>Time passed, the field quiet or not; a burst ends once the quiet has lasted the rest.</summary>
    public void Tick(float dt, bool quiet)
    {
        QuietSec = quiet ? QuietSec + dt : 0f;
        if (quiet && BurstSoFar > 0 && QuietSec >= Dial.RestSec)
        {
            if (Resting) Rests++;
            BurstSoFar = 0;
        }
    }

    /// <summary>The gate on its own rule set, with a hand-driven clock: what each part of the dial holds back,
    /// and what it never does.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add("BossRestGate mismatch: " + what); }
        const float step = 0.125f;   // a power of two: the clocks below land on whole numbers

        // ── A burst of two, then a rest of 1 s of quiet; defence, follow-ups and upkeep go on through it. ──
        var dial = new BossDial { Setting = 0.5f, RestSec = 1f, Burst = 2, SameSkillGapSec = 0f, StartShare = 1f, ShotAimSec = 2f };
        var gate = new BossRestGate(dial, new DetRandom("selftest"));
        bool crowded = false, followUp = false;
        int hits = 0, flees = 0, recasts = 0, pumps = 0;
        var set = new BossRuleSet { Gate = gate };
        set.RuleStarted += gate.Started;
        // The rest is added first here: it is still the hands' last resort.
        set.Add(new BossRule(BossBrain.Act, "rest", () => gate.Resting) { Each = () => { }, Kind = BossRuleKind.Rest })
           .Add(new BossRule(BossBrain.Act, "flee", () => crowded) { OnStart = () => flees++, Kind = BossRuleKind.Defence })
           .Add(new BossRule(BossBrain.Act, "recast", () => followUp) { OnStart = () => recasts++, Kind = BossRuleKind.FollowUp })
           .Add(new BossRule(BossBrain.Act, "hit", () => true) { OnStart = () => hits++ })
           .Add(new BossRule(BossBrain.Act, "pump", () => true) { OnStart = () => pumps++, Kind = BossRuleKind.Upkeep, Cooldown = 0.5f });
        Check(set.Rules[3].Kind == BossRuleKind.Attack && set.Rules[0].Kind == BossRuleKind.Rest, "a rule of the hands with no kind is an attack");

        set.Decide(step); gate.Tick(step, quiet: false);
        Check(hits == 1 && gate.BurstSoFar == 1 && !gate.Resting, "the first attack starts and spends one of the burst");
        set.Decide(step); gate.Tick(step, quiet: false);
        Check(hits == 2 && gate.Resting, "the second attack of a burst of two starts, and the burst is spent");
        set.Decide(step); gate.Tick(step, quiet: false);
        Check(hits == 2 && pumps == 1, "resting, no attack starts; upkeep does");
        set.Decide(step); gate.Tick(step, quiet: false);
        Check(set.Holding(BossBrain.Act)?.Name == "rest", $"with nothing else to do the rest holds the hands, though it was added first ({set.Describe()})");
        crowded = true;
        set.Decide(step); gate.Tick(step, quiet: false);
        Check(flees == 1, "a boss at rest still defends itself");
        crowded = false;
        followUp = true;
        set.Decide(step); gate.Tick(step, quiet: false);
        Check(recasts == 1 && gate.BurstSoFar == 2, "a follow-up starts while resting, and spends nothing of the burst");
        followUp = false;
        for (int i = 0; i < 7; i++) { set.Decide(step); gate.Tick(step, quiet: true); }
        Check(hits == 2 && gate.Resting, "the rest waits out its whole quiet (7/8 of it here)");
        gate.Tick(step, quiet: true);   // exactly 1 s of quiet
        set.Decide(step);
        Check(!gate.Resting || hits == 3, "after the rest's quiet the burst is new");
        Check(hits == 3 && gate.Rests == 1, $"and the next attack starts (hits {hits}, rests {gate.Rests})");

        // ── The least gap before the same attack again: a floor on its own cooldown. ──
        gate.Use(new BossDial { Setting = 1f, RestSec = 0f, Burst = 99, SameSkillGapSec = 1f, StartShare = 1f, ShotAimSec = 2f });
        set.Decide(step); gate.Tick(step, quiet: false);   // the attack the old dial let start again at once
        int before = hits;
        for (int i = 0; i < 7; i++) { set.Decide(step); gate.Tick(step, quiet: false); }
        Check(hits == before, $"one attack never starts twice within the dial's gap ({hits - before} more within 7/8 s)");
        set.Decide(step); gate.Tick(step, quiet: false);
        Check(hits == before + 1, "and starts again once the gap has passed");

        // ── The start share: drawn once a decision, from the stream it was given. ──
        int Starts(string seed, out string pattern)
        {
            var g = new BossRestGate(new BossDial { Setting = 0.3f, RestSec = 0f, Burst = 999, SameSkillGapSec = 0f, StartShare = 0.5f, ShotAimSec = 2f }, new DetRandom(seed));
            int n = 0;
            var s = new BossRuleSet { Gate = g };
            s.RuleStarted += g.Started;
            var marks = new System.Text.StringBuilder();
            s.Add(new BossRule(BossBrain.Act, "hit", () => true) { OnStart = () => n++ })
             .Add(new BossRule(BossBrain.Act, "jab", () => true) { OnStart = () => n += 1000 });
            for (int i = 0; i < 200; i++)
            {
                int was = n;
                s.Decide(step);
                g.Tick(step, quiet: true);
                marks.Append(n == was ? '.' : n - was >= 1000 ? 'j' : 'h');
            }
            pattern = marks.ToString();
            return n;
        }
        int a = Starts("seed-a", out string patternA), again = Starts("seed-a", out string patternAgain), b = Starts("seed-b", out string patternB);
        Check(a % 1000 >= 70 && a % 1000 <= 130 && a / 1000 == 0, $"at a share of one half about half the decisions start the first attack, and a refused draw holds back every attack of that decision ({a % 1000} of 200, jab {a / 1000})");
        Check(patternA == patternAgain, "the same stream starts on the same decisions");
        Check(patternA != patternB && b > 0, "another stream starts on others");

        // ── Unbound: the rule set's own pace. ──
        var free = new BossRestGate(new BossDial { Unbound = true, Setting = float.NaN, RestSec = 0f, Burst = int.MaxValue, SameSkillGapSec = 0f, StartShare = 1f, ShotAimSec = 2f }, null);
        int freeHits = 0;
        var freeSet = new BossRuleSet { Gate = free };
        freeSet.RuleStarted += free.Started;
        freeSet.Add(new BossRule(BossBrain.Act, "hit", () => true) { OnStart = () => freeHits++, Cooldown = 0.25f });
        for (int i = 0; i < 16; i++) { freeSet.Decide(step); free.Tick(step, quiet: false); }
        Check(freeHits == 8 && !free.Resting, $"unbound, a rule starts as its own cooldown allows ({freeHits} in 2 s at 0.25 s)");
        return failures;
    }
}

/// <summary>
/// The measure of a boss's wish to attack (FOES.gdd §8.4b), as a fight shows it — read-only numbers for the
/// checks and the debug overlay:
/// <list type="bullet">
/// <item><b>attacking</b>: an attack or skill in wind-up, active or recovery — from each press of an
/// <see cref="BossRuleKind.Attack"/> or <see cref="BossRuleKind.FollowUp"/> rule for at least
/// <c>pressSec</c>, and for as long as that rule holds its channel or says its attack is under way
/// (<see cref="BossRule.Busy"/>);</item>
/// <item><b>a shot at the player</b>: a live shot of its side on the field (an <c>IRewindable</c> shot), for at
/// most <see cref="BossDial.ShotAimSec"/> after it was thrown;</item>
/// <item><b>an opening</b>: a stretch with neither. Counted when it ends, and only once it began after a threat
/// (the stretch before the first attack is not between attacks).</item>
/// </list>
/// The dial's gate rests on the same opening, so a boss that rests a burst out leaves an opening of at least
/// its rest. A learned policy that replaced the rule set would be scored on these numbers.
/// </summary>
public sealed class BossAggressionMeter
{
    private readonly List<(BossRule Rule, float Left)> _windows = new();
    private readonly List<float> _lengths = new();
    private bool _inOpening, _openingCounts;
    private float _opening, _shortest = float.MaxValue;

    public float WatchedSec { get; private set; }
    public float AttackSec { get; private set; }
    public float ShotSec { get; private set; }
    public float ThreatSec { get; private set; }
    public int Attacks { get; private set; }
    public int Openings { get; private set; }
    public float OpeningSec { get; private set; }
    public float LongestOpeningSec { get; private set; }

    /// <summary>The shortest opening that has ended (0 while none has).</summary>
    public float ShortestOpeningSec => Openings > 0 ? _shortest : 0f;

    /// <summary>The opening under way now (0 while it attacks or a shot flies).</summary>
    public float CurrentOpeningSec => _inOpening ? _opening : 0f;

    /// <summary>Every opening that has ended, in order (checks).</summary>
    public IReadOnlyList<float> OpeningLengths => _lengths;

    /// <summary>As of the last tick (an attack also from its press): an attack under way; shots of its in the air
    /// at the player; neither.</summary>
    public bool AttackOpen { get; private set; }
    public int ShotsOut { get; private set; }
    public bool Open => !AttackOpen && ShotsOut == 0;

    public float AttackShare => WatchedSec > 0f ? AttackSec / WatchedSec : 0f;
    public float ThreatShare => WatchedSec > 0f ? ThreatSec / WatchedSec : 0f;
    public float MeanOpeningSec => Openings > 0 ? OpeningSec / Openings : 0f;
    public float OpeningsPerMinute => WatchedSec > 0f ? Openings * 60f / WatchedSec : 0f;
    public float AttacksPerMinute => WatchedSec > 0f ? Attacks * 60f / WatchedSec : 0f;

    /// <summary>"attacking 18 % · threat 30 % · 9.6 openings/min, 3.1 s (2.5–4.0)".</summary>
    public string Line => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"attacking {AttackShare * 100f:0} % · threat {ThreatShare * 100f:0} % · {OpeningsPerMinute:0.#} openings/min, {MeanOpeningSec:0.0} s ({ShortestOpeningSec:0.0}–{LongestOpeningSec:0.0})");

    /// <summary>A rule started: an attack or a follow-up opens a window of at least <paramref name="pressSec"/>.</summary>
    public void Pressed(BossRule rule, float pressSec)
    {
        if (rule.Kind is not (BossRuleKind.Attack or BossRuleKind.FollowUp)) return;
        Attacks++;
        _windows.Add((rule, pressSec));
        AttackOpen = true;   // from the press: a blow the kit lands on it is never inside an opening
    }

    /// <summary>One physics tick of the fight: <paramref name="shotsOut"/> of its shots at the player.</summary>
    public void Tick(float dt, BossRuleSet rules, int shotsOut)
    {
        bool attacking = false;
        for (int i = _windows.Count - 1; i >= 0; i--)
        {
            (BossRule rule, float left) = _windows[i];
            bool holds = rules != null && rules.Holding(rule.Channel) == rule;
            bool busy = rule.Busy != null && rule.Busy();
            // Open for every tick it was open at the tick's start: a 0.4 s press is 0.4 s of attacking.
            if (left > 0f || holds || busy)
            {
                _windows[i] = (rule, left - dt);
                attacking = true;
            }
            else _windows.RemoveAt(i);
        }

        AttackOpen = attacking;
        ShotsOut = shotsOut;
        WatchedSec += dt;
        if (attacking) AttackSec += dt;
        if (shotsOut > 0) ShotSec += dt;
        if (Open)
        {
            if (!_inOpening)
            {
                _inOpening = true;
                _opening = 0f;
            }
            _opening += dt;
            return;
        }
        ThreatSec += dt;
        if (_inOpening && _openingCounts)
        {
            Openings++;
            OpeningSec += _opening;
            LongestOpeningSec = Math.Max(LongestOpeningSec, _opening);
            _shortest = Math.Min(_shortest, _opening);
            _lengths.Add(_opening);
        }
        _inOpening = false;
        _openingCounts = true;
    }

    /// <summary>The measure on a hand-driven clock: what counts as attacking, as a shot and as an opening.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add("BossAggressionMeter mismatch: " + what); }
        const float tick = 0.125f;   // a power of two: the sums below are exact
        var meter = new BossAggressionMeter();
        bool busy = false, holding = false;
        var set = new BossRuleSet();
        var hit = new BossRule(BossBrain.Act, "hit", () => false);
        var spin = new BossRule(BossBrain.Act, "spin", () => false) { Busy = () => busy };
        var pump = new BossRule(BossBrain.Act, "pump", () => false) { Kind = BossRuleKind.Upkeep };
        var hold = new BossRule(BossBrain.Act, "hold", () => holding) { Each = () => { } };
        set.Add(hit).Add(spin).Add(pump).Add(hold);
        set.RuleStarted += rule => meter.Pressed(rule, tick);

        for (int i = 0; i < 8; i++) meter.Tick(tick, set, 0);
        Check(meter.Openings == 0 && meter.CurrentOpeningSec == 1f, "the stretch before the first attack is no opening between attacks");
        meter.Pressed(pump, 0.5f);
        Check(meter.Open && meter.Attacks == 0, "upkeep is not an attack");
        meter.Pressed(hit, 0.5f);
        Check(!meter.Open && meter.Attacks == 1, "a press is an attack from the press, before the next tick");
        for (int i = 0; i < 4; i++) meter.Tick(tick, set, 0);
        Check(meter.AttackSec == 0.5f, $"a press counts as attacking for its whole press time ({meter.AttackSec} s of 0.5)");
        meter.Tick(tick, set, 0);
        Check(meter.Open && meter.Openings == 0, "after its press time the field is open again");
        meter.Tick(tick, set, 1);
        meter.Tick(tick, set, 1);
        Check(meter.Openings == 1 && meter.ShortestOpeningSec == tick, "an opening between two threats is counted when it ends, as long as it lasted");
        Check(meter.ShotSec == 0.25f && meter.AttackSec == 0.5f && meter.ThreatSec == 0.75f, "a shot in the air is a threat and not an attack");
        busy = true;
        meter.Pressed(spin, tick);
        for (int i = 0; i < 6; i++) meter.Tick(tick, set, 0);
        Check(!meter.Open && meter.AttackSec == 1.25f, "an attack its kit says is under way stays open past its press");
        busy = false;
        meter.Tick(tick, set, 0);
        Check(meter.Open, "and closes once it is over");
        holding = true;
        set.Decide(tick);
        for (int i = 0; i < 4; i++)
        {
            set.Decide(tick);
            meter.Tick(tick, set, 0);
        }
        Check(!meter.Open && set.Holding(BossBrain.Act) == hold, "a rule that holds its channel keeps its attack open");
        holding = false;
        set.Decide(tick);
        meter.Tick(tick, set, 0);
        Check(meter.Open && meter.Openings == 2, "and lets go with it");
        meter.Reset();
        Check(meter.WatchedSec == 0f && meter.Openings == 0 && meter.Attacks == 0 && meter.ShortestOpeningSec == 0f, "a reset starts a new watch");
        return failures;
    }

    /// <summary>Start a new watch (a check measures from here): the totals go, the windows stay.</summary>
    public void Reset()
    {
        WatchedSec = AttackSec = ShotSec = ThreatSec = OpeningSec = LongestOpeningSec = 0f;
        Attacks = Openings = 0;
        _shortest = float.MaxValue;
        _lengths.Clear();
        _inOpening = false;
        _openingCounts = false;
        _opening = 0f;
    }
}

/// <summary>
/// The shots on the field, for the measure: every <see cref="IRewindable"/> whose kind is a shot (a head, a seed, a
/// bubble, a star, a coin…) — the same things the field's tape knows, so a new kit's shot is seen with nothing to
/// register. A shot is "born" on the tick it turns live (a pooled bubble is born each time it is fired).
/// </summary>
public sealed class BossShotWatch
{
    private sealed class Entry
    {
        public Node Node;
        public IRewindable Thing;
        public bool WasLive;
        public float BornAt;
    }

    private readonly List<Entry> _shots = new();
    private float _clock;

    public void Watch(Node node)
    {
        if (node is not IRewindable thing || thing.RewindKind != RewindKind.Shot) return;
        foreach (Entry e in _shots) if (e.Node == node) return;
        _shots.Add(new Entry { Node = node, Thing = thing });
    }

    /// <summary>Every shot already on the field (once, as the brain enters the tree).</summary>
    public void WatchTree(Node root)
    {
        if (root == null) return;
        Watch(root);
        foreach (Node child in root.GetChildren()) WatchTree(child);
    }

    /// <summary>One tick: how many live shots of <paramref name="side"/> were thrown less than
    /// <paramref name="aimSec"/> ago.</summary>
    public int Count(float dt, CombatSide side, float aimSec)
    {
        _clock += dt;
        int n = 0;
        for (int i = _shots.Count - 1; i >= 0; i--)
        {
            Entry e = _shots[i];
            if (!GodotObject.IsInstanceValid(e.Node) || e.Node.IsQueuedForDeletion())
            {
                _shots.RemoveAt(i);
                continue;
            }
            bool live = e.Thing.RewindLive;
            if (live && !e.WasLive) e.BornAt = _clock;
            e.WasLive = live;
            if (live && e.Thing.RewindSide == side && _clock - e.BornAt < aimSec) n++;
        }
        return n;
    }
}
