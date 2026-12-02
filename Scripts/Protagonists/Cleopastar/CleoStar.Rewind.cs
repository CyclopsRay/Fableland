using Godot;

/// <summary>
/// Cleopastar's star on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift):
/// which leg of its life it is on (flight, hover, fall, glide), its heading, how far it has
/// flown and its clocks. A star that is resolving as a blackhole is off the tape. That its
/// flight ended is an outcome and stays told: a star wound back into flight hovers again
/// without telling its thrower twice.
/// </summary>
public partial class CleoStar : IRewindable
{
    private const int RewindMotionMask = 7;
    private const int RewindReleaseBuffered = 8;

    public RewindKind RewindKind => RewindKind.Shot;
    public bool RewindLive => !_blackholeSequence;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _direction;
        state.V1 = new Vector2(_hoverRemaining, _glideElapsed);
        state.F0 = _travelled;
        state.F1 = _lifeRemaining;
        state.Flags = (int)_motion | (_releaseBuffered ? RewindReleaseBuffered : 0);
    }

    public void RestoreRewind(in RewindState state)
    {
        var motion = (Motion)(state.Flags & RewindMotionMask);
        bool changed = motion != _motion;
        _motion = motion;
        _direction = state.V0;
        _lastDirection = _direction;
        _hoverRemaining = state.V1.X;
        _glideElapsed = state.V1.Y;
        _travelled = state.F0;
        _lifeRemaining = state.F1;
        _releaseBuffered = (state.Flags & RewindReleaseBuffered) != 0;
        if (changed) RefreshCollisionAndVolume();
        QueueRedraw();
    }
}
