using System;
using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// One plant of the haunted vine's family (KingdomOfHorror.gdd §5.2a): its own numeric file (the
/// vine's shape, <see cref="HauntedVineNumbers"/>, <c>basedOn</c> the vine's), its own pictures and
/// its own name. The lengths its file allows (<c>body.minLengthM</c> to <c>body.maxLengthM</c>) are
/// the lengths that ARE this plant.
/// </summary>
/// <param name="Id">The id the game knows it by: its class in <c>Fableland.Obstacles</c>, its numeric
/// file's <c>id</c>, its folder under <c>Assets/Sprites/Obstacles/</c>.</param>
/// <param name="Name">What a person reads.</param>
/// <param name="NumbersPath">Its numeric file under <c>res://Data/Balance/</c>.</param>
/// <param name="ArtStem">The stem of its pictures' names (<c>bush_stage1.png</c>, <c>bush_grow.png</c>).</param>
public sealed record VinePlant(string Id, string Name, string NumbersPath, string ArtStem)
{
    public HauntedVineNumbers Numbers => Balance.Load<HauntedVineNumbers>(NumbersPath);
}

/// <summary>
/// The haunted vine's family (KingdomOfHorror.gdd §5.2a; the owner, 2026-12-13: "生成几种高矮不同的haunted
/// vine，以及对应的动画，不要用一个翻来覆去的做。小的可以是haunted bush，等等，不同规格各的"): four plants by height,
/// smallest first. A map sets a vine's length; the length decides which plant it is
/// (<see cref="For"/>): the first whose file's <c>body.maxLengthM</c> holds it. So the ranges tile
/// (<see cref="Validate"/>): each plant begins where the one before it ends, and a length on the
/// line between two is the smaller plant. What a map may ask of "a vine" is the whole family's
/// span (<see cref="MinLengthM"/> to <see cref="MaxLengthM"/>). Pure data: the bodies are
/// <c>Fableland.Obstacles.HauntedVines</c>.
/// </summary>
public static class HauntedVineFamily
{
    public static readonly VinePlant Bush = new("HauntedBush", "Haunted Bush", "Obstacles/HauntedBush", "bush");
    public static readonly VinePlant Briar = new("HauntedBriar", "Haunted Briar", "Obstacles/HauntedBriar", "briar");
    public static readonly VinePlant Vine = new("HauntedVine", "Haunted Vine", HauntedVineNumbers.Path, "vine");
    public static readonly VinePlant GreatVine = new("HauntedGreatVine", "Great Haunted Vine", "Obstacles/HauntedGreatVine", "greatvine");

    /// <summary>Smallest first.</summary>
    public static readonly IReadOnlyList<VinePlant> Plants = new[] { Bush, Briar, Vine, GreatVine };

    public static float MinLengthM => Plants[0].Numbers.Body.MinLengthM;
    public static float MaxLengthM => Plants[^1].Numbers.Body.MaxLengthM;

    /// <summary>The thinnest and the thickest any of them may be.</summary>
    public static float MinThicknessM
    {
        get
        {
            float least = float.MaxValue;
            foreach (VinePlant plant in Plants) least = Math.Min(least, plant.Numbers.Body.MinThicknessM);
            return least;
        }
    }

    public static float MaxThicknessM
    {
        get
        {
            float most = 0f;
            foreach (VinePlant plant in Plants) most = Math.Max(most, plant.Numbers.Body.MaxThicknessM);
            return most;
        }
    }

    /// <summary>The plant a vine of this length is: the smallest whose file holds the length (a
    /// length outside the family's span is its nearest end's).</summary>
    public static VinePlant For(float lengthM)
    {
        foreach (VinePlant plant in Plants)
            if (lengthM <= plant.Numbers.Body.MaxLengthM) return plant;
        return Plants[^1];
    }

    /// <summary>The plant of this id, or null.</summary>
    public static VinePlant ById(string id)
    {
        foreach (VinePlant plant in Plants)
            if (plant.Id == id) return plant;
        return null;
    }

    /// <summary>The whole lengths (a Vine Zone deals whole metres) that are this plant: none when its
    /// range holds no whole metre of its own.</summary>
    public static (int Least, int Most) WholeLengths(VinePlant plant)
    {
        HauntedVineNumbers n = plant.Numbers;
        int index = IndexOf(plant);
        // Its lower end belongs to the plant before it; the smallest plant keeps its own.
        int least = index <= 0 ? (int)Math.Ceiling(n.Body.MinLengthM) : (int)Math.Floor(n.Body.MinLengthM) + 1;
        return (least, (int)Math.Floor(n.Body.MaxLengthM));
    }

    /// <summary>A map's settings held to what the family allows: the length to its span, the
    /// thickness to the limits of the plant that length is.</summary>
    public static ObstacleSpec Clamp(ObstacleSpec spec)
    {
        float length = Math.Clamp(spec.LengthM, MinLengthM, MaxLengthM);
        ObstacleBodyNumbers body = For(length).Numbers.Body;
        return spec with { LengthM = length, ThicknessM = Math.Clamp(spec.ThicknessM, body.MinThicknessM, body.MaxThicknessM) };
    }

    /// <summary>What is wrong with the family's ranges, if anything: they must tile.</summary>
    public static IEnumerable<string> Validate()
    {
        for (int i = 0; i < Plants.Count; i++)
        {
            ObstacleBodyNumbers body = Plants[i].Numbers.Body;
            if (body.MinLengthM >= body.MaxLengthM)
                yield return $"{Plants[i].Id}: body.minLengthM {body.MinLengthM} must be under body.maxLengthM {body.MaxLengthM}";
            if (i > 0 && Math.Abs(body.MinLengthM - Plants[i - 1].Numbers.Body.MaxLengthM) > 1e-4f)
                yield return $"{Plants[i].Id}: body.minLengthM {body.MinLengthM} must be {Plants[i - 1].Id}'s body.maxLengthM "
                             + $"{Plants[i - 1].Numbers.Body.MaxLengthM} (the family's lengths tile, smallest plant first)";
        }
    }

    private static int IndexOf(VinePlant plant)
    {
        for (int i = 0; i < Plants.Count; i++)
            if (Plants[i].Id == plant.Id) return i;
        return -1;
    }
}
