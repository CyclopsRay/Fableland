using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;

namespace Fableland.UI;

/// <summary>
/// The protagonists' skill labels (the owner, 2026-12-04): one picture per skill 1 and skill 2,
/// drawn ONLY in black, greys and transparency — "in the future we want to generate their skill
/// label differently to all realms … to simplify the generation process and make those label still
/// easy to recognize". A realm's version will map those inks to its own colours (or be painted from
/// them); the shapes stay, so a label is known in every world.
///
/// Files: <c>Assets/Sprites/Protagonists/&lt;Id&gt;/UI/Labels/skill1.svg</c> and <c>skill2.svg</c>,
/// written by <c>Tools/skill_labels/make_labels.py</c>. The dictionary names them in each ability's
/// <c>labels</c> (Docs/Dictionary.gdd §3); the HUD shows the fighter's own on its skill slots.
/// </summary>
public static class SkillLabels
{
    /// <summary>The slots that have labels, in HUD order (Shift, E).</summary>
    public static readonly string[] Slots = { "skill1", "skill2" };

    /// <summary>The res path of a protagonist's label for a slot (it may not exist).</summary>
    public static string PathFor(string protagonistId, string slot) =>
        string.IsNullOrWhiteSpace(protagonistId) || string.IsNullOrWhiteSpace(slot)
            ? null
            : $"res://Assets/Sprites/Protagonists/{protagonistId}/UI/Labels/{slot}.svg";

    /// <summary>The label's path when the file is there, else null.</summary>
    public static string Existing(string protagonistId, string slot)
    {
        string path = PathFor(protagonistId, slot);
        return path != null && ResourceLoader.Exists(path) ? path : null;
    }

    /// <summary>The label as a texture with mipmaps (drawn far smaller than its 128 px), or null.</summary>
    public static Texture2D Load(string protagonistId, string slot) => Mugshots.Load(Existing(protagonistId, slot));

    private static readonly Regex Colour = new("#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{3})\\b|rgba?\\([^)]*\\)", RegexOptions.Compiled);
    private static readonly Regex NamedFill = new("(?:fill|stroke|stop-color|color)\\s*[=:]\\s*\"?([a-zA-Z]+)", RegexOptions.Compiled);

    /// <summary>What breaks the owner's rule in a label's SVG text: every colour must be black or a
    /// grey (red = green = blue), the ground transparent, and there must be no text (Godot does not
    /// draw it — the old E icon was a blank disc for that reason). Empty when it obeys.</summary>
    public static List<string> RuleProblems(string svgText)
    {
        var problems = new List<string>();
        if (string.IsNullOrEmpty(svgText)) { problems.Add("empty"); return problems; }
        if (svgText.Contains("<text", StringComparison.Ordinal)) problems.Add("has text (no letters: Godot draws none)");
        if (svgText.Contains("<image", StringComparison.Ordinal)) problems.Add("embeds a picture (draw it in shapes)");
        foreach (Match m in Colour.Matches(svgText))
        {
            string c = m.Value;
            if (c.StartsWith("rgb", StringComparison.Ordinal)) { problems.Add($"colour {c} (write greys as #RRGGBB)"); continue; }
            string hex = c.Length == 4 ? $"{c[1]}{c[1]}{c[2]}{c[2]}{c[3]}{c[3]}" : c.Substring(1);
            if (!(hex.Substring(0, 2).Equals(hex.Substring(2, 2), StringComparison.OrdinalIgnoreCase) &&
                  hex.Substring(2, 2).Equals(hex.Substring(4, 2), StringComparison.OrdinalIgnoreCase)))
                problems.Add($"colour {c} is not black or a grey");
        }
        foreach (Match m in NamedFill.Matches(svgText))
        {
            string name = m.Groups[1].Value.ToLowerInvariant();
            if (name is "none" or "black" or "white" or "gray" or "grey" or "transparent" or "currentcolor") continue;
            problems.Add($"named colour '{name}'");
        }
        return problems;
    }

    /// <summary>The rule checked on the label file itself (the checks).</summary>
    public static List<string> RuleProblemsOf(string protagonistId, string slot)
    {
        string path = Existing(protagonistId, slot);
        if (path == null) return new List<string> { "missing" };
        using FileAccess f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        return RuleProblems(f?.GetAsText());
    }
}
