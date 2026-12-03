using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Fableland.Data;

/// <summary>A numeric file that cannot be read. The message names the file and the key path,
/// so the person who mistyped it can find it (T60 §4).</summary>
public sealed class BalanceException : Exception
{
    public string File { get; }
    public string KeyPath { get; }

    public BalanceException(string file, string keyPath, string problem, Exception inner = null)
        : base(string.IsNullOrEmpty(keyPath) ? $"{file}: {problem}" : $"{file}: {keyPath}: {problem}", inner)
    {
        File = file;
        KeyPath = keyPath ?? "";
    }
}

/// <summary>
/// The numeric files' loader (<c>Docs/Tech/T60-DATA-FILES.md</c> §3–§4): one standard-JSON file
/// per identity under <c>res://Data/Balance/</c>, read strictly into a typed class.
///
/// <list type="bullet">
/// <item>Keys that start with <c>_</c> are notes for people, stripped before anything reads them.</item>
/// <item><c>basedOn</c> names one other file: this file deep-merges over it (objects merge key by
/// key; numbers, words, switches and arrays replace; <c>id</c> and <c>kind</c> are this file's).
/// At most <see cref="MaxChain"/> files in a chain, and no cycles.</item>
/// <item>Strict: camelCase keys, an unknown key fails, a missing <c>required</c> key fails, the wrong
/// type fails (<c>10.5</c> into an int), enums are camelCase words, and a <c>null</c> fails anywhere.
/// A failure throws <see cref="BalanceException"/>; the checks catch it before a fight does.</item>
/// <item>Cached: a file is parsed once and each type read once, until <see cref="Forget"/>.</item>
/// </list>
///
/// Pure C# (the text arrives through <see cref="ReadText"/>, Foundation's <c>ResText</c>), so it
/// runs in a headless check. Kits read through their instance (<c>CharacterController.NumbersPath</c>),
/// never a static of their own: a boss subclass swaps the path and plays the same code (§4).
/// </summary>
public static class Balance
{
    /// <summary>Where the files live. A path is relative to it, without <c>.json</c>: <c>"Protagonists/Pixolotl"</c>.</summary>
    public const string Root = "res://Data/Balance/";
    /// <summary>The most files a <c>basedOn</c> chain may hold: Shared/Fighter ← a protagonist ← its boss.</summary>
    public const int MaxChain = 3;
    public const string BasedOnKey = "basedOn";

    /// <summary>Where the text comes from: the project's own files. A test may swap in another
    /// source (and call <see cref="Forget"/>); returns null for a file that does not exist.</summary>
    public static Func<string, string> ReadText { get; set; } = ResText.Read;

    /// <summary>The strict reading every numeric file gets.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private static readonly JsonDocumentOptions ParseOptions = new()
    {
        CommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
    };

    private static readonly Dictionary<string, JsonObject> Trees = new(StringComparer.Ordinal);
    private static readonly Dictionary<(string Path, string Section, Type Type), object> Typed = new();

    /// <summary>The file a path names: <c>"Foes/Crab"</c> → <c>res://Data/Balance/Foes/Crab.json</c>.</summary>
    public static string FileOf(string path) => $"{Root}{path}.json";

    /// <summary>Whether the file exists (it may still fail to read).</summary>
    public static bool Exists(string path) => !string.IsNullOrEmpty(path) && ReadText(FileOf(path)) != null;

    /// <summary>The whole file through its type: <c>basedOn</c> resolved, notes stripped, strict, cached.</summary>
    public static T Load<T>(string path) where T : class => Read<T>(path, null);

    /// <summary>One top-level section of the merged file through its type, as strictly: what code
    /// that needs only that part reads (the base fighter reads <c>body</c> and <c>magazine</c>
    /// whatever else a kit's file holds).</summary>
    public static T Section<T>(string path, string section) where T : class => Read<T>(path, section);

    /// <summary>Whether the merged file has this top-level section.</summary>
    public static bool HasSection(string path, string section) => Tree(path).ContainsKey(section);

    /// <summary>The same merged tree, untyped (a copy): for the dictionary and the checks.</summary>
    public static JsonObject Raw(string path) => Tree(path).DeepClone().AsObject();

    /// <summary>Drop the cache, so the next read re-reads the files (a debug reload; the tuning
    /// overlay later). Bodies already built keep the numbers they read.</summary>
    public static void Forget()
    {
        Trees.Clear();
        Typed.Clear();
    }

    private static T Read<T>(string path, string section) where T : class
    {
        var key = (path ?? "", section ?? "", typeof(T));
        if (Typed.TryGetValue(key, out object hit)) return (T)hit;

        JsonObject tree = Tree(path);
        JsonNode node = tree;
        if (section != null && (!tree.TryGetPropertyValue(section, out node) || node is not JsonObject))
            throw new BalanceException(FileOf(path), section, node == null ? "no such section" : "a section must be an object");

        T value;
        try
        {
            value = node.Deserialize<T>(Options);
        }
        catch (JsonException e)
        {
            throw new BalanceException(FileOf(path), Join(section, KeyPathOf(e.Path)), Clean(e.Message), e);
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException or ArgumentException or FormatException)
        {
            throw new BalanceException(FileOf(path), section ?? "", $"cannot be read as {typeof(T).Name}: {e.Message}", e);
        }
        if (value == null) throw new BalanceException(FileOf(path), section ?? "", $"reads as nothing for {typeof(T).Name}");
        Typed[key] = value;
        return value;
    }

    private static JsonObject Tree(string path) => Tree(path, new List<string>());

    private static JsonObject Tree(string path, List<string> chain)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new BalanceException(Root, "", "no file named (an empty path)");
        if (Trees.TryGetValue(path, out JsonObject done)) return done;

        string file = FileOf(path);
        if (chain.Contains(path))
            throw new BalanceException(file, BasedOnKey, $"basedOn makes a cycle: {string.Join(" → ", chain)} → {path}");
        chain.Add(path);
        if (chain.Count > MaxChain)
            throw new BalanceException(file, BasedOnKey, $"a basedOn chain may hold {MaxChain} files: {string.Join(" → ", chain)}");

        string text = ReadText(file) ?? throw new BalanceException(file, "", "no such file");
        JsonObject own;
        try
        {
            own = JsonNode.Parse(text, documentOptions: ParseOptions) as JsonObject;
        }
        catch (JsonException e)
        {
            throw new BalanceException(file, KeyPathOf(e.Path), $"not standard JSON (line {e.LineNumber + 1}): {Clean(e.Message)}", e);
        }
        if (own == null) throw new BalanceException(file, "", "a numeric file is one JSON object");
        StripNotes(own, file, "");

        JsonObject merged = own;
        if (own.TryGetPropertyValue(BasedOnKey, out JsonNode parentNode))
        {
            own.Remove(BasedOnKey);
            if (parentNode is not JsonValue parentValue || !parentValue.TryGetValue(out string parent) || string.IsNullOrWhiteSpace(parent))
                throw new BalanceException(file, BasedOnKey, "must name one file, like \"Shared/Fighter\"");
            merged = Tree(parent, chain).DeepClone().AsObject();
            merged.Remove("id");     // this file's, never inherited (T60 §3)
            merged.Remove("kind");
            Merge(merged, own);
        }
        chain.RemoveAt(chain.Count - 1);
        Trees[path] = merged;
        return merged;
    }

    /// <summary>Deep merge: an object over an object merges key by key; anything else replaces.</summary>
    private static void Merge(JsonObject into, JsonObject over)
    {
        foreach (string key in KeysOf(over, "", ""))
        {
            JsonNode value = over[key];
            if (value is JsonObject patch && into[key] is JsonObject target) Merge(target, patch);
            else into[key] = value.DeepClone();
        }
    }

    /// <summary>Removes every <c>_</c> note at any depth, and refuses nulls.</summary>
    private static void StripNotes(JsonNode node, string file, string at)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (string key in KeysOf(obj, file, at))
                {
                    if (key.StartsWith('_')) { obj.Remove(key); continue; }
                    JsonNode child = obj[key];
                    string here = Join(at, key);
                    if (child == null) throw new BalanceException(file, here, "null: write a number, a word, a switch or a section");
                    StripNotes(child, file, here);
                }
                break;
            case JsonArray array:
                for (int i = 0; i < array.Count; i++)
                {
                    string here = $"{at}[{i}]";
                    if (array[i] == null) throw new BalanceException(file, here, "null: write a number, a word, a switch or a section");
                    StripNotes(array[i], file, here);
                }
                break;
        }
    }

    private static List<string> KeysOf(JsonObject obj, string file, string at)
    {
        var keys = new List<string>();
        try
        {
            foreach (KeyValuePair<string, JsonNode> pair in obj) keys.Add(pair.Key);
        }
        catch (ArgumentException e)
        {
            throw new BalanceException(file, at, "a key appears twice: " + e.Message, e);
        }
        return keys;
    }

    /// <summary>A reader's path (<c>$.body.hp</c>) as the file's key path (<c>body.hp</c>).</summary>
    private static string KeyPathOf(string jsonPath)
    {
        if (string.IsNullOrEmpty(jsonPath) || jsonPath == "$") return "";
        return jsonPath.StartsWith("$.", StringComparison.Ordinal) ? jsonPath[2..] : jsonPath.TrimStart('$');
    }

    private static string Join(string a, string b) =>
        string.IsNullOrEmpty(a) ? b ?? "" : string.IsNullOrEmpty(b) ? a : b.StartsWith('[') ? a + b : $"{a}.{b}";

    /// <summary>A serializer's message without the location it appends (the key path says it).</summary>
    private static string Clean(string message)
    {
        if (string.IsNullOrEmpty(message)) return "";
        int at = message.IndexOf(" Path: ", StringComparison.Ordinal);
        return at >= 0 ? message[..at] : message;
    }
}
