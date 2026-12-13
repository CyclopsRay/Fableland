// The two waves that cross a field, on its tape (RewindTimeline; Pixolotl.gdd, Shift). A wave
// is a piece of the fight rather than a shot: wound back to where it rose it waits there and
// comes again — the tape pushes it back, it does not take it away. Which bodies it has hit is
// not wound back.

/// <summary>The tsunami: where it is, and its age, which drives only its water's motion.</summary>
public partial class TsunamiHazard : IRewindable
{
    public RewindKind RewindKind => RewindKind.Body;
    public bool RewindLive => !_finished;
    public void CaptureRewind(ref RewindState state) => state.F0 = _age;
    public void RestoreRewind(in RewindState state) => _age = state.F0;
}

/// <summary>The Styx tide: its age drives only its foam.</summary>
public partial class StyxTideHazard : IRewindable
{
    public RewindKind RewindKind => RewindKind.Body;
    public bool RewindLive => !_finished;
    public void CaptureRewind(ref RewindState state) => state.F0 = _age;
    public void RestoreRewind(in RewindState state) => _age = state.F0;
}
