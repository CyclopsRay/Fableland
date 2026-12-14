using System;
using System.Collections.Generic;
using Fableland.Items;

namespace Fableland.Data;

/// <summary>
/// One story: a run's difficulty (NODES.gdd §11). The row is what a story IS: its id (saved with the
/// run), the word that ends "This is a story about ……", a line of its own, and its numeric file. What it
/// gives and takes away is that file's (<see cref="StoryNumbers"/>), never the row's.
/// </summary>
/// <param name="Id">Stable lower-case id: what a save keeps.</param>
/// <param name="Word">The word the player picks, as the sentence ends.</param>
/// <param name="Line">One line of its own, under the word.</param>
/// <param name="NumbersFile">Its file's name under <c>Data/Balance/Stories/</c>.</param>
/// <param name="Written">False for a story with no rules of its own yet: it is told as the story its file
/// is based on, and the picker says so.</param>
public sealed record StoryDef(string Id, string Word, string Line, string NumbersFile, bool Written = true)
{
    public string NumbersPath => StoryNumbers.PathOf(NumbersFile);

    /// <summary>The story's numbers, read strictly and cached (<see cref="Balance"/>).</summary>
    public StoryNumbers Numbers => Balance.Load<StoryNumbers>(NumbersPath);
}

/// <summary>
/// The stories, gentlest first (NODES.gdd §11; the owner, 2026-12-13: "This is a story about (friendship,
/// adventure, tribulation, catastrophe, annihilation)"). Append only: a save names its story by id, and a
/// story that leaves must still resolve. An id this build does not know reads as the gentlest.
/// </summary>
public static class StoryTable
{
    public const string Friendship = "friendship";
    public const string Adventure = "adventure";
    public const string Tribulation = "tribulation";
    public const string Catastrophe = "catastrophe";
    public const string Annihilation = "annihilation";

    /// <summary>The story of a run that names none: every run before stories, and a debug run.</summary>
    public const string Default = Friendship;

    private static readonly StoryDef[] Rows =
    {
        new(Friendship, "friendship", "A gentle telling: the sea is kind to those who set out together.", "Friendship"),
        new(Adventure, "adventure", "You take what the sea gives you.", "Adventure"),
        new(Tribulation, "tribulation", "Nothing is given twice.", "Tribulation"),
        new(Catastrophe, "catastrophe", "Not written yet: told as tribulation.", "Catastrophe", Written: false),
        new(Annihilation, "annihilation", "Not written yet: told as tribulation.", "Annihilation", Written: false),
    };

    public static IReadOnlyList<StoryDef> All => Rows;

    /// <summary>The story with this id (case-insensitive), or null.</summary>
    public static StoryDef Of(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        foreach (StoryDef row in Rows)
            if (string.Equals(row.Id, id.Trim(), StringComparison.OrdinalIgnoreCase)) return row;
        return null;
    }

    /// <summary>The story with this id, or the gentlest for an id this build does not know.</summary>
    public static StoryDef OrDefault(string id) => Of(id) ?? Of(Default);

    /// <summary>What a story's ship gives, in a player's words, from its numbers: so the picker can never
    /// say something the file does not.</summary>
    public static string ShipLine(ShipNumbers ship)
    {
        string chest = ship.ChestChoices <= 0 || ship.ChestPicks <= 0 ? "An empty sea chest"
            : ship.ChestPicks < ship.ChestChoices ? $"Choose {Count(ship.ChestPicks)} of {Count(ship.ChestChoices)} items from the sea chest"
            : ship.ChestChoices == 1 ? "One item in the sea chest, not yours to choose"
            : $"All {Count(ship.ChestChoices)} items of the sea chest";
        string altar = ship.FreeEnchants <= 0 ? "no enchantment to start with"
            : ship.FreeEnchants == 1 ? "one enchantment at the ship's altar"
            : $"{Count(ship.FreeEnchants)} enchantments at the ship's altar";
        // The whetstone and the anvil aboard are every story's so far: the line names them only where a story
        // takes them away, or gives them for nothing.
        string edge = ship.Sharpens <= 0 ? "; no sharpening aboard" : !ship.SharpenTakesTheDay ? "; a sharpening for nothing" : "";
        return $"{chest}; {altar}{edge}.";
    }

    private static string Count(int n) => n switch
    {
        1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six",
        _ => n.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>Boot validation (T10 §5): every violation, not just the first. A numeric file that does not
    /// read is one of them (its own message names the file and the key).</summary>
    public static List<string> Validate()
    {
        var problems = new List<string>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (StoryDef row in Rows)
        {
            string name = string.IsNullOrWhiteSpace(row.Id) ? "(no id)" : row.Id;
            if (string.IsNullOrWhiteSpace(row.Id)) problems.Add("StoryTable: a story has no id");
            else if (!ids.Add(row.Id)) problems.Add($"StoryTable: story '{row.Id}' is listed twice");
            if (string.IsNullOrWhiteSpace(row.Word) || string.IsNullOrWhiteSpace(row.Line)) problems.Add($"StoryTable {name}: no word or no line");
            try
            {
                StoryNumbers numbers = row.Numbers;
                foreach (string problem in numbers.Validate()) problems.Add($"StoryTable {name}: {problem}");
                foreach (string item in numbers.Ship.ChestPool)
                    if (!ItemCatalog.Contains(item)) problems.Add($"StoryTable {name}: ship.chestPool names '{item}', which is no item");
            }
            catch (BalanceException e)
            {
                problems.Add("StoryTable " + name + ": " + e.Message);
            }
        }
        if (Of(Default) == null) problems.Add($"StoryTable: the default story '{Default}' has no row");
        return problems;
    }
}
