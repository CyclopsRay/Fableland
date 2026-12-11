using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Bosses/Pixolotl.json</c>: BOSS Pixolotl (FOES.gdd §8.3c), <c>basedOn: "Protagonists/Pixolotl"</c>.
/// The file lists only what differs from the protagonist's kit (her notch: RANIBOBER every 10 s), the
/// <c>boss</c> block and her brain's thresholds; her magazine, bubbles, speed and every other number are the
/// hero's (the rule every realm boss follows, FOES.gdd §8.2). Read through her instance
/// (<c>BossPixolotl.N</c>, the kit's own reads, and <c>B</c> for her brain).
/// </summary>
public sealed class BossPixolotlNumbers : PixolotlNumbers
{
    public required BossBlock Boss { get; init; }
    /// <summary>Her brain's rules (FOES.gdd §8.3c, §8.4).</summary>
    public required BossPixolotlBrain Brain { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        foreach (string problem in Boss.Validate()) yield return problem;
        if (Brain.TellSec <= 0f)
            yield return "brain.tellSec must be above 0: without a tell her first volley leaves on the decision a player steps into her reach";
        if (Brain.KeepAwayM <= 0f || Brain.KeepAwayM >= Brain.ReachAcrossM)
            yield return $"brain.keepAwayM {Brain.KeepAwayM} must be above 0 and inside her reach across (brain.reachAcrossM {Brain.ReachAcrossM}): between the two she stands and fires";
        if (Brain.StopInsideReachM < 0f || Brain.StopInsideReachM >= Brain.ReachAcrossM - Brain.KeepAwayM)
            yield return $"brain.stopInsideReachM {Brain.StopInsideReachM} must be at least 0 and leave room between keepAwayM and reachAcrossM";
        if (Brain.ReachAboveM <= 0f || Brain.ReachBelowM < 0f)
            yield return "brain.reachAboveM must be above 0 and brain.reachBelowM at least 0";
        if (Brain.UltWithinM <= 0f || Brain.UltWithinM > Ult.RadiusM)
            yield return $"brain.ultWithinM {Brain.UltWithinM} must be above 0 and inside her bubble (ult.radiusM {Ult.RadiusM})";
        if (Brain.TrapInsideM < 0f || Brain.TrapInsideM >= Skill1.Arrive.HalfSideM)
            yield return $"brain.trapInsideM {Brain.TrapInsideM} must be at least 0 and inside her arrival's half-side (skill1.arrive.halfSideM {Skill1.Arrive.HalfSideM})";
        if (Brain.EscapeWithinM <= 0f || Brain.EscapeGainM <= 0f || Brain.OverchargeWithinM <= 0f || Brain.JumpUnderM <= 0f)
            yield return "brain.escapeWithinM, escapeGainM, overchargeWithinM and jumpUnderM must be above 0";
        if (Brain.StallSec <= 0f || Brain.StallMoveM <= 0f || Brain.VaultSec <= 0f)
            yield return "brain.stallSec, stallMoveM and vaultSec must be above 0: a corner would hold her for good";
    }
}

public sealed class BossPixolotlBrain
{
    /// <summary>Her tell: the player has stood in her reach this long before her first volley.</summary>
    public required float TellSec { get; init; }
    /// <summary>The player is nearer than this (centre to the edge of their circle): she backs away.</summary>
    public required float KeepAwayM { get; init; }
    /// <summary>Her reach, a box round her feet: this far across…</summary>
    public required float ReachAcrossM { get; init; }
    /// <summary>…this far above her (her fan's steep bubbles and the curtain they rise into)…</summary>
    public required float ReachAboveM { get; init; }
    /// <summary>…and this far below (her bubbles never go down). Feet to feet: she is larger than the
    /// player (FOES.gdd §8.2). Out of it she closes in; inside it, past <see cref="KeepAwayM"/>, she stands.</summary>
    public required float ReachBelowM { get; init; }
    /// <summary>Closing in across, she stops this far inside her reach, so a small step back by the
    /// player does not take them out of it.</summary>
    public required float StopInsideReachM { get; init; }
    /// <summary>Shift is ready, the player is this near and on no point of her garland: she winds back to
    /// get away from them…</summary>
    public required float EscapeWithinM { get; init; }
    /// <summary>…if some point of her garland is at least this much farther from them than she is; she lets
    /// go at the farthest.</summary>
    public required float EscapeGainM { get; init; }
    /// <summary>She counts the player inside her arrival's square (the kit's <c>skill1.arrive.halfSideM</c>)
    /// only this far inside its edge: they move while she winds back to them.</summary>
    public required float TrapInsideM { get; init; }
    /// <summary>E is ready, Shift is not, and the player is this near: Sobrecarga.</summary>
    public required float OverchargeWithinM { get; init; }
    /// <summary>Her ring is full and the player is this near: her ultimate.</summary>
    public required float UltWithinM { get; init; }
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
    public required BossPixolotlRuleCooldowns RuleCooldowns { get; init; }
}

public sealed class BossPixolotlRuleCooldowns
{
    public required float UltSec { get; init; }
    public required float RewindSec { get; init; }
    public required float OverchargeSec { get; init; }
    /// <summary>Between two volleys of one magazine; the magazine's own interval still rules.</summary>
    public required float VolleySec { get; init; }
}
