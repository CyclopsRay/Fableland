using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Bosses/Pomegraknight.json</c>: BOSS Pomegraknight (FOES.gdd §8.3b), <c>basedOn: "Protagonists/Pomegraknight"</c>.
/// The file lists only what differs from the protagonist's kit (her notch: Blush every 7 s), the <c>boss</c>
/// block and her brain's thresholds; her magazine, speed and every other number are the hero's (the rule
/// every realm boss follows, FOES.gdd §8.2). Read through her instance (<c>BossPomegraknight.N</c>, the
/// kit's own reads, and <c>B</c> for her brain).
/// </summary>
public sealed class BossPomegraknightNumbers : PomegraknightNumbers
{
    public required BossBlock Boss { get; init; }
    /// <summary>Her brain's rules (FOES.gdd §8.3b, §8.4).</summary>
    public required BossPomegraknightBrain Brain { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        foreach (string problem in Boss.Validate()) yield return problem;
        if (Brain.TellSec <= 0f)
            yield return "brain.tellSec must be above 0: without a tell she cuts a player the moment they step into reach";
        if (Brain.StopInsideReachM < 0f || Brain.StopInsideReachM >= Ba.RangeM)
            yield return $"brain.stopInsideReachM {Brain.StopInsideReachM} must be at least 0 and inside her reach (ba.rangeM {Ba.RangeM})";
        if (Brain.TornadoLastCallSec < 0f || Brain.TornadoLastCallSec >= Skill1.Tornado.WindowSec)
            yield return $"brain.tornadoLastCallSec {Brain.TornadoLastCallSec} must be at least 0 and inside Blush's window (skill1.tornado.windowSec {Skill1.Tornado.WindowSec})";
        if (Brain.JumpAboveM <= 0f || Brain.DropBelowM <= 0f || Brain.JumpUnderM <= 0f)
            yield return "brain.jumpAboveM, dropBelowM and jumpUnderM must be above 0";
        if (Brain.StallSec <= 0f || Brain.StallMoveM <= 0f)
            yield return "brain.stallSec and stallMoveM must be above 0: a snag would hold her for good";
    }
}

public sealed class BossPomegraknightBrain
{
    /// <summary>Her tell: the player has stood in her slash cone this long before she cuts.</summary>
    public required float TellSec { get; init; }
    /// <summary>She chases until the player is this far inside her reach (the kit's ba.rangeM).</summary>
    public required float StopInsideReachM { get; init; }
    /// <summary>Blush is ready and the player is this close: she bursts into flame.</summary>
    public required float BlushWithinM { get; init; }
    /// <summary>E is ready and the player is this close but out of her reach…</summary>
    public required float SeedsWithinM { get; init; }
    /// <summary>…or this far above her, on a ledge within <see cref="SeedsWithinM"/> across (her seeds fall
    /// around her, so a player on a terrace across the arena is out of their reach): she throws her seeds.</summary>
    public required float SeedsAboveM { get; init; }
    /// <summary>With this little of Blush's window left she spins wherever the player is.</summary>
    public required float TornadoLastCallSec { get; init; }
    /// <summary>The player is this far above her and within <see cref="JumpUnderM"/> across: she jumps.
    /// Heights here (above, below) are feet to feet: she is larger than the player (FOES.gdd §8.2).</summary>
    public required float JumpAboveM { get; init; }
    public required float JumpUnderM { get; init; }
    /// <summary>The player is this far below her and within <see cref="JumpUnderM"/> across: she drops
    /// through the platform she stands on.</summary>
    public required float DropBelowM { get; init; }
    /// <summary>She stops walking once this close across (or a decision's travel, if more): under a player
    /// on a ledge, and on a player while she spins.</summary>
    public required float AcrossWithinM { get; init; }
    /// <summary>Running at the player, her feet have moved less than <see cref="StallMoveM"/> across for this
    /// long: something stops her that is no wall — a spike on a dome, the lip of a ledge her larger body
    /// catches on (FOES.gdd §8.2) — and she jumps.</summary>
    public required float StallSec { get; init; }
    public required float StallMoveM { get; init; }
    /// <summary>How long each of her rules waits before it may win again.</summary>
    public required BossPomegraknightRuleCooldowns RuleCooldowns { get; init; }
}

public sealed class BossPomegraknightRuleCooldowns
{
    public required float GrenadeSec { get; init; }
    public required float TornadoSec { get; init; }
    public required float BlushSec { get; init; }
    public required float SeedsSec { get; init; }
    /// <summary>Between two taps of one combo; the magazine's own interval still rules.</summary>
    public required float SlashSec { get; init; }
}
