using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace Fableland.Run;

/// <summary>
/// Versioned, slot-based persistence for a run. This service owns file IO only; RunState
/// remains the single owner of the game data which is copied into and out of these DTOs.
/// Unknown JSON fields live in extension dictionaries so a newer save can survive a
/// downgrade-and-rewrite without silently losing data.
/// </summary>
public static class SaveGameService
{
    public const int SlotCount = 3;
    public const int CurrentVersion = 4;

    /// <summary>The world pool every run was generated from before save version 4, in its
    /// order. A save does not store the map — only the seed — so a save from that time must
    /// regenerate from these six, or its realms and every node id in it would change the day
    /// the pool grew (v0.11.0: the Kingdom of Horror and The Forgotten joined).</summary>
    public static readonly IReadOnlyList<string> WorldPoolBeforeV4 = new[] { "SL", "HC", "VK", "TD", "PL", "BM" };

    /// <summary>Where the slot files live. Null = <c>user://saves</c>. A headless check points
    /// this at a scratch folder so a scripted run can checkpoint, end and delete its slot
    /// without ever touching the player's own saves (one folder shared by every checkout).
    /// Tooling that cannot reach C# (a windowed capture script) sets the environment variable
    /// <c>FABLELAND_SAVE_DIR</c> instead: it is read once, at start-up.</summary>
    public static string DirectoryOverride { get; set; } = FromEnvironment();

    private static string FromEnvironment()
    {
        string directory = System.Environment.GetEnvironmentVariable("FABLELAND_SAVE_DIR");
        return string.IsNullOrWhiteSpace(directory) ? null : directory;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public static SaveSlotInfo GetSlotInfo(int slot)
    {
        if (!IsValidSlot(slot)) return new SaveSlotInfo(slot, false, "Invalid slot");
        if (!File.Exists(SlotPath(slot))) return new SaveSlotInfo(slot, false, "Empty");
        if (!TryRead(slot, out RunSaveData save, out string error))
            return new SaveSlotInfo(slot, true, "Unreadable save", error);

        string seed = string.IsNullOrWhiteSpace(save.Seed) ? "Unknown seed" : save.Seed;
        string day = save.InVoid ? "Day ???" : $"Day {Math.Max(1, save.Day)}";
        return new SaveSlotInfo(slot, true, $"{seed}  •  {day}");
    }

    /// <summary>The slot whose file was written last — the run the title page's zone 6
    /// continues (Docs/MainPage.gdd §4) — or -1 when every slot is empty. A file that cannot be
    /// read still counts: it is the last run, and loading it says why it cannot go on.</summary>
    public static int LastWrittenSlot()
    {
        int last = -1;
        DateTime newest = DateTime.MinValue;
        for (int slot = 0; slot < SlotCount; slot++)
        {
            string path = SlotPath(slot);
            if (!File.Exists(path)) continue;
            DateTime written = File.GetLastWriteTimeUtc(path);
            if (last < 0 || written > newest) { last = slot; newest = written; }
        }
        return last;
    }

    public static bool TryRead(int slot, out RunSaveData save, out string error)
    {
        save = null;
        error = null;
        if (!IsValidSlot(slot)) { error = "Save slot is out of range."; return false; }

        string path = SlotPath(slot);
        if (!File.Exists(path)) { error = "This save slot is empty."; return false; }

        try
        {
            save = JsonSerializer.Deserialize<RunSaveData>(File.ReadAllText(path), JsonOptions);
            if (save == null) { error = "The save file contained no data."; return false; }
            return MigrateToCurrent(save, out error);
        }
        catch (Exception ex)
        {
            error = $"Could not read save slot {slot + 1}: {ex.Message}";
            GD.PushError($"[SaveGame] {error}");
            return false;
        }
    }

    public static bool TryWrite(int slot, RunSaveData save, out string error)
    {
        error = null;
        if (!IsValidSlot(slot)) { error = "Save slot is out of range."; return false; }
        if (save == null) { error = "There is no run to save."; return false; }

        string destination = SlotPath(slot);
        string temporary = TemporaryPath(destination);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            save.Version = CurrentVersion;
            File.WriteAllText(temporary, JsonSerializer.Serialize(save, JsonOptions));
            // Same-directory replace is atomic on the target desktop filesystems. The temporary
            // file is intentionally retained only if the OS rejects the final replacement.
            File.Move(temporary, destination, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            error = $"Could not write save slot {slot + 1}: {ex.Message}";
            GD.PushError($"[SaveGame] {error}");
            return false;
        }
    }

    /// <summary>Delete a slot for good — the save book's quill writing a new game over a page
    /// (Docs/MainPage.gdd §5b): every file the slot owns — <see cref="SlotFiles"/> — and nothing
    /// else in the folder, which holds the other slots and, when redirected, <c>settings.json</c>
    /// and <c>progress.json</c>. An unreadable slot is deleted like any other. An empty slot is
    /// already deleted: true. False, with the reason, if the disk refuses.
    /// (From branch <c>claude/eloquent-meitner-e0caf7</c>, whose title-panel Delete the book's
    /// quill replaces.)</summary>
    public static bool DeleteSlot(int slot, out string error)
    {
        error = null;
        if (!IsValidSlot(slot)) { error = "Save slot is out of range."; return false; }
        try
        {
            foreach (string path in SlotFiles(slot))
                if (File.Exists(path)) File.Delete(path);
            return true;
        }
        catch (Exception ex)
        {
            error = $"Could not delete save slot {slot + 1}: {ex.Message}";
            GD.PushError($"[SaveGame] {error}");
            return false;
        }
    }

    /// <summary>A finished run's slot (permadeath, victory): <see cref="DeleteSlot"/>, where a
    /// failure is only logged.</summary>
    public static void Delete(int slot) => DeleteSlot(slot, out _);

    /// <summary>Deep-copy a DTO at a persistence boundary. Rewind checkpoints deliberately do
    /// not nest another checkpoint, keeping save size bounded to two run states.</summary>
    public static RunSaveData CloneRunSave(RunSaveData source, bool includeLastDayCheckpoint = false)
    {
        if (source == null) return null;
        RunSaveData clone = JsonSerializer.Deserialize<RunSaveData>(JsonSerializer.Serialize(source, JsonOptions), JsonOptions);
        if (clone != null && !includeLastDayCheckpoint) clone.LastDayCheckpoint = null;
        return clone;
    }

    /// <summary>In-memory regression hook for DTO shape/version/forward-field preservation.
    /// It never touches <c>user://</c>, so tests and debug tooling can call it safely.</summary>
    public static bool RoundTripSelfTest(out string error)
    {
        error = null;
        try
        {
            using JsonDocument futureJson = JsonDocument.Parse("{\"futureValue\":7}");
            var source = new RunSaveData
            {
                Seed = "SAVE1234",
                WorldPool = new List<string> { "VK", "KH", "TF", "SL", "HC" },
                Day = 7,
                Stamina = 3,
                CurrentNodeId = "VK-1-A",
                ActiveBuild = new List<string> { "Pixolotl" },
                Story = "tribulation",
                Hearts = 2,
                Map = new MapSaveData
                {
                    DevouredNodeIds = new List<string> { "SL-1-A" },
                    Ship = new ShipSaveData { LandingNodeId = "VK-1-2", ChestTaken = new List<string> { "dd" }, EnchantsUsed = 1, SharpensUsed = 1 },
                    HubChests = new List<HubChestSaveData> { new() { NodeId = "VK-H-1", Taken = new List<string> { "dd" } } },
                },
                Owned = new List<ProtagonistSaveData>
                {
                    new() { Id = "Pixolotl", HpRatio = 0.75f, BonusAtk = 10, SpiritMaxHpPoints = 8.25f },
                },
                Zone6 = new Zone6SaveData
                {
                    VariantId = "avici",
                    Gravity = 0.8f,
                    PlayerSeals = new Dictionary<string, int> { ["pride"] = 2 },
                    MaraSealed = new List<string> { "greed" },
                    Nodes = new List<Zone6NodeSaveData> { new() { NodeId = "XX-5-4", Wins = 0, Losses = 2 } },
                },
                ExtensionData = new Dictionary<string, JsonElement>
                {
                    ["futureValue"] = futureJson.RootElement.GetProperty("futureValue").Clone(),
                },
            };

            string json = JsonSerializer.Serialize(source, JsonOptions);
            RunSaveData restored = JsonSerializer.Deserialize<RunSaveData>(json, JsonOptions);
            if (restored?.Version != CurrentVersion || restored.Seed != source.Seed
                || restored.WorldPool?.Count != 5 || restored.WorldPool[1] != "KH"
                || restored.Owned?.Count != 1 || restored.Owned[0].BonusAtk != 10
                || restored.Map?.DevouredNodeIds?.Count != 1 || restored.Story != "tribulation" || restored.Hearts != 2
                || restored.Map.Ship?.LandingNodeId != "VK-1-2" || restored.Map.Ship.ChestTaken?.Count != 1 || restored.Map.Ship.EnchantsUsed != 1
                || restored.Map.Ship.SharpensUsed != 1 || restored.Map.HubChests?.Count != 1 || restored.Map.HubChests[0].Taken?.Count != 1
                || restored.Owned[0].SpiritMaxHpPoints != 8.25f
                || restored.Zone6?.VariantId != "avici" || restored.Zone6.PlayerSeals?.GetValueOrDefault("pride") != 2
                || restored.Zone6.MaraSealed?.Count != 1 || restored.Zone6.Nodes?.Count != 1 || restored.Zone6.Nodes[0].Losses != 2
                || restored.ExtensionData == null || !restored.ExtensionData.ContainsKey("futureValue"))
            {
                error = "Save DTO round-trip lost a durable field.";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool MigrateToCurrent(RunSaveData save, out string error)
    {
        error = null;
        switch (save.Version)
        {
            case CurrentVersion:
                return true;
            case 3:
                MigrateV3ToV4(save);
                return true;
            case 2:
                MigrateV2ToV3(save);
                MigrateV3ToV4(save);
                return true;
            case 1:
                MigrateV1ToV2(save);
                MigrateV2ToV3(save);
                MigrateV3ToV4(save);
                return true;
            case 0:
                MigrateV0ToV1(save);
                MigrateV1ToV2(save);
                MigrateV2ToV3(save);
                MigrateV3ToV4(save);
                return true;
            default:
                error = $"Save version {save.Version} is newer than this game supports.";
                GD.PushError($"[SaveGame] {error}");
                return false;
        }
    }

    /// <summary>Migration placeholder for pre-versioned prototype data. Keep later migrations
    /// explicit and chained here instead of scattering compatibility checks through RunState.</summary>
    private static void MigrateV0ToV1(RunSaveData save)
    {
        save.Version = 1;
        save.Map ??= new MapSaveData();
        save.Owned ??= new List<ProtagonistSaveData>();
        save.ActiveBuild ??= new List<string>();
        save.Items ??= new List<ItemSaveData>();
    }

    /// <summary>v0.10.0 adds concrete item identity plus the combat cooldown axis. Missing
    /// values intentionally remain empty/zero here; RunState assigns stable legacy ids while
    /// hydrating because it owns every inventory location.</summary>
    private static void MigrateV1ToV2(RunSaveData save)
    {
        save.Version = 2;
        save.Items ??= new List<ItemSaveData>();
        save.Owned ??= new List<ProtagonistSaveData>();
        foreach (ProtagonistSaveData protagonist in save.Owned)
            if (protagonist != null)
                protagonist.HeldItemSecondCooldownRemaining = Math.Max(0f, protagonist.HeldItemSecondCooldownRemaining);
    }

    /// <summary>v0.10.0 stores the most recently completed day as a bounded rewind checkpoint
    /// for TwistedReality's boss-loss possession.</summary>
    private static void MigrateV2ToV3(RunSaveData save)
    {
        save.Version = 3;
        save.LastDayCheckpoint = null;
    }

    /// <summary>v0.11.0 records the world pool a run was generated from. A save older than that
    /// was generated from the six worlds of its day; its rewind checkpoint (which is restored
    /// as a whole run) is of the same run and gets the same pool.</summary>
    private static void MigrateV3ToV4(RunSaveData save)
    {
        save.Version = 4;
        if (save.WorldPool is not { Count: > 0 }) save.WorldPool = new List<string>(WorldPoolBeforeV4);
        if (save.LastDayCheckpoint != null)
        {
            save.LastDayCheckpoint.Version = 4;
            if (save.LastDayCheckpoint.WorldPool is not { Count: > 0 })
                save.LastDayCheckpoint.WorldPool = new List<string>(save.WorldPool);
        }
    }

    /// <summary>Runs the migration chain on an in-memory DTO — what <see cref="TryRead"/> does
    /// to a file, for a check that has no file.</summary>
    public static bool Migrate(RunSaveData save, out string error) => MigrateToCurrent(save, out error);

    private static bool IsValidSlot(int slot) => slot >= 0 && slot < SlotCount;
    private static string SlotPath(int slot) => string.IsNullOrWhiteSpace(DirectoryOverride)
        ? ProjectSettings.GlobalizePath($"user://saves/slot_{slot + 1}.json")
        : Path.Combine(DirectoryOverride, $"slot_{slot + 1}.json");
    private static string TemporaryPath(string slotPath) => slotPath + ".tmp";

    /// <summary>Every file a slot owns: the save, and the temporary file <see cref="TryWrite"/>
    /// writes first (left behind only if the final replace failed). A new file a slot writes —
    /// a backup, say — joins this list, so that deleting the slot deletes it too.</summary>
    private static string[] SlotFiles(int slot)
    {
        string path = SlotPath(slot);
        return new[] { path, TemporaryPath(path) };
    }
}

/// <summary>Small title-menu projection of a save slot. It deliberately exposes no mutable run data.</summary>
public readonly record struct SaveSlotInfo(int Slot, bool Occupied, string Summary, string Error = null);

// The save DTOs are deliberately Godot-free. Add durable map mutations to MapSaveData rather
// than serializing MapGraph itself; the seeded graph remains derived data.
public sealed class RunSaveData
{
    public int Version { get; set; } = SaveGameService.CurrentVersion;
    public string Seed { get; set; } = "";
    /// <summary>The world pool the run's map was generated from, as abbreviations in pool
    /// order (v4). Seed + this list regenerate the map; the pool may have grown since.</summary>
    public List<string> WorldPool { get; set; } = new();
    /// <summary>The world the run started in — the map's home, its first realm (the save book's
    /// world pages, Docs/MainPage.gdd §5b). It is fed to the map generator with the seed, so it is
    /// part of the save. Optional: null or empty (every save before it) is the Vanilla Kingdom,
    /// where every run started until then — so the save version stays 4.</summary>
    public string HomeWorld { get; set; }
    /// <summary>The story the run tells: its difficulty, by id (NODES.gdd §11; <c>StoryTable</c>). Optional:
    /// null or empty (every save before stories) is the gentlest, which is the game as it was — so the
    /// save version stays 4.</summary>
    public string Story { get; set; }
    public int Day { get; set; } = 1;
    public bool InVoid { get; set; }
    public int Stamina { get; set; }
    public string CurrentNodeId { get; set; } = "";
    public string PreviousNodeId { get; set; } = "";
    /// <summary>Written until v0.21 by Save & Quit in an unfinished combat, which Continue then restarted.
    /// Since v0.22 a save never holds a fight (NODES.gdd §7.5): this build always writes "", and a save
    /// that still names one wakes on the map, before that fight (<c>RunState.HydrateSave</c>).</summary>
    public string ResumeBattleNodeId { get; set; } = "";
    public MapSaveData Map { get; set; } = new();
    public List<string> VisitedNodeIds { get; set; } = new();
    public List<string> CompletedNodeIds { get; set; } = new();
    public List<string> MundaneShelterIds { get; set; } = new();
    public List<string> ResolvedEventIds { get; set; } = new();
    public List<ProtagonistSaveData> Owned { get; set; } = new();
    public List<string> ActiveBuild { get; set; } = new();
    public int ActiveProtagonistIndex { get; set; }
    public int WonderCores { get; set; }
    public List<ItemSaveData> Items { get; set; } = new();
    public int NodesTraversed { get; set; }
    public int GoalsSucceeded { get; set; }
    public int ProtagonistsCollected { get; set; }
    public int ItemsCollected { get; set; }
    public List<string> WorldsVisited { get; set; } = new();
    /// <summary>Start-of-current-day state, stored without recursively embedding itself.</summary>
    public RunSaveData LastDayCheckpoint { get; set; }
    /// <summary>The run's zone 6 (Docs/Zone6.gdd §7). Optional: null in a save written before
    /// v0.12.0, which loads as an empty zone 6 — so the save version stays 4.</summary>
    public Zone6SaveData Zone6 { get; set; }
    /// <summary>The wonder items' ledger — perish clocks, enchantments, plots, VOID phantoms,
    /// mushrooms (ITEMS.gdd §4, §7). Optional: null before v0.12.8, which loads an empty ledger.</summary>
    public ItemLedgerSaveData ItemLedger { get; set; }
    /// <summary>The hearts the run has left (NODES.gdd §2.2; 2026-12-14). Optional: null in a save from before
    /// hearts, which loads with its story's starting number (<c>lives.hearts</c>) — so the save version stays 4.</summary>
    public int? Hearts { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> ExtensionData { get; set; }
}

/// <summary>Durable, non-derived changes to the map. More map mutation fields belong here;
/// extension data preserves future additions while older builds rewrite a run.</summary>
public sealed class MapSaveData
{
    public List<string> DevouredNodeIds { get; set; } = new();
    public List<RealityBridgeSaveData> RealityBridges { get; set; } = new();
    /// <summary>The ship the run started on (NODES.gdd §11): the run's own addition to its map. Optional:
    /// null in a save from before the ship, whose map has none and never gets one.</summary>
    public ShipSaveData Ship { get; set; }
    /// <summary>The hubs' chests that have been opened and taken from (2026-12-14). Optional: null in a save
    /// from before them, and in one whose chests are all untouched.</summary>
    public List<HubChestSaveData> HubChests { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> ExtensionData { get; set; }
}

/// <summary>The ship a run starts on: where it landed, and what has been taken from it.</summary>
public sealed class ShipSaveData
{
    /// <summary>The city the ship is moored beside; "" while it waits at sea for the player to choose.</summary>
    public string LandingNodeId { get; set; } = "";
    /// <summary>The items taken from its sea chest, by id, in the order they were taken.</summary>
    public List<string> ChestTaken { get; set; } = new();
    /// <summary>How many of its altar's free enchantments have been used.</summary>
    public int EnchantsUsed { get; set; }
    /// <summary>How many of its sharpenings (its whetstone's and its anvil's, 2026-12-14) have been used;
    /// absent from older saves, which load with none used.</summary>
    public int SharpensUsed { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> ExtensionData { get; set; }
}

/// <summary>A Transportation Hub's chest (NODES.gdd §5.0, 2026-12-14): what has been taken from it. Whether a
/// hub has one, and what it shows, are the seed's and are not saved.</summary>
public sealed class HubChestSaveData
{
    public string NodeId { get; set; } = "";
    /// <summary>The items taken from it, by id, in the order they were taken.</summary>
    public List<string> Taken { get; set; } = new();

    [JsonExtensionData]
    public Dictionary<string, JsonElement> ExtensionData { get; set; }
}

public sealed class RealityBridgeSaveData
{
    public string NodeAId { get; set; } = "";
    public string NodeBId { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement> ExtensionData { get; set; }
}

public sealed class ProtagonistSaveData
{
    public string Id { get; set; } = "";
    public float HpRatio { get; set; } = 1f;
    public int BonusAtk { get; set; }
    public int BonusDef { get; set; }
    public int MaxHpPercentPoints { get; set; }
    public string HeldItemDefId { get; set; }
    public string HeldItemInstanceId { get; set; }
    public int HeldItemDayCooldownRemaining { get; set; }
    public float HeldItemSecondCooldownRemaining { get; set; }
    public bool HeldItemFromBackpack { get; set; }
    public float ShiftCdRemaining { get; set; }
    public float ESkillCdRemaining { get; set; }
    public float ShiftAltCdRemaining { get; set; }
    public float ESkillAltCdRemaining { get; set; }
    /// <summary>v0.12.13; absent from older saves, which load with an empty ring.</summary>
    public float UltCharge { get; set; }
    public bool AmmoInitialized { get; set; }
    public int AmmoCurrent { get; set; }
    public float AmmoAttackCooldownRemaining { get; set; }
    public bool AmmoReloadActive { get; set; }
    public float AmmoReloadRemaining { get; set; }
    /// <summary>Max HP grown by fire spirits (2026-12-14), in percentage points of the kind's own, on top
    /// of <see cref="MaxHpPercentPoints"/>; absent from older saves, which load with none.</summary>
    public float SpiritMaxHpPoints { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> ExtensionData { get; set; }
}

public sealed class ItemSaveData
{
    public string InstanceId { get; set; } = "";
    public string DefId { get; set; } = "";
    public int DayCooldownRemaining { get; set; }
    public float SecondCooldownRemaining { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> ExtensionData { get; set; }
}
