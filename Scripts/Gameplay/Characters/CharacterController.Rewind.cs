using Godot;

/// <summary>
/// A fighter on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift and
/// Ultimate): the player's body whoever it is, and a BOSS, which is a protagonist's class on
/// the Foe side. The tape keeps where the body is; this adds both velocity channels, so it
/// goes on from a point of its path with the momentum it had there, its HP at that moment and
/// its facing. A body that is down is off the tape, and a respawn starts a new one.
///
/// HP is recorded but a rewind does not give it back: Pixolotl's Shift only reads it (her
/// arrival heal), and her ultimate winds it DOWN only (<see cref="WindHpDown"/>). The same
/// ultimate holds a body's HP still while it winds it back (<see cref="IHpHold"/>): the gate
/// is <see cref="HeldHp"/>, which every write to <see cref="CurrentHP"/> passes.
/// </summary>
public partial class CharacterController : IRewindable, IHpHold
{
    private const int RewindFacesLeft = 1;

    private int _hpHolds;
    private float _hpBanked;

    public RewindKind RewindKind => RewindKind.Body;
    public bool RewindLive => !_dead;
    public CombatSide? RewindSide => Side;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = _intentVel;
        state.V1 = _externalVel;
        state.F0 = _hpNow;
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

    /// <summary>HP follows the tape downward only, and never below a floor that holds it up
    /// (a boss's phase line). It is the tape's own doing, so it does not go through the hold.</summary>
    public void WindHpDown(in RewindState state)
    {
        if (_dead || state.F0 <= 0f || state.F0 >= _hpNow) return;
        _hpNow = Mathf.Max(Mathf.Min(HpFloor, _hpNow), state.F0);
        NotifyHpChanged();
    }

    // ── The HP hold ─────────────────────────────────────────────────────────────────
    public bool HpHeld => _hpHolds > 0;
    public float HpBanked => _hpBanked;

    public void BeginHpHold()
    {
        if (!_dead) _hpHolds++;
    }

    public void EndHpHold()
    {
        if (_hpHolds == 0 || --_hpHolds > 0) return;
        float owed = _hpBanked;
        _hpBanked = 0f;
        if (_dead || owed == 0f) return;
        float floor = Mathf.Max(0f, Mathf.Min(HpFloor, _hpNow));
        _hpNow = Mathf.Clamp(_hpNow + owed, floor, MaxHP);
        NotifyHpChanged();
        if (_hpNow <= 0f) Die();
    }

    /// <summary>What a write to <see cref="CurrentHP"/> becomes: itself, or — while the HP is
    /// held — nothing now and its difference in the bank.</summary>
    private float HeldHp(float wanted)
    {
        if (_hpHolds == 0) return wanted;
        _hpBanked += wanted - _hpNow;
        return _hpNow;
    }
}
