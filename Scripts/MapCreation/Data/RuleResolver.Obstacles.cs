namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.Globalization;
using Fableland.Data;
using Fableland.Map;

/// <summary>
/// The Vine Zone's dealer (KingdomOfHorror.gdd §7.2): painted over the low places, a zone deals 1 to 3
/// haunted vines or trees each fight (one more from its rule's node level), each on a root that has
/// room to grow: a free cell of the zone with solid ground behind it, the body's cells free of
/// terrain and inside the zone. A vine's direction is its root's (the stream shuffles the roots).
/// The rule's table names the plants of the vine's family by their kinds (§5.2a: the bush, the briar,
/// the vine, the great vine) and the tree; at each root only the plants that FIT are in the draw — a
/// plant whose least length has room there — so a low place gets a bush and only a tall one a great
/// vine. Its length is drawn from the whole lengths that are that plant and cut to the room there is,
/// its speed from the rule's weights (slow common, fast rare); a dealt vine starts as a sprout, 1 m
/// thick. A tree stands up on a floor wide enough for its trunk, with room for all of it. Same draw
/// order rule as the clouds: (1) the count, (2) one shuffle of the roots, (3) per attempt the kind
/// (of those that fit: a root where nothing fits takes no draw), then the length, then the speed — so
/// a seed always deals the same.
/// </summary>
public static partial class RuleResolver
{
    /// <summary>The dealer name a rule gives to deal obstacles.</summary>
    public const string ObstacleDealer = "obstacles";

    /// <summary>Is <paramref name="dealer"/> a dealer a rule may name?</summary>
    public static bool IsDealer(string dealer) => dealer == ObstacleDealer;

    /// <summary>Can <paramref name="dealer"/> deal the kind <paramref name="id"/>? (The content check.)</summary>
    public static bool Deals(string dealer, string id) => dealer == ObstacleDealer && RoomOf(id) != null;

    /// <summary>The room an obstacle kind needs, by its behaviour (a registry: data names it).</summary>
    private sealed record ObstacleRoom(int ThicknessCells, int MinLength, int MaxLength, bool UpOnly);

    private static readonly Dictionary<string, Func<ObjectKind, ObstacleRoom>> Rooms = new(StringComparer.Ordinal)
    {
        // A vine's kind stands for one plant of the family (§5.2a): the plant its own length makes. Its
        // copies are dealt the whole lengths that are that plant, so what is dealt as a bush plays as one.
        ["hauntedVine"] = kind =>
        {
            VinePlant plant = ObstacleSettings.PlantOf(ObstacleSettings.Defaults(kind));
            (int least, int most) = HauntedVineFamily.WholeLengths(plant);
            if (least > most) return null;
            return new ObstacleRoom(Math.Max(1, (int)Math.Round(plant.Numbers.Body.MinThicknessM)), least, most, UpOnly: false);
        },
        ["hauntedTree"] = _ =>
        {
            var n = Balance.Load<HauntedTreeNumbers>(HauntedTreeNumbers.Path);
            int height = (int)Math.Ceiling(n.Trunk.HeightM);
            return new ObstacleRoom(Math.Max(1, (int)Math.Ceiling(n.Trunk.WidthM)), height, height, UpOnly: true);
        },
    };

    private static readonly GrowDirection[] Directions = { GrowDirection.Up, GrowDirection.Down, GrowDirection.Left, GrowDirection.Right };

    private static ObstacleRoom RoomOf(string kindId)
    {
        if (!ObjectKindRegistry.TryGet(kindId, out ObjectKind kind) || kind.Behaviours == null) return null;
        foreach (BehaviourDef b in kind.Behaviours)
            if (b?.Type != null && Rooms.TryGetValue(b.Type, out Func<ObjectKind, ObstacleRoom> room)) return room(kind);
        return null;
    }

    private static void DealObstacles(Zone zone, MapLayerData layer, HashSet<(int x, int y)> occupied, RuleProps rp,
        DetRandom rng, int nodeLevel, List<ResolvedSpawn> results, List<string> warnings)
    {
        int countMax = Math.Max(rp.CountMin, rp.CountMax);
        int count = rng.Range(rp.CountMin, countMax);                                     // (1) count first
        if (rp.MoreFromLevel > 0 && nodeLevel >= rp.MoreFromLevel) count = Math.Min(countMax, count + 1);

        HashSet<(int x, int y)> solid = SolidCells(layer);
        var roots = new List<(int X, int Y, GrowDirection D)>();
        foreach ((int x, int y) cell in zone.Cells)
            foreach (GrowDirection d in Directions)
            {
                (int dx, int dy) = StepOf(d);
                if (!solid.Contains(cell) && solid.Contains((cell.x - dx, cell.y - dy))) roots.Add((cell.x, cell.y, d));
            }
        if (roots.Count == 0)
        {
            warnings.Add($"zone at L{zone.LayerIndex} ({zone.AnchorX},{zone.AnchorY}): no root with solid ground behind it");
            return;
        }
        roots.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X != b.X ? a.X.CompareTo(b.X) : a.D.CompareTo(b.D));
        rng.Shuffle(roots);                                                                // (2) shuffle once

        List<(string Id, int Weight)> speeds = SpeedWeights(rp);
        int accepted = 0, attempts = 0, next = 0;
        while (accepted < count && attempts < 4 * count)
        {
            (int x, int y, GrowDirection d) = roots[next++ % roots.Count];
            attempts++;
            // What fits this root, before the weighted pick (a kind that cannot fit is never drawn): its
            // least body has room here. A root where nothing fits takes no draw from the stream.
            var fitting = new List<(string DefId, int Weight)>();
            var free = new Dictionary<string, (ObstacleRoom Room, int Cells)>(StringComparer.Ordinal);
            foreach ((string id, int weight) in rp.SpawnTable)
            {
                if (free.ContainsKey(id) || RoomOf(id) is not ObstacleRoom r || (r.UpOnly && d != GrowDirection.Up)) continue;
                int cells = Room(zone.Cells, solid, occupied, x, y, d, r.ThicknessCells, r.MaxLength);
                if (cells < r.MinLength) continue;
                fitting.Add((id, weight));
                free[id] = (r, cells);
            }
            string kindId = WeightedPick(fitting, rng);                                    // (3) the kind…
            if (kindId == null) continue;
            (ObstacleRoom room, int roomCells) = free[kindId];
            int want = rng.Range(room.MinLength, Math.Max(room.MinLength, room.MaxLength)); // …the length…
            string speed = WeightedPick(speeds, rng) ?? "medium";                          // …the speed
            int length = Math.Min(want, roomCells);

            var spec = new ObstacleSpec
            {
                Direction = d,
                LengthM = length,
                ThicknessM = room.ThicknessCells,
                Speed = Enum.TryParse(speed, true, out GrowthSpeed s) ? s : GrowthSpeed.Medium,
                Grown = false,
            };
            (float px, float py) = RootPoint(x, y, d, room.ThicknessCells);
            float cell = MapGrid.PixelsPerCell;
            results.Add(new ResolvedSpawn
            {
                LayerIndex = zone.LayerIndex,
                DefId = kindId,
                X = x,
                Y = y,
                Tags = rp.Tags ?? Array.Empty<string>(),
                Object = new PlacedObject
                {
                    Kind = kindId,
                    X = px * cell,
                    Y = py * cell,
                    Props = spec.ToProps(),
                    Geometry = ObstacleGeometry(spec),
                },
            });
            accepted++;
            int margin = Math.Max(0, rp.ReserveW);
            foreach ((int bx, int by) in BodyCells(x, y, d, room.ThicknessCells, length))
                for (int my = -margin; my <= margin; my++)
                    for (int mx = -margin; mx <= margin; mx++)
                        occupied.Add((bx + mx, by + my));
        }
        if (accepted < count)
            warnings.Add($"zone at L{zone.LayerIndex} ({zone.AnchorX},{zone.AnchorY}) placed {accepted}/{count} obstacles");
    }

    /// <summary>How long a body may be from this root (up to <paramref name="want"/>): its cells
    /// inside the zone, free of terrain and of what was dealt before; the ground behind every column.</summary>
    private static int Room(HashSet<(int x, int y)> zoneCells, HashSet<(int x, int y)> solid, HashSet<(int x, int y)> occupied,
        int x, int y, GrowDirection d, int thickness, int want)
    {
        (int dx, int dy) = StepOf(d);
        (int ax, int ay) = d is GrowDirection.Up or GrowDirection.Down ? (1, 0) : (0, 1);
        for (int i = 0; i < thickness; i++)
            if (!solid.Contains((x + ax * i - dx, y + ay * i - dy))) return 0;
        for (int j = 0; j < want; j++)
            for (int i = 0; i < thickness; i++)
            {
                (int cx, int cy) = (x + ax * i + dx * j, y + ay * i + dy * j);
                if (!zoneCells.Contains((cx, cy)) || solid.Contains((cx, cy)) || occupied.Contains((cx, cy))) return j;
            }
        return want;
    }

    private static IEnumerable<(int x, int y)> BodyCells(int x, int y, GrowDirection d, int thickness, int length)
    {
        (int dx, int dy) = StepOf(d);
        (int ax, int ay) = d is GrowDirection.Up or GrowDirection.Down ? (1, 0) : (0, 1);
        for (int j = 0; j < length; j++)
            for (int i = 0; i < thickness; i++)
                yield return (x + ax * i + dx * j, y + ay * i + dy * j);
    }

    /// <summary>The root, in cells: the middle of the body's base, on the surface it grows from.</summary>
    private static (float X, float Y) RootPoint(int x, int y, GrowDirection d, int thickness) => d switch
    {
        GrowDirection.Up => (x + thickness * 0.5f, y + 1f),
        GrowDirection.Down => (x + thickness * 0.5f, y),
        GrowDirection.Left => (x + 1f, y + thickness * 0.5f),
        _ => (x, y + thickness * 0.5f),
    };

    private static (int X, int Y) StepOf(GrowDirection d)
    {
        (float x, float y) = ObstacleSpec.Step(d);
        return ((int)x, (int)y);
    }

    /// <summary>A copy's drawn shape (the editor draws a greybox from it): its body at full length.</summary>
    public static ColliderDef ObstacleGeometry(ObstacleSpec spec)
    {
        float cell = MapGrid.PixelsPerCell;
        (float x0, float y0, float x1, float y1) = spec.Box();
        return new ColliderDef
        {
            Role = ColliderRoles.Trigger,
            Shape = "rect",
            Center = new[] { (x0 + x1) * 0.5f * cell, (y0 + y1) * 0.5f * cell },
            Size = new[] { (x1 - x0) * cell, (y1 - y0) * cell },
        };
    }

    /// <summary>Cells of whole solid ground: Ground tiles that fill their footprint (a ramp is not one).</summary>
    private static HashSet<(int x, int y)> SolidCells(MapLayerData layer)
    {
        var set = new HashSet<(int x, int y)>();
        if (layer?.Tiles == null) return set;
        foreach (PlacedTile tile in layer.Tiles)
        {
            if (tile == null || !TileRegistry.TryGet(tile.DefId, out TileDef def) || def.Category != TileCategory.Ground || def.EffectArea != null)
                continue;
            for (int dy = 0; dy < def.FootprintH; dy++)
                for (int dx = 0; dx < def.FootprintW; dx++)
                    set.Add((tile.X + dx, tile.Y + dy));
        }
        return set;
    }

    /// <summary>The rule's "speeds" option ("slow:5,medium:3,fast:1"), medium alone without one.</summary>
    private static List<(string Id, int Weight)> SpeedWeights(RuleProps rp)
    {
        var list = new List<(string Id, int Weight)>();
        if (rp.Options != null && rp.Options.TryGetValue("speeds", out string text) && text != null)
            foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] pair = part.Split(':');
                if (pair.Length == 2 && int.TryParse(pair[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) && w > 0)
                    list.Add((pair[0], w));
            }
        if (list.Count == 0) list.Add(("medium", 1));
        return list;
    }
}
