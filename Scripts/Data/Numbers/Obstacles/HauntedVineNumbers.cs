using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Obstacles/HauntedVine.json</c>: the haunted vine (KingdomOfHorror.gdd §5), an obstacle of the
/// map. Not a foe, but a target on the Foe side with the fight's foe level: HP and damage are at
/// level 1, and <c>Shared/FoeLevels.json</c> scales them, says when its two skills unlock and evolves
/// it. Each vine's root, direction, length, thickness, speed and whether it is grown are the map's;
/// the limits and the three speeds are here. Not sealed: the haunted tree's type extends it.
/// </summary>
public class HauntedVineNumbers : BalanceFile, IValidated
{
    public const string Path = "Obstacles/HauntedVine";

    public required ObstacleBodyNumbers Body { get; init; }
    /// <summary>The three speeds a map may name (slow, medium, fast), before the level's SPD.</summary>
    public required VineGrowthNumbers Growth { get; init; }
    /// <summary>Its strike on whoever of the player's side touches it.</summary>
    public required ObstacleTouchNumbers Touch { get; init; }
    /// <summary>Skill 1, Fruit (§5.4): pumpkins that grow on it and fire at random.</summary>
    public required ObstacleFruitNumbers Skill1 { get; init; }
    /// <summary>Skill 2, Aim (§5.5): its ripe pumpkins thrown at the nearest enemy fighter.</summary>
    public required ObstacleAimNumbers Skill2 { get; init; }

    public virtual IEnumerable<string> Validate()
    {
        if (Body.Hp <= 0f) yield return $"body.hp {Body.Hp} must be above 0";
        if (Body.MinLengthM <= 0f || Body.MinLengthM > Body.MaxLengthM) yield return "body: lengths must be above 0, the least first";
        if (Body.MinThicknessM <= 0f || Body.MinThicknessM > Body.MaxThicknessM) yield return "body: thicknesses must be above 0, the least first";
        if (Growth.SlowMps <= 0f || Growth.SlowMps > Growth.MediumMps || Growth.MediumMps > Growth.FastMps)
            yield return "growth: the speeds must be above 0, slow ≤ medium ≤ fast";
        if (Skill1.EverySec <= 0f) yield return "skill1.everySec must be above 0";
        if (Skill2.RangeM <= 0f) yield return "skill2.rangeM must be above 0";
    }
}

/// <summary>An obstacle's body (§5.2): one pool of health and the rest a stump takes before it grows
/// again; for a vine, the lengths and thicknesses a map may give it.</summary>
public sealed class ObstacleBodyNumbers
{
    /// <summary>One pool for the whole of it, at level 1.</summary>
    public required float Hp { get; init; }
    /// <summary>Cut down, it is a harmless stump this long, then grows again from nothing.</summary>
    public required float RestSec { get; init; }
    public required float MinLengthM { get; init; }
    public required float MaxLengthM { get; init; }
    public required float MinThicknessM { get; init; }
    public required float MaxThicknessM { get; init; }
    /// <summary>What burning costs it each second, as a foe's.</summary>
    public required float BurnDamagePerSec { get; init; }
}

/// <summary>The speeds a vine grows at (× the level's SPD).</summary>
public sealed class VineGrowthNumbers
{
    public required float SlowMps { get; init; }
    public required float MediumMps { get; init; }
    public required float FastMps { get; init; }
}

/// <summary>Its touch: whoever of the player's side touches it, or stands in its way as it grows.</summary>
public sealed class ObstacleTouchNumbers
{
    /// <summary>At level 1 (× the level's ATK).</summary>
    public required float Damage { get; init; }
    /// <summary>The shove, away from it.</summary>
    public required float KnockbackMps { get; init; }
    public required float StunSec { get; init; }
    /// <summary>At most once in this long on one body.</summary>
    public required float CooldownSec { get; init; }
}

/// <summary>Fruit: the first pumpkin after it has stood uncut this long, ripening in plain sight,
/// then one every <see cref="EverySec"/>. The pumpkin itself is PumpKing's (his <c>ult.pumpkins</c>).</summary>
public sealed class ObstacleFruitNumbers
{
    public required float UncutSec { get; init; }
    public required float RipenSec { get; init; }
    public required float EverySec { get; init; }
}

/// <summary>Aim: how near an enemy fighter must be for a ripe pumpkin to be thrown at them.</summary>
public sealed class ObstacleAimNumbers
{
    public required float RangeM { get; init; }
}
