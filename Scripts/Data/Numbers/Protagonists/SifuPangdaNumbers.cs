using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Protagonists/SifuPangda.json</c>: Sifu Pangda's whole kit (<c>Docs/Sifu Pangda.gdd</c> v1.2),
/// formerly <c>SifuPangdaDef</c>. Two stances share every input: <b>Fuhu</b> while he stands on
/// the ground, <b>Heli</b> in the air and in soft volumes, so each ability section holds a
/// <c>fuhu</c> and a <c>heli</c> part. Read through his instance (<c>SifuPangda.N</c>); not sealed,
/// so a boss's type can extend it.
/// </summary>
public class SifuPangdaNumbers : FighterNumbers
{
    public const string Path = "Protagonists/SifuPangda";

    /// <summary>气定神闲: the Chi shield.</summary>
    public required SifuPassive Passive { get; init; }
    /// <summary>降龙伏虎: the Palm Combo (Fuhu) and the Falling Crane (Heli).</summary>
    public required SifuBa Ba { get; init; }
    /// <summary>破竹 (Shift): the Tiger-Subduing Kick (Fuhu) and the Crane Flight (Heli).</summary>
    public required SifuSkill1 Skill1 { get; init; }
    /// <summary>独酌 (E): the Drink (Fuhu) and the Bottle Throw (Heli).</summary>
    public required SifuSkill2 Skill2 { get; init; }
    /// <summary>归一: deferred, no numbers yet.</summary>
    public required NoNumbers Ult { get; init; }
    /// <summary>He has no Tab arrival yet.</summary>
    public required NoNumbers Arrival { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Ba.Fuhu.Stacks < 1) yield return $"ba.fuhu.stacks {Ba.Fuhu.Stacks} must be at least 1";
        if (Ba.Fuhu.LungeSec <= 0f) yield return "ba.fuhu.lungeSec must be above 0 (the lunge's speed is its length over it)";
        if (Skill2.Fuhu.ShieldAtSec > Skill2.Fuhu.DurationSec) yield return "skill2.fuhu.shieldAtSec must fall inside the drink";
    }
}

/// <summary>An ability with no numbers yet (a deferred ultimate, a missing arrival): the section
/// is there, empty, so every tool can walk every fighter (T60 §3).</summary>
public sealed class NoNumbers
{
}

public sealed class SifuPassive
{
    public required SifuChi Chi { get; init; }
}

/// <summary>A shield fed by the damage he deals, which decays once he has been out of combat a while.</summary>
public sealed class SifuChi
{
    public required float ShieldPerDamageDealt { get; init; }
    public required float ShieldCap { get; init; }
    /// <summary>Out of combat this long before it starts to decay.</summary>
    public required float DecayAfterSec { get; init; }
    public required float DecayPerSec { get; init; }
}

public sealed class SifuBa
{
    public required FuhuPalm Fuhu { get; init; }
    public required FallingCrane Heli { get; init; }
}

/// <summary>Palm Combo: a box in front of him after a windup, then a short lunge.</summary>
public sealed class FuhuPalm
{
    /// <summary>The combo's stages (palms before it starts over).</summary>
    public required int Stacks { get; init; }
    public required float Damage { get; init; }
    public required float WidthM { get; init; }
    public required float HeightM { get; init; }
    public required float StunSec { get; init; }
    public required float WindupSec { get; init; }
    public required float RecoverySec { get; init; }
    /// <summary>The lunge: this far, over this long, during the recovery.</summary>
    public required float LungeM { get; init; }
    public required float LungeSec { get; init; }
}

/// <summary>Falling Crane: a straight dive; landing knocks up everything in a box at his feet.</summary>
public sealed class FallingCrane
{
    public required float SpeedMps { get; init; }
    public required float ImpactWidthM { get; init; }
    public required float ImpactHeightM { get; init; }
    public required float Damage { get; init; }
    public required float KnockupMps { get; init; }
    public required float StunSec { get; init; }
    public required float RecoverySec { get; init; }
}

public sealed class SifuSkill1
{
    public required TigerKick Fuhu { get; init; }
    public required CraneFlight Heli { get; init; }
}

/// <summary>Tiger-Subduing Kick: a large box standing on his feet, after a long windup.</summary>
public sealed class TigerKick
{
    public required float CooldownSec { get; init; }
    public required float WindupSec { get; init; }
    public required float WidthM { get; init; }
    public required float HeightM { get; init; }
    public required float Damage { get; init; }
    public required float KnockbackMps { get; init; }
    public required float StunSec { get; init; }
}

/// <summary>Crane Flight: a dash toward the aim that stops at the first foe in a box ahead, or
/// at a surface, or at its distance, and strikes a box around him.</summary>
public sealed class CraneFlight
{
    public required float CooldownSec { get; init; }
    public required float SpeedMps { get; init; }
    public required float DistanceM { get; init; }
    /// <summary>The square ahead of him that stops the dash.</summary>
    public required float CheckBoxM { get; init; }
    /// <summary>The square around him that the strike hits.</summary>
    public required float ImpactBoxM { get; init; }
    public required float Damage { get; init; }
    public required float KnockbackMps { get; init; }
}

public sealed class SifuSkill2
{
    public required FuhuDrink Fuhu { get; init; }
    public required BottleThrow Heli { get; init; }
}

/// <summary>Drink: he slows for its length; the Chi shield fills to its cap partway through.</summary>
public sealed class FuhuDrink
{
    public required float CooldownSec { get; init; }
    public required float DurationSec { get; init; }
    /// <summary>This long into the drink the shield fills.</summary>
    public required float ShieldAtSec { get; init; }
    /// <summary>His speed while he drinks.</summary>
    public required float MoveMult { get; init; }
}

/// <summary>Bottle Throw: a straight bottle toward the aim that traps what it hits.</summary>
public sealed class BottleThrow
{
    public required float CooldownSec { get; init; }
    public required float SpeedMps { get; init; }
    public required float LifetimeSec { get; init; }
    public required float RadiusM { get; init; }
    public required float Damage { get; init; }
    public required float TrappedSec { get; init; }
}
