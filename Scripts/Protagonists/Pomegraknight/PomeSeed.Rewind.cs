/// <summary>
/// A Pome seed on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift): its
/// velocity and what is left of its life, so that from any point of its arc it falls as it did.
/// A seed that has resolved is off the tape. Its wave's hit registry is not wound back.
/// </summary>
public partial class PomeSeed : IRewindable
{
    public RewindKind RewindKind => RewindKind.Shot;
    public bool RewindLive => !_resolved;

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
        _resolved = true;
        QueueFree();
    }
}
