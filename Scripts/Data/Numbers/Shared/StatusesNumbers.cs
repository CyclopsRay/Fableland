using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Shared/Statuses.json</c>: the hazard statuses' own numbers, the same on every body that can
/// wear one (a fighter on either side, a foe). Read through <c>ToxicStatus</c>. Toxic is the first
/// status with a section; OnFire's and Frozen's numbers are still literals in
/// <c>CharacterController</c> and <c>BaseFoe</c>. What lays a status on a body, and how fast, is
/// that thing's own number (a liquid's file, a hazard's scene), never this file's.
/// </summary>
public sealed class StatusesNumbers : BalanceFile, IValidated
{
    public const string Path = "Shared/Statuses";

    /// <summary>Toxic, the acid's status.</summary>
    public required ToxicNumbers Toxic { get; init; }

    public IEnumerable<string> Validate() => Toxic.Validate();
}

/// <summary>
/// Toxic (<c>toxic</c>): a stack like OnFire's and Frozen's (<c>DecayingDebuff</c>: every 0.2 s a
/// tenth of it, rounded up, leaves and is dealt to its body as damage after defence), with a cap of
/// its own and a weaker blow while it lasts.
/// </summary>
public sealed class ToxicNumbers : IValidated
{
    /// <summary>The most stacks a body holds, whatever is added.</summary>
    public required int MaxStack { get; init; }
    /// <summary>The share of its damage a body loses while it has any stack. It is taken off the
    /// body's damage-dealt bonuses, which add up: 0.2 cancels OnFire's +0.2 and stacks with a
    /// boss's own share.</summary>
    public required float DealtPenaltyShare { get; init; }

    public IEnumerable<string> Validate()
    {
        if (MaxStack < 1) yield return $"toxic.maxStack {MaxStack} must be at least 1";
    }
}
