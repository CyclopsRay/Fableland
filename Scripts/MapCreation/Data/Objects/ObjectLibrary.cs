namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

/// <summary>Where the palette is looking: a list of the owner's, everything, one area, or tiles.</summary>
public enum LibraryPlaceKind { Favourites, Recent, All, Area, Tiles }

/// <summary>An entry of the palette's left list. <see cref="Key"/> is an area's key (`vk/shore`)
/// or the place's own word (`favourites`, `recent`, `all`, `tiles`).</summary>
public sealed record LibraryPlace(LibraryPlaceKind Kind, string Key, string Title);

/// <summary>What the palette asks <see cref="ObjectLibrary.Browse"/> for.</summary>
public sealed class LibraryRequest
{
    public string Realm { get; init; }
    public LibraryPlace Place { get; init; }
    public string Query { get; init; } = "";
    public IReadOnlyList<ObjectFact> Filters { get; init; } = Array.Empty<ObjectFact>();
    public IReadOnlyList<string> Favourites { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Recent { get; init; } = Array.Empty<string>();

    /// <summary>The tiles place: the tile set shown (null: the realm's).</summary>
    public string TileSet { get; init; }
}

/// <summary>A tile of the palette: a family and those of its variants that pass the search and filters.</summary>
public sealed class LibraryEntry
{
    public ObjectFamily Family { get; init; }
    public List<ObjectVariant> Variants { get; init; } = new();
}

/// <summary>A heading and its tiles: an area (level 0) or a category within one (level 1).</summary>
public sealed class LibrarySection
{
    public string Title { get; init; }
    public int Level { get; init; }
    public List<LibraryEntry> Entries { get; } = new();
}

/// <summary>
/// MapObjects.gdd §10a — what the object palette shows: browse a realm by area and category, a
/// search across names, ids, tags and families, the quick filters by what a kind does, the owner's
/// favourites and recent kinds, and the tile kinds apart. Pure C#, so the editor check can ask it
/// directly what a hand would see.
/// </summary>
public static class ObjectLibrary
{
    public const string FavouritesKey = "favourites";
    public const string RecentKey = "recent";
    public const string AllKey = "all";
    public const string TilesKey = "tiles";

    /// <summary>The left list for a realm: the owner's lists, everything, the realm's areas, the
    /// shared areas (markers, greyboxes), and the tile kinds last.</summary>
    public static List<LibraryPlace> PlacesFor(string realm)
    {
        var places = new List<LibraryPlace>
        {
            new(LibraryPlaceKind.Favourites, FavouritesKey, "★ Favourites"),
            new(LibraryPlaceKind.Recent, RecentKey, "⟲ Recent"),
            new(LibraryPlaceKind.All, AllKey, "All"),
        };
        foreach (CatalogueArea area in AreasFor(realm))
            places.Add(new LibraryPlace(LibraryPlaceKind.Area, area.Key, area.Realm == realm ? area.Name : area.Name + " (shared)"));
        places.Add(new LibraryPlace(LibraryPlaceKind.Tiles, TilesKey, "▦ Tile kinds"));
        return places;
    }

    /// <summary>The realm's areas, then the shared realm's.</summary>
    public static List<CatalogueArea> AreasFor(string realm)
    {
        var areas = new List<CatalogueArea>();
        if (realm != null && realm != ObjectCatalogue.SharedRealm && ObjectCatalogue.TryGetRealm(realm, out CatalogueRealm own))
            areas.AddRange(own.Areas);
        if (ObjectCatalogue.TryGetRealm(ObjectCatalogue.SharedRealm, out CatalogueRealm shared)) areas.AddRange(shared.Areas);
        return areas;
    }

    public static List<LibrarySection> Browse(LibraryRequest r)
    {
        var sections = new List<LibrarySection>();
        if (r?.Place == null) return sections;
        string[] tokens = Tokens(r.Query);
        LibraryEntry Entry(ObjectFamily family, ObjectVariant only = null)
        {
            if (family == null) return null;
            var entry = new LibraryEntry { Family = family };
            foreach (ObjectVariant v in family.Variants)
                if ((only == null || v == only) && ObjectFacts.Passes(ObjectFacts.Of(v.Kind), r.Filters) && Matches(v, family, tokens))
                    entry.Variants.Add(v);
            return entry.Variants.Count > 0 ? entry : null;
        }

        switch (r.Place.Kind)
        {
            case LibraryPlaceKind.Favourites:
            {
                var list = new LibrarySection { Title = "Favourites", Level = 0 };
                foreach (string id in r.Favourites)
                    if (Entry(ObjectCatalogue.Family(id) ?? ObjectCatalogue.FamilyOf(id)) is LibraryEntry e && !list.Entries.Exists(x => x.Family == e.Family)) list.Entries.Add(e);
                sections.Add(list);
                break;
            }
            case LibraryPlaceKind.Recent:
            {
                var list = new LibrarySection { Title = "Recent", Level = 0 };
                foreach (string id in r.Recent)
                    if (ObjectCatalogue.FamilyOf(id) is ObjectFamily f && Entry(f, f.VariantOf(id)) is LibraryEntry e) list.Entries.Add(e);
                sections.Add(list);
                break;
            }
            case LibraryPlaceKind.Tiles:
            {
                var byCategory = new SortedDictionary<TileCategory, LibrarySection>();
                foreach (ObjectFamily f in ObjectCatalogue.TileFamilies(r.TileSet ?? r.Realm))
                {
                    if (Entry(f) is not LibraryEntry e) continue;
                    TileCategory c = f.TileCategory ?? TileCategory.Misc;
                    if (!byCategory.TryGetValue(c, out LibrarySection s)) byCategory[c] = s = new LibrarySection { Title = c.ToString(), Level = 1 };
                    s.Entries.Add(e);
                }
                sections.AddRange(byCategory.Values);
                break;
            }
            default:
            {
                // A search (and "All") looks through every area of the realm and the shared ones,
                // each family once; an area alone shows its own families by category.
                bool everywhere = r.Place.Kind == LibraryPlaceKind.All || tokens.Length > 0;
                var areas = everywhere ? AreasFor(r.Realm) : new List<CatalogueArea>();
                if (!everywhere && ObjectCatalogue.Area(r.Place.Key) is CatalogueArea one) areas.Add(one);
                var seen = new HashSet<ObjectFamily>();
                foreach (CatalogueArea area in areas)
                {
                    var categories = ByCategory(area.Families, f => tokens.Length > 0 && seen.Contains(f) ? null : Entry(f));
                    if (categories.Count == 0) continue;
                    if (everywhere) sections.Add(new LibrarySection { Title = area.Name, Level = 0 });
                    foreach (LibrarySection s in categories) foreach (LibraryEntry e in s.Entries) seen.Add(e.Family);
                    sections.AddRange(categories);
                }
                break;
            }
        }
        return sections;
    }

    /// <summary>Families grouped by their category, in <see cref="ObjectCategories.All"/>'s order,
    /// each group in the area's own order.</summary>
    private static List<LibrarySection> ByCategory(List<ObjectFamily> families, Func<ObjectFamily, LibraryEntry> entry)
    {
        var groups = new Dictionary<string, LibrarySection>(StringComparer.Ordinal);
        foreach (ObjectFamily f in families)
        {
            if (entry(f) is not LibraryEntry e) continue;
            string c = ObjectCategories.IsKnown(f.Category) ? f.Category : ObjectCategories.Prop;
            if (!groups.TryGetValue(c, out LibrarySection s)) groups[c] = s = new LibrarySection { Title = CategoryTitle(c), Level = 1 };
            s.Entries.Add(e);
        }
        var list = new List<LibrarySection>();
        foreach (string c in ObjectCategories.All) if (groups.TryGetValue(c, out LibrarySection s)) list.Add(s);
        return list;
    }

    public static string CategoryTitle(string category) => category switch
    {
        ObjectCategories.Structure => "Structures",
        ObjectCategories.Platform => "Platforms",
        ObjectCategories.Prop => "Props",
        ObjectCategories.Plant => "Plants",
        ObjectCategories.Water => "Water",
        ObjectCategories.Hazard => "Hazards",
        ObjectCategories.Marker => "Markers",
        ObjectCategories.Decoration => "Decoration",
        ObjectCategories.Interactive => "Interactive",
        ObjectCategories.Greybox => "Greybox",
        _ => category ?? "",
    };

    /// <summary>A query's words, lower case; every word must be found (in any field).</summary>
    public static string[] Tokens(string query) =>
        string.IsNullOrWhiteSpace(query) ? Array.Empty<string>() : query.Trim().ToLowerInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>A variant matches when each word of the query is found in its id, name, variant
    /// label, family id or name, category, area names, kind tags, collider tags, behaviours or
    /// marker: as the start of one of their words ("lean r" finds `…_lean_r`, not "shore"), or —
    /// three letters or more — anywhere ("oof" finds "rooftop").</summary>
    public static bool Matches(ObjectVariant v, ObjectFamily family, string[] tokens)
    {
        if (tokens == null || tokens.Length == 0) return true;
        (string text, string[] words) = SearchText(v, family);
        foreach (string t in tokens)
        {
            if (t.Length >= 3 && text.Contains(t, StringComparison.Ordinal)) continue;
            if (!Array.Exists(words, w => w.StartsWith(t, StringComparison.Ordinal))) return false;
        }
        return true;
    }

    private static readonly Dictionary<ObjectVariant, (string, string[])> _text = new(ReferenceEqualityComparer.Instance);
    private static int _textGeneration = -1;

    private static (string Text, string[] Words) SearchText(ObjectVariant v, ObjectFamily family)
    {
        if (_textGeneration != ObjectKindRegistry.Generation) { _text.Clear(); _textGeneration = ObjectKindRegistry.Generation; }
        if (_text.TryGetValue(v, out (string, string[]) cached)) return cached;
        ObjectKind k = v.Kind;
        var parts = new List<string> { k.Id, k.DisplayName, v.Label, family?.Id, family?.Name, k.Category, k.Marker };
        if (family != null) foreach (CatalogueArea a in family.Areas) parts.Add(a.Name);
        if (k.Tags != null) parts.AddRange(k.Tags);
        parts.AddRange(ObjectFacts.ColliderTagsOf(k));
        if (k.Behaviours != null) foreach (BehaviourDef b in k.Behaviours) parts.Add(b?.Type);
        if (k.IsAdapter) parts.Add(k.AdapterTile.Category.ToString());
        string text = string.Join(" ", parts.FindAll(p => !string.IsNullOrEmpty(p))).ToLowerInvariant();
        var words = new List<string>();
        var word = new System.Text.StringBuilder();
        foreach (char ch in text + " ")
        {
            if (char.IsLetterOrDigit(ch)) { word.Append(ch); continue; }
            if (word.Length > 0) { words.Add(word.ToString()); word.Clear(); }
        }
        return _text[v] = (text, words.ToArray());
    }
}

/// <summary>
/// The owner's palette memory — favourites, recent kinds, the variant last chosen per family, the
/// dock's height and where the palette was looking — in <c>user://object_library.json</c>. It is
/// the owner's, never shipped; a missing or broken file is an empty memory.
/// </summary>
public sealed class ObjectLibraryPrefs
{
    public const int RecentMax = 24;

    /// <summary>Family ids (a tile kind's id for a tile kind), newest first.</summary>
    public List<string> Favourites { get; set; } = new();

    /// <summary>Kind ids, newest first.</summary>
    public List<string> Recent { get; set; } = new();

    /// <summary>Family id → the kind of it last chosen (the tile shows that variant).</summary>
    public Dictionary<string, string> Variants { get; set; } = new();

    public float DockHeight { get; set; }
    public string Realm { get; set; }
    public string Place { get; set; }

    public static ObjectLibraryPrefs Load(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                return Sane(JsonSerializer.Deserialize<ObjectLibraryPrefs>(File.ReadAllText(path), ObjectKindJson.Options));
        }
        catch (Exception) { }
        return new ObjectLibraryPrefs();
    }

    private static ObjectLibraryPrefs Sane(ObjectLibraryPrefs p)
    {
        p ??= new ObjectLibraryPrefs();
        p.Favourites ??= new List<string>();
        p.Recent ??= new List<string>();
        p.Variants ??= new Dictionary<string, string>();
        return p;
    }

    /// <summary>Writes atomically; false (and nothing lost) when the folder cannot be written.</summary>
    public bool Save(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, ObjectKindJson.Options));
            File.Move(path + ".tmp", path, overwrite: true);
            return true;
        }
        catch (Exception) { return false; }
    }

    /// <summary>A kind was picked to place: it heads the recent list and its family shows it.</summary>
    public void NoteUsed(ObjectKind kind)
    {
        if (kind == null) return;
        Recent.Remove(kind.Id);
        Recent.Insert(0, kind.Id);
        if (Recent.Count > RecentMax) Recent.RemoveRange(RecentMax, Recent.Count - RecentMax);
        Variants[kind.FamilyId] = kind.Id;
    }

    public bool IsFavourite(string familyId) => familyId != null && Favourites.Contains(familyId);

    /// <summary>Adds or removes a favourite; returns whether it is one now.</summary>
    public bool ToggleFavourite(string familyId)
    {
        if (string.IsNullOrEmpty(familyId)) return false;
        if (Favourites.Remove(familyId)) return false;
        Favourites.Insert(0, familyId);
        return true;
    }

    /// <summary>The variant a family's tile shows: the one last chosen, if it is still shown, else the first.</summary>
    public ObjectVariant ShownVariant(LibraryEntry entry)
    {
        if (entry == null || entry.Variants.Count == 0) return null;
        if (Variants.TryGetValue(entry.Family.Id, out string id))
            foreach (ObjectVariant v in entry.Variants) if (v.Kind.Id == id) return v;
        return entry.Variants[0];
    }
}
