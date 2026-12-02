using Godot;

/// <summary>
/// What a thing adds to its own sample on the field's tape (<see cref="RewindTimeline"/>).
/// The tape keeps where the thing is and how it is turned; these free channels are for the
/// rest of its motion — a velocity, a lifetime, a phase — so that it can go on from any
/// point of its path as it did the first time. A thing uses the channels it needs and says
/// which is which in its own <c>*.Rewind.cs</c>.
/// </summary>
public struct RewindState
{
    public Vector2 V0, V1;
    public float F0, F1, F2;
    public int Flags;
}

/// <summary>What the tape does when it is wound back past a thing's first sample.</summary>
public enum RewindKind
{
    /// <summary>Something that was fired: before its launch it does not exist, so it is
    /// unspawned (<see cref="IRewindable.UnspawnRewind"/>).</summary>
    Shot,
    /// <summary>A fighter, a foe, a moving piece of the fight: it waits where it first stood.</summary>
    Body,
}

/// <summary>
/// A thing whose motion is on the field's tape (Pixolotl.gdd, Shift). A <see cref="Node2D"/>
/// that implements this is found by the <see cref="RewindTimeline"/> as it enters the tree —
/// there is nothing to register — recorded every physics tick while it is
/// <see cref="RewindLive"/>, and driven back along its own path while the tape rewinds.
///
/// During a rewind the timeline switches the thing's <c>_Process</c> and
/// <c>_PhysicsProcess</c> off (and an <see cref="Area2D"/>'s monitoring), so it neither moves
/// itself nor hits anything, and switches them back on when the tape stops, after
/// <see cref="RestoreRewind"/>. Outcomes are not on the tape: a hit that landed, a hit
/// registry, HP, a cooldown.
///
/// Each kit's support lives in a partial-class file of its own beside the kit
/// (<c>PomeSeed.Rewind.cs</c>), so the kit's main file does not know the tape exists.
/// </summary>
public interface IRewindable
{
    RewindKind RewindKind => RewindKind.Shot;

    /// <summary>False while the thing is inert — pooled, spent, dead, not yet launched. Its
    /// tape is dropped, and the tick it is live again is a new birth.</summary>
    bool RewindLive => true;

    /// <summary>Whose it is: the side it fights for, or null for what belongs to no side (a
    /// wave of the world). A rewind that takes only one side's things asks this
    /// (Pixolotl.gdd, Shift: "everything related to her").</summary>
    CombatSide? RewindSide => null;

    /// <summary>Called every recorded tick, before the tick moves anything.</summary>
    void CaptureRewind(ref RewindState state) { }

    /// <summary>The tape has stopped at this sample: take its state and go on from it. The
    /// node is already placed and turned.</summary>
    void RestoreRewind(in RewindState state) { }

    /// <summary>Called every tick of a rewind with the sample being passed, for what a thing
    /// shows of its state while it travels back (a facing). Never gameplay.</summary>
    void ScrubRewind(in RewindState state) { }

    /// <summary>The tape went back past this thing's launch: it leaves the field, quietly —
    /// no hit, no blast — and tells whoever is waiting on it that it is over.</summary>
    void UnspawnRewind() => ((Node)this).QueueFree();

    /// <summary>Called every tick of a rewind that winds HP too (Pixolotl's ultimate), with the
    /// sample being passed: a body's HP follows the tape DOWNWARD only — a heal it got since is
    /// taken back, a wound it took since is not given back. The base does nothing: only bodies
    /// have HP.</summary>
    void WindHpDown(in RewindState state) { }
}

/// <summary>
/// A body whose HP can be held still for a while (Pixolotl's ultimate: "their HP will be
/// frozen during this rewind, and all the damage and healing they receive meanwhile will be
/// accumulated until the rewind is finished"). While held, every change to its HP — a hit, a
/// hazard tick, a burn, a heal — is banked instead of applied; hits still land, show their
/// numbers and raise their cues. Letting go applies the net at once, and the body dies then if
/// that takes it to nothing. Holds nest: the last one out applies the bank.
/// </summary>
public interface IHpHold
{
    bool HpHeld { get; }
    /// <summary>The net change waiting to be applied (negative = damage owed).</summary>
    float HpBanked { get; }
    void BeginHpHold();
    void EndHpHold();
}
