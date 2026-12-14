namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;

/// <summary>
/// GDD §2.2 — a tile-kind definition. Defs are code-defined (in `TileRegistry`)
/// and looked up by id; they are NOT serialized into map files, so plain
/// get/init properties are fine here (no [JsonExtensionData] needed — contrast
/// with the serialized model in MapDocument/MapLayerData/PlacedTile).
/// </summary>
public enum TileCategory
{
    Ground,
    Platform,
    SoftVolume,
    Hazard,
    EnemySpawn,
    Respawn,
    LevelGoal,
    Character,
    Decoration,
    Rule,
    Misc,
}

/// <summary>Which layer roles a TileDef may be painted on (GDD §2.2). Gameplay
/// categories are Battlefield-only; Decoration is Any; Rule is Battlefield|Farview.</summary>
[Flags]
public enum LayerRoleMask
{
    None = 0,
    Farview = 1,
    Battlefield = 2,
    Closeview = 4,
    Any = Farview | Battlefield | Closeview,
}

/// <summary>
/// GDD §2.5 extension — reserved neighbor-compatibility tags for future stamp/edge
/// matching (see `TileManifest`/`TileManifestLoader`). Each side is a free-form tag;
/// two tiles may be placed adjacent only once an authoring tool declares their facing
/// tags compatible. Null (default, or a null field within) means "no declared
/// constraint" — not yet consulted by any runtime/editor code, same status
/// `AutotileGroup` had before `AutotileAtlas` used it.
/// </summary>
public sealed class EdgeRule
{
    public string Top { get; init; }
    public string Right { get; init; }
    public string Bottom { get; init; }
    public string Left { get; init; }
}

/// <summary>
/// GDD §6 — the seeded-generation table carried by a Rule-category TileDef.
/// Not serialized (code-defined, like TileDef itself).
/// </summary>
public sealed class RuleProps
{
    /// <summary>Weighted list of TileDef ids this rule may place.</summary>
    public List<(string DefId, int Weight)> SpawnTable { get; init; } = new();

    public int CountMin { get; init; }
    public int CountMax { get; init; }

    /// <summary>Cells reserved around each placement (min spacing) — may extend beyond the
    /// zone; it's spacing only (GDD §6).</summary>
    public int ReserveW { get; init; }
    public int ReserveH { get; init; }

    /// <summary>Extra behaviors attached to spawned tiles, e.g. "foeSpawner:crab".</summary>
    public string[] Tags { get; init; } = Array.Empty<string>();

    /// <summary>Who deals the zone: null lays pieces by their footprints (the clouds); a named
    /// dealer lays them its own way — <c>"obstacles"</c>, haunted vines and trees on roots with
    /// room to grow (KingdomOfHorror.gdd §7.2, <c>RuleResolver.DealObstacles</c>).</summary>
    public string Dealer { get; init; }

    /// <summary>From this node level a zone deals one more, up to <see cref="CountMax"/>
    /// (0: never). Only a named dealer is told the node's level.</summary>
    public int MoreFromLevel { get; init; }

    /// <summary>A dealer's own words, e.g. the Vine Zone's speed weights ("slow:5,medium:3,fast:1").</summary>
    public IReadOnlyDictionary<string, string> Options { get; init; }
}

/// <summary>
/// Optional per-kind tuning for an enterable <see cref="TileCategory.SoftVolume"/>.
/// The map builder applies this data to the reusable runtime scene before it enters
/// the tree; absent values deliberately preserve that scene's exported defaults.
/// </summary>
public sealed class SoftVolumeTuning
{
    /// <summary>
    /// Optional 0..1 viscosity index. It caps self-directed speed to this fraction
    /// of max speed — on both axes: a fighter swims in a soft volume — and determines the
    /// resistance rate; see SoftVolume and GDD §2.2. In a medium with a SinkSpeed it must
    /// leave a swimming speed above the sink, or nobody can swim up.
    /// </summary>
    public float? StagnationIndex { get; init; }

    /// <summary>Optional 0..1 share of gravity a body keeps inside; the rest is buoyancy.
    /// Null keeps full gravity. Water is well under 1. For a swimming fighter it sets how
    /// quickly a rise gives way to the drop; for a foe it scales its fall.</summary>
    public float? GravityScale { get; init; }

    /// <summary>Optional 0..1: the drop of a medium with no <see cref="SinkSpeed"/> — the share of a body's top speed
    /// a swimmer settles on, sinking, when it stops steering (and a passive body's drift). Null keeps the scene's
    /// 0.1. 0 holds a body where it is: a windmill's sails carry whoever they take (2026-12-14).</summary>
    public float? GravityIndex { get; init; }

    /// <summary>Optional: the fastest anything sinks in this medium on its own, in metres
    /// per second — the same for every body. Set it on water. It is the drop a swimming
    /// fighter's own speed is added to: up = swimming speed − this, down = swimming speed +
    /// this. Null keeps the plain GravityIndex drop (a tenth of the body's top speed).</summary>
    public float? SinkSpeed { get; init; }

    /// <summary>Optional multiplier on the resistance (null = 1). At 1 a running body
    /// out-accelerates the resistance and a held direction outruns the speed cap, which is
    /// right for foliage. Water needs about 4 or more: then the cap is the swimming speed.
    /// Rule of thumb for a fighter: <c>(1 − StagnationIndex) × Drag ≥ 1.6</c>.</summary>
    public float? Drag { get; init; }

    /// <summary>A steady carry velocity in metres per second (+x right, +y down) given to
    /// everything inside: a current, rising bubbles, a waterfall. A placed tile's FlipX
    /// mirrors <see cref="FlowX"/>.</summary>
    public float FlowX { get; init; }
    public float FlowY { get; init; }

    /// <summary>False for a pure current — it only carries: no drag, nothing to swim in and
    /// no jump support, so it cannot be climbed. True (the default) for a medium a body is in.</summary>
    public bool Medium { get; init; } = true;
}

/// <summary>GDD §2.2 — a registered tile kind.</summary>
public sealed class TileDef
{
    public string Id { get; init; }
    public string DisplayName { get; init; }
    public TileCategory Category { get; init; }

    /// <summary>The realm tile set this kind belongs to (<see cref="TileSets"/>): "core" for
    /// markers and art-less placeholders shared by every realm, otherwise a world's lower-case
    /// abbreviation ("vk", "sl", "bm", ...). Each realm has its own art language, so the
    /// palette filters by this and a map is expected to stay inside one set plus "core".</summary>
    public string TileSet { get; init; } = TileSets.Core;

    /// <summary>Cells occupied, anchored at the placed tile's (X,Y) top-left. Default 1x1.</summary>
    public int FootprintW { get; init; } = 1;
    public int FootprintH { get; init; } = 1;

    /// <summary>Which layer roles may hold this tile (GDD §2.2). Default is Any: the user
    /// can place grounds/platforms/soft-volumes/spawns on background/foreground layers too,
    /// not only the battlefield. Placement ≠ collision — Battlefield uses its normal layer
    /// setting, while a non-looping Farview can opt in only its SoftVolumes as fixed-world
    /// colliders (GDD §3).</summary>
    public LayerRoleMask AllowedRoles { get; init; } = LayerRoleMask.Any;

    /// <summary>Placeholder quad color until art lands (hex string).</summary>
    public string EditorColor { get; init; } = "#FFFFFF";

    /// <summary>Reserved: atlas region / texture path the art department fills in later (§2.5).</summary>
    public string SpriteSlot { get; init; }

    /// <summary>True for seamless terrain textures that fill the entire footprint.
    /// False (default) trims transparent padding, aspect-fits, and bottom-anchors props.</summary>
    public bool SpriteFillFootprint { get; init; }

    /// <summary>Reserved: connected-look group for future TileSet-terrain autotiling (§2.5).</summary>
    public string AutotileGroup { get; init; }

    /// <summary>Reserved: per-side neighbor-compatibility tags (§2.5 extension). Null = no
    /// declared constraint. See <see cref="EdgeRule"/>.</summary>
    public EdgeRule Edges { get; init; }

    /// <summary>Collision/trigger shape; null = footprint rectangle (§2.4).</summary>
    public ShapeDef EffectArea { get; init; }

    /// <summary>Optional per-kind gameplay tuning, valid only for <see cref="TileCategory.SoftVolume"/>.
    /// Null keeps the reusable SoftVolume scene's defaults.</summary>
    public SoftVolumeTuning SoftVolumeTuning { get; init; }

    /// <summary>Non-null only when Category == Rule (§6).</summary>
    public RuleProps RuleProps { get; init; }

    /// <summary>Misc per-kind extras (e.g. the foe-table id on EnemySpawn).</summary>
    public Dictionary<string, string> Props { get; init; }
}
