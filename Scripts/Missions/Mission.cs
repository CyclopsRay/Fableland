using Fableland.Map;
using Fableland.Run;

namespace Fableland.Missions;

/// <summary>Mission lifecycle state (T30 §3). Only a BOSS timer expiry is fatal — see
/// <see cref="Mission.FatalTimeout"/>; every other Failed is survivable (NODES §2.3).</summary>
public enum MissionStatus { Running, Succeeded, Failed }

/// <summary>
/// Strategy object for a combat node's goal (T30 §3, NODES §4). The arena
/// (<see cref="GameManager"/>) instantiates one by <see cref="MissionType"/>, calls
/// <see cref="Setup"/> once, then <see cref="Tick"/> each frame, and reads the HUD-facing
/// props below. Missions are ORCHESTRATION (T00): they touch gameplay + data (spawn foes,
/// place entities, read the player) but NEVER the HUD — GameManager polls these read-props
/// and forwards to the HUD, and forwards button presses back in (reward choice).
/// </summary>
public abstract class Mission
{
    public MissionStatus Status { get; protected set; } = MissionStatus.Running;

    /// <summary>Configure from the node level + the mission's own deterministic RNG sub-stream.</summary>
    public abstract void Setup(GameManager arena, int nodeLevel, DetRandom rng);

    /// <summary>Advance the mission by dt seconds (called from GameManager._Process while Running).</summary>
    public abstract void Tick(float dt);

    /// <summary>What the run gains on success (applied by RunState.ReportGoal). Cores that are
    /// credited progressively on pickup are NOT repeated here (avoid double-count).</summary>
    public abstract RewardBundle Reward();

    // ── HUD read-props (GameManager polls; missions never GetNode into the HUD) ──────
    public virtual string ProgressText => "";
    public virtual bool HasTimer => false;
    public virtual float TimeRemaining => 0f;

    // Secondary HP bar (protect core / boss). Hidden unless HasSecondaryBar is true.
    public virtual bool HasSecondaryBar => false;
    public virtual float SecondaryValue => 0f;
    public virtual float SecondaryMax => 1f;
    public virtual string SecondaryLabel => "";
    /// <summary>Share of the secondary bar drawn in gold — a part of it only a rule of the fight
    /// can open (Māra's lock, Docs/Mara.gdd §7.2). 0 for none.</summary>
    public virtual float SecondaryNotch => 0f;

    /// <summary>The boss bar (Docs/HUD.gdd §3) for a fight against a boss, or null: no boss on the field yet,
    /// or none in this mission.</summary>
    public virtual BossBarState? BossBar => null;

    /// <summary>Where this mission's goal is on the field now — what the player is after: the cores to
    /// pick up, the core to defend, the objectives, a wave's last foes, the boss. The HUD points at
    /// each one that is off the screen (Docs/HUD.gdd §7). Append to <paramref name="marks"/>; nothing
    /// while there is nothing to go to.</summary>
    public virtual void CollectGoalMarks(System.Collections.Generic.List<GoalMark> marks) { }

    /// <summary>A line the HUD should toast now — a boss's signature saying what changed (a
    /// turn of Māra's wheel) — or null. Draining: GameManager polls it every frame.</summary>
    public virtual string ConsumeAnnouncement() => null;

    // ── Signals GameManager acts on ──────────────────────────────────────────────────

    /// <summary>Boss-only: the timer ran out. GameManager turns this into EndRun(BossTimer)
    /// (permadeath) when a run exists, instead of the normal survivable Failed flow.</summary>
    public virtual bool FatalTimeout => false;

    /// <summary>LV6 boss: killing it wins the run (EndRun(Victory)).</summary>
    public virtual bool IsFinalBoss => false;

    /// <summary>Slaughter: success is pending a +10 ATK / +10 DEF choice. While true, GameManager
    /// shows a 2-button choice UI; Status stays Running until <see cref="ChooseReward"/> is called.</summary>
    public virtual bool NeedsRewardChoice => false;
    public virtual void ChooseReward(bool atk) { }

    /// <summary>What the HUD says when the goal is achieved in a run.</summary>
    public virtual string SuccessToast => "Goal achieved!";

    /// <summary>Called once by GameManager the moment the mission stops Running, however it
    /// ended (won, lost, debug-forced). For entities the mission staged that must not fight
    /// on past the result — a boss still standing after a debug skip.</summary>
    public virtual void OnResolved() { }

    /// <summary>QA cheat (40-QA §1): force the goal to Succeeded. Debug builds only — called by
    /// GameManager on F9. Skips any pending reward choice (the mission's default reward applies).</summary>
    public void DebugForceComplete() => Status = MissionStatus.Succeeded;

    /// <summary>The fight is lost though the mission's own rule has not decided it: the
    /// player fell in a fight the run survives (a zone-6 mini-boss, Docs/Zone6.gdd §3).</summary>
    public void Concede() { if (Status == MissionStatus.Running) Status = MissionStatus.Failed; }
}
