/// <summary>
/// A bubble on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift). Its path
/// is a function of its age, so its age is all it adds: wound back, it is where that age puts
/// it, and it goes on from there. Its lifetime hit registry is not on the tape — a target it
/// has hit stays hit. A pooled bubble is off the tape; wound back past its launch it returns
/// to the pool.
/// </summary>
public partial class PixolotlBubble : IRewindable
{
    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => CombatSide.Player;
    public bool RewindLive => _active;

    public void CaptureRewind(ref RewindState state) => state.F0 = _age;

    public void RestoreRewind(in RewindState state)
    {
        _age = state.F0;
        ApplyAge();
    }

    public void UnspawnRewind() => Deactivate();
}
