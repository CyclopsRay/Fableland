using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Foes/Crab.json</c>: the crab (FOES.gdd §3), the grounded melee bruiser. Its <c>body</c> is
/// <see cref="FoeBodyNumbers"/>; when its skills unlock is <c>Shared/FoeLevels.json</c>'s. Not
/// sealed: the boss crab's type extends it.
/// </summary>
public class CrabNumbers : FoeNumbers
{
    public const string Path = "Foes/Crab";

    public required CrabSight Sight { get; init; }
    public required CrabPassive Passive { get; init; }
    /// <summary>Skill 1, spawn-on-death: crabs born where it dies.</summary>
    public required CrabSpawn Skill1 { get; init; }
    /// <summary>Skill 2, the jump: a leap to the player's height.</summary>
    public required CrabJump Skill2 { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Sight.WidthM <= 0f || Sight.HeightM <= 0f || Sight.Improved.WidthM <= 0f || Sight.Improved.HeightM <= 0f)
            yield return "sight: every box must have a size";
        if (Skill1.MinLevel < 1) yield return $"skill1.minLevel {Skill1.MinLevel} must be a level";
    }
}

/// <summary>A box standing on the crab's feet, centred on it; a larger one from the level of
/// improved sight.</summary>
public sealed class CrabSight
{
    /// <summary>How often it looks.</summary>
    public required float IntervalSec { get; init; }
    public required float WidthM { get; init; }
    public required float HeightM { get; init; }
    public required SightBox Improved { get; init; }
}

public sealed class SightBox
{
    public required float WidthM { get; init; }
    public required float HeightM { get; init; }
}

public sealed class CrabPassive
{
    /// <summary>Soft Shell: a blow from the cone above it hurts more.</summary>
    public required SoftShell SoftShell { get; init; }
}

public sealed class SoftShell
{
    /// <summary>The whole cone, centred on straight up.</summary>
    public required float ConeDeg { get; init; }
    public required float DamageMult { get; init; }
}

public sealed class CrabSpawn
{
    public required int Babies { get; init; }
    /// <summary>A baby is this many levels below its parent, and never below <see cref="MinLevel"/>.</summary>
    public required int LevelDrop { get; init; }
    public required int MinLevel { get; init; }
    /// <summary>Where they appear: up to this far either side, and this far up.</summary>
    public required float SpreadM { get; init; }
    public required float LiftM { get; init; }
}

public sealed class CrabJump
{
    public required float CooldownSec { get; init; }
    /// <summary>It jumps when the player is this close…</summary>
    public required float TriggerRangeM { get; init; }
    /// <summary>…or rising faster than this share of a jump's launch speed.</summary>
    public required float TriggerRiseShare { get; init; }
    /// <summary>The lowest apex it aims for.</summary>
    public required float MinApexM { get; init; }
}

/// <summary><c>Bosses/BossCrab.json</c>: the placeholder boss crab, <c>basedOn: "Foes/Crab"</c> — the
/// crab with its contact and sight patched, and its <c>boss</c> block.</summary>
public sealed class BossCrabNumbers : CrabNumbers
{
    public new const string Path = "Bosses/BossCrab";

    public required BossCrabBlock Boss { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Boss.HpMult <= 0f || Boss.SizeMult <= 0f) yield return "boss: hpMult and sizeMult must be above 0";
    }
}

public sealed class BossCrabBlock
{
    /// <summary>× the crab's HP (before the level scales it).</summary>
    public required float HpMult { get; init; }
    /// <summary>How many crabs tall and wide it is: the node, its bite's reach and its hit circle.</summary>
    public required float SizeMult { get; init; }
}
