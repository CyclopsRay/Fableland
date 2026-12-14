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

    /// <summary>What a shelter's Blessing asks and gives: the campfire's fire spirits, a sharpening.</summary>
    public required BlessingNumbers Blessing { get; init; }

    /// <summary>A Transportation Hub's own: how often one holds a chest.</summary>
    public required HubNumbers Hub { get; init; }

    /// <summary>How the run's bosses fight (FOES.gdd §8.4b).</summary>
    public required StoryBossNumbers Bosses { get; init; }

    /// <summary>A run's hearts (NODES.gdd §2.2; 2026-12-14): how many it begins with.</summary>
    public required LivesNumbers Lives { get; init; }

    public IEnumerable<string> Validate()
    {
        foreach (string problem in Ship.Validate()) yield return problem;
        foreach (string problem in Blessing.Validate()) yield return problem;
        foreach (string problem in Hub.Validate()) yield return problem;
        foreach (string problem in Bosses.Validate()) yield return problem;
        foreach (string problem in Lives.Validate()) yield return problem;
    }
}

/// <summary>
/// A run's hearts (<c>lives</c>; NODES.gdd §2.2). The owner, 2026-12-14: "When the game just begin the player
/// should have 3 lifes". A heart is a life: a fall in a fight costs one and, with one still left, wakes the
/// player on the map where they stood before the step into that fight (<c>RunState.LoseAHeart</c>); the fall
/// that takes the last ends the run. A heart is never won back.
/// </summary>
public sealed class LivesNumbers : IValidated
{
    /// <summary>The most hearts a row lays out, on the fight's HUD and on the map (a bound of the layout, not a
    /// balance number).</summary>
    public const int MostHearts = 9;

    /// <summary>How many hearts a run begins with. 1: no fall is survived.</summary>
    public required int Hearts { get; init; }

    public IEnumerable<string> Validate()
    {
        if (Hearts < 1) yield return $"lives.hearts {Hearts}: a run begins with at least the heart it lives on";
        if (Hearts > MostHearts) yield return $"lives.hearts {Hearts} is more than a row of hearts lays out ({MostHearts})";
    }
}

/// <summary>
/// A shelter's Blessing (<c>blessing</c>; NODES.gdd §5.5): what the campfire, the whetstone and the anvil ask
/// and give, at a hub, an Eidolon Shelter, the Last Shelter and (the two sharpenings) aboard the ship. The
/// owner, 2026-12-14: the campfire gives fire spirits, each healing a share of a fighter's ORIGINAL max HP,
/// a third of what heals past full becoming max HP.
/// </summary>
public sealed class BlessingNumbers : IValidated
{
    /// <summary>The most fire spirits the fire's window lays out: a row of them in hand, and as many on one
    /// fighter's card (a bound of the window's layout, not a balance number).</summary>
    public const int MostFireSpirits = 6;

    /// <summary>The least stamina a station that takes the day's stamina needs to be used. 0: such a
    /// station can be used with none left, as before 2026-12-14.</summary>
    public required int StaminaNeeded { get; init; }

    /// <summary>How many fire spirits the campfire gives.</summary>
    public required int FireSpirits { get; init; }

    /// <summary>What one spirit heals, as a share of the fighter's original max HP: its kind's own
    /// <c>body.hp</c>, before anything the run added.</summary>
    public required float FireSpiritHealShare { get; init; }

    /// <summary>Healing past full becomes max HP at this many points of it for one (3 = a third). 0: none
    /// of it does.</summary>
    public required float FireSpiritExcessPerMaxHp { get; init; }

    /// <summary>The ATK Sharpen Weapon adds to every fighter, for the rest of the run.</summary>
    public required int SharpenAtk { get; init; }

    /// <summary>The DEF Sharpen Armor adds to every fighter, for the rest of the run.</summary>
    public required int SharpenDef { get; init; }

    public IEnumerable<string> Validate()
    {
        if (FireSpirits > MostFireSpirits)
            yield return $"blessing.fireSpirits {FireSpirits} is more than the fire's window lays out ({MostFireSpirits})";
        if (FireSpiritExcessPerMaxHp > 0f && FireSpiritExcessPerMaxHp < 1f)
            yield return $"blessing.fireSpiritExcessPerMaxHp {FireSpiritExcessPerMaxHp} would turn healing past full into more max HP than was healed (1 or more, or 0 for none)";
    }
}

/// <summary>A Transportation Hub's own (<c>hub</c>; NODES.gdd §5.0).</summary>
public sealed class HubNumbers : IValidated
{
    /// <summary>The share of hubs that hold a chest, decided for each hub by the run's seed. What a chest
    /// shows is the ship's sea chest's rule (<see cref="ShipNumbers"/>).</summary>
    public required float ChestShare { get; init; }

    public IEnumerable<string> Validate()
    {
        if (ChestShare < 0f || ChestShare > 1f) yield return $"hub.chestShare {ChestShare} must be within [0, 1]";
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
/// The ship a run starts on (<c>ship</c>; NODES.gdd §11): a shelter with a sea chest, a team board, an
/// enchanting altar and, since 2026-12-14, a whetstone and an anvil. These are what a story may take away.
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

    /// <summary>How many times in all the ship's whetstone and anvil may be used (2026-12-14). 0: both
    /// stand cold.</summary>
    public required int Sharpens { get; init; }

    /// <summary>True: a sharpening aboard costs what a hub's Blessing costs, all the day's stamina, and
    /// ends the day. False: it costs nothing and the day goes on.</summary>
    public required bool SharpenTakesTheDay { get; init; }

    public IEnumerable<string> Validate()
    {
        if (ChestPicks > ChestChoices) yield return $"ship.chestPicks {ChestPicks} is more than the chest shows (chestChoices {ChestChoices})";
        if (ChestChoices > ChestPool.Length) yield return $"ship.chestChoices {ChestChoices} is more than the pool holds ({ChestPool.Length})";
        var seen = new HashSet<string>();
        foreach (string id in ChestPool)
            if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) yield return $"ship.chestPool: '{id}' is empty or listed twice";
    }
}
