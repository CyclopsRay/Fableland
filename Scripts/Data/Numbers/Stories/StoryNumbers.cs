using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Stories/&lt;Id&gt;.json</c>: one telling of the story, which is a run's difficulty (NODES.gdd §11). It is
/// chosen before the starting realm ("This is a story about ……") and kept by the run. Every story is
/// <c>basedOn</c> <c>Shared/Story.json</c>, the gentlest telling, and lists only what it takes away; a story
/// not written yet is <c>basedOn</c> the one it is told as. One class reads them all: a new rule is a new key
/// here and in <c>Shared/Story.json</c>, and a number in each story that differs. Read through
/// <see cref="StoryTable"/>.
/// </summary>
public sealed class StoryNumbers : BalanceFile, IValidated
{
    /// <summary>What every story starts from.</summary>
    public const string SharedPath = "Shared/Story";
    public const string Folder = "Stories/";

    /// <summary>The numeric file of the story whose file is named <paramref name="file"/>.</summary>
    public static string PathOf(string file) => Folder + file;

    /// <summary>What the ship a run starts on gives.</summary>
    public required ShipNumbers Ship { get; init; }

    /// <summary>How the run's bosses fight (FOES.gdd §8.4b).</summary>
    public required StoryBossNumbers Bosses { get; init; }

    public IEnumerable<string> Validate()
    {
        foreach (string problem in Ship.Validate()) yield return problem;
        foreach (string problem in Bosses.Validate()) yield return problem;
    }
}

/// <summary>
/// How the run's bosses fight (<c>bosses</c>; FOES.gdd §8.4b): the story's part of a boss's wish to attack.
/// <see cref="BossAggression"/> adds the node's and the day's parts (<c>Shared/BossAggression.json</c>).
/// </summary>
public sealed class StoryBossNumbers : IValidated
{
    /// <summary>The story's part of the setting, 0 to 1 (the gentlest story's is the lowest).</summary>
    public required float Aggression { get; init; }

    public IEnumerable<string> Validate()
    {
        if (Aggression < 0f || Aggression > 1f) yield return $"bosses.aggression {Aggression} must be within [0, 1]";
    }
}

/// <summary>
/// The ship a run starts on (<c>ship</c>; NODES.gdd §11): a shelter with a sea chest, a team board and an
/// enchanting altar. These are what a story may take away.
/// </summary>
public sealed class ShipNumbers : IValidated
{
    /// <summary>How many items the sea chest shows, drawn from <see cref="ChestPool"/> by the run's seed.
    /// 0: the chest is empty.</summary>
    public required int ChestChoices { get; init; }

    /// <summary>How many of the items shown may be taken. As many as <see cref="ChestChoices"/>: nothing to
    /// choose, what the chest holds is the player's.</summary>
    public required int ChestPicks { get; init; }

    /// <summary>How many times the ship's altar enchants Possession onto an item with no Blessing of
    /// Shieldon spent. 0: the altar asks for the Blessing, as a hub's does.</summary>
    public required int FreeEnchants { get; init; }

    /// <summary>The items the chest draws from, by id (the item catalog's).</summary>
    public required string[] ChestPool { get; init; }

    public IEnumerable<string> Validate()
    {
        if (ChestPicks > ChestChoices) yield return $"ship.chestPicks {ChestPicks} is more than the chest shows (chestChoices {ChestChoices})";
        if (ChestChoices > ChestPool.Length) yield return $"ship.chestChoices {ChestChoices} is more than the pool holds ({ChestPool.Length})";
        var seen = new HashSet<string>();
        foreach (string id in ChestPool)
            if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) yield return $"ship.chestPool: '{id}' is empty or listed twice";
    }
}
