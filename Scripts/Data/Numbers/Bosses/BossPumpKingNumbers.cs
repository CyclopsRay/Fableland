using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Bosses/PumpKing.json</c>: BOSS PumpKing (FOES.gdd §8.3), <c>basedOn: "Protagonists/PumpKing"</c>.
/// The file lists only what differs from the protagonist's kit (Soul Form every 10 s; since v0.22.5 he throws
/// the hero's one head, no longer three 20° apart), its own magazine, the <c>boss</c> block (data-core) and his
/// brain's thresholds. Read
/// through his instance (<c>BossPumpKing.N</c>, the kit's own reads, and <c>B</c> for his brain).
/// </summary>
public sealed class BossPumpKingNumbers : PumpKingNumbers
{
    public required BossBlock Boss { get; init; }
    /// <summary>His brain's rules (FOES.gdd §8.3–8.4).</summary>
    public required BossPumpKingBrain Brain { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        foreach (string problem in Boss.Validate()) yield return problem;
        if (Brain.PumpOneBeyondM > Brain.PumpTwoBeyondM || Brain.PumpTwoBeyondM > Brain.PumpThreeBeyondM)
            yield return "brain.pumpOne/Two/ThreeBeyondM must rise";
        if (Brain.AimJitterDeg < 0f || Brain.AimJitterDeg > 15f)
            yield return $"brain.aimJitterDeg {Brain.AimJitterDeg} must be within [0, 15] (a few degrees)";
    }
}

public sealed class BossPumpKingBrain
{
    /// <summary>"In my face": the player this close, and about this level with him…</summary>
    public required float PressureRangeM { get; init; }
    public required float PressureLevelM { get; init; }
    /// <summary>…for this long, and he leaves in Soul Form.</summary>
    public required float PressureSec { get; init; }
    /// <summary>Pump stacks he wants before a throw, by range: one beyond this, two, three.</summary>
    public required float PumpOneBeyondM { get; init; }
    public required float PumpTwoBeyondM { get; init; }
    public required float PumpThreeBeyondM { get; init; }
    /// <summary>How far ahead of a moving player he aims.</summary>
    public required float LeadSec { get; init; }
    /// <summary>How far off his aim a throw may go, either way, drawn for each throw from the fight's stream
    /// (the owner, 2026-12-13: "每次丢的时候可以有些许的eps角度").</summary>
    public required float AimJitterDeg { get; init; }
    /// <summary>Knocked this far below his perch, he flies home in Soul Form.</summary>
    public required float HomeBelowM { get; init; }
    /// <summary>Close enough to a perch to call it reached.</summary>
    public required float PerchReachM { get; init; }
    /// <summary>In Soul Form he crosses this far above the higher end…</summary>
    public required float SoulCruiseM { get; init; }
    /// <summary>…and comes down once this close to the perch, sideways.</summary>
    public required float SoulDescendWithinM { get; init; }
    /// <summary>The Black Prison's centre goes this far ahead of a moving player (Realms.gdd §13)…</summary>
    public required float PrisonLeadM { get; init; }
    /// <summary>…unless they move slower than this across: then on them.</summary>
    public required float PrisonStillMps { get; init; }
    /// <summary>How long each of his rules waits before it may win again.</summary>
    public required BossPumpKingRuleCooldowns RuleCooldowns { get; init; }
}

public sealed class BossPumpKingRuleCooldowns
{
    public required float RecastSec { get; init; }
    public required float BlackPrisonSec { get; init; }
    public required float SoulAwaySec { get; init; }
    public required float SoulHomeSec { get; init; }
    public required float BowlSec { get; init; }
    /// <summary>Pump up waits his pump's cooldown and this much more.</summary>
    public required float PumpSlackSec { get; init; }
}
