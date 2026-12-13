using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Shared/BossAggression.json</c> (FOES.gdd §8.4b): how much a boss wants to attack. One setting, from 0
/// (the gentlest a boss is fielded) to 1 (the fiercest), is the run's story's (<see cref="StoryBossNumbers"/>)
/// plus the node's level (<see cref="NodeLevel"/>) plus the day's (<see cref="DayByFoeLevel"/>), times the
/// boss's own <c>boss.aggressionScale</c>; the <see cref="Dial"/> turns it into how its brain rests. Read
/// through <see cref="BossAggression"/>.
/// </summary>
public sealed class BossAggressionNumbers : BalanceFile, IValidated
{
    public const string Path = "Shared/BossAggression";

    /// <summary>Added to the story's, by the node the boss holds.</summary>
    public required BossAggressionLevels NodeLevel { get; init; }

    /// <summary>Added to the story's, by the day's foe level: one number per level, from 1.</summary>
    public required float[] DayByFoeLevel { get; init; }

    /// <summary>The dial's rows, by setting, from 0 to 1: between two rows the numbers run straight.</summary>
    public required BossDialRow[] Dial { get; init; }

    /// <summary>A shot counts as in the air at the player for at most this long after it is thrown.</summary>
    public required float ShotAimSec { get; init; }

    /// <summary>The measure: a press counts as attacking for at least this long.</summary>
    public required float PressSec { get; init; }

    public IEnumerable<string> Validate()
    {
        int levels = Balance.Load<FoeLevelsNumbers>(FoeLevelsNumbers.Path).Levels.Length;
        if (DayByFoeLevel.Length != levels)
            yield return $"dayByFoeLevel holds {DayByFoeLevel.Length} numbers; Shared/FoeLevels has {levels} levels, one each";
        if (Dial.Length < 2) yield return "dial: it needs a row at setting 0 and one at 1";
        else
        {
            if (Dial[0].Setting != 0f) yield return $"dial[0].setting {Dial[0].Setting} must be 0";
            if (Dial[^1].Setting != 1f) yield return $"dial[{Dial.Length - 1}].setting {Dial[^1].Setting} must be 1";
        }
        for (int i = 0; i < Dial.Length; i++)
        {
            BossDialRow row = Dial[i];
            if (i > 0 && row.Setting <= Dial[i - 1].Setting) yield return $"dial[{i}].setting {row.Setting} must be above the row before's";
            if (row.Burst < 1) yield return $"dial[{i}].burst {row.Burst} must be 1 or more";
            if (row.StartShare <= 0f) yield return $"dial[{i}].startShare {row.StartShare} must be above 0 (a boss that never starts never fights)";
        }
        if (ShotAimSec <= 0f) yield return $"shotAimSec {ShotAimSec} must be above 0";
    }
}

/// <summary>The node's part of the setting (<c>nodeLevel</c>).</summary>
public sealed class BossAggressionLevels
{
    /// <summary>A realm's 4-1 (LV4).</summary>
    public required float Realm { get; init; }
    /// <summary>Zone 6's gates (LV5).</summary>
    public required float Zone6Gate { get; init; }
    /// <summary>Zone 6's core (LV6).</summary>
    public required float Zone6Core { get; init; }
}

/// <summary>One row of the dial: what the brain does at this setting.</summary>
public sealed class BossDialRow
{
    public required float Setting { get; init; }
    /// <summary>The least quiet after an attack (or after a burst) before the next attack starts.</summary>
    public required float RestSec { get; init; }
    /// <summary>Attacks in a row before it rests.</summary>
    public required int Burst { get; init; }
    /// <summary>The least time between two starts of one attack.</summary>
    public required float SameSkillGapSec { get; init; }
    /// <summary>The share of its decisions in which it starts an attack it could start.</summary>
    public required float StartShare { get; init; }
}
