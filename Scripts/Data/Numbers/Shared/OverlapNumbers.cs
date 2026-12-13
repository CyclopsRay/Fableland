using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Shared/Overlap.json</c> (MapObjects.gdd §7a): the overlap rule's numbers, the same for every body that meets two
/// of a map's blocks at once (a fighter on either side, a foe). Read through <c>OverlapRule</c>.
/// </summary>
public sealed class OverlapNumbers : BalanceFile, IValidated
{
    public const string Path = "Shared/Overlap";

    /// <summary>The rule (<c>rule</c>).</summary>
    public required OverlapRuleNumbers Rule { get; init; }

    public IEnumerable<string> Validate() => Rule.Validate();
}

/// <summary>The overlap rule's own numbers (<c>rule</c>).</summary>
public sealed class OverlapRuleNumbers : IValidated
{
    /// <summary>How long a covered block stays left out after the two blocks have stopped meeting at the body.</summary>
    public required float GraceSec { get; init; }

    public IEnumerable<string> Validate()
    {
        if (GraceSec > 1f) yield return $"rule.graceSec {GraceSec} is over a second: a left-out block would stay out long after it was uncovered";
    }
}
