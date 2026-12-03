namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// MapObjects.gdd §10a — a realm's object catalogue, <c>res://Assets/Objects/&lt;Realm&gt;/&lt;realm&gt;.catalogue.json</c>:
/// the areas of the realm (the shore, the harbour, …) and which kinds each holds, in display order,
/// plus optional names and variant order for families. Everything else the palette shows is read
/// from the kinds themselves: the category and family from the kind file, the size from its art,
/// what it does from its colliders (<see cref="ObjectFacts"/>). One file per realm, so filing a new
/// kind is one line and never an edit of the kind file.
/// </summary>
public sealed class ObjectCatalogueFile
{
    public string Realm { get; set; } = "";
    public string Name { get; set; } = "";
    public List<CatalogueAreaDef> Areas { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CatalogueFamilyDef> Families { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }
}

/// <summary>An area: its kinds in display order. An entry names a family by its id or any of its
/// kinds' ids; the family shows whole, with all its variants. A kind may sit in two areas.</summary>
public sealed class CatalogueAreaDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>The maps it dresses (`S1`, `L2`, …): shown, never enforced.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string> Maps { get; set; }

    public List<string> Kinds { get; set; } = new();

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }
}

/// <summary>A family's palette name and the order of its variants (members not listed follow).</summary>
public sealed class CatalogueFamilyDef
{
    public string Id { get; set; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Name { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string> Variants { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }
}

/// <summary>A variant's place in its family: the base, another size, or the same size drawn another way.</summary>
public enum VariantRole { Base, Size, Alternate }

/// <summary>A kind's size in metres: its art (parts at rest included), or a tile's footprint.</summary>
public readonly record struct ObjectSize(float WidthM, float HeightM)
{
    public string Text => $"{WidthM:0.0} × {HeightM:0.0} m";
}

public sealed class ObjectVariant
{
    public ObjectKind Kind { get; init; }

    /// <summary>What tells it from its siblings: "S B", "Lean L", "A" (empty for a family of one).</summary>
    public string Label { get; internal set; } = "";

    public VariantRole Role { get; internal set; }
    public ObjectSize? Size { get; init; }
}

/// <summary>A catalogue entry: one tile in the palette, its variants behind it.</summary>
public sealed class ObjectFamily
{
    public string Id { get; init; }
    public string Name { get; internal set; }
    public string Realm { get; init; }
    public List<ObjectVariant> Variants { get; } = new();
    public List<CatalogueArea> Areas { get; } = new();

    /// <summary>Set for a tile kind's family of one (§12): its tile's category groups it.</summary>
    public TileCategory? TileCategory { get; init; }

    public ObjectKind First => Variants.Count > 0 ? Variants[0].Kind : null;
    public string Category => First?.Category ?? ObjectCategories.Prop;
    public bool HasVariants => Variants.Count > 1;

    public ObjectVariant VariantOf(string kindId)
    {
        foreach (ObjectVariant v in Variants) if (v.Kind.Id == kindId) return v;
        return null;
    }
}

public sealed class CatalogueArea
{
    public string Realm { get; init; }
    public string Id { get; init; }
    public string Name { get; init; }
    public IReadOnlyList<string> Maps { get; init; } = Array.Empty<string>();
    public List<ObjectFamily> Families { get; } = new();

    /// <summary>Kinds no area names (a realm with no catalogue has only this one).</summary>
    public bool Unsorted { get; init; }

    /// <summary>`vk/shore` — unique across realms.</summary>
    public string Key => Realm + "/" + Id;
}

public sealed class CatalogueRealm
{
    public string Id { get; init; }
    public string Name { get; internal set; }

    /// <summary>The catalogue file (absolute), or null for a realm whose kinds nobody filed yet.</summary>
    public string SourcePath { get; internal set; }

    public List<CatalogueArea> Areas { get; } = new();
}

/// <summary>
/// The classification the palette browses (realm → area → category → family → variant), built
/// from the catalogue files and the kinds, again whenever <see cref="ObjectKindRegistry.Generation"/>
/// moves. Pure C#: the content check validates it, the editor shows it.
/// </summary>
public static class ObjectCatalogue
{
    public const string FilePattern = "*.catalogue.json";

    /// <summary>The realm whose areas (markers, greyboxes) every realm's palette shows too.</summary>
    public const string SharedRealm = "core";

    public const string UnsortedArea = "unsorted";

    private static readonly List<CatalogueRealm> _realms = new();
    private static readonly Dictionary<string, CatalogueRealm> _realmById = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, ObjectFamily> _families = new(StringComparer.Ordinal);
    private static readonly List<ObjectFamily> _familyOrder = new();
    private static readonly Dictionary<string, ObjectFamily> _familyOfKind = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, ObjectFamily> _tileFamilies = new(StringComparer.Ordinal);
    private static readonly Dictionary<ObjectKind, ObjectSize?> _sizes = new(ReferenceEqualityComparer.Instance);
    private static readonly List<string> _problems = new();
    private static readonly List<(string Path, ObjectCatalogueFile File)> _files = new();
    private static int _built = -1;

    public static readonly JsonSerializerOptions Json = ObjectKindJson.Options;

    /// <summary>Realms in palette order (by id; the shared realm last).</summary>
    public static IReadOnlyList<CatalogueRealm> Realms { get { EnsureBuilt(); return _realms; } }

    /// <summary>Every family of the kind files, realm by realm.</summary>
    public static IReadOnlyList<ObjectFamily> Families { get { EnsureBuilt(); return _familyOrder; } }

    public static bool TryGetRealm(string id, out CatalogueRealm realm)
    {
        EnsureBuilt();
        realm = null;
        return id != null && _realmById.TryGetValue(id, out realm);
    }

    /// <summary>An area by its key (`vk/shore`), or null.</summary>
    public static CatalogueArea Area(string key)
    {
        EnsureBuilt();
        foreach (CatalogueRealm r in _realms)
            foreach (CatalogueArea a in r.Areas)
                if (a.Key == key) return a;
        return null;
    }

    /// <summary>A family by its id, or null.</summary>
    public static ObjectFamily Family(string familyId)
    {
        EnsureBuilt();
        if (familyId == null) return null;
        if (_families.TryGetValue(familyId, out ObjectFamily f)) return f;
        return _tileFamilies.TryGetValue(familyId, out f) ? f : null;
    }

    /// <summary>The family a kind belongs to — a tile kind (§12) is a family of one.</summary>
    public static ObjectFamily FamilyOf(string kindId) =>
        ObjectKindRegistry.TryGet(kindId, out ObjectKind kind) ? FamilyOf(kind) : null;

    public static ObjectFamily FamilyOf(ObjectKind kind)
    {
        if (kind == null) return null;
        EnsureBuilt();
        if (_familyOfKind.TryGetValue(kind.Id, out ObjectFamily f) && f.VariantOf(kind.Id)?.Kind == kind) return f;
        if (!kind.IsAdapter) return f;     // a registered kind (a test's fixture) found by id
        if (_tileFamilies.TryGetValue(kind.Id, out f) && f.First == kind) return f;
        f = new ObjectFamily
        {
            Id = kind.Id,
            Name = kind.DisplayName,
            Realm = kind.Realm,
            TileCategory = kind.AdapterTile.Category,
        };
        f.Variants.Add(new ObjectVariant { Kind = kind, Size = SizeOf(kind), Role = VariantRole.Base });
        _tileFamilies[kind.Id] = f;
        return f;
    }

    /// <summary>The tile kinds of a tile set as families of one, in the tile registry's order
    /// (rule tiles and tiles a rigged kind replaces are left out: the kind stands in for them).</summary>
    public static List<ObjectFamily> TileFamilies(string tileSet)
    {
        var list = new List<ObjectFamily>();
        foreach (TileDef def in TileRegistry.All)
        {
            if (def.Category == TileCategory.Rule || (tileSet != null && def.TileSet != tileSet)) continue;
            if (ObjectKindRegistry.TryGet(def.Id, out ObjectKind adapter) && adapter.IsAdapter && FamilyOf(adapter) is ObjectFamily f) list.Add(f);
        }
        return list;
    }

    /// <summary>Forget what was built (the next question builds again).</summary>
    public static void Invalidate() => _built = -1;

    private static void EnsureBuilt()
    {
        ObjectKindRegistry.EnsureLoaded();
        if (_built == ObjectKindRegistry.Generation) return;
        Build();
    }

    // ------------------------------------------------------------------ building

    private static void Build()
    {
        _realms.Clear(); _realmById.Clear(); _families.Clear(); _familyOrder.Clear(); _familyOfKind.Clear();
        _tileFamilies.Clear(); _sizes.Clear(); _boxes.Clear(); _problems.Clear(); _files.Clear();
        IReadOnlyList<ObjectKind> kinds = ObjectKindRegistry.FileKinds;
        _built = ObjectKindRegistry.Generation;
        ReadFiles(ObjectKindRegistry.Root);

        var defs = new Dictionary<string, CatalogueFamilyDef>(StringComparer.Ordinal);
        foreach ((string path, ObjectCatalogueFile file) in _files)
            if (file.Families != null)
                foreach (CatalogueFamilyDef d in file.Families)
                {
                    if (d == null || string.IsNullOrWhiteSpace(d.Id)) { _problems.Add($"{Path.GetFileName(path)}: a family without an id"); continue; }
                    if (!defs.TryAdd(d.Id, d)) _problems.Add($"{Path.GetFileName(path)}: family '{d.Id}' is described twice");
                }

        // Families from the kind files: a kind's `family`, or the kind alone.
        foreach (ObjectKind kind in kinds)
        {
            // A kind under another id than its realm's (the studio's `studio.draft`) is no
            // catalogue entry; the content check refuses such a kind file anyway.
            if (!kind.Id.StartsWith(kind.Realm + ".", StringComparison.Ordinal)) continue;
            string id = kind.FamilyId;
            if (!_families.TryGetValue(id, out ObjectFamily family))
            {
                family = new ObjectFamily { Id = id, Realm = kind.Realm };
                _families[id] = family;
                _familyOrder.Add(family);
            }
            family.Variants.Add(new ObjectVariant { Kind = kind, Size = SizeOf(kind) });
            _familyOfKind[kind.Id] = family;
        }
        foreach (ObjectFamily family in _familyOrder)
            Shape(family, defs.TryGetValue(family.Id, out CatalogueFamilyDef def) ? def : null);

        // Realms and their areas, from the files.
        foreach ((string path, ObjectCatalogueFile file) in _files)
        {
            var realm = new CatalogueRealm { Id = file.Realm, Name = string.IsNullOrWhiteSpace(file.Name) ? file.Realm : file.Name, SourcePath = path };
            _realms.Add(realm);
            _realmById[realm.Id] = realm;
            foreach (CatalogueAreaDef a in file.Areas ?? new List<CatalogueAreaDef>())
            {
                if (a == null) continue;
                var area = new CatalogueArea { Realm = realm.Id, Id = a.Id ?? "", Name = string.IsNullOrWhiteSpace(a.Name) ? a.Id : a.Name, Maps = a.Maps ?? new List<string>() };
                realm.Areas.Add(area);
                foreach (string entry in a.Kinds ?? new List<string>())
                {
                    ObjectFamily family = Resolve(entry);
                    if (family == null || family.Realm != realm.Id || area.Families.Contains(family)) continue;
                    area.Families.Add(family);
                    family.Areas.Add(area);
                }
            }
        }

        // What no area names is shown under "Unsorted" (the whole realm, if it has no catalogue).
        foreach (ObjectFamily family in _familyOrder)
        {
            if (family.Areas.Count > 0) continue;
            if (!_realmById.TryGetValue(family.Realm, out CatalogueRealm realm))
            {
                realm = new CatalogueRealm { Id = family.Realm, Name = TileSets.TryGet(family.Realm, out TileSets.Info info) ? info.DisplayName : family.Realm };
                _realms.Add(realm);
                _realmById[realm.Id] = realm;
            }
            CatalogueArea unsorted = realm.Areas.Find(a => a.Unsorted);
            if (unsorted == null)
            {
                unsorted = new CatalogueArea { Realm = realm.Id, Id = UnsortedArea, Name = realm.SourcePath == null ? "All" : "Unsorted", Unsorted = true };
                realm.Areas.Add(unsorted);
            }
            unsorted.Families.Add(family);
            family.Areas.Add(unsorted);
        }
        _realms.Sort((a, b) => (a.Id == SharedRealm) != (b.Id == SharedRealm) ? (a.Id == SharedRealm ? 1 : -1) : string.CompareOrdinal(a.Id, b.Id));
    }

    private static void ReadFiles(string root)
    {
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;
        string[] files;
        try { files = Directory.GetFiles(root, FilePattern, SearchOption.AllDirectories); }
        catch (Exception e) { _problems.Add($"cannot list catalogue files: {e.Message}"); return; }
        Array.Sort(files, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string path in files)
        {
            string name = Path.GetFileName(path);
            ObjectCatalogueFile file;
            try { file = JsonSerializer.Deserialize<ObjectCatalogueFile>(File.ReadAllText(path), Json); }
            catch (Exception e) { _problems.Add($"{name}: does not parse — {e.Message}"); continue; }
            if (file == null || string.IsNullOrWhiteSpace(file.Realm)) { _problems.Add($"{name}: no realm"); continue; }
            if (!seen.Add(file.Realm)) { _problems.Add($"{name}: realm '{file.Realm}' already has a catalogue"); continue; }
            _files.Add((path, file));
        }
    }

    /// <summary>The family an area entry names: by the family's id or by any member's id.</summary>
    private static ObjectFamily Resolve(string entry)
    {
        if (string.IsNullOrWhiteSpace(entry)) return null;
        if (_families.TryGetValue(entry, out ObjectFamily f)) return f;
        return _familyOfKind.TryGetValue(entry, out f) ? f : null;
    }

    /// <summary>Orders a family's variants, names it and labels each variant.</summary>
    private static void Shape(ObjectFamily family, CatalogueFamilyDef def)
    {
        // Order: the catalogue's list, then the base (the kind named as the family), then by id.
        var ordered = new List<ObjectVariant>();
        if (def?.Variants != null)
            foreach (string id in def.Variants)
                if (family.VariantOf(id) is ObjectVariant v && !ordered.Contains(v)) ordered.Add(v);
        if (family.VariantOf(family.Id) is ObjectVariant own && !ordered.Contains(own)) ordered.Add(own);
        var rest = family.Variants.FindAll(v => !ordered.Contains(v));
        rest.Sort((a, b) => string.CompareOrdinal(a.Kind.Id, b.Kind.Id));
        ordered.AddRange(rest);
        family.Variants.Clear();
        family.Variants.AddRange(ordered);

        ObjectKind baseKind = family.VariantOf(family.Id)?.Kind;
        family.Name = !string.IsNullOrWhiteSpace(def?.Name) ? def.Name : baseKind?.DisplayName ?? NameFromId(family.Id);
        if (!family.HasVariants) { family.Variants[0].Role = VariantRole.Base; return; }

        var prefixes = new[] { family.Name, NameFromId(family.Id), baseKind?.DisplayName };
        bool hasB = false;
        foreach (ObjectVariant v in family.Variants)
        {
            v.Label = Strip(v.Kind.DisplayName ?? v.Kind.Id, prefixes);
            if (string.Equals(v.Label, "B", StringComparison.OrdinalIgnoreCase)) hasB = true;
        }
        ObjectVariant first = family.VariantOf(family.Id) ?? family.Variants[0];
        foreach (ObjectVariant v in family.Variants)
        {
            if (v.Label.Length == 0) v.Label = hasB ? "A" : "base";
            v.Role = v == first ? VariantRole.Base : DiffersInSize(v.Size, first.Size) ? VariantRole.Size : VariantRole.Alternate;
        }
    }

    private static string Strip(string displayName, string[] prefixes)
    {
        foreach (string p in prefixes)
            if (!string.IsNullOrWhiteSpace(p) && displayName.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                return displayName.Substring(p.Length).Trim(' ', '-', '·', ',', '_');
        return displayName;
    }

    /// <summary>`vk.palm_coconut` → "Palm coconut".</summary>
    public static string NameFromId(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        string name = id.Substring(id.IndexOf('.') + 1).Replace('_', ' ');
        return name.Length == 0 ? id : char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    /// <summary>Two sizes differ when width or height is off by a tenth and at least ¼ m.</summary>
    private static bool DiffersInSize(ObjectSize? a, ObjectSize? b)
    {
        if (a is not ObjectSize x || b is not ObjectSize y) return false;
        static bool Off(float p, float q) => Math.Abs(p - q) >= Math.Max(0.25f, 0.1f * Math.Max(p, q));
        return Off(x.WidthM, y.WidthM) || Off(x.HeightM, y.HeightM);
    }

    // ------------------------------------------------------------------ sizes

    /// <summary>A kind's size in metres: the box of its art and its parts' art at rest (a tile's
    /// footprint for an adapter). Null when it has no picture (greyboxes take their size from the
    /// placement, markers are points) or the picture cannot be read.</summary>
    public static ObjectSize? SizeOf(ObjectKind kind)
    {
        if (kind == null) return null;
        if (_sizes.TryGetValue(kind, out ObjectSize? cached)) return cached;
        ObjectSize? size = null;
        if (kind.IsAdapter) size = new ObjectSize(kind.AdapterTile.FootprintW, kind.AdapterTile.FootprintH);
        else if (BoxOf(kind) is float[] box)
        {
            float m = MapGrid.PixelsPerCell;
            size = new ObjectSize((box[2] - box[0]) / m, (box[3] - box[1]) / m);
        }
        _sizes[kind] = size;
        return size;
    }

    private static readonly Dictionary<ObjectKind, float[]> _boxes = new(ReferenceEqualityComparer.Instance);

    /// <summary>[minX, minY, maxX, maxY] px about the pivot of a kind's art and its parts' art at
    /// rest — the box <see cref="SizeOf"/> measures, where a rule zone lays a dealt object and what
    /// it keeps its clouds out of. Null for a kind without a picture (a greybox, a marker, an
    /// adapter) or one whose picture cannot be read. A copy: callers may change it.</summary>
    public static float[] BoxOf(ObjectKind kind)
    {
        if (kind == null || kind.IsAdapter || kind.Art == null) return null;
        if (!_boxes.TryGetValue(kind, out float[] box))
        {
            box = ArtBox(kind.Art, ObjectFrame.Identity);
            if (box != null) AddParts(kind.Parts, ObjectFrame.Identity, box, new CopyMotion(kind, null), "");
            _boxes[kind] = box;
        }
        return box == null ? null : (float[])box.Clone();
    }

    private static void AddParts(List<PartDef> parts, ObjectFrame parent, float[] box, CopyMotion kind, string prefix)
    {
        if (parts == null) return;
        foreach (PartDef part in parts)
        {
            if (part == null) continue;
            ObjectFrame frame = ObjectPlacement.PartFrame(parent, part, 0, kind, prefix + part.Name);   // the kind as drawn, at 0
            if (part.Art != null && ArtBox(part.Art, frame) is float[] own)
            {
                box[0] = Math.Min(box[0], own[0]); box[1] = Math.Min(box[1], own[1]);
                box[2] = Math.Max(box[2], own[2]); box[3] = Math.Max(box[3], own[3]);
            }
            AddParts(part.Parts, frame, box, kind, prefix + part.Name + "/");
        }
    }

    /// <summary>[minX, minY, maxX, maxY] of a picture placed in <paramref name="frame"/>, in px.</summary>
    private static float[] ArtBox(ObjectArt art, ObjectFrame frame)
    {
        string file = ObjectKindRegistry.ResolveRes(art.Sprite);
        if (file == null || !PngSize.TryRead(file, out int w, out int h)) return null;
        float fw = w / (float)art.FrameCount;
        MapPoint p = art.PivotPoint;
        var box = new[] { float.MaxValue, float.MaxValue, float.MinValue, float.MinValue };
        foreach (MapPoint corner in new[] { new MapPoint(-p.X, -p.Y), new MapPoint(fw - p.X, -p.Y), new MapPoint(-p.X, h - p.Y), new MapPoint(fw - p.X, h - p.Y) })
        {
            MapPoint q = frame.Apply(corner);
            box[0] = Math.Min(box[0], q.X); box[1] = Math.Min(box[1], q.Y);
            box[2] = Math.Max(box[2], q.X); box[3] = Math.Max(box[3], q.Y);
        }
        return box;
    }

    // ------------------------------------------------------------------ validation (§13)

    /// <summary>The catalogue is whole and right (the content check): files parse, areas are named
    /// and unique, every entry names a family of its realm, family descriptions name real families
    /// and real members, a kind's family is an id of its realm, and — in a realm that has a
    /// catalogue — every kind sits in an area.</summary>
    public static List<string> Validate()
    {
        EnsureBuilt();
        var problems = new List<string>(_problems);
        foreach ((string path, ObjectCatalogueFile file) in _files)
        {
            string name = Path.GetFileName(path);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (CatalogueAreaDef a in file.Areas ?? new List<CatalogueAreaDef>())
            {
                if (a == null) { problems.Add($"{name}: an empty area"); continue; }
                if (string.IsNullOrWhiteSpace(a.Id) || !ids.Add(a.Id)) problems.Add($"{name}: area '{a.Id}' needs an id of its own");
                if (a.Id == UnsortedArea) problems.Add($"{name}: '{UnsortedArea}' is the palette's own area for kinds no area names");
                if (string.IsNullOrWhiteSpace(a.Name)) problems.Add($"{name}: area '{a.Id}' has no name");
                if (a.Kinds == null || a.Kinds.Count == 0) problems.Add($"{name}: area '{a.Id}' lists no kinds");
                else
                    foreach (string entry in a.Kinds)
                    {
                        ObjectFamily f = Resolve(entry);
                        if (f == null) problems.Add($"{name}: area '{a.Id}' names '{entry}', which is no kind or family");
                        else if (f.Realm != file.Realm) problems.Add($"{name}: area '{a.Id}' names '{entry}' of realm '{f.Realm}'");
                    }
            }
            if (file.Families != null)
                foreach (CatalogueFamilyDef d in file.Families)
                {
                    if (d == null || string.IsNullOrWhiteSpace(d.Id)) continue;
                    if (!_families.TryGetValue(d.Id, out ObjectFamily f)) { problems.Add($"{name}: family '{d.Id}' is no family (no kind is it or names it as its family)"); continue; }
                    if (f.Realm != file.Realm) problems.Add($"{name}: family '{d.Id}' is of realm '{f.Realm}'");
                    if (d.Variants != null)
                        foreach (string v in d.Variants)
                            if (f.VariantOf(v) == null) problems.Add($"{name}: '{v}' is not a variant of '{d.Id}'");
                }
        }
        foreach (ObjectFamily f in _familyOrder)
        {
            foreach (ObjectVariant v in f.Variants)
            {
                if (v.Kind.Family == null) continue;
                if (!ObjectKindRegistry.IsKindId(v.Kind.Family) || !v.Kind.Family.StartsWith(v.Kind.Realm + ".", StringComparison.Ordinal))
                    problems.Add($"{v.Kind.Id}: family '{v.Kind.Family}' is not an id of its realm ('{v.Kind.Realm}.<name>')");
                else if (v.Kind.Realm != f.Realm)
                    problems.Add($"{v.Kind.Id}: its family '{f.Id}' holds kinds of two realms");
            }
            if (_realmById.TryGetValue(f.Realm, out CatalogueRealm realm) && realm.SourcePath != null && f.Areas.Exists(a => a.Unsorted))
                problems.Add($"{f.Id}: in no area of {Path.GetFileName(realm.SourcePath)} — list it (or one of its kinds) in an area");
        }
        return problems;
    }

    /// <summary>One line for the content check: "2 realms, 10 areas, 99 kinds in 58 families (16 with variants)".</summary>
    public static string Summary()
    {
        EnsureBuilt();
        int areas = 0, kinds = 0, withVariants = 0;
        foreach (CatalogueRealm r in _realms) areas += r.Areas.Count;
        foreach (ObjectFamily f in _familyOrder) { kinds += f.Variants.Count; if (f.HasVariants) withVariants++; }
        return $"{_realms.Count} realms, {areas} areas, {kinds} kinds in {_familyOrder.Count} families ({withVariants} with variants)";
    }
}
