using Godot;
using Fableland.Map;

namespace Fableland.Missions;

/// <summary>
/// The arena's foe-spawning service (S2, C1–C3). Owned by <see cref="GameManager"/> and
/// ticked by it; a mission configures it (on/off, cap, wave spawns). All randomness flows
/// from a deterministic sub-stream, and every spawned foe is handed a seeded
/// <see cref="RandomNumberGenerator"/> derived from it (C2). Crabs get their BabyCrabScene
/// injected (C3, cyclic-resource caveat); seagulls spawn a few metres up, each at a height of its
/// own (C1, <see cref="SeagullSky"/>); a soul, the third
/// kind (KingdomOfHorror.gdd §7.1), appears at any enemy marker, which becomes its haunt. Every foe
/// it deals is made one of its kind once placed (<see cref="BaseFoe.Vary"/>, FOES.gdd §2a): from a
/// stream of the foe's own, so not one draw of this spawner's moves.
/// </summary>
public sealed class FoeSpawner
{
    private readonly GameManager _arena;
    private readonly DetRandom _rng;

    /// <summary>Periodic spawner on/off. Slaughter/Boss disable it and drive waves themselves.</summary>
    public bool Enabled = true;
    /// <summary>Combat-wide start gate owned by the Arena. It applies to every foe source,
    /// including mission waves, so a universal countdown cannot be bypassed.</summary>
    public bool SpawnGateOpen { get; private set; }
    public int Cap = 6;                 // gates ONLY the periodic spawner (FOES §11)
    /// <summary>Current authored prototype cadence: one ambient foe every four seconds.</summary>
    public float Interval = 4f;
    private int _crabWeight = 60;
    private int _seagullWeight = 40;
    private int _soulWeight;
    private float _timer;

    /// <summary>The weights it spawns by now (read-only, for checks and tools).</summary>
    public int CrabWeight => _crabWeight;
    public int SeagullWeight => _seagullWeight;
    public int SoulWeight => _soulWeight;

    /// <summary>A foe this spawner made left the fight unbeaten — a soul used up on its victim
    /// (KingdomOfHorror.gdd §4): gone, but not a kill. A mission that counts kills owes one more.</summary>
    public event System.Action<BaseFoe> FoeUsedUp;
    private readonly System.Collections.Generic.List<(int Count, int Level)> _deferredWaves = new();

    public FoeSpawner(GameManager arena, DetRandom rng)
    {
        _arena = arena;
        _rng = rng;
        _timer = Interval; // first ambient foe arrives after one full authored interval
    }

    /// <summary>
    /// Apply the selected map's level composition. Values are weights, not probabilities; invalid
    /// entries retain the safe legacy 60/40 mix. Eligibility is resolved separately from map
    /// spawn markers, so a type is never generated only to discover it has no valid nest.
    /// </summary>
    public void SetComposition(int crabWeight, int seagullWeight, int soulWeight = 0)
    {
        if (crabWeight < 0 || seagullWeight < 0 || soulWeight < 0 || crabWeight + seagullWeight + soulWeight <= 0) return;
        _crabWeight = crabWeight;
        _seagullWeight = seagullWeight;
        _soulWeight = soulWeight;
    }

    /// <summary>Periodic trickle spawn (the ambient arena population).</summary>
    public void Tick(float dt)
    {
        if (!Enabled || !SpawnGateOpen) return;
        _timer -= dt;
        if (_timer <= 0f)
        {
            _timer = Interval;
            if (LiveFoeCount() < Cap) SpawnOne(_arena.FoeLevel);
        }
    }

    /// <summary>Foes currently alive in the arena (group "foe"). Boss adds count too (fine —
    /// the cap only throttles the ambient trickle); DestroyObjectives do NOT (they leave the
    /// group in _Ready so they can't starve the cap — review fix, v0.5.0).</summary>
    public int LiveFoeCount() => _arena.GetTree().GetNodesInGroup("foe").Count;

    /// <summary>Spawn a whole wave at once (Slaughter/Boss adds), using the selected map mix.</summary>
    public void SpawnWave(int count, int level)
    {
        if (count <= 0) return;
        if (!SpawnGateOpen)
        {
            _deferredWaves.Add((count, level));
            return;
        }
        SpawnWaveNow(count, level);
    }

    /// <summary>Open the universal pre-combat gate and flush mission waves requested during setup.</summary>
    public void OpenSpawnGate()
    {
        if (SpawnGateOpen) return;
        SpawnGateOpen = true;
        foreach ((int count, int level) in _deferredWaves) SpawnWaveNow(count, level);
        _deferredWaves.Clear();
    }

    private void SpawnWaveNow(int count, int level)
    {
        for (int i = 0; i < count; i++) SpawnOne(level);
    }

    /// <summary>
    /// Spawn a single foe using this map's weights after filtering types that have no eligible
    /// nest. Crab and seagull instances capture their final spawn origin on their first physics
    /// frame, so that selected marker is also their patrol nest.
    /// </summary>
    public BaseFoe SpawnOne(int level)
    {
        if (!SpawnGateOpen) return null;
        bool crabAllowed = _arena.HasFoeSpawnFor(aerial: false);
        bool seagullAllowed = _arena.HasFoeSpawnFor(aerial: true);
        // A mix with souls in it chooses among three; one without draws exactly as before souls
        // existed, so no seed of a world without souls deals another foe (KingdomOfHorror.gdd §2.4).
        if (_soulWeight > 0 && _arena.HasSoulSpawn())
            return SpawnByWeight(level, crabAllowed ? _crabWeight : 0, seagullAllowed ? _seagullWeight : 0, _soulWeight);
        if (!crabAllowed && !seagullAllowed) return null;
        if (!crabAllowed) return SpawnSeagull(level);
        if (!seagullAllowed) return SpawnCrab(level);

        int total = _crabWeight + _seagullWeight;
        bool crab = _rng.Range(1, total) <= _crabWeight;
        return crab ? SpawnCrab(level) : SpawnSeagull(level);
    }

    /// <summary>One weighted draw among the kinds that may spawn here (weight above 0); a single
    /// such kind spawns without a draw.</summary>
    private BaseFoe SpawnByWeight(int level, int crab, int seagull, int soul)
    {
        int total = crab + seagull + soul;
        if (total <= 0) return null;
        if (crab == total) return SpawnCrab(level);
        if (seagull == total) return SpawnSeagull(level);
        if (soul == total) return SpawnSoul(level);
        int roll = _rng.Range(1, total);
        if (roll <= crab) return SpawnCrab(level);
        if (roll <= crab + seagull) return SpawnSeagull(level);
        return SpawnSoul(level);
    }

    /// <summary>A soul at any enemy marker (no terrain stops it): where it appears is its haunt.</summary>
    public SoulFoe SpawnSoul(int level)
    {
        if (!SpawnGateOpen) return null;
        if (_arena.SoulScene == null) return null;
        var foe = _arena.SoulScene.Instantiate<SoulFoe>();
        SeedRng(foe);
        foe.UsedUp += OnUsedUp;
        _arena.Entities.AddChild(foe);
        foe.GlobalPosition = _arena.RandomSoulSpawn(_rng);
        foe.Vary();                                   // one of its kind (FOES §2a), from its own stream, once placed
        foe.Init(level);
        return foe;
    }

    private void OnUsedUp(BaseFoe foe) => FoeUsedUp?.Invoke(foe);

    public CrabFoe SpawnCrab(int level)
    {
        if (!SpawnGateOpen) return null;
        if (_arena.CrabScene == null) return null;
        var foe = _arena.CrabScene.Instantiate<CrabFoe>();
        SeedRng(foe);
        _arena.Entities.AddChild(foe);               // _Ready runs here (uses seeded Rng)
        foe.GlobalPosition = _arena.RandomFoeSpawn(_rng, aerial: false);
        foe.BabyCrabScene = _arena.CrabScene;         // C3: inject for spawn-on-death
        foe.Vary();                                   // one of its kind (FOES §2a): its feet stay where they were put
        foe.Init(level);                              // Init AFTER AddChild (caveat)
        return foe;
    }

    public SeagullFoe SpawnSeagull(int level)
    {
        if (!SpawnGateOpen) return null;
        if (_arena.SeagullScene == null) return null;
        var foe = _arena.SeagullScene.Instantiate<SeagullFoe>();
        SeedRng(foe);
        _arena.Entities.AddChild(foe);
        foe.GlobalPosition = _arena.RandomFoeSpawn(_rng, aerial: true, placing: foe);   // C1: at a height of its own
        foe.Vary();                                   // one of its kind (FOES §2a), after its place is chosen
        foe.Init(level);
        return foe;
    }

    // Seed the foe's RNG from the deterministic stream BEFORE AddChild (foe._Ready reads it).
    private void SeedRng(BaseFoe foe)
    {
        foe.Rng = new RandomNumberGenerator { Seed = _rng.NextULong() };
    }
}
