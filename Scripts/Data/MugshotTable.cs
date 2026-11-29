using System;

namespace Fableland.Data;

/// <summary>The six moods a fighter's portrait moves through as its HP falls, best first.</summary>
public enum HpBand { Full, High, Mid, Low, Critical, Dead }

/// <summary>
/// Which face a fighter wears at which health, and what its file is called.
///
/// A fighter's set is six pictures of the same head, one per band, in the same frame:
/// <c>Assets/Sprites/Protagonists/&lt;Id&gt;/UI/Mugshot_&lt;band&gt;.png</c> — band being
/// <c>full</c>, <c>high</c>, <c>mid</c>, <c>low</c>, <c>critical</c>, <c>dead</c>. A set is whole
/// or absent: a fighter with none falls back to its one old face (<c>UI/Mugshot.png</c>, tinted)
/// and then to the generic mood faces in <c>Assets/Sprites/UI/</c>, which share the band names.
/// The sets are cut by <c>Tools/protagonist_art/build_mugshots.py</c>
/// (<c>Docs/Instructions/50-ART-AUDIO.md</c>).
///
/// Pure: no engine types. <c>Fableland.UI.Mugshots</c> turns a path into a texture.
/// </summary>
public static class MugshotTable
{
    /// <summary>Band edges, as fractions of normal HP (shield and temporary HP are not counted):
    /// full is exactly full, then above 70 %, above 50 %, above 20 %, above nothing, and down.</summary>
    public const float HighAbove = 0.7f;
    public const float MidAbove = 0.5f;
    public const float LowAbove = 0.2f;

    /// <summary>The face shown where there is no HP to read: the Switch slot, the shelter's
    /// team board, the recruitment grid.</summary>
    public const HpBand Identity = HpBand.High;

    public static readonly HpBand[] Bands =
    {
        HpBand.Full, HpBand.High, HpBand.Mid, HpBand.Low, HpBand.Critical, HpBand.Dead,
    };

    public static HpBand BandOf(float hp, float maxHp)
    {
        float frac = maxHp > 0f ? hp / maxHp : 0f;
        if (frac >= 1f) return HpBand.Full;
        if (frac > HighAbove) return HpBand.High;
        if (frac > MidAbove) return HpBand.Mid;
        if (frac > LowAbove) return HpBand.Low;
        return frac > 0f ? HpBand.Critical : HpBand.Dead;
    }

    /// <summary>The band's name in a file name.</summary>
    public static string Name(HpBand band) => band switch
    {
        HpBand.Full => "full",
        HpBand.High => "high",
        HpBand.Mid => "mid",
        HpBand.Low => "low",
        HpBand.Critical => "critical",
        HpBand.Dead => "dead",
        _ => throw new ArgumentOutOfRangeException(nameof(band)),
    };

    /// <summary>A fighter's own face for a band. The Id is its folder's name, spaces and all.</summary>
    public static string FacePath(string id, HpBand band) =>
        $"res://Assets/Sprites/Protagonists/{id}/UI/Mugshot_{Name(band)}.png";

    /// <summary>The one face a fighter had before it had a set.</summary>
    public static string SingleFacePath(string id) => $"res://Assets/Sprites/Protagonists/{id}/UI/Mugshot.png";

    /// <summary>The stand-in mood face for a fighter with no art of its own.</summary>
    public static string GenericPath(HpBand band) => $"res://Assets/Sprites/UI/mugshot_{Name(band)}.svg";
}
