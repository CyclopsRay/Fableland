using Godot;

namespace Fableland.Bosses;

// What the zone-6 bosses throw, on the field's tape (RewindTimeline; Pixolotl.gdd, Shift).
// Each adds the counters its own tick spends, so that from any point of its path it goes on
// as it did; none of their hit registries is wound back. Kept in one file: five small things
// of one family, none of which knows the tape exists.

/// <summary>The Ferryman's coin: its velocity and what is left of its life.</summary>
public partial class ObolCoin : IRewindable
{
    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => _side;
    public bool RewindLive => !_spent;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _velocity;
        state.F0 = _life;
    }

    public void RestoreRewind(in RewindState state)
    {
        _velocity = state.V0;
        _life = state.F0;
    }

    public void UnspawnRewind()
    {
        _spent = true;
        QueueFree();
    }
}

/// <summary>The Asura's vajra: how far it still flies out, whether it has turned, its life.
/// Wound back past its turn it is on its way out again.</summary>
public partial class Vajra : IRewindable
{
    private const int RewindReturning = 1;

    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => _side;

    public void CaptureRewind(ref RewindState state)
    {
        state.F0 = _outLeft;
        state.F1 = _life;
        state.Flags = _returning ? RewindReturning : 0;
    }

    public void RestoreRewind(in RewindState state)
    {
        _outLeft = state.F0;
        _life = state.F1;
        _returning = (state.Flags & RewindReturning) != 0;
    }
}

/// <summary>The Asura's fire wave: the reach it has left.</summary>
public partial class WrathFireWave : IRewindable
{
    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => _side;
    public void CaptureRewind(ref RewindState state) => state.F0 = _left;
    public void RestoreRewind(in RewindState state) => _left = state.F0;
}

/// <summary>Māra's noose: the reach it has left. One that has closed is off the tape.</summary>
public partial class MaraNoose : IRewindable
{
    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => _side;
    public bool RewindLive => !_done;
    public void CaptureRewind(ref RewindState state) => state.F0 = _left;
    public void RestoreRewind(in RewindState state) => _left = state.F0;

    public void UnspawnRewind()
    {
        _done = true;
        QueueFree();
    }
}

/// <summary>Māra's chain hook, real or false: the reach it has left and when it arrives.</summary>
public partial class ChainHook : IRewindable
{
    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => _owner != null && IsInstanceValid(_owner) ? _owner.Side : CombatSide.Foe;
    public bool RewindLive => !_faded;

    public void CaptureRewind(ref RewindState state)
    {
        state.F0 = _left;
        state.F1 = _arriveIn;
    }

    public void RestoreRewind(in RewindState state)
    {
        _left = state.F0;
        _arriveIn = state.F1;
    }
}
