using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Obstacles/&lt;Machine&gt;.json</c>: a lava machine of the Kingdom of Horror (KingdomOfHorror.gdd §5.8): a
/// map behaviour (<c>lavaTrap</c>) that turns a floor into a lava pool. No foe and no obstacle with health: what
/// sets it off is its <see cref="Trigger"/> — a blow (<c>strike</c>), a fighter of the player's side stepping on
/// it or on a plate linked to it (<c>touch</c>), or its own clock (<c>clock</c>) — and then it warns, pours and
/// cools (<see cref="Cycle"/>). Each machine is one file of this shape; its picture, its moving part and where it
/// pours from belong to the map's object kind (<c>kh.witch_cauldron</c>, …), whose behaviour entry names this
/// file in <c>numbers</c>.
/// </summary>
public sealed class LavaTrapNumbers : BalanceFile, IValidated
{
    /// <summary>The folder of every machine's file under <c>res://Data/Balance/</c>.</summary>
    public const string Folder = "Obstacles/";

    /// <summary>A machine's file by its id (<c>WitchCauldron</c> → <c>Obstacles/WitchCauldron</c>).</summary>
    public static string PathOf(string id) => Folder + id;

    public required LavaTrapTriggerNumbers Trigger { get; init; }
    public required LavaTrapCycleNumbers Cycle { get; init; }
    public required LavaTrapBlowNumbers Blow { get; init; }
    public required DragonPourNumbers Pour { get; init; }

    public IEnumerable<string> Validate()
    {
        if (Trigger.Mode == LavaTrapMode.Clock && Trigger.ArmSec <= 0f)
            yield return $"trigger.armSec {Trigger.ArmSec}: a clock machine must wait above 0 s before it trips itself";
        if (Trigger.ArmSec < 0f) yield return $"trigger.armSec {Trigger.ArmSec} cannot be under 0";
        if (Trigger.GapSec < 0f) yield return $"trigger.gapSec {Trigger.GapSec} cannot be under 0";
        if (Cycle.WarnSec < 0f) yield return $"cycle.warnSec {Cycle.WarnSec} cannot be under 0";
        if (Cycle.PourSec <= 0f) yield return $"cycle.pourSec {Cycle.PourSec} must be above 0";
        if (Cycle.CoolSec < 0f) yield return $"cycle.coolSec {Cycle.CoolSec} cannot be under 0";
        if (Blow.RestSec < 0f) yield return $"blow.restSec {Blow.RestSec} cannot be under 0";
        if (string.IsNullOrEmpty(Pour.Liquid)) yield return "pour.liquid must name a liquid (Data/Balance/Liquids/)";
        if (Pour.FlowM2PerSec <= 0f || Pour.SpoutMps < 0f) yield return "pour: its flow must be above 0 and its spout's speed not under 0";
    }
}

/// <summary>What sets a lava machine off (KingdomOfHorror.gdd §5.8).</summary>
public enum LavaTrapMode
{
    /// <summary>A blow of the player's side on it, while it is idle.</summary>
    Strike,
    /// <summary>A fighter of the player's side in its trigger, or on a plate linked to it (<c>trapPlate</c>).</summary>
    Touch,
    /// <summary>Its own clock: idle <see cref="LavaTrapTriggerNumbers.ArmSec"/>, then it trips itself.</summary>
    Clock,
}

public sealed class LavaTrapTriggerNumbers
{
    public required LavaTrapMode Mode { get; init; }
    /// <summary>A clock's wait, idle, before it trips itself (a strike or touch machine's is 0: unused).</summary>
    public required float ArmSec { get; init; }
    /// <summary>Two blows count at least this long apart (one attack counts once whatever it covers).</summary>
    public required float GapSec { get; init; }
}

/// <summary>Once tripped: it warns (rocks, glows), pours, then cools before it can trip again.</summary>
public sealed class LavaTrapCycleNumbers
{
    public required float WarnSec { get; init; }
    public required float PourSec { get; init; }
    public required float CoolSec { get; init; }
}

/// <summary>A blow while it warns or pours: with <see cref="Stops"/> it stops at once and rests
/// <see cref="RestSec"/> before its clock runs again (a clock machine's counterplay).</summary>
public sealed class LavaTrapBlowNumbers
{
    public required bool Stops { get; init; }
    public required float RestSec { get; init; }
}
