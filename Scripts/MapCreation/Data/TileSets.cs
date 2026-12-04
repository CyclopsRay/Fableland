namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>
/// The realm tile sets (`Docs/Art/RealmStyleBible.md`). A tile set is one realm's art
/// language and building kit; <see cref="TileDef.TileSet"/> names the set a tile kind
/// belongs to. Ids are the world's lower-case abbreviation so map data, sidecar manifests
/// and art folders all agree on one key. Pure C# — no Godot (world colours live in
/// `Fableland.Map.WorldDef`, which this layer must not reference).
///
/// Adding a realm = one entry here, one file under `Data/TileSets/`, one line in
/// <see cref="TileRegistry"/>'s set list. Nothing else switches on a set id (T00 rule 1).
///
/// A world may have more than one set: the Palace of LOOING has Loong's Nest, under the
/// sea, and Cloud Court, its sky district; the Kingdom of Horror has the Dark Wood below and
/// its castle, the old Dungeon set, above. ORDER IS DATA there: the first set listed for a
/// world is its primary realm (<see cref="ForWorldAbbr"/>) — what a new, empty map of that
/// world opens on. Which of a world's realms a map belongs to is <see cref="MapRealm.Of"/>'s
/// answer, never a lookup by world alone. A set id keeps the world code it was born under
/// (<c>hc</c>): ids are keys in map data and art folders, and never move.
/// </summary>
public static class TileSets
{
    public const string Core = "core";
    public const string VanillaKingdom = "vk";
    public const string Starland = "sl";
    public const string BambooMaze = "bm";
    public const string HollowCastle = "hc";
    public const string TheDeserted = "td";
    public const string PalaceOfLoong = "pl";
    public const string LoongsNest = "ln";
    public const string KingdomOfHorror = "kh";
    public const string TheForgotten = "tf";

    public sealed class Info
    {
        public string Id { get; init; }
        /// <summary>Palette label: world name, then the realm's art identity.</summary>
        public string DisplayName { get; init; }
        /// <summary>The realm's short name as the combat layer calls it ("Wulin", "Dungeon") —
        /// what a map card's badge says.</summary>
        public string RealmName { get; init; }
        /// <summary>Overworld world abbreviation (`MapGDD.md` §2), or null for <see cref="Core"/>.</summary>
        public string WorldAbbr { get; init; }
        /// <summary>The paper/sky colour this realm's art is painted against — the suggested
        /// `Canvas.Color` for a new map in the set.</summary>
        public string CanvasColor { get; init; }
        /// <summary>The realm's own colour for chips, badges and card borders, used when its
        /// world is not in the overworld pool yet (a pool world brings its colour with it).</summary>
        public string AccentColor { get; init; }
        /// <summary>What a fight on this realm's maps is drawn and scored in: the arena's cue
        /// tag (<c>flow/arena.enter</c>), which picks its music, its sound and its effects — or
        /// null for the map's own world. A district with a medium of its own names it: the
        /// Kingdom of Horror's castle plays the Hollow Castle's theme while the wood keeps the
        /// Kingdom's waltz (`KingdomOfHorror.gdd` §2.5).</summary>
        public string Medium { get; init; }
        /// <summary>The realm this set is a district of, when its world's districts are one realm in
        /// combat ("Hollow Castle": the Hollow below, the Castle above): sets that share a realm may be
        /// mixed on one map — From Mire to Gate climbs from one into the next, PumpKing's Castle has the
        /// wood's terraces under its keep — while a map's music and effects still follow the set most of
        /// its tiles come from (<see cref="MapRealm.Of"/>, <see cref="Medium"/>). Null: a realm of its own,
        /// never mixed (the Palace's Loong's Nest and Cloud Court).</summary>
        public string Realm { get; init; }

        /// <summary>The key a map's realm tile sets are compared by: the shared realm, else the set.</summary>
        public string RealmKey => string.IsNullOrEmpty(Realm) ? Id : Realm;
    }

    /// <summary>Palette order. <see cref="Core"/> first: it is always shown.</summary>
    public static readonly IReadOnlyList<Info> All = new List<Info>
    {
        new() { Id = Core, DisplayName = "Shared", RealmName = "Shared", WorldAbbr = null, CanvasColor = "#87CEEB" },
        // The Beach's canvas is the top band of its evening sky since the VK-B repaint (v0.12.16).
        new() { Id = VanillaKingdom, DisplayName = "Vanilla Kingdom", RealmName = "Vanilla Kingdom", WorldAbbr = "VK", CanvasColor = "#F4A89F" },
        new() { Id = Starland, DisplayName = "Starland · Starfield", RealmName = "Starfield", WorldAbbr = "SL", CanvasColor = "#17133A" },
        new() { Id = BambooMaze, DisplayName = "Banboo Maze · Wulin", RealmName = "Wulin", WorldAbbr = "BM", CanvasColor = "#E4E9E8" },
        new() { Id = TheDeserted, DisplayName = "The Deserted · Ghost Town", RealmName = "Ghost Town", WorldAbbr = "TD", CanvasColor = "#F1E3C4" },
        // The Palace of LOOING is under the sea (v0.10.9, the design owner's direction), and
        // its court is above the clouds: Cloud Court — the earlier, aerial proposal for the
        // world — is its sky district, dealt on the Palace's high ground (provisional, TBD
        // #26; until then it sat under a world code no world owned, "CC", and no run could
        // open it). Loong's Nest is listed first: it is the world's primary realm.
        new() { Id = LoongsNest, DisplayName = "Palace of Loong · Loong's Nest", RealmName = "Loong's Nest", WorldAbbr = "PL", CanvasColor = "#0C1230" },
        new() { Id = PalaceOfLoong, DisplayName = "Palace of Loong · Cloud Court", RealmName = "Cloud Court", WorldAbbr = "PL", CanvasColor = "#2A1B4A", AccentColor = "#D9A441" },
        // The two worlds that joined the overworld pool in v0.11.0. Their accent colours are
        // kept for the day a world is taken out again; a pool world brings its own colour.
        // v0.17: HollowCastle merged into the Kingdom of Horror (`KingdomOfHorror.gdd` §2). Its
        // fights are labelled "Hollow Castle" — the Hollow below, the Castle above — whichever
        // kit they are painted in, and each set is named for its district (§2.1's naming
        // scheme): the Hollow, listed first as the world's primary realm and dealt on its low
        // ground and sea level (the Dark Wood kit), and the Castle, dealt on its high ground only
        // (the Dungeon kit; the maps say so, as Cloud Court's does) in the Hollow Castle's own
        // medium. Both kits stay until the repaint replaces them (§10).
        new() { Id = KingdomOfHorror, DisplayName = "Kingdom of Horror · the Hollow", RealmName = "Hollow Castle: the Hollow", WorldAbbr = "KH", CanvasColor = "#111B3D", AccentColor = "#FFC83D", Realm = "Hollow Castle" },
        new() { Id = HollowCastle, DisplayName = "Kingdom of Horror · the Castle", RealmName = "Hollow Castle: the Castle", WorldAbbr = "KH", CanvasColor = "#0E0D12", Medium = "HC", Realm = "Hollow Castle" },
        new() { Id = TheForgotten, DisplayName = "The Forgotten · Forgotten City", RealmName = "Forgotten City", WorldAbbr = "TF", CanvasColor = "#0C0C22", AccentColor = "#FF6FCF" },
    };

    public static bool TryGet(string id, out Info info)
    {
        foreach (var candidate in All)
        {
            if (string.Equals(candidate.Id, id, StringComparison.Ordinal))
            {
                info = candidate;
                return true;
            }
        }
        info = null;
        return false;
    }

    /// <summary>The PRIMARY tile set of the world with this abbreviation (case-insensitive) —
    /// the first one listed for it — or null. A world can have further sets
    /// (<see cref="AllForWorldAbbr"/>); to ask which one a map belongs to, use
    /// <see cref="MapRealm.Of"/>.</summary>
    public static string ForWorldAbbr(string worldAbbr)
    {
        List<Info> sets = AllForWorldAbbr(worldAbbr);
        return sets.Count > 0 ? sets[0].Id : null;
    }

    /// <summary>Every tile set of the world with this abbreviation (case-insensitive), in
    /// palette order: its primary realm first, then its districts. Empty when none.</summary>
    public static List<Info> AllForWorldAbbr(string worldAbbr)
    {
        var sets = new List<Info>();
        if (string.IsNullOrWhiteSpace(worldAbbr)) return sets;
        string wanted = worldAbbr.Trim();
        foreach (var candidate in All)
        {
            if (candidate.WorldAbbr != null &&
                string.Equals(candidate.WorldAbbr, wanted, StringComparison.OrdinalIgnoreCase))
                sets.Add(candidate);
        }
        return sets;
    }

    /// <summary>A short prefix that tells this set's palette groups from every other set's:
    /// the world abbreviation ("SL") for a world's primary realm, the realm's own name
    /// ("Cloud Court") for a district — two sets of one world must not both read "PL".</summary>
    public static string GroupPrefix(Info info)
    {
        if (info == null || string.IsNullOrEmpty(info.WorldAbbr)) return null;
        return ForWorldAbbr(info.WorldAbbr) == info.Id ? info.WorldAbbr : info.RealmName;
    }
}
