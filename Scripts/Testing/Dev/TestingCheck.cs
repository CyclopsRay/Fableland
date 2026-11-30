namespace Fableland.Testing.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Debug;
using Fableland.Map;
using Fableland.MapCreation.Runtime;
using Fableland.Missions;
using Fableland.Run;

/// <summary>
/// Headless check of Testing mode (Docs/TestingMode.gdd §9, 40-QA.md §2):
///
///     Godot --headless --path . res://Scenes/Testing/TestingCheck.tscn      # exit 0 = clean
///
/// 1. The setup as data: defaults, ranges, a team of five, zone 6's node ids, presets saved,
///    listed, read back and deleted.
/// 2. The entry: TEST appears under DBG, opens the setup from the title screen, reads SETUP in a
///    test fight, and refuses on a run's map.
/// 3. Real fights through the run's own handshake: BOSS PumpKing at the Kingdom of Horror's 4-1
///    with Sifu Pangda alone; an Avīci gate with seals in you, Māra weakened and a team of three;
///    a picked map of another world with a forced law, a forced foe level, five fighters and a
///    backpack possession; every way out — Finish the Day after a win and after a gate lost, a
///    fall, a boss timer, the final boss, Save &amp; Quit, SETUP — lands on the setup, unchanged,
///    with no adventure left.
/// 4. The saves: the slot folder is byte-for-byte and time-for-time what it was.
/// 5. The last fight: a real run's fight is what Testing opens on next.
///
/// Slots and Testing's files go to a scratch folder; only shipped maps are dealt. With
/// <c>-- --shots=/abs/dir</c> in a window it also photographs the setup screen.
/// </summary>
public partial class TestingCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;
    private string _shots = "";
    private const int SpeedUp = 4;

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    public override void _Ready() => CallDeferred(MethodName.Begin);

    private async void Begin()
    {
        GetTree().CurrentScene = null;   // live through every scene change below
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=", StringComparison.Ordinal)) _shots = arg.Substring("--shots=".Length).Trim('"');

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        string scratch = Path.Combine(Path.GetTempPath(), "fableland-testing-" + Guid.NewGuid().ToString("N"));
        string saves = Path.Combine(scratch, "saves");
        string savesBefore = SaveGameService.DirectoryOverride;
        try
        {
            Directory.CreateDirectory(saves);
            SaveGameService.DirectoryOverride = saves;                       // never the player's own slots
            TestSetupStore.DirectoryOverride = Path.Combine(scratch, "testing");
            CombatMapCatalog.UserMapsEnabled = false;                          // never the player's own maps
            // The player's run, saved in slot 2 and still held in memory, as after Save & Quit:
            // no test fight may write, move or delete its file.
            Expect(RunState.Instance.StartNewRunInSlot(1, "PLAYERRUN", out string startError), "the player's run could not start: " + startError);
            File.SetLastWriteTimeUtc(Path.Combine(saves, "slot_2.json"), new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));
            Dictionary<string, (long, DateTime)> before = Snapshot(saves);

            CheckTheSetupAsData();
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(2);
            await CheckTheEntry();
            await FightBossWithOneProtagonist();
            await FightAviciGate();
            await FightPickedMapWithFive();
            await FallInAFight();
            await RunOutTheBossTimer();
            await BeatTheFinalBoss();
            await LeaveTheScreen();
            Expect(SameFiles(before, Snapshot(saves)), "the slot folder changed during the test fights");
            await RememberARunsFight();
        }
        catch (Exception e)
        {
            _problems.Add("the check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            SaveGameService.DirectoryOverride = savesBefore;
            TestSetupStore.DirectoryOverride = null;
            CombatMapCatalog.UserMapsEnabled = true;
            try { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); }
            catch { /* a leftover scratch folder in the temp directory is harmless */ }
        }

        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"TestingCheck: OK ({_checks} checks)"
            : $"TestingCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ── 1. The setup as data ─────────────────────────────────────────────────────────

    private void CheckTheSetupAsData()
    {
        TestSetup d = TestSetup.Default();
        Expect(d.Refusal() == null && d.Fielded().Count == 1 && d.Fielded()[0].Id == "Pomegraknight",
            "the default setup is not Pomegraknight alone, ready to fight");
        Expect(new TestSetup().Refusal() != null, "an empty team must be refused");

        var wild = new TestSetup { Level = 9, Day = 99, FoeLevel = 12, Gravity = 9f, Zone6Gate = 0, Seed = " abc " };
        for (int i = 0; i < 7; i++) wild.Team.Add(new TestFighter { Id = "Pomegraknight", HpPercent = 400f, UltPercent = -3f });
        wild.Seals["anger"] = 9;
        wild.Clamp();
        Expect(wild.Level == 6 && wild.Day == TestSetup.MaxDay && wild.FoeLevel == 8 && wild.Gravity == 2f && wild.Zone6Gate == 1
               && wild.Seed == "ABC" && wild.Team.Count == TestSetup.MaxTeam && wild.Team[0].HpPercent == 100f
               && wild.Team[0].UltPercent == 0f && wild.Seals["anger"] == 3,
            "Clamp did not put every value back in its range");
        Expect(wild.Fielded().Count == 1, "a fighter in two slots must fight once");

        var five = new TestSetup();
        foreach ((string id, _) in ProtagonistRoster.Entries) five.Team.Add(new TestFighter { Id = id });
        Expect(five.Fielded().Count == 5 && TestSetup.MaxTeam == 5 && RunState.MaxPartyCap == 5,
            "a test team must hold all five (the owner: at most 5)");

        var gate = new TestSetup { Place = TestPlace.Zone6, Zone6Gate = 3, NodeId = "KH-2-1" };
        MapNode gateNode = RunState.TestNodeFor(gate);
        Expect(gateNode.Id == "XX-5-3" && gateNode.WorldIndex == -1 && RunState.Zone6RoleOf(gateNode) == Zone6Role.MiniBoss,
            $"a zone-6 gate's node is {gateNode.Id} (role {RunState.Zone6RoleOf(gateNode)}); it must be XX-5-3, a mini-boss's");
        var core = new TestSetup { Place = TestPlace.Zone6, Zone6Gate = 6 };
        Expect(RunState.Zone6RoleOf(RunState.TestNodeFor(core)) == Zone6Role.Final, "the core's node must be the final boss's");
        var home = new TestSetup { World = MapGenerator.PomegraknightHome, Level = 4, Goal = MissionType.Boss };
        MapNode capital = RunState.TestNodeFor(home);
        Expect(capital.WorldIndex == 0 && capital.Kind == NodeKind.Boss && capital.Id == "TEST-VK-4",
            "the home world's 4-1 must be a boss node of world index 0, as in a run");

        // Presets: saved, listed, read back as they were, deleted.
        TestSetup preset = BossSetup();
        Expect(TestSetupStore.SavePreset("PumpKing vs Sifu", preset, out string error), "a preset could not be saved: " + error);
        Expect(TestSetupStore.PresetNames().Contains("PumpKing vs Sifu"), "a saved preset is not listed");
        TestSetup loaded = TestSetupStore.LoadPreset("PumpKing vs Sifu");
        TestSetup named = preset.Clone();
        named.Name = "PumpKing vs Sifu";
        Expect(loaded != null && SameSetup(loaded, named), "a preset did not read back as it was saved");
        Expect(!TestSetupStore.SavePreset("  ", preset, out _), "a preset with no name must be refused");
        Expect(TestSetupStore.DeletePreset("PumpKing vs Sifu") && !TestSetupStore.PresetNames().Contains("PumpKing vs Sifu"),
            "a deleted preset is still listed");
    }

    // ── 2. The entry: TEST under DBG ─────────────────────────────────────────────────

    private async Task CheckTheEntry()
    {
        GetTree().ChangeSceneToFile("res://Scenes/Menu.tscn");
        await SceneIs<Control>(120, "res://Scenes/Menu.tscn");
        Button test = DebugButton("TEST");
        Expect(test != null && !test.Visible, "TEST must be hidden while DEBUG is off");
        if (DebugManager.Instance != null && !DebugManager.Instance.Enabled) DebugButton("DBG")?.EmitSignal(BaseButton.SignalName.Pressed);
        Expect(DebugManager.Instance?.Enabled == true && test != null && test.Visible, "TEST must show while DEBUG is on");
        test?.EmitSignal(BaseButton.SignalName.Pressed);
        TestingSetupController screen = await Screen();
        Expect(screen != null, "TEST on the title screen did not open Testing");
        Expect(screen?.Setup?.Refusal() == null, "Testing opened on a setup that cannot be fought");
        await Shot("setup_default");
    }

    // ── 3. Real fights ───────────────────────────────────────────────────────────────

    private static TestSetup BossSetup() => new()
    {
        Place = TestPlace.Outer,
        World = "KH",
        Level = 4,
        Goal = MissionType.Boss,
        Day = 12,
        Team = new List<TestFighter> { new() { Id = "Sifu Pangda", UltPercent = 40f } },
    };

    private async Task FightBossWithOneProtagonist()
    {
        const string where = "BOSS PumpKing with Sifu Pangda";
        TestSetup setup = BossSetup();
        await ShowSetup(setup, "setup_boss_sifu");
        await CheckTheScreenShows(setup, "the boss setup on screen");
        GameManager arena = await Fight(where, setup);
        if (arena == null) return;
        RunState run = RunState.Instance;
        Expect(arena.BossId == BossTable.PumpKingId, $"{where}: the boss is '{arena.BossId}'");
        Expect(arena.UsesAuthoredMap && (run.CurrentAdventure?.CombatMapPath ?? "").EndsWith("horror_pumpkings_castle.json", StringComparison.Ordinal),
            $"{where}: dealt '{run.CurrentAdventure?.CombatMapPath}', not PumpKing's Castle");
        Expect(arena.PlayerBody?.Name.ToString() == "Sifu Pangda", $"{where}: the body in play is {arena.PlayerBody?.Name}");
        Expect(arena.FoeLevel == FoeStats.LevelForDay(12), $"{where}: foe level {arena.FoeLevel}, the day's is {FoeStats.LevelForDay(12)}");
        Expect(arena.CurrentMission is BossMission, $"{where}: the mission is {arena.CurrentMission?.GetType().Name}");
        Expect(run.IsSandbox && run.ActiveSaveSlot == -1 && run.PartyCap() == RunState.MaxPartyCap, $"{where}: not a sandbox, or it claimed slot {run.ActiveSaveSlot}");
        Expect(Mathf.IsEqualApprox(arena.PlayerBody?.UltCharge ?? -1f, 0.4f * CharacterController.DefaultMaxUltCharge, 1f),
            $"{where}: the ult ring opened at {arena.PlayerBody?.UltCharge}, the setup said 40 %");
        CharacterController boss = await BossStands();
        Expect(boss != null, $"{where}: the boss never stood");

        arena.CurrentMission.DebugForceComplete();
        for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
        Expect(arena.GoalResolved, $"{where}: the goal never resolved");
        Expect(!GameProgress.Current.HasBeatenBossOf("KH"),
            $"{where}: a test fight's win fed the record that outlives runs (the Kingdom of Horror's page opened)");
        run.EndDay();                              // the HUD's Finish the Day, once confirmed
        TestingSetupController screen = await Screen();
        TestResult result = run.LastTestResult;
        Expect(screen != null && result?.Outcome == TestOutcome.Won, $"{where}: back on the setup? {screen != null}, outcome {result?.Outcome}");
        Expect(result != null && result.Line.Contains("PumpKing joins you"), $"{where}: the result does not say what the run would pay ('{result?.Line}')");
        Expect(screen != null && SameSetup(screen.Setup, setup), $"{where}: the setup did not come back as it was");
        Expect(run.CurrentAdventure == null, $"{where}: an adventure stayed behind");
        await Shot("setup_after_a_win");
    }

    private async Task FightAviciGate()
    {
        const string where = "Avīci gate 2 with three";
        var setup = new TestSetup
        {
            Place = TestPlace.Zone6,
            Zone6Variant = Zone6Table.AviciId,
            Zone6Gate = 2,
            Day = 40,
            Team = new List<TestFighter>
            {
                new() { Id = "Pomegraknight", HeldItemId = "yukais_rope" },
                new() { Id = "Cleopastar", HeldItemId = "fanchens_heart", HpPercent = 70f },
                new() { Id = "Pixolotl" },
            },
            Opener = 1,
            Seals = new Dictionary<string, int> { ["greed"] = 2, ["anger"] = 1 },
            MaraSealed = new List<string> { "greed" },
        };
        await ShowSetup(setup, "setup_avici_gate");
        await CheckTheScreenShows(setup, "the Avīci gate on screen");
        GameManager arena = await Fight(where, setup);
        if (arena == null) return;
        RunState run = RunState.Instance;
        string gateBoss = Zone6Table.Avici.MiniBossIds[1];
        Expect(arena.BossId == gateBoss, $"{where}: the boss is '{arena.BossId}', gate 2's is '{gateBoss}'");
        Expect(arena.Rules.Zone6Role == Zone6Role.MiniBoss && arena.Rules.Zone6VariantId == Zone6Table.AviciId,
            $"{where}: the rules are {arena.Rules.Zone6Role} of '{arena.Rules.Zone6VariantId}'");
        Expect(arena.Rules.SealStacksOf("greed") == 2 && arena.Rules.SealStacksOf("anger") == 1, $"{where}: the seals in you are not the setup's ({arena.Rules.SealLine})");
        Expect(arena.FoeLevel == 7, $"{where}: a gate fights at foe level 7, not {arena.FoeLevel}");
        Expect(arena.PlayerBody?.Name.ToString() == "Cleopastar", $"{where}: the opener is {arena.PlayerBody?.Name}, the setup said Cleopastar");
        Expect(run.CurrentAdventure?.BattleTeam?.Count == 3 && run.CurrentAdventure.VoidTouched, $"{where}: the team or the VOID drawing is wrong");
        Expect(run.FindProtagonist("Pomegraknight")?.HeldItemDefId == "yukais_rope", $"{where}: Pomegraknight does not hold Yukai's Rope");

        CharacterController player = arena.PlayerBody;
        player?.TakeHit(new HitInfo(player.MaxHP * 100f + 1e5f, Vector2.Zero), player.GlobalPosition);
        for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
        Expect(arena.GoalResolved && arena.CurrentMission.Status == MissionStatus.Failed, $"{where}: falling to a gate must lose the fight, not end it");
        run.EndDay();
        TestingSetupController screen = await Screen();
        Expect(run.LastTestResult?.Outcome == TestOutcome.Lost && run.LastTestResult.Line.Length > 0,
            $"{where}: outcome {run.LastTestResult?.Outcome}, line '{run.LastTestResult?.Line}' (the variant's penalty must be said)");
        Expect(screen != null && SameSetup(screen.Setup, setup), $"{where}: the setup did not come back as it was");
    }

    private async Task FightPickedMapWithFive()
    {
        const string where = "a Wulin map in a VK Slaughter, five fighters";
        var setup = new TestSetup
        {
            Place = TestPlace.Outer,
            World = "VK",
            Level = 2,
            Goal = MissionType.Slaughter,
            MapMode = TestMapMode.Picked,
            MapId = "wulin_bamboo_sea_bm",
            Law = "qinggong",
            FoeLevel = 5,
            Day = 3,
            Backpack = new List<TestBackpackItem> { new() { Id = "the_void" }, new() { Id = "dd", Enchanted = true } },
        };
        foreach ((string id, _) in ProtagonistRoster.Entries) setup.Team.Add(new TestFighter { Id = id, Mushroom = id == "Pixolotl" ? "Fleet" : "" });
        await ShowSetup(setup, "setup_five_fighters");
        await CheckTheScreenShows(setup, "five fighters on screen");
        GameManager arena = await Fight(where, setup);
        if (arena == null) return;
        RunState run = RunState.Instance;
        Expect((run.CurrentAdventure?.CombatMapPath ?? "").EndsWith("wulin_bamboo_sea.json", StringComparison.Ordinal),
            $"{where}: the map is '{run.CurrentAdventure?.CombatMapPath}', not the one picked");
        Expect(arena.Rules.LawId == "qinggong" && arena.Rules.LawExtraJumps == 1, $"{where}: the forced law is missing ({arena.Rules.LawLine})");
        Expect(arena.FoeLevel == 5, $"{where}: the forced foe level is {arena.FoeLevel}, not 5");
        Expect(run.CurrentAdventure?.BattleTeam?.Count == 5, $"{where}: the battle team has {run.CurrentAdventure?.BattleTeam?.Count}, not 5");
        Expect(run.PossessionItems(null).Exists(p => p.DefId == "the_void") && run.PossessionItems(null).Exists(p => p.DefId == "dd"),
            $"{where}: the backpack's possessions (THE VOID, an enchanted DD) are not on the team");
        Expect(run.MushroomToday("Pixolotl") == MushroomOutcome.Fleet, $"{where}: Pixolotl's mushroom is {run.MushroomToday("Pixolotl")}");
        Expect(arena.CurrentMission is SlaughterMission, $"{where}: the mission is {arena.CurrentMission?.GetType().Name}");

        // TEST reads SETUP in a test fight, and goes back to the setup.
        Button test = DebugButton("SETUP");
        Expect(test != null, $"{where}: TEST does not read SETUP during a test fight");
        test?.EmitSignal(BaseButton.SignalName.Pressed);
        TestingSetupController screen = await Screen();
        Expect(run.LastTestResult?.Outcome == TestOutcome.Abandoned && screen != null && SameSetup(screen.Setup, setup),
            $"{where}: SETUP did not abandon the fight back to the unchanged setup ({run.LastTestResult?.Outcome})");
    }

    private async Task FallInAFight()
    {
        const string where = "a fall";
        var setup = new TestSetup { World = "SL", Level = 1, Goal = MissionType.Collection, Team = { new TestFighter { Id = "PumpKing" } } };
        GameManager arena = await Fight(where, setup);
        if (arena == null) return;
        CharacterController player = arena.PlayerBody;
        player?.TakeHit(new HitInfo(player.MaxHP * 100f + 1e5f, Vector2.Zero), player.GlobalPosition);
        TestingSetupController screen = await Screen(900);
        Expect(screen != null && RunState.Instance.LastTestResult?.Outcome == TestOutcome.Fell,
            $"{where}: back on the setup? {screen != null}, outcome {RunState.Instance.LastTestResult?.Outcome}");
    }

    private async Task RunOutTheBossTimer()
    {
        const string where = "a boss timer";
        TestSetup setup = BossSetup();
        setup.Team[0].Id = "Pixolotl";
        GameManager arena = await Fight(where, setup);
        if (arena == null) return;
        await BossStands();
        var timer = typeof(BossMission).GetField("_timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Expect(timer != null, $"{where}: BossMission has no _timer to run out");
        timer?.SetValue(arena.CurrentMission, 0.05f);
        TestingSetupController screen = await Screen(900);
        Expect(screen != null && RunState.Instance.LastTestResult?.Outcome == TestOutcome.OutOfTime,
            $"{where}: back on the setup? {screen != null}, outcome {RunState.Instance.LastTestResult?.Outcome}");
    }

    private async Task BeatTheFinalBoss()
    {
        const string where = "the Unwritten";
        var setup = new TestSetup
        {
            Place = TestPlace.Zone6,
            Zone6Variant = Zone6Table.VoidFrontierId,
            Zone6Gate = 6,
            Gravity = 0.64f,
            Team = { new TestFighter { Id = "Cleopastar" } },
        };
        await ShowSetup(setup, "");
        await CheckTheScreenShows(setup, "the core on screen");
        GameManager arena = await Fight(where, setup);
        if (arena == null) return;
        RunState run = RunState.Instance;
        Expect(arena.BossId == Zone6Table.VoidFrontier.FinalBossId && arena.FoeLevel == 8, $"{where}: boss '{arena.BossId}' at foe level {arena.FoeLevel}");
        Expect((run.CurrentAdventure?.CombatMapPath ?? "").EndsWith("starfield_sea_level.json", StringComparison.Ordinal),
            $"{where}: the core's fixed floor was not dealt ('{run.CurrentAdventure?.CombatMapPath}')");
        Expect(Mathf.IsEqualApprox(arena.Rules.Zone6Gravity, 0.64f, 1e-4f), $"{where}: gravity ×{arena.Rules.Zone6Gravity}, the setup said ×0.64");
        await BossStands();
        arena.CurrentMission.DebugForceComplete();
        TestingSetupController screen = await Screen(900);
        Expect(screen != null && run.LastTestResult?.Outcome == TestOutcome.Victory,
            $"{where}: back on the setup? {screen != null}, outcome {run.LastTestResult?.Outcome}");
        await Shot("setup_after_the_final_boss");
    }

    private async Task LeaveTheScreen()
    {
        RunState run = RunState.Instance;
        // Save & Quit from a test fight's pause menu goes back to the setup, saving nothing.
        GameManager arena = await Fight("Save & Quit", BossSetup());
        if (arena != null)
        {
            Expect(run.SaveAndQuit(resumeUnfinishedBattle: true), "Save & Quit in a test fight reported a failure");
            TestingSetupController screen = await Screen();
            Expect(screen != null && run.LastTestResult?.Outcome == TestOutcome.Abandoned, "Save & Quit in a test fight did not go back to the setup");
            // Back: no test run stays behind.
            screen?.Back();
            Expect(await SceneIs<Control>(300, "res://Scenes/Menu.tscn") != null, "Back did not return to the title screen");
        }
        Expect(!run.IsSandbox && run.CurrentAdventure == null && run.Owned.Count == 0 && run.Graph == null && run.ActiveSaveSlot == -1,
            "leaving Testing left a test run behind");
        Expect(run.PartyCap() == 3, "a run's party cap must stay 3 outside a test");
    }

    // ── 5. The last fight of a real run is Testing's default ─────────────────────────

    private async Task RememberARunsFight()
    {
        const string where = "the last fight of a run";
        RunState run = RunState.Instance;
        Expect(run.StartNewRunInSlot(0, "LASTFIGHT", out string error), $"{where}: a run could not start: {error}");
        Expect(!run.IsSandbox, $"{where}: a real run was flagged as a test");
        MapNode node = null;
        foreach (MapNode candidate in run.Graph.Nodes)
            if (candidate.Kind == NodeKind.Combat && candidate.WorldIndex == 0 && candidate.Level == 1) { node = candidate; break; }
        Expect(node != null, $"{where}: no LV1 combat node in the home world");
        if (node == null) return;
        run.BeginAdventure(node.Id);
        GameManager arena = null;
        for (int i = 0; i < 600 && arena == null; i++)
        {
            await Ticks(1);
            if (GetTree().CurrentScene is GameManager current && current.IsNodeReady() && current.CurrentMission != null
                && run.CurrentAdventure?.NodeId == node.Id) arena = current;
        }
        Expect(arena != null, $"{where}: the run's fight never opened");
        TestSetup last = TestSetupStore.LoadLastFight();
        Expect(last != null && last.NodeId == node.Id && last.World == node.Zone && last.Level == node.Level
               && last.Goal == node.Mission && last.Seed == run.Seed && last.Place == TestPlace.Outer,
            $"{where}: Testing did not remember the run's fight ({(last == null ? "nothing" : $"{last.NodeId} {last.World} LV{last.Level} {last.Goal}")})");
        string mapPath = run.CurrentAdventure?.CombatMapPath ?? "";
        Expect(last != null && (mapPath.Length == 0 ? last.MapMode == TestMapMode.Legacy
                                : last.MapMode == TestMapMode.Picked && mapPath.EndsWith(".json", StringComparison.Ordinal)),
            $"{where}: the remembered map is {last?.MapMode} '{last?.MapId}', the fight's is '{mapPath}'");
        Expect(last != null && last.Fielded().Count == run.CurrentAdventure?.BattleTeam?.Count, $"{where}: the remembered team is not the battle team");
        run.SaveAndQuit();
        await SceneIs<Control>(300, "res://Scenes/Menu.tscn");
        GetTree().ChangeSceneToFile(RunState.TestingScenePath);
        TestingSetupController screen = await Screen();
        Expect(screen != null && screen.Setup.NodeId == node.Id, $"{where}: Testing did not open on the run's last fight");
        await Shot("setup_last_fight_of_a_run");
        GetTree().ChangeSceneToFile("res://Scenes/Menu.tscn");
        await Ticks(3);
    }

    /// <summary>The screen shows a setup without changing it: reading every control back gives the
    /// same setup (a control that cannot show a value would silently edit it — KNOWLEDGE v0.10.7).</summary>
    private async Task CheckTheScreenShows(TestSetup setup, string where)
    {
        TestingSetupController screen = await Screen();
        if (screen == null) { Expect(false, $"{where}: the screen did not open"); return; }
        TestSetup shown = screen.ReadBack();
        Expect(SameSetup(shown, setup), $"{where}: the controls cannot hold the setup — read back, it is {JsonSerializer.Serialize(shown, Json)}");
    }

    // ── Helpers ──────────────────────────────────────────────────────────────────────

    /// <summary>Shows a setup on the Testing screen (as coming back from a fight would).</summary>
    private async Task ShowSetup(TestSetup setup, string shot)
    {
        TestingSession.Current = setup.Clone();
        GetTree().ChangeSceneToFile(RunState.TestingScenePath);
        await Screen();
        await Shot(shot);
    }

    /// <summary>FIGHT on a setup, and the arena it opens.</summary>
    private async Task<GameManager> Fight(string where, TestSetup setup)
    {
        RunState run = RunState.Instance;
        TestingSession.Current = setup.Clone();
        Expect(run.BeginTestFight(setup, out string error), $"{where}: FIGHT was refused: {error}");
        if (error != null) return null;
        GameManager arena = null;
        for (int i = 0; i < 600 && arena == null; i++)
        {
            await Ticks(1);
            if (GetTree().CurrentScene is GameManager current && current.IsNodeReady() && current.CurrentMission != null
                && run.CurrentAdventure != null && current != _lastArena) arena = current;
        }
        Expect(arena != null, $"{where}: the fight never opened");
        _lastArena = arena ?? _lastArena;
        return arena;
    }

    private GameManager _lastArena;

    private async Task<TestingSetupController> Screen(int budgetTicks = 600)
    {
        for (int i = 0; i < budgetTicks; i++)
        {
            if (GetTree().CurrentScene is TestingSetupController screen && screen.IsNodeReady() && screen.Setup != null) return screen;
            await Ticks(1);
        }
        return null;
    }

    private async Task<T> SceneIs<T>(int budgetTicks, string path) where T : Node
    {
        for (int i = 0; i < budgetTicks; i++)
        {
            if (GetTree().CurrentScene is T scene && scene.IsNodeReady() && scene.SceneFilePath == path) return scene;
            await Ticks(1);
        }
        return null;
    }

    private async Task<CharacterController> BossStands(int budgetTicks = 900)
    {
        for (int i = 0; i < budgetTicks; i++)
        {
            foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.EnemyGroup))
                if (node is CharacterController { Side: CombatSide.Foe } boss && !boss.IsDefeated) return boss;
            await Ticks(1);
        }
        return null;
    }

    private static Button DebugButton(string text)
    {
        if (DebugManager.Instance == null) return null;
        foreach (Node child in DebugManager.Instance.GetChildren())
            if (child is Button button && button.Text == text) return button;
        return null;
    }

    private async Task Shot(string name)
    {
        if (_shots.Length == 0 || name.Length == 0 || DisplayServer.GetName() == "headless") return;
        for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_shots);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_shots, name + ".png"));
    }

    private static bool SameSetup(TestSetup a, TestSetup b)
    {
        TestSetup x = a.Clone(), y = b.Clone();
        x.Clamp();
        y.Clamp();
        // The screen always shows five slots; empty ones are not fighters.
        x.Team.RemoveAll(f => string.IsNullOrEmpty(f.Id));
        y.Team.RemoveAll(f => string.IsNullOrEmpty(f.Id));
        x.Opener = y.Opener = 0;
        return JsonSerializer.Serialize(x, Json) == JsonSerializer.Serialize(y, Json)
               && Opener(a) == Opener(b);
    }

    private static string Opener(TestSetup s) => s.Opener >= 0 && s.Opener < s.Team.Count ? s.Team[s.Opener].Id : "";

    private static Dictionary<string, (long, DateTime)> Snapshot(string folder)
    {
        var files = new Dictionary<string, (long, DateTime)>();
        foreach (string path in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            files[Path.GetRelativePath(folder, path)] = (new FileInfo(path).Length, File.GetLastWriteTimeUtc(path));
        return files;
    }

    private static bool SameFiles(Dictionary<string, (long, DateTime)> a, Dictionary<string, (long, DateTime)> b)
    {
        if (a.Count != b.Count) return false;
        foreach ((string name, (long, DateTime) stamp) in a)
            if (!b.TryGetValue(name, out var other) || other != stamp) return false;
        return true;
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }
}
