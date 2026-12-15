namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// A map's own say over its ground faces (MapCreation.gdd §1.3). Null on a map: every ground kind shows
/// its own face and the walking line is found from the ground.
/// </summary>
public sealed class MapFrontData
{
    /// <summary>The face under the walking line: a <see cref="GroundFaces"/> id, <see cref="GroundFaces.None"/>,
    /// or null for each ground kind's own.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Apron { get; set; }

    /// <summary>The wall of ground raised over the walking line: an id, none, or null for the kind's own.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Riser { get; set; }

    /// <summary>The walking line as the battlefield row just under it (cells from the top). Null: found
    /// (<see cref="GroundFacePlan.FindLine"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Line { get; set; }

    /// <summary>How far along its strips the map's west edge lies, metres (cells). Maps that share a face then
    /// open on different stretches of it. Null: 0.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Shift { get; set; }

    /// <summary>Columns at which a raised face's end piece is not drawn (the map stands something of its own at
    /// that corner: a stair). Null: every exposed end gets its piece.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int> Bare { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Extra { get; set; }
}

/// <summary>
/// One face: a painted strip, 64 px per metre, exactly one period wide — what stands under a walking line where
/// the ground is solid (MapCreation.gdd §1.3; the art: `Docs/Art/RealmStyleBible.md` §2.9).
/// </summary>
public sealed class GroundFaceDef
{
    public string Id { get; init; }
    /// <summary>The strip's picture (`res://`). It repeats sideways from the map's west edge.</summary>
    public string Texture { get; init; }
    /// <summary>The strip's height in rows: an apron's 6, a tier's 3.</summary>
    public int Rows { get; init; } = GroundFaces.ApronRows;
    /// <summary>A wall that repeats downwards every <see cref="Rows"/>: the face of ground raised over the walking line.</summary>
    public bool Tier { get; init; }
    /// <summary>The strip has holes (the water under a quay, a bridge's arches): the ground's own fill is not drawn
    /// behind it, down to the map's bottom, so what lies behind the battlefield shows.</summary>
    public bool Open { get; init; }
    /// <summary>A living effect on the strip (`WaterFx`: `shore …`), or null.</summary>
    public string Fx { get; init; }
    /// <summary>A liquid that stands before the face (`Data/Balance/Liquids`: Water), drawn as a liquid at rest from
    /// its level down; null: none.</summary>
    public string Liquid { get; init; }
    /// <summary>Its level under the walking line, metres, on a map that holds no pool of that liquid to take the
    /// level from.</summary>
    public float LiquidDepthM { get; init; }
    /// <summary>The face of dry ground that starts LOWER than the walking line (the steps down to a quay's water),
    /// shown from that ground's own surface; null: this face, from as far down as the ground starts. An open face
    /// names a solid one: a step is not a hole.</summary>
    public string Steps { get; init; }
    /// <summary>How a tier ENDS where its terrace stops and the ground beside it is lower: pictures of the end
    /// (a heap of boulders, a buttress), one tier tall, their straight side on the RIGHT, where they meet the face
    /// (mirrored for an east end). Without them the face ends in a vertical cut. They are scenery behind the
    /// fighters: they lean out over the lower ground and block nobody.</summary>
    public string[] Ends { get; init; }
    /// <summary>How far an end's straight side lies inside the face it ends, metres: the two overlap that much.</summary>
    public float EndLapM { get; init; } = 0.7f;
    /// <summary>What grows along the foot of a tier, where it stands on what is under it: a strip that repeats
    /// sideways, so the seam is plants and not a ruled line.</summary>
    public string Foot { get; init; }
    /// <summary>How many cells further along the strip each band of tiers starts, counted up from the walking line
    /// (the first band one step along: it is another stretch than the apron under it, which may be the same
    /// picture): tier over tier is not the same stones twice.</summary>
    public int TierStep { get; init; } = 11;
    /// <summary>How tall an end piece stands, rows (its picture's own height): a taller end rises straight behind it.</summary>
    public int EndRows { get; init; } = GroundFaces.TierRows;
    /// <summary>What lies along the top of raised ground that SLOPES (a hill's shoulder): a ribbon of the face's own
    /// sunlit top, clear along its lower edge, as wide as the strip. The face under a slope is cut along the
    /// ground's line, and a cut shows the middle of the picture; the crest follows the line, each column of it
    /// upright, so the ground's top is its top again. Null: a sloped top stays a bare cut.</summary>
    public string Crest { get; init; }
    /// <summary>What lies along the foot of raised ground that is ONE MASS with the ground under the walking line
    /// (the apron under it is the same picture: a pile of boulders over the line and under it): a band of the
    /// strip from under its top light, clear along a ragged edge above and below, as wide as the strip. It lies
    /// over the seam between the two — in place of the foot strip — and over the apron's sunlit top under the
    /// mass: a bright line there is a walking line nobody walks. Null: the apron keeps its top under the face (a
    /// wall stands ON a meadow).</summary>
    public string Root { get; init; }
    /// <summary>How much of the root lies over the walking line, metres (the rest under it).</summary>
    public float RootOverM { get; init; } = 0.75f;
}

/// <summary>
/// The faces, and which one each ground kind shows. A face covers solid ground only, so nothing a body can
/// reach is ever behind it: which cells those are is read from the map (<see cref="GroundFacePlan"/>), never
/// placed by hand.
/// </summary>
public static class GroundFaces
{
    public const string None = "none";
    /// <summary>An apron is as tall as the walking line stands over a map's bottom edge in a concept's frame.</summary>
    public const int ApronRows = 6;
    /// <summary>A raised terrace's wall is built in tiers this tall.</summary>
    public const int TierRows = 3;

    private const string Vk = "res://Assets/Sprites/Tiles/VanillaKingdom/Face/";
    private const string VkFoam = "res://Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Town/vkt_foam_strip_1.png";

    private static readonly Dictionary<string, GroundFaceDef> Faces = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (string Apron, string Riser, string Bed)> ByGround = new(StringComparer.Ordinal);

    static GroundFaces()
    {
        // Wulin's painted maps opt in by apron. Keep the old rock tile on earlier maps.
        const string bm = "res://Assets/Sprites/Tiles/BambooMaze/Face/";
        Add(new GroundFaceDef { Id = "bm.stone", Texture = bm + "stone.png" });
        Add(new GroundFaceDef { Id = "bm.quay", Texture = bm + "quay.png", Open = true, Liquid = "Water", LiquidDepthM = 1f, Steps = "bm.stone" });
        Add(new GroundFaceDef { Id = "bm.meadow", Texture = bm + "meadow.png", Fx = "sway" });

        // The Vanilla Kingdom (v0.21): written beside the art by `Tools/realm_art/vk_front.py`.
        Add(new GroundFaceDef { Id = "vk.strand", Texture = Vk + "vkf_strand.png", Fx = "shore foam_tex=" + VkFoam });
        Add(new GroundFaceDef { Id = "vk.sand", Texture = Vk + "vkf_strand.png" });      // the same sand, still: a sea's bed
        Add(new GroundFaceDef { Id = "vk.quay", Texture = Vk + "vkf_quay.png", Open = true, Liquid = "Water", LiquidDepthM = 2.6f, Steps = "vk.quay_stone" });
        Add(new GroundFaceDef { Id = "vk.quay_stone", Texture = Vk + "vkf_quay_stone.png" });
        Add(new GroundFaceDef { Id = "vk.embank", Texture = Vk + "vkf_embank.png", Open = true, Liquid = "Water", LiquidDepthM = 3f, Steps = "vk.wall" });
        Add(new GroundFaceDef { Id = "vk.wall", Texture = Vk + "vkf_wall.png" });
        Add(new GroundFaceDef
        {
            Id = "vk.wall_tier", Texture = Vk + "vkf_wall_tier.png", Rows = TierRows, Tier = true,
            Ends = new[] { Vk + "vkf_wall_end_a.png", Vk + "vkf_wall_end_b.png" }, Foot = Vk + "vkf_wall_foot.png",
        });
        Add(new GroundFaceDef { Id = "vk.meadow", Texture = Vk + "vkf_meadow.png", Fx = "sway" });
        Add(new GroundFaceDef { Id = "vk.drystone", Texture = Vk + "vkf_drystone_tier.png", Rows = TierRows, Tier = true, Foot = Vk + "vkf_rock_foot.png" });
        // the hill's pile of boulders (v0.21.1; the owner: "why don't you use what's in the concept figure, the pile of stone?")
        Add(new GroundFaceDef { Id = "vk.rocks", Texture = Vk + "vkf_rocks.png" });
        // ... and over the line: the same pile, a stretch 6 m tall (v0.21.2: a hill is one mass, not shelves of 3 m),
        // with the crest that lies along its top where the ground slopes
        Add(new GroundFaceDef
        {
            Id = "vk.rocks_rise", Texture = Vk + "vkf_rocks.png", Rows = ApronRows, Tier = true,
            Ends = new[] { Vk + "vkf_rock_end_a.png", Vk + "vkf_rock_end_b.png" }, Foot = Vk + "vkf_rock_foot.png",
            Crest = Vk + "vkf_rock_crest.png", Root = Vk + "vkf_rock_root.png",
        });

        ByGround["ground.vk_sand"] = ("vk.strand", null, "vk.sand");
        ByGround["ground.vkt_quay"] = ("vk.quay", "vk.wall_tier", "vk.quay_stone");      // a harbour's bed is its quay's stone
        ByGround["ground.vkc_walk"] = ("vk.embank", "vk.wall_tier", "vk.wall");
        ByGround["ground.vk_terrace"] = ("vk.wall", "vk.wall_tier", null);
        ByGround["ground.vk_grass"] = ("vk.meadow", "vk.rocks_rise", null);
    }

    private static void Add(GroundFaceDef def) => Faces[def.Id] = def;

    public static IEnumerable<GroundFaceDef> All => Faces.Values;
    public static IEnumerable<KeyValuePair<string, (string Apron, string Riser, string Bed)>> Grounds => ByGround;

    public static bool TryGet(string id, out GroundFaceDef def)
    {
        def = null;
        return !string.IsNullOrEmpty(id) && Faces.TryGetValue(id, out def);
    }

    /// <summary>The faces a ground kind shows (null where it has none): under the walking line, over it, and under a
    /// liquid (a sea's bed, which stays a cut: its own material, no wave).</summary>
    public static (string Apron, string Riser, string Bed) Of(string groundId) =>
        groundId != null && ByGround.TryGetValue(groundId, out var faces) ? faces : (null, null, null);
}

/// <summary>One stretch of a face: columns [X0, X1), from row Row0 down <see cref="Rows"/> rows.</summary>
public readonly record struct FaceRun(GroundFaceDef Face, int X0, int X1, int Row0, int Rows, bool Apron)
{
    /// <summary>The strip row shown at Row0: 0 at the walking line, more for ground that starts lower (a step down
    /// to the water shows the face from that far down).</summary>
    public int StripRow { get; init; }
    /// <summary>The liquid that stands before it (null: none), and its level, layer px.</summary>
    public string Liquid { get; init; }
    public float LiquidTopPx { get; init; } = float.NaN;
    /// <summary>A stretch whose ground SLOPES — away under the walking line (a beach going down into its sea), or up
    /// over it (a hill's shoulder): the ground's height at each column boundary from X0 to X1, layer px
    /// (X1 − X0 + 1 values). The strip stays where it is and is cut along this line. Null: the stretch's top is
    /// level, at Row0. Over the line, Row0 is then the row of the stretch's highest point.</summary>
    public float[] TopPx { get; init; }
    /// <summary>A tier's ends: how many rows of its west and east end stand over lower ground beside it (0: the
    /// end is against the map's edge, against ground as high, or the map keeps it bare).</summary>
    public int EndWest { get; init; }
    public int EndEast { get; init; }
}

/// <summary>The liquid that stands before a stretch of faces, as ONE box: from X0 to X1, from its level down to the
/// layer's bottom edge (layer px). <see cref="Joined"/>: the map holds a pool of the same liquid at that level beside
/// it (PoolX0..PoolX1), and that pool's own picture takes this box in — one sheet across the cut and the front, with
/// no join to see.</summary>
public readonly record struct LiquidSheet(string Liquid, float X0, float X1, float Top, float Bottom, bool Joined, float PoolX0, float PoolX1);

/// <summary>
/// Where a battlefield's ground shows a face (MapCreation.gdd §1.3), read from the map alone:
///
///   • a column's GROUND is its run of 1 × 1 ground cells standing on the layer's bottom row; its surface is that
///     run's top;
///   • the WALKING LINE is the lowest surface that at least <see cref="LeastLineColumns"/> dry, level columns share
///     (dry: no liquid lies on it; level: its ground does not slope over its cells) — or the map's own
///     (<see cref="MapFrontData.Line"/>);
///   • the APRON is every ground cell under that line: the land in front of the fight. It FOLLOWS ITS GROUND DOWN A
///     SLOPE: where the ground goes down without a wall (a beach into its sea; the exact line is the ground's own
///     hidden solid), the face goes with it, cut along the slope, wet or dry. A WALL ends it (a drop between two
///     columns): past a wall, a dry column that is lower (a step down to the water) shows its face's
///     <see cref="GroundFaceDef.Steps"/> from its own surface, and a column under a liquid (a harbour's bed) is no
///     front: it stays the cut the fighters swim in and shows its ground's bed face if the kind has one;
///   • a RISER is the ground of a column over the line, from its top down to the line: a terrace's wall. Columns
///     side by side whose tops meet are one stretch, so ground that climbs without a wall (a hill's shoulder; the
///     exact line is the ground's own hidden solid) is ONE face from its foot over its top, cut along that line;
///     a wall between two columns ends a stretch, and its end stands open where the ground beside it is lower.
///
/// A face covers ground cells only. Nothing here is drawn; <c>GroundFace</c> builds the pictures.
/// </summary>
public sealed class GroundFacePlan
{
    public const int LeastLineColumns = 4;

    /// <summary>The row just under the walking line; -1 when the map has none.</summary>
    public int Line { get; private set; } = -1;
    public List<FaceRun> Runs { get; } = new();
    /// <summary>How far along its strips the map's west edge lies, cells (the map's own say, <see cref="MapFrontData.Shift"/>).</summary>
    public int Shift { get; private set; }
    /// <summary>The liquid before the faces, a box per stretch that shares a liquid and a level.</summary>
    public List<LiquidSheet> Sheets { get; } = new();
    public int GridW { get; private set; }
    public int GridH { get; private set; }

    /// <summary>Ground that goes down by no more than this between two columns is a slope the apron follows; more is a wall.</summary>
    public const float SlopeJoinPx = 2f;

    private bool[] _hidden = Array.Empty<bool>();
    private bool[] _faced = Array.Empty<bool>();
    /// <summary>Every body of liquid on the layer, as boxes (layer px).</summary>
    public List<(string Liquid, float X0, float X1, float Top, float Bottom)> PoolBoxes { get; private set; } = new();

    private int[] _surface = Array.Empty<int>();
    private float[] _topL = Array.Empty<float>(), _topR = Array.Empty<float>();

    /// <summary>The height of the ground standing on the layer's bottom row at <paramref name="xPx"/>, layer px
    /// (its exact line where it slopes); +∞ where no ground stands. What a pool lies on: its picture ends here.</summary>
    public float GroundAt(float xPx)
    {
        float cell = MapGrid.PixelsPerCell;
        int c = (int)Math.Floor(xPx / cell);
        if (c < 0 || c >= _topL.Length) return float.PositiveInfinity;
        float t = Math.Clamp(xPx / cell - c, 0f, 1f);
        return _topL[c] + (_topR[c] - _topL[c]) * t;
    }

    /// <summary>The ground cell's own art is not drawn: a face stands for it.</summary>
    public bool Hides(int x, int y) => x >= 0 && y >= 0 && x < GridW && y < GridH && _hidden[y * GridW + x];

    /// <summary>A face covers this cell.</summary>
    public bool Covers(int x, int y) => x >= 0 && y >= 0 && x < GridW && y < GridH && _faced[y * GridW + x];

    public bool IsEmpty => Runs.Count == 0;

    public static GroundFacePlan For(MapDocument doc, MapLayerData layer, Func<string, TileDef> lookup)
    {
        var plan = new GroundFacePlan();
        if (layer == null || layer.Role != MapLayerData.RoleBattlefield || layer.Tiles == null || lookup == null) return plan;
        int w = plan.GridW = layer.GridW, h = plan.GridH = layer.GridH;
        if (w <= 0 || h <= 0) return plan;
        plan._hidden = new bool[w * h];
        plan._faced = new bool[w * h];
        MapFrontData front = doc?.Front;
        plan.Shift = front?.Shift ?? 0;
        if (front?.Apron == GroundFaces.None && front.Riser == GroundFaces.None) return plan;

        // the layer's 1 x 1 ground cells, by kind
        var ground = new string[w * h];
        foreach (PlacedTile tile in layer.Tiles)
        {
            if (tile == null || tile.X < 0 || tile.Y < 0 || tile.X >= w || tile.Y >= h) continue;
            TileDef def = lookup(tile.DefId);
            if (def == null || def.Category != TileCategory.Ground || def.FootprintW != 1 || def.FootprintH != 1) continue;
            ground[tile.Y * w + tile.X] = def.Id;
        }

        // each column's ground: its surface row (h: none stands on the bottom row)
        var surface = new int[w];
        for (int x = 0; x < w; x++)
        {
            int top = h;
            while (top > 0 && ground[(top - 1) * w + x] != null) top--;
            surface[x] = top;
        }

        List<(string Liquid, float X0, float X1, float Top, float Bottom)> pools = Pools(layer);
        plan.PoolBoxes = pools;
        plan._surface = surface;
        plan._topL = new float[w];
        plan._topR = new float[w];
        for (int x = 0; x < w; x++)
            plan._topL[x] = plan._topR[x] = surface[x] >= h ? float.PositiveInfinity : surface[x] * MapGrid.PixelsPerCell;
        Slopes(layer, w, plan._topL, plan._topR);
        // a column whose ground slopes over its cells is no level to stand a line on: the cells under a slope are
        // steps nobody sees, and four of them in a row are not the map's walking line
        var aslope = new bool[w];
        for (int x = 0; x < w; x++)
            aslope[x] = surface[x] < h && (Math.Abs(plan._topL[x] - surface[x] * MapGrid.PixelsPerCell) > 0.5f
                                           || Math.Abs(plan._topR[x] - surface[x] * MapGrid.PixelsPerCell) > 0.5f);
        plan.Line = front?.Line is int given && given > 0 && given < h ? given : FindLine(surface, h, pools, aslope);
        if (plan.Line < 0) return plan;
        int line = plan.Line;
        float linePx = line * MapGrid.PixelsPerCell;

        // which columns the apron reaches: those at the line, and those the ground goes down to without a wall
        float under(float top) => Math.Max(top, linePx);
        var reached = new bool[w];
        for (int x = 0; x < w; x++) reached[x] = surface[x] <= line;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int x = 0; x + 1 < w; x++)
                if (reached[x] && !reached[x + 1] && surface[x + 1] < h && Math.Abs(under(plan._topR[x]) - under(plan._topL[x + 1])) <= SlopeJoinPx)
                    reached[x + 1] = true;
            for (int x = w - 1; x > 0; x--)
                if (reached[x] && !reached[x - 1] && surface[x - 1] < h && Math.Abs(under(plan._topL[x]) - under(plan._topR[x - 1])) <= SlopeJoinPx)
                    reached[x - 1] = true;
        }

        // under the line: the apron; steps (dry ground that starts lower); beds (ground under a liquid)
        var under_ = new (GroundFaceDef Face, int Start, int Skip, GroundFaceDef Water)[w];
        for (int x = 0; x < w; x++)
        {
            if (surface[x] >= h) continue;
            int start = Math.Max(line, surface[x]);
            (string apronId, _, string bedId) = GroundFaces.Of(ground[start * w + x]);
            if (reached[x] && surface[x] > line)
            {
                // ground the apron follows down a slope: the face stays where it is, cut along the ground's line
                if (GroundFaces.TryGet(Pick(front?.Apron, apronId), out GroundFaceDef sloped) && !sloped.Tier)
                    under_[x] = (sloped, line, 0, sloped);
                continue;
            }
            if (surface[x] > line && IsWet(x, surface[x], pools))
            {
                if (front?.Apron != GroundFaces.None && GroundFaces.TryGet(bedId, out GroundFaceDef bed) && !bed.Tier)
                    under_[x] = (bed, start, 0, null);
                continue;
            }
            if (!GroundFaces.TryGet(Pick(front?.Apron, apronId), out GroundFaceDef apron) || apron.Tier) continue;
            if (surface[x] > line && GroundFaces.TryGet(apron.Steps, out GroundFaceDef steps) && !steps.Tier)
                under_[x] = (steps, start, 0, apron);
            else
                under_[x] = (apron, start, start - line, apron);
        }
        for (int x = 0; x < w;)
        {
            var (face, start, skip, water) = under_[x];
            if (face == null) { x++; continue; }
            int x0 = x;
            while (x < w && under_[x].Face == face && under_[x].Start == start && under_[x].Water == water) x++;
            int shown = Math.Max(0, Math.Min(face.Rows - skip, h - start));
            var run = new FaceRun(face, x0, x, start, shown, Apron: true) { StripRow = skip };
            // a stretch that starts at the line may hold ground that slopes away under it: its top, boundary by boundary
            if (start == line && skip == 0)
            {
                var tops = new float[x - x0 + 1];
                bool level = true;
                for (int i = 0; i <= x - x0; i++)
                {
                    tops[i] = i < x - x0 ? under(plan._topL[x0 + i]) : under(plan._topR[x - 1]);
                    level &= Math.Abs(tops[i] - linePx) < 0.5f;
                }
                if (!level) run = run with { TopPx = tops };
            }
            if (water?.Liquid != null)
                run = run with
                {
                    Liquid = water.Liquid,
                    LiquidTopPx = Math.Max(start * MapGrid.PixelsPerCell, LiquidTop(water, x0, x, line, h, pools)),
                };
            plan.Runs.Add(run);
            if (run.TopPx == null) plan.Mark(x0, x, start, face.Open ? h : start + shown, hide: true, faceRows: shown);
            else
                for (int c = x0; c < x; c++)        // a sloped stretch: each column from its own first whole cell
                {
                    int first = Math.Max(start, surface[c]);
                    plan.Mark(c, c + 1, first, face.Open ? h : start + shown, hide: true, faceRows: Math.Max(0, start + shown - first));
                }
        }

        // the risers: ground over the line. A column is raised where its top — its cells', or its slope's exact line —
        // stands over the line; columns side by side whose tops meet are one stretch
        bool raised(int x) => surface[x] < h && Math.Min(plan._topL[x], plan._topR[x]) < linePx - 0.5f;
        string riserOf(int x) => raised(x) ? Pick(front?.Riser, GroundFaces.Of(ground[surface[x] * w + x]).Riser) : null;
        float over(float top) => Math.Min(top, linePx);
        for (int x = 0; x < w;)
        {
            string id = riserOf(x);
            if (!GroundFaces.TryGet(id, out GroundFaceDef face) || !face.Tier) { x++; continue; }
            int x0 = x;
            x++;
            while (x < w && riserOf(x) == id && Math.Abs(over(plan._topR[x - 1]) - over(plan._topL[x])) <= SlopeJoinPx) x++;
            // its top, boundary by boundary, and whether it is level
            var tops = new float[x - x0 + 1];
            float highest = linePx;
            for (int i = 0; i <= x - x0; i++)
            {
                tops[i] = over(i < x - x0 ? plan._topL[x0 + i] : plan._topR[x - 1]);
                highest = Math.Min(highest, tops[i]);
            }
            int top = (int)Math.Floor(highest / MapGrid.PixelsPerCell + 0.01f);
            bool flat = Math.Abs(highest - top * MapGrid.PixelsPerCell) < 0.5f;     // level, and on a row's line
            foreach (float t in tops) flat &= Math.Abs(t - highest) < 0.5f;
            // how much of each end stands over lower ground: down to the neighbour's top, or to the line
            int open(int col, float endTop)
            {
                if (col < 0 || col >= w || (front?.Bare != null && front.Bare.Contains(col < x0 ? x0 : x))) return 0;
                float beside = surface[col] >= h ? linePx : over(col < x0 ? plan._topR[col] : plan._topL[col]);
                return Math.Clamp((int)Math.Floor((beside - endTop) / MapGrid.PixelsPerCell + 0.01f), 0, line - top);
            }
            var run = new FaceRun(face, x0, x, top, line - top, Apron: false) { EndWest = open(x0 - 1, tops[0]), EndEast = open(x, tops[^1]) };
            if (flat)
            {
                plan.Runs.Add(run);
                plan.Mark(x0, x, top, line, hide: true, faceRows: line - top);
                continue;
            }
            plan.Runs.Add(run with { TopPx = tops });
            for (int c = x0; c < x; c++)            // a sloped stretch: each column from its own first whole cell
                plan.Mark(c, c + 1, Math.Min(surface[c], line), line, hide: true, faceRows: Math.Max(0, line - surface[c]));
        }

        // the liquid before the faces: one sheet per stretch of runs side by side with one liquid at one level
        float cell = MapGrid.PixelsPerCell;
        List<FaceRun> wet = plan.Runs.FindAll(r => r.Liquid != null && !float.IsNaN(r.LiquidTopPx));
        wet.Sort((a, b) => a.X0.CompareTo(b.X0));
        for (int i = 0; i < wet.Count;)
        {
            FaceRun first = wet[i];
            int end = first.X1;
            for (i++; i < wet.Count && wet[i].X0 == end && wet[i].Liquid == first.Liquid
                 && Math.Abs(wet[i].LiquidTopPx - first.LiquidTopPx) < 0.5f; i++)
                end = wet[i].X1;
            float px0 = first.X0 * cell, px1 = end * cell, top = first.LiquidTopPx;
            // the nearest pool of that liquid at that level that touches the stretch takes it in
            float gap = 1.5f * cell, poolX0 = 0f, poolX1 = 0f;
            bool joined = false;
            foreach (var pool in pools)
            {
                if (!string.Equals(pool.Liquid, first.Liquid, StringComparison.Ordinal) || Math.Abs(pool.Top - top) > 1f) continue;
                float d = Math.Max(0f, Math.Max(pool.X0 - px1, px0 - pool.X1));
                if (d > gap) continue;
                (gap, joined, poolX0, poolX1) = (d, true, pool.X0, pool.X1);
            }
            plan.Sheets.Add(new LiquidSheet(first.Liquid, px0, px1, top, h * cell, joined, poolX0, poolX1));
        }
        return plan;
    }

    /// <summary>The sheets a pool's picture takes in: those joined to the pool whose walls are x0 and x1.</summary>
    public IEnumerable<LiquidSheet> SheetsOf(string liquid, float x0, float x1)
    {
        foreach (LiquidSheet sheet in Sheets)
            if (sheet.Joined && string.Equals(sheet.Liquid, liquid, StringComparison.Ordinal)
                && Math.Abs(sheet.PoolX0 - x0) <= 1f && Math.Abs(sheet.PoolX1 - x1) <= 1f)
                yield return sheet;
    }

    private static string Pick(string mapSays, string kindSays) =>
        string.IsNullOrEmpty(mapSays) ? kindSays : mapSays == GroundFaces.None ? null : mapSays;

    private void Mark(int x0, int x1, int row0, int row1, bool hide, int faceRows)
    {
        for (int y = row0; y < row1 && y < GridH; y++)
        for (int x = x0; x < x1; x++)
        {
            if (hide) _hidden[y * GridW + x] = true;
            if (y - row0 < faceRows) _faced[y * GridW + x] = true;
        }
    }

    /// <summary>The exact line of ground that does not lie on the grid: a solid tagged `ground` (the hidden helper a
    /// map builder lays under a slope, over the cells that fit wholly under it). Where one covers a column, the
    /// column's top is its upper edge at the column's two sides.</summary>
    private static void Slopes(MapLayerData layer, int w, float[] topL, float[] topR)
    {
        if (layer.Objects == null) return;
        float cell = MapGrid.PixelsPerCell;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        foreach (PlacedObject o in layer.Objects)
        {
            if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || !kind.Greybox) continue;
            foreach (var (collider, _) in ObjectPlacement.WorldColliders(o, kind, index))
            {
                if (collider.Role != ColliderRoles.Solid || !collider.IsClosed || !collider.HasTag("ground")) continue;
                MapPoint[] poly = collider.Outline();
                if (poly.Length < 3) continue;
                float x0 = poly[0].X, x1 = x0;
                foreach (MapPoint p in poly) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); }
                for (int c = Math.Max(0, (int)Math.Floor(x0 / cell)); c < w && c * cell < x1; c++)
                {
                    float left = UpperEdge(poly, Math.Clamp(c * cell, x0 + 0.01f, x1 - 0.01f));
                    float right = UpperEdge(poly, Math.Clamp((c + 1) * cell, x0 + 0.01f, x1 - 0.01f));
                    if (!float.IsNaN(left)) topL[c] = Math.Min(topL[c], left);
                    if (!float.IsNaN(right)) topR[c] = Math.Min(topR[c], right);
                }
            }
        }
    }

    /// <summary>The highest point of a closed outline on the vertical line at x (NaN: the line misses it).</summary>
    private static float UpperEdge(MapPoint[] poly, float x)
    {
        float best = float.NaN;
        for (int i = 0; i < poly.Length; i++)
        {
            MapPoint a = poly[i], b = poly[(i + 1) % poly.Length];
            if ((a.X - x) * (b.X - x) > 0f || Math.Abs(a.X - b.X) < 1e-4f) continue;
            float y = a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X);
            if (float.IsNaN(best) || y < best) best = y;
        }
        return best;
    }

    /// <summary>A liquid lies on the column's surface: over the middle of the cell that stands on it.</summary>
    private static bool IsWet(int x, int surfaceRow, List<(string Liquid, float X0, float X1, float Top, float Bottom)> pools)
    {
        float cell = MapGrid.PixelsPerCell;
        float px = (x + 0.5f) * cell, py = (surfaceRow - 0.5f) * cell;
        foreach (var pool in pools)
            if (px >= pool.X0 && px <= pool.X1 && py >= pool.Top && py <= pool.Bottom) return true;
        return false;
    }

    /// <summary>The walking line: the lowest surface that enough dry, level columns share (-1: none).
    /// <paramref name="sloped"/>: the columns whose ground slopes over their cells (they count for no level).</summary>
    public static int FindLine(int[] surface, int gridH, List<(string Liquid, float X0, float X1, float Top, float Bottom)> pools,
        bool[] sloped = null)
    {
        var counts = new Dictionary<int, int>();
        for (int x = 0; x < surface.Length; x++)
        {
            int s = surface[x];
            if (s <= 0 || s >= gridH) continue;                 // no ground, or ground to the very top
            if (sloped != null && sloped[x]) continue;
            if (IsWet(x, s, pools)) continue;
            counts[s] = counts.TryGetValue(s, out int n) ? n + 1 : 1;
        }
        int line = -1;
        foreach (var (row, n) in counts)
            if (n >= LeastLineColumns && row > line) line = row;
        return line;
    }

    /// <summary>Every body of liquid on the layer as a box, layer px: an object's closed soft collider.</summary>
    public static List<(string Liquid, float X0, float X1, float Top, float Bottom)> Pools(MapLayerData layer)
    {
        var pools = new List<(string, float, float, float, float)>();
        if (layer?.Objects == null) return pools;
        Dictionary<string, PlacedObject> index = ObjectPlacement.Index(layer);
        foreach (PlacedObject o in layer.Objects)
        {
            if (o == null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind)) continue;
            foreach (var (collider, _) in ObjectPlacement.WorldColliders(o, kind, index))
            {
                if (collider.Role != ColliderRoles.Soft || !collider.IsClosed) continue;
                MapPoint[] outline = collider.Outline();
                if (outline.Length < 3) continue;
                float x0 = outline[0].X, x1 = x0, y0 = outline[0].Y, y1 = y0;
                foreach (MapPoint p in outline)
                {
                    x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X);
                    y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y);
                }
                pools.Add((o.Prop(ObjectMarkers.PropLiquid)?.Trim(), x0, x1, y0, y1));
            }
        }
        return pools;
    }

    /// <summary>The level of a face's liquid: that of the map's nearest pool of the same liquid lying under the
    /// walking line — one sheet of water across the cut and the front — else the face's own depth.</summary>
    private static float LiquidTop(GroundFaceDef face, int x0, int x1, int line, int gridH,
        List<(string Liquid, float X0, float X1, float Top, float Bottom)> pools)
    {
        float cell = MapGrid.PixelsPerCell;
        float best = float.NaN, gap = float.MaxValue;
        foreach (var pool in pools)
        {
            if (!string.Equals(pool.Liquid, face.Liquid, StringComparison.Ordinal)) continue;
            if (pool.Top < line * cell || pool.Top >= gridH * cell) continue;
            float d = Math.Max(0f, Math.Max(pool.X0 - x1 * cell, x0 * cell - pool.X1));
            if (d < gap) { gap = d; best = pool.Top; }
        }
        return float.IsNaN(best) ? (line + face.LiquidDepthM) * cell : best;
    }
}
