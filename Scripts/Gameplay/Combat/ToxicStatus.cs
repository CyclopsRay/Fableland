using Godot;
using Fableland.Data;

/// <summary>
/// Toxic — the third hazard status, beside OnFire and Frozen (the acid lays it on). A stack like
/// theirs (<see cref="DecayingDebuff"/>: every 0.2 s a tenth of it, rounded up, leaves and is
/// dealt to its body as damage, after defence), capped lower, and while a body has any it deals
/// less damage. No change to its speed or its defence.
///
/// The one home of Toxic's rule for both kinds of body, so <c>CharacterController</c> and
/// <c>BaseFoe</c> cannot drift apart. Its numbers are <c>Data/Balance/Shared/Statuses.json</c>'s
/// <c>toxic</c> (T60): the same on every body, so they are read here and not through a kit's
/// file. How it is shown stays in code (T60 §1).
/// </summary>
public static class ToxicStatus
{
    /// <summary>The file's section, read once and cached by the loader.</summary>
    private static ToxicNumbers N => Balance.Load<StatusesNumbers>(StatusesNumbers.Path).Toxic;

    /// <summary>Its key among a body's damage-dealt bonuses, and its word in the debug log.</summary>
    public const string Source = "Toxic";

    /// <summary>The most stacks a body holds, whatever is added (the file's <c>maxStack</c>).</summary>
    public static float MaxStack => N.MaxStack;

    /// <summary>What a body's damage-dealt bonuses gain while it has any stack: minus the file's
    /// <c>dealtPenaltyShare</c>. Bonuses add up, so it cancels OnFire's +0.2.</summary>
    public static float DealtBonus => -N.DealtPenaltyShare;

    /// <summary>A body's own Toxic stack, empty, with the file's cap.</summary>
    public static DecayingDebuff NewStack() => new(MaxStack);

    /// <summary>The tint a toxic body wears: a sickly green. Frozen's tint goes first, then
    /// Burning's and OnFire's, then this.</summary>
    public static readonly Color Tint = new(0.62f, 0.95f, 0.45f);
}
