using Godot;

namespace Fableland.Items;

/// <summary>
/// DD, let go, on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift): it is
/// crawled back along its path and goes on the way it was heading. What it has devoured stays
/// devoured.
/// </summary>
public partial class DdCreature : IRewindable
{
    public RewindKind RewindKind => RewindKind.Body;
    public CombatSide? RewindSide => Side;
    public bool RewindLive => !_reclaimed;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = Velocity;
        state.F0 = Direction;
        state.F1 = _falling;
    }

    public void RestoreRewind(in RewindState state)
    {
        Velocity = state.V0;
        Direction = state.F0;
        _falling = state.F1;
        QueueRedraw();
    }
}
