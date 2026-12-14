using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Debug;
using Fableland.Items;
using Fableland.Map;
using Fableland.MapCreation.Runtime;
using Fableland.Testing;

namespace Fableland.Run;

/// <summary>What a Testing fight came to (Docs/TestingMode.gdd §5.4).</summary>
public enum TestOutcome
{
    /// <summary>The goal was achieved; the player pressed Finish the Day.</summary>
    Won,
    /// <summary>The goal failed but the fight did not kill (a timer, a zone-6 gate lost).</summary>
    Lost,
    /// <summary>The last fighter fell — in a run, the run's end.</summary>
    Fell,
    /// <summary>A boss's timer ran out — in a run, the run's end.</summary>
    OutOfTime,
    /// <summary>The final boss fell — in a run, its victory.</summary>
    Victory,
    /// <summary>Left from the pause menu (or the TEST button) before the end.</summary>
    Abandoned,
}

/// <summary>The line the Testing screen shows after a fight, and the setup that was fought.</summary>
public sealed class TestResult
{
    public TestOutcome Outcome { get; init; }
    public float Seconds { get; init; }
    /// <summary>What the run would have paid or changed, and anything a test could not do.</summary>
    public string Line { get; init; } = "";
    public IReadOnlyList<(string Id, float HpPercent)> Team { get; init; } = Array.Empty<(string, float)>();
    public TestSetup Setup { get; init; }

    public string Headline => Outcome switch
    {
        TestOutcome.Won => "WON",
        TestOutcome.Lost => "LOST",
        TestOutcome.Fell => "FELL",
        TestOutcome.OutOfTime => "TIME",
        TestOutcome.Victory => "WON — the run would end in victory",
        _ => "ABANDONED",
    };

    public bool Good => Outcome is TestOutcome.Won or TestOutcome.Victory;

    public string Describe()
    {
        var parts = new List<string> { $"{Headline} in {(int)(Seconds / 60f)}:{(int)(Seconds % 60f):00}" };
        var hp = new List<string>();
        foreach ((string id, float percent) in Team) hp.Add($"{id} {Mathf.RoundToInt(percent)} %");
        if (hp.Count > 0) parts.Add(string.Join(", ", hp));
        if (Line.Length > 0) parts.Add(Line);
        return string.Join(" · ", parts);
    }
}

/// <summary>
/// Testing's sandbox run (Docs/TestingMode.gdd §5): a run built from a <see cref="TestSetup"/>,
/// entered through the run's own handshake builder (<see cref="BuildAdventure"/>), never saved,
/// and every way out of its fight leads back to the setup. The arena cannot tell it from a run.
/// The guards sit where the run's own doors are: <see cref="SaveActiveRun"/> (the one writer),
/// <see cref="EndRun"/> (the one deleter), <see cref="EndDay"/>, <see cref="ReturnToMap"/>,
/// <see cref="SaveAndQuit"/> and <see cref="TryRecoverFromBossFailure"/>.
/// </summary>
public partial class RunState
{
    /// <summary>The practice editor page: every parameter of one fight (Docs/TestingMode.gdd §4); every
    /// way out of a practice fight comes back here.</summary>
    public const string TestingScenePath = "res://Scenes/Testing/TestingSetup.tscn";
    /// <summary>The practice list: what the Practice icon and TEST open (Docs/TestingMode.gdd §5.1).</summary>
    public const string PracticeScenePath = "res://Scenes/Testing/PracticeList.tscn";
    /// <summary>The most fighters a team can ever field (the owner, 2026-11-30): a test may field
    /// them all; a run's cap is <see cref="PartyCap"/>.</summary>
    public const int MaxPartyCap = TestSetup.MaxTeam;

    /// <summary>The setup this run was built from; null in a real run.</summary>
    public TestSetup Sandbox { get; private set; }
    public bool IsSandbox => Sandbox != null;
    /// <summary>What the last Testing fight came to; kept for the setup screen.</summary>
    public TestResult LastTestResult { get; private set; }

    private bool? _testGoalSucceeded;
    private string _testNote = "";
    private ulong _testStartMs;
    private bool _testLeaving;

    /// <summary>
    /// Builds the sandbox run from <paramref name="setup"/> and enters its fight: the arena opens
    /// on the handshake a run's node would give, with the tester's explicit choices written over
    /// it (a picked map, a named boss, a forced law, a foe level). False, with the reason, when
    /// the setup cannot be fought; nothing has changed then.
    /// </summary>
    public bool BeginTestFight(TestSetup setup, out string error)
    {
        if (setup == null) { error = "There is no setup to fight."; return false; }
        TestSetup s = setup.Clone();
        s.Clamp();
        error = s.Refusal();
        if (error != null) return false;
        foreach (TestFighter fighter in s.Fielded())
            if (ProtagonistRoster.GetScene(fighter.Id) == null)
            {
                error = $"'{fighter.Id}' is not a protagonist this build knows.";
                return false;
            }
        CombatMapSelection picked = null;
        if (s.MapMode == TestMapMode.Picked)
        {
            picked = FindPlayableMap(s.MapId);
            if (picked == null)
            {
                error = $"The map '{s.MapId}' is gone or unfinished: pick another, or let the place deal one.";
                return false;
            }
        }

        BuildSandboxRun(s);
        MapNode node = TestNodeFor(s);
        _nodeById[node.Id] = node;          // the fight's node, so its report finds it as in a run
        MarkVisited(node);
        CurrentNodeId = node.Id;
        PreviousNodeId = node.Id;

        AdventureContext adventure = BuildAdventure(node, node.Id, revisitCombat: false);
        ApplyTestChoices(adventure, s, picked);
        CurrentAdventure = adventure;
        Stamina = 0;
        TestSetupStore.SaveLastFight(s);    // Testing's default is the last fight (§6)
        DebugManager.Instance?.LogSystem($"Testing: {adventure.Mission} LV{adventure.NodeLevel} at {node.Id}, boss '{adventure.BossId}', team {string.Join(", ", ActiveBuild)}");

        _testStartMs = Time.GetTicksMsec();
        GetTree().Paused = false;
        GetTree().ChangeSceneToFile("res://Scenes/Arena.tscn");
        return true;
    }

    /// <summary>The TEST button during a test fight: back to the setup, as Save &amp; Quit would.</summary>
    public void AbandonTestFight()
    {
        if (IsSandbox && CurrentAdventure != null) LeaveTestFight(TestOutcome.Abandoned);
    }

    /// <summary>The Testing screen is left: no test run stays behind — no adventure, no slot, no
    /// team (the key-4 page's staged fights refuse while an adventure is set). A real run held in
    /// memory is left alone: only a sandbox is cleared.</summary>
    public void LeaveTesting()
    {
        if (!IsSandbox) return;
        ClearSandbox();
        CurrentAdventure = null;
        Graph = null;
        RebuildNodeIndex();
        Seed = null;
        Rng = null;
        Day = 0;
        Stamina = 0;
        RunFinished = false;
        ActiveSaveSlot = -1;
        Owned.Clear();
        ActiveBuild.Clear();
        ActiveProtagonistIndex = 0;
        Items.Clear();
        Ledger = new ItemLedger();
        Zone6 = new Zone6State();
        VisitedNodeIds.Clear();
        CompletedNodeIds.Clear();
        _worldsSet.Clear();
        LastRewardLine = "";
        LastZone6Note = "";
        DayEndNotes.Clear();
    }

    private void ClearSandbox()
    {
        Sandbox = null;
        _testLeaving = false;
        _testGoalSucceeded = null;
        _testNote = "";
    }

    /// <summary>The node a setup is fought at: an outer realm's (its world, level, band and goal;
    /// the home world's index is 0, as in a run, so its capital pays what a run's would) or zone 6's
    /// own gate or core. Never in any graph. Public so the screen can ask what it would be dealt.</summary>
    public static MapNode TestNodeFor(TestSetup s)
    {
        bool zone6 = s.InZone6;
        int level = s.EffectiveLevel;
        return new MapNode
        {
            Id = s.EffectiveNodeId,
            WorldIndex = zone6 ? -1 : s.World == MapGenerator.PomegraknightHome ? 0 : 1,
            Zone = zone6 ? "XX" : s.World,
            Level = level,
            LevelTag = level.ToString(),
            Kind = zone6 ? (level >= 6 ? NodeKind.Boss : NodeKind.Combat)
                : s.Goal == MissionType.Boss ? NodeKind.Boss : NodeKind.Combat,
            // A gate is dealt a map for an ordinary goal (MapGDD §7), the core its boss arenas.
            Mission = zone6 ? (level >= 6 ? MissionType.Boss : MissionType.Collection) : s.Goal,
            Terrain = s.Band,
        };
    }

    /// <summary>Every map a test can pick, shipped and the player's own (finished ones only).</summary>
    public static CombatMapSelection FindPlayableMap(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        foreach (CombatMapSelection map in CombatMapCatalog.AllPlayable(CombatMapCatalog.UserMapsEnabled))
            if (string.Equals(map.Document?.Id, id.Trim(), StringComparison.Ordinal)) return map;
        return null;
    }

    /// <summary>The run state a setup describes (§3.3, §3.4): what <see cref="NewRun"/> resets,
    /// without an overworld, a save slot or a recruit to start with.</summary>
    private void BuildSandboxRun(TestSetup s)
    {
        ClearSandbox();
        Sandbox = s;
        Seed = s.Seed;
        Rng = new DetRandom(Seed);
        _worldPool = WorldDef.PoolAbbrs();
        Graph = null;
        RebuildNodeIndex();
        Day = s.Day;
        Stamina = MaxStamina;
        InVoid = false;
        RunFinished = false;
        LastEndKind = RunEndKind.Death;
        CurrentAdventure = null;
        _saveTemplate = null;
        _lastDayCheckpoint = null;
        _fightCheckpointFor = null;
        Hearts = 1;            // a test's fight is lost at the first fall, as it always was (NODES §2.2)
        LastHeartNote = "";
        ForgetTheFight();
        ResetStoryAndShip();   // a test tells the gentlest story and has no ship (no overworld)
        ActiveSaveSlot = -1;
        LastZone6Note = "";
        LastRewardLine = "";
        DayEndNotes.Clear();
        LastDayEndSummary = "";
        VisitedNodeIds.Clear();
        CompletedNodeIds.Clear();
        MundaneShelterIds.Clear();
        ResolvedEventIds.Clear();
        _worldsSet.Clear();
        WonderCores = 0;
        Items.Clear();
        _nextItemInstanceOrdinal = 1;
        Ledger = new ItemLedger();
        LastPhantomNote = "";
        NodesTraversed = 0;
        GoalsSucceeded = 0;

        // Zone 6: its variant always; what a run would carry there only for a fight there.
        Zone6 = new Zone6State { VariantId = Zone6Table.Variant(s.Zone6Variant)?.Id ?? Zone6Table.VoidFrontierId };
        if (s.InZone6)
        {
            Zone6.Gravity = Mathf.Clamp(s.Gravity, Zone6Table.GravityMin, Zone6Table.GravityMax);
            foreach ((string poison, int stacks) in s.Seals)
                if (Zone6Table.Poison(poison) is { } def && stacks > 0)
                    Zone6.PlayerSeals[def.Id] = Math.Min(Zone6Table.SealStackCap, stacks);
            foreach (string poison in s.MaraSealed)
                if (Zone6Table.Poison(poison) is { } def) Zone6.MaraSealed.Add(def.Id);
        }

        // The team, in battle order, each with what it carries into the fight.
        Owned.Clear();
        ActiveBuild.Clear();
        foreach (TestFighter f in s.Fielded())
        {
            var p = new ProtagonistState(f.Id)
            {
                HpRatio = f.HpPercent / 100f,
                BonusAtk = f.BonusAtk,
                BonusDef = f.BonusDef,
                MaxHpPercentPoints = f.MaxHpPoints,
                UltCharge = f.UltPercent / 100f * CharacterController.DefaultMaxUltCharge,
                ShiftCdRemaining = f.ShiftCdLeft,
                ESkillCdRemaining = f.ESkillCdLeft,
            };
            if (ItemCatalog.Contains(f.HeldItemId))
            {
                // A real instance, as Team Build holds it: the sandbox's economy is thrown away.
                ItemInstance held = CreateItemInstance(f.HeldItemId);
                p.HeldItemDefId = held.DefId;
                p.HeldItemInstanceId = held.InstanceId;
                p.HeldItemFromBackpack = true;
                p.HeldItemSecondCooldownRemaining = f.HeldItemSecondsLeft;
                p.HeldItemDayCooldownRemaining = f.HeldItemDaysLeft;
            }
            if (Enum.TryParse(f.Mushroom ?? "", true, out MushroomOutcome today)
                && today != MushroomOutcome.None && today != MushroomOutcome.Hearty)
                Ledger.MushroomToday[f.Id] = today;
            Owned.Add(p);
            ActiveBuild.Add(f.Id);
        }
        string opener = s.Opener >= 0 && s.Opener < s.Team.Count ? s.Team[s.Opener]?.Id : null;
        ActiveProtagonistIndex = Math.Max(0, ActiveBuild.IndexOf(opener ?? ""));
        ProtagonistsCollected = Owned.Count;

        foreach (TestBackpackItem item in s.Backpack)
        {
            if (!ItemCatalog.Contains(item.Id)) continue;
            ItemInstance instance = CreateItemInstance(item.Id);
            Items.Add(instance);
            if (item.Enchanted) Ledger.EnchantedPossession.Add(instance.InstanceId);
        }
        ItemsCollected = Items.Count;
    }

    /// <summary>The tester's explicit choices, written over what the run's builder dealt. Each is a
    /// field the arena already reads (§5.2 step 3).</summary>
    private static void ApplyTestChoices(AdventureContext adventure, TestSetup s, CombatMapSelection picked)
    {
        if (s.MapMode == TestMapMode.Legacy)
        {
            adventure.CombatMapPath = "";
            adventure.VoidTouched = false;
        }
        else if (picked != null)
        {
            adventure.CombatMapPath = picked.AbsolutePath;
            adventure.VoidTouched = s.InZone6;      // zone 6 wears every map as the VOID left it
        }
        if (!s.InZone6 && s.VoidDrawn && !string.IsNullOrEmpty(adventure.CombatMapPath)) adventure.VoidTouched = true;

        // A named boss holds a Boss goal; the placeholder is "no table boss".
        if (adventure.Mission == MissionType.Boss)
        {
            if (s.BossId == TestSetup.BossPlaceholder) adventure.BossId = "";
            else if (!string.IsNullOrWhiteSpace(s.BossId) && BossTable.TryGet(s.BossId, out _)) adventure.BossId = s.BossId;
        }

        if (s.Law == TestSetup.LawNone) SetLaw(adventure.Rules, null);
        else if (s.Law != TestSetup.LawFromWorld && FindLaw(s.Law) is { } law) SetLaw(adventure.Rules, law);

        adventure.FoeLevel = s.FoeLevel;
    }

    private static RealmLawDef FindLaw(string id)
    {
        foreach (RealmLawDef row in RealmLawTable.All)
            if (string.Equals(row.Id, id, StringComparison.OrdinalIgnoreCase)) return row;
        return null;
    }

    private static void SetLaw(ArenaRules rules, RealmLawDef law)
    {
        if (rules == null) return;
        rules.LawWorld = law?.WorldAbbr ?? "";
        rules.LawId = law?.Id ?? "";
        rules.LawLine = law?.Line ?? "";
        rules.LawExtraJumps = law?.ExtraJumps ?? 0;
        rules.LawJumpHeightScale = law?.JumpHeightScale ?? 1f;
        rules.LawGravityScale = law?.GravityScale ?? 1f;
        rules.LawMoveSpeedScale = law?.MoveSpeedScale ?? 1f;
        rules.LawAppliesToFoes = law?.AppliesToFoes ?? false;
    }

    // ── Coming back (§5.4) ───────────────────────────────────────────────────────────

    private TestOutcome TestGoalOutcome() => _testGoalSucceeded switch
    {
        true => TestOutcome.Won,
        false => TestOutcome.Lost,
        _ => TestOutcome.Abandoned,
    };

    private static TestOutcome TestOutcomeOf(RunEndKind kind) => kind switch
    {
        RunEndKind.Victory => TestOutcome.Victory,
        RunEndKind.BossTimer => TestOutcome.OutOfTime,
        _ => TestOutcome.Fell,
    };

    private void NoteTwistedRealityInTest()
    {
        if (HasTwistedReality()) _testNote = "TwistedReality would rewind the day here; a test has no day before it";
    }

    /// <summary>The one way out of a test fight: the result is kept, no adventure stays, and the
    /// setup screen opens. Latched — a scene change is deferred, so a second caller in the same
    /// frame must not swap again (KNOWLEDGE v0.5.0).</summary>
    private void LeaveTestFight(TestOutcome outcome)
    {
        if (_testLeaving || Sandbox == null) return;
        _testLeaving = true;
        var team = new List<(string, float)>();
        foreach (string id in CurrentAdventure?.BattleTeam?.MemberIds ?? Array.Empty<string>())
            team.Add((id, (FindProtagonist(id)?.HpRatio ?? 0f) * 100f));
        var said = new List<string>();
        if ((outcome == TestOutcome.Won || outcome == TestOutcome.Victory) && LastRewardLine.Length > 0)
            said.Add("the run would pay: " + LastRewardLine);
        if (LastZone6Note.Length > 0) said.Add(LastZone6Note);
        if (_testNote.Length > 0) said.Add(_testNote);
        LastTestResult = new TestResult
        {
            Outcome = outcome,
            Seconds = (Time.GetTicksMsec() - _testStartMs) / 1000f,
            Line = string.Join(" · ", said),
            Team = team,
            Setup = Sandbox.Clone(),
        };
        DebugManager.Instance?.LogSystem("Testing: " + LastTestResult.Describe());
        CurrentAdventure = null;
        RunFinished = true;
        GetTree().Paused = false;
        GetTree().ChangeSceneToFile(TestingScenePath);
    }

    // ── The last fight of a run (§6): Testing's default ─────────────────────────────

    /// <summary>A debug build remembers each fight a run enters as a setup, so Testing opens on
    /// it. Never in a release build; a failure is a warning, never the run's problem.</summary>
    private void RememberLastFight(AdventureContext adventure, MapNode node)
    {
        if (IsSandbox || adventure == null || !OS.IsDebugBuild()) return;
        try { TestSetupStore.SaveLastFight(TestSetupOf(adventure, node)); }
        catch (Exception e) { GD.PushWarning("[RunState] Testing could not remember this fight: " + e.Message); }
    }

    /// <summary>The setup that fights this adventure again: the same place, map, boss, day, seed and
    /// node (so the arena draws alike), the battle team as it entered, the backpack, zone 6.</summary>
    internal TestSetup TestSetupOf(AdventureContext adventure, MapNode node)
    {
        bool zone6 = node != null && node.WorldIndex == -1;
        string mapId = string.IsNullOrEmpty(adventure.CombatMapPath) ? ""
            : CombatMapCatalog.LoadDocument(adventure.CombatMapPath)?.Id ?? "";
        var s = new TestSetup
        {
            Place = zone6 ? TestPlace.Zone6 : TestPlace.Outer,
            World = zone6 || node == null ? MapGenerator.PomegraknightHome : node.Zone,
            Level = Math.Clamp(adventure.NodeLevel, 1, 6),
            Band = string.IsNullOrWhiteSpace(adventure.Terrain) ? "sea-level" : adventure.Terrain,
            Goal = adventure.Mission,
            BossId = string.IsNullOrEmpty(adventure.BossId) ? TestSetup.BossAuto : adventure.BossId,
            MapMode = string.IsNullOrEmpty(adventure.CombatMapPath) ? TestMapMode.Legacy
                : mapId.Length > 0 ? TestMapMode.Picked : TestMapMode.Dealt,
            MapId = mapId,
            VoidDrawn = !zone6 && adventure.VoidTouched,
            Zone6Variant = Zone6.VariantId,
            Zone6Gate = !zone6 ? 1 : node.Level >= 6 ? 6 : Zone6Table.MiniBossSlot(node.Id) + 1,
            Gravity = Zone6.Gravity,
            Day = adventure.Day,
            Seed = Seed ?? TestSetup.DefaultSeed,
            NodeId = zone6 ? "" : adventure.NodeId ?? "",
        };
        foreach ((string poison, int stacks) in Zone6.PlayerSeals) s.Seals[poison] = stacks;
        s.MaraSealed.AddRange(Zone6.MaraSealed);

        BattleTeamSnapshot team = adventure.BattleTeam;
        foreach (string id in team?.MemberIds ?? Array.Empty<string>())
        {
            ProtagonistState p = FindProtagonist(id);
            if (p == null) continue;
            MushroomOutcome today = MushroomToday(id);
            s.Team.Add(new TestFighter
            {
                Id = id,
                HpPercent = p.HpRatio * 100f,
                BonusAtk = p.BonusAtk,
                BonusDef = p.BonusDef,
                MaxHpPoints = Mathf.RoundToInt(p.MaxHpPercentPoints + p.SpiritMaxHpPoints),   // a test's sheet holds whole points
                UltPercent = p.UltCharge / CharacterController.DefaultMaxUltCharge * 100f,
                HeldItemId = p.HeldItemDefId ?? "",
                HeldItemSecondsLeft = p.HeldItemSecondCooldownRemaining,
                HeldItemDaysLeft = p.HeldItemDayCooldownRemaining,
                Mushroom = today == MushroomOutcome.None ? "" : today.ToString(),
                ShiftCdLeft = p.ShiftCdRemaining,
                ESkillCdLeft = p.ESkillCdRemaining,
            });
        }
        s.Opener = team?.InitialIndex ?? 0;
        foreach (ItemInstance item in Items)
            s.Backpack.Add(new TestBackpackItem { Id = item.DefId, Enchanted = Ledger.EnchantedPossession.Contains(item.InstanceId) });
        s.Clamp();
        return s;
    }
}
