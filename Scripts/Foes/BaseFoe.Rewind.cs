using Godot;

/// <summary>
/// A foe on the field's tape (<see cref="RewindTimeline"/>; Pixolotl.gdd, Shift and Ultimate):
/// it is walked back along its own path, and goes on from there with the motion it had. Its
/// mind is not on the tape — while the tape winds it back its tick is off, so it neither sees
/// nor strikes, and afterwards it thinks again from where it stands. Its statuses and its
/// cooldowns stay as they are.
///
/// Its HP is recorded; only Pixolotl's ultimate winds it, and only DOWN
/// (<see cref="WindHpDown"/>): a heal since — an evolution's — is taken back, a wound is not
/// given back. That ultimate also holds its HP still meanwhile (<see cref="IHpHold"/>): the
/// gate is <see cref="HeldHp"/>, which every write to its HP passes.
/// </summary>
public partial class BaseFoe : IRewindable, IHpHold
{
    private const int RewindFacesLeft = 1;

    private int _hpHolds;
    private float _hpBanked;

    public RewindKind RewindKind => RewindKind.Body;
    public bool RewindLive => _initialized && !_dead;
    public CombatSide? RewindSide => CombatSide.Foe;

    public void CaptureRewind(ref RewindState state)
    {
        state.V0 = IntentVel;
        state.V1 = ExternalVel;
        state.F0 = Dir;
        state.F1 = _hpNow;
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

    /// <summary>HP follows the tape downward only. The tape's own doing: not through the hold.</summary>
    public void WindHpDown(in RewindState state)
    {
        if (_dead || state.F1 <= 0f || state.F1 >= _hpNow) return;
        _hpNow = state.F1;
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
        _hpNow = Mathf.Min(MaxHP, _hpNow + owed);
        if (_hpNow <= 0f) Die();
    }

    /// <summary>What a write to its HP becomes: itself, or — while the HP is held — nothing
    /// now and its difference in the bank.</summary>
    private float HeldHp(float wanted)
    {
        if (_hpHolds == 0) return wanted;
        _hpBanked += wanted - _hpNow;
        return _hpNow;
    }
}
