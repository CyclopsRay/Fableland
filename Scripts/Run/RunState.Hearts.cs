using System;
using Godot;
using Fableland.Debug;
using Fableland.Map;

namespace Fableland.Run;

/// <summary>
/// A run's hearts (NODES.gdd §2.2; the owner, 2026-12-14: "When the game just begin the player should have 3
/// lifes", and "if the player is killed during the fight and there still remain hearts, it will be returned to
/// the last position of the map and the stamina to reach this point is returned (as if everything related to this
/// fight didn't happen, but the player lose a heart. The player can also esc and restart the level, which will not
/// cost a heart.").
///
/// <para>A heart is a life. A run begins with its story's number (<c>lives.hearts</c>, three) and keeps the count in
/// its save. A fall in a fight with more than one heart left costs one, and nothing else: the run goes back to the
/// checkpoint written before the step into that fight (<see cref="CheckpointBeforeFight"/>, held here in memory as
/// well as in the slot), so the node is unbeaten, nothing won or spent in the fight is kept, and the HP, items,
/// cooldowns, stamina and day are what they were on the map. The heart is written the moment the fall is final
/// (<see cref="LoseAHeart"/>), before the fall's beat, so no quit, crash or reload gives it back. The fall that takes
/// the last heart ends the run, as every fall did before. A heart is never won back: no restore of a snapshot (the
/// return, a restart, TwistedReality's rewind) carries an older count.</para>
///
/// <para>The pause menu's restart begins the fight again from its start (<see cref="TryRestartFight"/>): the run as
/// it stood when the arena opened, which is the checkpoint plus the step itself. It costs no heart and writes
/// nothing.</para>
/// </summary>
public partial class RunState
{
    /// <summary>The hearts the run has left; the heart it lives on is one of them. A Testing fight's run has one.</summary>
    public int Hearts { get; private set; } = 1;

    /// <summary>How many hearts a run of this story begins with (<c>lives.hearts</c> of its numeric file).</summary>
    public int HeartsAtStart => Math.Max(1, StoryRow.Numbers.Lives.Hearts);

    /// <summary>How many hearts a row shows: as many as the run began with — a full one for each left, an empty
    /// one for each lost (the fight's HUD, the map).</summary>
    public int HeartsShown => Math.Max(HeartsAtStart, Hearts);

    /// <summary>What the map says once after a fall the run lived through on a heart; "" otherwise. Read and
    /// cleared by the map when it opens.</summary>
    public string LastHeartNote = "";

    // The checkpoint CheckpointBeforeFight wrote before the step into the fight being fought, held in memory: a
    // fall with a heart left returns to it. Never written over by anything the fight does.
    private RunSaveData _beforeTheFight;
    private string _beforeTheFightNode;
    // The run as it stood when the arena of the fight being fought opened: the pause menu's restart begins the
    // fight again from it.
    private RunSaveData _fightBegan;
    private string _fightBeganNode;

    /// <summary>Whether a fall in the fight being fought is paid with a heart: a run's fight (not a test's), more
    /// than one heart left, and the run written before the step into it.</summary>
    public bool CanSpareAHeart =>
        !IsSandbox && !RunFinished && Hearts > 1 && CurrentAdventure != null
        && _beforeTheFight != null && _beforeTheFightNode == CurrentAdventure.NodeId;

    /// <summary>Whether the fight being fought can be begun again from its start: a run's fight whose arena has
    /// opened. (The arena offers it only while the fight is undecided and the fighter stands.)</summary>
    public bool CanRestartFight =>
        !IsSandbox && !RunFinished && CurrentAdventure != null
        && _fightBegan != null && _fightBeganNode == CurrentAdventure.NodeId;

    /// <summary>The line the map shows after a return, and the fall's beat after its cause.</summary>
    public string HeartsLeftLine => $"{Hearts} of {HeartsShown} left";

    /// <summary>A new run's hearts: its story's number.</summary>
    private void StartHearts()
    {
        Hearts = HeartsAtStart;
        LastHeartNote = "";
        ForgetTheFight();
    }

    /// <summary>A loaded save's hearts: what it holds, or its story's starting number for a save from before
    /// hearts. At least one — a run that is saved lives on a heart.</summary>
    private void RestoreHearts(RunSaveData save) => Hearts = Math.Max(1, save.Hearts ?? HeartsAtStart);

    /// <summary>The fight is over, one way or another (decided, quit, a day ended, the run ended or another one
    /// loaded): its checkpoints are spent.</summary>
    private void ForgetTheFight()
    {
        _beforeTheFight = null;
        _beforeTheFightNode = null;
        _fightBegan = null;
        _fightBeganNode = null;
    }

    /// <summary>Holds what <see cref="CheckpointBeforeFight"/> has just written, as it was written.</summary>
    private void HoldTheCheckpoint(RunSaveData written, string nodeId)
    {
        _beforeTheFight = SaveGameService.CloneRunSave(written, includeLastDayCheckpoint: true);
        _beforeTheFightNode = nodeId;
        _fightBegan = null;
        _fightBeganNode = null;
    }

    /// <summary>
    /// The arena of the fight being fought has opened (its first frame, before anything of the fight changes the
    /// run): the run as it stands now is where a restart begins again. That is the checkpoint before the step,
    /// plus the step itself — the stamina it drained, the node visited, a phantom's touch on the way in, and, from
    /// an Eidolon Shelter, the Blessing spent and what it gave.
    /// </summary>
    public void NoteFightBegins()
    {
        if (IsSandbox || Graph == null || RunFinished || CurrentAdventure == null) return;
        if (CurrentAdventure.Kind != NodeKind.Combat && CurrentAdventure.Kind != NodeKind.Boss) return;
        _fightBegan = SaveGameService.CloneRunSave(BuildSaveData(), includeLastDayCheckpoint: true);
        _fightBeganNode = CurrentAdventure.NodeId;
    }

    /// <summary>
    /// A fall is final and a heart pays for it (NODES.gdd §2.2): the heart goes, and the checkpoint written before
    /// the step into this fight — that heart gone — is written to the slot at once, before the fall's beat, so that
    /// no quit, crash or reload gives the heart back. The run in memory stays the fight's until
    /// <see cref="ReturnAfterAFall"/>. False, changing nothing, when no heart can be spared (the last one, a Testing
    /// fight, a fight with no checkpoint).
    /// </summary>
    public bool LoseAHeart()
    {
        if (!CanSpareAHeart) return false;
        Hearts--;
        _beforeTheFight.Hearts = Hearts;
        if (ActiveSaveSlot < 0) ActiveSaveSlot = 0;
        if (!SaveGameService.TryWrite(ActiveSaveSlot, _beforeTheFight, out string error))
            GD.PushError($"[RunState] The heart lost at {_beforeTheFightNode} was not written: {error}");
        LastHeartNote = $"A heart is lost: {HeartsLeftLine}. You wake where you stood before the fight, as if it had not happened.";
        DebugManager.Instance?.LogSystem($"A heart is lost at {_beforeTheFightNode}: {HeartsLeftLine}.");
        return true;
    }

    /// <summary>After the fall's beat: the run as it stood on the map before the step into the fight (the heart
    /// already gone), and the map. Nothing of the fight is kept, the step's stamina is back, the node is unbeaten.</summary>
    public void ReturnAfterAFall()
    {
        if (RunFinished || _beforeTheFight == null) return;
        int hearts = Hearts;
        string note = LastHeartNote;
        RunSaveData then = SaveGameService.CloneRunSave(_beforeTheFight, includeLastDayCheckpoint: true);
        ForgetTheFight();
        HydrateSave(then);
        Hearts = hearts;   // never the snapshot's: a heart is not won back
        LastHeartNote = note;
        ReturnToMap();
    }

    /// <summary>
    /// The pause menu's restart (the owner, 2026-12-14: "The player can also esc and restart the level, which will
    /// not cost a heart"): the fight being fought begins again from its start. The run goes back to how it stood
    /// when the arena opened (<see cref="NoteFightBegins"/>: every wound, cooldown, item used, core picked up and
    /// DD let go of in the fight undone), the same handshake opens the same node's arena again — the same map, the
    /// same mission, the same seed's streams — and nothing is written: the slot still holds the run from before the
    /// step, so a quit from the restarted fight wakes there. No heart is spent. False, with the reason, when the
    /// fight cannot be begun again.
    /// </summary>
    public bool TryRestartFight(out string reason)
    {
        reason = null;
        if (!CanRestartFight)
        {
            reason = "This fight cannot be begun again.";
            return false;
        }
        AdventureContext fight = CurrentAdventure;
        int hearts = Hearts;
        HydrateSave(SaveGameService.CloneRunSave(_fightBegan, includeLastDayCheckpoint: true));
        Hearts = hearts;
        CurrentAdventure = fight;   // HydrateSave forgets the handshake; the fight is the same one
        DebugManager.Instance?.LogSystem($"The fight at {fight.NodeId} begins again.");
        GetTree().Paused = false;
        GetTree().ChangeSceneToFile("res://Scenes/Arena.tscn");
        return true;
    }
}
