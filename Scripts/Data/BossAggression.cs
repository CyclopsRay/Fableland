using System;
using System.Globalization;

namespace Fableland.Data;

/// <summary>
/// What one aggression setting makes of a boss's brain (FOES.gdd §8.4b): how long it rests after an attack or
/// a short burst, the least gap before one attack again, how readily it starts an attack it could start. Made
/// by <see cref="BossAggression"/> from <c>Shared/BossAggression.json</c>; obeyed by the brain's gate
/// (<c>BossRestGate</c>), which only ever holds attacks back: moving, defending itself and upkeep never wait.
/// </summary>
public sealed class BossDial
{
    /// <summary>The setting, 0 (the gentlest a boss is fielded) to 1 (the fiercest); NaN when unbound.</summary>
    public float Setting { get; init; }
    /// <summary>The least quiet after an attack, or after a burst, before the next attack starts.</summary>
    public float RestSec { get; init; }
    /// <summary>Attacks in a row before it rests.</summary>
    public int Burst { get; init; }
    /// <summary>The least time between two starts of one attack.</summary>
    public float SameSkillGapSec { get; init; }
    /// <summary>The share of its decisions in which it starts an attack it could start.</summary>
    public float StartShare { get; init; }
    /// <summary>A shot counts as in the air at the player for at most this long after it is thrown.</summary>
    public float ShotAimSec { get; init; }
    /// <summary>No dial: the rule set's own pace, as every brain fought before v0.22.5 (rule probes use it).</summary>
    public bool Unbound { get; init; }
    /// <summary>Where the setting came from, for the debug overlay: story, node, day, the boss's scale.</summary>
    public string Source { get; init; } = "";

    /// <summary>"0.20: rest 2.4 s after 1, one attack every 2.4 s, starts 40 %".</summary>
    public string Line => Unbound
        ? "unbound (the rules' own pace)"
        : string.Create(CultureInfo.InvariantCulture,
            $"{Setting:0.00}: rest {RestSec:0.0} s after {Burst}, one attack every {SameSkillGapSec:0.0} s at most, starts {StartShare * 100f:0} %");
}

/// <summary>
/// A boss's wish to attack, by the run's story, the node's level and the day (FOES.gdd §8.4b; the owner,
/// 2026-12-13: "在不同的难度和等级天数下，应该给不同的AI逻辑"). The setting is the story's part
/// (<c>Stories/…json</c> <c>bosses.aggression</c>: a harder story's number is in its file, never a branch on its
/// id) plus the node's (<c>nodeLevel</c>) plus the day's (<c>dayByFoeLevel</c>, by the foe level the day
/// brings; zone 6 fights at 7 and 8, set by its node), times the boss's own <c>boss.aggressionScale</c>, held to
/// [0, 1]; the dial's rows turn it into a <see cref="BossDial"/>. Pure C#: the checks call it with no fight.
/// </summary>
public static class BossAggression
{
    /// <summary>The table, read strictly and cached (<see cref="Balance"/>).</summary>
    public static BossAggressionNumbers File => Balance.Load<BossAggressionNumbers>(BossAggressionNumbers.Path);

    /// <summary>The story's part: its file's <c>bosses.aggression</c> (an unknown or empty id reads as the gentlest).</summary>
    public static float StoryPart(string story) => StoryTable.OrDefault(story).Numbers.Bosses.Aggression;

    /// <summary>Which node's part applies: the node's own level when it is a boss's (4: a realm's 4-1; 5, 6: zone
    /// 6's gates and core), otherwise the boss's role (a check that names no node).</summary>
    public static int LevelOf(int nodeLevel, BossRole role) =>
        nodeLevel is >= 4 and <= 6 ? nodeLevel
        : role switch { BossRole.Zone6Final => 6, BossRole.Zone6Mini => 5, _ => 4 };

    /// <summary>The node's part.</summary>
    public static float LevelPart(int nodeLevel, BossRole role) => LevelOf(nodeLevel, role) switch
    {
        6 => File.NodeLevel.Zone6Core,
        5 => File.NodeLevel.Zone6Gate,
        _ => File.NodeLevel.Realm,
    };

    /// <summary>The day's part, by the foe level the day brings (held to the table's levels).</summary>
    public static float DayPart(int foeLevel)
    {
        float[] days = File.DayByFoeLevel;
        return days[Math.Clamp(foeLevel, 1, days.Length) - 1];
    }

    /// <summary>The setting: (story + node + day) × the boss's scale, held to [0, 1].</summary>
    public static float Setting(string story, int nodeLevel, BossRole role, int foeLevel, float bossScale) =>
        Math.Clamp((StoryPart(story) + LevelPart(nodeLevel, role) + DayPart(foeLevel)) * bossScale, 0f, 1f);

    /// <summary>The dial at a setting: straight between the two rows about it; a burst is rounded down.</summary>
    public static BossDial At(float setting, string source = "")
    {
        BossAggressionNumbers file = File;
        BossDialRow[] rows = file.Dial;
        float s = Math.Clamp(setting, 0f, 1f);
        int hi = 1;
        while (hi < rows.Length - 1 && rows[hi].Setting < s) hi++;
        BossDialRow a = rows[hi - 1], b = rows[hi];
        float t = b.Setting > a.Setting ? Math.Clamp((s - a.Setting) / (b.Setting - a.Setting), 0f, 1f) : 1f;
        return new BossDial
        {
            Setting = s,
            RestSec = Lerp(a.RestSec, b.RestSec, t),
            // A burst grows only once the setting reaches the row that gives it (1e-4: a straight line's float).
            Burst = Math.Max(1, (int)Math.Floor(Lerp(a.Burst, b.Burst, t) + 1e-4f)),
            SameSkillGapSec = Lerp(a.SameSkillGapSec, b.SameSkillGapSec, t),
            StartShare = Math.Clamp(Lerp(a.StartShare, b.StartShare, t), 0f, 1f),
            ShotAimSec = file.ShotAimSec,
            Source = source,
        };
    }

    /// <summary>The dial a boss fights with: its story, its node, its day (the foe level) and its row's scale.</summary>
    public static BossDial For(BossDef def, int foeLevel, string story, int nodeLevel)
    {
        float scale = def?.AggressionScale ?? 1f;
        BossRole role = def?.Role ?? BossRole.Realm;
        float setting = Setting(story, nodeLevel, role, foeLevel, scale);
        string storyId = StoryTable.OrDefault(story).Id;
        string node = LevelOf(nodeLevel, role) switch { 6 => "zone 6's core", 5 => "a zone-6 gate", _ => "a realm's 4-1" };
        string source = string.Create(CultureInfo.InvariantCulture,
            $"{storyId} {StoryPart(story):0.##} + {node} {LevelPart(nodeLevel, role):0.##} + foe level {Math.Clamp(foeLevel, 1, File.DayByFoeLevel.Length)} {DayPart(foeLevel):0.##}, ×{scale:0.##}");
        return At(setting, source);
    }

    /// <summary>No dial: the rule set's own pace — no rest, no burst, no gap, every chance taken. The brain of a
    /// body that is not a fielded boss, and the rule probes (BossFightCheck), which test what each rule does.</summary>
    public static BossDial Unbound => new()
    {
        Setting = float.NaN,
        RestSec = 0f,
        Burst = int.MaxValue,
        SameSkillGapSec = 0f,
        StartShare = 1f,
        ShotAimSec = File.ShotAimSec,
        Unbound = true,
        Source = "unbound",
    };

    /// <summary>The measure (FOES.gdd §8.4b): a press counts as attacking for at least this long.</summary>
    public static float PressSec => File.PressSec;

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
