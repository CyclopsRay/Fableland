using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Bosses/Ferryman.json</c>: the Ferryman (渡魂人), the Void Frontier's first guardian
/// (Docs/Zone6.gdd §4.1) — a kit of his own on a fighter's file. Read through his instance
/// (<c>Ferryman.N</c>). Damage is before his boss block's share and the level's attack.
/// </summary>
public sealed class FerrymanNumbers : BossFighterNumbers
{
    /// <summary>Oar Sweep.</summary>
    public required OarSweep Ba { get; init; }
    /// <summary>Obol Toss.</summary>
    public required ObolToss Skill1 { get; init; }
    /// <summary>Undertow.</summary>
    public required Undertow Skill2 { get; init; }
    /// <summary>Skiff Ram: his phase-2 move (cue s3).</summary>
    public required SkiffRam Skill3 { get; init; }
    public required FerrymanBrain Brain { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Skill1.FanReachMult.Length == 0) yield return "skill1.fanReachMult: the fan throws at least one coin";
        if (Skill1.AimMinM > Skill1.AimMaxM) yield return "skill1: aimMinM must not pass aimMaxM";
    }
}

/// <summary>A cone in front of him: damage and a shove.</summary>
public sealed class OarSweep
{
    public required float RangeM { get; init; }
    public required float HalfAngleDeg { get; init; }
    public required float Damage { get; init; }
    public required float ShoveMps { get; init; }
}

/// <summary>A fan of coins lobbed at 45° under the place's gravity: each hits, and takes the toll.</summary>
public sealed class ObolToss
{
    public required float CooldownSec { get; init; }
    public required float Damage { get; init; }
    /// <summary>The ult charge a coin takes from the fighter it hits.</summary>
    public required float UltToll { get; init; }
    /// <summary>One coin per entry: × the throw's reach (short, on the player, long).</summary>
    public required float[] FanReachMult { get; init; }
    /// <summary>The reach he throws for: the player's distance, clamped to these; with no player, the default.</summary>
    public required float AimMinM { get; init; }
    public required float AimMaxM { get; init; }
    public required float AimDefaultM { get; init; }
    /// <summary>Where a coin leaves his hand: ahead of him and up.</summary>
    public required float ThrowAheadM { get; init; }
    public required float ThrowUpM { get; init; }
    public required ObolCoinNumbers Coin { get; init; }
}

public sealed class ObolCoinNumbers
{
    public required float LifetimeSec { get; init; }
    public required float RadiusM { get; init; }
    public required float KnockAcrossMps { get; init; }
    public required float KnockUpMps { get; init; }
}

/// <summary>Every fighter in range is dragged toward him; then he sweeps.</summary>
public sealed class Undertow
{
    public required float CooldownSec { get; init; }
    public required float RangeM { get; init; }
    public required float PullMps { get; init; }
    public required float DurationSec { get; init; }
}

/// <summary>Below a share of his HP, every so often: a lantern telegraph, then he rides across;
/// whatever stands in the box ahead of him is hit once and thrown.</summary>
public sealed class SkiffRam
{
    public required float BelowHpShare { get; init; }
    public required float EverySec { get; init; }
    public required float TelegraphSec { get; init; }
    public required float SpeedMps { get; init; }
    public required float Damage { get; init; }
    public required float KnockUpMps { get; init; }
    public required float KnockAcrossMps { get; init; }
    /// <summary>The longest ride.</summary>
    public required float MaxSec { get; init; }
    /// <summary>The box it hits: this far across (plus the target's radius), this far up or down.</summary>
    public required float HitHalfWidthM { get; init; }
    public required float HitHalfHeightM { get; init; }
    /// <summary>A wall ends the ride only after it has ridden this long.</summary>
    public required float WallGraceSec { get; init; }
}

/// <summary>His rules' thresholds (the brain): Undertow beyond this distance (within its range),
/// how close to his perch is home, and how soon a sweep or a toss may be tried again.</summary>
public sealed class FerrymanBrain
{
    public required float UndertowBeyondM { get; init; }
    public required float HomeDeadZoneM { get; init; }
    public required float SweepRepeatSec { get; init; }
    public required float ObolRepeatSec { get; init; }
}
