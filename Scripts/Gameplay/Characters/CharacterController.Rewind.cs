using Godot;

/// <summary>
/// A fighter on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift): the
/// player's body whoever it is, and a BOSS, which is a protagonist's class on the Foe side.
/// The tape keeps where the body is; this adds both velocity channels, so it goes on from a
/// point of its path with the momentum it had there, its HP at that moment (read by
/// Pixolotl's arrival heal — HP itself is never wound back) and its facing. A body that is
/// down is off the tape, and a respawn starts a new one.
/// </summary>
public partial class CharacterController : IRewindable
{
    private const int RewindFacesLeft = 1;

    public RewindKind RewindKind => RewindKind.Body;
    public bool RewindLive => !_dead;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _intentVel;
        state.V1 = _externalVel;
        state.F0 = CurrentHP;
        state.Flags = Facing < 0f ? RewindFacesLeft : 0;
    }

    public void RestoreRewind(in RewindState state)
    {
        RestoreMovementVelocityState(state.V0, state.V1);
        ScrubRewind(in state);
    }

    /// <summary>Travelling back she faces the way she faced then: the tape runs her backwards.</summary>
    public void ScrubRewind(in RewindState state)
    {
        Facing = (state.Flags & RewindFacesLeft) != 0 ? -1f : 1f;
        if (Sprite != null) Sprite.FlipH = Facing < 0f;
    }
}
