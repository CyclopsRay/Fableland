using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Bosses/Cleopastar.json</c>: BOSS Cleopastar (FOES.gdd §8.3d), <c>basedOn: "Protagonists/Cleopastar"</c>.
/// The file lists only what differs from the protagonist's kit (her notch: the Eye of Ra every 8 s), the
/// <c>boss</c> block and her brain's thresholds; her Glows, stars, sun, blackhole, speed and every other number
/// are the hero's (the rule every realm boss follows, FOES.gdd §8.2). Read through her instance
/// (<c>BossCleopastar.N</c>, the kit's own reads, and <c>B</c> for her brain).
/// </summary>
public sealed class BossCleopastarNumbers : CleopastarNumbers
{
    public required BossBlock Boss { get; init; }
    /// <summary>Her brain's rules (FOES.gdd §8.3d, §8.4).</summary>
    public required BossCleopastarBrain Brain { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        foreach (string problem in Boss.Validate()) yield return problem;
        if (Brain.TellSec <= 0f)
            yield return "brain.tellSec must be above 0: without a tell her first star leaves on the decision a player steps into her reach";
        if (Brain.KeepAwayM <= 0f || Brain.KeepAwayM >= Brain.ReachAcrossM)
            yield return $"brain.keepAwayM {Brain.KeepAwayM} must be above 0 and inside her reach across (brain.reachAcrossM {Brain.ReachAcrossM}): between the two she stands and shoots";
        if (Brain.StopInsideReachM < 0f || Brain.StopInsideReachM >= Brain.ReachAcrossM - Brain.KeepAwayM)
            yield return $"brain.stopInsideReachM {Brain.StopInsideReachM} must be at least 0 and leave room between keepAwayM and reachAcrossM";
        if (Brain.ReachAboveM <= 0f || Brain.ReachBelowM < 0f)
            yield return "brain.reachAboveM must be above 0 and brain.reachBelowM at least 0";
        if (Brain.LeadMaxSec < 0f || Brain.DecreeLeadSec < 0f || Brain.ReleaseSlackM < 0f)
            yield return "brain.leadMaxSec, decreeLeadSec and releaseSlackM must be at least 0";
        if (Brain.DecreeMinStars < 1 || Brain.DecreeMinStars > Ba.MaxStars)
            yield return $"brain.decreeMinStars {Brain.DecreeMinStars} must be 1 to her stars' cap (ba.maxStars {Ba.MaxStars})";
        if (Brain.DecreeSunLevel < 1 || Brain.DecreeSunLevel > Shots.Sun.MaxLevel)
            yield return $"brain.decreeSunLevel {Brain.DecreeSunLevel} must be 1 to her sun's top level (shots.sun.maxLevel {Shots.Sun.MaxLevel})";
        if (Brain.DecreeSunLeftSec < 0f || Brain.DecreeSunLeftSec >= Shots.Sun.LifeSec)
            yield return $"brain.decreeSunLeftSec {Brain.DecreeSunLeftSec} must be at least 0 and inside her sun's life (shots.sun.lifeSec {Shots.Sun.LifeSec})";
        if (Brain.SunStarWithinM <= 0f || Brain.DiveSec <= 0f || Brain.JumpUnderM <= 0f)
            yield return "brain.sunStarWithinM, diveSec and jumpUnderM must be above 0";
        if (Brain.StallSec <= 0f || Brain.StallMoveM <= 0f || Brain.VaultSec <= 0f)
            yield return "brain.stallSec, stallMoveM and vaultSec must be above 0: a corner would hold her for good";
    }
}

public sealed class BossCleopastarBrain
{
    /// <summary>Her tell: the player has stood in her reach this long before her first star.</summary>
    public required float TellSec { get; init; }
    /// <summary>The player is nearer than this (centre to the edge of their circle): she backs away.</summary>
    public required float KeepAwayM { get; init; }
    /// <summary>Her reach, a box round her feet: this far across…</summary>
    public required float ReachAcrossM { get; init; }
    /// <summary>…this far above her…</summary>
    public required float ReachAboveM { get; init; }
    /// <summary>…and this far below. Feet to feet: she is larger than the player (FOES.gdd §8.2). Out of it she
    /// closes in; inside it, past <see cref="KeepAwayM"/>, she stands.</summary>
    public required float ReachBelowM { get; init; }
    /// <summary>Closing in across, she stops this far inside her reach.</summary>
    public required float StopInsideReachM { get; init; }
    /// <summary>A star is aimed where the player will be after its flight, but no further ahead than this.</summary>
    public required float LeadMaxSec { get; init; }
    /// <summary>She lets go of a held star this much short of the player's distance: it flies on until her
    /// next decision.</summary>
    public required float ReleaseSlackM { get; init; }
    /// <summary>Nut's Decree with no sun: this many of her stars at rest.</summary>
    public required int DecreeMinStars { get; init; }
    /// <summary>…with a sun: it has grown to this level, or…</summary>
    public required int DecreeSunLevel { get; init; }
    /// <summary>…has this little of its life left.</summary>
    public required float DecreeSunLeftSec { get; init; }
    /// <summary>The Decree is aimed where the player will be this long after it.</summary>
    public required float DecreeLeadSec { get; init; }
    /// <summary>The Eye of Ra: a star of hers at rest this near the player becomes the sun.</summary>
    public required float SunStarWithinM { get; init; }
    /// <summary>After the Duat Gate she walks into her hole for this long.</summary>
    public required float DiveSec { get; init; }
    /// <summary>The player is out of her reach above or below and within this far across: she jumps, or
    /// drops through the platform she stands on.</summary>
    public required float JumpUnderM { get; init; }
    /// <summary>She stops walking once this close across (or a decision's travel, if more).</summary>
    public required float AcrossWithinM { get; init; }
    /// <summary>Walking, her feet have moved less than <see cref="StallMoveM"/> across for this long: a step
    /// stops her, or a wall — she jumps.</summary>
    public required float StallSec { get; init; }
    public required float StallMoveM { get; init; }
    /// <summary>Backed into a wall with the player on her: she jumps over them, keeping their way this long.</summary>
    public required float VaultSec { get; init; }
    /// <summary>How long each of her rules waits before it may win again.</summary>
    public required BossCleopastarRuleCooldowns RuleCooldowns { get; init; }
}

public sealed class BossCleopastarRuleCooldowns
{
    public required float UltSec { get; init; }
    /// <summary>Between two laser presses inside her Duat; her Glows and her attack interval still rule.</summary>
    public required float LaserSec { get; init; }
    public required float FlareSec { get; init; }
    public required float SunSec { get; init; }
    public required float DecreeSec { get; init; }
    /// <summary>Between two stars; her Glows and her attack interval still rule.</summary>
    public required float StarSec { get; init; }
}
