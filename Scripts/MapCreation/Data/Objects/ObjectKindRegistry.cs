namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>A kind's colliders sampled once (§4): the root's and each part's, in their own frames.</summary>
public sealed class ObjectGeometry
{
    public IReadOnlyList<SampledCollider> Colliders { get; init; } = Array.Empty<SampledCollider>();
    public IReadOnlyList<PartGeometry> Parts { get; init; } = Array.Empty<PartGeometry>();

    /// <summary>"collider 2: the polygon crosses itself", … — what failed to sample.</summary>
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    /// <summary>Colliders anywhere in the kind, parts included.</summary>
    public int ColliderCount
    {
        get
        {
            int n = Colliders.Count;
            foreach (PartGeometry p in Parts) n += p.ColliderCount;
            return n;
        }
    }
}

public sealed class PartGeometry
{
    public PartDef Def { get; init; }
    public IReadOnlyList<SampledCollider> Colliders { get; init; } = Array.Empty<SampledCollider>();
    public IReadOnlyList<PartGeometry> Parts { get; init; } = Array.Empty<PartGeometry>();

    public int ColliderCount
    {
        get
        {
            int n = Colliders.Count;
            foreach (PartGeometry p in Parts) n += p.ColliderCount;
            return n;
        }
    }
}

/// <summary>The serializer settings of kind files: camelCase, comments and trailing commas allowed,
/// defaults left out when written (the collider studio and objectkit.py write the same layout).</summary>
public static class ObjectKindJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static ObjectKind Parse(string json) => JsonSerializer.Deserialize<ObjectKind>(json, Options);

    public static string Write(ObjectKind kind) => JsonSerializer.Serialize(kind, Options) + "\n";

    /// <summary>Atomic write, as maps are saved (T30 §6).</summary>
    public static void Save(ObjectKind kind, string absPath)
    {
        string dir = Path.GetDirectoryName(absPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = absPath + ".tmp";
        File.WriteAllText(tmp, Write(kind));
        File.Move(tmp, absPath, overwrite: true);
    }
}

/// <summary>The tags a collider may carry (§4). A closed list so a typo fails the content check
/// (§13); a new tag is added here on purpose, with what it is for.</summary>
public static class ColliderTags
{
    public static readonly HashSet<string> Known = new(StringComparer.Ordinal)
    {
        // standable surfaces (the landing probe drops a body on each)
        "rooftop", "balcony", "deck", "ledge", "terrace", "counter", "dish", "step",
        // other surfaces
        "awning", "canopy", "eave", "ring", "rim", "dome", "jib", "crowsNest", "pergola", "arch", "chimney",
        "wall", "floor", "roof", "parapet", "bridge", "hedge", "trunk",
        // volumes
        "crown", "water", "lift", "slow", "hay", "sail", "jet", "net", "sheet",
        // hiding (§6)
        "column", "screen", "skyCover",
        // rules
        "crabSafe", "item", "dovecote", "greybox",
        // the art kit's own words (vk-art-kit sidecars, 2026-11-30)
        "backrest", "seat", "cap", "round", "tower", "rock", "sacks", "sandcastle", "cloud", "fire", "carry",
        // …and the later kits' (harbour, lower town, orchard, city, garden; v0.14.4)
        "gallery", "rail", "post", "pillar", "plinth", "stair", "bed", "tub", "pot", "vines", "rope", "laundry",
        "hull", "cabinRoof", "bell", "bollard", "barrels", "crates", "topiary", "current",
        // …and the Kingdom of Horror's two hazards (kh-art, v0.17.22)
        "spikes", "thorn",
        // …and the hub of its mechanism dragon's tail (v0.17.27): the trigger that carries the mechanism
        "hub",
    };

    /// <summary>Tags on which a 2 m body must land and stand (§13 physics probes).</summary>
    public static readonly string[] Standable = { "rooftop", "balcony", "deck", "ledge", "terrace" };
}

/// <summary>
/// MapObjects.gdd §3, §12 — every object kind this build knows: the kind files under
/// <c>res://Assets/Objects</c> (found by scanning: adding a kind is adding a file), and an adapter
/// for every <see cref="TileDef"/> so old art can be placed freely at once. A rigged kind that
/// <c>replaces</c> a tile id takes its adapter's place. Each kind's colliders are sampled once,
/// here. Pure C# — the runtime passes the folder (`ObjectKindCatalog`).
/// </summary>
public static class ObjectKindRegistry
{
    private static readonly Dictionary<string, ObjectKind> _kinds = new(StringComparer.Ordinal);
    private static readonly List<ObjectKind> _order = new();
    private static readonly Dictionary<string, ObjectKind> _replaced = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, ObjectKind> _adapters = new(StringComparer.Ordinal);
    private static readonly Dictionary<ObjectKind, ObjectGeometry> _geometry = new(ReferenceEqualityComparer.Instance);
    private static readonly List<string> _loadProblems = new();
    private static string _root;

    public static bool IsLoaded { get; private set; }

    /// <summary>Counts every change to the set of kinds (a load, a registered kind), so what is
    /// derived from them (<see cref="ObjectCatalogue"/>) knows when to derive again.</summary>
    public static int Generation { get; private set; }

    /// <summary>The folder the kind files were read from (absolute), or null.</summary>
    public static string Root { get { EnsureLoaded(); return _root; } }

    /// <summary>Where the kind files are (absolute), asked the first time a kind is looked up. The
    /// runtime sets it at assembly load (`ObjectKindCatalog`, to `res://Assets/Objects`); a pure
    /// test leaves it null and registers its own kinds.</summary>
    public static Func<string> RootProvider { get; set; }

    /// <summary>The folder `res://` stands for (absolute), so the data layer can read a sprite's
    /// size from its file (<see cref="ObjectCatalogue.SizeOf"/>). Set by the runtime with
    /// <see cref="RootProvider"/>; null in a pure test (sizes are then unknown).</summary>
    public static Func<string> ProjectRootProvider { get; set; }

    /// <summary>The absolute file a `res://` path names, or null when there is no project folder.</summary>
    public static string ResolveRes(string resPath)
    {
        if (string.IsNullOrEmpty(resPath) || !resPath.StartsWith("res://", StringComparison.Ordinal) || ProjectRootProvider == null) return null;
        try { return Path.Combine(ProjectRootProvider(), resPath.Substring("res://".Length)); }
        catch (Exception) { return null; }
    }

    /// <summary>Loads the kind files once, from <see cref="RootProvider"/>, if nothing is loaded yet.</summary>
    public static void EnsureLoaded()
    {
        if (IsLoaded || RootProvider == null) return;
        string root;
        try { root = RootProvider(); }
        catch (Exception e) { _loadProblems.Add("no kind folder: " + e.Message); IsLoaded = true; return; }
        Load(root);
    }

    /// <summary>The kind files, in a stable order (realm, then id).</summary>
    public static IReadOnlyList<ObjectKind> FileKinds { get { EnsureLoaded(); return _order; } }

    /// <summary>Problems met while reading the files (unreadable, duplicate ids, …).</summary>
    public static IReadOnlyList<string> LoadProblems => _loadProblems;

    /// <summary>Reads every <c>*.object.json</c> under <paramref name="absRoot"/> (recursively).
    /// Replaces what was loaded before. Never throws: a bad file is a load problem.</summary>
    public static void Load(string absRoot)
    {
        _kinds.Clear();
        _order.Clear();
        _replaced.Clear();
        _adapters.Clear();
        _geometry.Clear();
        _loadProblems.Clear();
        _root = absRoot;
        IsLoaded = true;
        Generation++;
        if (string.IsNullOrEmpty(absRoot) || !Directory.Exists(absRoot)) return;

        string[] files;
        try { files = Directory.GetFiles(absRoot, "*.object.json", SearchOption.AllDirectories); }
        catch (Exception e) { _loadProblems.Add($"cannot list '{absRoot}': {e.Message}"); return; }
        Array.Sort(files, StringComparer.Ordinal);

        foreach (string file in files)
        {
            string name = Path.GetRelativePath(absRoot, file);
            ObjectKind kind;
            try { kind = ObjectKindJson.Parse(File.ReadAllText(file)); }
            catch (Exception e) { _loadProblems.Add($"{name}: does not parse — {e.Message}"); continue; }
            if (kind == null || string.IsNullOrWhiteSpace(kind.Id)) { _loadProblems.Add($"{name}: no id"); continue; }
            kind.SourcePath = file;
            kind.Colliders ??= new List<ColliderDef>();
            if (_kinds.ContainsKey(kind.Id)) { _loadProblems.Add($"{name}: id '{kind.Id}' is already used by {_kinds[kind.Id].SourcePath}"); continue; }
            _kinds[kind.Id] = kind;
            _order.Add(kind);
            if (kind.Replaces != null)
                foreach (string tileId in kind.Replaces)
                {
                    if (string.IsNullOrEmpty(tileId)) continue;
                    if (_replaced.TryGetValue(tileId, out ObjectKind other))
                        _loadProblems.Add($"{name}: '{tileId}' is already replaced by '{other.Id}'");
                    else _replaced[tileId] = kind;
                }
        }
        _order.Sort((a, b) => a.Realm != b.Realm ? string.CompareOrdinal(a.Realm, b.Realm) : string.CompareOrdinal(a.Id, b.Id));
    }

    /// <summary>For a test: forget everything (the next lookup sees no kinds).</summary>
    public static void Reset()
    {
        Load(null);
        IsLoaded = false;
    }

    /// <summary>Adds one kind (a self-test fixture, the studio's unsaved draft). Replaces a kind of the same id.</summary>
    public static void Register(ObjectKind kind)
    {
        if (kind == null || string.IsNullOrEmpty(kind.Id)) return;
        kind.Colliders ??= new List<ColliderDef>();
        if (_kinds.TryGetValue(kind.Id, out ObjectKind old)) { _order.Remove(old); _geometry.Remove(old); }
        _kinds[kind.Id] = kind;
        _order.Add(kind);
        if (kind.Replaces != null) foreach (string tileId in kind.Replaces) if (!string.IsNullOrEmpty(tileId)) _replaced[tileId] = kind;
        IsLoaded = true;
        Generation++;
    }

    /// <summary>A kind by id: a kind file; else the rigged kind that replaces that tile id; else the
    /// tile-kind adapter (§12). Rule tiles have no adapter: they are generation markers.</summary>
    public static bool TryGet(string id, out ObjectKind kind)
    {
        kind = null;
        if (string.IsNullOrEmpty(id)) return false;
        EnsureLoaded();
        if (_kinds.TryGetValue(id, out kind)) return true;
        if (_replaced.TryGetValue(id, out kind)) return true;
        if (_adapters.TryGetValue(id, out kind)) return true;
        if (!TileRegistry.TryGet(id, out TileDef def) || def.Category == TileCategory.Rule) return false;
        kind = TileKindAdapter.Create(def);
        _adapters[id] = kind;
        return true;
    }

    /// <summary>Forgets the adapters, so a repainted tile effect area is read again by every copy
    /// of the tile placed as an object (the editor's ⚙ calls it after saving; until v0.16.11 nothing
    /// did, and those copies kept the old shape). The generation moves, so what is derived from the
    /// kinds — facts, the catalogue, search text — is derived again.</summary>
    public static void InvalidateAdapters()
    {
        foreach (ObjectKind adapter in _adapters.Values) _geometry.Remove(adapter);
        _adapters.Clear();
        Generation++;
    }

    /// <summary>The kind's colliders, sampled once by the one rule (cached).</summary>
    public static ObjectGeometry GeometryOf(ObjectKind kind)
    {
        if (kind == null) return null;
        if (_geometry.TryGetValue(kind, out ObjectGeometry cached)) return cached;
        var errors = new List<string>();
        var geometry = new ObjectGeometry
        {
            Colliders = SampleAll(kind.Colliders, "", errors),
            Parts = SampleParts(kind.Parts, "", errors),
            Errors = errors,
        };
        _geometry[kind] = geometry;
        return geometry;
    }

    private static IReadOnlyList<SampledCollider> SampleAll(List<ColliderDef> defs, string where, List<string> errors)
    {
        var result = new List<SampledCollider>();
        if (defs == null) return result;
        for (int i = 0; i < defs.Count; i++)
        {
            SampledCollider s = ColliderSampling.Sample(defs[i], null, out string error);
            if (s != null) result.Add(s);
            else errors.Add($"{where}collider {i}{(defs[i]?.Name is string n ? $" '{n}'" : "")}: {error}");
        }
        return result;
    }

    private static IReadOnlyList<PartGeometry> SampleParts(List<PartDef> parts, string prefix, List<string> errors)
    {
        var result = new List<PartGeometry>();
        if (parts == null) return result;
        foreach (PartDef part in parts)
        {
            if (part == null) continue;
            string where = $"part '{prefix}{part.Name}' ";
            result.Add(new PartGeometry
            {
                Def = part,
                Colliders = SampleAll(part.Colliders, where, errors),
                Parts = SampleParts(part.Parts, prefix + part.Name + "/", errors),
            });
        }
        return result;
    }

    /// <summary>Tuning a soft collider gives its volume: the borrowed tile kind's (<see cref="ColliderDef.Tuning"/>),
    /// with the inline values (<see cref="ColliderDef.Soft"/>) on top. Null keeps the scene's defaults.</summary>
    public static SoftVolumeTuning TuningOf(ColliderDef collider)
    {
        if (collider == null) return null;
        SoftVolumeTuning borrowed = null;
        if (!string.IsNullOrEmpty(collider.Tuning) && TileRegistry.TryGet(collider.Tuning, out TileDef def))
            borrowed = def.SoftVolumeTuning ?? new SoftVolumeTuning();
        SoftTuningData own = collider.Soft;
        if (own == null) return borrowed;
        return new SoftVolumeTuning
        {
            StagnationIndex = own.StagnationIndex ?? borrowed?.StagnationIndex,
            GravityScale = own.GravityScale ?? borrowed?.GravityScale,
            GravityIndex = own.GravityIndex ?? borrowed?.GravityIndex,
            SinkSpeed = own.SinkSpeed ?? borrowed?.SinkSpeed,
            Drag = own.Drag ?? borrowed?.Drag,
            FlowX = own.FlowX ?? borrowed?.FlowX ?? 0f,
            FlowY = own.FlowY ?? borrowed?.FlowY ?? 0f,
            Medium = own.Medium ?? borrowed?.Medium ?? true,
        };
    }

    // ------------------------------------------------------------------ validation (§13)

    /// <summary>Every kind file well-formed (§13): ids, categories, art, every collider sampled,
    /// tags and motion types known, sockets and parts named, budgets (§14). <paramref name="projectRoot"/>
    /// (absolute, the folder `res://` maps to) lets it see whether sprites and scenes exist.</summary>
    public static List<string> Validate(string projectRoot)
    {
        var problems = new List<string>(_loadProblems);
        foreach (ObjectKind kind in _order) problems.AddRange(ValidateKind(kind, projectRoot));
        return problems;
    }

    public static List<string> ValidateKind(ObjectKind kind, string projectRoot)
    {
        var problems = new List<string>();
        string id = kind?.Id ?? "?";
        void Fail(string what) => problems.Add($"{id}: {what}");
        if (kind == null) { problems.Add("null kind"); return problems; }

        if (!IsKindId(kind.Id)) Fail("an id is `<realm>.<name>` in lower case (`vk.lifeguard_tower`)");
        if (string.IsNullOrWhiteSpace(kind.DisplayName)) Fail("no displayName");
        if (string.IsNullOrWhiteSpace(kind.Realm)) Fail("no realm");
        else if (!kind.Id.StartsWith(kind.Realm + ".", StringComparison.Ordinal)) Fail($"its id does not start with its realm '{kind.Realm}.'");
        if (!ObjectCategories.IsKnown(kind.Category)) Fail($"unknown category '{kind.Category}'");

        if (kind.Art != null) ValidateArt(kind.Art, "art", projectRoot, Fail);
        ObjectGeometry geometry = GeometryOf(kind);
        foreach (string error in geometry.Errors) Fail(error);
        ValidateColliders(kind.Colliders, "", projectRoot, Fail);
        ValidateSockets(kind.Sockets, "", Fail);
        ValidateParts(kind.Parts, "", projectRoot, Fail);
        foreach (string problem in ObjectMotion.Problems(kind.Motion)) Fail("motion: " + problem);
        if (ObjectMotion.IsStruck(kind.Motion)) Fail("motion: a whole object cannot be struck — give the swing to a part");

        if (kind.Behaviours != null)
            foreach (BehaviourDef b in kind.Behaviours)
                if (b == null || string.IsNullOrWhiteSpace(b.Type)) Fail("a behaviour without a type");
                else if (!MapBehaviourTypes.IsKnown(b.Type)) Fail($"unknown behaviour '{b.Type}'");

        if (kind.Marker != null)
        {
            if (!ObjectMarkers.IsKnown(kind.Marker)) Fail($"unknown marker '{kind.Marker}'");
            bool hasPoint = kind.Sockets?.Exists(s => s?.Name == ObjectMarkers.PointSocket) == true;
            if (!hasPoint) Fail($"a marker kind needs a '{ObjectMarkers.PointSocket}' socket");
        }
        if (kind.Greybox && kind.Colliders.Count != 1) Fail("a greybox kind has exactly one collider (its role, tags and tuning)");
        if (kind.Replaces != null)
            foreach (string tileId in kind.Replaces)
                if (!TileRegistry.TryGet(tileId, out _)) Fail($"replaces unknown tile '{tileId}'");
        if (kind.Art == null && geometry.ColliderCount == 0 && kind.Marker == null && (kind.Parts == null || kind.Parts.Count == 0))
            Fail("has neither art, colliders, parts nor a marker: it would be invisible and inert");
        return problems;
    }

    private static void ValidateArt(ObjectArt art, string where, string projectRoot, Action<string> fail)
    {
        if (string.IsNullOrWhiteSpace(art.Sprite) || !art.Sprite.StartsWith("res://", StringComparison.Ordinal))
        {
            fail($"{where}: sprite must be a res:// path");
            return;
        }
        if (art.Pivot is not { Length: 2 }) fail($"{where}: pivot is [x, y] in sprite pixels");
        if (art.Frames < 0 || art.Fps < 0f) fail($"{where}: frames and fps cannot be negative");
        if (projectRoot == null) return;
        string path = Path.Combine(projectRoot, art.Sprite.Substring("res://".Length));
        if (!File.Exists(path)) { fail($"{where}: sprite '{art.Sprite}' does not exist"); return; }
        if (!PngSize.TryRead(path, out int w, out int h)) return;     // not a PNG: the runtime check loads it
        if (w > 2048 || h > 2048) fail($"{where}: the sprite is {w}×{h}; at most 2048 px a side (§14) — split it into parts");
        int frames = art.FrameCount;
        if (w % frames != 0) fail($"{where}: {frames} frames do not divide the sprite's width {w}");
        if (art.Pivot is { Length: 2 } && (art.Pivot[0] < 0f || art.Pivot[0] > w / frames || art.Pivot[1] < 0f || art.Pivot[1] > h))
            fail($"{where}: the pivot ({art.Pivot[0]}, {art.Pivot[1]}) is outside the {w / frames}×{h} frame");
    }

    private static void ValidateColliders(List<ColliderDef> colliders, string where, string projectRoot, Action<string> fail)
    {
        if (colliders == null) return;
        for (int i = 0; i < colliders.Count; i++)
        {
            ColliderDef c = colliders[i];
            if (c == null) { fail($"{where}collider {i} is empty"); continue; }
            if (c.Tags != null)
                foreach (string tag in c.Tags)
                    if (!ColliderTags.Known.Contains(tag)) fail($"{where}collider {i}: unknown tag '{tag}' (ColliderTags.Known)");
            if (c.Role == ColliderRoles.Soft)
            {
                if (!string.IsNullOrEmpty(c.Tuning) && (!TileRegistry.TryGet(c.Tuning, out TileDef def) || def.Category != TileCategory.SoftVolume))
                    fail($"{where}collider {i}: tuning '{c.Tuning}' is not a SoftVolume tile kind");
                foreach (string problem in SoftTuningProblems(TuningOf(c))) fail($"{where}collider {i}: {problem}");
            }
            else if (!string.IsNullOrEmpty(c.Tuning) || c.Soft != null) fail($"{where}collider {i}: tuning is only for a soft collider");
            if (c.Role == ColliderRoles.Hazard)
            {
                if (string.IsNullOrWhiteSpace(c.Scene)) fail($"{where}collider {i}: a hazard names its scene");
                else if (projectRoot != null && c.Scene.StartsWith("res://", StringComparison.Ordinal) &&
                         !File.Exists(Path.Combine(projectRoot, c.Scene.Substring("res://".Length))))
                    fail($"{where}collider {i}: scene '{c.Scene}' does not exist");
            }
        }
    }

    /// <summary>The rules `TileRegistry.Validate` holds a SoftVolume tile's tuning to (MapCreation.gdd §2.2a).</summary>
    public static List<string> SoftTuningProblems(SoftVolumeTuning t)
    {
        var problems = new List<string>();
        if (t == null) return problems;
        if (t.StagnationIndex is float s && (s < 0f || s > 1f)) problems.Add("stagnationIndex must be within 0..1");
        if (t.GravityScale is float g && (g < 0f || g > 1f)) problems.Add("gravityScale must be within 0..1");
        if (t.GravityIndex is float gi && (gi < 0f || gi > 1f)) problems.Add("gravityIndex must be within 0..1");
        if (t.Drag is float d && (d <= 0f || d > 16f)) problems.Add("drag must be above 0 and at most 16");
        if (t.SinkSpeed is float sink)
        {
            if (sink <= 0f || sink > 32f) problems.Add("sinkSpeed must be above 0 and at most 32 m/s");
            if (!t.Medium) problems.Add("sinkSpeed is only for a medium");
            float stagnation = t.StagnationIndex ?? 0.5f, drag = t.Drag ?? 1f, gravity = t.GravityScale ?? 1f;
            if ((1f - stagnation) * drag < gravity) problems.Add("(1 − stagnationIndex) × drag must be at least gravityScale, or nothing caps the sink");
        }
        if (!t.Medium && t.FlowX == 0f && t.FlowY == 0f) problems.Add("a volume that is not a medium must carry, or it does nothing");
        return problems;
    }

    private static void ValidateSockets(List<SocketDef> sockets, string where, Action<string> fail)
    {
        if (sockets == null) return;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (SocketDef s in sockets)
        {
            if (s == null || string.IsNullOrWhiteSpace(s.Name)) { fail($"{where}a socket without a name"); continue; }
            if (s.Name.Contains('/')) fail($"{where}socket '{s.Name}': a name cannot hold '/'");
            if (!names.Add(s.Name)) fail($"{where}socket '{s.Name}' is named twice");
            if (s.At is not { Length: 2 }) fail($"{where}socket '{s.Name}': at is [x, y]");
        }
    }

    private static void ValidateParts(List<PartDef> parts, string prefix, string projectRoot, Action<string> fail)
    {
        if (parts == null) return;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (PartDef p in parts)
        {
            if (p == null || string.IsNullOrWhiteSpace(p.Name)) { fail($"{prefix}a part without a name"); continue; }
            string where = $"part '{prefix}{p.Name}' ";
            if (p.Name.Contains('/')) fail($"{where}: a name cannot hold '/'");
            if (!names.Add(p.Name)) fail($"{where}is named twice");
            if (p.At is not { Length: 2 }) fail($"{where}: at is [x, y]");
            if (p.Art != null) ValidateArt(p.Art, where + "art", projectRoot, fail);
            foreach (string problem in ObjectMotion.Problems(p.Motion)) fail($"{where}: {problem}");
            // A struck part is posed by its strike in play and as if struck at 0 elsewhere, so it
            // carries nothing the checks or the run read off it: art only (MapObjects.gdd §7).
            if (ObjectMotion.IsStruck(p.Motion) && (p.Colliders is { Count: > 0 } || p.Sockets is { Count: > 0 } || p.Parts is { Count: > 0 }))
                fail($"{where}: a struck part carries art only (no colliders, sockets or parts)");
            ValidateColliders(p.Colliders, where, projectRoot, fail);
            ValidateSockets(p.Sockets, where, fail);
            ValidateParts(p.Parts, prefix + p.Name + "/", projectRoot, fail);
        }
        foreach (PartDef p in parts)
            if (p?.Motion?.Follows is string lead)
                foreach (string problem in FollowerProblems(p.Motion, parts.Find(q => q?.Name == lead)?.Motion))
                    fail($"part '{prefix}{p.Name}' : {problem}");
    }

    /// <summary>What is wrong with a part that follows another (§7): its leader must be a part beside
    /// it that moves on the clock (not still, struck or itself a follower), of its type, and what the
    /// follower takes from it must be a well-formed motion. Kinds and maps (a copy's leader) alike.</summary>
    public static List<string> FollowerProblems(MotionDef follower, MotionDef leader)
    {
        var problems = new List<string>();
        if (follower?.Follows == null) return problems;
        if (leader == null)
            problems.Add($"follows '{follower.Follows}', which is not a moving part beside it");
        else if (leader.Follows != null || ObjectMotion.IsStruck(leader))
            problems.Add($"follows '{follower.Follows}', which {(leader.Follows != null ? "follows another itself" : "is struck")}: a leader moves on the clock");
        else if (leader.Type != follower.Type)
            problems.Add($"follows '{follower.Follows}', a {leader.Type}, as a {follower.Type}: a follower's type is its leader's");
        else
            foreach (string problem in ObjectMotion.Problems(leader.FollowedOn(follower.Axis)))
                problems.Add($"following '{follower.Follows}': {problem}");
        return problems;
    }

    public static bool IsKindId(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        int dot = id.IndexOf('.');
        if (dot <= 0 || dot == id.Length - 1 || id.IndexOf('.', dot + 1) >= 0) return false;
        foreach (char c in id)
            if (!(c is >= 'a' and <= 'z' || c is >= '0' and <= '9' || c == '_' || c == '.')) return false;
        return true;
    }
}

/// <summary>The size of a PNG from its header — enough for the data layer's budget checks.</summary>
public static class PngSize
{
    public static bool TryRead(string path, out int width, out int height)
    {
        width = height = 0;
        try
        {
            using FileStream f = File.OpenRead(path);
            var b = new byte[24];
            if (f.Read(b, 0, 24) < 24 || b[0] != 0x89 || b[1] != (byte)'P' || b[2] != (byte)'N' || b[3] != (byte)'G') return false;
            width = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            height = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            return width > 0 && height > 0;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}

/// <summary>The behaviour types a kind may name (§8). The classes live in the runtime registry;
/// this list is what the data checks know, so an unknown name fails before anything is built.</summary>
public static class MapBehaviourTypes
{
    public static readonly string[] All = { "temporary", "springboard", "shake", "bell", "breakable", "hauntedVine", "hauntedTree", "lavaDragon", "lavaTrap", "trapPlate", "spout", "bambooRustle" };

    public static bool IsKnown(string type) => Array.IndexOf(All, type) >= 0;
}
