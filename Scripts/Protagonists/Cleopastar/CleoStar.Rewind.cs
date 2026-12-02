using Godot;

/// <summary>
/// Cleopastar's star on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift):
/// which leg of its life it is on (flight, hover, fall, glide), its heading, how far it has
/// flown and its clocks. Wound back from its hover into its flight it flies out again, and
/// hovers again without telling its thrower twice (that its flight ended is an outcome, and
/// stays told). Wound back past its launch it leaves as an absorbed star does: without
/// exploding.
///
/// Not on the tape: a sun's hold on it (the sun decides that again every tick), and the sun,
/// the blackhole, the laser and the white hole themselves — a sun and a laser stay where they
/// are, and the blackhole is a realm's door (Pixolotl.gdd, The field's tape).
/// </summary>
public partial class CleoStar : IRewindable
{
    private const int RewindMotionMask = 7;
    private const int RewindReleaseBuffered = 8;

    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => CombatSide.Player;
    public bool RewindLive => !_absorbed;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _direction;
        state.V1 = new Vector2(_hoverRemaining, _glideElapsed);
        state.F0 = _travelled;
        state.F1 = _lifeRemaining;
        state.F2 = _terrainCollisionWaiverRemaining;
        state.Flags = (int)_motion | (_releaseBuffered ? RewindReleaseBuffered : 0);
    }

    public void RestoreRewind(in RewindState state)
    {
        _motion = (Motion)(state.Flags & RewindMotionMask);
        _direction = state.V0;
        _lastDirection = _direction;
        _hoverRemaining = state.V1.X;
        _glideElapsed = state.V1.Y;
        _travelled = state.F0;
        _lifeRemaining = state.F1;
        _terrainCollisionWaiverRemaining = state.F2;
        _releaseBuffered = (state.Flags & RewindReleaseBuffered) != 0;
        _previousPosition = GlobalPosition;
        _trailCount = 0;                 // a glider's tail is of the flight it has now
        _trailHead = 0;
        RefreshVolume();                 // the shapes and the star volume follow the leg
        QueueRedraw();
    }

    public void UnspawnRewind() => Absorb();
}
