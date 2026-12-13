using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Obstacles/LavaDragon.json</c>: the Lava Dragon, the Hollow Yard's mechanism (KingdomOfHorror.gdd
/// §5.7). No foe and no obstacle with health: its tail is the hand of a clockwork that the fight's clock
/// turns one way and a blow the other. How the mechanism runs is here; its picture, and where its hub,
/// its tail and its jaws are, belong to the map's object kind <c>kh.lava_dragon</c>.
/// </summary>
public sealed class LavaDragonNumbers : BalanceFile, IValidated
{
    public const string Path = "Obstacles/LavaDragon";

    public required DragonTailNumbers Tail { get; init; }
    public required DragonBlowNumbers Blow { get; init; }
    public required DragonPourNumbers Pour { get; init; }

    public IEnumerable<string> Validate()
    {
        if (Tail.Steps < 1) yield return $"tail.steps {Tail.Steps} must be 1 or more";
        if (Tail.StepDeg <= 0f || Tail.Steps * Tail.StepDeg >= 360f) yield return "tail: its steps must turn it, by less than a whole turn in all";
        if (Tail.StepSec <= 0f) yield return $"tail.stepSec {Tail.StepSec} must be above 0";
        if (Tail.RestSec < 0f) yield return $"tail.restSec {Tail.RestSec} cannot be under 0";
        if (Tail.TurnSec <= 0f || Tail.TurnSec > Tail.StepSec) yield return "tail.turnSec must be above 0 and no longer than a step";
        if (Blow.GapSec < 0f) yield return $"blow.gapSec {Blow.GapSec} cannot be under 0";
        if (string.IsNullOrEmpty(Pour.Liquid)) yield return "pour.liquid must name a liquid (Data/Balance/Liquids/)";
        if (Pour.FlowM2PerSec <= 0f || Pour.SpoutMps < 0f) yield return "pour: its flow must be above 0 and its spout's speed not under 0";
    }
}

/// <summary>The tail's clock: its places, how far and how often it turns, its rest at its leftmost.</summary>
public sealed class DragonTailNumbers
{
    /// <summary>Steps between its leftmost (0) and its rightmost, where the dragon pours.</summary>
    public required int Steps { get; init; }
    /// <summary>One step's turn, clockwise.</summary>
    public required float StepDeg { get; init; }
    /// <summary>The fight's clock turns it one step this often.</summary>
    public required float StepSec { get; init; }
    /// <summary>Struck all the way to its leftmost, it stops there this long.</summary>
    public required float RestSec { get; init; }
    /// <summary>How long one step takes to show.</summary>
    public required float TurnSec { get; init; }
}

/// <summary>A blow on the tail: one step away from the striker, at most once in this long.</summary>
public sealed class DragonBlowNumbers
{
    public required float GapSec { get; init; }
    /// <summary>Stopped at its leftmost, a blow does not turn the tail: it starts its rest again.</summary>
    public required bool RestartsRest { get; init; }
}

/// <summary>The pour (Liquids.gdd §7): which liquid, how much a second, and how it leaves the jaws.</summary>
public sealed class DragonPourNumbers
{
    /// <summary>The liquid it pours: a file under <c>Data/Balance/Liquids/</c>.</summary>
    public required string Liquid { get; init; }
    /// <summary>Square metres of the yard's section it pours a second.</summary>
    public required float FlowM2PerSec { get; init; }
    /// <summary>How fast the stream leaves its jaws.</summary>
    public required float SpoutMps { get; init; }
    /// <summary>How far below the way its head faces the stream leaves.</summary>
    public required float SpoutDeg { get; init; }
}
