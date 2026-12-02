/// <summary>
/// Sifu Pangda's bottle on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift).
/// It flies straight at a fixed speed, so what is left of its life is all it adds.
/// </summary>
public partial class PangdaBottle : IRewindable
{
    public RewindKind RewindKind => RewindKind.Shot;
    public CombatSide? RewindSide => CombatSide.Player;
    public bool RewindLive => _initialized;

    public void CaptureRewind(ref RewindState state) => state.F0 = _remainingLifetime;
    public void RestoreRewind(in RewindState state) => _remainingLifetime = state.F0;
}
