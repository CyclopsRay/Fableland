/// <summary>
/// A prison pumpkin on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift):
/// its velocity, how far it has grown and how long it has flown. One that has burst is off the
/// tape.
/// </summary>
public partial class PrisonPumpkin : IRewindable
{
    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => _side;
    public bool RewindLive => _begun && !_done;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _velocity;
        state.F0 = _grow;
        state.F1 = _age;
    }

    public void RestoreRewind(in RewindState state)
    {
        _velocity = state.V0;
        _grow = state.F0;
        _age = state.F1;
        QueueRedraw();
    }
}
