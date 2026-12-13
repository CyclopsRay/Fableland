using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Godot;
using Fableland.Data;
using Fableland.Data.DictionaryData;
using Fableland.Debug;
using Fableland.Items;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Missions;
using Fableland.Run;

namespace Fableland.Testing;

/// <summary>One battle on the practice list (Docs/TestingMode.gdd §6): a shipped battle, one of the
/// player's own, the last fight, or a new battle — its name and the setup it fights.</summary>
public sealed class PracticeBattle
{
    public PracticeSource Source { get; init; }
    public string Name { get; init; } = "";
    /// <summary>A shipped battle's file (<c>res://Data/Practice/…</c>); the player's own battle's name.</summary>
    public string Key { get; init; } = "";
    public TestSetup Setup { get; init; }
}

/// <summary>
/// The practice list's battles (Docs/TestingMode.gdd §6; the owner, 2026-12-13: "generate some presets,
/// like the boss fight, and assign the players some reasonable build up, so they can open and edit"):
/// the shipped battles, read-only data in <c>res://Data/Practice/</c> — one file each, in
/// <see cref="TestSetup"/>'s own JSON shape (a player's preset file is the same shape), listed in
/// file-name order — then the player's own presets, the last fight and a new battle.
///
/// A shipped file is read strictly: an unknown key, a wrong type, a value <see cref="TestSetup.Clamp"/>
/// would change, an id no table knows, a map that is not shipped or not made for the fight, more than a
/// run's party, all refuse it (<see cref="Problems"/>). A refused file is left off the list with a
/// warning, never a crash; <c>TestingCheck</c> fails on any. Nothing here writes: the store writes the
/// player's own, and it has no path into this folder.
/// </summary>
public static class PracticePresets
{
    public const string Folder = "res://Data/Practice/";
    public const string LastFightName = "The last fight";
    public const string NewBattleName = "A new battle";
    /// <summary>A run's party cap: a shipped battle is one a run could meet (a test may field five).</summary>
    public const int RunPartyCap = 3;

    private static readonly string[] Bands = { CombatMapTerrain.SeaLevel, CombatMapTerrain.Lowground, CombatMapTerrain.High };
    private static readonly Regex SeedShape = new("^[0-9A-Z]{8}$");

    /// <summary>The strict reading of a shipped file: <see cref="TestSetupStore"/>'s shape, nothing more.</summary>
    private static readonly JsonSerializerOptions Strict = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new JsonStringEnumConverter(null, allowIntegerValues: false) },
    };

    private static readonly JsonSerializerOptions Canonical = new() { Converters = { new JsonStringEnumConverter() } };

    // ── The list ────────────────────────────────────────────────────────────────────

    /// <summary>The practice list in its order: the shipped battles, the player's own (by name), the
    /// last fight (when there is one), a new battle. A shipped file that does not load is left out and
    /// named in <paramref name="problems"/>.</summary>
    public static List<PracticeBattle> Battles(List<string> problems = null)
    {
        var battles = Shipped(problems ?? new List<string>());
        foreach (string name in TestSetupStore.PresetNames())
        {
            TestSetup setup = TestSetupStore.LoadPreset(name);
            if (setup != null) battles.Add(new PracticeBattle { Source = PracticeSource.Mine, Name = name, Key = name, Setup = setup });
        }
        if (TestSetupStore.LoadLastFight() is { } last)
            battles.Add(new PracticeBattle { Source = PracticeSource.LastFight, Name = LastFightName, Setup = last });
        battles.Add(new PracticeBattle { Source = PracticeSource.New, Name = NewBattleName, Setup = TestSetup.Default() });
        return battles;
    }

    /// <summary>The shipped battles, in file-name order; each read strictly.</summary>
    public static List<PracticeBattle> Shipped(List<string> problems)
    {
        var battles = new List<PracticeBattle>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, CombatMapSelection> maps = null;
        foreach (string file in ShippedFiles())
        {
            string path = Folder + file;
            var found = new List<string>();
            TestSetup setup = ReadStrict(ResDataFiles.Instance.ReadText(path), found);
            if (setup != null)
            {
                maps ??= ShippedMaps();
                found.AddRange(Problems(setup, maps));
                if (!string.IsNullOrWhiteSpace(setup.Name) && !names.Add(setup.Name.Trim()))
                    found.Add($"the name '{setup.Name}' is another shipped battle's");
            }
            foreach (string problem in found)
            {
                problems?.Add($"{path}: {problem}");
                GD.PushWarning($"[PracticePresets] {path}: {problem}");
            }
            if (found.Count == 0) battles.Add(new PracticeBattle { Source = PracticeSource.Shipped, Name = setup.Name.Trim(), Key = path, Setup = setup });
        }
        return battles;
    }

    /// <summary>The shipped files' names, sorted: the list's order.</summary>
    public static IReadOnlyList<string> ShippedFiles() => ResDataFiles.Instance.ListFiles(Folder, ".json");

    /// <summary>Every shipped map that can be fought on, by id (never the player's own).</summary>
    public static Dictionary<string, CombatMapSelection> ShippedMaps()
    {
        var maps = new Dictionary<string, CombatMapSelection>(StringComparer.Ordinal);
        foreach (CombatMapSelection map in CombatMapCatalog.AllPlayable(false))
            if (map.Document?.Id != null && CombatMapCatalog.IsShipped(map)) maps[map.Document.Id] = map;
        return maps;
    }

    // ── Reading a shipped file strictly ─────────────────────────────────────────────

    /// <summary>A shipped file's setup, or null with the reason added. Strict: an unknown key, a wrong
    /// type, an enum written as a number, a comment or a trailing comma refuse it; so does a value that
    /// <see cref="TestSetup.Clamp"/> would change (out of range, or a null).</summary>
    public static TestSetup ReadStrict(string text, List<string> problems)
    {
        if (string.IsNullOrWhiteSpace(text)) { problems.Add("the file is missing or empty"); return null; }
        TestSetup setup;
        try { setup = JsonSerializer.Deserialize<TestSetup>(text, Strict); }
        catch (Exception e) when (e is JsonException or NotSupportedException or InvalidOperationException)
        {
            problems.Add("does not read as a battle: " + e.Message);
            return null;
        }
        if (setup == null) { problems.Add("reads as nothing"); return null; }
        string asRead = JsonSerializer.Serialize(setup, Canonical);
        TestSetup clamped = setup.Clone();
        clamped.Clamp();
        string inRange = JsonSerializer.Serialize(clamped, Canonical);
        if (asRead != inRange)
        {
            problems.Add("a value is out of its range or empty (Clamp would change it): " + FirstDifference(asRead, inRange));
            return null;
        }
        return setup;
    }

    /// <summary>Why a shipped battle is not one a run could meet, or not one this build can fight —
    /// every reason, not just the first. Empty = a legal shipped battle.</summary>
    public static List<string> Problems(TestSetup s, IReadOnlyDictionary<string, CombatMapSelection> maps)
    {
        var p = new List<string>();
        if (s.Version != TestSetup.CurrentVersion) p.Add($"Version {s.Version}, not {TestSetup.CurrentVersion}");
        if (string.IsNullOrWhiteSpace(s.Name)) p.Add("it has no Name");
        if (s.Refusal() is { } refusal) p.Add(refusal);
        if (!SeedShape.IsMatch(s.Seed ?? "")) p.Add($"the seed '{s.Seed}' is not 8 of 0-9 and A-Z (a run's)");
        if (!string.IsNullOrEmpty(s.NodeId)) p.Add("NodeId is for a fight remembered from a run; a shipped battle derives its own");

        // The place and the goal.
        if (!s.InZone6)
        {
            if (WorldDef.InPool(s.World) == null) p.Add($"World '{s.World}' is not a world of the pool");
            if (Array.IndexOf(Bands, s.Band) < 0) p.Add($"Band '{s.Band}' is not one of {string.Join(", ", Bands)}");
            if (s.Goal != MissionType.Boss && s.BossId != TestSetup.BossAuto) p.Add("a boss fights only in a Boss goal");
            if (s.VoidDrawn) p.Add("an outer battle drawn as the VOID left it is not one a run meets");
        }
        if (s.BossId != TestSetup.BossAuto && s.BossId != TestSetup.BossPlaceholder && !BossTable.TryGet(s.BossId, out _))
            p.Add($"BossId '{s.BossId}' is no boss of the table");
        if (s.Law != TestSetup.LawFromWorld) p.Add("a shipped battle keeps its world's law (Law \"\")");
        if (Zone6Table.Variant(s.Zone6Variant) == null) p.Add($"Zone6Variant '{s.Zone6Variant}' is no variant");
        foreach (string poison in s.Seals.Keys)
            if (Zone6Table.Poison(poison) == null) p.Add($"Seals: '{poison}' is no poison");
        var sealedInMara = new HashSet<string>(StringComparer.Ordinal);
        foreach (string poison in s.MaraSealed)
            if (Zone6Table.Poison(poison) == null || !sealedInMara.Add(poison)) p.Add($"MaraSealed: '{poison}' is no poison, or twice");

        // The map: a shipped one, made for this fight.
        if (s.MapMode == TestMapMode.Legacy) p.Add("a shipped battle is fought on a map, not the legacy arena");
        else if (s.MapMode == TestMapMode.Picked)
        {
            if (maps == null || !maps.TryGetValue(s.MapId ?? "", out CombatMapSelection map)) p.Add($"MapId '{s.MapId}' is no shipped map");
            else
            {
                MapDocument doc = map.Document;
                if (!MapServes(s, doc)) p.Add($"the map '{s.MapId}': {MapMismatch(s, doc)}");
                if (!s.InZone6 && !(doc.Worlds ?? new List<string>()).Contains(s.World) && doc.World != s.World)
                    p.Add($"the map '{s.MapId}' is not {s.World}'s");
            }
        }

        // The team: a run's party, each fighter once, with what this build knows.
        if (s.Team.Count > RunPartyCap) p.Add($"{s.Team.Count} fighters: a run fields at most {RunPartyCap}");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (TestFighter f in s.Team)
        {
            if (string.IsNullOrWhiteSpace(f.Id) || !seen.Add(f.Id)) { p.Add($"Team: '{f.Id}' is empty or twice"); continue; }
            if (ProtagonistRoster.GetScene(f.Id) == null) p.Add($"Team: '{f.Id}' is no protagonist");
            if (f.HeldItemId.Length > 0 && !ItemCatalog.Contains(f.HeldItemId)) p.Add($"Team: {f.Id} holds '{f.HeldItemId}', no item");
            if (Array.IndexOf(TestSetup.Mushrooms, f.Mushroom) < 0) p.Add($"Team: {f.Id}'s mushroom '{f.Mushroom}' is none of {string.Join(", ", TestSetup.Mushrooms)}");
        }
        foreach (TestBackpackItem item in s.Backpack)
            if (!ItemCatalog.Contains(item.Id)) p.Add($"Backpack: '{item.Id}' is no item");
        return p;
    }

    /// <summary>Whether a run could deal this fight that map (the deal's own rule, MapGDD §7, FOES §8.5): an
    /// outer goal a map made for it (one that names no goals serves every ordinary goal), a realm's 4-1 a boss
    /// arena; a zone-6 gate an ordinary map — a gate is dealt for its node's ordinary goal, whoever fights
    /// there — and the core its variant's fixed arena (the Void Frontier's: Starland's sea-level plain), else a
    /// boss arena. The editor page's note and the strict reader both ask here.</summary>
    public static bool MapServes(TestSetup s, MapDocument doc)
    {
        if (doc == null) return false;
        bool bossArena = doc.Goals != null && doc.Goals.Contains(CombatMapGoals.Boss);
        if (s.InZone6)
        {
            if (s.EffectiveLevel < 6) return !bossArena;
            string fixedArena = Zone6Table.Variant(s.Zone6Variant)?.FinalArenaMapId;
            return !string.IsNullOrEmpty(fixedArena) ? doc.Id == fixedArena : bossArena;
        }
        if (s.Goal == MissionType.Boss) return bossArena;
        return doc.Goals == null || doc.Goals.Count == 0 || doc.Goals.Contains(CombatMapCatalog.GoalFor(s.Goal));
    }

    /// <summary>Why <see cref="MapServes"/> says no, in a player's words.</summary>
    public static string MapMismatch(TestSetup s, MapDocument doc)
    {
        if (s.InZone6 && s.EffectiveLevel < 6) return $"{doc?.Name} is a boss arena; a run deals a zone-6 gate an ordinary map.";
        if (s.InZone6 && Zone6Table.Variant(s.Zone6Variant)?.FinalArenaMapId is { Length: > 0 } fixedArena)
            return $"{doc?.Name} is not where a run fights this core (its variant's arena is '{fixedArena}').";
        return $"{doc?.Name} is not made for {s.EffectiveGoal}: missing goal markers fall back to open ground.";
    }

    private static string FirstDifference(string a, string b)
    {
        int i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        int from = Math.Max(0, i - 24);
        return $"'…{a.Substring(from, Math.Min(48, a.Length - from))}…' reads in range as '…{b.Substring(from, Math.Min(48, b.Length - from))}…'";
    }

    // ── What a battle is, in one line ───────────────────────────────────────────────

    /// <summary>Who fights whom, where and when (the list's line): "Cleopastar and Pomegraknight vs BOSS
    /// PumpKing, at Hollow Castle · PumpKing's Castle (Kingdom of Horror) — day 15, foe level 2". A picked
    /// map is named from <paramref name="maps"/>; a dealt one is dealt as the editor deals it.</summary>
    public static string LineOf(TestSetup s, IReadOnlyDictionary<string, CombatMapSelection> maps = null)
    {
        var names = s.Fielded().ConvertAll(f => f.Id);
        string team = names.Count == 0 ? "Nobody" : JoinAnd(names);
        int foeLevel = FoeLevelOf(s);
        string when = s.InZone6 ? $"foe level {foeLevel}" : $"day {s.Day}, foe level {foeLevel}";
        return $"{team} vs {OpponentOf(s)}, at {WhereOf(s, maps)} — {when}";
    }

    /// <summary>The foe level a setup fights at: the one forced, else zone 6's (7 at a gate, 8 at the
    /// core), else the day's (<c>FoeStats.LevelForDay</c>).</summary>
    public static int FoeLevelOf(TestSetup s) =>
        s.FoeLevel > 0 ? s.FoeLevel
        : s.InZone6 ? (s.EffectiveLevel >= 6 ? 8 : 7)
        : FoeStats.LevelForDay(s.Day);

    /// <summary>The boss that fights, or null: none in an ordinary goal, and none for the placeholder.
    /// The place's own is a realm's 4-1 boss (<c>BossTable.ForWorld</c>) or a zone-6 gate's or core's.</summary>
    public static BossDef BossOf(TestSetup s)
    {
        if (s.EffectiveGoal != MissionType.Boss || s.BossId == TestSetup.BossPlaceholder) return null;
        if (BossTable.TryGet(s.BossId, out BossDef named)) return named;
        if (s.InZone6)
        {
            Zone6VariantDef variant = Zone6Table.Variant(s.Zone6Variant);
            string id = s.Zone6Gate >= 6 ? variant?.FinalBossId : variant?.MiniBossIds[Math.Clamp(s.Zone6Gate, 1, 5) - 1];
            return BossTable.TryGet(id ?? "", out BossDef zone6) ? zone6 : null;
        }
        return s.Level == 4 ? BossTable.ForWorld(s.World) : null;
    }

    /// <summary>A world's name for a player: its primary realm's ("Vanilla Kingdom", "Kingdom of Horror").</summary>
    public static string WorldName(string abbr)
    {
        if (TileSets.ForWorldAbbr(abbr) is { } set && TileSets.TryGet(set, out TileSets.Info info) && !string.IsNullOrEmpty(info.DisplayName))
        {
            int cut = info.DisplayName.IndexOf(" · ", StringComparison.Ordinal);
            return cut > 0 ? info.DisplayName.Substring(0, cut) : info.DisplayName;
        }
        return WorldDef.ByAbbr(abbr)?.Name ?? abbr ?? "";
    }

    private static string OpponentOf(TestSetup s)
    {
        if (s.EffectiveGoal == MissionType.Boss) return BossOf(s)?.DisplayName ?? "the placeholder boss";
        int level = s.EffectiveLevel;
        return s.Goal switch
        {
            MissionType.Protect => $"the foes, guarding a core for {MissionTable.ProtectDuration(level):0} s",
            MissionType.Destroy => $"the foes, breaking {MissionTable.DestroyObjectives(level)} objectives",
            MissionType.Slaughter => $"{MissionTable.SlaughterWaves(level)} waves of foes",
            _ => $"the foes, collecting {MissionTable.CollectionCores(level)} wonder cores",
        };
    }

    private static string WhereOf(TestSetup s, IReadOnlyDictionary<string, CombatMapSelection> maps)
    {
        string map = s.MapMode switch
        {
            TestMapMode.Legacy => "the legacy arena",
            TestMapMode.Picked => maps != null && maps.TryGetValue(s.MapId ?? "", out CombatMapSelection picked)
                ? picked.Document.Name
                : RunState.FindPlayableMap(s.MapId)?.Document?.Name ?? $"'{s.MapId}' (not found)",
            _ => DealtName(s),
        };
        if (!s.InZone6) return $"{map} ({WorldName(s.World)})";
        string variant = Zone6Table.Variant(s.Zone6Variant)?.Name ?? "zone 6";
        return $"{map} — zone 6, {variant}, " + (s.Zone6Gate >= 6 ? "the core" : $"gate {Math.Clamp(s.Zone6Gate, 1, 5)}");
    }

    private static string DealtName(TestSetup s)
    {
        MapNode node = RunState.TestNodeFor(s);
        CombatMapSelection dealt = RunState.DealCombatMap(s.Seed, node, WorldDef.PoolAbbrs(), Zone6Table.Variant(s.Zone6Variant), node.Mission, node.Terrain);
        return dealt?.Document?.Name ?? "the legacy arena";
    }

    private static string JoinAnd(List<string> words) => words.Count switch
    {
        0 => "",
        1 => words[0],
        _ => string.Join(", ", words.GetRange(0, words.Count - 1)) + " and " + words[^1],
    };
}
