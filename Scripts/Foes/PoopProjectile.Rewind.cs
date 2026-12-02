/// <summary>
/// A seagull's poop on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift):
/// its velocity and what is left of its life. The puddle it leaves is not a thing in flight
/// and is not on the tape.
/// </summary>
public partial class PoopProjectile : IRewindable
{
    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => CombatSide.Foe;
    public bool RewindLive => !_spent;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _vel;
        state.F0 = _life;
    }

    public void RestoreRewind(in RewindState state)
    {
        _vel = state.V0;
        _life = state.F0;
    }

    public void UnspawnRewind()
    {
        _spent = true;
        QueueFree();
    }
}
