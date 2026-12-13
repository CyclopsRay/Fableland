using System;
using System.Collections.Generic;
using Fableland.Run;

namespace Fableland.Testing;

/// <summary>Where a test fight is: an outer realm's node, or zone 6 (a gate or the core).</summary>
public enum TestPlace { Outer, Zone6 }

/// <summary>Which map a test fight is on: the one a run would deal the place, one picked by id,
/// or the legacy arena (what a node gets when no map matches it).</summary>
public enum TestMapMode { Dealt, Picked, Legacy }

/// <summary>One fighter of a test team: who, and the run state it enters the fight with
/// (<see cref="ProtagonistState"/>, Docs/TestingMode.gdd §3.3).</summary>
public sealed class TestFighter
{
    public string Id { get; set; } = "";
    /// <summary>1–100: the share of max HP the fight starts with.</summary>
    public float HpPercent { get; set; } = 100f;
    public int BonusAtk { get; set; }
    public int BonusDef { get; set; }
    /// <summary>Max-HP bonus in percentage points (Rests, the Weird Mushroom).</summary>
    public int MaxHpPoints { get; set; }
    /// <summary>0–100: how full this fighter's own ult ring is.</summary>
    public float UltPercent { get; set; }
    /// <summary>The held wonder item's id, or "" for none.</summary>
    public string HeldItemId { get; set; } = "";
    public float HeldItemSecondsLeft { get; set; }
    public int HeldItemDaysLeft { get; set; }
    /// <summary>Today's Weird Mushroom effect: "" or a <c>MushroomOutcome</c> name (Frail,
    /// Swapped, Fleet, Springy).</summary>
    public string Mushroom { get; set; } = "";
    public float ShiftCdLeft { get; set; }
    public float ESkillCdLeft { get; set; }

    public TestFighter Clone() => (TestFighter)MemberwiseClone();
}

/// <summary>One item in the test run's backpack.</summary>
public sealed class TestBackpackItem
{
    public string Id { get; set; } = "";
    /// <summary>Enchanted with Possession by the Blessing of Shieldon: its passive works from the
    /// backpack (ITEMS.gdd §4.4).</summary>
    public bool Enchanted { get; set; }

    public TestBackpackItem Clone() => (TestBackpackItem)MemberwiseClone();
}

/// <summary>
/// Everything a Testing-mode fight is set up with (Docs/TestingMode.gdd §3): the place and the
/// goal, the rules of the place, the team, and the run around the fight. Pure data — no Godot —
/// so a setup can be saved as a preset, compared and checked headless. <see cref="RunState"/>
/// turns it into a sandbox run and the run's own handshake (§5.2).
/// Properties, never fields: System.Text.Json ignores fields (KNOWLEDGE v0.6.7).
/// </summary>
public sealed class TestSetup
{
    public const int CurrentVersion = 1;
    /// <summary>The owner, 2026-11-30: "the team build can be increased at most 5".</summary>
    public const int MaxTeam = 5;
    public const int MaxDay = 45;
    /// <summary><see cref="BossId"/>: the place's own boss — what a run deals there (a realm's
    /// 4-1, a zone-6 gate or the core), or none.</summary>
    public const string BossAuto = "";
    /// <summary><see cref="BossId"/>: no table boss — a Boss goal fields the placeholder.</summary>
    public const string BossPlaceholder = "placeholder";
    /// <summary><see cref="Law"/>: the world's own law (what a run gets).</summary>
    public const string LawFromWorld = "";
    /// <summary><see cref="Law"/>: no law, whatever the world.</summary>
    public const string LawNone = "none";
    public const string DefaultSeed = "TEST0001";
    /// <summary>What <see cref="TestFighter.Mushroom"/> may hold: none, or a <c>MushroomOutcome</c>
    /// a test can give (the editor's dropdown, in this order).</summary>
    public static readonly string[] Mushrooms = { "", "Frail", "Swapped", "Fleet", "Springy" };

    public int Version { get; set; } = CurrentVersion;
    /// <summary>The preset's name ("" for the last fight and unsaved setups).</summary>
    public string Name { get; set; } = "";

    // ── The place and the goal (§3.1) ────────────────────────────────────────────────
    public TestPlace Place { get; set; } = TestPlace.Outer;
    /// <summary>World abbreviation of an outer fight (<c>WorldDef.Pool</c>).</summary>
    public string World { get; set; } = "VK";
    /// <summary>Node level 1–6 of an outer fight (zone 6's is its gate's: 5, or 6 at the core).</summary>
    public int Level { get; set; } = 1;
    public string Band { get; set; } = "sea-level";
    public MissionType Goal { get; set; } = MissionType.Collection;
    /// <summary><see cref="BossAuto"/>, <see cref="BossPlaceholder"/> or a <c>BossTable</c> id.</summary>
    public string BossId { get; set; } = BossAuto;
    public TestMapMode MapMode { get; set; } = TestMapMode.Dealt;
    /// <summary>The picked map's id (shipped or the player's own) when <see cref="MapMode"/> is Picked.</summary>
    public string MapId { get; set; } = "";
    /// <summary>An outer fight drawn as the VOID left it (zone 6 always is, as in a run).</summary>
    public bool VoidDrawn { get; set; }

    // ── The rules of the place (§3.2) ───────────────────────────────────────────────
    /// <summary><see cref="LawFromWorld"/>, <see cref="LawNone"/> or a <c>RealmLawTable</c> id.</summary>
    public string Law { get; set; } = LawFromWorld;
    public string Zone6Variant { get; set; } = "void_frontier";
    /// <summary>1–5: a gate (its mini-boss); 6: the core (the final boss).</summary>
    public int Zone6Gate { get; set; } = 1;
    public float Gravity { get; set; } = 1f;
    /// <summary>Poison id → stacks 0–3 sealed in you (Avīci).</summary>
    public Dictionary<string, int> Seals { get; set; } = new();
    /// <summary>Poison ids whose powers are sealed in Māra.</summary>
    public List<string> MaraSealed { get; set; } = new();

    // ── Around the fight (§3.4) ──────────────────────────────────────────────────────
    public int Day { get; set; } = 1;
    /// <summary>0 = what a run gives (the day's; zone 6: 7 at a gate, 8 at the core); 1–8 forces it.</summary>
    public int FoeLevel { get; set; }
    public string Seed { get; set; } = DefaultSeed;
    /// <summary>"" = derived (<c>TEST-&lt;world&gt;-&lt;level&gt;</c>, zone 6's own <c>XX-5-k</c> /
    /// <c>XX-6-1</c>). A fight remembered from a run keeps its node's id, so the arena draws
    /// the same way.</summary>
    public string NodeId { get; set; } = "";

    // ── The team (§3.3) ──────────────────────────────────────────────────────────────
    public List<TestFighter> Team { get; set; } = new();
    /// <summary>Index into <see cref="Team"/> of the fighter who opens the fight.</summary>
    public int Opener { get; set; }
    public List<TestBackpackItem> Backpack { get; set; } = new();

    public static TestSetup Default() => new()
    {
        Team = new List<TestFighter> { new() { Id = "Pomegraknight" } },
    };

    public bool InZone6 => Place == TestPlace.Zone6;

    /// <summary>The node level the fight is fought at.</summary>
    public int EffectiveLevel => InZone6 ? (Zone6Gate >= 6 ? 6 : 5) : Level;

    /// <summary>The goal the fight is fought as: zone 6 is always a boss's.</summary>
    public MissionType EffectiveGoal => InZone6 ? MissionType.Boss : Goal;

    /// <summary>The node id the fight uses (see <see cref="NodeId"/>). Zone 6 always uses its gate's
    /// own id: the id is what makes a node a gate (<c>Zone6Table.MiniBossSlot</c>).</summary>
    public string EffectiveNodeId => InZone6 ? (Zone6Gate >= 6 ? "XX-6-1" : $"XX-5-{Math.Clamp(Zone6Gate, 1, 5)}")
        : !string.IsNullOrWhiteSpace(NodeId) ? NodeId.Trim()
        : $"TEST-{World}-{Level}";

    public TestSetup Clone()
    {
        var copy = (TestSetup)MemberwiseClone();
        copy.Seals = new Dictionary<string, int>(Seals ?? new Dictionary<string, int>());
        copy.MaraSealed = new List<string>(MaraSealed ?? new List<string>());
        copy.Team = (Team ?? new List<TestFighter>()).ConvertAll(f => f?.Clone() ?? new TestFighter());
        copy.Backpack = (Backpack ?? new List<TestBackpackItem>()).ConvertAll(i => i?.Clone() ?? new TestBackpackItem());
        return copy;
    }

    /// <summary>Puts every value back in its range (a hand-edited or an older preset): never an
    /// error, always a setup that can be shown.</summary>
    public void Clamp()
    {
        Seals ??= new Dictionary<string, int>();
        MaraSealed ??= new List<string>();
        Team ??= new List<TestFighter>();
        Backpack ??= new List<TestBackpackItem>();
        World = string.IsNullOrWhiteSpace(World) ? "VK" : World.Trim();
        Band = string.IsNullOrWhiteSpace(Band) ? "sea-level" : Band.Trim();
        Level = Math.Clamp(Level, 1, 6);
        Zone6Gate = Math.Clamp(Zone6Gate, 1, 6);
        Gravity = Math.Clamp(float.IsFinite(Gravity) ? Gravity : 1f, 0.25f, 2f);
        Day = Math.Clamp(Day, 1, MaxDay);
        FoeLevel = Math.Clamp(FoeLevel, 0, 8);
        Seed = string.IsNullOrWhiteSpace(Seed) ? DefaultSeed : Seed.Trim().ToUpperInvariant();
        BossId ??= BossAuto;
        MapId ??= "";
        Law ??= LawFromWorld;
        NodeId ??= "";
        Zone6Variant ??= "";
        var keys = new List<string>(Seals.Keys);
        foreach (string key in keys) Seals[key] = Math.Clamp(Seals[key], 0, 3);

        Team.RemoveAll(f => f == null);
        if (Team.Count > MaxTeam) Team.RemoveRange(MaxTeam, Team.Count - MaxTeam);
        foreach (TestFighter f in Team)
        {
            f.Id ??= "";
            f.HeldItemId ??= "";
            f.Mushroom ??= "";
            f.HpPercent = Math.Clamp(float.IsFinite(f.HpPercent) ? f.HpPercent : 100f, 1f, 100f);
            f.UltPercent = Math.Clamp(float.IsFinite(f.UltPercent) ? f.UltPercent : 0f, 0f, 100f);
            f.MaxHpPoints = Math.Clamp(f.MaxHpPoints, -90, 1000);
            f.BonusAtk = Math.Clamp(f.BonusAtk, 0, 9999);
            f.BonusDef = Math.Clamp(f.BonusDef, 0, 9999);
            f.HeldItemSecondsLeft = Math.Max(0f, float.IsFinite(f.HeldItemSecondsLeft) ? f.HeldItemSecondsLeft : 0f);
            f.HeldItemDaysLeft = Math.Max(0, f.HeldItemDaysLeft);
            f.ShiftCdLeft = Math.Max(0f, float.IsFinite(f.ShiftCdLeft) ? f.ShiftCdLeft : 0f);
            f.ESkillCdLeft = Math.Max(0f, float.IsFinite(f.ESkillCdLeft) ? f.ESkillCdLeft : 0f);
        }
        Backpack.RemoveAll(i => i == null || string.IsNullOrWhiteSpace(i.Id));
        Opener = Math.Clamp(Opener, 0, Math.Max(0, Team.Count - 1));
    }

    /// <summary>The fighters that will actually fight, in order: named, each once.</summary>
    public List<TestFighter> Fielded()
    {
        var fielded = new List<TestFighter>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (TestFighter f in Team ?? new List<TestFighter>())
            if (f != null && !string.IsNullOrWhiteSpace(f.Id) && seen.Add(f.Id) && fielded.Count < MaxTeam) fielded.Add(f);
        return fielded;
    }

    /// <summary>Why this setup cannot be fought, or null when it can. Everything else is a note,
    /// never a refusal (§4.3).</summary>
    public string Refusal()
    {
        if (Fielded().Count == 0) return "The team is empty: pick at least one fighter.";
        return null;
    }
}
