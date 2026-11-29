namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

/// <summary>
/// Brings a map document written on the 2 m grid (format versions 1 and 2) onto the 1 m
/// grid (version 3) without changing anything it means in metres: every old cell becomes
/// 2 × 2 cells.
///
///   • Layers: <c>GridW</c> / <c>GridH</c> double. <c>SwayAmplitudePx</c> and
///     <c>AutoScrollX/Y</c> are pixels of a world that is now twice as dense, and double;
///     parallax is a ratio and stays.
///   • A tile of a kind that is painted cell by cell — ground, an autotiled fill such as
///     lava, a rule zone (<see cref="Splits"/>) — becomes four tiles, one per new cell.
///   • Any other tile keeps one anchor, at twice the coordinates: its kind's footprint
///     doubled with the grid (`TileRegistry`). Its nudge counted quarters of a 2 m cell; a
///     quarter of a 1 m cell is half that step, so the count doubles and whole cells are
///     carried into the anchor.
///   • <c>FoeSpawnRules</c> rows: "up to row r" becomes "up to row 2r + 1", "from row r"
///     becomes "from row 2r" — the same two rows of 2 m cells.
///
/// <see cref="MapJson.Load"/> runs it on every older file, so a map made in the editor before
/// the change opens as it was; nothing on disk changes until that map is saved.
/// `Tools/scale64/grid.py` is the same rule in Python: it rewrote the repository's maps and
/// is what the map kit (`Tools/realm_maps/mapkit.py`) writes through. <see cref="SelfTest"/>
/// holds the two to one answer on the pair of files in `Tools/scale64/fixtures/`.
/// Pure C# — no Godot.
/// </summary>
public static class MapGridUpgrade
{
    /// <summary>The first format version on the 1 m grid.</summary>
    public const int MetreGridVersion = 3;

    private const int Factor = 2;

    /// <summary>True for a kind that is one cell of something painted cell by cell: its
    /// placements are split into 2 × 2, where every other kind's footprint doubled.</summary>
    public static bool Splits(TileDef def) =>
        def != null && TilePlacement.IsGridLocked(def) && def.FootprintW == 1 && def.FootprintH == 1;

    public static bool Needed(MapDocument doc) => doc != null && doc.Version < MetreGridVersion;

    /// <summary>Upgrades <paramref name="doc"/> in place when it is older than
    /// <see cref="MetreGridVersion"/>; returns whether it did. Tile ids this build does not
    /// know are kept at twice their coordinates, for the loader to report as it always has.</summary>
    public static bool ToMetreGrid(MapDocument doc, Func<string, TileDef> lookup = null)
    {
        if (!Needed(doc)) return false;
        lookup ??= id => TileRegistry.TryGet(id, out TileDef def) ? def : null;

        if (doc.FoeSpawnRules != null)
        {
            if (doc.FoeSpawnRules.CrabMaxCellY is int max) doc.FoeSpawnRules.CrabMaxCellY = max * Factor + (Factor - 1);
            if (doc.FoeSpawnRules.SeagullMinCellY is int min) doc.FoeSpawnRules.SeagullMinCellY = min * Factor;
        }

        if (doc.Layers != null)
            foreach (MapLayerData layer in doc.Layers)
                if (layer != null) UpgradeLayer(layer, lookup);

        doc.Version = MetreGridVersion;
        doc.UpgradedFromOlderGrid = true;
        return true;
    }

    private static void UpgradeLayer(MapLayerData layer, Func<string, TileDef> lookup)
    {
        int oldW = layer.GridW, oldH = layer.GridH;
        var tiles = new List<PlacedTile>((layer.Tiles?.Count ?? 0) * 2);
        if (layer.Tiles != null)
        {
            foreach (PlacedTile tile in layer.Tiles)
            {
                if (tile == null) continue;
                TileDef def = lookup(tile.DefId);

                if (Splits(def))
                {
                    for (int dy = 0; dy < Factor; dy++)
                    for (int dx = 0; dx < Factor; dx++)
                        tiles.Add(Copy(tile, tile.X * Factor + dx, tile.Y * Factor + dy, 0, 0));
                    continue;
                }

                // The nudge as the 2 m build read it: none on a grid-locked kind, within
                // ±3 quarter cells, never pushing the footprint out of its layer.
                int subX = 0, subY = 0;
                if (def == null)
                {
                    subX = Math.Clamp(tile.SubX, -TilePlacement.MaxNudge, TilePlacement.MaxNudge);
                    subY = Math.Clamp(tile.SubY, -TilePlacement.MaxNudge, TilePlacement.MaxNudge);
                }
                else if (!TilePlacement.IsGridLocked(def))
                {
                    (int minX, int maxX) = TilePlacement.NudgeRange(tile.X, OldSpan(def.FootprintW), oldW);
                    (int minY, int maxY) = TilePlacement.NudgeRange(tile.Y, OldSpan(def.FootprintH), oldH);
                    subX = Math.Clamp(tile.SubX, minX, maxX);
                    subY = Math.Clamp(tile.SubY, minY, maxY);
                }
                (int cellsX, int restX) = Carry(subX);
                (int cellsY, int restY) = Carry(subY);
                tiles.Add(Copy(tile, tile.X * Factor + cellsX, tile.Y * Factor + cellsY, restX, restY));
            }
        }

        layer.Tiles = tiles;
        layer.GridW = oldW * Factor;
        layer.GridH = oldH * Factor;
        layer.SwayAmplitudePx *= Factor;
        layer.AutoScrollX *= Factor;
        layer.AutoScrollY *= Factor;
    }

    /// <summary>A doubled footprint's span on the old grid (a kind drawn for the 1 m grid
    /// cannot be in an old file; if one is, its span is rounded up).</summary>
    private static int OldSpan(int footprint) => Math.Max(1, (footprint + Factor - 1) / Factor);

    /// <summary>An old nudge of <paramref name="oldQuarters"/> quarter cells (of 2 m) as whole
    /// new cells plus a new nudge of quarter cells (of 1 m), both carrying its sign.</summary>
    private static (int Cells, int Quarters) Carry(int oldQuarters)
    {
        int steps = Math.Abs(oldQuarters) * Factor, sign = Math.Sign(oldQuarters);
        return (sign * (steps / TilePlacement.SubcellsPerCell), sign * (steps % TilePlacement.SubcellsPerCell));
    }

    private static PlacedTile Copy(PlacedTile source, int x, int y, int subX, int subY) => new()
    {
        DefId = source.DefId,
        X = x,
        Y = y,
        SubX = subX,
        SubY = subY,
        FlipX = source.FlipX,
        Props = source.Props == null ? null : new Dictionary<string, string>(source.Props),
        Extra = source.Extra == null ? null : new Dictionary<string, JsonElement>(source.Extra),
    };

    /// <summary>
    /// Guards the rule twice: on a small document built here, and against the fixture pair
    /// the Python tool keeps — <c>Tools/scale64/fixtures/grid2m.json</c> upgraded by this
    /// class must be <c>grid1m.json</c>, which <c>grid.py</c> wrote. <paramref name="projectRoot"/>
    /// is the repository root; pass null to skip the fixture half.
    /// </summary>
    public static List<string> SelfTest(string projectRoot)
    {
        var failures = new List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add("grid upgrade: " + what); }

        var ground = new TileDef { Id = "t.ground", Category = TileCategory.Ground };
        var slope = new TileDef { Id = "t.slope", Category = TileCategory.Ground, FootprintW = 4, FootprintH = 4, AutotileGroup = "g" };
        var bench = new TileDef { Id = "t.bench", Category = TileCategory.Platform, FootprintW = 4, FootprintH = 2 };
        TileDef Lookup(string id) => id == ground.Id ? ground : id == slope.Id ? slope : id == bench.Id ? bench : null;
        Check(Splits(ground) && !Splits(slope) && !Splits(bench) && !Splits(null),
            "only a one-cell grid-locked kind is split");

        var doc = new MapDocument { Version = 2, Id = "t", FoeSpawnRules = new FoeSpawnRules { CrabMaxCellY = 6, SeagullMinCellY = 9 } };
        var layer = new MapLayerData { GridW = 10, GridH = 6, AutoScrollX = -3f, SwayAmplitudePx = 2f };
        layer.Tiles.Add(new PlacedTile { DefId = ground.Id, X = 3, Y = 5, SubX = 2 });
        layer.Tiles.Add(new PlacedTile { DefId = slope.Id, X = 4, Y = 3 });
        layer.Tiles.Add(new PlacedTile { DefId = bench.Id, X = 1, Y = 2, SubX = 3, SubY = -2, FlipX = true });
        layer.Tiles.Add(new PlacedTile { DefId = bench.Id, X = 0, Y = 0, SubX = -1, SubY = 1 });
        layer.Tiles.Add(new PlacedTile { DefId = bench.Id, X = 8, Y = 5, SubX = 2, SubY = 3 });
        layer.Tiles.Add(new PlacedTile { DefId = "t.unknown", X = 7, Y = 1 });
        doc.Layers.Add(layer);

        Check(ToMetreGrid(doc, Lookup) && doc.Version == MetreGridVersion && !ToMetreGrid(doc, Lookup),
            "an old document is upgraded once");
        Check(layer.GridW == 20 && layer.GridH == 12 && layer.AutoScrollX == -6f && layer.SwayAmplitudePx == 4f,
            "a layer's grid and its pixel numbers double");
        Check(doc.FoeSpawnRules.CrabMaxCellY == 13 && doc.FoeSpawnRules.SeagullMinCellY == 18,
            "spawn-row rules cover the same rows");
        bool At(int index, string id, int x, int y, int subX, int subY) =>
            index < layer.Tiles.Count && layer.Tiles[index].DefId == id && layer.Tiles[index].X == x &&
            layer.Tiles[index].Y == y && layer.Tiles[index].SubX == subX && layer.Tiles[index].SubY == subY;
        Check(layer.Tiles.Count == 9, "one ground cell becomes four tiles, every other tile stays one");
        Check(At(0, ground.Id, 6, 10, 0, 0) && At(1, ground.Id, 7, 10, 0, 0) && At(2, ground.Id, 6, 11, 0, 0) && At(3, ground.Id, 7, 11, 0, 0),
            "a ground cell splits into its four cells, row by row, with no nudge");
        Check(At(4, slope.Id, 8, 6, 0, 0), "a multi-cell ground block keeps one anchor at twice the coordinates");
        Check(At(5, bench.Id, 3, 3, 2, 0) && layer.Tiles[5].FlipX,
            "a nudge of 3 and -2 quarters of 2 m is one cell and two quarters, and minus one cell");
        Check(At(6, bench.Id, 0, 0, 0, 2), "a nudge that left the old grid is dropped as the old loader dropped it; a legal one doubles");
        Check(At(7, bench.Id, 16, 10, 0, 0), "a nudge past the old grid's far edges is dropped");
        Check(At(8, "t.unknown", 14, 2, 0, 0), "an unknown kind is kept at twice its coordinates");

        if (projectRoot == null) return failures;
        string oldPath = Path.Combine(projectRoot, "Tools", "scale64", "fixtures", "grid2m.json");
        string newPath = Path.Combine(projectRoot, "Tools", "scale64", "fixtures", "grid1m.json");
        if (!File.Exists(oldPath) || !File.Exists(newPath))
        {
            failures.Add($"grid upgrade: fixture pair missing under '{Path.GetDirectoryName(oldPath)}'");
            return failures;
        }
        MapDocument upgraded = MapJson.Load(oldPath, out List<string> oldWarnings);
        MapDocument expected = MapJson.Load(newPath, out List<string> newWarnings);
        foreach (string w in oldWarnings) failures.Add("grid upgrade: grid2m.json: " + w);
        foreach (string w in newWarnings) failures.Add("grid upgrade: grid1m.json: " + w);
        if (upgraded == null || expected == null) { failures.Add("grid upgrade: a fixture did not load"); return failures; }
        Check(upgraded.UpgradedFromOlderGrid && !expected.UpgradedFromOlderGrid, "the fixtures are one old file and one new file");
        foreach (string difference in MapJson.Differences(expected, upgraded))
            failures.Add("grid upgrade: C# and grid.py disagree on the fixture: " + difference);
        return failures;
    }
}
