namespace Fableland.Bosses.Dev;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Map;
using Fableland.Missions;
using Fableland.Run;
using Fableland.Realms;
using Fableland.MapCreation.Runtime;

/// <summary>
/// Headless check for a boss's wish to attack (FOES.gdd §8.4b; the owner, 2026-12-13: "BOSS的攻击欲望太强了 …
/// 我们需要一个系统来衡量BOSS的攻击欲望"):
///
///     Godot --headless --path . res://Scenes/Bosses/BossAggressionCheck.tscn      # exit 0 = clean
///
/// 1. Logic: the dial's gate on a rule set of its own (<see cref="BossRestGate.SelfTest"/>) and the scheduler.
/// 2. The table: for every story, node level and foe level the setting is the files' own sum, read from their raw
///    trees; the dial runs the right way between its rows; every boss row, fielded, reads the setting its story,
///    node, day and file give; and a boss fielded through the real arena reads its debug story's.
/// 3. The pace: every boss with a brain against a player who stands in its reach, at a low setting, at the top and
///    unbound: the measure follows the dial (lower: less attacking, every opening at least the rest; higher: more),
///    and no blow lands inside an opening.
/// 4. At rest a boss still moves (PumpKing back to his perch, Pomegraknight after a player who walks off) and still
///    defends itself (PumpKing's Soul Form from a player in his face).
/// 5. BOSS PumpKing throws one head at a time; each throw's angle off his aim is inside his file's range, spread
///    across it, and the same for the same seed.
/// 6. At friendship's 4-1 in the first ten days a player walks up to him between two attacks; and the measured
///    uptime and openings of his fight for each story, early and late, print as `aggr` lines — the design doc's.
/// Each failure prints on its own `FAIL` line; measured numbers print as `aggr` lines.
/// </summary>
public partial class BossAggressionCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;

    private const int SpeedUp = 8;
    private const float Tick = 1f / 60f;
    private const string PlayerScene = "res://Scenes/Pomegraknight.tscn";
    private const string ProbeSource = "aggr.probe";

    /// <summary>The floor's top, and the stage's width: one long floor walled at both ends.</summary>
    private static readonly float FloorY = Units.Px(18.75f);
    private static readonly float StageWidth = Units.Px(90f);

    /// <summary>A low setting (friendship's at a realm's 4-1 in the first ten days) and the top.</summary>
    private const float LowSetting = 0.2f, HighSetting = 1f;

    /// <summary>How long the pace of one boss at one setting is measured, and the story table's fights.</summary>
    private const float PaceSeconds = 24f, StorySeconds = 45f;

    private ArenaRealmSpaces _realmSpaces;

    public override async void _Ready()
    {
        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            Absorb("BossRestGate", BossRestGate.SelfTest());
            Absorb("BossAggressionMeter", BossAggressionMeter.SelfTest());
            Absorb("BossRuleSet", BossRuleSet.SelfTest());
            CheckTheTable();
            PrepareRealmSpaces();

            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(1);
            await ProbeFieldedBossesReadTheTable();
            await ProbeTheArenaReadsItsStory();
            await ProbeThePace();
            await ProbeAtRest();
            await ProbePumpKingThrows();
            await ProbeWalkUp();
            await ProbeTheStories();
        }
        catch (Exception e)
        {
            _problems.Add("aggression check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }

        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"BossAggressionCheck: OK ({_checks} checks, {BossTable.All.Count} boss(es))"
            : $"BossAggressionCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private void Absorb(string suite, List<string> failures)
    {
        _checks++;
        foreach (string failure in failures) _problems.Add(suite + ": " + failure);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private static string F(float v, string format = "0.00") => v.ToString(format, CultureInfo.InvariantCulture);
    private static float Metres(float px) => px / Units.PixelsPerMeter;

    // ---------------------------------------------------------------- 2. the table

    /// <summary>A number at a key path of a merged file's raw tree (not through the typed reader).</summary>
    private static float Raw(string path, params string[] keys)
    {
        JsonNode node = Balance.Raw(path);
        foreach (string key in keys) node = node?[key];
        return node is JsonValue value ? (float)value.GetValue<double>() : float.NaN;
    }

    private static float RawDay(int foeLevel)
    {
        var days = (JsonArray)Balance.Raw(BossAggressionNumbers.Path)["dayByFoeLevel"];
        return (float)days[Math.Clamp(foeLevel, 1, days.Count) - 1]!.GetValue<double>();
    }

    private static float RawLevel(int level) => Raw(BossAggressionNumbers.Path, "nodeLevel",
        level >= 6 ? "zone6Core" : level == 5 ? "zone6Gate" : "realm");

    /// <summary>The setting computed from the files' raw numbers, as the design says: (story + node + day) × the
    /// boss's scale, held to [0, 1].</summary>
    private static float Expected(string story, int nodeLevel, int foeLevel, float scale) =>
        Mathf.Clamp((Raw(StoryTable.OrDefault(story).NumbersPath, "bosses", "aggression") + RawLevel(nodeLevel) + RawDay(foeLevel)) * scale, 0f, 1f);

    private void CheckTheTable()
    {
        int levels = Balance.Load<FoeLevelsNumbers>(FoeLevelsNumbers.Path).Levels.Length;
        int cells = 0, wrong = 0;
        string firstWrong = "";
        var rows = new List<string>();
        foreach (StoryDef story in StoryTable.All)
        {
            var line = new List<string>();
            foreach (int node in new[] { 4, 5, 6 })
                for (int foe = 1; foe <= levels; foe++)
                {
                    cells++;
                    float read = BossAggression.Setting(story.Id, node, BossRole.Realm, foe, 1f);
                    float want = Expected(story.Id, node, foe, 1f);
                    if (Mathf.Abs(read - want) > 1e-5f)
                    {
                        wrong++;
                        if (firstWrong.Length == 0) firstWrong = $"{story.Id}, LV{node}, foe level {foe}: read {read}, the files say {want}";
                    }
                    if (node == 4 && (foe == 1 || foe == 6)) line.Add($"4-1 day{(foe == 1 ? " 1-10" : "s 41+")} {F(read)}");
                    if (foe == (node == 5 ? 7 : 8) && node > 4) line.Add($"{(node == 5 ? "gate" : "core")} {F(read)}");
                }
            rows.Add($"{story.Id} {string.Join(" · ", line)}");
        }
        Expect(wrong == 0, $"the table: {wrong} of {cells} settings are not the files' sum (story + node + day), e.g. {firstWrong}");
        Expect(BossAggression.Setting(StoryTable.Friendship, 4, BossRole.Realm, 1, 1f) <= BossAggression.Setting(StoryTable.Adventure, 4, BossRole.Realm, 1, 1f)
               && BossAggression.Setting(StoryTable.Adventure, 4, BossRole.Realm, 1, 1f) <= BossAggression.Setting(StoryTable.Tribulation, 4, BossRole.Realm, 1, 1f),
            "the table: a harder story must never give its bosses less wish to attack (friendship ≤ adventure ≤ tribulation)");
        Expect(Mathf.IsEqualApprox(BossAggression.StoryPart(StoryTable.Catastrophe), BossAggression.StoryPart(StoryTable.Tribulation))
               && Mathf.IsEqualApprox(BossAggression.StoryPart(StoryTable.Annihilation), BossAggression.StoryPart(StoryTable.Tribulation)),
            "the table: catastrophe and annihilation are told as tribulation until they are written");
        Expect(BossAggression.StoryPart("no-such-story") == BossAggression.StoryPart(StoryTable.Friendship),
            "the table: a story this build does not know reads as the gentlest");
        Expect(BossAggression.Setting(StoryTable.Friendship, 0, BossRole.Zone6Final, 8, 1f) == BossAggression.Setting(StoryTable.Friendship, 6, BossRole.Realm, 8, 1f)
               && BossAggression.Setting(StoryTable.Friendship, 0, BossRole.Zone6Mini, 7, 1f) == BossAggression.Setting(StoryTable.Friendship, 5, BossRole.Realm, 7, 1f),
            "the table: with no node named, a zone-6 boss's role gives its node (a mini-boss a gate, the final boss the core)");

        // The dial between its rows: at a row its numbers are the row's; across the range they never run backwards.
        foreach (BossDialRow row in BossAggression.File.Dial)
        {
            BossDial at = BossAggression.At(row.Setting);
            Expect(Mathf.IsEqualApprox(at.RestSec, row.RestSec) && at.Burst == row.Burst && Mathf.IsEqualApprox(at.SameSkillGapSec, row.SameSkillGapSec)
                   && Mathf.IsEqualApprox(at.StartShare, row.StartShare),
                $"the dial: at its row {F(row.Setting)} it must give the row's numbers (rest {F(at.RestSec)} / {F(row.RestSec)}, burst {at.Burst} / {row.Burst})");
        }
        BossDial last = BossAggression.At(0f);
        bool monotone = true;
        string broke = "";
        for (int i = 1; i <= 40; i++)
        {
            BossDial next = BossAggression.At(i / 40f);
            bool ok = next.RestSec <= last.RestSec + 1e-5f && next.SameSkillGapSec <= last.SameSkillGapSec + 1e-5f
                      && next.StartShare >= last.StartShare - 1e-5f && next.Burst >= last.Burst;
            if (!ok && monotone) broke = $"from {F(last.Setting)} to {F(next.Setting)}";
            monotone &= ok;
            last = next;
        }
        Expect(monotone, $"the dial: a higher setting must rest no longer, wait no longer for one attack again, start no less readily and burst no less ({broke})");
        BossDial gentle = BossAggression.At(LowSetting), fierce = BossAggression.At(HighSetting);
        Expect(gentle.RestSec > fierce.RestSec && gentle.StartShare < fierce.StartShare && gentle.Burst <= fierce.Burst,
            "the dial: the low setting must rest longer and start less readily than the top");
        foreach (string row in rows) GD.Print($"  aggr     table          {row}");
        GD.Print($"  aggr     dial           low  {gentle.Line}");
        GD.Print($"  aggr     dial           top  {fierce.Line}");
    }

    /// <summary>Every boss row, fielded with a story, a node and a foe level, reads the setting the files give —
    /// its own <c>boss.aggressionScale</c> included — and a check's own dial when it is handed one.</summary>
    private async Task ProbeFieldedBossesReadTheTable()
    {
        (string Story, int Node, int Foe)[] cases =
        {
            (StoryTable.Friendship, 4, 1), (StoryTable.Adventure, 4, 3), (StoryTable.Tribulation, 4, 6),
            (StoryTable.Annihilation, 5, 7), (StoryTable.Friendship, 6, 8), (null, 0, 2),
        };
        int fielded = 0;
        var off = new List<string>();
        foreach (BossDef def in BossTable.All)
        {
            float scale = Raw(def.NumbersPath, "boss", "aggressionScale");
            foreach ((string story, int node, int foe) in cases)
            {
                Node2D stage = BuildStage();
                CharacterController boss = SpawnBoss(stage, def, Units.Px(40f), new BossArena(new[] { Floor(40f) }, 0) { Story = story, NodeLevel = node }, foe);
                BossBrain brain = boss?.GetNodeOrNull<BossBrain>("BossBrain");
                await Ticks(1);
                int level = node is >= 4 and <= 6 ? node : def.Role == BossRole.Zone6Final ? 6 : def.Role == BossRole.Zone6Mini ? 5 : 4;
                float want = Expected(story, level, foe, scale);
                if (brain == null || brain.Dial.Unbound || Mathf.Abs(brain.Dial.Setting - want) > 1e-4f)
                    off.Add($"{def.Id} ({story ?? "no story"}, LV{node}, foe {foe}): {(brain == null ? "no brain" : brain.Dial.Unbound ? "unbound" : F(brain.Dial.Setting))}, the files say {F(want)}");
                fielded++;
                Strike(stage);
                await Ticks(1);
                // Only the first case for every boss but the first: the others are the same code with another row.
                if (def != BossTable.All[0]) break;
            }
        }
        Expect(off.Count == 0, $"fielded: a boss must read its story's, node's and day's setting, times its file's scale — {string.Join("; ", off.Take(4))}");

        // Every shipped file's scale is 1, so the probe above cannot tell a scale that is read from one that is not:
        // read the Boar's file with its scale at 0.5 (the loader's text swapped for this probe, then put back).
        Func<string, string> read = Balance.ReadText;
        string boarFile = Balance.FileOf(BossTable.Boar.NumbersPath);
        float halved = float.NaN, boarWant = float.NaN, boarScale = float.NaN;
        try
        {
            Balance.ReadText = file => file == boarFile ? read(file)?.Replace("\"aggressionScale\": 1", "\"aggressionScale\": 0.5") : read(file);
            Balance.Forget();
            boarScale = Raw(BossTable.Boar.NumbersPath, "boss", "aggressionScale");
            boarWant = Expected(StoryTable.Tribulation, 5, 7, boarScale);
            Node2D boarStage = BuildStage();
            CharacterController boar = SpawnBoss(boarStage, BossTable.Boar, Units.Px(40f), new BossArena(new[] { Floor(40f) }, 0) { Story = StoryTable.Tribulation, NodeLevel = 5 }, 7);
            await Ticks(1);
            halved = boar.GetNode<BossBrain>("BossBrain").Dial.Setting;
            Strike(boarStage);
            await Ticks(1);
        }
        finally
        {
            Balance.ReadText = read;
            Balance.Forget();
        }
        Expect(Mathf.IsEqualApprox(boarScale, 0.5f) && Mathf.Abs(halved - boarWant) < 1e-4f && halved < Expected(StoryTable.Tribulation, 5, 7, 1f),
            $"fielded: a boss's own file scales its setting — the Boar's read at boss.aggressionScale {F(boarScale)} fields at {F(halved)}, the files say {F(boarWant)}");

        // A check's own dial wins over the table.
        Node2D own = BuildStage();
        CharacterController pk = SpawnBoss(own, BossTable.PumpKing, Units.Px(40f), new BossArena(new[] { Floor(40f) }, 0) { Story = StoryTable.Tribulation, Dial = BossAggression.At(0.9f) });
        await Ticks(1);
        BossBrain pkBrain = pk.GetNode<BossBrain>("BossBrain");
        Expect(Mathf.IsEqualApprox(pkBrain.Dial.Setting, 0.9f), $"fielded: a dial handed to the fight must be the one used ({F(pkBrain.Dial.Setting)})");
        Expect(pkBrain.Rules.Rules.Any(r => r.Name == BossBrain.RestRule && r.Kind == BossRuleKind.Rest),
            "fielded: every brain must have the rule \"rest\", the hands' last resort");
        Strike(own);
        await Ticks(2);
        GD.Print($"  aggr     fielded        {fielded} fielded bosses read the files' setting (story + node + day, × each file's boss.aggressionScale)");
    }

    /// <summary>The real arena, staged as debug mode stages a boss, told in tribulation on a late day: the boss's
    /// brain reads that story, the 4-1's level and the day's foe level (GameManager → BossMission → its arena).</summary>
    private async Task ProbeTheArenaReadsItsStory()
    {
        BossDef def = BossTable.PumpKing;
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Boss;
        arena.DebugNodeLevel = 4;
        arena.DebugBossId = def.Id;
        arena.DebugFoeLevel = 6;
        arena.DebugStory = StoryTable.Tribulation;
        arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(arena);
        BossBrain brain = null;
        for (int i = 0; i < 60 * 4 && brain == null; i++)
        {
            await Ticks(1);
            foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.EnemyGroup))
                if (node is Fableland.Bosses.BossPumpKing found) brain = found.GetNodeOrNull<BossBrain>("BossBrain");
        }
        float want = Expected(StoryTable.Tribulation, 4, 6, Raw(def.NumbersPath, "boss", "aggressionScale"));
        Expect(brain != null && !brain.Dial.Unbound && Mathf.Abs(brain.Dial.Setting - want) < 1e-4f,
            $"the arena: told in tribulation on foe level 6, its boss must read {F(want)} ({(brain == null ? "no boss" : F(brain.Dial.Setting))}; {brain?.Dial.Source})");
        Expect(arena.Story == StoryTable.Tribulation, $"the arena: its story must be the one it was told in ('{arena.Story}')");
        GD.Print($"  aggr     the arena      a debug fight told in tribulation on foe level 6: {brain?.Dial.Line} ({brain?.Dial.Source})");
        GetTree().Paused = false;
        arena.QueueFree();
        await Ticks(3);
    }

    // ---------------------------------------------------------------- 3. the pace

    /// <summary>Where a player stands to be in each boss's reach on the flat: the distance across, in metres.</summary>
    private static readonly (BossDef Def, float AcrossM)[] Reach =
    {
        (BossTable.PumpKing, 4f),        // a level throw lands ~3.7 m out; under 5 m he pumps nothing; one perch: no Soul Form away
        (BossTable.Pomegraknight, 3f),   // in her slash's 4.06 m, in Blush's 6 m
        (BossTable.Pixolotl, 7f),        // in her 9 m across, out of her 4 m keep-away
        (BossTable.Cleopastar, 12f),     // in her 18 m across, out of her 7 m keep-away
        (BossTable.Ferryman, 3f),        // in his oar's 5 m
        (BossTable.Asura, 2.5f),         // in his flurry's 3.5 m
        (BossTable.Mara, 3f),            // in his claws' 4 m
    };

    private sealed class Pace
    {
        public BossDial Dial;
        public float AttackShare, ThreatShare, MeanOpening, ShortestOpening, LongestOpening, OpeningsPerMinute, AttacksPerMinute;
        public int Attacks, Openings, Rests, Hesitations, BlowsInOpenings, ShotsInOpenings, Hits;
        public string Blows = "";
        public List<float> Lengths = new();
        public string Starts = "";
        public string Line => $"attacking {F(AttackShare * 100f, "0")} % · threat {F(ThreatShare * 100f, "0")} % · {F(AttacksPerMinute, "0.#")} attacks/min · {Openings} openings ({F(OpeningsPerMinute, "0.#")}/min) {F(MeanOpening, "0.0")} s ({F(ShortestOpening, "0.0")}–{F(LongestOpening, "0.0")})";
    }

    private async Task ProbeThePace()
    {
        foreach ((BossDef def, float across) in Reach)
        {
            Pace low = await MeasurePace(def, across, BossAggression.At(LowSetting), PaceSeconds, ringLive: false);
            Pace high = await MeasurePace(def, across, BossAggression.At(HighSetting), PaceSeconds, ringLive: false);
            Pace free = await MeasurePace(def, across, BossAggression.Unbound, PaceSeconds, ringLive: false);
            string who = def.DisplayName;

            Expect(low.Attacks >= 2 && low.Openings >= 1,
                $"pace: {who} at {F(LowSetting)} against a player in its reach attacked {low.Attacks} time(s) with {low.Openings} opening(s) between in {PaceSeconds:0} s (the probe's premise)");
            Expect(low.AttackShare < high.AttackShare,
                $"pace: {who} must attack less at the low setting than at the top (attacking {F(low.AttackShare * 100f, "0.0")} % at {F(LowSetting)}, {F(high.AttackShare * 100f, "0.0")} % at {F(HighSetting)})");
            Expect(low.AttacksPerMinute < high.AttacksPerMinute,
                $"pace: {who} must start fewer attacks at the low setting ({F(low.AttacksPerMinute, "0.0")}/min) than at the top ({F(high.AttacksPerMinute, "0.0")}/min)");
            float floor = low.Dial.RestSec - 2f * Tick;
            Expect(low.Openings == 0 || low.ShortestOpening >= floor,
                $"pace: {who}'s openings at {F(LowSetting)} must last at least the rest the dial states ({F(low.Dial.RestSec, "0.0")} s): the shortest was {F(low.ShortestOpening)} s of [{string.Join(", ", low.Lengths.Select(l => F(l, "0.0")))}]");
            Expect(free.AttackShare + 0.02f >= low.AttackShare,
                $"pace: unbound, {who} keeps its rules' own pace, never slower than at the low setting ({F(free.AttackShare * 100f, "0.0")} % against {F(low.AttackShare * 100f, "0.0")} %)");
            foreach ((string name, Pace p) in new[] { ("low", low), ("top", high), ("unbound", free) })
                Expect(p.BlowsInOpenings == 0,
                    $"pace: {who} ({name}): {p.BlowsInOpenings} blow(s) landed on the player inside an opening — an attack the measure did not see ({p.Blows})");
            GD.Print($"  aggr     pace           {def.Id,-18} at {F(LowSetting)}: {low.Line}; rests {low.Rests}, held back {low.Hesitations} decision(s) · {low.Starts}");
            GD.Print($"  aggr     pace           {def.Id,-18} at {F(HighSetting)}: {high.Line} · {high.Starts}");
            GD.Print($"  aggr     pace           {def.Id,-18} unbound: {free.Line} · {free.Starts}");
        }
    }

    /// <summary>One boss on the flat at <paramref name="dial"/>, a player standing <paramref name="acrossM"/> to its
    /// left — kept in place (no shove, no stun) and alive (a deep pool of HP), so every hit lands and is heard — and
    /// its fight measured for <paramref name="seconds"/> by the brain's own meter.</summary>
    private async Task<Pace> MeasurePace(BossDef def, float acrossM, BossDial dial, float seconds, bool ringLive,
        string seed = null, string story = null, int foeLevel = 1)
    {
        Node2D stage = BuildStage();
        float bossX = Units.Px(50f);
        CharacterController player = StillPlayer(stage, bossX - Units.Px(acrossM));
        var arena = new BossArena(new[] { Floor(50f) }, 0) { Dial = dial, Story = story, NodeLevel = 4, Rng = new DetRandom(seed ?? "aggr:" + def.Id) };
        CharacterController boss = SpawnBoss(stage, def, bossX, arena, foeLevel);
        BossBrain brain = boss.GetNode<BossBrain>("BossBrain");
        var pace = new Pace { Dial = brain.Dial };
        void Landed(HitCue hit)
        {
            if (!ReferenceEquals(hit.Victim, player)) return;
            pace.Hits++;
            // Inside an opening (two ticks into it: a burst's own blast lands as its shot ends).
            if (!brain.Meter.Open || brain.Meter.CurrentOpeningSec <= 2f * Tick) return;
            if (hit.Ranged) pace.ShotsInOpenings++;
            else
            {
                pace.BlowsInOpenings++;
                if (pace.BlowsInOpenings <= 3) pace.Blows += $"{hit.AttackOwner}/{hit.AttackAction} {F(brain.Meter.CurrentOpeningSec)} s into an opening; ";
            }
        }
        await Ticks(30);                                // landed, facing, the first decision made
        brain.Meter.Reset();
        int rests = brain.Gate.Rests, held = brain.Gate.Hesitations;
        var startsBefore = brain.Rules.Rules.ToDictionary(r => r, r => r.Starts);
        CueBus.HitLanded += Landed;
        try
        {
            int ticks = Mathf.RoundToInt(seconds * 60f);
            for (int i = 0; i < ticks && GodotObject.IsInstanceValid(boss) && !boss.IsDefeated; i++)
            {
                if (!ringLive && boss.UltCharge > 0f) boss.DrainUltCharge(boss.UltCharge);
                await Ticks(1);
            }
        }
        finally
        {
            CueBus.HitLanded -= Landed;
        }
        BossAggressionMeter m = brain.Meter;
        pace.AttackShare = m.AttackShare;
        pace.ThreatShare = m.ThreatShare;
        pace.MeanOpening = m.MeanOpeningSec;
        pace.ShortestOpening = m.ShortestOpeningSec;
        pace.LongestOpening = m.LongestOpeningSec;
        pace.OpeningsPerMinute = m.OpeningsPerMinute;
        pace.AttacksPerMinute = m.AttacksPerMinute;
        pace.Attacks = m.Attacks;
        pace.Openings = m.Openings;
        pace.Lengths = m.OpeningLengths.ToList();
        pace.Rests = brain.Gate.Rests - rests;
        pace.Hesitations = brain.Gate.Hesitations - held;
        pace.Starts = string.Join(", ", brain.Rules.Rules
            .Where(r => r.Kind is BossRuleKind.Attack or BossRuleKind.FollowUp or BossRuleKind.Defence && r.Starts > startsBefore[r])
            .Select(r => $"{r.Name} {r.Starts - startsBefore[r]}"));
        Strike(stage);
        await Ticks(2);
        return pace;
    }

    // ---------------------------------------------------------------- 4. at rest

    /// <summary>A rest that lasts the whole probe: one attack, then sixty seconds of quiet before the next.</summary>
    private static BossDial LongRest => new()
    {
        Setting = 0f, RestSec = 60f, Burst = 1, SameSkillGapSec = 0f, StartShare = 1f,
        ShotAimSec = BossAggression.File.ShotAimSec, Source = "the check's long rest",
    };

    private async Task ProbeAtRest()
    {
        // --- PumpKing, two perches 18 m apart: one throw, then resting; displaced, he walks back to his perch; a
        // player in his face, and he leaves in Soul Form — while the rest holds every attack back.
        Node2D stage = BuildStage();
        Vector2 home = Floor(50f), other = Floor(32f);
        CharacterController player = StillPlayer(stage, Units.Px(46f));
        CharacterController boss = SpawnBoss(stage, BossTable.PumpKing, home.X, new BossArena(new[] { home, other }, 0) { Dial = LongRest, Rng = new DetRandom("aggr:rest") });
        var king = (PumpKing)boss;
        BossBrain brain = boss.GetNode<BossBrain>("BossBrain");
        BossRule bowl = Rule(brain, "bowl"), prison = Rule(brain, "black prison"), away = Rule(brain, "soul away");
        for (int i = 0; i < 60 * 6 && !brain.Gate.Resting; i++) await Ticks(1);
        Expect(brain.Gate.Resting && bowl.Starts == 1, $"at rest: premise — PumpKing must throw once and rest (resting {brain.Gate.Resting}, thrown {bowl.Starts})");
        for (int i = 0; i < 60 * 3 && king.HasLiveHead; i++) await Ticks(1);
        player.GlobalPosition = new Vector2(Units.Px(20f), player.GlobalPosition.Y);   // away: no pressure while he walks
        // His hands while he rests, over a second and a half (he may be pumping at any one instant): the rule "rest"
        // whenever nothing else wants them, never an attack.
        bool restHeld = false;
        string attackHeld = null;
        for (int i = 0; i < 90; i++)
        {
            await Ticks(1);
            BossRule holder = brain.Rules.Holding(BossBrain.Act);
            restHeld |= holder?.Name == BossBrain.RestRule;
            if (holder != null && holder.Kind == BossRuleKind.Attack) attackHeld ??= holder.Name;
        }
        Expect(restHeld && attackHeld == null,
            $"at rest: his hands must hold the rule \"rest\" when nothing else wants them, and never an attack (rest held: {restHeld}; an attack held: {attackHeld ?? "none"}; {brain.Describe()})");
        StandAt(boss, new Vector2(home.X - Units.Px(5f), FloorY));
        int back = -1;
        for (int i = 0; i < 60 * 5 && back < 0; i++)
        {
            await Ticks(1);
            if (Mathf.Abs(boss.GlobalPosition.X - home.X) < Units.Px(1f)) back = i + 1;
        }
        Expect(back >= 0 && brain.Gate.Resting, $"at rest: displaced 5 m he must walk back to his perch while he rests (back after {back * Tick:0.0} s, resting {brain.Gate.Resting})");

        // In his face, level: the pressure builds and Soul Form takes him away, rest or not.
        int awayBefore = away.Starts, thrownBefore = bowl.Starts, prisonBefore = prison.Starts;
        int fled = -1;
        bool restingAtFlight = false;
        for (int i = 0; i < 60 * 5 && fled < 0; i++)
        {
            if (king.CurrentState != PumpKing.PKState.Soul) player.GlobalPosition = new Vector2(boss.GlobalPosition.X - Units.Px(2f), player.GlobalPosition.Y);
            bool resting = brain.Gate.Resting;
            await Ticks(1);
            if (away.Starts > awayBefore) { fled = i + 1; restingAtFlight = resting; }
        }
        Expect(fled >= 0 && restingAtFlight, $"at rest: a player in his face must still send him away in Soul Form while he rests (fled {(fled >= 0 ? $"after {fled * Tick:0.0} s" : "never")}, resting then {restingAtFlight})");
        Expect(bowl.Starts == thrownBefore && prison.Starts == prisonBefore, $"at rest: no attack may start while he rests (bowl {bowl.Starts - thrownBefore}, prison {prison.Starts - prisonBefore} more)");
        GD.Print($"  aggr     at rest        PumpKing resting: walks 5 m back to his perch in {back * Tick:0.0} s; a player in his face sends him off in Soul Form after {fled * Tick:0.0} s; no attack started");
        Strike(stage);
        await Ticks(2);

        // --- Pomegraknight: one cut, then resting; the player is set down 15 m off, she follows; in her reach for long
        // past her tell, she cuts no more.
        stage = BuildStage();
        player = StillPlayer(stage, Units.Px(47f));
        boss = SpawnBoss(stage, BossTable.Pomegraknight, Units.Px(50f), new BossArena(new[] { Floor(50f) }, 0) { Dial = LongRest, Rng = new DetRandom("aggr:rest2") });
        brain = boss.GetNode<BossBrain>("BossBrain");
        BossRule slash = Rule(brain, "slash"), blush = Rule(brain, "blush");
        for (int i = 0; i < 60 * 6 && !brain.Gate.Resting; i++) await Ticks(1);
        Expect(brain.Gate.Resting, "at rest: premise — Pomegraknight must cut (or blush) once and rest");
        for (int i = 0; i < 60 * 4 && brain.Meter.AttackOpen; i++) await Ticks(1);
        int cuts = slash.Starts + blush.Starts;
        player.GlobalPosition = new Vector2(Units.Px(35f), player.GlobalPosition.Y);
        float gap0 = Mathf.Abs(boss.GlobalPosition.X - player.GlobalPosition.X);
        int caught = -1;
        for (int i = 0; i < 60 * 4 && caught < 0; i++)
        {
            await Ticks(1);
            if (Mathf.Abs(boss.GlobalPosition.X - player.GlobalPosition.X) < Units.Px(4f)) caught = i + 1;
        }
        Expect(caught >= 0 && brain.Gate.Resting, $"at rest: a player set down 15 m off must still be followed while she rests (in reach after {caught * Tick:0.0} s, from {Metres(gap0):0.0} m; resting {brain.Gate.Resting})");
        await Ticks(60 * 2);
        Expect(slash.Starts + blush.Starts == cuts, $"at rest: two seconds in her reach, past her tell, she must cut no more while she rests ({slash.Starts + blush.Starts - cuts} more)");
        GD.Print($"  aggr     at rest        Pomegraknight resting: back in reach of a player set down 15 m off in {caught * Tick:0.0} s; no cut while she rests");
        Strike(stage);
        await Ticks(2);
    }

    // ---------------------------------------------------------------- 5. one head at a time, a few degrees off

    private sealed class Throws
    {
        public readonly List<float> Jitters = new();      // the brain's draws, degrees
        public readonly List<float> Measured = new();     // the thrown head's angle off his aim, degrees (from its cue)
        public readonly List<int> HeadsPerThrow = new();
        public int MaxLive;
    }

    private async Task ProbePumpKingThrows()
    {
        float range = Fableland.Bosses.BossPumpKing.AimJitterDegrees;
        Expect(Fableland.Bosses.BossPumpKing.BossHeadsPerThrow == 1, $"throws: his file must send one head a throw ({Fableland.Bosses.BossPumpKing.BossHeadsPerThrow})");
        Expect(range > 0f && range <= 10f, $"throws: his file's aimJitterDeg must be a few degrees ({F(range, "0.0")})");
        Throws a = await WatchThrows("aggr:throws-a", 10);
        Throws again = await WatchThrows("aggr:throws-a", 6);
        Throws b = await WatchThrows("aggr:throws-b", 6);

        Expect(a.Jitters.Count >= 8, $"throws: premise — 10 throws were wanted, {a.Jitters.Count} seen");
        Expect(a.HeadsPerThrow.Count > 0 && a.HeadsPerThrow.All(n => n == 1) && a.MaxLive == 1,
            $"throws: one head at a time — heads per throw [{string.Join(", ", a.HeadsPerThrow)}], at most {a.MaxLive} out at once");
        Expect(a.Jitters.All(j => Mathf.Abs(j) <= range + 1e-4f), $"throws: every angle off his aim must be inside ±{F(range, "0.0")}° ([{string.Join(", ", a.Jitters.Select(j => F(j, "0.0")))}])");
        float spread = a.Jitters.Count > 0 ? a.Jitters.Max() - a.Jitters.Min() : 0f;
        Expect(spread >= range, $"throws: the angles must spread across his range, not cluster ({F(spread, "0.0")}° over {a.Jitters.Count} throws, his range ±{F(range, "0.0")}°)");
        Expect(a.Measured.Count == a.Jitters.Count && a.Measured.Zip(a.Jitters, (m, j) => Mathf.Abs(m - j)).All(d => d < 0.05f),
            $"throws: the head must fly off as he turned it — measured [{string.Join(", ", a.Measured.Select(j => F(j, "0.0")))}], drawn [{string.Join(", ", a.Jitters.Select(j => F(j, "0.0")))}]");
        int same = Math.Min(a.Jitters.Count, again.Jitters.Count);
        Expect(same >= 4 && a.Jitters.Take(same).SequenceEqual(again.Jitters.Take(same)), $"throws: the same seed must throw the same angles ({same} compared)");
        int other = Math.Min(a.Jitters.Count, b.Jitters.Count);
        Expect(other >= 4 && !a.Jitters.Take(other).SequenceEqual(b.Jitters.Take(other)), "throws: another seed must throw other angles");
        GD.Print($"  aggr     throws         one head a throw ({a.HeadsPerThrow.Count} throws), off his aim by [{string.Join(", ", a.Jitters.Select(j => F(j, "0.0")))}]° (±{F(range, "0.0")}°, the same for the same seed)");
    }

    /// <summary>BOSS PumpKing on the flat, unbound (he throws as fast as his kit allows), a player 4 m off: each
    /// throw's heads (counted as they enter the tree), and its angle off his aim, read from the throw's own cue.</summary>
    private async Task<Throws> WatchThrows(string seed, int wanted)
    {
        var watch = new Throws();
        Node2D stage = BuildStage();
        float bossX = Units.Px(50f);
        CharacterController player = StillPlayer(stage, bossX - Units.Px(4f));
        var boss = (Fableland.Bosses.BossPumpKing)SpawnBoss(stage, BossTable.PumpKing, bossX,
            new BossArena(new[] { Floor(50f) }, 0) { Dial = BossAggression.Unbound, Rng = new DetRandom(seed) });
        int heads = 0;
        void Added(Node node)
        {
            if (node is PumpKingHead) heads++;
        }
        void Heard(Cue cue)
        {
            if (!ReferenceEquals(cue.Source, boss) || cue.Action != "ba.throw") return;
            watch.HeadsPerThrow.Add(heads);
            heads = 0;
            int n = boss.AimJitters.Count;
            if (n == 0) return;
            watch.Jitters.Add(boss.AimJitters[n - 1]);
            // Signed: the angle from his aim to the head's way, as Vector2.Rotated turns it.
            watch.Measured.Add(Mathf.RadToDeg(boss.LastAimed.AngleTo(cue.Direction)));
        }
        GetTree().NodeAdded += Added;
        CueBus.Raised += Heard;
        try
        {
            for (int i = 0; i < 60 * 4 * wanted && watch.HeadsPerThrow.Count < wanted; i++)
            {
                if (boss.UltCharge > 0f) boss.DrainUltCharge(boss.UltCharge);
                await Ticks(1);
                watch.MaxLive = Math.Max(watch.MaxLive, boss.LiveHeadCount);
            }
        }
        finally
        {
            GetTree().NodeAdded -= Added;
            CueBus.Raised -= Heard;
        }
        Strike(stage);
        await Ticks(2);
        return watch;
    }

    // ---------------------------------------------------------------- 6. the start values

    /// <summary>The owner's test of the start values: at friendship, a realm's 4-1 in the first ten days, a player
    /// who sets off at BOSS PumpKing 12 m away the moment his head has burst reaches his face (2.5 m) before his
    /// next attack starts.</summary>
    private async Task ProbeWalkUp()
    {
        BossDef def = BossTable.PumpKing;
        BossDial dial = BossAggression.For(def, 1, StoryTable.Friendship, 4);
        Node2D stage = BuildStage();
        float bossX = Units.Px(50f);
        CharacterController player = PadPlayer(stage, bossX - Units.Px(12f), out VirtualPad pad);
        player.SetFullHealth(100000f);
        player.SetKnockbackTakenScale(ProbeSource, 0f);
        player.SetStunTakenScale(ProbeSource, 0f);
        var boss = (PumpKing)SpawnBoss(stage, def, bossX, new BossArena(new[] { Floor(50f) }, 0) { Story = StoryTable.Friendship, NodeLevel = 4, Rng = new DetRandom("aggr:walk") }, 1);
        BossBrain brain = boss.GetNode<BossBrain>("BossBrain");
        BossRule bowl = Rule(brain, "bowl"), prison = Rule(brain, "black prison");
        // His first head, out and burst.
        int i = 0;
        for (; i < 60 * 8 && !boss.HasLiveHead; i++) await Ticks(1);
        for (; i < 60 * 12 && boss.HasLiveHead; i++) await Ticks(1);
        bool premise = !boss.HasLiveHead && bowl.Starts >= 1;
        int attacksBefore = bowl.Starts + prison.Starts;
        float from = Mathf.Abs(player.GlobalPosition.X - boss.GlobalPosition.X);
        pad.Hold(ControlAction.MoveRight);
        int reached = -1, attacked = -1;
        for (int t = 0; t < 60 * 6 && (reached < 0 || attacked < 0); t++)
        {
            await Ticks(1);
            if (boss.UltCharge > 0f) boss.DrainUltCharge(boss.UltCharge);
            float gap = Mathf.Abs(player.GlobalPosition.X - boss.GlobalPosition.X);
            if (reached < 0 && gap <= Units.Px(2.5f))
            {
                reached = t + 1;
                pad.Hold(ControlAction.MoveRight, false);
            }
            if (attacked < 0 && bowl.Starts + prison.Starts > attacksBefore) attacked = t + 1;
        }
        pad.Hold(ControlAction.MoveRight, false);
        Expect(premise, "walk up: premise — his first head must be out and burst before the player sets off");
        Expect(reached >= 0 && (attacked < 0 || reached < attacked),
            $"walk up: at friendship's 4-1 (setting {F(dial.Setting)}, rest {F(dial.RestSec, "0.0")} s) a player 12 m off must reach his face before his next attack (reached {(reached < 0 ? "never" : $"after {reached * Tick:0.00} s")}, his next attack {(attacked < 0 ? "not within 6 s" : $"after {attacked * Tick:0.00} s")})");
        GD.Print($"  aggr     walk up        friendship 4-1 days 1-10 (setting {F(dial.Setting)}): from {Metres(from):0.0} m the moment his head burst, the player is in his face after {reached * Tick:0.00} s; his next attack {(attacked < 0 ? "not within 6 s" : $"after {attacked * Tick:0.00} s")}");
        Strike(stage);
        await Ticks(2);
    }

    /// <summary>BOSS PumpKing's fight at his 4-1 for each story, early (days 1–10) and late (from day 41): the
    /// uptime and the openings the design doc quotes, against a player 4 m off who stands and takes every head. His
    /// ring is kept empty, so these are the pace between his throws; then once with it live, where the Black
    /// Prison adds its seconds (a player who takes every head fills it fast: +5 a point).</summary>
    private async Task ProbeTheStories()
    {
        BossDef def = BossTable.PumpKing;
        var seen = new Dictionary<string, Pace>();
        Pace friendship = null, tribulation = null;
        foreach (int foe in new[] { 1, 6 })
            foreach (StoryDef story in StoryTable.All)
            {
                BossDial dial = BossAggression.For(def, foe, story.Id, 4);
                // A story told as another (catastrophe and annihilation as tribulation) gives the same dial: measured once.
                string key = F(dial.Setting) + "/" + foe;
                if (!seen.TryGetValue(key, out Pace pace))
                {
                    pace = await MeasurePace(def, 4f, null, StorySeconds, ringLive: false, seed: "aggr:story", story: story.Id, foeLevel: foe);
                    seen[key] = pace;
                }
                if (foe == 1 && story.Id == StoryTable.Friendship) friendship = pace;
                if (foe == 1 && story.Id == StoryTable.Tribulation) tribulation = pace;
                GD.Print($"  aggr     story          {story.Id,-12} 4-1 {(foe == 1 ? "days 1-10 " : "days 41+  ")} setting {F(dial.Setting)} (rest {F(dial.RestSec, "0.0")} s, burst {dial.Burst}, starts {F(dial.StartShare * 100f, "0")} %): {pace.Line}");
            }
        Expect(friendship != null && tribulation != null && friendship.AttackShare < tribulation.AttackShare,
            $"stories: PumpKing must attack less at friendship's 4-1 than at tribulation's ({F((friendship?.AttackShare ?? 0f) * 100f, "0.0")} % against {F((tribulation?.AttackShare ?? 0f) * 100f, "0.0")} %)");
        Expect(friendship != null && friendship.Openings >= 3 && friendship.ShortestOpening >= friendship.Dial.RestSec - 2f * Tick,
            $"stories: at friendship's 4-1 every opening between his attacks must last his rest ({F(friendship?.Dial.RestSec ?? 0f, "0.0")} s): {friendship?.Openings} openings, the shortest {F(friendship?.ShortestOpening ?? 0f)} s");

        Pace whole = await MeasurePace(def, 4f, null, StorySeconds, ringLive: true, seed: "aggr:story", story: StoryTable.Friendship, foeLevel: 1);
        GD.Print($"  aggr     story          friendship   4-1 days 1-10  his ring live: {whole.Line} · {whole.Starts}");
        Expect(whole.Openings >= 3 && whole.ShortestOpening >= whole.Dial.RestSec - 2f * Tick,
            $"stories: with his ring live, at friendship's 4-1 every opening must still last his rest ({F(whole.Dial.RestSec, "0.0")} s): {whole.Openings} openings, the shortest {F(whole.ShortestOpening)} s");
    }

    // ---------------------------------------------------------------- stage

    private Node2D BuildStage()
    {
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        AddBox(stage, new Rect2(0f, FloorY, StageWidth, Units.Px(4f)));
        AddBox(stage, new Rect2(-Units.Px(1f), FloorY - Units.Px(40f), Units.Px(1f), Units.Px(44f)));
        AddBox(stage, new Rect2(StageWidth, FloorY - Units.Px(40f), Units.Px(1f), Units.Px(44f)));
        return stage;
    }

    private static void AddBox(Node2D stage, Rect2 rect)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
        stage.AddChild(body);
    }

    /// <summary>A point on the floor at <paramref name="xM"/> metres: a 2 m body's centre standing there.</summary>
    private static Vector2 Floor(float xM) => new(Units.Px(xM), FloorY - Units.Px(1f));

    private static void Strike(Node2D stage) => stage.QueueFree();

    private static void StandAt(CharacterController body, Vector2 feet)
    {
        body.GlobalPosition += feet - body.Feet;
        body.Velocity = Vector2.Zero;
    }

    private static T Spawn<T>(Node parent, string scenePath, Vector2 at) where T : Node2D
    {
        var node = ResourceLoader.Load<PackedScene>(scenePath).Instantiate<T>();
        parent.AddChild(node);
        node.GlobalPosition = at;
        if (node is CharacterController body) body.SetSpawnPoint(at);
        return node;
    }

    /// <summary>A boss on the floor at <paramref name="x"/>, its fight begun with <paramref name="arena"/>.</summary>
    private static CharacterController SpawnBoss(Node2D stage, BossDef def, float x, BossArena arena, int foeLevel = 1)
    {
        CharacterController boss = Spawn<CharacterController>(stage, def.ScenePath, new Vector2(x, FloorY - Units.Px(1.5f)));
        ((IBossFighter)boss).BeginFight(def, foeLevel, arena);
        return boss;
    }

    /// <summary>A player who stands where it is put: its own pad, never pressed; no shove, no stun, a deep pool of
    /// HP — every hit lands and is heard, and the boss sees a target that does not move.</summary>
    private static CharacterController StillPlayer(Node2D stage, float x)
    {
        CharacterController player = Spawn<CharacterController>(stage, PlayerScene, new Vector2(x, FloorY - Units.Px(1f)));
        player.UseControls(new VirtualPad());
        player.SetFullHealth(100000f);
        player.SetKnockbackTakenScale(ProbeSource, 0f);
        player.SetStunTakenScale(ProbeSource, 0f);
        return player;
    }

    private readonly List<VirtualPad> _pads = new();

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    /// <summary>A player on a pad this check steps (it runs before the stage it owns).</summary>
    private CharacterController PadPlayer(Node2D stage, float x, out VirtualPad pad)
    {
        CharacterController player = Spawn<CharacterController>(stage, PlayerScene, new Vector2(x, FloorY - Units.Px(1f)));
        pad = new VirtualPad();
        player.UseControls(pad);
        _pads.Add(pad);
        return player;
    }

    private static BossRule Rule(BossBrain brain, string name) => brain.Rules.Rules.FirstOrDefault(r => r.Name == name);

    /// <summary>The Black Prison's patch, built before a fight as the arena builds it: the story fights keep
    /// PumpKing's ring live.</summary>
    private void PrepareRealmSpaces()
    {
        _realmSpaces = new ArenaRealmSpaces { Name = "RealmSpaces" };
        AddChild(_realmSpaces);
        _realmSpaces.Prepare(new[] { RealmTable.BlackPrisonId }, new Rect2(0f, FloorY - Units.Px(40f), StageWidth, Units.Px(45f)));
    }
}
