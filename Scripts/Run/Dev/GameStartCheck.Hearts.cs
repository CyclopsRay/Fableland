namespace Fableland.Run.Dev;

using System;
using System.IO;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Map;
using Fableland.Missions;
using Fableland.UI;

/// <summary>
/// The run's hearts (NODES.gdd §2.2; the owner, 2026-12-14: "When the game just begin the player should have 3 lifes"
/// — "if the player is killed during the fight and there still remain hearts, it will be returned to the last
/// position of the map and the stamina to reach this point is returned (as if everything related to this fight
/// didn't happen, but the player lose a heart. The player can also esc and restart the level, which will not cost a
/// heart."), held in GameStartCheck:
/// <list type="bullet">
/// <item>outside the scenes: every story begins its run with its file's number; the save keeps the count; a save
/// from before hearts loads with its story's number, a save's own count is kept, and none loads as less than one;</item>
/// <item>in the real scenes, on the run the check has been playing: a fall after a step from the map costs one heart,
/// written to the slot before the beat ends, and wakes the player aboard the ship they stepped from, with that
/// step's stamina and nothing of the fight; the pause menu does not open in the beat; the map shows the hearts and
/// says what happened; the restart begins the same fight from its start and costs no heart; a decided fight offers no
/// restart; a fight entered without the map's step is written before it and returns there; the last heart's fall
/// ends the run;</item>
/// <item>a BOSS's timer is a fall like any other; TwistedReality takes a boss's kill of the last heart and the run
/// keeps that heart; the timer on the last heart, with nothing to rewind, ends the run;</item>
/// <item>across an Eidolon Shelter's bridge: a restart keeps what the crossing gave; a fall returns to the shelter with
/// its Blessing unspent and nothing it gave.</item>
/// </list>
/// With <c>-- --shots=&lt;dir&gt;</c> in a window it saves the fight's HUD with three hearts, the fall's beat, the map
/// after the return and the pause menu with its restart.
/// </summary>
public partial class GameStartCheck
{
    // ================================================================ the hearts, outside the scenes

    private void CheckHearts()
    {
        RunState run = RunState.Instance;
        const string where = "hearts";
        // Every story begins its run with its file's number: the owner's three, so far, for every story.
        foreach (StoryDef story in StoryTable.All)
        {
            run.NewRun("GSHEARTS", "VK", story.Id);
            int hearts = story.Numbers.Lives.Hearts;
            Expect(run.Hearts == hearts && run.HeartsAtStart == hearts && run.HeartsShown == hearts,
                $"{where}: a new run telling {story.Id} must begin on its file's {hearts} hearts ({run.Hearts} of {run.HeartsShown})");
        }
        Expect(StoryTable.Of(StoryTable.Friendship).Numbers.Lives.Hearts == 3, "hearts: the owner's three ('the player should have 3 lifes') are not the shared file's");

        // The save keeps them.
        Expect(run.StartNewRunInSlot(2, "GSHEARTSAVE", "VK", StoryTable.Friendship, out string error), $"{where}: a run could not start: {error}");
        Expect(SaveGameService.TryRead(2, out RunSaveData save, out _) && save.Hearts == 3, $"{where}: a new game's save must hold its three hearts ({save?.Hearts})");
        // A save's own count is kept (one left, as two falls leave it)...
        save.Hearts = 1;
        SaveGameService.TryWrite(2, save, out _);
        run.NewRun("OTHER");
        Expect(run.TryLoadRunFromSlot(2, out error) && run.Hearts == 1 && run.HeartsShown == 3 && !run.CanSpareAHeart,
            $"{where}: a save holding one heart must load with one, of three shown ({run.Hearts} of {run.HeartsShown}; {error})");
        // ...a save from before hearts names none and loads with its story's number (the run in memory has one: only
        // the story can give three)...
        ForgetTheHearts(2);
        Expect(run.TryLoadRunFromSlot(2, out error) && run.Hearts == 3, $"{where}: a save from before hearts must load with its story's three ({run.Hearts}; {error})");
        Expect(run.SaveActiveRun(out _) && SaveGameService.TryRead(2, out save, out _) && save.Hearts == 3, $"{where}: an old save written again must hold its hearts ({save?.Hearts})");
        // ...and a count of none (made by hand) loads as the one heart a saved run lives on.
        save.Hearts = 0;
        SaveGameService.TryWrite(2, save, out _);
        Expect(run.TryLoadRunFromSlot(2, out _) && run.Hearts == 1, $"{where}: a save holding no heart must load with one ({run.Hearts})");
        SaveGameService.DeleteSlot(2, out _);
        GD.Print("  start    hearts         every story begins its run on its file's hearts (three); the save keeps them; a save holding one loads with one of three; a save from before hearts loads with its story's three; none loads as one");
    }

    /// <summary>Writes a slot back as a build from before hearts left it: no <c>hearts</c> key at all, in the run or
    /// in the morning's checkpoint it nests.</summary>
    private void ForgetTheHearts(int slot)
    {
        string file = Path.Combine(SaveGameService.DirectoryOverride, $"slot_{slot + 1}.json");
        JsonObject tree = JsonNode.Parse(File.ReadAllText(file)).AsObject();
        tree.Remove("hearts");
        if (tree["lastDayCheckpoint"] is JsonObject morning) morning.Remove("hearts");
        File.WriteAllText(file, tree.ToJsonString());
        Expect(!File.ReadAllText(file).Contains("\"hearts\""), "hearts: premise — the old save still names its hearts");
    }

    // ================================================================ the hearts, in the real scenes

    /// <summary>On the run played so far (aboard the moored ship, day 2, its landing town won, three hearts): a
    /// fall with hearts left, a restart, a fall in a fight entered without the map's step, and the last heart's fall.
    /// Taking pictures, at the engine's own pace: a fall's beat is 1.2 s, gone in 0.15 s at the check's 8×.</summary>
    private async Task TheHeartsOfARun(MapController map)
    {
        int fastTicks = Engine.PhysicsTicksPerSecond;
        double fastScale = Engine.TimeScale;
        if (_shots != null)
        {
            Engine.PhysicsTicksPerSecond = fastTicks / SpeedUp;
            Engine.TimeScale = 1.0;
        }
        try { await HeartsOfARun(map); }
        finally
        {
            Engine.PhysicsTicksPerSecond = fastTicks;
            Engine.TimeScale = fastScale;
        }
    }

    private async Task HeartsOfARun(MapController map)
    {
        RunState run = RunState.Instance;
        const string where = "hearts";
        string leadId = run.ActiveBuild[0];
        MapNode town = run.FindNode(run.ShipLandingId);
        Expect(run.Hearts == 3 && run.HeartsShown == 3, $"{where}: premise — the run fought so far has lost no heart ({run.Hearts} of {run.HeartsShown})");
        Expect(map.HeartsVisible && map.HeartsShownFull == 3 && map.HeartsShownInAll == 3,
            $"{where}: the map must show the run's three hearts, full ({map.HeartsShownFull} of {map.HeartsShownInAll}, shown {map.HeartsVisible})");

        // ---- 1. A fall with hearts left, after a real step from the map: aboard the ship, two roads to a town
        // past the landing one (the ship's landing is where this fight is entered from).
        MapNode next = null;
        foreach (MapEdge edge in run.Graph.EdgesOf(town))
        {
            MapNode beyond = edge.Other(town);
            if (beyond.Kind == NodeKind.Combat && !beyond.Devoured && !run.VisitedNodeIds.Contains(beyond.Id)) { next = beyond; break; }
        }
        Expect(next != null, $"{where}: premise — the landing town {town.Id} has no unvisited town beyond it");
        if (next == null) return;
        string nextId = next.Id;
        string fromId = run.CurrentNodeId;
        int stamina = run.Stamina;
        // What a fight can change, set unsaved: only the write before the step can put them in the slot.
        run.WonderCores += 7;
        run.FindProtagonist(leadId).HpRatio = 0.8f;
        int cores = run.WonderCores;
        await Click(map.ScreenOf(next));
        GameManager arena = await SceneIs<GameManager>(900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == nextId && run.CurrentNodeId == nextId && run.Stamina == 0 && fromId == run.Ship.Id,
            $"{where}: a click on {nextId}, two roads from the ship, must open its fight (on {run.CurrentNodeId}, stamina {run.Stamina})");
        if (arena == null) return;
        Hud hud = arena.GetNode<Hud>("Hud");
        // Into the fight (this fall comes mid-fight; the later ones come during the opening countdown).
        for (int i = 0; i < 900 && !arena.CountdownOver; i++) await Ticks(1);
        await Ticks(30);
        Expect(hud.Lives.Visible && hud.Lives.Remaining == 3 && hud.Lives.Max == 3,
            $"{where}: a fight's HUD must show the run's three hearts, full ({hud.Lives.Remaining} of {hud.Lives.Max})");
        await Shot("lives_hud_three");
        // What the fight changes: a core picked up (a Collection credits the run at once), a wound.
        run.AddWonderCores(5);
        arena.PlayerBody?.TakeHit(new HitInfo(30f, Vector2.Zero));
        await FallIn(arena);
        Expect(IsInstanceValid(arena) && arena.Dying && arena.SpendingAHeart, $"{where}: the fall with hearts left must start a heart's beat (dying {IsInstanceValid(arena) && arena.Dying})");
        if (!IsInstanceValid(arena)) return;
        // Written the moment the fall is final: in the beat the slot already holds the heart lost, and the run as
        // it stood before the step — so no quit, crash or reload gives the heart back.
        Expect(SaveGameService.TryRead(0, out RunSaveData save, out _) && save.Hearts == 2 && save.CurrentNodeId == fromId && save.Stamina == stamina
               && !save.VisitedNodeIds.Contains(nextId) && !save.CompletedNodeIds.Contains(nextId) && save.WonderCores == cores
               && Mathf.IsEqualApprox(save.Owned.Find(p => p.Id == leadId)?.HpRatio ?? 0f, 0.8f),
            $"{where}: in the fall's beat the slot must hold two hearts and the run as it stood before the step (hearts {save?.Hearts}, on {save?.CurrentNodeId}, stamina {save?.Stamina}, cores {save?.WonderCores})");
        Expect(run.Hearts == 2 && hud.Lives.Remaining == 2 && hud.Lives.Max == 3 && hud.BannerText.Contains(GameManager.FellLine) && hud.BannerText.Contains("A heart is lost") && hud.BannerText.Contains("2 of 3"),
            $"{where}: the beat must show two hearts of three and say a heart is lost ({hud.Lives.Remaining} of {hud.Lives.Max}; '{hud.BannerText}')");
        // The beat holds while the tree is paused (its timer does not run paused): long enough for a window to draw.
        if (_shots != null) GetTree().Paused = true;
        await Shot("lives_fall_beat");
        GetTree().Paused = false;
        // No door out of the beat: the pause menu opens no quit and no restart.
        GetViewport().PushInput(new InputEventAction { Action = "pause", Pressed = true });
        await Frames(2);
        Expect(IsInstanceValid(arena) && arena.GetNodeOrNull<PauseMenu>("PauseMenu") == null && !GetTree().Paused,
            $"{where}: in a heart's beat the pause menu must not open (paused {GetTree().Paused})");
        GetTree().Paused = false;
        // After the beat: the map, where the player stood, the step's stamina back, the fight as if it never was.
        map = await SceneIs<MapController>(900);
        ProtagonistState lead = run.FindProtagonist(leadId);
        Expect(map != null && run.CurrentAdventure == null && run.CurrentNodeId == fromId && run.Stamina == stamina && run.Day == 2 && run.Hearts == 2
               && !run.VisitedNodeIds.Contains(nextId) && !run.CompletedNodeIds.Contains(nextId) && run.WonderCores == cores && Mathf.IsEqualApprox(lead?.HpRatio ?? 0f, 0.8f),
            $"{where}: after the beat the map must open on {fromId} with stamina {stamina}, the fight undone (on {run.CurrentNodeId}, stamina {run.Stamina}, hearts {run.Hearts}, cores {run.WonderCores}, HP {lead?.HpRatio:0.00})");
        if (map == null) return;
        await Ticks(12);
        await Frames(4);
        Expect(map.HeartsShownFull == 2 && map.HeartsShownInAll == 3 && map.ToastText.Contains("A heart is lost") && map.ToastText.Contains("2 of 3"),
            $"{where}: the map must show two hearts of three and say what happened ({map.HeartsShownFull} of {map.HeartsShownInAll}; '{map.ToastText}')");
        await Shot("lives_map_return");
        Expect(run.TryLoadRunFromSlot(0, out string error) && run.Hearts == 2 && run.CurrentNodeId == fromId && run.Stamina == stamina,
            $"{where}: loaded again the heart must still be lost ({run.Hearts}, on {run.CurrentNodeId}; {error})");
        run.ResumeLoadedRun();
        map = await SceneIs<MapController>(600);
        if (map == null) return;
        await Ticks(12);
        GD.Print($"  start    a heart        a fall in {nextId} (stepped to from the ship): two hearts of three on the HUD and in the slot before the beat ends; no pause menu in the beat; then the map aboard the ship, stamina {stamina}, the cores and the HP of before, the town unvisited; the map shows two of three and says so; loaded, still two");

        // ---- 2. The pause menu's restart: the same fight from its start, costing no heart.
        await Click(map.ScreenOf(run.FindNode(nextId)));
        arena = await SceneIs<GameManager>(900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == nextId, $"{where}: the fight at {nextId} could not be tried again");
        if (arena == null) return;
        string dealt = run.CurrentAdventure.CombatMapPath;
        MissionType mission = run.CurrentAdventure.Mission;
        int coresAtStart = run.WonderCores;
        float hpAtStart = run.FindProtagonist(leadId).HpRatio;
        for (int i = 0; i < 900 && !arena.CountdownOver; i++) await Ticks(1);
        await Ticks(4);
        float full = arena.CurrentMission.TimeRemaining;
        await Ticks(150);
        float ran = arena.CurrentMission.TimeRemaining;
        Expect(arena.CountdownOver && arena.CurrentMission.HasTimer && ran < full - 1f, $"{where}: premise — the fight's clock must have run before the restart ({full:0.0} → {ran:0.0} s)");
        // What the attempt wrote into the run: cores picked up, a wound written back (as a Tab switch does).
        run.AddWonderCores(4);
        run.FindProtagonist(leadId).HpRatio = 0.3f;
        GetViewport().PushInput(new InputEventAction { Action = "pause", Pressed = true });
        await Frames(2);
        PauseMenu pause = arena.GetNodeOrNull<PauseMenu>("PauseMenu");
        Expect(pause != null && pause.OffersRestart && pause.RestartText == GameManager.RestartText && pause.RestartNote.Contains("no heart") && pause.QuitText == GameManager.UndecidedQuitText,
            $"{where}: in a fight not yet decided the pause menu must offer the restart, costing no heart ('{pause?.RestartText}': '{pause?.RestartNote}')");
        await Shot("lives_pause_restart");
        GameManager attempt = arena;
        PressNamed(pause, GameManager.RestartText);
        arena = await NewArena(attempt, 900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == nextId && run.CurrentAdventure.Mission == mission && run.CurrentAdventure.CombatMapPath == dealt && !GetTree().Paused,
            $"{where}: the restart must open the same fight again: {nextId}, {mission} on {dealt} (opened {run.CurrentAdventure?.NodeId}, {run.CurrentAdventure?.Mission} on {run.CurrentAdventure?.CombatMapPath})");
        if (arena == null) return;
        Expect(run.Hearts == 2 && run.WonderCores == coresAtStart && Mathf.IsEqualApprox(run.FindProtagonist(leadId).HpRatio, hpAtStart) && run.Stamina == 0 && run.CurrentNodeId == nextId,
            $"{where}: restarted, the run must be as the fight began, no heart spent (hearts {run.Hearts}, cores {run.WonderCores} for {coresAtStart}, HP {run.FindProtagonist(leadId).HpRatio:0.00} for {hpAtStart:0.00})");
        Expect(!arena.CountdownOver, $"{where}: the restarted fight must open on its countdown");
        for (int i = 0; i < 900 && !arena.CountdownOver; i++) await Ticks(1);
        await Ticks(4);
        Expect(Mathf.Abs(arena.CurrentMission.TimeRemaining - full) < 0.5f, $"{where}: the restarted fight's clock must start full again ({arena.CurrentMission.TimeRemaining:0.0} s, it started at {full:0.0})");
        Expect(SaveGameService.TryRead(0, out save, out _) && save.CurrentNodeId == fromId && save.Stamina == stamina && save.Hearts == 2,
            $"{where}: a restart writes nothing: the slot must still hold the run from before the step (on {save?.CurrentNodeId}, stamina {save?.Stamina})");

        // ---- 3. Decided, the fight is the run's: no restart.
        arena.CurrentMission.DebugForceComplete();
        for (int i = 0; i < 600 && !arena.GoalResolved; i++) await Ticks(1);
        GetViewport().PushInput(new InputEventAction { Action = "pause", Pressed = true });
        await Frames(2);
        pause = arena.GetNodeOrNull<PauseMenu>("PauseMenu");
        Expect(arena.GoalResolved && pause != null && !pause.OffersRestart && pause.QuitText == "Save & Quit",
            $"{where}: once the fight is won the pause menu must offer no restart (offers {pause?.OffersRestart})");
        PressNamed(pause, "Continue");
        await Frames(2);
        GetTree().Paused = false;
        run.EndDay();
        map = await SceneIs<MapController>(600);
        Expect(map != null && run.Day == 3 && run.CompletedNodeIds.Contains(nextId) && run.Hearts == 2, $"{where}: the won fight's day did not end on the map (day {run.Day})");
        if (map == null) return;
        GD.Print($"  start    a restart      Esc in {nextId}: 'Restart the level', costing no heart; the same node, goal and map again, its countdown, its clock full, the cores and HP of its start, still two hearts, the slot untouched; won, the menu offers no restart");

        // ---- 4. A fight entered without the map's step is written before it too, and a heart returns there.
        MapNode other = run.Graph.Nodes.Find(node => node.Kind == NodeKind.Combat && node.WorldIndex == 0 && !run.VisitedNodeIds.Contains(node.Id) && !node.Devoured);
        Expect(other != null, $"{where}: the home realm has no other town to fall in");
        if (other == null) return;
        string standing = run.CurrentNodeId;
        run.Stamina = 2;                       // not what the slot holds: the write before the fight must be a new one
        run.BeginAdventure(other.Id);
        arena = await SceneIs<GameManager>(900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == other.Id, $"{where}: the fight at {other.Id} did not open");
        if (arena == null) return;
        Expect(SaveGameService.TryRead(0, out save, out _) && save.CurrentNodeId == standing && !save.VisitedNodeIds.Contains(other.Id) && save.Stamina == 2 && save.Hearts == 2,
            $"{where}: a fight entered without the map's step must be written before it too (the slot stands on {save?.CurrentNodeId}, stamina {save?.Stamina})");
        await FallIn(arena);
        Expect(IsInstanceValid(arena) && arena.SpendingAHeart, $"{where}: the fall at {other.Id} with two hearts must be paid with one");
        map = await SceneIs<MapController>(900);
        Expect(map != null && run.Hearts == 1 && run.CurrentNodeId == standing && run.Stamina == 2 && !run.VisitedNodeIds.Contains(other.Id),
            $"{where}: after the fall at {other.Id} the map must open on {standing} with stamina 2 and one heart (on {run.CurrentNodeId}, stamina {run.Stamina}, hearts {run.Hearts})");
        if (map == null) return;
        await Ticks(12);

        // ---- 5. The last heart's fall ends the run: no pause menu in its beat; the slot goes.
        run.Stamina = 3;
        run.BeginAdventure(other.Id);
        arena = await SceneIs<GameManager>(900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == other.Id, $"{where}: the fight at {other.Id} did not open again");
        if (arena == null) return;
        hud = arena.GetNode<Hud>("Hud");
        await Ticks(10);
        Expect(hud.Lives.Remaining == 1 && hud.Lives.Max == 3 && !run.CanSpareAHeart, $"{where}: on the last heart the HUD must show one of three ({hud.Lives.Remaining} of {hud.Lives.Max})");
        await FallIn(arena);
        bool fell = IsInstanceValid(arena) && arena.Dying;
        Expect(fell && !arena.SpendingAHeart && hud.Lives.Remaining == 0 && hud.BannerText.Contains(GameManager.LastHeartLine),
            $"{where}: the last heart's fall must start the run's last beat, every heart empty ({hud.Lives.Remaining} of {hud.Lives.Max}; '{hud.BannerText}')");
        GetViewport().PushInput(new InputEventAction { Action = "pause", Pressed = true });
        await Frames(2);
        Expect(fell && IsInstanceValid(arena) && arena.GetNodeOrNull<PauseMenu>("PauseMenu") == null && !GetTree().Paused,
            $"{where}: once the fighter has fallen the pause menu must not open (fell {fell}, paused {GetTree().Paused})");
        GetTree().Paused = false;   // a failure above must not hold the rest of the check
        for (int i = 0; i < 900 && !run.RunFinished; i++) await Ticks(1);
        Expect(run.RunFinished && run.LastEndKind == RunEndKind.Death && !SaveGameService.TryRead(0, out _, out _),
            $"{where}: the last heart's fall must end the run and erase its slot (finished {run.RunFinished}, {run.LastEndKind})");
        await SceneAt("res://Scenes/RunOver.tscn", 600);
        GD.Print($"  start    the last heart a fight entered without the map's step is written before it; a fall there costs a heart and wakes on {standing}; on the last heart the HUD shows one of three, the fall empties it, no pause menu opens, the run ends and its slot goes");
    }

    /// <summary>A BOSS's timer is a fall like any other; TwistedReality takes a boss's kill of the last heart and the
    /// run keeps that heart; the timer on the last heart, with nothing to rewind, ends the run.</summary>
    private async Task TheBossTimerAndTwistedReality()
    {
        RunState run = RunState.Instance;
        const string where = "hearts (boss)";
        Expect(run.StartNewRunInSlot(0, "GSHEARTBOSS", "VK", StoryTable.Friendship, out string error), $"{where}: the run could not start: {error}");
        Expect(run.TryLandAt(run.LandingChoices()[0].Id, out _), $"{where}: could not land");
        string shipId = run.Ship.Id;
        MapNode capital = run.Graph.Nodes.Find(node => node.WorldIndex == 0 && node.Kind == NodeKind.Boss && node.Level == 4);
        Expect(capital != null, $"{where}: the home realm has no capital");
        if (capital == null) return;
        string capitalId = capital.Id;

        // The timer with hearts left: a heart, and the map before the step.
        run.Stamina = 3;
        GameManager arena = await EnterTheBoss(capitalId, null, where);
        if (arena == null) return;
        ExpireTheBossTimer(arena);
        for (int i = 0; i < 900 && IsInstanceValid(arena) && !arena.Dying; i++) await Ticks(1);
        Hud hud = IsInstanceValid(arena) ? arena.GetNode<Hud>("Hud") : null;
        Expect(IsInstanceValid(arena) && arena.Dying && arena.SpendingAHeart && run.Hearts == 2 && hud != null && hud.BannerText.Contains(GameManager.TimeRanOutLine) && hud.BannerText.Contains("2 of 3"),
            $"{where}: a boss's timer running out with hearts left must cost one, and say so ('{hud?.BannerText}', hearts {run.Hearts})");
        Expect(SaveGameService.TryRead(0, out RunSaveData save, out _) && save.Hearts == 2 && save.CurrentNodeId == shipId && save.Stamina == 3,
            $"{where}: in the timer's beat the slot must hold two hearts and the run aboard the ship (hearts {save?.Hearts}, on {save?.CurrentNodeId})");
        MapController map = await SceneIs<MapController>(900);
        Expect(map != null && !run.RunFinished && run.Hearts == 2 && run.CurrentNodeId == shipId && run.Stamina == 3 && !run.CompletedNodeIds.Contains(capitalId),
            $"{where}: after the timer the map must open aboard the ship, stamina 3, the capital unbeaten (on {run.CurrentNodeId}, finished {run.RunFinished})");
        if (map == null) return;
        await Ticks(12);

        // TwistedReality on the last heart: a run with one heart left (as two falls leave it) and the morning's
        // three in its checkpoint. A boss's kill: TwistedReality goes, the run rewinds to its morning, and keeps
        // its one heart — the morning's count is never given back.
        Expect(SaveGameService.TryRead(0, out save, out _) && save.LastDayCheckpoint?.Hearts == 3, $"{where}: premise — the morning's checkpoint must hold three hearts ({save?.LastDayCheckpoint?.Hearts})");
        save.Hearts = 1;
        SaveGameService.TryWrite(0, save, out _);
        Expect(run.TryLoadRunFromSlot(0, out error) && run.Hearts == 1, $"{where}: the run on one heart did not load ({error})");
        run.AddItem(RunState.TwistedRealityItemId);
        run.Stamina = 2;
        GameManager last = arena;
        arena = await EnterTheBoss(capitalId, last, where + ", TwistedReality");
        if (arena == null) return;
        await FallIn(arena);
        map = await SceneIs<MapController>(900);
        Expect(map != null && !run.RunFinished && run.Hearts == 1 && !run.HasTwistedReality() && run.CurrentNodeId == shipId && run.Stamina == RunState.MaxStamina,
            $"{where}: TwistedReality must take the boss's kill of the last heart: the morning aboard the ship, one heart kept, TwistedReality gone (hearts {run.Hearts}, held {run.HasTwistedReality()}, on {run.CurrentNodeId}, stamina {run.Stamina})");
        Expect(SaveGameService.TryRead(0, out save, out _) && save.Hearts == 1, $"{where}: the rewind's save must keep the one heart ({save?.Hearts})");
        if (map == null) return;
        await Ticks(12);

        // The timer on the last heart, with nothing to rewind: the run is over.
        last = arena;
        arena = await EnterTheBoss(capitalId, last, where + ", the last heart");
        if (arena == null) return;
        ExpireTheBossTimer(arena);
        for (int i = 0; i < 900 && !run.RunFinished; i++) await Ticks(1);
        Expect(run.RunFinished && run.LastEndKind == RunEndKind.BossTimer && !SaveGameService.TryRead(0, out _, out _),
            $"{where}: the timer on the last heart must end the run and erase its slot (finished {run.RunFinished}, {run.LastEndKind})");
        await SceneAt("res://Scenes/RunOver.tscn", 600);
        GD.Print("  start    boss timer     at the home capital the timer with hearts left costs one (written in its beat) and wakes aboard the ship; on the last heart TwistedReality takes the kill — the morning, one heart kept, TwistedReality gone; the timer on the last heart with nothing to rewind ends the run");
    }

    /// <summary>A fight across an Eidolon Shelter's bridge (NODES.gdd §5): the crossing writes the run before the
    /// Blessing is spent. A restart keeps what the crossing gave (the fight began with it); a fall costs a heart and
    /// wakes on the shelter with its Blessing unspent and nothing it gave.</summary>
    private async Task AFallAcrossTheBridge()
    {
        RunState run = RunState.Instance;
        const string where = "hearts (bridge)";
        Expect(run.StartNewRunInSlot(0, "GSHEARTBRIDGE", "VK", StoryTable.Friendship, out string error), $"{where}: the run could not start: {error}");
        Expect(run.TryLandAt(run.LandingChoices()[0].Id, out _), $"{where}: could not land");
        var worlds = run.Graph.Worlds;
        MapNode a = run.Graph.Nodes.Find(node => node.Zone == worlds[0].Abbr && node.IsCombat && node.Level == 1);
        MapNode b = run.Graph.Nodes.Find(node => node.Zone == worlds[1].Abbr && node.IsCombat && node.Level == 1);
        Expect(a != null && b != null && run.Graph.AddRealityBridge(a, b, out _), $"{where}: no bridge could be built");
        MapNode bridge = run.Graph.Nodes.Find(node => !string.IsNullOrEmpty(node.RealityBridgeId) && node.Kind == NodeKind.Shelter);
        if (a == null || b == null || bridge == null) return;
        run.RebuildNodeIndex();
        string bridgeId = bridge.Id, farId = b.Id;
        // The near shore is conquered and the player has walked from it onto the shelter: the far shore is a fight.
        run.CompletedNodeIds.Add(a.Id);
        run.MarkNodeVisited(a.Id);
        run.MarkNodeVisited(bridgeId);
        run.PreviousNodeId = a.Id;
        run.CurrentNodeId = bridgeId;
        run.Stamina = 4;
        string leadId = run.ActiveBuild[0];
        run.FindProtagonist(leadId).HpRatio = 0.6f;
        int atk = run.FindProtagonist(leadId).BonusAtk;
        Expect(run.TryCrossEidolonShelter(bridgeId, out string reason), $"{where}: the bridge could not be crossed: {reason}");
        run.SharpenWeapon();   // what the Blessing gives, after the crossing (the shelter's own order)
        GameManager arena = await NewArena(null, 900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == farId && !run.IsShelterBlessed(bridgeId) && run.FindProtagonist(leadId).BonusAtk == atk + run.BlessingRules.SharpenAtk,
            $"{where}: across, the fight at {farId} must open with the Blessing spent and its sharpening on (ATK +{run.FindProtagonist(leadId).BonusAtk - atk})");
        if (arena == null) return;
        await Ticks(30);
        // A restart begins the fight as it began: across, the Blessing spent, the sharpening on.
        GetViewport().PushInput(new InputEventAction { Action = "pause", Pressed = true });
        await Frames(2);
        PauseMenu pause = arena.GetNodeOrNull<PauseMenu>("PauseMenu");
        Expect(pause != null && pause.OffersRestart, $"{where}: the fight across the bridge must offer the restart");
        GameManager attempt = arena;
        PressNamed(pause, GameManager.RestartText);
        arena = await NewArena(attempt, 900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == farId && run.CurrentNodeId == farId && !run.IsShelterBlessed(bridgeId)
               && run.FindProtagonist(leadId).BonusAtk == atk + run.BlessingRules.SharpenAtk && run.Hearts == 3,
            $"{where}: restarted, the fight must begin as it began — across, the Blessing spent, the sharpening on, three hearts (on {run.CurrentNodeId}, ATK +{run.FindProtagonist(leadId).BonusAtk - atk}, hearts {run.Hearts})");
        if (arena == null) return;
        // A fall: a heart, and the run as it stood before the crossing.
        await FallIn(arena);
        Expect(IsInstanceValid(arena) && arena.SpendingAHeart, $"{where}: the fall across the bridge must be paid with a heart");
        MapController map = await SceneIs<MapController>(900);
        ProtagonistState lead = run.FindProtagonist(leadId);
        Expect(map != null && run.Hearts == 2 && run.CurrentNodeId == bridgeId && run.IsShelterBlessed(bridgeId) && lead.BonusAtk == atk
               && Mathf.IsEqualApprox(lead.HpRatio, 0.6f) && run.Stamina == 4 && !run.VisitedNodeIds.Contains(farId),
            $"{where}: after the fall the map must open on the shelter {bridgeId} with its Blessing unspent and nothing it gave (on {run.CurrentNodeId}, blessed {run.IsShelterBlessed(bridgeId)}, ATK +{lead.BonusAtk - atk}, HP {lead.HpRatio:0.00}, hearts {run.Hearts})");
        if (map != null) await Ticks(12);
        SaveGameService.DeleteSlot(0, out _);
        GD.Print($"  start    the bridge     across {bridgeId}: a restart begins the fight with the Blessing spent and its sharpening on; a fall costs a heart and wakes on the shelter, its Blessing unspent, no sharpening, the HP of before");
    }

    /// <summary>The VOID devours the ground the player stands on (NODES.gdd §2.2, §7.4): the run ends whatever the
    /// hearts — a heart cannot give back ground that is gone.</summary>
    private async Task TheVoidTakesTheGround()
    {
        RunState run = RunState.Instance;
        const string where = "hearts (the VOID)";
        Expect(run.StartNewRunInSlot(0, "GSTARTVOID", "VK", StoryTable.Friendship, out string error), $"{where}: the run could not start: {error}");
        MapNode early = run.LandingChoices().Find(node => VoidSchedule.ShouldDevour(run.Graph, node, VoidSchedule.FirstLevelHalfDay));
        Expect(early != null && run.TryLandAt(early.Id, out _), $"{where}: premise — no landing of GSTARTVOID falls on day {VoidSchedule.FirstLevelHalfDay}");
        if (early == null) return;
        run.Day = VoidSchedule.FirstLevelHalfDay;
        Expect(run.Hearts == 3 && run.CurrentNodeId == run.Ship.Id && run.GroundFallsTonight,
            $"{where}: premise — aboard the ship moored by {early.Id} on day {run.Day}, three hearts, the ground falls tonight ({run.Hearts}, on {run.CurrentNodeId})");
        run.EndDay();
        Expect(run.RunFinished && run.LastEndKind == RunEndKind.VoidDevoured && !SaveGameService.TryRead(0, out _, out _),
            $"{where}: the VOID devouring the ground under a player with three hearts must end the run (finished {run.RunFinished}, {run.LastEndKind})");
        await SceneAt("res://Scenes/RunOver.tscn", 600);
        GD.Print($"  start    the VOID       aboard the ship moored by {early.Id} on day {VoidSchedule.FirstLevelHalfDay}, three hearts: the night's VOID takes the ship and the run ends — a heart cannot give back ground that is gone");
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Strikes the player down, tick by tick, until the arena says the fall is decided (bounded).</summary>
    private async Task FallIn(GameManager arena)
    {
        for (int i = 0; i < 900 && IsInstanceValid(arena) && !arena.Dying && GetTree().CurrentScene == arena; i++)
        {
            arena.PlayerBody?.TakeHit(new HitInfo(100000f, Vector2.Zero));
            await Ticks(1);
        }
    }

    /// <summary>The arena now on screen that is not <paramref name="old"/> (a scene swap is deferred), or null.</summary>
    private async Task<GameManager> NewArena(GameManager old, int budgetTicks)
    {
        for (int i = 0; i < budgetTicks; i++)
        {
            if (GetTree().CurrentScene is GameManager scene && scene != old && scene.IsNodeReady() && scene.CurrentMission != null) return scene;
            await Ticks(1);
        }
        return null;
    }

    /// <summary>Enters a realm's capital and waits for its boss on the field.</summary>
    private async Task<GameManager> EnterTheBoss(string nodeId, GameManager last, string where)
    {
        RunState run = RunState.Instance;
        run.BeginAdventure(nodeId);
        GameManager arena = await NewArena(last, 900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == nodeId && arena.CurrentMission is BossMission, $"{where}: the boss fight at {nodeId} did not open");
        if (arena == null) return null;
        for (int i = 0; i < 900 && arena.CurrentMission is BossMission { FieldsRealBoss: false }; i++) await Ticks(1);
        Expect(arena.CurrentMission is BossMission { FieldsRealBoss: true }, $"{where}: the boss never took the field at {nodeId}");
        await Ticks(10);
        return arena;
    }

    /// <summary>Runs a boss fight's clock out (as RunWalkCheck does a gate's).</summary>
    private static void ExpireTheBossTimer(GameManager arena)
    {
        FieldInfo timer = typeof(BossMission).GetField("_timer", BindingFlags.NonPublic | BindingFlags.Instance);
        timer?.SetValue(arena.CurrentMission, 0.05f);
    }
}
