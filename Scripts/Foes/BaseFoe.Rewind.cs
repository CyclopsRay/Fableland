using Godot;

/// <summary>
/// A foe on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift): it is walked
/// back along its own path, and goes on from there with the motion it had. Its mind is not on
/// the tape — while the tape runs back its tick is off, so it neither sees nor strikes, and
/// afterwards it thinks again from where it stands. Its HP, its statuses and its cooldowns stay
/// as they are.
/// </summary>
public partial class BaseFoe : IRewindable
{
    private const int RewindFacesLeft = 1;

    public RewindKind RewindKind => RewindKind.Body;
    public bool RewindLive => _initialized && !_dead;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = IntentVel;
        state.V1 = ExternalVel;
        state.F0 = Dir;
        state.Flags = FacingDir < 0f ? RewindFacesLeft : 0;
    }

    public void RestoreRewind(in RewindState state)
    {
        IntentVel = state.V0;
        ExternalVel = state.V1;
        Velocity = IntentVel + ExternalVel;
        Dir = state.F0;
        ScrubRewind(in state);
    }

    public void ScrubRewind(in RewindState state)
    {
        FacingDir = (state.Flags & RewindFacesLeft) != 0 ? -1f : 1f;
        if (Sprite != null && state.F0 != 0f) Sprite.FlipH = state.F0 < 0f;
    }
}
