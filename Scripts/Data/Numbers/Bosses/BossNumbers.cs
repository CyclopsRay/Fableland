using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// A boss's <c>boss</c> block (T60 §3; FOES.gdd §8.2): what makes a boss different from its kit
/// played by a protagonist. HP and damage scale by the day's foe level (<c>FoeStats</c>), like a
/// foe's, so the day is never baked in here. First-pass numbers: boss design is postponed (TBD #2).
/// Read through <see cref="BossDef"/> (<c>BossSetup.ApplyRow</c>).
/// </summary>
public sealed class BossBlock : IValidated
{
    /// <summary>HP at foe level 1 (× the level's HP).</summary>
    public required float BaseHp { get; init; }
    /// <summary>Share of its kit's damage it deals at foe level 1 (× the level's attack).</summary>
    public required float DamageScale { get; init; }
    /// <summary>Poise: the share of an incoming hit's knockback, and of its stun, the boss takes (1 = a protagonist's).</summary>
    public required float KnockbackTaken { get; init; }
    public required float StunTaken { get; init; }
    /// <summary>× its kit's skill cooldowns (below 1 = quicker).</summary>
    public required float CooldownScale { get; init; }
    /// <summary>Its ult ring (Realms.gdd §13): filled every second of the fight, and per point of
    /// damage it deals or takes.</summary>
    public required float UltRingPerSec { get; init; }
    public required float UltRingPerDamage { get; init; }
    /// <summary>How often its brain decides: its reaction time.</summary>
    public required float DecisionSec { get; init; }
    /// <summary>How many times its kit's body it is drawn and stands (FOES.gdd §8.2): a boss in a
    /// protagonist's body is larger than the player; one drawn as a boss keeps 1.</summary>
    public required float SizeScale { get; init; }
    /// <summary>× its kit's own pace — running, in the air, a soul's flight; not swimming, the sea's
    /// (<c>CharacterController.GaitScale</c>): a boss in a protagonist's body is slower than every
    /// protagonist, so the player can step away and strike back (FOES.gdd §8.2).</summary>
    public required float GaitScale { get; init; }
    /// <summary>× the setting the story, the node and the day give its wish to attack (FOES.gdd §8.4b,
    /// <c>Shared/BossAggression.json</c>): above 1 a boss rests less than the others there, below 1 more.</summary>
    public required float AggressionScale { get; init; }

    public IEnumerable<string> Validate()
    {
        if (AggressionScale < 0f || AggressionScale > 4f) yield return $"boss.aggressionScale {AggressionScale} must be within [0, 4]";
        if (BaseHp <= 0f) yield return $"boss.baseHp {BaseHp} must be above 0";
        if (DamageScale <= 0f) yield return $"boss.damageScale {DamageScale} must be above 0";
        if (CooldownScale <= 0f) yield return $"boss.cooldownScale {CooldownScale} must be above 0";
        if (DecisionSec <= 0f) yield return $"boss.decisionSec {DecisionSec} must be above 0";
        if (SizeScale < 0.5f || SizeScale > 3f) yield return $"boss.sizeScale {SizeScale} must be within [0.5, 3]";
        if (GaitScale <= 0f || GaitScale > 2f) yield return $"boss.gaitScale {GaitScale} must be within (0, 2]";
    }
}

/// <summary>
/// A boss's numeric file while it has no kit of its own on file (<c>Bosses/&lt;Name&gt;.json</c>):
/// its <c>boss</c> block and its own <c>magazine</c>. The nine zone-6 bosses that field Boss
/// PumpKing's kit as their stand-in read through this, and so does Boss PumpKing until the
/// <c>pumpking</c> session puts it <c>basedOn</c> his protagonist file with its own type.
/// </summary>
public sealed class BossNumbers : BalanceFile, IValidated
{
    public required BossBlock Boss { get; init; }
    public required MagazineNumbers Magazine { get; init; }

    public IEnumerable<string> Validate()
    {
        foreach (string problem in Boss.Validate()) yield return problem;
        foreach (string problem in Magazine.Validate()) yield return problem;
    }
}

/// <summary>
/// A boss with a kit of its own (a zone-6 boss): a fighter's file — <c>basedOn: "Shared/Fighter"</c>,
/// <c>body</c>, <c>magazine</c> — with its <c>boss</c> block. The kit's type extends this with its
/// sections and its <c>brain</c>.
/// </summary>
public class BossFighterNumbers : FighterNumbers
{
    public required BossBlock Boss { get; init; }

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        foreach (string problem in Boss.Validate()) yield return problem;
    }
}
