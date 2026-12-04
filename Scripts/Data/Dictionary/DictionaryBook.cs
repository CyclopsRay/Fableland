using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fableland.Data.DictionaryData;

/// <summary>One of the dictionary's five kinds: its <c>kind</c> word, its folder and its tab title.</summary>
public sealed record DictionaryKind(string Kind, string Folder, string Title);

/// <summary>
/// One entry of the dictionary (T60 §5): a JSON file under <c>res://Data/Dictionary/&lt;Folder&gt;/</c>
/// with its <c>_</c> notes stripped. The words are kept as a tree, so a field the viewer or the export
/// has never heard of still shows; the few every tool needs have names here.
/// </summary>
public sealed class DictionaryEntry
{
    public DictionaryEntry(DictionaryKind kind, string fileName, string path, JsonObject data, JsonObject raw = null, string text = null)
    {
        Kind = kind;
        FileName = fileName;
        Path = path;
        Data = data;
        Raw = raw;
        Text = text;
    }

    public DictionaryKind Kind { get; }
    /// <summary>The file's name without <c>.json</c>: readable PascalCase (T60 §2).</summary>
    public string FileName { get; }
    public string Path { get; }
    public JsonObject Data { get; }
    /// <summary>The file as written, notes and all: what the law (<see cref="DictionaryLaw"/>) reads.</summary>
    public JsonObject Raw { get; }
    /// <summary>The file's text, for the law's canonical form.</summary>
    public string Text { get; }

    public string Id => Word("id");
    public string Name => Word("name");
    public string Status => Word("status");
    public string Summary => Word("summary");
    /// <summary>Where its numbers come from: a numeric file, <c>item:&lt;id&gt;</c>, <c>realm:&lt;id&gt;</c>, or null.</summary>
    public string NumbersSource => Word("numbers");
    /// <summary>How other entries link to it: <c>&lt;kind&gt;/&lt;id&gt;</c>.</summary>
    public string Link => Kind.Kind + "/" + Id;

    /// <summary>A text field's value, or null when it is missing, null or not text.</summary>
    public string Word(string key) =>
        Data.TryGetPropertyValue(key, out JsonNode node) && node is JsonValue value && value.GetValueKind() == JsonValueKind.String
            ? value.GetValue<string>()
            : null;

    public JsonArray Array(string key) => Data.TryGetPropertyValue(key, out JsonNode node) ? node as JsonArray : null;
}

/// <summary>
/// The dictionary's reader (Docs/Dictionary.gdd, T60 §5), in the Domain Data layer: it reads every entry
/// through <see cref="IDataFiles"/>, strictly (standard JSON: no comments, no trailing commas), drops the
/// <c>_</c> notes and keeps the words. It knows nothing of the registries or the numbers; the check and
/// the viewer bring those (<see cref="DictionaryRegistry"/>, <see cref="DictionaryNumbers"/>).
/// </summary>
public sealed class DictionaryBook
{
    public const string Root = "res://Data/Dictionary";

    /// <summary>The five kinds, in the viewer's tab order.</summary>
    public static readonly IReadOnlyList<DictionaryKind> Kinds = new[]
    {
        new DictionaryKind("protagonist", "Protagonists", "Protagonists"),
        new DictionaryKind("boss", "Bosses", "Bosses"),
        new DictionaryKind("foe", "Foes", "Foes"),
        new DictionaryKind("item", "Items", "Items"),
        new DictionaryKind("realm", "Realms", "Realms"),
    };

    private readonly List<DictionaryEntry> _entries = new();
    private readonly List<string> _problems = new();

    public IReadOnlyList<DictionaryEntry> Entries => _entries;

    /// <summary>Files that could not be read as an entry: each names the file and why.</summary>
    public IReadOnlyList<string> Problems => _problems;

    public static DictionaryKind KindOf(string kind) => Kinds.FirstOrDefault(k => k.Kind == kind);

    /// <summary>Reads every entry of every kind. A broken file is a problem, never an exception.</summary>
    public static DictionaryBook Load(IDataFiles files)
    {
        var book = new DictionaryBook();
        foreach (DictionaryKind kind in Kinds)
        {
            string folder = Root + "/" + kind.Folder;
            foreach (string name in files.ListFiles(folder, ".json"))
            {
                string path = folder + "/" + name;
                string text = files.ReadText(path);
                if (text == null)
                {
                    book._problems.Add($"{path}: cannot be read");
                    continue;
                }
                JsonObject data;
                try
                {
                    data = JsonNode.Parse(text) as JsonObject;
                }
                catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException)
                {
                    book._problems.Add($"{path}: not standard JSON: {e.Message}");
                    continue;
                }
                if (data == null)
                {
                    book._problems.Add($"{path}: is not a JSON object");
                    continue;
                }
                var raw = (JsonObject)data.DeepClone();
                StripNotes(data);
                book._entries.Add(new DictionaryEntry(kind, name[..^".json".Length], path, data, raw, text));
            }
        }
        return book;
    }

    /// <summary>The entries of one kind, in <paramref name="order"/>'s order (the registries'), then any
    /// the order does not name, by name.</summary>
    public List<DictionaryEntry> OfKind(string kind, IReadOnlyList<string> order = null)
    {
        var list = _entries.Where(e => e.Kind.Kind == kind).ToList();
        int Rank(DictionaryEntry e)
        {
            if (order == null) return int.MaxValue;
            for (int i = 0; i < order.Count; i++)
                if (string.Equals(order[i], e.Id, StringComparison.Ordinal)) return i;
            return int.MaxValue;
        }
        return list.OrderBy(Rank).ThenBy(e => e.Name ?? e.FileName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public DictionaryEntry Find(string kind, string id) =>
        _entries.FirstOrDefault(e => e.Kind.Kind == kind && string.Equals(e.Id, id, StringComparison.Ordinal));

    /// <summary>The entry a <c>&lt;kind&gt;/&lt;id&gt;</c> link names, or null. An id may hold a slash
    /// or dots (<c>realm/realm.kh.black_prison</c>): only the first slash splits.</summary>
    public DictionaryEntry FindLink(string link)
    {
        if (string.IsNullOrWhiteSpace(link)) return null;
        int slash = link.IndexOf('/');
        return slash <= 0 ? null : Find(link[..slash], link[(slash + 1)..]);
    }

    /// <summary>Removes every key that starts with <c>_</c>, at every depth (T60 §3: a note for people).</summary>
    public static void StripNotes(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (string key in obj.Select(p => p.Key).Where(k => k.StartsWith('_')).ToList()) obj.Remove(key);
                foreach (KeyValuePair<string, JsonNode> pair in obj) StripNotes(pair.Value);
                break;
            case JsonArray array:
                foreach (JsonNode item in array) StripNotes(item);
                break;
        }
    }
}
