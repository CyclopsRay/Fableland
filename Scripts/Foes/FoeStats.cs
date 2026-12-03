using Godot;
using Fableland.Data;

/// <summary>
/// Per-level scaling for foes (FOES.gdd §2). The numbers are <c>Data/Balance/Shared/FoeLevels.json</c>
/// (T60, v0.16); this keeps the API every caller used. All multipliers are <b>base-relative</b>
/// (a level-8 foe is exactly baseHP×5), never cumulative/chained.
/// </summary>
public static class FoeStats
{
    public struct LevelStats
    {
        public int Level;
        public float HpMult;
        public float AtkMult;
        public float SpdMult;
    }

    /// <summary>The file, read once and cached by the loader.</summary>
    private static FoeLevelsNumbers N => Balance.Load<FoeLevelsNumbers>(FoeLevelsNumbers.Path);

    /// <summary>The highest foe level: the table's last row (8).</summary>
    public static int TopLevel => N.Levels.Length;

    /// <summary>In-combat evolution's numbers (FOES §5).</summary>
    public static FoeEvolution Evolution => N.Evolution;

    /// <summary>Base-relative multipliers for foe level 1..top (clamped).</summary>
    public static LevelStats ForLevel(int level)
    {
        FoeLevelRow[] rows = N.Levels;
        int l = Mathf.Clamp(level, 1, rows.Length);
        FoeLevelRow row = rows[l - 1];
        return new LevelStats { Level = l, HpMult = row.HpMult, AtkMult = row.AtkMult, SpdMult = row.SpdMult };
    }

    // Skill / feature gating by level (FOES §2): the file's unlocks.
    public static bool HasAggro(int level)         => level >= N.Unlocks.Aggro;           // sight/aggro FSM
    public static bool HasImprovedSight(int level) => level >= N.Unlocks.ImprovedSight;   // larger sight shape
    public static bool HasSkill1(int level)        => level >= N.Unlocks.Skill1;          // crab Spawn / gull Poop
    public static bool HasSkill2(int level)        => level >= N.Unlocks.Skill2;          // crab Jump / gull Dash

    /// <summary>Difficulty display name per foe level (FOES §2).</summary>
    public static string DifficultyName(int level) => Mathf.Clamp(level, 1, 8) switch
    {
        1 => "Fairytale",
        2 => "Mundane",
        3 => "Mundane",
        4 => "Challenging",
        5 => "Challenging",
        6 => "Demonic",
        7 => "Hellish",
        _ => "God-Forbid",
    };

    /// <summary>Foe level from the current day (FOES §2): the file's day table — 1–10→1, 11–20→2,
    /// 21–30→3, 31–35→4, 36–40→5, later→6 today; below day 1 the first row's.
    /// (Zone-6 levels 7–8 are node-driven, not day-driven — set explicitly there.)</summary>
    public static int LevelForDay(int day)
    {
        FoeLevelsNumbers n = N;
        foreach (DayLevelRow row in n.DayLevels)
            if (day <= row.LastDay) return row.Level;
        return n.LateLevel;
    }
}
