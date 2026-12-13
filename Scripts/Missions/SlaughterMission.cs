using Godot;
using Fableland.Map;
using Fableland.Run;

namespace Fableland.Missions;

/// <summary>
/// Slaughter (NODES §4.1/§4.3): clear a set number of enemy waves within the time limit. Wave
/// n+1 spawns only when wave n is fully dead. Wave size = 3 + nodeLevel; the FINAL wave is
/// fought at foe level +1, capped at 8 (report Q5, NODES §4.3). This mission OWNS the spawner
/// (ambient trickle off) and drives waves through it. All waves cleared ⇒ the player picks a
/// reward (+10 ATK or +10 DEF); timer expiry ⇒ Failed (survivable).
///
/// A wave is cleared by kills. A foe that leaves unbeaten — a soul used up on its victim
/// (KingdomOfHorror.gdd §4: not a kill) — is owed: the mission spawns one more for its wave.
/// </summary>
public sealed class SlaughterMission : Mission
{
    private GameManager _arena;
    private int _totalWaves;
    private int _waveSize;
    private int _foeLevel;
    private float _timer;

    private int _waveIndex;          // 1-based index of the wave currently live
    private int _owed;               // wave foes that left unbeaten since the last tick
    private bool _awaitingChoice;
    private bool _chosen;
    private bool _atkChoice;

    /// <summary>Final-wave foe level: current foe level +1, capped at 8 (NODES §4.3). One place.</summary>
    public static int FinalWaveLevel(int foeLevel) => Mathf.Min(8, foeLevel + 1);

    public override void Setup(GameManager arena, int nodeLevel, DetRandom rng)
    {
        _arena = arena;
        _totalWaves = MissionTable.SlaughterWaves(nodeLevel);
        _waveSize = 3 + nodeLevel;
        _foeLevel = arena.FoeLevel;
        _timer = MissionTable.TimeLimit(nodeLevel);

        arena.Spawner.Enabled = false;   // mission owns spawning
        arena.Spawner.FoeUsedUp += _ => _owed++;
        SpawnWave(1);
    }

    public override void Tick(float dt)
    {
        if (_awaitingChoice)
        {
            if (_chosen) Status = MissionStatus.Succeeded;   // timer frozen while choosing
            return;
        }

        _timer -= dt;
        if (_timer <= 0f) { Status = MissionStatus.Failed; return; }

        // Before the count: a used-up soul may have been the wave's last, and it was no kill.
        if (_owed > 0)
        {
            int owed = _owed;
            _owed = 0;
            _arena.Spawner.SpawnWave(owed, WaveLevel(_waveIndex));
        }

        if (_arena.Spawner.LiveFoeCount() == 0)
        {
            if (_waveIndex >= _totalWaves) _awaitingChoice = true;   // all clear → pick reward
            else SpawnWave(_waveIndex + 1);
        }
    }

    private void SpawnWave(int index)
    {
        _waveIndex = index;
        _arena.Spawner.SpawnWave(_waveSize, WaveLevel(index));
    }

    private int WaveLevel(int index) => index == _totalWaves ? FinalWaveLevel(_foeLevel) : _foeLevel;

    /// <summary>A wave ends with its last foes, and those hide: from this many left, each is marked.</summary>
    public const int MarkedLastFoes = 3;

    /// <summary>The wave's last foes (<see cref="MarkedLastFoes"/> or fewer): the ones a wave waits on.</summary>
    public override void CollectGoalMarks(System.Collections.Generic.List<GoalMark> marks)
    {
        if (_awaitingChoice || _arena == null) return;
        // Asked every frame: the count costs nothing, and the list is only made for a wave's last few.
        SceneTree tree = _arena.GetTree();
        int alive = tree.GetNodeCountInGroup("foe");
        if (alive == 0 || alive > MarkedLastFoes) return;
        foreach (Node node in tree.GetNodesInGroup("foe"))
            if (node is BaseFoe foe && GodotObject.IsInstanceValid(foe)) marks.Add(new GoalMark(foe.GlobalPosition, GoalMarkKind.Foe));
    }

    public override bool NeedsRewardChoice => _awaitingChoice && !_chosen;
    public override void ChooseReward(bool atk) { _atkChoice = atk; _chosen = true; }

    public override RewardBundle Reward() =>
        _atkChoice ? new RewardBundle { AtkBonus = 10 } : new RewardBundle { DefBonus = 10 };

    public override string ProgressText =>
        _awaitingChoice ? "All waves cleared — choose your reward"
                        : $"Wave {_waveIndex}/{_totalWaves}";
    public override bool HasTimer => true;
    public override float TimeRemaining => _timer;
}
