using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace Fableland.Run;

/// <summary>
/// What the player has done across every game — the record that outlives a run, kept in
/// <c>progress.json</c> beside the settings and the three save slots, never inside a slot
/// (Docs/MainPage.gdd §5b). The save book reads it:
/// <list type="bullet">
/// <item>a world's page in the new-game bubble is open once that realm's BOSS (its LV4 capital)
/// has been beaten in an earlier game — <see cref="BossesDefeated"/>; the Vanilla Kingdom is
/// always open;</item>
/// <item>the very first new game starts straight in the Vanilla Kingdom — <see cref="NewGamesStarted"/>;</item>
/// <item>after the first win the quill can write a seed on the tag — <see cref="Wins"/>.</item>
/// </list>
/// It honours <see cref="SaveGameService.DirectoryOverride"/> like <see cref="SettingsStore"/>, so a
/// check that redirects its saves never touches the player's record. A missing or broken file
/// reads as a fresh record; nothing here ever throws into the game.
/// </summary>
public sealed class GameProgress
{
    public const int CurrentVersion = 1;
    public const string FileName = "progress.json";

    /// <summary>The world every first game starts in, and whose page is always open.</summary>
    public const string AlwaysOpenWorld = "VK";

    public int Version { get; set; } = CurrentVersion;
    /// <summary>New games started from the title (the book's quill, today's slot panel).</summary>
    public int NewGamesStarted { get; set; }
    /// <summary>Runs won: the final boss beaten.</summary>
    public int Wins { get; set; }
    /// <summary>Runs lost, and campaigns erased by writing a new game over them ("The erased
    /// campaign will be marked as defeated", the owner's brief 11).</summary>
    public int Defeats { get; set; }
    /// <summary>The worlds whose realm BOSS (LV4 capital) has fallen in some game, by abbreviation,
    /// in the order they first fell.</summary>
    public List<string> BossesDefeated { get; set; } = new();

    [JsonExtensionData]
    public Dictionary<string, JsonElement> ExtensionData { get; set; }

    private static GameProgress _current;
    private static string _currentPath;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    /// <summary>Where the file lives now.</summary>
    public static string FilePath => string.IsNullOrWhiteSpace(SaveGameService.DirectoryOverride)
        ? ProjectSettings.GlobalizePath("user://" + FileName)
        : Path.Combine(SaveGameService.DirectoryOverride, FileName);

    /// <summary>The record, read once per folder (a check that redirects the saves gets the
    /// scratch folder's record, and the player's again when it puts the folder back).</summary>
    public static GameProgress Current
    {
        get
        {
            string path = FilePath;
            if (_current == null || _currentPath != path)
            {
                _current = Load(path);
                _currentPath = path;
            }
            return _current;
        }
    }

    /// <summary>Forget what was read, so the next <see cref="Current"/> reads the file again.</summary>
    public static void Reload() { _current = null; _currentPath = null; }

    private static GameProgress Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new GameProgress();
            var progress = JsonSerializer.Deserialize<GameProgress>(File.ReadAllText(path), JsonOptions) ?? new GameProgress();
            progress.BossesDefeated ??= new List<string>();
            return progress;
        }
        catch (Exception e)
        {
            GD.PushWarning($"[GameProgress] could not read {path} ({e.Message}); starting a fresh record.");
            return new GameProgress();
        }
    }

    /// <summary>Writes the record (to a temporary file first, then over the old one).</summary>
    public bool Save()
    {
        try
        {
            string path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            Version = CurrentVersion;
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception e)
        {
            GD.PushWarning($"[GameProgress] could not save the record: {e.Message}");
            return false;
        }
    }

    /// <summary>True once this world's realm BOSS has fallen in some game. The Vanilla Kingdom
    /// is always open (the owner, 2026-11-30).</summary>
    public bool HasBeatenBossOf(string worldAbbr) =>
        string.Equals(worldAbbr, AlwaysOpenWorld, StringComparison.OrdinalIgnoreCase)
        || (!string.IsNullOrWhiteSpace(worldAbbr) && BossesDefeated.Exists(w => string.Equals(w, worldAbbr, StringComparison.OrdinalIgnoreCase)));

    // ---------------------------------------------------------------- what the game reports

    /// <summary>A realm's BOSS (its LV4 capital) fell: its world's page opens for later games.</summary>
    public static void NoteBossDefeated(string worldAbbr)
    {
        if (string.IsNullOrWhiteSpace(worldAbbr)) return;
        GameProgress progress = Current;
        if (progress.BossesDefeated.Exists(w => string.Equals(w, worldAbbr, StringComparison.OrdinalIgnoreCase))) return;
        progress.BossesDefeated.Add(worldAbbr.Trim().ToUpperInvariant());
        progress.Save();
    }

    /// <summary>A new game was started from the title.</summary>
    public static void NoteNewGame()
    {
        Current.NewGamesStarted++;
        Current.Save();
    }

    /// <summary>A run ended: won, or lost (by death, the VOID, the boss timer — or erased by a new
    /// game written over it).</summary>
    public static void NoteRunEnded(bool won)
    {
        if (won) Current.Wins++;
        else Current.Defeats++;
        Current.Save();
    }
}
