namespace Fableland.MapCreation.Runtime;

using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// MapObjects.gdd §7a — where a built collider's picture stands in the map's drawing: the overlap rule's "in front".
/// A rank is the order <see cref="MapVisualBuilder"/> and <see cref="MapObjectArt"/> draw a map in, written as one
/// number that grows toward the viewer:
///
///   1. the z band: a closeview layer, or an object with a screen collider, draws above the actors (z 20);
///   2. the layer's place in the map's list (back to front);
///   3. the stretch of that layer: its tiles, then its ground faces, then its objects;
///   4. the item's place in it: a tile's in the layer's tiles, an object's in its objects;
///   5. the piece of an object: its own picture 0, then its parts depth first, as they are added under it.
///
/// Colliders drawn by one picture share a rank (a tie, which the rule leaves alone); a part that draws nothing is seen
/// as the picture it hangs from. A collider nothing draws (a hidden helper under painted art, a body a behaviour draws
/// itself) has no rank and takes no part in the rule, and neither does any collider the map did not build: a kit's
/// volume, a liquid, a sub-realm's walls.
/// </summary>
public static class MapDrawRank
{
    /// <summary>The meta on a built collider node (a one-way body, a soft volume) holding its rank: the key the bodies
    /// read it by (<see cref="OverlapRule.RankMeta"/>; gameplay knows the number, never the map).</summary>
    public const string Meta = OverlapRule.RankMeta;
    public const long None = -1;

    public const int StretchTiles = 0, StretchFaces = 1, StretchObjects = 2;

    /// <summary>The rank of a piece: z band, layer, stretch, item and piece, most significant first.</summary>
    public static long Of(int z, int layer, int stretch, int item, int piece)
    {
        int band = Mathf.Clamp(z + 32, 0, 63);
        return ((long)band << 42) | ((long)Mathf.Clamp(layer, 0, 255) << 34) | ((long)Mathf.Clamp(stretch, 0, 3) << 32)
             | ((long)Mathf.Clamp(item, 0, (1 << 20) - 1) << 12) | (long)Mathf.Clamp(piece, 0, 4095);
    }

    /// <summary>A tile's collider: the tile's own picture, in its layer's tiles.</summary>
    public static long OfTile(MapLayerData layer, int layerIndex, int tileIndex) =>
        Of(LayerZ(layer), layerIndex, StretchTiles, tileIndex, 0);

    /// <summary>The z band a layer draws in (a closeview layer above the actors).</summary>
    public static int LayerZ(MapLayerData layer) =>
        layer?.Role == MapLayerData.RoleCloseview ? MapVisualBuilder.CloseviewZIndex : 0;

    /// <summary>Writes a rank on a built node (nothing for <see cref="None"/>).</summary>
    public static void Stamp(Node node, long rank)
    {
        if (node == null || rank < 0) return;
        node.SetMeta(Meta, rank);
        if (node is SoftVolume volume) volume.DrawRank = rank;
    }

    /// <summary>A node's rank, or <see cref="None"/>.</summary>
    public static long Read(GodotObject node) => OverlapRule.RankOf(node);
}
