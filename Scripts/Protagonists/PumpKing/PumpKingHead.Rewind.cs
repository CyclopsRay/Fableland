using Godot;

/// <summary>
/// PumpKing's head on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift): its
/// velocity, its age and whether it has touched down. A head that has gone off is off the tape.
/// Wound back past the throw it does not blast: it is simply his again — whoever is waiting on
/// it is told it is resolved, as after any other ending.
/// </summary>
public partial class PumpKingHead : IRewindable
{
    private const int RewindGrounded = 1;

    public RewindKind RewindKind => RewindKind.Shot;
    public bool RewindLive => _initialized && !_exploded;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _velocity;
        state.F0 = _age;
        state.F1 = _stillTimer;
        state.Flags = _grounded ? RewindGrounded : 0;
    }

    public void RestoreRewind(in RewindState state)
    {
        _velocity = state.V0;
        _age = state.F0;
        _stillTimer = state.F1;
        _grounded = (state.Flags & RewindGrounded) != 0;
    }

    public void UnspawnRewind()
    {
        if (_exploded) return;
        _exploded = true;
        _onResolved?.Invoke();
        QueueFree();
    }
}
