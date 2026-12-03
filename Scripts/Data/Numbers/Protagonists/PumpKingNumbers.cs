using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Protagonists/PumpKing.json</c>: PumpKing's whole kit (<c>Docs/PumpKing.gdd</c> v1.8+). Read
/// through his instance (<c>PumpKing.N</c>); his head and his Black Prison are handed their parts.
/// Not sealed: BOSS PumpKing's type extends it (T60 §3, v0.16 step 2).
/// </summary>
public class PumpKingNumbers : FighterNumbers
{
    public const string Path = "Protagonists/PumpKing";

    /// <summary>The protagonist's numbers, for code with no PumpKing at hand (a check, a static
    /// accessor kept for one); a kit reads its own instance's.</summary>
    public static PumpKingNumbers Protagonist => Balance.Load<PumpKingNumbers>(Path);

    /// <summary>Throw Head / Air Burst (PumpKing.gdd, Basic Attack).</summary>
    public required PumpKingBa Ba { get; init; }
    /// <summary>Soul Form (Shift).</summary>
    public required PumpKingSoul Skill1 { get; init; }
    /// <summary>Pump Up (E), and the shell it builds (the passive Pumpkin Shell).</summary>
    public required PumpKingPump Skill2 { get; init; }
    /// <summary>The Black Prison (Q): his ultimate's space and what grows in it.</summary>
    public required PumpKingPrison Ult { get; init; }
    /// <summary>"Make Way for the King" (Tab arrival).</summary>
    public required PumpKingArrival Arrival { get; init; }
    /// <summary>His head, thrown (BA), burst on his neck (Shift) or set off by the prison's recast (Q).</summary>
    public required PumpKingShots Shots { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Skill2.MaxStacks < 1) yield return $"skill2.maxStacks {Skill2.MaxStacks} must be at least 1";
        if (Skill2.MoveSpeedPenaltyShare is < 0f or >= 1f) yield return "skill2.moveSpeedPenaltyShare must be in [0, 1)";
        if (Ult.Pumpkins.EverySec <= 0f) yield return "ult.pumpkins.everySec must be above 0";
        if (Ult.Pumpkins.MinRadiusM > Ult.Pumpkins.MaxRadiusM) yield return "ult.pumpkins.minRadiusM must not exceed maxRadiusM";
        if (Ult.Pumpkins.MinDamage > Ult.Pumpkins.MaxDamage) yield return "ult.pumpkins.minDamage must not exceed maxDamage";
        if (Ult.Pumpkins.MinSpeedMps > Ult.Pumpkins.MaxSpeedMps) yield return "ult.pumpkins.minSpeedMps must not exceed maxSpeedMps";
        if (Ult.Pumpkins.SpawnShare is <= 0f or > 1f) yield return "ult.pumpkins.spawnShare must be in (0, 1]";
        if (Shots.Head.Volley.DamageShare is < 0f or > 1f) yield return "shots.head.volley.damageShare must be in [0, 1]";
    }
}

public sealed class PumpKingBa
{
    /// <summary>The throw's speed; his own velocity is added (PumpKing.gdd, Throw Head).</summary>
    public required float LaunchSpeedMps { get; init; }
    /// <summary>Heads one throw sends, and the angle between two of them about the aim (his is one;
    /// BOSS PumpKing throws a spread).</summary>
    public required int Heads { get; init; }
    public required float SpreadDeg { get; init; }
}

public sealed class PumpKingSoul
{
    public required float CooldownSec { get; init; }
    /// <summary>The flight, invincible throughout.</summary>
    public required float DurationSec { get; init; }
    /// <summary>Free flight in 2D, whatever the pumps.</summary>
    public required float SpeedMps { get; init; }
}

public sealed class PumpKingPump
{
    /// <summary>Between two pumps.</summary>
    public required float CooldownSec { get; init; }
    public required int MaxStacks { get; init; }
    /// <summary>Shell each stack adds (it absorbs damage after TempHP, before HP).</summary>
    public required float ShieldPerStack { get; init; }
    /// <summary>How much slower he walks at <see cref="MaxStacks"/>, linear in the stacks.</summary>
    public required float MoveSpeedPenaltyShare { get; init; }
}

public sealed class PumpKingPrison
{
    /// <summary>The farthest from him its centre may be; an aim farther off is pulled back.</summary>
    public required float CastRangeM { get; init; }
    /// <summary>The circle on the battlefield (the owner's number). Its heart is his head's blast.</summary>
    public required float RadiusM { get; init; }
    /// <summary>The warning before it forms: nothing happens to anyone.</summary>
    public required float WarnSec { get; init; }
    /// <summary>How long it stands once formed.</summary>
    public required float HoldSec { get; init; }
    public required PumpKingRecast Recast { get; init; }
    public required PumpKingPumpkins Pumpkins { get; init; }
}

public sealed class PumpKingRecast
{
    /// <summary>The mouth's windup before he blinks into it.</summary>
    public required float MouthSec { get; init; }
    /// <summary>The blast at the mouth: his head's damage times this (no shove).</summary>
    public required float BlastDamageMult { get; init; }
}

public sealed class PumpKingPumpkins
{
    /// <summary>One as it forms, then one every this while it stands (holdSec / everySec of them).</summary>
    public required float EverySec { get; init; }
    /// <summary>Growing: harmless, a tell.</summary>
    public required float GrowSec { get; init; }
    public required float MinRadiusM { get; init; }
    public required float MaxRadiusM { get; init; }
    /// <summary>By size, times his damage multiplier at the cast.</summary>
    public required float MinDamage { get; init; }
    public required float MaxDamage { get; init; }
    public required float MinSpeedMps { get; init; }
    public required float MaxSpeedMps { get; init; }
    /// <summary>Where they grow: within this share of the realm's exit border around its centre.</summary>
    public required float SpawnShare { get; init; }
    /// <summary>A pumpkin that touches nothing bursts after this.</summary>
    public required float LifetimeSec { get; init; }
}

public sealed class PumpKingArrival
{
    /// <summary>Pumps he arrives with (the shove is his head's blast radius and knockback).</summary>
    public required int Pumps { get; init; }
}

public sealed class PumpKingShots
{
    public required PumpKingHeadNumbers Head { get; init; }
}

public sealed class PumpKingHeadNumbers
{
    /// <summary>A body it fights takes this on contact, then the blast.</summary>
    public required float ContactDamage { get; init; }
    /// <summary>A head that touches nothing (thrown off the world) goes off after this.</summary>
    public required float LifetimeSec { get; init; }
    /// <summary>Its terminal fall speed: a head off a height carries far on it.</summary>
    public required float MaxFallMps { get; init; }
    public required PumpKingBlast Blast { get; init; }
    public required PumpKingVolley Volley { get; init; }
}

public sealed class PumpKingBlast
{
    /// <summary>Also the Black Prison's heart and his Tab arrival's shove radius.</summary>
    public required float RadiusM { get; init; }
    public required float Damage { get; init; }
    /// <summary>Outward from its centre; also his Tab arrival's shove.</summary>
    public required float KnockbackMps { get; init; }
}

public sealed class PumpKingVolley
{
    /// <summary>A hit from another head within this of a head's full hit on the same body…</summary>
    public required float WindowSec { get; init; }
    /// <summary>…deals this share of its damage (v0.15 round 3, the owner).</summary>
    public required float DamageShare { get; init; }
}
