using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Bosses/Mara.json</c>: Māra Pāpīyas (天魔波旬), Avīci's final boss (Docs/Mara.gdd) — his own
/// moves (§6) and what each realm of the Wheel of Becoming does to him while it is in force (§5).
/// Read through his instance (<c>Mara.N</c>). The wheel itself is <c>WheelTable</c>'s. Damage is
/// before his boss block's share and the level's attack.
/// </summary>
public sealed class MaraNumbers : BossFighterNumbers
{
    /// <summary>Claw Rake.</summary>
    public required ClawRake Ba { get; init; }
    /// <summary>Noose of Craving.</summary>
    public required NooseOfCraving Skill1 { get; init; }
    /// <summary>Hand of the Wheel.</summary>
    public required HandOfTheWheel Skill2 { get; init; }
    /// <summary>The realms' powers over him (Mara.gdd §5).</summary>
    public required MaraRealms Realms { get; init; }
    public required MaraBrain Brain { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Ba.Swipes < 1 || Ba.WrathSwipes < 1) yield return "ba: a rake is at least one swipe";
        if (Realms.Animals.Images.Count < 0) yield return "realms.animals.images.count must not be negative";
    }
}

/// <summary>A tell, then swipes a beat apart in a cone; only the last shoves.</summary>
public sealed class ClawRake
{
    public required float RangeM { get; init; }
    public required float HalfAngleDeg { get; init; }
    public required float Damage { get; init; }
    public required float GapSec { get; init; }
    public required float TellSec { get; init; }
    public required float ShoveMps { get; init; }
    public required int Swipes { get; init; }
    /// <summary>Swipes a rake in the asuras' realm (Wrath).</summary>
    public required int WrathSwipes { get; init; }
}

/// <summary>A tell, then a noose thrown low along the floor: jump it, or be yanked to his claws and bitten.</summary>
public sealed class NooseOfCraving
{
    public required float CooldownSec { get; init; }
    public required float ReachM { get; init; }
    public required float SpeedMps { get; init; }
    public required float TellSec { get; init; }
    public required float Damage { get; init; }
    public required float StunSec { get; init; }
    /// <summary>The yank's length; it stops this far from him.</summary>
    public required float YankSec { get; init; }
    public required float YankStopM { get; init; }
    /// <summary>Where the noose leaves his hand, ahead of him.</summary>
    public required float ThrowAheadM { get; init; }
    /// <summary>The bite's knock.</summary>
    public required float KnockAcrossMps { get; init; }
    public required float KnockUpMps { get; init; }
    public required NooseNumbers Noose { get; init; }
}

/// <summary>The loop's box: its width, and its top above the floor (it starts 0.1 m above it).</summary>
public sealed class NooseNumbers
{
    public required float WidthM { get; init; }
    public required float TopM { get; init; }
}

/// <summary>The colossus slams a stretch of floor where you stand, after a shadow.</summary>
public sealed class HandOfTheWheel
{
    public required float CooldownSec { get; init; }
    public required float WidthM { get; init; }
    public required float ColumnM { get; init; }
    public required float TellSec { get; init; }
    public required float Damage { get; init; }
    public required float KnockUpMps { get; init; }
    /// <summary>The hand is off the wheel this long after its tell.</summary>
    public required float OffWheelLingerSec { get; init; }
}

public sealed class MaraRealms
{
    /// <summary>Gods — Iron Throne.</summary>
    public required IronThrone Gods { get; init; }
    /// <summary>Asuras — Wrath: he arrives as the Asura's Wrath Fire.</summary>
    public required RealmFire Asuras { get; init; }
    /// <summary>Hungry ghosts — Devour: Gorge.</summary>
    public required Gorge HungryGhosts { get; init; }
    /// <summary>Hell — Doubt: Chain Hooks, and a false tell beside every true one.</summary>
    public required Doubt Hell { get; init; }
    /// <summary>Animals — Delusion: a Blind Charge and mirror images.</summary>
    public required Delusion Animals { get; init; }
}

/// <summary>He leaps onto the throne and holds it: Heavy Halo every so often, one Wilting Garland a rest.</summary>
public sealed class IronThrone
{
    public required float LeapSec { get; init; }
    public required float LeapArcM { get; init; }
    public required float HaloEverySec { get; init; }
    public required float HaloFirstSec { get; init; }
    public required float HaloTellSec { get; init; }
    public required float HaloDamage { get; init; }
    public required float HaloRadiusM { get; init; }
    public required float HaloColumnM { get; init; }
    public required float HaloKnockUpMps { get; init; }
    /// <summary>The garland falls this long into the realm, burns a lane for its burn, a tick each tickSec.</summary>
    public required float GarlandAtSec { get; init; }
    public required float GarlandWidthM { get; init; }
    public required float GarlandFallSec { get; init; }
    public required float GarlandBurnSec { get; init; }
    public required float GarlandTickDamage { get; init; }
    public required float GarlandTickSec { get; init; }
}

/// <summary>His Wrath Fire: started as the Asura's numbers, now his own.</summary>
public sealed class RealmFire
{
    public required float ReachM { get; init; }
    public required float SpeedMps { get; init; }
    public required float Damage { get; init; }
    public required float OnFireStacks { get; init; }
    public required FireWaveNumbers Wave { get; init; }
}

/// <summary>Every fighter in range is pulled in, then bitten all round him.</summary>
public sealed class Gorge
{
    /// <summary>The pull's length when the realm arrives, and when the Last Turn passes it.</summary>
    public required float ArrivalSec { get; init; }
    public required float PassSec { get; init; }
    public required float RangeM { get; init; }
    public required float PullMps { get; init; }
    public required float BiteDamage { get; init; }
    public required float BiteRangeM { get; init; }
    public required float BiteKnockMps { get; init; }
}

public sealed class Doubt
{
    /// <summary>A false tell or hook fades this long before its strike.</summary>
    public required float FalseFadeSec { get; init; }
    public required ChainHookNumbers Hook { get; init; }
}

/// <summary>Two hooks fly in from the walls at your height; only one is real.</summary>
public sealed class ChainHookNumbers
{
    public required float Damage { get; init; }
    public required float SpeedMps { get; init; }
    /// <summary>How far out each hook starts.</summary>
    public required float FromM { get; init; }
    /// <summary>What it hits: this far across (plus the target's radius), this far up or down.</summary>
    public required float HitHalfWidthM { get; init; }
    public required float HitHalfHeightM { get; init; }
    public required float KnockAcrossMps { get; init; }
    public required float KnockUpMps { get; init; }
}

public sealed class Delusion
{
    public required BlindCharge Charge { get; init; }
    public required MirrorImages Images { get; init; }
}

/// <summary>He charges, and his images charge with him, one ahead and one behind: jump them.</summary>
public sealed class BlindCharge
{
    public required float Damage { get; init; }
    public required float SpeedMps { get; init; }
    public required float DurationSec { get; init; }
    /// <summary>How far ahead and behind the images start.</summary>
    public required float SpacingM { get; init; }
    /// <summary>A wall ends the charge only after it has run this long.</summary>
    public required float WallGraceSec { get; init; }
    /// <summary>What it hits: this far across (plus the target's radius), from this far above to this far below.</summary>
    public required float HitHalfWidthM { get; init; }
    public required float HitAboveM { get; init; }
    public required float HitBelowM { get; init; }
    public required float KnockAcrossMps { get; init; }
    public required float KnockUpMps { get; init; }
}

/// <summary>Images that stay beside him and copy his blows a beat late and weaker; a popped one reforms.</summary>
public sealed class MirrorImages
{
    public required int Count { get; init; }
    public required float DelaySec { get; init; }
    public required float DamageShare { get; init; }
    public required float ReformSec { get; init; }
    public required float BesideM { get; init; }
}

/// <summary>His rules' thresholds: the noose from this distance (to its reach); the Hand on a
/// player who has stood still (within handStillM) or stood high (handHighM up) for handStillSec;
/// when he walks in (shares of the rake's reach); how soon each hand is tried again.</summary>
public sealed class MaraBrain
{
    public required float NooseBeyondM { get; init; }
    public required float HandStillSec { get; init; }
    public required float HandStillM { get; init; }
    public required float HandHighM { get; init; }
    public required float CloseInBeyondShare { get; init; }
    public required float CloseInDeadZoneShare { get; init; }
    public required float ThroneClawRepeatSec { get; init; }
    public required float NooseRepeatSec { get; init; }
    public required float ClawRepeatSec { get; init; }
    public required float HandRepeatSec { get; init; }
}
