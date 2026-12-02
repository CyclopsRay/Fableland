/// <summary>
/// PumpKing's head on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift): its
/// velocity and its age — since v0.15 a head only flies, and bursts on the first thing it
/// touches. A head that has gone off is off the tape. Wound back past the throw it does not
/// blast: it is simply resolved, as after any other ending — whoever is waiting on it is told
/// (his reload starts), and nothing is hit. <c>ExplodedBy</c> then reads <c>"rewind"</c>.
/// </summary>
public partial class PumpKingHead : IRewindable
{
    public const string RewoundBy = "rewind";

    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => _side;
    public bool RewindLive => _initialized && !_exploded;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _velocity;
        state.F0 = _age;
    }

    public void RestoreRewind(in RewindState state)
    {
        _velocity = state.V0;
        _age = state.F0;
        ScrubRewind(in state);
    }

    /// <summary>The roll art flips with its travel; going back it shows the way it flew.</summary>
    public void ScrubRewind(in RewindState state)
    {
        if (_sprite != null) _sprite.FlipH = state.V0.X < 0f;
    }

    public void UnspawnRewind()
    {
        if (_exploded) return;
        _exploded = true;
        ExplodedBy = RewoundBy;
        _onResolved?.Invoke();
        QueueFree();
    }
}
