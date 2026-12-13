using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>What every numeric file starts with (T60 §3): the id the game uses and its kind
/// (<c>shared</c>, <c>protagonist</c>, <c>boss</c>, <c>foe</c>). <c>basedOn</c> is the loader's and
/// never reaches a type.</summary>
public abstract class BalanceFile
{
    public required string Id { get; init; }
    public required string Kind { get; init; }
}

/// <summary>
/// A fighter's body (T60 §3, <c>body</c>): what <c>CharacterController</c> plays with before a kit
/// adds anything. Every key is in <c>Shared/Fighter.json</c>; a fighter's file lists what differs
/// (a protagonist lists its <c>hp</c>, <c>moveSpeedMps</c> and <c>maxJumps</c> always). Metres and
/// seconds; the body converts with <c>Units.Px</c> where it uses them. The physical model — gravity
/// and the jump's speed — is <c>Units</c>' and stays in code (<c>30-DATA-AND-BALANCE.md</c> §1).
/// </summary>
public sealed class BodyNumbers : IValidated
{
    /// <summary>Max HP before a run's bonuses (Gameplay.gdd §A.1).</summary>
    public required float Hp { get; init; }
    /// <summary>Lives in a fight (the arena's respawns).</summary>
    public required int Lives { get; init; }
    /// <summary>Top running speed.</summary>
    public required float MoveSpeedMps { get; init; }
    /// <summary>Jumps before touching down again (1 = a single jump).</summary>
    public required int MaxJumps { get; init; }
    /// <summary>The universal least gap between two jumps; a stroke in water is a jump.</summary>
    public required float JumpCooldownSec { get; init; }
    /// <summary>The grace after leaving a surface in which a jump still counts as from it.</summary>
    public required float CoyoteTimeSec { get; init; }
    /// <summary>Jump height by hold (Gameplay.gdd §A.2.4): how high a bare tap of Jump tops out, as a
    /// share of the full jump a held button gives (0.6). 1 = letting go changes nothing.</summary>
    public required float JumpTapHeightShare { get; init; }
    /// <summary>How hard letting go may brake a rise, in gravities (4): the softening. Above the tap's
    /// height the rise ends as fast as this allows and no faster, so nothing stops dead in the air.</summary>
    public required float JumpReleaseBrakeMult { get; init; }
    /// <summary>Tolerance (Gameplay.gdd §A.2.4): a lip in the ground no higher than this does not stop a
    /// body moving into it: it is lifted over (0.125 m).</summary>
    public required float LipToleranceM { get; init; }
    /// <summary>A ceiling corner that overlaps a rising body by no more than this, sideways, nudges it
    /// aside instead of ending its rise (0.2 m).</summary>
    public required float CeilingCornerToleranceM { get; init; }
    /// <summary>How fast the fighter reaches the speed it wants, on the ground and in the air.</summary>
    public required float GroundAccelMps2 { get; init; }
    public required float AirAccelMps2 { get; init; }
    /// <summary>How fast it stops when nothing is held, on the ground and in the air.</summary>
    public required float GroundFrictionMps2 { get; init; }
    public required float AirFrictionMps2 { get; init; }
    /// <summary>How fast a knockback or a push dies away.</summary>
    public required float ExternalDampingMps2 { get; init; }
    /// <summary>The ult ring's size, and what fills it: per point of damage dealt and taken.</summary>
    public required float UltChargeMax { get; init; }
    public required float UltChargePerDamageDealt { get; init; }
    public required float UltChargePerDamageTaken { get; init; }

    public IEnumerable<string> Validate()
    {
        if (Hp <= 0f) yield return $"body.hp {Hp} must be above 0";
        if (Lives < 1) yield return $"body.lives {Lives} must be at least 1";
        if (MoveSpeedMps <= 0f) yield return $"body.moveSpeedMps {MoveSpeedMps} must be above 0";
        if (MaxJumps < 0) yield return $"body.maxJumps {MaxJumps} must not be negative";
        if (GroundAccelMps2 <= 0f || AirAccelMps2 <= 0f) yield return "body: the accelerations must be above 0";
        if (UltChargeMax <= 0f) yield return $"body.ultChargeMax {UltChargeMax} must be above 0";
        if (JumpTapHeightShare <= 0f || JumpTapHeightShare > 1f) yield return $"body.jumpTapHeightShare {JumpTapHeightShare} must be in (0, 1]";
        if (JumpReleaseBrakeMult < 1f) yield return $"body.jumpReleaseBrakeMult {JumpReleaseBrakeMult} must be at least 1 (gravity itself)";
        // A step taller than the floor snap (Units.FloorSnapPx, 0.375 m) would leave the body in the air over
        // the ground it stepped from; a nudge of half a body's width (0.75 m) would be a teleport.
        if (LipToleranceM < 0f || LipToleranceM > 0.375f) yield return $"body.lipToleranceM {LipToleranceM} must be in [0, 0.375]";
        if (CeilingCornerToleranceM < 0f || CeilingCornerToleranceM > 0.5f) yield return $"body.ceilingCornerToleranceM {CeilingCornerToleranceM} must be in [0, 0.5]";
    }
}

/// <summary>How a protagonist's universal basic-attack magazine behaves (T60 §3, <c>magazine</c>;
/// Gameplay.gdd §A.2.1 owns the contract). The magazine's machine reads a
/// <see cref="CharacterAmmoDef"/>; <see cref="ToAmmoDef"/> makes one.</summary>
public sealed class MagazineNumbers : IValidated
{
    /// <summary>Shots it holds.</summary>
    public required int Capacity { get; init; }
    /// <summary>Shots one reload puts back.</summary>
    public required int ReloadSize { get; init; }
    public required float ReloadDelaySec { get; init; }
    /// <summary>Whether reloading goes on by itself while any shot is missing.</summary>
    public required bool RepeatReloadWhileMissing { get; init; }
    /// <summary>The least gap between two basic attacks.</summary>
    public required float BaseAttackIntervalSec { get; init; }
    /// <summary><c>full</c> or <c>empty</c>: how the magazine comes back with a new life.</summary>
    public required AmmoRespawnMode RespawnMode { get; init; }

    private CharacterAmmoDef _def;

    /// <summary>The machine's definition (made once per id: a benched protagonist asks every tick).</summary>
    public CharacterAmmoDef ToAmmoDef(string characterId) =>
        _def != null && _def.CharacterId == characterId ? _def : _def = new CharacterAmmoDef
    {
        CharacterId = characterId,
        Capacity = Capacity,
        ReloadSize = ReloadSize,
        ReloadDelaySec = ReloadDelaySec,
        RepeatReloadWhileMissing = RepeatReloadWhileMissing,
        BaseAttackIntervalSec = BaseAttackIntervalSec,
        RespawnMode = RespawnMode,
    };

    public IEnumerable<string> Validate()
    {
        if (Capacity < 1) yield return $"magazine.capacity {Capacity} must be at least 1";
        if (ReloadSize < 1 || ReloadSize > Capacity) yield return $"magazine.reloadSize {ReloadSize} must be in [1, capacity {Capacity}]";
    }
}

/// <summary><c>Shared/Fighter.json</c>: what every fighter starts from (T60 §2). A body with no
/// file of its own (a zone-6 boss until v0.16's part 2) plays exactly this body.</summary>
public sealed class SharedFighterNumbers : BalanceFile, IValidated
{
    public const string Path = "Shared/Fighter";

    public required BodyNumbers Body { get; init; }

    public IEnumerable<string> Validate() => Body.Validate();
}

/// <summary>
/// A fighter's numeric file (a protagonist's, later a boss's): <c>basedOn: "Shared/Fighter"</c>,
/// its <c>body</c> and its <c>magazine</c>. A kit's own type extends this with its sections —
/// <c>ba</c>, <c>skill1</c>, <c>skill2</c>, <c>ult</c>, <c>arrival</c>… (T60 §3) — and a boss's
/// type extends its protagonist's (<c>BossPumpKingNumbers : PumpKingNumbers</c>).
/// </summary>
public class FighterNumbers : BalanceFile, IValidated
{
    public required BodyNumbers Body { get; init; }
    public required MagazineNumbers Magazine { get; init; }

    /// <summary>A kit's type adds its own rules: <c>foreach (var p in base.Validate()) yield return p;</c> first.</summary>
    public virtual IEnumerable<string> Validate()
    {
        foreach (string problem in Body.Validate()) yield return problem;
        foreach (string problem in Magazine.Validate()) yield return problem;
    }
}
