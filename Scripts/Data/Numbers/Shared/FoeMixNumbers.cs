using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Shared/FoeMix.json</c> (KingdomOfHorror.gdd §7.1, FOES.gdd §10): which foes the arena's spawner
/// makes in a world's fights when the map's foe table names no soul weight. A world listed here
/// spawns its row; a world not listed keeps each map's own crab and seagull weights, with no souls
/// (every map written before souls existed). Weights, not chances; the arena reads the row by the
/// map's world, so no code names a world.
/// </summary>
public sealed class FoeMixNumbers : BalanceFile, IValidated
{
    public const string Path = "Shared/FoeMix";

    public required FoeMixRow[] Worlds { get; init; }

    /// <summary>The row of this world (a pool abbreviation, as a map names it), or null.</summary>
    public FoeMixRow For(string world)
    {
        if (string.IsNullOrEmpty(world)) return null;
        foreach (FoeMixRow row in Worlds)
            if (row.World == world) return row;
        return null;
    }

    public IEnumerable<string> Validate()
    {
        var seen = new HashSet<string>();
        for (int i = 0; i < Worlds.Length; i++)
        {
            FoeMixRow row = Worlds[i];
            if (string.IsNullOrWhiteSpace(row.World)) yield return $"worlds[{i}].world is empty";
            else if (!seen.Add(row.World)) yield return $"worlds[{i}].world '{row.World}' is listed twice";
            if (row.Crab + row.Seagull + row.Soul <= 0) yield return $"worlds[{i}]: its weights add up to nothing";
        }
    }
}

public sealed class FoeMixRow
{
    /// <summary>The world, as a map names it (<c>"KH"</c>).</summary>
    public required string World { get; init; }
    public required int Crab { get; init; }
    public required int Seagull { get; init; }
    public required int Soul { get; init; }
}
