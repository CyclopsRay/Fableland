using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Bosses/Asura.json</c>: the Asura of Wrath (修罗), Avīci's warden of 嗔 Anger (Docs/Zone6.gdd
/// §5.1) — a kit of its own on a fighter's file. Read through its instance (<c>AsuraWrath.N</c>).
/// Damage is before its boss block's share and the level's attack.
/// </summary>
public sealed class AsuraNumbers : BossFighterNumbers
{
    /// <summary>Six-Arm Flurry.</summary>
    public required SixArmFlurry Ba { get; init; }
    /// <summary>Wrath Fire.</summary>
    public required WrathFire Skill1 { get; init; }
    /// <summary>Vajra Throw.</summary>
    public required VajraThrow Skill2 { get; init; }
    /// <summary>Rising Wrath.</summary>
    public required RisingWrath Passive { get; init; }
    public required AsuraBrain Brain { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Ba.Hits < 1 || Ba.EnragedHits < 1) yield return "ba: a flurry is at least one hit";
    }
}

/// <summary>Cone hits a beat apart; only the last one shoves (a shove's grace would swallow the rest).</summary>
public sealed class SixArmFlurry
{
    public required float RangeM { get; init; }
    public required float HalfAngleDeg { get; init; }
    public required float Damage { get; init; }
    public required float GapSec { get; init; }
    public required float ShoveMps { get; init; }
    public required int Hits { get; init; }
    public required int EnragedHits { get; init; }
}

/// <summary>Two floor waves, left and right; a jump clears them. Māra borrows it in the Wrath realm.</summary>
public sealed class WrathFire
{
    public required float CooldownSec { get; init; }
    public required float ReachM { get; init; }
    public required float SpeedMps { get; init; }
    public required float Damage { get; init; }
    /// <summary>OnFire stacks a wave lays on what it touches.</summary>
    public required float OnFireStacks { get; init; }
    public required FireWaveNumbers Wave { get; init; }
}

/// <summary>One wave of Wrath Fire: its box (foot on the floor) and the knock it gives.</summary>
public sealed class FireWaveNumbers
{
    public required float WidthM { get; init; }
    public required float HeightM { get; init; }
    public required float KnockAcrossMps { get; init; }
    public required float KnockUpMps { get; init; }
}

/// <summary>The vajra flies out and returns, hurting once each way.</summary>
public sealed class VajraThrow
{
    public required float CooldownSec { get; init; }
    public required float ReachM { get; init; }
    public required float SpeedMps { get; init; }
    public required float Damage { get; init; }
    /// <summary>Where it leaves the hand: ahead and up.</summary>
    public required float ThrowAheadM { get; init; }
    public required float ThrowUpM { get; init; }
    public required VajraNumbers Vajra { get; init; }
}

public sealed class VajraNumbers
{
    public required float RadiusM { get; init; }
    /// <summary>It is gone after this long, caught or not.</summary>
    public required float MaxSec { get; init; }
    /// <summary>It is back in hand within this distance of its thrower.</summary>
    public required float CatchM { get; init; }
    public required float KnockAcrossMps { get; init; }
    public required float KnockUpMps { get; init; }
}

/// <summary>The more it is hurt, the faster it acts: cooldowns and attack interval × (1 − maxCutShare ×
/// the share of HP missing); enraged (four arms) below a share of its HP.</summary>
public sealed class RisingWrath
{
    public required float MaxCutShare { get; init; }
    public required float EnrageBelowHpShare { get; init; }
}

/// <summary>Its rules' thresholds: the vajra from this distance out (to its reach), when it closes
/// in (shares of the flurry's reach), and how soon each hand is tried again.</summary>
public sealed class AsuraBrain
{
    public required float VajraBeyondM { get; init; }
    public required float CloseInBeyondShare { get; init; }
    public required float CloseInDeadZoneShare { get; init; }
    public required float FlurryRepeatSec { get; init; }
    public required float VajraRepeatSec { get; init; }
    public required float WrathFireRepeatSec { get; init; }
}
