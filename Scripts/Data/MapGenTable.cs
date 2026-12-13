namespace Fableland.Data;

/// <summary>
/// Designer-tunable generation values for the v0.9 realm island. Keep this Godot-free so map
/// generation invariants can be tested without a scene.
/// </summary>
public static class MapGenTable
{
    // MapGDD §2 — one organic island, five river-cut realms.
    public const int RealmCount = 5;
    public const int IslandCoastSamples = 180;
    public const int RealmOuterCoastSamples = 28;
    public const int RiverSamples = 14;
    public const float VoidAreaFraction = 1f / 30f;
    public const float CoastIrregularity = 34f;
    public const float RiverMinHalfWidthDeg = 1.9f;
    public const float RiverMaxHalfWidthDeg = 4.2f;

    // MapGDD §4 — LV1 and LV2 totals match while both retain A/B sublevels.
    public const int SublevelMinCities = 3;
    public const int SublevelMaxCities = 4;

    // MapGDD §5–6 — local kingdom roads and function nodes.
    public const int LocalRoadLoopsMin = 1;
    public const int LocalRoadLoopsMax = 3;
    public const int TransportationHubsPerRealmMin = 3;
    public const int TransportationHubsPerRealmMax = 5;
    public const int EventNodesPerRealmMin = 4;
    public const int EventNodesPerRealmMax = 6;
    public const int HubClusterCities = 3;
    public const float RealmCapitalVoidBuffer = 82f;

    // NODES §11 — the ship a run starts on.
    /// <summary>The level whose cities the ship may land at: the lowest (the owner, 2026-12-13: "all the
    /// lowest level are highlighted, you can choose one").</summary>
    public const int ShipLandingLevel = 1;
    /// <summary>How far off the home realm's coast the ship waits before it lands, in map pixels: past the
    /// shallows and the ripple lines, on open sea.</summary>
    public const float ShipSeaOffset = 112f;
    /// <summary>How far off the coast the ship moors, in map pixels: on the shallows, clear of the page's
    /// torn edge.</summary>
    public const float ShipMooringOffset = 38f;
    /// <summary>The room, in map pixels, the ship's lane ashore keeps from any other node's pin where it can
    /// (a penalty: a lane this clear is preferred).</summary>
    public const float ShipLaneClearance = 26f;
    /// <summary>The room no lane may go under: a town's pin (12.5 px) and a hair. A lane that would run over a
    /// pin makes the mooring look further along the coast (<see cref="ShipWideFanDeg"/>).</summary>
    public const float ShipLanePinRoom = 14f;
    /// <summary>How far to either side of straight out a mooring is looked for, in degrees: the fan, and the
    /// wide fan it grows to only while the best lane found still runs over a pin.</summary>
    public const float ShipFanDeg = 22.5f, ShipWideFanDeg = 60f, ShipFanStepDeg = 2.5f;

}
