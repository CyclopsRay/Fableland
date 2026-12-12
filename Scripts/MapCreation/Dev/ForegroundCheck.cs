namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Fableland.Data;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Presentation.Liquids;

/// <summary>
/// The foreground's check (MapCreation.gdd §1.3, `Docs/Art/RealmStyleBible.md` §2.9, v0.21), headless:
///
///     Godot --headless --path . res://Scenes/MapCreation/ForegroundCheck.tscn      # exit 0 = clean
///
/// What the foreground promises is that it never costs the fight its clarity. So:
///
/// • the faces: every ground kind's faces exist with their pictures (an apron 6 m, a tier 3 m, no clear pixel in a
///   face that is not open), an open face names solid steps, a living face's shader compiles; a tier's end pieces
///   are a tier tall and lean out (clear at their far top), its foot strip is low and broken along its top;
/// • the rule, on made-up ground: where the walking line is found, what an apron, a riser, a step and a bed are,
///   which ends of a terrace stand open, how a face follows ground that slopes away and where a strand's sea
///   begins, what a map's own say changes, and that ground that stands on nothing has no face;
/// • the ten Vanilla Kingdom maps: each has its walking line 6 m over its bottom edge (7 m where a basin is deeper);
///   every faced cell is ground, so no cell a body can reach from the spawn is behind a face; no paint of a front
///   layer stands over the walking line or over water a body can swim in, wherever the camera carries it; the water
///   before a quay is one sheet with the basin beside it, and each mirror lies on the water it mirrors;
/// • built for real: the faces' sprites, their regions and materials, the ground's own art gone from under them, the
///   liquid's boxes; the beach cut along its slope, its sea laid over the sunken sand in front of the swimmers and
///   the pool under it left its surface only; the hill's tiers, each another stretch of the strip, a foot strip on
///   every seam and an end piece at every open end, behind the fighters.
///
/// `-- --plans` prints what each map's ground shows instead (a look for whoever changes a map or the rule).
/// </summary>
public partial class ForegroundCheck : Node2D
{
    private const float ViewWidthM = 36f;       // one screen (Units: 1152 design px at 32 px per metre)
    private const float FigureClearM = 0.25f;   // a figure's paint stays this far under the walking line

    /// <summary>The Vanilla Kingdom's maps and how far their walking line stands over their bottom edge, metres
    /// (0: the map's ground stands on arches — its front is its own arcade, not a face).</summary>
    private static readonly (string Id, int Drop)[] Maps =
    {
        ("vk_sunset_beach", 6), ("vk_fishermens_row", 6), ("vk_harbour_quay", 7), ("vk_market_day", 6),
        ("vk_arcade_canal", 7), ("vk_bell_terraces", 6), ("vk_windmill_hill", 6), ("vk_pomegranate_orchard", 6),
        ("vk_royal_garden", 6), ("vk_castle_sea_wall", 0),
    };

    private readonly List<string> _problems = new();
    private int _checks;
    private readonly Dictionary<string, Rect2> _paint = new();

    public override void _Ready()
    {
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--plans") >= 0)
        {
            // what each map's ground shows, as the plan reads it (a look for whoever changes a map or the rule)
            foreach (var (id, _) in Maps) PrintPlan(id);
            GetTree().Quit(0);
            return;
        }
        try
        {
            ProbeFaces();
            ProbeRule();
            foreach (var (id, drop) in Maps) ProbeMap(id, drop);
            ProbeBuilt();
        }
        catch (Exception e) { _problems.Add("the check threw: " + e); }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"ForegroundCheck: OK ({_checks} checks)" : $"ForegroundCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private static void PrintPlan(string id)
    {
        MapDocument doc = LoadMap(id);
        MapLayerData field = doc?.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        if (field == null) { GD.Print(id + ": no battlefield"); return; }
        float cell = MapGrid.PixelsPerCell;
        GroundFacePlan plan = GroundFace.Plan(doc, field);
        GD.Print($"{id}: {field.GridW} x {field.GridH}, line {plan.Line}, shift {plan.Shift}, front {System.Text.Json.JsonSerializer.Serialize(doc.Front)}");
        foreach (FaceRun run in plan.Runs)
        {
            string more = run.Apron ? $" strip row {run.StripRow}" : $" ends w{run.EndWest} e{run.EndEast}";
            if (run.Liquid != null) more += $" {run.Liquid} at {run.LiquidTopPx / cell - plan.Line:0.00} m";
            if (run.TopPx != null)
            {
                more += " top";
                for (int i = 0; i < run.TopPx.Length; i++)
                    if (i == 0 || i + 1 == run.TopPx.Length || !Mathf.IsEqualApprox(run.TopPx[i] - run.TopPx[i - 1], run.TopPx[i + 1] - run.TopPx[i]))
                        more += $" {run.X0 + i}:{run.TopPx[i] / cell - plan.Line:0.00}";
            }
            if (GroundFace.SeaOf(plan, run) is { } sea)
                more += $" sea {sea.X0 / cell:0.0}..{sea.X1 / cell:0.0} at {sea.Top / cell - plan.Line:0.00} m, shore {sea.Shore / cell:0.00}";
            GD.Print($"   {(run.Apron ? "under" : "over ")} {run.Face.Id,-14} x {run.X0,3}..{run.X1,-3} row {run.Row0,2} +{run.Rows}{more}");
        }
        foreach (LiquidSheet sheet in plan.Sheets)
            GD.Print($"   sheet {sheet.Liquid} x {sheet.X0 / cell:0.0}..{sheet.X1 / cell:0.0} at {sheet.Top / cell - plan.Line:0.00} m{(sheet.Joined ? $", joined to the pool {sheet.PoolX0 / cell:0.0}..{sheet.PoolX1 / cell:0.0}" : "")}");
        foreach (var pool in plan.PoolBoxes)
            GD.Print($"   pool {pool.Liquid} x {pool.X0 / cell:0.0}..{pool.X1 / cell:0.0}, {pool.Top / cell - plan.Line:0.00}..{pool.Bottom / cell - plan.Line:0.00} m under the line");
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private static TileDef Lookup(string id) => TileRegistry.TryGet(id, out TileDef def) ? def : null;

    // ------------------------------------------------------------------ the faces

    private void ProbeFaces()
    {
        List<string> shaders = WaterFx.SelfTest();
        Expect(shaders.Count == 0, "the water effects' self-test: " + string.Join("; ", shaders));

        int grounds = 0;
        foreach (var (ground, faces) in GroundFaces.Grounds)
        {
            grounds++;
            TileDef def = Lookup(ground);
            Expect(def != null && def.Category == TileCategory.Ground && def.FootprintW == 1 && def.FootprintH == 1,
                $"{ground} has faces but is not a 1 x 1 ground kind");
            Expect(GroundFaces.TryGet(faces.Apron, out GroundFaceDef apron) && !apron.Tier, $"{ground}: its apron '{faces.Apron}' is not a face under a walking line");
            Expect(faces.Riser == null || (GroundFaces.TryGet(faces.Riser, out GroundFaceDef riser) && riser.Tier), $"{ground}: its riser '{faces.Riser}' is not a tier");
            Expect(faces.Bed == null || (GroundFaces.TryGet(faces.Bed, out GroundFaceDef bed) && !bed.Tier && !bed.Open && bed.Liquid == null && bed.Fx == null),
                $"{ground}: its bed '{faces.Bed}' is not a still, solid face");
        }
        Expect(grounds >= 5, $"only {grounds} ground kinds have faces (the Vanilla Kingdom has five)");

        foreach (GroundFaceDef face in GroundFaces.All)
        {
            Expect(face.Rows == (face.Tier ? GroundFaces.TierRows : GroundFaces.ApronRows), $"face {face.Id}: {face.Rows} rows");
            Image image = SourceImage(face.Texture);
            Expect(image != null, $"face {face.Id}: no picture at {face.Texture}");
            if (image == null) continue;
            float cell = MapGrid.PixelsPerCell;
            Expect(image.GetHeight() == face.Rows * (int)cell && image.GetWidth() % (int)cell == 0 && image.GetWidth() >= 4 * (int)cell,
                $"face {face.Id}: its strip is {image.GetWidth()} x {image.GetHeight()} px (whole metres wide, {face.Rows} m tall at 64 px per metre)");
            if (!face.Open) Expect(Clear(image) == 0, $"face {face.Id} is not open but {Clear(image)} of its pixels are clear: what lies behind the map would show");
            else
            {
                Expect(Clear(image) > 0, $"face {face.Id} is open but has no hole");
                Expect(GroundFaces.TryGet(face.Steps, out GroundFaceDef steps) && !steps.Open && !steps.Tier, $"open face {face.Id}: its steps '{face.Steps}' are not a solid face (a step is not a hole)");
                // an open face's top is the walking line: its first row is paint from edge to edge
                Expect(ClearInRow(image, 1) == 0, $"open face {face.Id}: its top row has clear pixels (the fighters would stand on what lies behind the map)");
            }
            Expect(face.Ends == null || (face.Tier && face.Ends.Length > 0), $"face {face.Id}: only a tier ends in pieces");
            foreach (string path in face.Ends ?? Array.Empty<string>())
            {
                Image end = SourceImage(path);
                Expect(end != null, $"face {face.Id}: no end piece at {path}");
                if (end == null) continue;
                int lap = Mathf.RoundToInt(face.EndLapM * cell);
                // a tier tall; wider than what of it lies inside the face; paint where it meets the face (its right
                // side), and nothing at its far top: it leans out, a heap and not a block
                Expect(end.GetHeight() == face.Rows * (int)cell && end.GetWidth() >= 2 * lap + (int)cell,
                    $"end piece {path}: {end.GetWidth()} x {end.GetHeight()} px (a tier tall, wider than twice its {face.EndLapM} m lap and a metre)");
                Expect(Painted(end, end.GetWidth() - lap, 0, lap, end.GetHeight()) >= 0.6f,
                    $"end piece {path}: only {Painted(end, end.GetWidth() - lap, 0, lap, end.GetHeight()):0.00} of its right side is paint, where it lies over the face");
                Expect(Painted(end, 0, 0, (int)cell, (int)cell) <= 0.1f,
                    $"end piece {path}: its far top is paint ({Painted(end, 0, 0, (int)cell, (int)cell):0.00}): it must lean out over the lower ground, not stand as a block");
            }
            if (face.Foot != null)
            {
                Image foot = SourceImage(face.Foot);
                Expect(face.Tier && foot != null, $"face {face.Id}: no foot strip at {face.Foot} (or the face is no tier)");
                if (foot != null)
                {
                    Expect(foot.GetHeight() <= (int)cell && foot.GetWidth() % (int)cell == 0 && foot.GetWidth() >= 4 * (int)cell,
                        $"foot strip {face.Foot}: {foot.GetWidth()} x {foot.GetHeight()} px (whole metres wide, a metre tall at most)");
                    float top = Painted(foot, 0, 0, foot.GetWidth(), 4), all = Painted(foot, 0, 0, foot.GetWidth(), foot.GetHeight());
                    Expect(top <= 0.15f && all is >= 0.2f and <= 0.8f, $"foot strip {face.Foot}: {top:0.00} of its top and {all:0.00} of it are paint (plants over a seam: broken along the top, neither a band nor a few specks)");
                }
            }
            Expect(!face.Tier || face.TierStep > 0, $"tier {face.Id}: each band shows the same stretch of its strip (TierStep {face.TierStep})");
            if (face.Liquid != null)
            {
                bool known = true;
                try { Balance.Load<LiquidNumbers>(LiquidNumbers.PathOf(face.Liquid)); }
                catch (Exception) { known = false; }
                Expect(known, $"face {face.Id}: no liquid '{face.Liquid}'");
                Expect(face.LiquidDepthM > 0f && face.LiquidDepthM < face.Rows, $"face {face.Id}: its liquid's depth {face.LiquidDepthM} m");
            }
        }
    }

    private static int Clear(Image image)
    {
        int clear = 0;
        for (int y = 0; y < image.GetHeight(); y++) clear += ClearInRow(image, y);
        return clear;
    }

    /// <summary>The share of a box of a picture that is paint.</summary>
    private static float Painted(Image image, int x0, int y0, int w, int h)
    {
        int paint = 0, all = 0;
        for (int y = Math.Max(0, y0); y < Math.Min(image.GetHeight(), y0 + h); y++)
        for (int x = Math.Max(0, x0); x < Math.Min(image.GetWidth(), x0 + w); x++)
        {
            all++;
            if (image.GetPixel(x, y).A >= 0.98f) paint++;
        }
        return all == 0 ? 0f : paint / (float)all;
    }

    private static int ClearInRow(Image image, int y)
    {
        int clear = 0;
        for (int x = 0; x < image.GetWidth(); x++)
            if (image.GetPixel(x, y).A < 0.98f) clear++;
        return clear;
    }

    /// <summary>A picture as its source file (a headless run has no texture data).</summary>
    private static Image SourceImage(string resPath)
    {
        string path = ProjectSettings.GlobalizePath(resPath);
        return File.Exists(path) ? Image.LoadFromFile(path) : null;
    }

    // ------------------------------------------------------------------ the rule, on made-up ground

    private static MapDocument Ground(int w, int h, string kind, Func<int, int> surfaceOf)
    {
        MapDocument doc = MapDocument.CreateNew("probe");
        MapLayerData layer = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        layer.GridW = w;
        layer.GridH = h;
        layer.Tiles.Clear();
        layer.Objects ??= new List<PlacedObject>();
        for (int x = 0; x < w; x++)
        for (int y = surfaceOf(x); y < h; y++)
            layer.Tiles.Add(new PlacedTile { DefId = kind, X = x, Y = y });
        return doc;
    }

    private static GroundFacePlan PlanOf(MapDocument doc) =>
        GroundFace.Plan(doc, doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield));

    private void ProbeRule()
    {
        // flat ground, six rows deep: the line is its surface, one apron, the ground's own art hidden under it
        GroundFacePlan flat = PlanOf(Ground(24, 16, "ground.vk_grass", _ => 10));
        Expect(flat.Line == 10, $"flat ground: the walking line is row {flat.Line}, not 10");
        Expect(flat.Runs.Count == 1 && flat.Runs[0] is { Apron: true, X0: 0, X1: 24, Row0: 10, Rows: 6, StripRow: 0 } && flat.Runs[0].Face.Id == "vk.meadow",
            "flat grass: one meadow apron across the map, six rows from the line");
        Expect(flat.Hides(3, 10) && flat.Hides(23, 15) && !flat.Hides(3, 9) && flat.Covers(0, 15) && !flat.Covers(0, 9), "flat ground: the apron hides and covers the ground under the line, nothing over it");
        Expect(flat.Sheets.Count == 0, "a meadow has no liquid before it");

        // two terraces on it: tiers from each terrace's surface down to the line, the apron unbroken under them
        GroundFacePlan zig = PlanOf(Ground(24, 16, "ground.vk_grass", x => x is >= 10 and < 14 ? 4 : x is >= 8 and < 16 ? 7 : 10));
        Expect(zig.Line == 10, $"terraces: the walking line is row {zig.Line}, not 10 (the lowest level)");
        List<FaceRun> risers = zig.Runs.FindAll(r => !r.Apron);
        Expect(risers.Count == 3 && risers.TrueForAll(r => r.Face.Id == "vk.rocks_tier" && r.Face.Tier), "terraces: three stretches of the hill's boulder tiers");
        Expect(risers.Exists(r => r is { X0: 8, X1: 10, Row0: 7, Rows: 3 }) && risers.Exists(r => r is { X0: 10, X1: 14, Row0: 4, Rows: 6 })
               && risers.Exists(r => r is { X0: 14, X1: 16, Row0: 7, Rows: 3 }), "terraces: each tier runs from its terrace's surface down to the line");
        Expect(zig.Runs.Exists(r => r is { Apron: true, X0: 0, X1: 24, Row0: 10 }), "terraces: the apron runs unbroken under them");
        // an end stands open where the ground beside it is lower: as far down as that ground, or the line
        Expect(risers.Exists(r => r is { X0: 8, EndWest: 3, EndEast: 0 }) && risers.Exists(r => r is { X0: 10, EndWest: 3, EndEast: 3 })
               && risers.Exists(r => r is { X0: 14, EndWest: 0, EndEast: 3 }),
            "terraces: a low terrace's outer end stands 3 rows open and its inner end none (a higher terrace stands there); the high terrace's ends stand 3 rows over the low ones");
        GroundFacePlan edge = PlanOf(Ground(24, 16, "ground.vk_grass", x => x < 4 ? 7 : 10));
        Expect(edge.Runs.Exists(r => r is { Apron: false, X0: 0, X1: 4, EndWest: 0, EndEast: 3 }), "a terrace against the map's edge has no end there");

        // the line is the LOWEST level that four columns share
        Expect(PlanOf(Ground(24, 16, "ground.vk_grass", x => x < 4 ? 12 : 10)).Line == 12, "four columns two rows lower are the walking line");
        Expect(PlanOf(Ground(24, 16, "ground.vk_grass", x => x < 3 ? 12 : 10)).Line == 10, "three columns two rows lower are a step, not the walking line");

        // a dry step lower than the line shows the face from as far down as it starts (a solid face), or its steps
        GroundFacePlan step = PlanOf(Ground(24, 16, "ground.vk_grass", x => x == 23 ? 12 : 10));
        Expect(step.Runs.Exists(r => r is { Apron: true, X0: 23, X1: 24, Row0: 12, Rows: 4, StripRow: 2 }), "a grass step two rows lower shows the meadow from two rows down");
        GroundFacePlan quay = PlanOf(Ground(24, 16, "ground.vkt_quay", x => x == 23 ? 11 : 10));
        Expect(quay.Runs.Exists(r => r is { X0: 23, Row0: 11, StripRow: 0 } && r.Face.Id == "vk.quay_stone"), "a quay's step shows the quay's solid stone from its own surface");
        Expect(quay.Hides(0, 15) && quay.Runs.Exists(r => r.Face.Id == "vk.quay" && r.Rows == 6), "an open face hides the ground to the map's bottom");
        Expect(quay.Sheets.Count == 1 && quay.Sheets[0] is { Joined: false } && Mathf.IsEqualApprox(quay.Sheets[0].X0, 0f)
               && Mathf.IsEqualApprox(quay.Sheets[0].X1, 24f * MapGrid.PixelsPerCell)
               && Mathf.IsEqualApprox(quay.Sheets[0].Top, (10f + 2.6f) * MapGrid.PixelsPerCell),
            "a quay with no pool: one sheet of water across quay and step, at the face's own depth");

        // ground that stands on nothing (a walk on arches) has no face; nor has a ground kind without one
        GroundFacePlan bridge = PlanOf(GroundBand(24, 16, "ground.vkc_walk", 8, 10));
        Expect(bridge.Line == -1 && bridge.IsEmpty, "ground that does not stand on the map's bottom row has no face");
        Expect(PlanOf(Ground(24, 16, "ground.stone", _ => 10)).IsEmpty, "a ground kind with no face shows none");

        // a map's own say
        MapDocument own = Ground(24, 16, "ground.vk_grass", x => x is >= 8 and < 16 ? 7 : 10);
        own.Front = new MapFrontData { Apron = GroundFaces.None, Riser = "vk.wall_tier" };
        GroundFacePlan said = PlanOf(own);
        Expect(said.Runs.Count == 1 && said.Runs[0].Face.Id == "vk.wall_tier" && !said.Hides(0, 12), "a map may refuse the apron and name its riser");
        own.Front = new MapFrontData { Line = 12 };
        Expect(PlanOf(own).Line == 12, "a map may name its walking line");
        own.Front = new MapFrontData { Apron = GroundFaces.None, Riser = GroundFaces.None };
        Expect(PlanOf(own).IsEmpty, "a map may refuse every face");
        own.Front = new MapFrontData { Shift = 9 };
        Expect(PlanOf(own).Shift == 9 && PlanOf(own).Runs.Count == 2, "a map may start further along its strips");
        own.Front = new MapFrontData { Bare = new List<int> { 8 } };
        Expect(PlanOf(own).Runs.Exists(r => r is { Apron: false, X0: 8, X1: 16, EndWest: 0, EndEast: 3 }), "a map may keep an end bare (its column): the other end keeps its piece");
        own.Front = new MapFrontData { Bare = new List<int> { 16 } };
        Expect(PlanOf(own).Runs.Exists(r => r is { Apron: false, X0: 8, X1: 16, EndWest: 3, EndEast: 0 }), "a map may keep an east end bare (the column past it)");

        // ground that SLOPES away under the line (its exact line is a hidden solid tagged `ground` over the cells
        // that fit under it): the apron follows it, cut along it, wet or dry — and stops at a wall
        float cell = MapGrid.PixelsPerCell;
        MapDocument shore = Ground(24, 16, "ground.vk_sand", x => x < 12 ? 10 : x < 16 ? 11 : x < 18 ? 12 : 13);
        MapLayerData shoreField = shore.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        Slope(shoreField, (12, 10f), (16, 11f), (20, 13f), (12, 13f));
        Pool(shoreField, 13f, 24f, 11f, 13f, "Water");
        GroundFacePlan dip = PlanOf(shore);
        FaceRun strand = dip.Runs.Find(r => r.Apron);
        Expect(dip.Line == 10 && dip.Runs.Count == 1 && strand is { X0: 0, X1: 24, Row0: 10, Rows: 6 } && strand.Face.Id == "vk.strand" && strand.TopPx is { Length: 25 },
            $"a beach that slopes into its sea: one strand across the map, down the slope and under the sea ({dip.Runs.Count} stretches)");
        if (strand.TopPx is { Length: 25 })
        {
            bool on(int column, float row) => Mathf.Abs(strand.TopPx[column] - row * cell) < 0.05f;
            Expect(on(0, 10f) && on(12, 10f) && on(14, 10.5f) && on(16, 11f) && on(18, 12f) && on(20, 13f) && on(24, 13f),
                $"the strand's top is the slope's own line, column boundary by boundary, and the sea bed past it ({strand.TopPx[12] / cell:0.000} {strand.TopPx[14] / cell:0.000} {strand.TopPx[16] / cell:0.000} {strand.TopPx[18] / cell:0.000} {strand.TopPx[20] / cell:0.000})");
            Expect(Mathf.Abs(dip.GroundAt(15f * cell) - 10.75f * cell) < 0.01f && float.IsPositiveInfinity(dip.GroundAt(-5f)), "the ground's height is read off the slope's line between the columns");
            // a cell the slope's line passes over is not faced from the line: bodies walk there
            Expect(!dip.Covers(13, 10) && dip.Covers(13, 11) && dip.Covers(11, 10) && !dip.Covers(19, 12) && dip.Covers(19, 13) && dip.Hides(19, 13),
                "under a slope each column is faced from its own first whole cell of ground: the air over the slope is nobody's face");
            var sea = GroundFace.SeaOf(dip, strand);
            Expect(sea is { } found && Mathf.IsEqualApprox(found.Top, 11f * cell) && Mathf.Abs(found.Shore - 16f * cell) < 0.01f
                   && Mathf.IsEqualApprox(found.X0, 13f * cell) && Mathf.IsEqualApprox(found.X1, 24f * cell),
                "the strand's sea: the pool on its slope, and the shore where the sand goes under its level (x 16)");
        }
        // the same ground with a WALL in it (no slope's line): the apron stops, and the sea's bed is a still cut
        MapDocument tank = Ground(24, 16, "ground.vk_sand", x => x < 12 ? 10 : 13);
        Pool(tank.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield), 12f, 24f, 11f, 13f, "Water");
        GroundFacePlan cut = PlanOf(tank);
        Expect(cut.Runs.Count == 2 && cut.Runs.Exists(r => r is { X0: 0, X1: 12, Row0: 10, TopPx: null } && r.Face.Id == "vk.strand")
               && cut.Runs.Exists(r => r is { X0: 12, X1: 24, Row0: 13 } && r.Face.Id == "vk.sand")
               && GroundFace.SeaOf(cut, cut.Runs.Find(r => r.Face.Id == "vk.strand")) == null,
            "a beach that ends in a wall: the strand stops at it, the sea's bed is the still sand, and no open sea is laid");
        // the cells under a slope are steps nobody sees: four of them, dry, are not the walking line (the shore above
        // has four at row 11 with the sea's level on them); nor is a slope with no sea on it left out — a dry hollow
        // is followed down and up again, and a meadow has no sea
        MapDocument hollow = Ground(24, 16, "ground.vk_grass", x => x is >= 8 and < 16 ? 11 : 10);
        Slope(hollow.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield), (8, 10f), (11, 11f), (13, 11f), (16, 10f), (16, 11.5f), (8, 11.5f));
        GroundFacePlan down = PlanOf(hollow);
        Expect(down.Line == 10, $"a hollow six columns wide under its slopes is not the walking line (row {down.Line})");
        Expect(down.Runs.Count == 1 && down.Runs[0] is { X0: 0, X1: 24, Row0: 10 } && down.Runs[0].TopPx is { Length: 25 } tops
               && Mathf.Abs(tops[8] - 10f * cell) < 0.05f && Mathf.Abs(tops[11] - 11f * cell) < 0.05f && Mathf.Abs(tops[13] - 11f * cell) < 0.05f
               && Mathf.Abs(tops[16] - 10f * cell) < 0.05f && GroundFace.SeaOf(down, down.Runs[0]) == null,
            "a meadow follows a dry hollow down and up again, and has no sea");
    }

    /// <summary>A hidden solid tagged `ground` on the layer: a slope's exact line (points in cells: column, row).</summary>
    private static void Slope(MapLayerData layer, params (float X, float Y)[] points) =>
        layer.Objects.Add(Grey(layer, ColliderRoles.Solid, points, "ground"));

    /// <summary>A body of a liquid on the layer: a soft volume from x0 to x1, from its level down to its floor (cells).</summary>
    private static void Pool(MapLayerData layer, float x0, float x1, float level, float floor, string liquid)
    {
        PlacedObject pool = Grey(layer, ColliderRoles.Soft, new[] { (x0, level), (x1, level), (x1, floor), (x0, floor) }, "water");
        pool.Props ??= new Dictionary<string, string>();
        pool.Props[ObjectMarkers.PropLiquid] = liquid;
        layer.Objects.Add(pool);
    }

    /// <summary>A greybox shape as a map builder writes one: a polygon about its first point.</summary>
    private static PlacedObject Grey(MapLayerData layer, string role, (float X, float Y)[] points, string tag)
    {
        float cell = MapGrid.PixelsPerCell;
        var outline = new float[points.Length][];
        for (int i = 0; i < points.Length; i++)
            outline[i] = new[] { (points[i].X - points[0].X) * cell, (points[i].Y - points[0].Y) * cell };
        return new PlacedObject
        {
            Id = "probe" + layer.Objects.Count,
            Kind = role == ColliderRoles.Soft ? "core.grey_water" : "core.grey_solid",
            X = points[0].X * cell,
            Y = points[0].Y * cell,
            Geometry = new ColliderDef { Shape = "polygon", Points = outline, Tags = new List<string> { tag } },
        };
    }

    private static MapDocument GroundBand(int w, int h, string kind, int top, int bottom)
    {
        MapDocument doc = Ground(w, h, kind, _ => h);
        MapLayerData layer = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        for (int x = 0; x < w; x++)
        for (int y = top; y < bottom; y++)
            layer.Tiles.Add(new PlacedTile { DefId = kind, X = x, Y = y });
        return doc;
    }

    // ------------------------------------------------------------------ the shipped maps

    private static MapDocument LoadMap(string id) =>
        MapJson.Load(ProjectSettings.GlobalizePath("res://Maps/" + id + ".json"), out _);

    private void ProbeMap(string id, int drop)
    {
        MapDocument doc = LoadMap(id);
        Expect(doc != null, $"{id}: the map does not load");
        MapLayerData field = doc?.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        if (field == null) return;
        float cell = MapGrid.PixelsPerCell;
        int w = field.GridW, h = field.GridH;
        GroundFacePlan plan = GroundFace.Plan(doc, field);

        // the ground, and what a body can reach from the spawn
        var solid = new bool[w * h];
        foreach (PlacedTile tile in field.Tiles)
        {
            TileDef def = Lookup(tile.DefId);
            if (def == null || def.Category != TileCategory.Ground) continue;
            for (int dy = 0; dy < def.FootprintH; dy++)
            for (int dx = 0; dx < def.FootprintW; dx++)
                if (tile.X + dx < w && tile.Y + dy < h) solid[(tile.Y + dy) * w + tile.X + dx] = true;
        }
        PlacedObject spawn = field.Objects?.Find(o => o.Kind == "core.spawn");
        Expect(spawn != null, $"{id}: no spawn");
        if (spawn == null) return;
        bool[] reach = Reach(solid, w, h, Mathf.Clamp((int)(spawn.X / cell), 0, w - 1), Mathf.Clamp((int)(spawn.Y / cell) - 1, 0, h - 1));

        // the walking line
        int line;
        if (drop > 0)
        {
            Expect(plan.Line == h - drop, $"{id}: the walking line is {h - plan.Line} m over the bottom edge, not {drop}");
            Expect(!plan.IsEmpty && plan.Runs.Exists(r => r.Apron), $"{id}: no face under its walking line");
            line = plan.Line;
        }
        else
        {
            Expect(plan.IsEmpty, $"{id}: its ground stands on arches and should have no face");
            Expect(doc.Layers.Exists(l => l.Role == MapLayerData.RoleCloseview && l.Name == "Arcade"), $"{id}: its arcade is gone");
            line = 0;
            for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                if (solid[y * w + x]) { line = Math.Max(line, y); break; }
        }
        if (line <= 0) return;

        // a face covers ground only: nothing a body can reach is behind one
        int faced = 0, wrong = 0, behind = 0;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (!plan.Covers(x, y)) continue;
            faced++;
            if (!solid[y * w + x]) wrong++;
            if (reach[y * w + x]) behind++;
        }
        Expect(wrong == 0 && behind == 0, $"{id}: {wrong} faced cells are not ground, {behind} can be reached by a body");
        if (drop > 0) Expect(faced >= w * 2, $"{id}: only {faced} cells of ground show a face");

        // the waters a body can go into under the line: columns with a reachable cell under it
        var open = new bool[w];
        for (int x = 0; x < w; x++)
        for (int y = line; y < h; y++)
            if (reach[y * w + x]) { open[x] = true; break; }

        // every piece of paint on a front layer: under the walking line, and never over such a column — wherever
        // the camera carries its layer. The near water's mirror is exempt: it shows what is above it and paints nothing.
        float anchor = spawn.X;
        float camLo = ViewWidthM * 0.5f * cell, camHi = Mathf.Max(camLo, w * cell - ViewWidthM * 0.5f * cell);
        int pieces = 0, mirrors = 0;
        foreach (MapLayerData layer in doc.Layers)
        {
            if (layer.Role != MapLayerData.RoleCloseview || layer.Objects == null) continue;
            Expect(Mathf.IsEqualApprox(layer.ParallaxY, 1f), $"{id}: front layer '{layer.Name}' slides up and down against the fight (parallax Y {layer.ParallaxY}): its paint could cross the walking line");
            foreach (PlacedObject o in layer.Objects)
            {
                if (!ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || !kind.IsAdapter) continue;
                TileDef def = kind.AdapterTile;
                Rect2 paint = PaintOf(def, o);
                string fx = def.Props != null && def.Props.TryGetValue(TileProps.WaterFx, out string spec) ? WaterFx.Parse(spec, out _) : null;
                if (fx == WaterFx.Mirror)
                {
                    mirrors++;
                    float waterline = o.Y - def.FootprintH * cell + MirrorTop(def) * def.FootprintH * cell;
                    bool onWater = false;
                    foreach (LiquidSheet sheet in plan.Sheets) onWater |= Mathf.Abs(sheet.Top - waterline) <= 2f;
                    foreach (var pool in GroundFacePlan.Pools(field)) onWater |= Mathf.Abs(pool.Top - waterline) <= 2f;
                    Expect(onWater, $"{id}: a mirror at x {o.X / cell:0.0} m has its line at {waterline / cell:0.00} m from the top, where no water's surface is");
                    continue;
                }
                pieces++;
                Expect(paint.Position.Y >= line * cell - 0.5f, $"{id}: '{o.Kind}' on '{layer.Name}' paints {(line * cell - paint.Position.Y) / cell:0.00} m over the walking line");
                if (o.Kind.StartsWith("deco.vkf_") || o.Kind.Contains("leaves"))
                    Expect(paint.Position.Y >= (line + FigureClearM) * cell - 0.5f, $"{id}: figure '{o.Kind}' reaches within {FigureClearM} m of the walking line");
                // where the camera's travel carries it, in the battlefield's space
                float shiftLo = (camLo - anchor) * (1f - layer.ParallaxX), shiftHi = (camHi - anchor) * (1f - layer.ParallaxX);
                float x0 = paint.Position.X + Mathf.Min(shiftLo, shiftHi), x1 = paint.End.X + Mathf.Max(shiftLo, shiftHi);
                int over = 0;
                for (int x = Math.Max(0, Mathf.FloorToInt(x0 / cell)); x < w && x * cell < x1; x++)
                    if (open[x] && paint.End.Y > line * cell) over++;
                Expect(over == 0, $"{id}: '{o.Kind}' on '{layer.Name}' can stand before water a body can go into ({over} columns between {x0 / cell:0.0} and {x1 / cell:0.0} m)");
            }
        }
        if (drop > 0) Expect(pieces >= 2, $"{id}: only {pieces} foreground figures");

        // the water before a face is one sheet with the pool beside it
        var pools = GroundFacePlan.Pools(field);
        foreach (LiquidSheet sheet in plan.Sheets)
        {
            bool beside = pools.Exists(p => p.Liquid == sheet.Liquid && Mathf.Abs(p.Top - sheet.Top) <= 1f
                                            && p.X0 - sheet.X1 <= 1.5f * cell && sheet.X0 - p.X1 <= 1.5f * cell);
            Expect(sheet.Joined == beside, $"{id}: the water before the face at {sheet.X0 / cell:0}..{sheet.X1 / cell:0} m is {(sheet.Joined ? "" : "not ")}joined to a pool, and {(beside ? "one" : "none")} lies beside it");
            Expect(mirrors > 0, $"{id}: water stands before its face but nothing mirrors the shore on it");
        }

        // ground that slopes away under the line: its face never stands over the line, and covers only cells that
        // lie wholly under the slope — the air over a slope is where bodies walk
        foreach (FaceRun run in plan.Runs)
        {
            if (run.TopPx == null) continue;
            int high = 0, early = 0;
            for (int i = 0; i + 1 < run.TopPx.Length; i++)
            {
                if (run.TopPx[i] < line * cell - 0.5f || run.TopPx[i + 1] < line * cell - 0.5f) high++;
                float lower = Mathf.Max(run.TopPx[i], run.TopPx[i + 1]);       // the lower of the column's two sides
                for (int y = line; y < h && y * cell < lower - 0.5f; y++)
                    if (plan.Covers(run.X0 + i, y)) early++;
            }
            Expect(high == 0 && early == 0, $"{id}: the face at {run.X0}..{run.X1} m follows a slope: {high} columns of its top stand over the walking line, {early} cells the slope's line passes over are faced (bodies walk there)");
        }
        if (id == "vk_sunset_beach")
        {
            FaceRun strand = plan.Runs.Find(r => r.Face?.Id == "vk.strand");
            Expect(plan.Runs.Count == 1 && strand.Face != null && strand.X0 == 0 && strand.X1 == w && strand.Row0 == line && strand.TopPx != null,
                "Sunset Beach: one strand from the west edge to the east, down the slope and under the sea (no wall, no tank)");
            Expect(strand.Face != null && GroundFace.SeaOf(plan, strand) is { } sea && Mathf.Abs(sea.Shore - 65f * cell) < 0.5f
                   && Mathf.Abs(sea.Top - (line + 0.8f) * cell) < 0.5f && Mathf.Abs(sea.X1 - w * cell) < 0.5f,
                "Sunset Beach: its sea lies on the strand's slope, 0.8 m under the walking line, the shore at x 65, out to the east edge");
        }
        if (id == "vk_windmill_hill") Expect(doc.Front?.Apron == "vk.rocks", "Windmill Hill stands on the concept's pile of boulders (the map's own apron)");

        // the map's own say reads back
        if (id == "vk_royal_garden") Expect(doc.Front?.Riser == "vk.wall_tier", "the Royal Garden's terraces are dressed stone (the map's own riser)");
        if (id == "vk_bell_terraces") Expect(doc.Front?.Apron == "vk.meadow", "the Bell Terraces rise from the meadow (the map's own apron)");
    }

    /// <summary>The cells a body can reach from a cell: every cell that is not ground, joined to it. The map's west
    /// and east edges are walls (a sealed map); its top is open.</summary>
    private static bool[] Reach(bool[] solid, int w, int h, int sx, int sy)
    {
        var reach = new bool[w * h];
        var stack = new Stack<(int, int)>();
        while (sy > 0 && solid[sy * w + sx]) sy--;
        stack.Push((sx, sy));
        while (stack.Count > 0)
        {
            var (x, y) = stack.Pop();
            if (x < 0 || y < 0 || x >= w || y >= h || solid[y * w + x] || reach[y * w + x]) continue;
            reach[y * w + x] = true;
            stack.Push((x + 1, y)); stack.Push((x - 1, y)); stack.Push((x, y + 1)); stack.Push((x, y - 1));
        }
        return reach;
    }

    /// <summary>The paint of a tile placed as an object, layer px: its picture's painted box inside its footprint (a
    /// fill picture is stretched to the footprint), mirrored with the copy; its pivot is the footprint's base middle.</summary>
    private Rect2 PaintOf(TileDef def, PlacedObject o)
    {
        float cell = MapGrid.PixelsPerCell;
        var size = new Vector2(def.FootprintW, def.FootprintH) * cell;
        if (!_paint.TryGetValue(def.Id, out Rect2 box))
        {
            box = new Rect2(Vector2.Zero, size);
            Image image = SourceImage(def.SpriteSlot);
            if (image != null)
            {
                Rect2I used = image.GetUsedRect();
                var scale = new Vector2(size.X / image.GetWidth(), size.Y / image.GetHeight());
                box = new Rect2(used.Position.X * scale.X, used.Position.Y * scale.Y, used.Size.X * scale.X, used.Size.Y * scale.Y);
            }
            _paint[def.Id] = box;
        }
        float left = o.FlipX ? size.X - box.End.X : box.Position.X;
        return new Rect2(o.X - size.X * 0.5f + left, o.Y - size.Y + box.Position.Y, box.Size.X, box.Size.Y);
    }

    private static float MirrorTop(TileDef def)
    {
        WaterFx.Parse(def.Props[TileProps.WaterFx], out Dictionary<string, string> args);
        return args.TryGetValue("top", out string top) ? float.Parse(top, System.Globalization.CultureInfo.InvariantCulture) : 0f;
    }

    // ------------------------------------------------------------------ built for real

    private void ProbeBuilt()
    {
        float cell = MapGrid.PixelsPerCell;

        // the beach: the strand cut along its slope, its wave told of the sea; the sea laid over the sunken sand in
        // front of the swimmers; the pool under it left its surface only; the ground's own art gone from under it
        (Node2D beach, GroundFacePlan beachPlan, MapLayerData beachField) = Build("vk_sunset_beach");
        float beachLine = beachPlan.Line * cell, beachWide = beachField.GridW * cell;
        List<Node2D> faces = Faces(beach);
        Expect(faces.Count == beachPlan.Runs.Count && faces.Count == 1, $"the beach draws {faces.Count} stretches of face for {beachPlan.Runs.Count} planned (one strand)");
        Node2D strand = faces.Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.strand");
        var cut = strand?.GetNodeOrNull<Polygon2D>("Strip");
        Expect(cut != null && cut.TextureRepeat == CanvasItem.TextureRepeatEnum.Enabled && strand.Position.IsEqualApprox(new Vector2(0f, beachLine)),
            "the strand is one polygon of its strip, hung from the walking line at the map's west edge");
        var wave = cut?.Material as ShaderMaterial;
        if (cut != null)
        {
            Rect2 box = BoundsOf(cut.Polygon);
            int tops = 0, off = 0, moved = 0;
            for (int i = 0; i < cut.Polygon.Length; i++)
            {
                Vector2 p = cut.Polygon[i];
                if (!(cut.UV[i] - p).IsEqualApprox(new Vector2(beachPlan.Shift * cell, 0f))) moved++;
                if (p.Y > 6f * cell - 0.5f) continue;
                tops++;
                if (Mathf.Abs(beachPlan.GroundAt(Mathf.Clamp(p.X, 0.01f, beachWide - 0.01f)) - (p.Y + beachLine)) > 0.6f) off++;
            }
            Expect(box.Position.IsEqualApprox(Vector2.Zero) && box.Size.IsEqualApprox(new Vector2(beachWide, 6f * cell)), $"the strand covers the beach's whole width, 6 m down ({box})");
            Expect(tops >= 4 && off == 0, $"the strand's top edge is the ground's own line: level, down the slope, along the sea bed ({tops} points, {off} off it)");
            Expect(moved == 0, "the strand's strip stays where it is under the cut (each point shows its own place in the picture)");
        }
        Expect(wave != null && wave.Shader.GetShaderUniformList().Count > 0 && ((Vector2)wave.GetShaderParameter(WaterFx.StripSetting)).IsEqualApprox(new Vector2(34f, 6f))
               && wave.GetShaderParameter("foam_tex").As<Texture2D>() != null,
            "the strand carries the shore effect, told its strip's size and its painted foam");
        if (wave != null)
        {
            Vector4 dipX = wave.GetShaderParameter("dip_x").AsVector4(), dipY = wave.GetShaderParameter("dip_y").AsVector4();
            Expect(Mathf.Abs(wave.GetShaderParameter("sea_m").AsSingle() - 0.8f) < 0.01f && Mathf.Abs(wave.GetShaderParameter("shore_x").AsSingle() - 65f) < 0.01f
                   && Mathf.Abs(dipX.X - 62f) < 0.01f && Mathf.Abs(dipX.Y - 65f) < 0.01f && Mathf.Abs(dipX.Z - 69f) < 0.01f
                   && Mathf.Abs(dipY.X) < 0.01f && Mathf.Abs(dipY.Y - 0.8f) < 0.01f && Mathf.Abs(dipY.Z - 3f) < 0.01f
                   && wave.GetShaderParameter("over").AsSingle() == 0f,
                $"the wave is told how the sand goes under: level to x 62, the shore at x 65 (the sea 0.8 m down), the sea bed from x 69 (dip_x {dipX}, dip_y {dipY})");
        }
        List<Node2D> seaNodes = Metas(beach, GroundFace.SeaMeta);
        Node2D seaNode = seaNodes.Count == 1 ? seaNodes[0] : null;
        var sheet = seaNode?.GetNodeOrNull<Polygon2D>("Sheet");
        Expect(sheet != null && seaNode.ZIndex == LiquidView.ZOrder && seaNode.ZIndex > 0,
            $"the strand lays one sheet of its sea over the sunken sand ({seaNodes.Count}), in the liquids' place in the draw order: in front of the fighters");
        if (sheet != null)
        {
            var over = sheet.Material as ShaderMaterial;
            Expect(over != null && wave != null && over != wave && over.Shader == wave.Shader && over.GetShaderParameter("over").AsSingle() == 1f
                   && Mathf.Abs(over.GetShaderParameter("sea_m").AsSingle() - 0.8f) < 0.01f && sheet.Texture == cut?.Texture
                   && sheet.TextureRepeat == CanvasItem.TextureRepeatEnum.Enabled,
                "the sheet is the strand's own effect and strip, told that it lies OVER the sand");
            Rect2 box = BoundsOf(sheet.Polygon);
            box.Position += seaNode.Position;
            int outside = 0, shifted = 0;
            for (int i = 0; i < sheet.Polygon.Length; i++)
            {
                Vector2 p = sheet.Polygon[i] + seaNode.Position;
                if (p.Y < beachLine + 0.8f * cell - 0.5f || p.Y > beachPlan.GroundAt(Mathf.Clamp(p.X, 0.01f, beachWide - 0.01f)) + 0.6f) outside++;
                if (!(sheet.UV[i] - sheet.Polygon[i]).IsEqualApprox(new Vector2(beachPlan.Shift * cell, 0f))) shifted++;
            }
            Expect(Mathf.Abs(box.Position.X - 65f * cell) < 0.5f && Mathf.Abs(box.End.X - beachWide) < 0.5f && Mathf.Abs(box.Position.Y - (beachLine + 0.8f * cell)) < 0.5f
                   && Mathf.Abs(box.End.Y - (beachLine + 3f * cell)) < 0.5f && outside == 0,
                $"the sea's sheet runs from the shore (x 65) to the east edge, from the sea's level down to the sand and nowhere else ({box}, {outside} points outside)");
            Expect(shifted == 0, "the sheet's strokes lie where the strand's do: one sea across the sand's line");
            Expect(sheet.SelfModulate.A == 0f, "the sheet shows nothing of its strip by itself: a whole-map look that swaps its material (the VOID) must not lay sand before the swimmers");
        }
        List<StillLiquid> seas = Stills(beach);
        Expect(seas.Count == 1 && seas[0].IsOpen && seas[0].More.Count == 0 && seas[0].GetNodeOrNull<Area2D>("Watch") != null,
            "the beach's sea is the map's own pool, drawn as an open sea: its surface only, still watching who breaks it");
        Variant veil = seas.Count == 1 && seas[0].GetNodeOrNull<Sprite2D>("Surface")?.Material is ShaderMaterial body ? body.GetShaderParameter("veil") : default;
        Expect(veil.VariantType == Variant.Type.Float && veil.AsSingle() == 0f, "the open sea's own pass is told to leave its body out (the strand draws the sea)");
        if (seas.Count == 1)
        {
            var parts = seas[0].Parts;
            Vector2 at = ((Node2D)seas[0].GetParent()).Position;
            float deepest = float.NegativeInfinity;
            if (parts != null)
                foreach (var part in parts) deepest = Mathf.Max(deepest, Mathf.Max(part.BedWest, part.BedEast));
            Expect(parts is { Count: > 0 } && Mathf.Abs(parts[0].X0 + at.X - 65f * cell) < 1f && Mathf.Abs(parts[0].BedWest + at.Y - (beachLine + 0.8f * cell)) < 1f
                   && Mathf.Abs(parts[parts.Count - 1].X1 + at.X - beachWide) < 1f && Mathf.Abs(deepest + at.Y - (beachLine + 3f * cell)) < 1f,
                "the pool's surface is shaped to its bed: it starts at the shore with no depth and ends over the sea bed, 3 m down");
        }
        Expect(GroundArtUnder(beach, beachPlan) == 0, $"{GroundArtUnder(beach, beachPlan)} pieces of the beach's own ground art are still drawn under its faces");
        beach.QueueFree();

        // the harbour: the quay's water and the harbour's are one body
        (Node2D harbour, GroundFacePlan harbourPlan, _) = Build("vk_harbour_quay");
        List<StillLiquid> waters = Stills(harbour);
        Expect(harbourPlan.Sheets.Count == 1 && harbourPlan.Sheets[0].Joined, "the harbour: one sheet of water before the quay, joined to the harbour");
        Expect(waters.Count == 1 && waters[0].More.Count == 1 && waters[0].LiquidId == "Water" && !waters[0].IsOpen
               && Metas(harbour, GroundFace.SeaMeta).Count == 0 && waters[0].GetNodeOrNull<Area2D>("Watch") != null,
            $"the harbour: one body of water drawn ({waters.Count}), the quay's sheet taken into it ({(waters.Count > 0 ? waters[0].More.Count : 0)}), and it stays a cut: its body is drawn, no open sea is laid");
        Expect(waters.Count == 1 && waters[0].GetNodeOrNull<Sprite2D>("Surface")?.Material is ShaderMaterial slab
               && slab.GetShaderParameter("veil").VariantType == Variant.Type.Nil, "the harbour's water keeps its body (nothing veils it)");
        if (waters.Count == 1 && waters[0].More.Count == 1)
        {
            Rect2 more = waters[0].More[0];
            float x0 = more.Position.X + ((Node2D)waters[0].GetParent()).Position.X;
            float top = more.Position.Y + ((Node2D)waters[0].GetParent()).Position.Y;
            Expect(x0 <= 0f && x0 + more.Size.X >= 33f * cell && Mathf.Abs(top - (harbourPlan.Line + 1.2f) * cell) <= 1f,
                $"the quay's sheet runs from the map's west edge to the harbour at the harbour's level (from {x0 / cell:0.0} m, {more.Size.X / cell:0.0} m wide, {top / cell - harbourPlan.Line:0.00} m under the line)");
        }
        Expect(GroundArtUnder(harbour, harbourPlan) == 0, "the quay's own ground art is still drawn behind its open face");
        harbour.QueueFree();

        // a quay with no pool: a sheet of its own that asks nothing of the physics
        (Node2D row, GroundFacePlan rowPlan, _) = Build("vk_fishermens_row");
        List<StillLiquid> rowWater = Stills(row);
        Expect(rowPlan.Sheets.Count == 1 && !rowPlan.Sheets[0].Joined && rowWater.Count == 1 && rowWater[0].GetNodeOrNull<Area2D>("Watch") == null
               && Mathf.IsEqualApprox(rowWater[0].Box.Size.X, 60f * cell) && Mathf.Abs(rowWater[0].Box.Position.Y - (rowPlan.Line + 2.6f) * cell) <= 1f,
            "Fishermen's Row: one sheet of water before the quay, 60 m, 2.6 m under the line, with no watch on the physics");
        row.QueueFree();

        // the hill: its pile of boulders under the line; tiers, each another stretch of the strip; a foot strip on every
        // seam and a heap at every open end
        (Node2D hill, GroundFacePlan hillPlan, MapLayerData hillField) = Build("vk_windmill_hill");
        List<Node2D> hillFaces = Faces(hill);
        Expect(hillFaces.Count == hillPlan.Runs.Count && Stills(hill).Count == 0, "the hill draws its planned faces and no water");
        Sprite2D pile = hillFaces.Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.rocks")?.GetNodeOrNull<Sprite2D>("Strip");
        Expect(pile != null && pile.Material == null && Mathf.IsEqualApprox(pile.RegionRect.Position.X, hillPlan.Shift * cell)
               && pile.RegionRect.Size.IsEqualApprox(new Vector2(hillField.GridW * cell, 6f * cell)),
            "the hill stands on its pile of boulders: one still strip across the map, 6 m down, from the map's own place along it");
        Node2D tall = hillFaces.Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.rocks_tier" && f.GetNodeOrNull<Sprite2D>("Strip1") != null);
        Node2D low = hillFaces.Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.rocks_tier" && f.GetNodeOrNull<Sprite2D>("Strip1") == null);
        Sprite2D upper = tall?.GetNodeOrNull<Sprite2D>("Strip"), lower = tall?.GetNodeOrNull<Sprite2D>("Strip1");
        Expect(upper != null && lower != null && Mathf.IsEqualApprox(upper.RegionRect.Size.Y, 3f * cell) && Mathf.IsEqualApprox(lower.RegionRect.Size.Y, 3f * cell)
               && upper.Texture.GetHeight() == 3 * (int)cell && Mathf.IsEqualApprox(lower.Position.Y, 3f * cell)
               && GroundFaces.TryGet("vk.rocks_tier", out GroundFaceDef rocks)
               && Mathf.IsEqualApprox(upper.RegionRect.Position.X - lower.RegionRect.Position.X, rocks.TierStep * cell),
            "the hill's upper terrace: two tiers of boulders from one 3 m strip, the upper another stretch of it than the lower");
        Sprite2D single = low?.GetNodeOrNull<Sprite2D>("Strip");
        Expect(single != null && lower != null && Mathf.IsEqualApprox(single.RegionRect.Position.X - low.Position.X, lower.RegionRect.Position.X - tall.Position.X),
            "one band of the hill shows one stretch of the strip from terrace to terrace: the boulders run on behind the higher terrace");
        ProbeTiers("the hill", hill, hillPlan, 4, 4, "vkf_rock_end");
        hill.QueueFree();

        // the Bell Terraces: dressed walls, three tiers at the top; a buttress at every open end
        (Node2D bells, GroundFacePlan bellsPlan, _) = Build("vk_bell_terraces");
        ProbeTiers("the Bell Terraces", bells, bellsPlan, 9, 6, "vkf_wall_end");

        // maps that share a face open on different stretches of it
        (Node2D orchard, GroundFacePlan orchardPlan, _) = Build("vk_pomegranate_orchard");
        Sprite2D orchardStrip = Faces(orchard).Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.meadow")?.GetNodeOrNull<Sprite2D>("Strip");
        Sprite2D bellsStrip = Faces(bells).Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.meadow")?.GetNodeOrNull<Sprite2D>("Strip");
        Expect(orchardPlan.Shift > 0 && orchardStrip != null && bellsStrip != null
               && Mathf.IsEqualApprox(orchardStrip.RegionRect.Position.X, orchardPlan.Shift * cell)
               && !Mathf.IsEqualApprox(orchardStrip.RegionRect.Position.X, bellsStrip.RegionRect.Position.X),
            "the orchard's meadow starts further along the strip than the Bell Terraces'");
        var grass = orchardStrip?.Material as ShaderMaterial;
        Expect(grass != null && grass.Shader.GetShaderUniformList().Count > 0 && ((Vector2)grass.GetShaderParameter(WaterFx.StripSetting)).IsEqualApprox(new Vector2(34f, 6f)),
            "the orchard's meadow carries the sway effect, told its strip's size");
        orchard.QueueFree();
        bells.QueueFree();
    }

    /// <summary>A map's tiers as built: a foot strip on every tier's seam, and at every open end its piece — standing
    /// on the lower ground at the end's foot, never over its terrace's surface, a little of it inside the face and
    /// more than a metre of it leaning out, mirrored for an east end — all among the layer's own pictures, with no
    /// place of their own in the draw order: behind every actor.</summary>
    private void ProbeTiers(string name, Node2D world, GroundFacePlan plan, int wantTiers, int wantEnds, string endPicture)
    {
        float cell = MapGrid.PixelsPerCell;
        List<Node2D> feet = Metas(world, GroundFace.FootMeta), ends = Metas(world, GroundFace.EndMeta), faces = Faces(world);
        Node pictures = faces.Count > 0 ? faces[0].GetParent() : null;
        int tiers = 0, open = 0, wrong = 0;
        float seams = 0f;
        foreach (FaceRun run in plan.Runs)
        {
            if (run.Apron) continue;
            int count = (run.Rows + run.Face.Rows - 1) / run.Face.Rows;
            tiers += count;
            seams += count * (run.X1 - run.X0) * cell;
            foreach (bool west in new[] { true, false })
            {
                int rows = west ? run.EndWest : run.EndEast;
                if (rows <= 0 || run.Face.Ends == null) continue;
                open++;
                string endName = "End_" + (west ? "w" : "e") + "_" + (west ? run.X0 : run.X1);
                Node2D end = ends.Find(e => e.Name == endName);
                Sprite2D sprite = end != null && end.GetChildCount() == 1 ? end.GetChild(0) as Sprite2D : null;
                if (sprite?.Texture == null) { wrong++; continue; }
                float wide = sprite.Texture.GetWidth() * sprite.Scale.X, tallPx = sprite.Texture.GetHeight() * sprite.Scale.Y;
                float edge = (west ? run.X0 : run.X1) * cell, left = end.Position.X, right = left + wide, top = end.Position.Y, bottom = top + tallPx;
                bool ok = sprite.FlipH == !west && !sprite.Centered && end.ZIndex == 0 && sprite.ZIndex == 0 && end.GetParent() == pictures
                          && sprite.Texture.ResourcePath.Contains(endPicture)
                          && Mathf.Abs(bottom - (run.Row0 + rows) * cell) < 0.5f && top >= run.Row0 * cell - 0.5f
                          && (west ? right > edge + 0.25f * cell && right <= edge + 1.5f * cell && left < edge - cell
                              : left < edge - 0.25f * cell && left >= edge - 1.5f * cell && right > edge + cell);
                if (!ok) wrong++;
            }
        }
        Expect(tiers == wantTiers && feet.Count == tiers, $"{name}: a foot strip along every tier's seam ({feet.Count} strips for {tiers} tiers; {wantTiers} expected)");
        Expect(open == wantEnds && ends.Count == open && wrong == 0,
            $"{name}: a piece at every open end ({ends.Count} for {open}; {wantEnds} expected), standing on the lower ground, lapping into its face and leaning out, mirrored to the east ({wrong} wrong)");
        float laid = 0f;
        int offSeam = 0;
        foreach (Node2D foot in feet)
        {
            Sprite2D strip = foot.GetChildCount() == 1 ? foot.GetChild(0) as Sprite2D : null;
            float up = plan.Line * cell - foot.Position.Y;      // a seam lies a whole number of tiers over the walking line
            bool onSeam = strip?.Texture != null && up >= -0.5f && Mathf.Abs(up / (GroundFaces.TierRows * cell) - Mathf.Round(up / (GroundFaces.TierRows * cell))) < 0.01f
                          && strip.RegionEnabled && strip.TextureRepeat == CanvasItem.TextureRepeatEnum.Enabled
                          && strip.Position.Y + strip.Texture.GetHeight() is >= 0f and <= 0.2f * 64f           // its base a few px under the seam
                          && foot.ZIndex == 0 && foot.GetParent() == pictures;
            if (!onSeam) offSeam++;
            else laid += strip.RegionRect.Size.X;
        }
        Expect(offSeam == 0 && Mathf.Abs(laid - seams) < 1f, $"{name}: the foot strips lie on the seams, as long as their tiers ({offSeam} off a seam, {laid / cell:0.0} m laid for {seams / cell:0.0} m of seam)");
    }

    private (Node2D World, GroundFacePlan Plan, MapLayerData Field) Build(string id)
    {
        MapDocument doc = LoadMap(id);
        var world = new Node2D { Name = id };
        AddChild(world);
        MapVisualBuilder.Build(doc, world, "ForegroundCheck");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        return (world, GroundFace.Plan(doc, field), field);
    }

    private static List<Node2D> Faces(Node root)
    {
        var found = new List<Node2D>();
        Walk(root, n => { if (n is Node2D node && node.HasMeta(GroundFace.FaceMeta)) found.Add(node); });
        return found;
    }

    private static List<Node2D> Metas(Node root, string meta)
    {
        var found = new List<Node2D>();
        Walk(root, n => { if (n is Node2D node && node.HasMeta(meta)) found.Add(node); });
        return found;
    }

    private static Rect2 BoundsOf(Vector2[] points)
    {
        if (points == null || points.Length == 0) return new Rect2();
        var box = new Rect2(points[0], Vector2.Zero);
        foreach (Vector2 p in points) box = box.Expand(p);
        return box;
    }

    private static List<StillLiquid> Stills(Node root)
    {
        var found = new List<StillLiquid>();
        Walk(root, n => { if (n is StillLiquid still) found.Add(still); });
        return found;
    }

    /// <summary>How many of the battlefield's ground pieces are drawn where a face hides the ground.</summary>
    private static int GroundArtUnder(Node root, GroundFacePlan plan)
    {
        float cell = MapGrid.PixelsPerCell;
        int found = 0;
        Walk(root, n =>
        {
            if (n is not Node2D node || !node.Name.ToString().StartsWith("ground_") || node.HasMeta(GroundFace.FaceMeta)) return;
            if (node.GetParent() is Node2D parent && parent.HasMeta(GroundFace.FaceMeta)) return;
            if (plan.Hides(Mathf.FloorToInt(node.Position.X / cell + 0.01f), Mathf.FloorToInt(node.Position.Y / cell + 0.01f))) found++;
        });
        return found;
    }

    private static void Walk(Node node, Action<Node> visit)
    {
        visit(node);
        foreach (Node child in node.GetChildren()) Walk(child, visit);
    }
}
