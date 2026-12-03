using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Fableland.Data.DictionaryData;

/// <summary>Where an entry's numbers came from.</summary>
public enum NumbersSourceKind { None, NumericFile, Item, Realm, Unknown }

/// <summary>An entry's numbers, resolved: the tree, or why there is none.</summary>
public sealed class NumbersResult
{
    public string Source { get; init; }
    public NumbersSourceKind Kind { get; init; }
    /// <summary>The numbers as a tree (metres, seconds, …), or null.</summary>
    public JsonObject Tree { get; init; }
    /// <summary>A numeric file that does not exist yet: a warning while v0.16 moves the numbers (T60 §7).</summary>
    public bool Missing { get; init; }
    /// <summary>Why there is no tree, when that is an error (an unknown registry row, a broken file).</summary>
    public string Problem { get; init; }
}

/// <summary>
/// The dictionary's numbers (T60 §4–§5): it resolves an entry's <c>numbers</c> source to a tree and fills a
/// prose placeholder (<c>{skill1.cooldownSec}</c>) with its value and unit. Three sources:
/// <list type="bullet">
/// <item>a numeric file (<c>"Protagonists/Pixolotl"</c>), through <see cref="BalanceRaw"/>;</item>
/// <item><c>item:&lt;id&gt;</c> and <c>realm:&lt;id&gt;</c>, a registry row read as a tree
/// (<see cref="DictionaryRegistry"/>).</item>
/// </list>
/// The unit is the key's suffix (T60 §3): the dictionary shows metres and seconds, as designers think.
/// </summary>
public static class DictionaryNumbers
{
    public const string BalanceRoot = "res://Data/Balance";

    /// <summary>Where the files come from (the game's <c>res://</c> unless a test swaps it).</summary>
    public static IDataFiles Files { get; set; } = ResDataFiles.Instance;

    /// <summary>
    /// THE SEAM to data-core's loader (T60 §4: <c>JsonObject Balance.Raw(string path)</c>, the merged
    /// tree, notes stripped). Until that loader is merged into this branch this reads the files itself
    /// with the same rules (<see cref="ReadMerged"/>). Contract: null when the file does not exist; an
    /// exception when it exists and is broken.
    /// </summary>
    public static Func<string, JsonObject> BalanceRaw { get; set; } = ReadMerged;

    private static readonly Regex PlaceholderPattern = new(@"\{([A-Za-z][A-Za-z0-9_]*(?:\.[A-Za-z0-9_]+)*)\}", RegexOptions.Compiled);

    public static NumbersResult Resolve(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) return new NumbersResult { Source = source, Kind = NumbersSourceKind.None };
        if (source.StartsWith("item:", StringComparison.Ordinal))
        {
            string id = source["item:".Length..];
            JsonObject tree = DictionaryRegistry.ItemTree(id);
            return new NumbersResult
            {
                Source = source, Kind = NumbersSourceKind.Item, Tree = tree,
                Problem = tree == null ? $"no ItemCatalog row '{id}'" : null,
            };
        }
        if (source.StartsWith("realm:", StringComparison.Ordinal))
        {
            string id = source["realm:".Length..];
            JsonObject tree = DictionaryRegistry.RealmTree(id);
            return new NumbersResult
            {
                Source = source, Kind = NumbersSourceKind.Realm, Tree = tree,
                Problem = tree == null ? $"no world, zone-6 variant or sub-realm '{id}'" : null,
            };
        }
        if (source.Contains(':') || source.StartsWith('/') || source.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return new NumbersResult { Source = source, Kind = NumbersSourceKind.Unknown, Problem = $"'{source}' is not a numbers source (a numeric file's path, item:<id> or realm:<id>)" };
        try
        {
            JsonObject tree = BalanceRaw(source);
            return new NumbersResult { Source = source, Kind = NumbersSourceKind.NumericFile, Tree = tree, Missing = tree == null };
        }
        catch (Exception e)
        {
            return new NumbersResult { Source = source, Kind = NumbersSourceKind.NumericFile, Problem = $"{BalanceRoot}/{source}.json: {e.Message}" };
        }
    }

    /// <summary>A value by its dotted path (<c>skill1.spin.radiusM</c>); an array step is an index.</summary>
    public static bool TryGet(JsonNode root, string path, out JsonNode value)
    {
        value = root;
        if (root == null || string.IsNullOrWhiteSpace(path)) return false;
        foreach (string step in path.Split('.'))
        {
            switch (value)
            {
                case JsonObject obj when obj.TryGetPropertyValue(step, out JsonNode next):
                    value = next;
                    break;
                case JsonArray array when int.TryParse(step, NumberStyles.None, CultureInfo.InvariantCulture, out int i) && i < array.Count:
                    value = array[i];
                    break;
                default:
                    value = null;
                    return false;
            }
        }
        return true;
    }

    /// <summary>A reference to one number elsewhere: <c>&lt;source&gt;#&lt;path&gt;</c>, e.g. a foe ability's
    /// unlock level, <c>Shared/FoeLevels#unlock.skill1</c>.</summary>
    public static (NumbersResult Source, bool Found, JsonNode Value, string Key) ResolveReference(string reference)
    {
        int hash = reference?.IndexOf('#') ?? -1;
        if (hash <= 0) return (new NumbersResult { Source = reference, Kind = NumbersSourceKind.Unknown, Problem = $"'{reference}' is not <source>#<path>" }, false, null, null);
        NumbersResult source = Resolve(reference[..hash]);
        string path = reference[(hash + 1)..];
        bool found = TryGet(source.Tree, path, out JsonNode value);
        return (source, found, value, path.Split('.').Last());
    }

    /// <summary>The placeholders in a piece of prose, in order.</summary>
    public static List<string> Placeholders(string text) =>
        string.IsNullOrEmpty(text) ? new List<string>() : PlaceholderPattern.Matches(text).Select(m => m.Groups[1].Value).ToList();

    /// <summary>Prose with each placeholder replaced by its value and unit. One that resolves to nothing is
    /// left as written and named in <paramref name="unresolved"/>.</summary>
    public static string Fill(string text, JsonObject tree, List<string> unresolved = null)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return PlaceholderPattern.Replace(text, m =>
        {
            string path = m.Groups[1].Value;
            if (TryGet(tree, path, out JsonNode value) && value != null) return Format(path.Split('.').Last(), value);
            unresolved?.Add(path);
            return m.Value;
        });
    }

    /// <summary>A value as a person reads it, its unit taken from its key (T60 §3).</summary>
    public static string Format(string key, JsonNode value)
    {
        if (value == null) return "none";
        switch (value.GetValueKind())
        {
            case JsonValueKind.Number:
                return WithUnit(key, double.Parse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture));
            case JsonValueKind.True:
                return "yes";
            case JsonValueKind.False:
                return "no";
            case JsonValueKind.String:
                return value.GetValue<string>();
            case JsonValueKind.Array:
                return "[" + string.Join(", ", value.AsArray().Select(item => Format(key, item))) + "]";
            case JsonValueKind.Object:
                return "{" + value.AsObject().Count + " keys}";
            default:
                return value.ToJsonString();
        }
    }

    /// <summary>A number with the unit its key's suffix names: <c>Sec</c> s, <c>M</c> m, <c>Mps</c> m/s,
    /// <c>Mps2</c> m/s², <c>Deg</c> °, <c>Share</c> %, <c>Mult</c> ×, and the dictionary's <c>Days</c> (an
    /// item's day cooldown). No suffix: HP points or a count.</summary>
    public static string WithUnit(string key, double v)
    {
        key ??= "";
        if (key.EndsWith("SharePerStack", StringComparison.Ordinal)) return $"{N(v * 100)} % per stack";
        if (key.EndsWith("Share", StringComparison.Ordinal)) return $"{N(v * 100)} %";
        if (key.EndsWith("Mps2", StringComparison.Ordinal)) return $"{N(v)} m/s²";
        if (key.EndsWith("Mps", StringComparison.Ordinal)) return $"{N(v)} m/s";
        if (key.EndsWith("Mult", StringComparison.Ordinal)) return $"×{N(v)}";
        if (key.EndsWith("Sec", StringComparison.Ordinal)) return $"{N(v)} s";
        if (key.EndsWith("Days", StringComparison.Ordinal)) return v == 1 ? "1 day" : $"{N(v)} days";
        if (key.EndsWith("Deg", StringComparison.Ordinal)) return $"{N(v)}°";
        if (key.EndsWith("Hz", StringComparison.Ordinal)) return $"{N(v)} Hz";
        if (key.Length >= 2 && key[^1] == 'M' && (char.IsLower(key[^2]) || char.IsDigit(key[^2]))) return $"{N(v)} m";
        return N(v);
    }

    private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    // ── The stand-in reader (until data-core's Balance.Raw is merged) ─────────────────────────

    /// <summary>Reads <c>res://Data/Balance/&lt;path&gt;.json</c> as T60 §3 says the loader will: standard
    /// JSON, <c>_</c> notes stripped, <c>basedOn</c> deep-merged (objects key by key; everything else
    /// replaces; <c>id</c> and <c>kind</c> are the file's own; at most three deep, no cycles). Null when the
    /// file does not exist.</summary>
    public static JsonObject ReadMerged(string path) => ReadMerged(path, new List<string>());

    private static JsonObject ReadMerged(string path, List<string> chain)
    {
        if (chain.Contains(path)) throw new InvalidOperationException("basedOn cycle: " + string.Join(" → ", chain.Append(path)));
        if (chain.Count > 3) throw new InvalidOperationException("basedOn chain deeper than three: " + string.Join(" → ", chain.Append(path)));
        string text = Files.ReadText($"{BalanceRoot}/{path}.json");
        if (text == null)
        {
            if (chain.Count > 0) throw new InvalidOperationException($"basedOn names '{path}', which does not exist");
            return null;
        }
        if (JsonNode.Parse(text) is not JsonObject file) throw new InvalidOperationException("not a JSON object");
        DictionaryBook.StripNotes(file);
        if (!file.TryGetPropertyValue("basedOn", out JsonNode basedOn) || basedOn == null) return file;
        chain.Add(path);
        JsonObject merged = ReadMerged(basedOn.GetValue<string>(), chain);
        Merge(merged, file);
        merged.Remove("basedOn");
        merged["id"] = file["id"]?.DeepClone();
        merged["kind"] = file["kind"]?.DeepClone();
        return merged;
    }

    private static void Merge(JsonObject into, JsonObject over)
    {
        foreach (KeyValuePair<string, JsonNode> pair in over.ToList())
        {
            if (pair.Value is JsonObject child && into[pair.Key] is JsonObject existing) Merge(existing, child);
            else into[pair.Key] = pair.Value?.DeepClone();
        }
    }
}
