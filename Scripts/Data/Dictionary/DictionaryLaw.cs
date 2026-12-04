using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fableland.Data.DictionaryData;

/// <summary>
/// The dictionary's law (Docs/Dictionary.gdd §2, the owner's v16-fields: "every file follow the same law"):
/// every entry follows its kind's template in <c>res://Data/Dictionary/_Templates/</c>, a folder the reader
/// never reads. A template is an entry whose every value says its key's type and its empty value:
/// <list type="bullet">
/// <item><c>""</c>: text, empty <c>""</c>;</item>
/// <item><c>null</c>: a reference (text or null), empty <c>null</c>;</item>
/// <item><c>[]</c>: a list of text, empty <c>[]</c>;</item>
/// <item><c>{…}</c>: an object with exactly those keys, by the same law;</item>
/// <item><c>[{…}]</c>: a list of objects shaped like the one shown;</item>
/// <item><c>["@Ability"]</c>: a list of abilities (<c>Ability.json</c>, without its own <c>_about</c>).</item>
/// </list>
/// Every key is there, none other, in the template's order, of its type; and the file is in canonical form:
/// 2-space indent, UTF-8 as written (no <c>\u</c> escapes), <c>_about</c> first, a newline at the end, exactly
/// what <c>Tools/dictionary/dictionary.py format</c> writes. Pure C#.
/// </summary>
public static class DictionaryLaw
{
    public const string TemplateFolder = DictionaryBook.Root + "/_Templates";
    public const string AbilityTemplate = "Ability";
    private const string AbilityMarker = "@Ability";

    /// <summary>The template file of each kind (its name, without <c>.json</c>).</summary>
    public static readonly IReadOnlyDictionary<string, string> Templates = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["protagonist"] = "Protagonist",
        ["boss"] = "Boss",
        ["foe"] = "Foe",
        ["item"] = "Item",
        ["realm"] = "Realm",
    };

    /// <summary>A template as written (its <c>_about</c> kept), or null when it is missing or unreadable.</summary>
    public static JsonObject LoadTemplate(IDataFiles files, string name)
    {
        string text = files.ReadText($"{TemplateFolder}/{name}.json");
        if (text == null) return null;
        try { return JsonNode.Parse(text) as JsonObject; }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>Everything a file does against its template, each problem naming the key path.</summary>
    public static List<string> Problems(JsonObject raw, string text, JsonObject template, JsonObject ability)
    {
        var problems = new List<string>();
        CheckObject(raw, template, "", problems, ability);
        if (text != null && text != Canonical(raw)) problems.Add("not in canonical form (Tools/dictionary/dictionary.py format)");
        return problems;
    }

    /// <summary>An ability's shape: the Ability template without its own <c>_about</c>.</summary>
    public static JsonObject AbilityShape(JsonObject abilityTemplate)
    {
        var shape = (JsonObject)abilityTemplate.DeepClone();
        shape.Remove("_about");
        return shape;
    }

    private static void CheckObject(JsonObject value, JsonObject shape, string at, List<string> problems, JsonObject ability)
    {
        List<string> keys = value.Select(p => p.Key).ToList();
        List<string> law = shape.Select(p => p.Key).ToList();
        foreach (string key in law.Where(k => !keys.Contains(k))) problems.Add($"{Where(at)}missing key '{key}'");
        foreach (string key in keys.Where(k => !law.Contains(k))) problems.Add($"{Where(at)}extra key '{key}'");
        List<string> present = keys.Where(law.Contains).ToList();
        List<string> wanted = law.Where(keys.Contains).ToList();
        if (!present.SequenceEqual(wanted))
            problems.Add($"{Where(at)}keys out of order: {string.Join(", ", present)} (the law: {string.Join(", ", wanted)})");
        foreach (string key in wanted) CheckValue(value[key], shape[key], Join(at, key), problems, ability);
    }

    private static void CheckValue(JsonNode value, JsonNode shape, string at, List<string> problems, JsonObject ability)
    {
        switch (shape)
        {
            case null:
                if (value != null && !IsText(value)) problems.Add($"{at}: must be a reference (text or null)");
                return;
            case JsonObject obj:
                if (value is JsonObject v) CheckObject(v, obj, at, problems, ability);
                else problems.Add($"{at}: must be an object");
                return;
            case JsonArray list:
                if (value is not JsonArray items) { problems.Add($"{at}: must be a list"); return; }
                if (list.Count == 0)
                {
                    for (int i = 0; i < items.Count; i++)
                        if (!IsText(items[i])) problems.Add($"{at}[{i}]: must be text");
                    return;
                }
                JsonObject item = list[0] is JsonValue marker && marker.ToString() == AbilityMarker ? ability : list[0] as JsonObject;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] is JsonObject o && item != null) CheckObject(o, item, $"{at}[{i}]", problems, ability);
                    else problems.Add($"{at}[{i}]: must be an object");
                }
                return;
            default:
                if (!IsText(value)) problems.Add($"{at}: must be text");
                return;
        }
    }

    private static bool IsText(JsonNode node) => node is JsonValue v && v.GetValueKind() == JsonValueKind.String;
    private static string Join(string at, string key) => at.Length == 0 ? key : at + "." + key;
    private static string Where(string at) => at.Length == 0 ? "" : at + ": ";

    // ── The canonical form ────────────────────────────────────────────────────────────────

    /// <summary>The one text a dictionary file may have: what Python's <c>json.dumps(…, indent=2,
    /// ensure_ascii=False)</c> writes, and a newline.</summary>
    public static string Canonical(JsonNode node)
    {
        var sb = new StringBuilder();
        Write(sb, node, 0);
        return sb.Append('\n').ToString();
    }

    private static void Write(StringBuilder sb, JsonNode node, int indent)
    {
        switch (node)
        {
            case null:
                sb.Append("null");
                return;
            case JsonObject obj:
                if (obj.Count == 0) { sb.Append("{}"); return; }
                sb.Append("{\n");
                int i = 0;
                foreach (KeyValuePair<string, JsonNode> pair in obj)
                {
                    sb.Append(' ', indent + 2);
                    Quote(sb, pair.Key);
                    sb.Append(": ");
                    Write(sb, pair.Value, indent + 2);
                    sb.Append(++i < obj.Count ? ",\n" : "\n");
                }
                sb.Append(' ', indent).Append('}');
                return;
            case JsonArray array:
                if (array.Count == 0) { sb.Append("[]"); return; }
                sb.Append("[\n");
                for (int k = 0; k < array.Count; k++)
                {
                    sb.Append(' ', indent + 2);
                    Write(sb, array[k], indent + 2);
                    sb.Append(k + 1 < array.Count ? ",\n" : "\n");
                }
                sb.Append(' ', indent).Append(']');
                return;
            case JsonValue value when value.GetValueKind() == JsonValueKind.String:
                Quote(sb, value.GetValue<string>());
                return;
            default:
                sb.Append(node.ToJsonString());
                return;
        }
    }

    private static void Quote(StringBuilder sb, string text)
    {
        sb.Append('"');
        foreach (char c in text)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }
}
