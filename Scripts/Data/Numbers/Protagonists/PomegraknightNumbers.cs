using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Protagonists/Pomegraknight.json</c>: Pomegraknight's whole kit (<c>Docs/Pomegraknight.gdd</c>
/// v1.2), formerly the numeric exports and consts of <c>Pomegraknight</c>, <c>PomeSeed</c> and
/// <c>PomeFirePatch</c> (v0.16). Read through her instance (<c>Pomegraknight.N</c>); a seed and a fire
/// patch are handed the file they were thrown from, and read hers when placed alone. Not sealed, so
/// a boss's type can extend it.
/// </summary>
public class PomegraknightNumbers : FighterNumbers
{
    public const string Path = "Protagonists/Pomegraknight";

    /// <summary>Pome Slash: the three-stage melee combo.</summary>
    public required PomeBa Ba { get; init; }
    /// <summary>Blush (Shift), and the Fire Tornado it arms.</summary>
    public required PomeSkill1 Skill1 { get; init; }
    /// <summary>Pome Seed Eruption (E).</summary>
    public required PomeSkill2 Skill2 { get; init; }
    /// <summary>Pome Grenade (Q): a placeholder until the owner designs her ultimate.</summary>
    public required PomeUlt Ult { get; init; }
    /// <summary>Pomegranate Drop: the Tab arrival.</summary>
    public required PomeBurst Arrival { get; init; }
    /// <summary>The seed, thrown by E and by the ult.</summary>
    public required PomeShots Shots { get; init; }
    /// <summary>Burning, as her passive reads it, and the fire a burning seed leaves.</summary>
    public required PomeStatuses Statuses { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Ba.StageDamage.Length < 1) yield return "ba.stageDamage needs at least one stage";
        if (Skill1.Tornado.TickSec <= 0f) yield return "skill1.tornado.tickSec must be above 0";
        if (Skill2.SeedsPerWave.Length < 1) yield return "skill2.seedsPerWave needs at least one wave";
        if (Skill2.WaveGapsSec.Length != Skill2.SeedsPerWave.Length - 1)
            yield return $"skill2.waveGapsSec has {Skill2.WaveGapsSec.Length} gaps for {Skill2.SeedsPerWave.Length} waves (one fewer than the waves)";
        if (Skill2.ConeMinDeg > Skill2.ConeMaxDeg) yield return "skill2.coneMinDeg must not be above coneMaxDeg";
        if (Ult.ConeMinDeg > Ult.ConeMaxDeg) yield return "ult.coneMinDeg must not be above coneMaxDeg";
        if (Statuses.FirePatch.TickSec <= 0f) yield return "statuses.firePatch.tickSec must be above 0";
        if (Statuses.FirePatch.MaxLive < 1) yield return "statuses.firePatch.maxLive must be at least 1";
    }
}

/// <summary>Pome Slash: a cone in front of her, the stages in turn.</summary>
public sealed class PomeBa
{
    /// <summary>Each stage's damage, in order (the combo starts over after the last).</summary>
    public required float[] StageDamage { get; init; }
    /// <summary>The cone's reach.</summary>
    public required float RangeM { get; init; }
    /// <summary>Half the cone's angle, either side of her facing.</summary>
    public required float HalfAngleDeg { get; init; }
    public required float KnockbackMps { get; init; }
    /// <summary>Her move speed is multiplied by this for <see cref="SwingSlowSec"/> after each swing.</summary>
    public required float SwingSlowMult { get; init; }
    public required float SwingSlowSec { get; init; }
}

/// <summary>Blush: she sets herself alight, and her next BA within the window is the Fire Tornado.</summary>
public sealed class PomeSkill1
{
    public required float CooldownSec { get; init; }
    /// <summary>How long Blush keeps her burning (her passive on).</summary>
    public required float BurnSec { get; init; }
    public required PomeTornado Tornado { get; init; }
}

/// <summary>The Fire Tornado: a box round her that ticks while she moves in it.</summary>
public sealed class PomeTornado
{
    /// <summary>After Blush, the next BA within this long is the tornado.</summary>
    public required float WindowSec { get; init; }
    public required float DurationSec { get; init; }
    public required float TickSec { get; init; }
    /// <summary>Per tick, to each target in the box.</summary>
    public required float Damage { get; init; }
    /// <summary>The box's half-width and half-height, centred on her.</summary>
    public required float HalfWidthM { get; init; }
    public required float HalfHeightM { get; init; }
    /// <summary>The shove outward on each tick.</summary>
    public required float PushMps { get; init; }
    /// <summary>DEF points while it spins (damage taken × 100/(100 + defense)).</summary>
    public required float Defense { get; init; }
}

/// <summary>Pome Seed Eruption: waves of seeds in an upward fan.</summary>
public sealed class PomeSkill2
{
    public required float CooldownSec { get; init; }
    /// <summary>Seeds in each wave, in order.</summary>
    public required int[] SeedsPerWave { get; init; }
    /// <summary>The wait before each wave after the first.</summary>
    public required float[] WaveGapsSec { get; init; }
    /// <summary>A seed's launch speed (the ult's seeds fly at it too).</summary>
    public required float SpeedMps { get; init; }
    /// <summary>The fan, world-space degrees anticlockwise from +X with Y up (90 = straight up).</summary>
    public required float ConeMinDeg { get; init; }
    public required float ConeMaxDeg { get; init; }
}

/// <summary>A ring of fire from her centre (the arrival; the ult's burst).</summary>
public class PomeBurst
{
    public required float RadiusM { get; init; }
    /// <summary>To each hostile the circle touches.</summary>
    public required float Damage { get; init; }
    public required float PushMps { get; init; }
    /// <summary>The shove's lean upward: this share of the outward direction is added upward
    /// before it is scaled to <see cref="PushMps"/>.</summary>
    public required float LiftShare { get; init; }
    /// <summary>Burning laid on each hostile it hits.</summary>
    public required float BurnSec { get; init; }
    /// <summary>Burning laid on her (her passive on).</summary>
    public required float SelfBurnSec { get; init; }
}

/// <summary>Pome Grenade: the burst, and a fan of burning seeds.</summary>
public sealed class PomeUlt : PomeBurst
{
    public required int Seeds { get; init; }
    public required float ConeMinDeg { get; init; }
    public required float ConeMaxDeg { get; init; }
}

public sealed class PomeShots
{
    public required PomeSeedNumbers Seed { get; init; }
}

/// <summary>A pomegranate seed: a gravity arc that ends on its first body or floor.</summary>
public sealed class PomeSeedNumbers
{
    /// <summary>The seed's own gravity (times its thrower's share of gravity at the throw).</summary>
    public required float GravityMps2 { get; init; }
    public required float LifetimeSec { get; init; }
    /// <summary>The first seed of a fan to strike a target deals this, the fan's others
    /// <see cref="LaterHitDamage"/>.</summary>
    public required float FirstHitDamage { get; init; }
    public required float LaterHitDamage { get; init; }
    public required float KnockbackMps { get; init; }
    public required float StunSec { get; init; }
    /// <summary>Burning laid on the target, by a seed she threw burning.</summary>
    public required float BurnSec { get; init; }
}

public sealed class PomeStatuses
{
    public required PomeBurning Burning { get; init; }
    public required PomeFirePatchNumbers FirePatch { get; init; }
}

/// <summary>Pomegranate Shell: what burning does for her.</summary>
public sealed class PomeBurning
{
    /// <summary>Her slashes deal this many times their stage damage while she burns.</summary>
    public required float ComboMult { get; init; }
}

/// <summary>The fire a burning seed leaves where it comes down on a floor.</summary>
public sealed class PomeFirePatchNumbers
{
    /// <summary>Half the strip's width, either side of where the seed came down.</summary>
    public required float HalfWidthM { get; init; }
    /// <summary>How high above the ground the strip reaches.</summary>
    public required float HeightM { get; init; }
    public required float LifetimeSec { get; init; }
    /// <summary>How often it sets the bodies standing in it burning.</summary>
    public required float TickSec { get; init; }
    /// <summary>The Burning each tick lays (refreshed, never added).</summary>
    public required float BurnSec { get; init; }
    /// <summary>A seed landing this close to a live patch of hers renews it instead.</summary>
    public required float MergeM { get; init; }
    /// <summary>At most this many of one owner's burn at once; the oldest goes out.</summary>
    public required int MaxLive { get; init; }
}
