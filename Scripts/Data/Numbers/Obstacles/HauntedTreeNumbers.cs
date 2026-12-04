using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Obstacles/HauntedTree.json</c>: the haunted tree (KingdomOfHorror.gdd §5.3), the vine with a
/// tree's body — <c>basedOn</c> the vine's file, so it lists only what differs: more health, a longer
/// rest, and its <see cref="Trunk"/>. Tall from the start; cut down, it rises again over
/// <see cref="TreeTrunkNumbers.RiseSec"/>.
/// </summary>
public sealed class HauntedTreeNumbers : HauntedVineNumbers
{
    public new const string Path = "Obstacles/HauntedTree";

    /// <summary>What blocks the way. Its crown is only picture.</summary>
    public required TreeTrunkNumbers Trunk { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Trunk.WidthM <= 0f || Trunk.HeightM <= 0f) yield return "trunk: it must have a size";
        if (Trunk.RiseSec <= 0f) yield return "trunk.riseSec must be above 0";
    }
}

public sealed class TreeTrunkNumbers
{
    public required float WidthM { get; init; }
    public required float HeightM { get; init; }
    /// <summary>How long it takes to rise again after its rest (÷ the level's SPD).</summary>
    public required float RiseSec { get; init; }
}
