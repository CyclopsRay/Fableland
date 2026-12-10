namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.Linq;
using Fableland.Map;

/// <summary>
/// GDD §6 — seeded detail generation. Rule-category tiles are invisible editor
/// markers; contiguous same-rule-id cells on a layer flood-fill into "zones",
/// and each zone seeds its own child `DetRandom` stream (via `rng.Sub(...)`) so
/// adding/painting a new zone never reshuffles any other zone's rolls
/// (KNOWLEDGE: determinism rule; T00 rule 5).
///
/// Pure and deterministic: all randomness flows through the caller-supplied
/// <see cref="DetRandom"/> — this class never creates its own unseeded RNG.
///
/// Draw-order contract (kept stable so a seed always reproduces the same
/// result): per zone, (1) roll `count` once, (2) shuffle the zone's candidate
/// cells once, (3) for each attempted candidate, exactly one weighted
/// "which def" roll.
/// </summary>
public static partial class RuleResolver
{
    /// <summary>A spawn-table entry's footprint in cells: a tile kind's own, or an object kind's
    /// art box rounded up to whole metres (v0.16.11: a zone may deal objects — the Vanilla
    /// Kingdom's clouds are objects). False for a rule, an unknown id or an art-less kind.</summary>
    public static bool TryFootprint(string id, out int w, out int h)
    {
        w = h = 0;
        if (string.IsNullOrEmpty(id)) return false;
        if (TileRegistry.TryGet(id, out TileDef def))
        {
            if (def.Category == TileCategory.Rule) return false;
            w = def.FootprintW;
            h = def.FootprintH;
            return w > 0 && h > 0;
        }
        if (!ObjectKindRegistry.TryGet(id, out ObjectKind kind) || ObjectCatalogue.BoxOf(kind) is not float[] box) return false;
        float cell = MapGrid.PixelsPerCell;
        w = Math.Max(1, (int)Math.Ceiling((box[2] - box[0]) / cell - 1e-3f));
        h = Math.Max(1, (int)Math.Ceiling((box[3] - box[1]) / cell - 1e-3f));
        return true;
    }

    /// <summary>True when a spawn-table entry names an object kind (not a tile kind).</summary>
    public static bool IsObjectSpawn(string id) =>
        !string.IsNullOrEmpty(id) && !TileRegistry.TryGet(id, out _) && ObjectKindRegistry.TryGet(id, out _);

    /// <summary>The object a dealt spawn of an object kind becomes: its art box laid into the
    /// spawn's cells, the box's top-left on the anchor cell. Null for a tile spawn.</summary>
    public static PlacedObject ObjectFor(ResolvedSpawn spawn, string id)
    {
        if (spawn?.Object != null)
        {
            // A dealer laid it whole (a haunted vine with its settings): a copy under this id.
            PlacedObject laid = ObjectEditing.Clone(spawn.Object);
            laid.Id = id;
            return laid;
        }
        if (spawn == null || !IsObjectSpawn(spawn.DefId) || !ObjectKindRegistry.TryGet(spawn.DefId, out ObjectKind kind)) return null;
        if (ObjectCatalogue.BoxOf(kind) is not float[] box) return null;
        float cell = MapGrid.PixelsPerCell;
        return new PlacedObject { Id = id, Kind = kind.Id, X = spawn.X * cell - box[0], Y = spawn.Y * cell - box[1] };
    }

    /// <summary>True when some layer of the map has a rule zone painted.</summary>
    public static bool HasRuleZones(MapDocument doc)
    {
        if (doc?.Layers == null) return false;
        foreach (MapLayerData layer in doc.Layers)
            if (layer?.Tiles != null)
                foreach (PlacedTile t in layer.Tiles)
                    if (t != null && TileRegistry.TryGet(t.DefId, out TileDef def) && def.Category == TileCategory.Rule) return true;
        return false;
    }

    /// <summary>
    /// GDD §6 — the map as a fight plays it: every rule zone dealt from <paramref name="rng"/> (the
    /// arena passes the run's stream for the node, so the same run and node deal the same clouds and
    /// another node on the same map deals others; the Playtest a fresh seed, or the preview's).
    /// Dealt tiles join their layer's tiles, dealt objects its objects (ids <c>rz1</c>, <c>rz2</c> …).
    /// The document passed in is never changed: a map with zones is copied (its layers' lists, not
    /// the pieces in them), one without is returned as it is.
    /// </summary>
    public static MapDocument ForPlay(MapDocument doc, DetRandom rng, out List<ResolvedSpawn> dealt, int nodeLevel = 0)
    {
        dealt = new List<ResolvedSpawn>();
        if (doc?.Layers == null || rng == null || !HasRuleZones(doc)) return doc;
        List<ResolvedSpawn> spawns = Resolve(doc, rng, out _, nodeLevel);
        if (spawns.Count == 0) return doc;

        MapDocument copy = doc.CopyForPlay();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (MapLayerData layer in copy.Layers)
            if (layer?.Objects != null)
                foreach (PlacedObject o in layer.Objects)
                    if (o?.Id != null) ids.Add(o.Id);
        int next = 1;
        foreach (ResolvedSpawn spawn in spawns)
        {
            if (spawn.LayerIndex < 0 || spawn.LayerIndex >= copy.Layers.Count || copy.Layers[spawn.LayerIndex] == null) continue;
            MapLayerData layer = copy.Layers[spawn.LayerIndex];
            if (!IsObjectSpawn(spawn.DefId))
            {
                layer.Tiles.Add(new PlacedTile { DefId = spawn.DefId, X = spawn.X, Y = spawn.Y });
                dealt.Add(spawn);
                continue;
            }
            while (ids.Contains("rz" + next)) next++;
            PlacedObject o = ObjectFor(spawn, "rz" + next);
            if (o == null) continue;
            ids.Add(o.Id);
            (layer.Objects ??= new List<PlacedObject>()).Add(o);
            dealt.Add(spawn);
        }
        return copy;
    }

    /// <param name="nodeLevel">The fight's node level, for a zone that deals more at higher ones
    /// (<see cref="RuleProps.MoreFromLevel"/>); 0 when nobody says (the editor).</param>
    public static List<ResolvedSpawn> Resolve(MapDocument doc, DetRandom rng, out List<string> warnings, int nodeLevel = 0)
    {
        warnings = new List<string>();
        var results = new List<ResolvedSpawn>();
        if (doc?.Layers == null || rng == null) return results;

        var allZones = new List<Zone>();
        for (int layerIndex = 0; layerIndex < doc.Layers.Count; layerIndex++)
        {
            foreach (var zone in FindZones(doc.Layers[layerIndex]))
            {
                zone.LayerIndex = layerIndex;
                allZones.Add(zone);
            }
        }

        // Stable resolution order (GDD §6): (layerIndex, anchorY, anchorX).
        allZones.Sort((a, b) =>
        {
            int c = a.LayerIndex.CompareTo(b.LayerIndex);
            if (c != 0) return c;
            c = a.AnchorY.CompareTo(b.AnchorY);
            if (c != 0) return c;
            return a.AnchorX.CompareTo(b.AnchorX);
        });

        // Per-layer running occupied set: seeded from the layer's REAL (non-Rule) tiles,
        // then grown by each accepted spawn's footprint+reserve cells as zones resolve in
        // the stable order above. Later zones see earlier spawns; nothing ever reshuffles
        // an earlier zone's own rolls (its zoneRng stream is independent of this set).
        var perLayerOccupied = new Dictionary<int, HashSet<(int x, int y)>>();

        foreach (var zone in allZones)
        {
            if (!TileRegistry.TryGet(zone.RuleDefId, out var ruleDef) || ruleDef.RuleProps == null)
                continue; // unresolvable rule def id: nothing to generate, skip silently

            if (!perLayerOccupied.TryGetValue(zone.LayerIndex, out var occupied))
            {
                occupied = BuildRealOccupancy(doc.Layers[zone.LayerIndex]);
                perLayerOccupied[zone.LayerIndex] = occupied;
            }

            var rp = ruleDef.RuleProps;

            // THE ZONE'S LATTICE. A rule places its tiles on the module its spawn table is
            // made of — the largest step that divides every footprint in it (2 cells for the
            // clouds, which were drawn on the 2 m cell). The zone is read in blocks of that
            // step from its own corner: a block wholly inside the zone is one candidate, the
            // random stream is named by the zone's corner in blocks, and the reserve margin
            // is rounded in blocks. So a zone painted on the 2 m grid and carried to the 1 m
            // grid deals exactly the tiles it always dealt, and a table of 1 m tiles gets a
            // 1 m lattice without a line changing here.
            int step = LatticeStep(rp);
            var zoneRng = rng.Sub($"zone:{zone.LayerIndex}:{FloorDiv(zone.AnchorX, step)}:{FloorDiv(zone.AnchorY, step)}");

            // A named dealer lays its zone its own way (the Vine Zone's obstacles, KingdomOfHorror.gdd §7.2).
            if (rp.Dealer != null)
            {
                if (rp.Dealer == ObstacleDealer) DealObstacles(zone, doc.Layers[zone.LayerIndex], occupied, rp, zoneRng, nodeLevel, results, warnings);
                else warnings.Add($"zone at L{zone.LayerIndex} ({zone.AnchorX},{zone.AnchorY}): unknown dealer '{rp.Dealer}'");
                continue;
            }

            int countMax = Math.Max(rp.CountMin, rp.CountMax);
            int count = zoneRng.Range(rp.CountMin, countMax); // (1) count first

            var candidates = new List<(int x, int y)>();
            foreach (var cell in zone.Cells)
                if ((cell.x - zone.AnchorX) % step == 0 && (cell.y - zone.AnchorY) % step == 0 &&
                    FootprintFitsZone(zone.Cells, cell.x, cell.y, step, step))
                    candidates.Add(cell);
            if (candidates.Count == 0) continue;   // a zone thinner than one block of its lattice
            candidates.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            zoneRng.Shuffle(candidates); // (2) shuffle once

            int accepted = 0;
            int attempts = 0;
            int maxAttempts = Math.Max(0, 4 * count);
            int ci = 0;

            while (accepted < count && attempts < maxAttempts)
            {
                var (cx, cy) = candidates[ci % candidates.Count];
                ci++;
                attempts++;

                // A zone may be as small as one cell. Pick only definitions whose full
                // footprint can actually fit at this candidate, otherwise a heavily weighted
                // 2x1 cloud can starve the valid 1x1 cloud forever.
                List<(string DefId, int Weight)> fittingTable = FittingSpawnTable(rp.SpawnTable, zone.Cells, cx, cy);
                string chosenDefId = WeightedPick(fittingTable, zoneRng); // (3) per-attempt def roll
                if (chosenDefId == null)
                {
                    if (!HasPlaceableEntry(rp.SpawnTable)) break; // empty/degenerate spawn table: never place anything
                    continue;                                     // nothing fits at this block; another may
                }

                if (!TryFootprint(chosenDefId, out int fw, out int fh)) continue;

                // Reserve rect: ReserveW x ReserveH centered on the footprint, rounding the
                // extra margin toward top-left (an odd leftover cell goes to the top/left
                // side). Reserve may extend beyond the zone — it's spacing only.
                int totalW = Math.Max(rp.ReserveW, fw);
                int totalH = Math.Max(rp.ReserveH, fh);
                int extraW = totalW - fw;
                int extraH = totalH - fh;
                int marginLeft = (extraW / step + 1) / 2 * step + extraW % step;
                int marginTop = (extraH / step + 1) / 2 * step + extraH % step;
                int rx0 = cx - marginLeft;
                int ry0 = cy - marginTop;

                bool overlapsOccupied = false;
                for (int dy = 0; dy < totalH && !overlapsOccupied; dy++)
                    for (int dx = 0; dx < totalW && !overlapsOccupied; dx++)
                        if (occupied.Contains((rx0 + dx, ry0 + dy)))
                            overlapsOccupied = true;
                if (overlapsOccupied) continue;

                results.Add(new ResolvedSpawn
                {
                    LayerIndex = zone.LayerIndex,
                    DefId = chosenDefId,
                    X = cx,
                    Y = cy,
                    Tags = rp.Tags ?? Array.Empty<string>(),
                });
                accepted++;

                for (int dy = 0; dy < totalH; dy++)
                    for (int dx = 0; dx < totalW; dx++)
                        occupied.Add((rx0 + dx, ry0 + dy));
            }

            if (accepted < count)
                warnings.Add($"zone at L{zone.LayerIndex} ({zone.AnchorX},{zone.AnchorY}) placed {accepted}/{count}");
        }

        return results;
    }

    /// <summary>Pure regression guards. A Cloud Zone one small cloud wide must deal exactly that
    /// cloud — impossible entries are filtered before the weighted roll rather than starving the
    /// only fitting one; a zone deals the same for the same seed; an object standing in a zone
    /// keeps its clouds out (v0.16.11: the zone deals the realm's cloud objects).</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        if (!TryFootprint("vk.cloud_s", out int sw, out int sh) || !TryFootprint("vk.cloud_l", out int lw, out _))
        {
            failures.Add("rule self-test: the realm's cloud kinds (vk.cloud_s, vk.cloud_l) have no footprint");
            return failures;
        }

        // A zone exactly one small cloud wide (the smallest in the table) and as tall.
        MapDocument Zone(int w, int h, List<PlacedObject> objects = null)
        {
            var layer = new MapLayerData { Role = MapLayerData.RoleBattlefield, GridW = w + 4, GridH = h + 4, Objects = objects };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    layer.Tiles.Add(new PlacedTile { DefId = "rule.cloudZone", X = 2 + x, Y = 2 + y });
            return new MapDocument { Id = "rule-resolver-self-test", Layers = new List<MapLayerData> { layer } };
        }

        MapDocument tight = Zone(sw, sh);
        for (int i = 0; i < 16; i++)
        {
            List<ResolvedSpawn> results = Resolve(tight, new DetRandom("rule-fit-" + i), out _);
            bool fits = results.Count == 1 && TryFootprint(results[0].DefId, out int w, out int h) &&
                        results[0].X >= 2 && results[0].Y >= 2 && results[0].X + w <= 2 + sw && results[0].Y + h <= 2 + sh;
            if (!fits) failures.Add($"a Cloud Zone one small cloud wide, seed {i}: expected one small cloud inside it, got {results.Count}" +
                                    (results.Count == 1 ? $" ({results[0].DefId} at {results[0].X},{results[0].Y})" : ""));
        }

        MapDocument wide = Zone(lw * 6, 6);
        string a = string.Join(";", Resolve(wide, new DetRandom("same"), out _).ConvertAll(r => $"{r.DefId}@{r.X},{r.Y}"));
        string b = string.Join(";", Resolve(wide, new DetRandom("same"), out _).ConvertAll(r => $"{r.DefId}@{r.X},{r.Y}"));
        if (a != b || a.Length == 0) failures.Add($"a Cloud Zone must deal the same clouds for the same seed ('{a}' then '{b}')");

        // An object whose art covers the whole zone keeps every cloud out.
        if (ObjectKindRegistry.TryGet("vk.cloud_l", out ObjectKind big) && ObjectCatalogue.BoxOf(big) is float[] bigBox)
        {
            float cell = MapGrid.PixelsPerCell;
            var cover = new PlacedObject { Id = "cover", Kind = big.Id, X = 2 * cell - bigBox[0], Y = 2 * cell - bigBox[1] };
            int under = Resolve(Zone(lw, 1, new List<PlacedObject> { cover }), new DetRandom("covered"), out _).Count;
            if (under != 0) failures.Add($"an object standing over a Cloud Zone must keep its clouds out (dealt {under})");
        }

        // The map as a fight plays it: the dealt clouds are objects on the zone's layer, the
        // document itself untouched.
        MapDocument play = ForPlay(wide, new DetRandom("play"), out List<ResolvedSpawn> dealt);
        int before = wide.Layers[0].Objects?.Count ?? 0;
        int after = play.Layers[0].Objects?.Count ?? 0;
        if (dealt.Count == 0 || after != before + dealt.Count || play == wide)
            failures.Add($"a fight's copy must carry the dealt clouds as objects ({dealt.Count} dealt, {after - before} placed) and leave the map alone");

        return failures;
    }

    /// <summary>The module a rule's spawn table is made of, in cells: the largest step that
    /// divides every footprint in it (1 when the table is empty or holds an unknown kind).</summary>
    private static int LatticeStep(RuleProps rule)
    {
        int step = 0;
        if (rule?.SpawnTable != null)
            foreach (var (defId, weight) in rule.SpawnTable)
            {
                if (weight <= 0) continue;
                if (!TryFootprint(defId, out int w, out int h)) return 1;
                step = Gcd(Gcd(step, w), h);
            }
        return Math.Max(1, step);
    }

    private static bool HasPlaceableEntry(List<(string DefId, int Weight)> table)
    {
        if (table == null) return false;
        foreach (var (defId, weight) in table)
            if (weight > 0 && TryFootprint(defId, out _, out _)) return true;
        return false;
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0) (a, b) = (b, a % b);
        return Math.Abs(a);
    }

    private static int FloorDiv(int value, int divisor) =>
        (value - ((value % divisor) + divisor) % divisor) / divisor;

    private static List<(string DefId, int Weight)> FittingSpawnTable(
        List<(string DefId, int Weight)> table, HashSet<(int x, int y)> zoneCells, int anchorX, int anchorY)
    {
        var fitting = new List<(string DefId, int Weight)>();
        if (table == null || zoneCells == null) return fitting;

        foreach (var entry in table)
        {
            if (entry.Weight <= 0 || !TryFootprint(entry.DefId, out int w, out int h)) continue;
            if (FootprintFitsZone(zoneCells, anchorX, anchorY, w, h))
                fitting.Add(entry);
        }
        return fitting;
    }

    private static bool FootprintFitsZone(HashSet<(int x, int y)> zoneCells,
        int anchorX, int anchorY, int footprintW, int footprintH)
    {
        for (int dy = 0; dy < footprintH; dy++)
            for (int dx = 0; dx < footprintW; dx++)
                if (!zoneCells.Contains((anchorX + dx, anchorY + dy))) return false;
        return true;
    }

    private static string WeightedPick(List<(string DefId, int Weight)> table, DetRandom rng)
    {
        if (table == null || table.Count == 0) return null;

        int total = 0;
        foreach (var (_, w) in table) total += Math.Max(0, w);
        if (total <= 0) return null;

        int r = rng.Range(1, total);
        int cumulative = 0;
        foreach (var (defId, w) in table)
        {
            cumulative += Math.Max(0, w);
            if (r <= cumulative) return defId;
        }
        return table[^1].DefId; // unreachable in practice; defensive fallback
    }

    /// <summary>Real (non-Rule) tiles' footprint cells for a layer, and the cells the art of its
    /// objects covers (v0.16.11: a zone painted over a tower never deals a cloud into it). A Rule
    /// tile is an invisible editor marker, not real occupying content — it is exactly the area
    /// zones are allowed to fill, so it's excluded here; so are markers and art-less greyboxes.</summary>
    private static HashSet<(int x, int y)> BuildRealOccupancy(MapLayerData layer)
    {
        var set = new HashSet<(int x, int y)>();
        if (layer?.Tiles != null)
            foreach (var tile in layer.Tiles)
            {
                if (!TileRegistry.TryGet(tile.DefId, out var def) || def.Category == TileCategory.Rule)
                    continue;

                for (int dy = 0; dy < def.FootprintH; dy++)
                    for (int dx = 0; dx < def.FootprintW; dx++)
                        set.Add((tile.X + dx, tile.Y + dy));
            }

        if (layer?.Objects != null && layer.Objects.Count > 0)
        {
            Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
            float cell = MapGrid.PixelsPerCell;
            foreach (PlacedObject o in layer.Objects)
            {
                if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || kind.IsMarker) continue;
                // A background (a wall behind the fight whose body blocks nobody, v0.17.27) takes no room:
                // what a zone deals stands in front of it.
                if (kind.IsBackground) continue;
                if (ObjectCatalogue.BoxOf(kind) is not float[] box) continue;
                ObjectFrame frame = ObjectPlacement.FrameOf(o, index, 0);
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (MapPoint corner in new[] { new MapPoint(box[0], box[1]), new MapPoint(box[2], box[1]), new MapPoint(box[0], box[3]), new MapPoint(box[2], box[3]) })
                {
                    MapPoint q = frame.Apply(corner);
                    x0 = Math.Min(x0, q.X); y0 = Math.Min(y0, q.Y); x1 = Math.Max(x1, q.X); y1 = Math.Max(y1, q.Y);
                }
                for (int cy = (int)Math.Floor(y0 / cell); cy < (int)Math.Ceiling(y1 / cell); cy++)
                    for (int cx = (int)Math.Floor(x0 / cell); cx < (int)Math.Ceiling(x1 / cell); cx++)
                        set.Add((cx, cy));
            }
        }

        return set;
    }

    /// <summary>Flood-fills contiguous (4-connectivity) same-rule-id cells on a layer into
    /// zones. Iteration/seed order is derived purely from static layer data (never RNG), so
    /// zone membership itself is order-independent and deterministic.</summary>
    private static List<Zone> FindZones(MapLayerData layer)
    {
        var zones = new List<Zone>();
        if (layer?.Tiles == null) return zones;

        var ruleCell = new Dictionary<(int x, int y), string>();
        foreach (var tile in layer.Tiles)
        {
            if (!TileRegistry.TryGet(tile.DefId, out var def) || def.Category != TileCategory.Rule)
                continue;

            for (int dy = 0; dy < def.FootprintH; dy++)
                for (int dx = 0; dx < def.FootprintW; dx++)
                    ruleCell[(tile.X + dx, tile.Y + dy)] = tile.DefId;
        }

        var visited = new HashSet<(int x, int y)>();
        var seeds = ruleCell.Keys.ToList();
        seeds.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));

        foreach (var seed in seeds)
        {
            if (visited.Contains(seed)) continue;

            string ruleId = ruleCell[seed];
            var cells = new HashSet<(int x, int y)>();
            var queue = new Queue<(int x, int y)>();
            queue.Enqueue(seed);
            visited.Add(seed);

            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                cells.Add((x, y));

                var neighbors = new (int x, int y)[]
                {
                    (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1),
                };
                foreach (var n in neighbors)
                {
                    if (visited.Contains(n)) continue;
                    if (!ruleCell.TryGetValue(n, out var nRuleId) || nRuleId != ruleId) continue;
                    visited.Add(n);
                    queue.Enqueue(n);
                }
            }

            int ax = int.MaxValue, ay = int.MaxValue;
            foreach (var (x, y) in cells)
            {
                if (y < ay || (y == ay && x < ax)) { ay = y; ax = x; }
            }

            zones.Add(new Zone { RuleDefId = ruleId, Cells = cells, AnchorX = ax, AnchorY = ay });
        }

        return zones;
    }

    private sealed class Zone
    {
        public int LayerIndex;
        public string RuleDefId;
        public HashSet<(int x, int y)> Cells;
        public int AnchorX;
        public int AnchorY;
    }
}

/// <summary>One spawn resolved by <see cref="RuleResolver"/>, for a specific layer/cell.</summary>
public sealed class ResolvedSpawn
{
    public int LayerIndex { get; set; }
    public string DefId { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public string[] Tags { get; set; }

    /// <summary>The object a dealer laid whole, settings and all (a haunted vine); null when the
    /// spawn is a tile or an object built from its kind's art box (<see cref="RuleResolver.ObjectFor"/>).</summary>
    public PlacedObject Object { get; set; }
}
