using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Shared/SoftVolume.json</c> (the ground point rule, 2026-12-14; Gameplay.gdd, MapObjects.gdd §7): what puts a body
/// in a soft volume — its ground point inside the volume's shape. The same for every body that joins a volume (a fighter
/// on either side, a foe). Read through <c>GroundPoint</c> and <c>SoftVolumeSet</c>.
/// </summary>
public sealed class SoftVolumeNumbers : BalanceFile, IValidated
{
    public const string Path = "Shared/SoftVolume";

    /// <summary>Where a body's ground point is, and how its edge is kept (<c>groundPoint</c>).</summary>
    public required GroundPointNumbers GroundPoint { get; init; }

    public IEnumerable<string> Validate() => GroundPoint.Validate();
}

/// <summary>The ground point's own numbers (<c>groundPoint</c>).</summary>
public sealed class GroundPointNumbers : IValidated
{
    /// <summary>How far over the middle of the bottom of the body's box the ground point is, in metres.</summary>
    public required float InsetM { get; init; }
    /// <summary>Once in, how far outside the volume's shape the ground point goes before the body is out, in metres.</summary>
    public required float EdgeMarginM { get; init; }

    public IEnumerable<string> Validate()
    {
        // The point must stay low in the body: a crab is 1.375 m tall, a seagull 0.875 m.
        if (InsetM < 0f || InsetM > 0.4f) yield return $"groundPoint.insetM {InsetM} is outside 0..0.4 m: the ground point would leave the body's feet";
        if (EdgeMarginM < 0f || EdgeMarginM > 0.25f) yield return $"groundPoint.edgeMarginM {EdgeMarginM} is outside 0..0.25 m: a body would stay in a volume it has visibly left";
    }
}
