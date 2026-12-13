using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using Fableland.Run;

namespace Fableland.Testing;

/// <summary>
/// Testing's files (Docs/TestingMode.gdd §6): named presets and the last fight, as JSON in a
/// folder of their own — <c>user://testing/</c>, or <c>&lt;folder&gt;/testing</c> when a tool has
/// pointed the save service at a scratch folder (a check, <c>FABLELAND_SAVE_DIR</c>), so a
/// scripted run never writes the developer's own. Never the save slots. Atomic writes; a
/// missing or unreadable file is "nothing there", never an error that stops the screen.
/// </summary>
public static class TestSetupStore
{
    private const string LastFightFile = "last_fight.json";
    private const string PresetFolder = "presets";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Set by a check to keep everything in its scratch folder; null = the rule above.</summary>
    public static string DirectoryOverride { get; set; }

    public static string Root
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(DirectoryOverride)) return DirectoryOverride;
            string saves = SaveGameService.DirectoryOverride;
            return !string.IsNullOrWhiteSpace(saves)
                ? Path.Combine(saves, "testing")
                : ProjectSettings.GlobalizePath("user://testing");
        }
    }

    public static string LastFightPath => Path.Combine(Root, LastFightFile);

    // ── The last fight: Testing's default (the owner, 2026-11-30) ────────────────────────

    public static TestSetup LoadLastFight() => Read(LastFightPath);

    public static void SaveLastFight(TestSetup setup)
    {
        if (setup == null) return;
        TestSetup copy = setup.Clone();
        copy.Name = "";
        Write(LastFightPath, copy, out _);
    }

    // ── Presets ─────────────────────────────────────────────────────────────────────

    /// <summary>The saved presets' names, sorted.</summary>
    public static List<string> PresetNames()
    {
        var names = new List<string>();
        string folder = Path.Combine(Root, PresetFolder);
        if (!Directory.Exists(folder)) return names;
        try
        {
            foreach (string path in Directory.GetFiles(folder, "*.json"))
            {
                TestSetup setup = Read(path);
                if (setup == null) continue;
                names.Add(string.IsNullOrWhiteSpace(setup.Name) ? Path.GetFileNameWithoutExtension(path) : setup.Name);
            }
        }
        catch (Exception e)
        {
            GD.PushWarning("[TestSetupStore] could not list presets: " + e.Message);
        }
        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    public static TestSetup LoadPreset(string name) => string.IsNullOrWhiteSpace(name) ? null : Read(PresetPath(name));

    public static bool SavePreset(string name, TestSetup setup, out string error)
    {
        error = null;
        name = (name ?? "").Trim();
        if (name.Length == 0) { error = "Give the preset a name."; return false; }
        if (FileStem(name).Length == 0) { error = "Use letters or digits in the name."; return false; }
        TestSetup copy = setup.Clone();
        copy.Name = name;
        return Write(PresetPath(name), copy, out error);
    }

    public static bool DeletePreset(string name)
    {
        string path = PresetPath(name ?? "");
        try
        {
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
        catch (Exception e)
        {
            GD.PushWarning("[TestSetupStore] could not delete preset '" + name + "': " + e.Message);
            return false;
        }
    }

    private static string PresetPath(string name) => Path.Combine(Root, PresetFolder, FileStem(name) + ".json");

    /// <summary>A file name made of the name's letters and digits; the name itself is kept inside.</summary>
    private static string FileStem(string name)
    {
        var stem = new StringBuilder();
        foreach (char c in (name ?? "").Trim())
        {
            if (char.IsLetterOrDigit(c)) stem.Append(char.ToLowerInvariant(c));
            else if ((c == ' ' || c == '-' || c == '_') && stem.Length > 0 && stem[^1] != '_') stem.Append('_');
        }
        return stem.ToString().Trim('_');
    }

    // ── Files ───────────────────────────────────────────────────────────────────────

    private static TestSetup Read(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            TestSetup setup = JsonSerializer.Deserialize<TestSetup>(File.ReadAllText(path), Json);
            setup?.Clamp();
            return setup;
        }
        catch (Exception e)
        {
            GD.PushWarning($"[TestSetupStore] '{path}' could not be read: {e.Message}");
            return null;
        }
    }

    private static bool Write(string path, TestSetup setup, out string error)
    {
        error = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(setup, Json));
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception e)
        {
            error = $"Could not save: {e.Message}";
            GD.PushWarning($"[TestSetupStore] '{path}' could not be written: {e.Message}");
            return false;
        }
    }
}

/// <summary>Where the setup on the practice editor page came from (Docs/TestingMode.gdd §6): it
/// decides what Save does. A shipped battle is read-only — Save keeps a copy of the player's own,
/// never a write over its file; the player's own is saved over; the last fight and a new battle
/// are saved as a new one.</summary>
public enum PracticeSource { New, Shipped, Mine, LastFight }

/// <summary>What the practice pages hold across a fight (§5.4): the setup on the editor page when
/// FIGHT was pressed (or the battle the list fought or opened), where it came from, and its name.
/// Cleared when the editor page is left with Back.</summary>
public static class TestingSession
{
    public static TestSetup Current { get; set; }
    /// <summary>The battle's name when <see cref="Source"/> is Shipped or Mine; "" otherwise.</summary>
    public static string PresetName { get; set; } = "";
    public static PracticeSource Source { get; set; } = PracticeSource.New;

    /// <summary>The editor page will show this setup (a copy), from that source.</summary>
    public static void Open(TestSetup setup, PracticeSource source = PracticeSource.New, string name = "")
    {
        Current = setup?.Clone();
        Source = source;
        PresetName = source is PracticeSource.Shipped or PracticeSource.Mine ? name ?? "" : "";
    }

    public static void Clear()
    {
        Current = null;
        PresetName = "";
        Source = PracticeSource.New;
    }
}
