using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fableland.Data;

/// <summary>A numeric type's own rules beyond the suffix table: what <c>BalanceCheck</c> asks
/// after the file reads (T60 §7). Return one line per problem, naming the key.</summary>
public interface IValidated
{
    IEnumerable<string> Validate();
}

/// <summary>
/// The rules every numeric file obeys by its keys' suffixes (T60 §3, §7), over the merged tree:
/// every number is finite; <c>…Sec</c>, <c>…Mult</c>, rates (<c>…Per…</c>) and unsuffixed numbers
/// (HP points and counts) are ≥ 0; <c>…Share</c> is in [0, 1]. Metres, speeds and degrees may be
/// signed. An array's numbers obey its key. Pure C#: the check prints what this returns.
/// </summary>
public static class BalanceRules
{
    public static List<string> Problems(JsonObject tree)
    {
        var problems = new List<string>();
        Walk(tree, "", "", problems);
        return problems;
    }

    /// <summary>How many numbers, words and switches the tree holds (its leaves).</summary>
    public static int CountLeaves(JsonNode node) => node switch
    {
        JsonObject obj => Sum(obj),
        JsonArray array => SumArray(array),
        _ => 1,
    };

    /// <summary>What a key's suffix says its numbers are.</summary>
    public enum Unit { Seconds, Metres, MetresPerSecond, MetresPerSecond2, Degrees, Share, Mult, Rate, Plain }

    public static Unit UnitOf(string key)
    {
        if (string.IsNullOrEmpty(key)) return Unit.Plain;
        if (key.EndsWith("Mps2", StringComparison.Ordinal)) return Unit.MetresPerSecond2;
        if (key.EndsWith("Mps", StringComparison.Ordinal)) return Unit.MetresPerSecond;
        if (key.EndsWith("Sec", StringComparison.Ordinal)) return Unit.Seconds;
        if (key.EndsWith("Deg", StringComparison.Ordinal)) return Unit.Degrees;
        if (key.EndsWith("Share", StringComparison.Ordinal)) return Unit.Share;
        if (key.EndsWith("Mult", StringComparison.Ordinal)) return Unit.Mult;
        if (key.Length > 1 && key[^1] == 'M' && char.IsLower(key[^2])) return Unit.Metres;
        int per = key.IndexOf("Per", StringComparison.Ordinal);
        if (per >= 0 && per + 3 < key.Length && char.IsUpper(key[per + 3])) return Unit.Rate;
        return Unit.Plain;
    }

    private static void Walk(JsonNode node, string key, string at, List<string> problems)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (KeyValuePair<string, JsonNode> pair in obj)
                    Walk(pair.Value, pair.Key, string.IsNullOrEmpty(at) ? pair.Key : $"{at}.{pair.Key}", problems);
                break;
            case JsonArray array:
                for (int i = 0; i < array.Count; i++) Walk(array[i], key, $"{at}[{i}]", problems);
                break;
            case JsonValue value when value.GetValueKind() == JsonValueKind.Number:
                double n = value.GetValue<double>();
                if (!double.IsFinite(n)) { problems.Add($"{at}: {n} is not a finite number"); break; }
                switch (UnitOf(key))
                {
                    case Unit.Share when n < 0 || n > 1:
                        problems.Add($"{at}: {n} is a share and must be in [0, 1]"); break;
                    case Unit.Seconds or Unit.Mult or Unit.Rate or Unit.Plain when n < 0:
                        problems.Add($"{at}: {n} must not be negative ({UnitOf(key)})"); break;
                }
                break;
        }
    }

    private static int Sum(JsonObject obj)
    {
        int n = 0;
        foreach (KeyValuePair<string, JsonNode> pair in obj) n += CountLeaves(pair.Value);
        return n;
    }

    private static int SumArray(JsonArray array)
    {
        int n = 0;
        foreach (JsonNode item in array) n += CountLeaves(item);
        return n;
    }
}
