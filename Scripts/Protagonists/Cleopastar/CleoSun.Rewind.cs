using Godot;

/// <summary>
/// Cleopastar's sun on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift), since
/// round 2 made it move (Nut's Decree shoots it): whether it is on its way, its heading, how long
/// it has flown, and its clocks. Wound back it flies its line again from there. Only a shining sun
/// is on the tape — its flare is an outcome, and so are the stars it absorbed (it keeps its level).
/// Wound back past its making it waits where it was made (a body, not a shot: the star it was made
/// from does not come back).
/// </summary>
public partial class CleoSun : IRewindable
{
    private const int RewindGliding = 1;

    public RewindKind RewindKind => RewindKind.Body;
    // Whose it is (IRewindable.RewindSide, added beside this file in parallel): her side. So
    // Pixolotl's Shift, which takes her side's shots, leaves this body in the present, and her
    // ultimate, which catches what is not hers, never takes it.
    public CombatSide? RewindSide => _side;
    public bool RewindLive => _begun && Stage == Phase.Shining;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _glideDirection;
        state.F0 = _glideElapsed;
        state.F1 = _life;
        state.F2 = _age;
        state.Flags = _gliding ? RewindGliding : 0;
    }

    public void RestoreRewind(in RewindState state)
    {
        _glideDirection = state.V0.LengthSquared() > 1e-6f ? state.V0 : Vector2.Right;
        _glideElapsed = state.F0;
        _life = state.F1;
        _age = state.F2;
        _gliding = (state.Flags & RewindGliding) != 0;
        _previousPosition = GlobalPosition;
        QueueRedraw();
    }
}
