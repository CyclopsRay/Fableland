using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Shared/FoeLevels.json</c> (FOES.gdd §2, §5): what a foe's level does to it, when each part
/// of a foe unlocks, which level a day brings, and in-combat evolution. Read through
/// <c>FoeStats</c>, whose API is unchanged. Every multiplier is base-relative: a level-8 foe is
/// exactly its base HP × <c>hpMult</c>, never a chain.
/// </summary>
public sealed class FoeLevelsNumbers : BalanceFile, IValidated
{
    public const string Path = "Shared/FoeLevels";

    /// <summary>One row per level, from 1; the last row is the top level.</summary>
    public required FoeLevelRow[] Levels { get; init; }
    /// <summary>The level each part of a foe unlocks at (every foe; a foe's file never says).</summary>
    public required FoeUnlocks Unlocks { get; init; }
    /// <summary>Day → level: the first row whose <c>lastDay</c> the day is not past.</summary>
    public required DayLevelRow[] DayLevels { get; init; }
    /// <summary>The level of any day past the last row's.</summary>
    public required int LateLevel { get; init; }
    public required FoeEvolution Evolution { get; init; }

    public IEnumerable<string> Validate()
    {
        if (Levels.Length == 0) yield return "levels: the table is empty";
        for (int i = 0; i < Levels.Length; i++)
            if (Levels[i].Level != i + 1) yield return $"levels[{i}].level {Levels[i].Level} must be {i + 1}: the rows run 1, 2, 3…";
        int top = Levels.Length;
        foreach ((string name, int level) in new[] { ("aggro", Unlocks.Aggro), ("improvedSight", Unlocks.ImprovedSight), ("skill1", Unlocks.Skill1), ("skill2", Unlocks.Skill2) })
            if (level < 1 || level > top + 1) yield return $"unlocks.{name} {level} must be a level in [1, {top}] (or {top + 1}: never)";
        int lastDay = int.MinValue;
        for (int i = 0; i < DayLevels.Length; i++)
        {
            if (DayLevels[i].LastDay <= lastDay) yield return $"dayLevels[{i}].lastDay {DayLevels[i].LastDay} must grow down the table";
            lastDay = DayLevels[i].LastDay;
            if (DayLevels[i].Level < 1 || DayLevels[i].Level > top) yield return $"dayLevels[{i}].level {DayLevels[i].Level} is not a level";
        }
        if (LateLevel < 1 || LateLevel > top) yield return $"lateLevel {LateLevel} is not a level";
        if (Evolution.LevelsGained < 0) yield return "evolution.levelsGained must not be negative";
    }
}

public sealed class FoeLevelRow
{
    public required int Level { get; init; }
    public required float HpMult { get; init; }
    public required float AtkMult { get; init; }
    public required float SpdMult { get; init; }
}

public sealed class FoeUnlocks
{
    /// <summary>The sight/aggro state machine; below it a foe only patrols.</summary>
    public required int Aggro { get; init; }
    /// <summary>The larger sight shape.</summary>
    public required int ImprovedSight { get; init; }
    /// <summary>Skill 1 (the crab's spawn-on-death); skill 2 (the crab's jump, the gull's dash).</summary>
    public required int Skill1 { get; init; }
    public required int Skill2 { get; init; }
}

public sealed class DayLevelRow
{
    public required int LastDay { get; init; }
    public required int Level { get; init; }
}

/// <summary>In-combat evolution (FOES.gdd §5): after this long in a fight a foe gains levels
/// once, keeps its share of HP into the new scale, and heals a share of its new max.</summary>
public sealed class FoeEvolution
{
    public required float AfterSec { get; init; }
    public required int LevelsGained { get; init; }
    public required float HealShare { get; init; }
}
