using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Protagonists/Cleopastar.json</c>: Cleopastar's whole kit (<c>Docs/Cleopastar.gdd</c> v3.2).
/// Her stars are shots every section uses (<see cref="CleoShots"/>): the basic attack throws them,
/// Nut's Decree sends them Gliding, the Eye of Ra makes one a sun, and the Duat's white hole and
/// her arrival burst them out. Read through her instance (<c>Cleopastar.N</c>), and handed to the
/// star, the sun and the blackhole she makes; not sealed, so a boss's type can extend it.
/// The Duat's ride (3 s), its ratio (0.5) and its map are the realm's (<c>RealmTable</c>).
/// </summary>
public class CleopastarNumbers : FighterNumbers
{
    public const string Path = "Protagonists/Cleopastar";

    /// <summary>Star Shot: a star flies to her aim and hovers there.</summary>
    public required CleoBa Ba { get; init; }
    /// <summary>Nut's Decree (Shift): every star at rest Glides at the captured point, her sun with them.</summary>
    public required CleoCooldown Skill1 { get; init; }
    /// <summary>The Eye of Ra (E): the star nearest her aim becomes a sun (<see cref="CleoShots.Sun"/>).</summary>
    public required CleoCooldown Skill2 { get; init; }
    /// <summary>The Duat Gate (Q): a blackhole that is a passage, its white hole and the laser inside.</summary>
    public required CleoUlt Ult { get; init; }
    /// <summary>Heliacal Rising (Tab): a shove, then stars to the five points of a star.</summary>
    public required CleoArrival Arrival { get; init; }
    /// <summary>The star and the sun.</summary>
    public required CleoShots Shots { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Ba.MaxStars < 1) yield return $"ba.maxStars {Ba.MaxStars} must be at least 1";
        if (Ba.MinDistanceM > Ba.MaxDistanceM) yield return "ba.minDistanceM must not pass ba.maxDistanceM";
        if (Shots.Star.Glide.RampSec <= 0f) yield return "shots.star.glide.rampSec must be above 0 (its speed and damage ramp over it)";
        if (Shots.Star.Glide.RepeatHitMult.Length < 1) yield return "shots.star.glide.repeatHitMult needs at least one row (the first hit)";
        if (Shots.Sun.MaxLevel < 1) yield return $"shots.sun.maxLevel {Shots.Sun.MaxLevel} must be at least 1";
        if (Shots.Sun.Flare.Ticks < 1) yield return $"shots.sun.flare.ticks {Shots.Sun.Flare.Ticks} must be at least 1";
        if (Shots.Sun.Shot.RampSec <= 0f) yield return "shots.sun.shot.rampSec must be above 0 (its speed ramps over it)";
        if (Shots.Sun.Foes.PullEaseM <= 0f) yield return "shots.sun.foes.pullEaseM must be above 0 (the pull eases over it)";
    }
}

/// <summary>Star Shot (<c>ControlAction.Attack</c>).</summary>
public sealed class CleoBa
{
    /// <summary>Stars and her sun on the field, all counted: at this many she throws no more.</summary>
    public required int MaxStars { get; init; }
    public required float SpeedMps { get; init; }
    /// <summary>A release before this distance is buffered: the star stops here.</summary>
    public required float MinDistanceM { get; init; }
    /// <summary>Held, it stops here.</summary>
    public required float MaxDistanceM { get; init; }
}

/// <summary>An ability whose only number is its cooldown (its effects are the shots').</summary>
public sealed class CleoCooldown
{
    public required float CooldownSec { get; init; }
}

/// <summary>The Duat Gate: the hole on the battlefield, the void inside it, the white hole a rider
/// leaves through, and her basic attack inside (a laser on the battlefield).</summary>
public sealed class CleoUlt
{
    public required float LifeSec { get; init; }
    /// <summary>The hole: touching it is falling in.</summary>
    public required float RadiusM { get; init; }
    public required float DriftMps { get; init; }
    /// <summary>Born this far clear of her hit circle, so falling in is her choice.</summary>
    public required float SpawnGapM { get; init; }
    public required CleoDuatVoid Void { get; init; }
    public required CleoWhiteHoleNumbers WhiteHole { get; init; }
    public required CleoLaserNumbers Laser { get; init; }
}

/// <summary>The soft volume over the whole Duat (no ground, no gravity: those are the realm's rule).</summary>
public sealed class CleoDuatVoid
{
    /// <summary>A rider swims at this share of their speed (the soft volume's <c>StagnationIndex</c>).</summary>
    public required float StagnationIndex { get; init; }
    /// <summary>How fast a stroke or a blow settles (the soft volume's <c>Drag</c>).</summary>
    public required float Drag { get; init; }
}

/// <summary>Where a rider comes out: it hits all hostile within its radius and throws them out.</summary>
public sealed class CleoWhiteHoleNumbers
{
    public required float RadiusM { get; init; }
    public required float Damage { get; init; }
    public required float KnockbackMps { get; init; }
    /// <summary>When the rider is Cleopastar: stars Gliding out of it to the points of a star.</summary>
    public required int BurstStars { get; init; }
}

/// <summary>Her basic attack inside the Duat: a line through her way-out point, both ways, across
/// the battlefield; it warns, then burns once.</summary>
public sealed class CleoLaserNumbers
{
    public required float WarnSec { get; init; }
    public required float HalfWidthM { get; init; }
    public required float Damage { get; init; }
    public required float KnockbackMps { get; init; }
}

/// <summary>Heliacal Rising.</summary>
public sealed class CleoArrival
{
    /// <summary>Foes this near (hit circles count) are thrown back: no hit, no stun, no damage.</summary>
    public required float ShoveRadiusM { get; init; }
    /// <summary>Times the foe's poise.</summary>
    public required float ShoveMps { get; init; }
    /// <summary>Stars Gliding out of her to the points of a star.</summary>
    public required int Stars { get; init; }
}

public sealed class CleoShots
{
    public required CleoStarNumbers Star { get; init; }
    public required CleoSunNumbers Sun { get; init; }
}

/// <summary>One star. Three sizes, three jobs: its core (drawn at that size), the blast that is
/// also its foe trigger, and a terrain probe on solid ground only (it passes one-way platforms).</summary>
public sealed class CleoStarNumbers
{
    public required float LifeSec { get; init; }
    public required float HoverSec { get; init; }
    public required float FallMps { get; init; }
    /// <summary>The star's body: what a sun touches and what a caught star grazes with.</summary>
    public required float CoreRadiusM { get; init; }
    /// <summary>The foe trigger and the explosion.</summary>
    public required float BlastRadiusM { get; init; }
    public required float TerrainProbeRadiusM { get; init; }
    /// <summary>Ground is ignored this long after it is thrown or burst out (no spawn-frame hit).</summary>
    public required float TerrainWaiverSec { get; init; }
    /// <summary>A star at rest's blast.</summary>
    public required float Damage { get; init; }
    /// <summary>A star a sun holds grazes each foe it touches on the way in, once each.</summary>
    public required float GrazeDamage { get; init; }
    public required CleoJumpVolume JumpVolume { get; init; }
    public required CleoGlide Glide { get; init; }
}

/// <summary>A star at rest is a small soft volume for her alone: inside it, with no jump left, she
/// may spend it for one.</summary>
public sealed class CleoJumpVolume
{
    public required float RadiusM { get; init; }
    public required float StagnationIndex { get; init; }
    public required float GravityIndex { get; init; }
}

/// <summary>A gliding star (Shift, the white hole's burst, her arrival): its speed, damage and
/// knockback ramp up together over <see cref="RampSec"/>.</summary>
public sealed class CleoGlide
{
    public required float StartSpeedMps { get; init; }
    public required float MaxSpeedMps { get; init; }
    public required float RampSec { get; init; }
    public required float LifeSec { get; init; }
    /// <summary>Its blast at the ramp's end (it starts at the star's <c>damage</c>).</summary>
    public required float MaxDamage { get; init; }
    public required float MaxKnockbackMps { get; init; }
    /// <summary>One volley's blasts on one foe: its first, second, then every later one.</summary>
    public required float[] RepeatHitMult { get; init; }
}

/// <summary>The Eye of Ra's sun: made by E from a star, fed by stars, shot by Nut's Decree, and
/// flaring at its level. Each absorbed star is a level; each level grows what has a <c>grow</c>.</summary>
public sealed class CleoSunNumbers
{
    public required float LifeSec { get; init; }
    /// <summary>A second E this soon is a double tap, not a recast.</summary>
    public required float RecastAfterSec { get; init; }
    /// <summary>Its own star and those it absorbs.</summary>
    public required int MaxLevel { get; init; }
    /// <summary>Its disc: what absorbs a star, and what a Decree aimed at it means.</summary>
    public required float CoreRadiusM { get; init; }
    public required float CoreGrowM { get; init; }
    public required CleoSunStars Stars { get; init; }
    public required CleoSunFoes Foes { get; init; }
    public required CleoSunFlare Flare { get; init; }
    public required CleoSunShot Shot { get; init; }
}

/// <summary>Stars at rest within range are caught: they stop exploding and drift in.</summary>
public sealed class CleoSunStars
{
    public required float RangeM { get; init; }
    public required float RangeGrowM { get; init; }
    public required float PullMps { get; init; }
}

/// <summary>Foes within range are drawn toward its heart.</summary>
public sealed class CleoSunFoes
{
    public required float RangeM { get; init; }
    public required float RangeGrowM { get; init; }
    public required float PullMps { get; init; }
    public required float PullGrowMps { get; init; }
    /// <summary>The pull eases over its last stretch, so a foe at the heart is held, not shaken.</summary>
    public required float PullEaseM { get; init; }
}

/// <summary>The flare: ticks that burn, stun and execute everything in the foe range.</summary>
public sealed class CleoSunFlare
{
    public required int Ticks { get; init; }
    public required float TickSec { get; init; }
    public required float Damage { get; init; }
    public required float DamageGrow { get; init; }
    public required float StunSec { get; init; }
    /// <summary>A foe left under this share of its HP by a tick is executed.</summary>
    public required float ExecuteBelowShare { get; init; }
    /// <summary>The last tick throws them out.</summary>
    public required float LastTickKnockbackMps { get; init; }
    /// <summary>It keeps pulling this long after its last tick.</summary>
    public required float LingerSec { get; init; }
}

/// <summary>Nut's Decree shoots the sun (round 2): a gliding star's line; it flares where it meets
/// a foe, solid ground or its line's end.</summary>
public sealed class CleoSunShot
{
    public required float StartSpeedMps { get; init; }
    public required float MaxSpeedMps { get; init; }
    public required float RampSec { get; init; }
    public required float LifeSec { get; init; }
    /// <summary>It meets a foe whose hit circle comes this near its heart — or its disc and
    /// <see cref="TriggerOverCoreM"/> more, once that is larger.</summary>
    public required float TriggerMinM { get; init; }
    public required float TriggerOverCoreM { get; init; }
    public required float TerrainProbeRadiusM { get; init; }
    public required float TerrainWaiverSec { get; init; }
    /// <summary>A Decree aimed within this many of its disc's radii is a Decree to feed it: the
    /// stars glide into it and it stays.</summary>
    public required float FeedAimCoreMult { get; init; }
}
