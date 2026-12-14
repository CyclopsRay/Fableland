namespace Fableland.Testing.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Data.DictionaryData;
using Fableland.Debug;
using Fableland.Map;
using Fableland.MapCreation.Runtime;
using Fableland.Missions;
using Fableland.Run;
using Fableland.UI;

/// <summary>
/// Headless check of Testing mode (Docs/TestingMode.gdd §9, 40-QA.md §2):
///
///     Godot --headless --path . res://Scenes/Testing/TestingCheck.tscn      # exit 0 = clean
///
/// 1. The setup as data: defaults, ranges, a team of five, zone 6's node ids, presets saved,
///    listed, read back and deleted.
/// 2. The entry: the title page's Practice icon and TEST under DBG open the practice list (TEST does
///    nothing on it), TEST reads SETUP in a test fight.
/// 2b. The practice list (the owner, 2026-12-13): every shipped battle loads strictly and could be met
///    in a run; the rows and their order (shipped, the player's own, the last fight, a new battle), each
///    with its name, its line and its faces; it fits 1152 × 648 and scrolls; Edit opens each battle
///    unchanged in the editor page, whose Back returns to the list; an edited shipped battle is saved as
///    the player's own and its file is never written; Fight plays every shipped battle for real, and
///    back from the fight the editor page shows it; the list's Back returns to the title page.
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
            await GoalMarksInEachFight();
            await LeaveTheScreen();
            await CheckThePracticeList();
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
        Control menu = await SceneIs<Control>(120, "res://Scenes/Menu.tscn");
        // The title page's Practice icon, its own action (MainPageCheck counts the click through a seam):
        // the practice list, not the editor page (the owner, 2026-12-13).
        Button icon = menu?.GetNodeOrNull<Button>("Chrome/Icons/PracticeButton");
        Expect(icon != null, "the title page has no Practice icon");
        icon?.EmitSignal(BaseButton.SignalName.Pressed);
        PracticeListController list = await List();
        Expect(list != null, "the Practice icon did not open the practice list");
        if (list != null)
        {
            Expect(list.Rows.Count > 0 && AllCanFight(list), "the practice list opened on a battle that cannot be fought");
            await Shot("practice_list_first_visit");
            list.BackButton.EmitSignal(BaseButton.SignalName.Pressed);
            Expect(await SceneIs<Control>(300, "res://Scenes/Menu.tscn") != null, "Back from the practice list did not return to the title page");
        }

        Button test = DebugButton("TEST");
        Expect(test != null && !test.Visible, "TEST must be hidden while DEBUG is off");
        if (DebugManager.Instance != null && !DebugManager.Instance.Enabled) DebugButton("DBG")?.EmitSignal(BaseButton.SignalName.Pressed);
        Expect(DebugManager.Instance?.Enabled == true && test != null && test.Visible, "TEST must show while DEBUG is on");
        test?.EmitSignal(BaseButton.SignalName.Pressed);
        list = await List();
        Expect(list != null, "TEST under DBG on the title screen did not open the practice list");
        // On the practice pages TEST does nothing: the list stays where it is.
        test?.EmitSignal(BaseButton.SignalName.Pressed);
        await Ticks(4);
        Expect(list != null && GetTree().CurrentScene == list && !list.IsQueuedForDeletion(), "TEST pressed on the practice list left it");
    }

    private static bool AllCanFight(PracticeListController list)
    {
        foreach (PracticeListController.Row row in list.Rows)
            if (row.Battle.Setup?.Refusal() != null) return false;
        return true;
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

    /// <summary>
    /// Each kind of fight says where its goal is (<see cref="Mission.CollectGoalMarks"/>), and the arena hands
    /// the HUD those marks for its pointers at the screen's edge (Docs/HUD.gdd §7): a Collection's cores, a
    /// Protect's core, a Destroy's objectives, the last foes of a Slaughter wave. The marks are the things
    /// themselves (found here by walking the arena, not by asking the mission); the HUD holds as many, and
    /// draws a pointer for each one that is off the screen and for no other. (The boss's is HudCheck's.)
    /// </summary>
    private async Task GoalMarksInEachFight()
    {
        var marks = new List<GoalMark>();
        foreach (MissionType goal in new[] { MissionType.Collection, MissionType.Protect, MissionType.Destroy, MissionType.Slaughter })
        {
            string where = $"goal marks, {goal}";
            var setup = new TestSetup { World = MapGenerator.PomegraknightHome, Level = 1, Goal = goal, Team = { new TestFighter { Id = "Pomegraknight" } } };
            GameManager arena = await Fight(where, setup);
            if (arena == null) continue;
            Hud hud = arena.GetNodeOrNull<Hud>("Hud");
            GoalPointers pointers = hud?.Pointers;
            Expect(pointers != null, $"{where}: the arena's HUD has no pointers");
            if (pointers == null) continue;
            // During the countdown the mission may already know where its goal is (a core is set down, the
            // objectives stand), but nothing is pointed at: frames pass, and the HUD holds no mark.
            for (int i = 0; i < 6 && !arena.CountdownOver; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            marks.Clear();
            arena.CurrentMission.CollectGoalMarks(marks);
            Expect(!arena.CountdownOver && (goal == MissionType.Slaughter || marks.Count > 0),
                $"{where}: premise — six frames into the fight the countdown still runs ({!arena.CountdownOver}) and the mission knows its goal ({marks.Count} mark(s))");
            Expect(pointers.Targets.Count == 0 && pointers.Shown.Count == 0, $"{where}: the HUD was handed {pointers.Targets.Count} mark(s) before the countdown ended");

            // What this kind of fight is after, found in the arena itself.
            List<Vector2> Things()
            {
                var found = new List<Vector2>();
                if (goal == MissionType.Slaughter)
                {
                    foreach (Node node in GetTree().GetNodesInGroup("foe"))
                        if (node is BaseFoe foe && !foe.IsQueuedForDeletion()) found.Add(foe.GlobalPosition);
                    return found;
                }
                var open = new Stack<Node>();
                open.Push(arena);
                while (open.Count > 0)
                {
                    Node node = open.Pop();
                    if (node.IsQueuedForDeletion()) continue;
                    if ((goal == MissionType.Collection && node is WonderCorePickup)
                        || (goal == MissionType.Protect && node is ProtectCore { IsDestroyed: false })
                        || (goal == MissionType.Destroy && node is DestroyObjective))
                        found.Add(((Node2D)node).GlobalPosition);
                    foreach (Node child in node.GetChildren()) open.Push(child);
                }
                return found;
            }
            GoalMarkKind kind = goal switch
            {
                MissionType.Collection => GoalMarkKind.Core,
                MissionType.Protect => GoalMarkKind.Protect,
                MissionType.Destroy => GoalMarkKind.Target,
                _ => GoalMarkKind.Foe,
            };

            // A wave is marked only by its last few: thin it to that many first, and see none before.
            if (goal == MissionType.Slaughter)
            {
                for (int i = 0; i < 900 && GetTree().GetNodeCountInGroup("foe") <= SlaughterMission.MarkedLastFoes; i++) await Ticks(1);
                marks.Clear();
                arena.CurrentMission.CollectGoalMarks(marks);
                int whole = GetTree().GetNodeCountInGroup("foe");
                Expect(whole > SlaughterMission.MarkedLastFoes && marks.Count == 0 && pointers.Targets.Count == 0,
                    $"{where}: a whole wave of {whole} must not be marked ({marks.Count} mark(s), {pointers.Targets.Count} with the HUD)");
                foreach (Node node in GetTree().GetNodesInGroup("foe"))
                    if (GetTree().GetNodeCountInGroup("foe") > SlaughterMission.MarkedLastFoes) node.Free();
            }

            // The marks are those things, each of its kind; the HUD is handed as many (a frame later).
            bool same = false;
            int handed = -1;
            List<Vector2> things = new();
            for (int i = 0; i < 900 && !same; i++)
            {
                await Ticks(1);
                marks.Clear();
                arena.CurrentMission.CollectGoalMarks(marks);
                things = Things();
                handed = pointers.Targets.Count;
                same = marks.Count > 0 && things.Count >= marks.Count && handed == marks.Count
                    && marks.TrueForAll(mark => mark.Kind == kind && things.Exists(at => at.DistanceTo(mark.Position) < 0.5f));
            }
            int expected = goal switch
            {
                MissionType.Protect => 1,
                MissionType.Destroy => MissionTable.DestroyObjectives(1),
                MissionType.Slaughter => SlaughterMission.MarkedLastFoes,
                _ => marks.Count,                       // cores come and go: as many as lie on the field
            };
            Expect(same && marks.Count == expected && (goal == MissionType.Collection || things.Count == marks.Count),
                $"{where}: {marks.Count} mark(s) for {things.Count} thing(s) on the field, {handed} handed to the HUD; expected {expected}, each a {kind} where its thing is");

            // A pointer for each mark that is off the screen, and for no other.
            var screen = new Rect2(Vector2.Zero, pointers.Size).Grow(GoalPointers.InViewSlack);
            int off = 0;
            foreach (GoalPointers.Target target in pointers.Targets)
                if (!screen.HasPoint(target.Screen)) off++;
            Expect(pointers.Shown.Count == off, $"{where}: {pointers.Shown.Count} pointer(s) for {off} mark(s) off the screen (of {pointers.Targets.Count})");
            if (goal == MissionType.Slaughter && off > 0) await Shot("pointer_slaughter");

            // Far from a goal that stays where it is, it is off the screen and pointed at. (A wave's foes
            // do not stay: they come after the fighter, so theirs is the count above.)
            CharacterController player = arena.PlayerBody;
            if (player != null && marks.Count > 0 && goal != MissionType.Slaughter)
            {
                Vector2 goalAt = marks[0].Position;
                Vector2 far = goalAt + new Vector2(Units.Px(60f), 0f);
                bool pointed = false;
                for (int frame = 0; frame < 60 && !pointed; frame++)
                {
                    player.GlobalPosition = far;          // held there: nothing the fight does moves the premise
                    player.Velocity = Vector2.Zero;
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    foreach (GoalPointers.Pointer pointer in pointers.Shown)
                        if (pointer.Kind == kind && pointer.Toward.X < -0.6f) pointed = true;
                }
                marks.Clear();
                arena.CurrentMission.CollectGoalMarks(marks);
                string seen = "";
                foreach (GoalPointers.Target target in pointers.Targets) seen += $" {target.Kind}@{target.Screen.X:0},{target.Screen.Y:0}";
                if (pointed) await Shot("pointer_" + goal.ToString().ToLowerInvariant());
                Expect(pointed, $"{where}: 60 m to the right of the goal no pointer of its kind points back at it ({pointers.Shown.Count} shown; {marks.Count} mark(s), {GetTree().GetNodeCountInGroup("foe")} foe(s), mission {arena.CurrentMission.Status}, the HUD holds{seen}; the player at {player.GlobalPosition}, the goal was at {goalAt})");
            }
            GD.Print($"  testing  goal marks     {goal}: {marks.Count} {kind} mark(s) where the things are, the HUD handed as many, {off} off the screen pointed at"
                + (goal == MissionType.Slaughter ? "; a whole wave is not marked" : "; far away the goal is pointed back to"));

            RunState.Instance.SaveAndQuit();          // a test fight's Save & Quit abandons it, back to the setup
            Expect(await Screen() != null, $"{where}: leaving the fight did not come back to the setup");
        }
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
            // The menu says what its button does in a practice fight: back to the setup, nothing saved.
            GetViewport().PushInput(new InputEventAction { Action = "pause", Pressed = true });
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            PauseMenu pause = arena.GetNodeOrNull<PauseMenu>("PauseMenu");
            Expect(pause != null && pause.QuitText == GameManager.PracticeQuitText && pause.QuitNote == GameManager.PracticeQuitNote,
                $"a practice fight's pause menu must say what leaving does ('{pause?.QuitText}': '{pause?.QuitNote}')");
            // A run's hearts are not a test's (NODES §2.2, 2026-12-14): one heart on its HUD, and no restart — the setup is it.
            Hud hud = arena.GetNodeOrNull<Hud>("Hud");
            Expect(pause != null && !pause.OffersRestart && hud != null && hud.Lives.Remaining == 1 && hud.Lives.Max == 1 && run.Hearts == 1,
                $"a practice fight must keep one heart and offer no restart (restart offered {pause?.OffersRestart}, hearts {hud?.Lives.Remaining} of {hud?.Lives.Max}, the run's {run.Hearts})");
            await Shot("practice_pause");
            Button leave = null;
            if (pause != null)
                foreach (Node node in pause.FindChildren("*", "Button", true, false))
                    if (node is Button button && button.Text == GameManager.PracticeQuitText) leave = button;
            Expect(leave != null, "a practice fight's pause menu has no button back to the setup");
            leave?.EmitSignal(BaseButton.SignalName.Pressed);
            if (leave == null) { GetTree().Paused = false; run.SaveAndQuit(fightUnfinished: true); }
            TestingSetupController screen = await Screen();
            Expect(screen != null && run.LastTestResult?.Outcome == TestOutcome.Abandoned && !GetTree().Paused, "leaving a test fight by its pause menu did not go back to the setup");
            // Back: to the practice list, and its Back to the title screen; no test run stays behind.
            screen?.Back();
            PracticeListController list = await List();
            Expect(list != null, "Back from the editor page did not return to the practice list");
            list?.Back();
            Expect(await SceneIs<Control>(300, "res://Scenes/Menu.tscn") != null, "Back from the practice list did not return to the title screen");
        }
        Expect(!run.IsSandbox && run.CurrentAdventure == null && run.Owned.Count == 0 && run.Graph == null && run.ActiveSaveSlot == -1,
            "leaving Testing left a test run behind");
        Expect(run.PartyCap() == 3, "a run's party cap must stay 3 outside a test");
    }

    // ── 2b. The practice list (the owner, 2026-12-13) ────────────────────────────────

    /// <summary>
    /// "Instead of directly go to the editor page, now first is a list of preset battles" — with presets
    /// "like the boss fight" and "some reasonable build up, so they can open and edit". Runs after the test
    /// fights, so the last fight is there; two battles of the player's own are saved in the scratch folder.
    /// </summary>
    private async Task CheckThePracticeList()
    {
        const string where = "the practice list";
        RunState run = RunState.Instance;

        // The shipped battles as data: each loads strictly, each could be met in a run, every kind is there.
        var problems = new List<string>();
        List<PracticeBattle> shipped = PracticePresets.Shipped(problems);
        IReadOnlyList<string> files = PracticePresets.ShippedFiles();
        Dictionary<string, CombatMapSelection> maps = PracticePresets.ShippedMaps();
        Expect(problems.Count == 0, $"{where}: a shipped battle does not load strictly — {string.Join(" | ", problems)}");
        Expect(files.Count >= 11 && shipped.Count == files.Count, $"{where}: {shipped.Count} of {files.Count} shipped battle file(s) loaded (11 shipped)");
        foreach (BossDef boss in BossTable.RealmBosses())
            Expect(shipped.Exists(b => !b.Setup.InZone6 && b.Setup.Goal == MissionType.Boss && b.Setup.Level == 4 && b.Setup.World == boss.WorldAbbr
                                       && PracticePresets.BossOf(b.Setup)?.Id == boss.Id),
                $"{where}: no shipped battle against {boss.DisplayName} at {boss.WorldAbbr}'s capital");
        Expect(shipped.Exists(b => b.Setup.InZone6 && b.Setup.Zone6Gate <= 5), $"{where}: no shipped zone-6 gate");
        Expect(shipped.Exists(b => b.Setup.InZone6 && b.Setup.Zone6Gate >= 6), $"{where}: no shipped final boss");
        foreach (MissionType goal in new[] { MissionType.Collection, MissionType.Protect, MissionType.Destroy, MissionType.Slaughter })
            Expect(shipped.Exists(b => !b.Setup.InZone6 && b.Setup.Goal == goal), $"{where}: no shipped {goal} battle");
        foreach (PracticeBattle b in shipped)
            Expect(b.Setup.Refusal() == null && b.Setup.Fielded().Count is >= 1 and <= PracticePresets.RunPartyCap && b.Setup.FoeLevel == 0
                   && b.Setup.MapMode == TestMapMode.Picked,
                $"{where}: '{b.Name}' is not a fight a run could meet (a team of {b.Setup.Fielded().Count}, foe level {b.Setup.FoeLevel}, map {b.Setup.MapMode})");
        // Strict, proven on the text of the first file (BOSS Pomegraknight's): each break of the shape refuses
        // it; the tables refuse unknown ids.
        string text = files.Count > 0 ? ResDataFiles.Instance.ReadText(PracticePresets.Folder + files[0]) ?? "" : "";
        Expect(text.Length > 0 && PracticePresets.ReadStrict(text, new List<string>()) != null, $"{where}: premise — the first shipped file reads");
        foreach ((string broken, string what) in new[]
        {
            (text.Replace("\"HeldItemId\"", "\"HeldItem\""), "an unknown key"),
            (text.Replace("\"HpPercent\": 100", "\"HpPercent\": 140"), "a value out of its range"),
            (text.Replace("\"BossId\": \"boss_pomegraknight\"", "\"BossId\": null"), "a null"),
            (text.Replace("\"Goal\": \"Boss\"", "\"Goal\": 4"), "an enum written as a number"),
            (text.Replace("\"Day\": 7", "\"Day\": 7.5"), "a fraction for a whole number"),
        })
        {
            Expect(broken != text, $"{where}: premise — the break '{what}' changes the first shipped file");
            Expect(PracticePresets.ReadStrict(broken, new List<string>()) == null, $"{where}: a shipped file with {what} was read");
        }
        if (shipped.Count > 0)
        {
            TestSetup unknown = shipped[0].Setup.Clone();
            unknown.Team[0].HeldItemId = "no_such_item";
            unknown.MapId = "no_such_map";
            unknown.Team.Add(new TestFighter { Id = "PumpKing" });
            unknown.Team.Add(new TestFighter { Id = "Pixolotl" });
            unknown.Team.Add(new TestFighter { Id = "Cleopastar" });
            List<string> found = PracticePresets.Problems(unknown, maps);
            Expect(found.Exists(p => p.Contains("no_such_item")) && found.Exists(p => p.Contains("no_such_map")) && found.Exists(p => p.Contains("at most 3")),
                $"{where}: an unknown item, an unknown map or four fighters went unrefused ({string.Join(" | ", found)})");
        }
        // The deal's rule for a map (the editor page's note asks it too): a zone-6 gate an ordinary map, never a
        // boss arena; the Void Frontier's core only its fixed floor; a realm's capital a boss arena.
        if (maps.TryGetValue("vk_sunset_beach", out CombatMapSelection beach) && maps.TryGetValue("wulin_boss_arena_bm", out CombatMapSelection wulinArena)
            && maps.TryGetValue(Zone6Table.VoidFrontier.FinalArenaMapId, out CombatMapSelection floor))
        {
            var gate = new TestSetup { Place = TestPlace.Zone6, Zone6Variant = Zone6Table.VoidFrontierId, Zone6Gate = 2 };
            var core = new TestSetup { Place = TestPlace.Zone6, Zone6Variant = Zone6Table.VoidFrontierId, Zone6Gate = 6 };
            var capital = new TestSetup { World = "BM", Level = 4, Goal = MissionType.Boss };
            Expect(PracticePresets.MapServes(gate, beach.Document) && !PracticePresets.MapServes(gate, wulinArena.Document)
                   && PracticePresets.MapServes(core, floor.Document) && !PracticePresets.MapServes(core, wulinArena.Document) && !PracticePresets.MapServes(core, beach.Document)
                   && PracticePresets.MapServes(capital, wulinArena.Document) && !PracticePresets.MapServes(capital, beach.Document),
                $"{where}: the map rule does not deal as a run deals (a gate an ordinary map, the Void Frontier's core its floor, a capital a boss arena)");
        }
        else Expect(false, $"{where}: premise — Sunset Beach, Wulin's boss arena and the Void Frontier's floor are shipped maps");

        // The player's own battles (two, to see their order) and the last fight (the fights above left one).
        TestSetup zeta = BossSetup();
        zeta.Day = 20;
        var alpha = new TestSetup { World = "TF", Level = 2, Goal = MissionType.Destroy, Team = { new TestFighter { Id = "Pixolotl", BonusAtk = 30 } } };
        Expect(TestSetupStore.SavePreset("Zeta drill", zeta, out string zetaError) && TestSetupStore.SavePreset("Alpha drill", alpha, out _),
            $"{where}: the player's battles could not be saved: {zetaError}");
        TestSetup last = TestSetupStore.LoadLastFight();
        Expect(last != null, $"{where}: premise — the test fights above left a last fight");

        // The list, as the Practice icon opens it.
        string shippedFolder = ProjectSettings.GlobalizePath(PracticePresets.Folder);
        Dictionary<string, (long, DateTime)> shippedBefore = Snapshot(shippedFolder);
        var opening = System.Diagnostics.Stopwatch.StartNew();
        GetTree().ChangeSceneToFile(RunState.PracticeScenePath);
        PracticeListController list = await List();
        Expect(list != null, $"{where}: the list did not open");
        if (list == null) return;
        GD.Print($"  testing  practice list  opened in {opening.ElapsedMilliseconds} ms ({list.Rows.Count} rows; the shipped files read strictly, the maps named)");
        Expect(list.Problems.Count == 0, $"{where}: the list left out shipped battles: {string.Join(" | ", list.Problems)}");

        // Its rows, in order: the shipped battles as their files are named, the player's own by name, the last fight, a new battle.
        var expected = new List<string>();
        foreach (PracticeBattle b in shipped) expected.Add($"Shipped:{b.Name}");
        List<string> mine = TestSetupStore.PresetNames();
        Expect(mine.Count == 2 && mine[0] == "Alpha drill" && mine[1] == "Zeta drill", $"{where}: premise — the player's battles are [{string.Join(", ", mine)}]");
        foreach (string name in mine) expected.Add($"Mine:{name}");
        expected.Add($"LastFight:{PracticePresets.LastFightName}");
        expected.Add($"New:{PracticePresets.NewBattleName}");
        var shown = new List<string>();
        foreach (PracticeListController.Row row in list.Rows) shown.Add($"{row.Battle.Source}:{row.Battle.Name}");
        Expect(string.Join(" | ", shown) == string.Join(" | ", expected), $"{where}: the rows are [{string.Join(" | ", shown)}], not [{string.Join(" | ", expected)}]");
        for (int i = 0; i < shipped.Count && i < list.Rows.Count; i++)
            Expect(list.Rows[i].Battle.Key == PracticePresets.Folder + files[i], $"{where}: row {i + 1} is {list.Rows[i].Battle.Key}, not the file {files[i]}");

        // Each row: its name, one line on who fights whom where, its team's faces, Fight and Edit.
        foreach (PracticeListController.Row row in list.Rows)
        {
            TestSetup s = row.Battle.Setup;
            string said = row.Line.Text;
            bool line = said.Length > 0 && s.Fielded().TrueForAll(f => said.Contains(f.Id));
            BossDef boss = PracticePresets.BossOf(s);
            if (boss != null) line &= said.Contains(boss.DisplayName);
            if (s.MapMode == TestMapMode.Picked && maps.TryGetValue(s.MapId, out CombatMapSelection map)) line &= said.Contains(map.Document.Name);
            Expect(row.Title.Text == row.Battle.Name && line, $"{where}: the row '{row.Battle.Name}' reads '{row.Title.Text}': '{said}'");
            Expect(row.Faces.Count == s.Fielded().Count && row.Faces.TrueForAll(face => face.Texture != null),
                $"{where}: the row '{row.Battle.Name}' shows {row.Faces.Count} face(s) for a team of {s.Fielded().Count}");
            Expect(row.Fight.IsVisibleInTree() && !row.Fight.Disabled && row.Edit.IsVisibleInTree() && !row.Edit.Disabled,
                $"{where}: the row '{row.Battle.Name}' has no Fight or no Edit");
            if (boss?.Role == BossRole.Realm)
                Expect(row.BossFace?.Texture != null && row.BossFace.FlipH, $"{where}: the row '{row.Battle.Name}' does not show {boss.DisplayName}'s face, turned left");
        }
        PracticeListController.Row zetaRow = FindRow(list, PracticeSource.Mine, "Zeta drill");
        TestSetup zetaNamed = zeta.Clone();
        zetaNamed.Name = "Zeta drill";
        Expect(zetaRow != null && SameSetup(zetaRow.Battle.Setup, zetaNamed), $"{where}: the player's battle is not the one saved");
        Expect(FindRow(list, PracticeSource.LastFight, PracticePresets.LastFightName) is { } lastRow && SameSetup(lastRow.Battle.Setup, last),
            $"{where}: the last fight's row is not the last fight");
        Expect(FindRow(list, PracticeSource.New, PracticePresets.NewBattleName) is { } newRow && SameSetup(newRow.Battle.Setup, TestSetup.Default()),
            $"{where}: a new battle does not start from the default setup");

        // It fits 1152 × 648, leaves the debug buttons their lane, and scrolls to its last row.
        await Ticks(2);
        Rect2 view = GetViewport().GetVisibleRect();
        Rect2 scrollRect = list.Scroll.GetGlobalRect();
        Expect(view.Encloses(scrollRect) && scrollRect.Size.Y > 300f, $"{where}: the scrolling list is not wholly on the screen ({scrollRect} in {view})");
        foreach (PracticeListController.Row row in list.Rows)
        {
            Rect2 edit = row.Edit.GetGlobalRect(), title = row.Title.GetGlobalRect(), line = row.Line.GetGlobalRect();
            Expect(edit.End.X <= view.End.X - 66f && title.Position.X >= 0f && line.End.X <= edit.Position.X && line.Size.Y < 60f,
                $"{where}: the row '{row.Battle.Name}' runs into the debug lane or over its buttons (Edit {edit}, line {line})");
        }
        VScrollBar bar = list.Scroll.GetVScrollBar();
        Expect(bar.MaxValue > scrollRect.Size.Y + 1f, $"{where}: the list does not scroll ({bar.MaxValue:0} px of rows in {scrollRect.Size.Y:0} px)");
        await Shot("practice_list");
        list.Scroll.ScrollVertical = (int)bar.MaxValue;
        await Ticks(3);
        Rect2 bottom = list.Rows[^1].Root.GetGlobalRect();
        Expect(list.Scroll.GetGlobalRect().Grow(1f).Encloses(bottom), $"{where}: the last row cannot be scrolled into view ({bottom})");
        await Shot("practice_list_end");
        list.Scroll.ScrollVertical = 0;

        // Edit opens each battle in the editor page as it is, and the editor's Back returns to the list.
        int rows = list.Rows.Count;
        string longest = "";
        foreach (PracticeBattle b in shipped) if (b.Name.Length > longest.Length) longest = b.Name;
        for (int i = 0; i < rows && list != null; i++)
        {
            PracticeBattle battle = list.Rows[i].Battle;
            list.Rows[i].Edit.EmitSignal(BaseButton.SignalName.Pressed);
            TestingSetupController editor = await Screen();
            Expect(editor != null && SameSetup(editor.Setup, battle.Setup), $"{where}: Edit on '{battle.Name}' did not open it as it is");
            if (editor == null) return;
            Expect(SameSetup(editor.ReadBack(), battle.Setup), $"{where}: the editor page's controls cannot hold '{battle.Name}' — read back, it is {JsonSerializer.Serialize(editor.ReadBack(), Json)}");
            string word = battle.Source switch { PracticeSource.LastFight => "last fight", PracticeSource.New => "new battle", _ => battle.Name };
            Expect(editor.Source == battle.Source && editor.OriginText.Contains(word), $"{where}: the editor page opened '{battle.Name}' as '{editor.OriginText}' ({editor.Source})");
            // A shipped battle is one a run could meet as it is: the editor page has nothing to warn about.
            if (battle.Source == PracticeSource.Shipped)
                Expect(editor.NotesText.Length == 0, $"{where}: the editor page warns about the shipped battle '{battle.Name}': {editor.NotesText}");
            if (i == 0) await Shot("practice_editor_from_preset");
            if (battle.Name == longest) await Shot("practice_editor_longest_name");
            Button back = editor.FindChild("Back", true, false) as Button;
            Expect(back != null, $"{where}: the editor page has no Back");
            back?.EmitSignal(BaseButton.SignalName.Pressed);
            list = await List();
            Expect(list != null, $"{where}: Back from the editor page did not return to the practice list");
        }
        if (list == null) return;

        // An edit never writes a shipped file: the edited battle is saved as the player's own, then over it.
        {
            PracticeBattle battle = list.Rows[0].Battle;
            list.Rows[0].Edit.EmitSignal(BaseButton.SignalName.Pressed);
            TestingSetupController editor = await Screen();
            var day = editor?.FindChild("Day", true, false) as SpinBox;
            var save = editor?.FindChild("Save", true, false) as Button;
            Expect(editor != null && day != null && save != null, $"{where}: premise — the editor page has its Day box and Save");
            if (editor == null || day == null || save == null) return;
            day.Value = battle.Setup.Day + 1;
            Expect(editor.Setup.Day == battle.Setup.Day + 1, $"{where}: premise — the edit reached the setup on screen");
            save.EmitSignal(BaseButton.SignalName.Pressed);
            await Ticks(2);
            var ask = editor.FindChild("PresetNameDialog", true, false) as ConfirmationDialog;
            var name = ask?.FindChild("PresetName", true, false) as LineEdit;
            Expect(ask != null && name != null && name.Text == battle.Name,
                $"{where}: Save on an edited shipped battle did not ask for a name of the player's own (asked: {ask != null}, '{name?.Text}')");
            await Shot("practice_save_own_copy");
            if (name != null) name.Text = "My edited capital";
            ask?.EmitSignal(AcceptDialog.SignalName.Confirmed);
            await Ticks(2);
            Expect(TestSetupStore.LoadPreset("My edited capital")?.Day == battle.Setup.Day + 1,
                $"{where}: Save on an edited shipped battle did not keep the player's own copy with the edit");
            Expect(editor.Source == PracticeSource.Mine && editor.PresetName == "My edited capital" && editor.OriginText.Contains("My edited capital"),
                $"{where}: after Save the editor page does not edit the player's copy ({editor.Source} '{editor.PresetName}')");
            day.Value = battle.Setup.Day + 2;
            save.EmitSignal(BaseButton.SignalName.Pressed);
            await Ticks(2);
            Expect(editor.FindChild("PresetNameDialog", true, false) == null && TestSetupStore.LoadPreset("My edited capital")?.Day == battle.Setup.Day + 2,
                $"{where}: Save on the player's own battle did not write over it without asking");
            Expect(SameFiles(shippedBefore, Snapshot(shippedFolder)), $"{where}: an edit wrote a shipped battle's file");
            List<PracticeBattle> again = PracticePresets.Shipped(new List<string>());
            Expect(again.Count > 0 && SameSetup(again[0].Setup, battle.Setup), $"{where}: the shipped battle no longer reads as it shipped");
            (editor.FindChild("Back", true, false) as Button)?.EmitSignal(BaseButton.SignalName.Pressed);
            list = await List();
            Expect(list != null && FindRow(list, PracticeSource.Mine, "My edited capital") != null, $"{where}: the player's copy is not on the list");
            if (list == null) return;
        }

        // Fight plays every shipped battle for real; back from the fight the editor page shows it (the rule
        // of §5.4), and its Back returns to the list.
        for (int i = 0; i < shipped.Count && list != null; i++)
        {
            PracticeBattle battle = list.Rows[i].Battle;
            TestSetup s = battle.Setup;
            string fight = $"Fight on '{battle.Name}'";
            list.Rows[i].Fight.EmitSignal(BaseButton.SignalName.Pressed);
            GameManager arena = await ArenaOpens(fight);
            if (arena != null)
            {
                AdventureContext adventure = run.CurrentAdventure;
                BossDef boss = PracticePresets.BossOf(s);
                Expect(arena.CurrentMission?.GetType().Name == $"{s.EffectiveGoal}Mission" && (boss == null || arena.BossId == boss.Id),
                    $"{fight}: the fight is {arena.CurrentMission?.GetType().Name} against '{arena.BossId}', not {s.EffectiveGoal} against '{boss?.Id}'");
                Expect(CombatMapCatalog.LoadDocument(adventure?.CombatMapPath)?.Id == s.MapId && arena.UsesAuthoredMap,
                    $"{fight}: the map is '{adventure?.CombatMapPath}', not '{s.MapId}'");
                Expect(string.Join(",", adventure?.BattleTeam?.MemberIds ?? Array.Empty<string>()) == string.Join(",", s.Fielded().ConvertAll(f => f.Id))
                       && arena.PlayerBody?.Name.ToString() == s.Team[s.Opener].Id,
                    $"{fight}: the team is [{string.Join(",", adventure?.BattleTeam?.MemberIds ?? Array.Empty<string>())}] opened by {arena.PlayerBody?.Name}");
                Expect(arena.FoeLevel == PracticePresets.FoeLevelOf(s), $"{fight}: foe level {arena.FoeLevel}, not {PracticePresets.FoeLevelOf(s)}");
                foreach (TestFighter f in s.Fielded())
                {
                    ProtagonistState p = run.FindProtagonist(f.Id);
                    Expect(p != null && p.BonusAtk == f.BonusAtk && p.BonusDef == f.BonusDef && p.MaxHpPercentPoints == f.MaxHpPoints && (p.HeldItemDefId ?? "") == f.HeldItemId,
                        $"{fight}: {f.Id} fights with ATK {p?.BonusAtk}, DEF {p?.BonusDef}, max HP +{p?.MaxHpPercentPoints}, holding '{p?.HeldItemDefId}' — not the battle's build");
                }
                if (s.InZone6)
                {
                    bool sealsHold = true;
                    foreach ((string poison, int stacks) in s.Seals) sealsHold &= arena.Rules.SealStacksOf(poison) == stacks;
                    Expect(arena.Rules.Zone6Role == (s.Zone6Gate >= 6 ? Zone6Role.Final : Zone6Role.MiniBoss) && arena.Rules.Zone6VariantId == s.Zone6Variant && sealsHold
                           && new HashSet<string>(arena.Rules.MaraSealedPoisons).SetEquals(s.MaraSealed) && Mathf.IsEqualApprox(arena.Rules.Zone6Gravity, s.Gravity, 1e-4f),
                        $"{fight}: zone 6's rules are not the battle's ({arena.Rules.Zone6Role} of '{arena.Rules.Zone6VariantId}', gravity ×{arena.Rules.Zone6Gravity}, {arena.Rules.SealLine})");
                }
                if (boss != null) Expect(await BossStands() != null, $"{fight}: the boss never stood");
                run.SaveAndQuit();                     // the pause menu's "Back to the setup"
                TestingSetupController editor = await Screen(900);
                Expect(editor != null && SameSetup(editor.Setup, s) && editor.Source == PracticeSource.Shipped && editor.PresetName == battle.Name
                       && run.LastTestResult?.Outcome == TestOutcome.Abandoned,
                    $"{fight}: back from the fight the editor page does not show the battle ({editor?.Source} '{editor?.PresetName}', {run.LastTestResult?.Outcome})");
                if (i == 0) await Shot("practice_editor_after_a_fight");
                (editor?.FindChild("Back", true, false) as Button)?.EmitSignal(BaseButton.SignalName.Pressed);
            }
            list = await List();
            Expect(list != null, $"{fight}: the practice list did not come back");
        }
        if (list == null) return;
        GD.Print($"  testing  practice list  {shipped.Count} shipped battles fought from the list, {list.Rows.Count} rows");

        // Back from the list: the title page, and no test run stays behind.
        list.BackButton.EmitSignal(BaseButton.SignalName.Pressed);
        Expect(await SceneIs<Control>(300, "res://Scenes/Menu.tscn") != null, $"{where}: Back from the list did not return to the title page");
        Expect(!run.IsSandbox && run.CurrentAdventure == null && run.Owned.Count == 0 && TestingSession.Current == null,
            $"{where}: leaving practice left a test run behind");
    }

    private static PracticeListController.Row FindRow(PracticeListController list, PracticeSource source, string name)
    {
        foreach (PracticeListController.Row row in list.Rows)
            if (row.Battle.Source == source && row.Battle.Name == name) return row;
        return null;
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
        // The practice list offers it as the last fight, and Edit opens it.
        GetTree().ChangeSceneToFile(RunState.PracticeScenePath);
        PracticeListController list = await List();
        PracticeListController.Row lastRow = list == null ? null : FindRow(list, PracticeSource.LastFight, PracticePresets.LastFightName);
        Expect(lastRow != null && lastRow.Battle.Setup.NodeId == node.Id, $"{where}: the practice list does not offer the run's last fight");
        lastRow?.Edit.EmitSignal(BaseButton.SignalName.Pressed);
        TestingSetupController screen = lastRow == null ? null : await Screen();
        Expect(screen != null && screen.Setup.NodeId == node.Id && screen.Source == PracticeSource.LastFight,
            $"{where}: Edit on the last fight did not open the run's fight");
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

    /// <summary>Shows a setup on the editor page (as coming back from a fight would).</summary>
    private async Task ShowSetup(TestSetup setup, string shot)
    {
        TestingSession.Open(setup);
        GetTree().ChangeSceneToFile(RunState.TestingScenePath);
        await Screen();
        await Shot(shot);
    }

    /// <summary>FIGHT on a setup, and the arena it opens.</summary>
    private async Task<GameManager> Fight(string where, TestSetup setup)
    {
        RunState run = RunState.Instance;
        TestingSession.Open(setup);
        Expect(run.BeginTestFight(setup, out string error), $"{where}: FIGHT was refused: {error}");
        if (error != null) return null;
        return await ArenaOpens(where);
    }

    /// <summary>The arena a FIGHT (or a Fight on the list) is opening — a new one, ready, its mission set.</summary>
    private async Task<GameManager> ArenaOpens(string where)
    {
        RunState run = RunState.Instance;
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

    private async Task<PracticeListController> List(int budgetTicks = 600)
    {
        for (int i = 0; i < budgetTicks; i++)
        {
            if (GetTree().CurrentScene is PracticeListController list && list.IsNodeReady() && !list.IsQueuedForDeletion()) return list;
            await Ticks(1);
        }
        return null;
    }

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
        // A window draws only while it can be seen: hidden behind another one it draws no frame, and
        // FramePostDraw never comes (a run stalled here for minutes). Four drawn frames, or 3 s at most.
        ulong until = Time.GetTicksMsec() + 3000;
        for (int drawn = 0; drawn < 4; drawn++)
        {
            SignalAwaiter frame = ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            while (!frame.IsCompleted && Time.GetTicksMsec() < until) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!frame.IsCompleted)
            {
                GD.Print($"  testing  no picture '{name}': the window drew no frame in 3 s (is it hidden behind another window?)");
                return;
            }
        }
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
