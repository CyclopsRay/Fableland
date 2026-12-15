namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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
/// • the faces: every ground kind's faces exist with their pictures (an apron 6 m, a tier 3 or 6 m, no clear pixel in
///   a face that is not open), an open face names solid steps, a living face's shader compiles; a tier's end pieces
///   lean out (clear at their far top), its foot strip is low and broken along its top; a crest is whole along its
///   top and clear along its bottom, a root clear along both, each as wide as its strip;
/// • the rule, on made-up ground: where the walking line is found, what an apron, a riser, a step and a bed are,
///   which ends of a terrace stand open, how a face follows ground that slopes away and where a strand's sea
///   begins, that ground which climbs without a wall is ONE raised stretch cut along its line, what a map's own say
///   changes, and that ground that stands on nothing has no face;
/// • the ten Vanilla Kingdom maps: each has its walking line 6 m over its bottom edge (7 m where a basin is deeper);
///   every faced cell is ground, so no cell a body can reach from the spawn is behind a face; no paint of a front
///   layer stands over the walking line or over water a body can swim in, wherever the camera carries it; the water
///   before a quay is one sheet with the basin beside it, and each mirror lies on the water it mirrors;
/// • built for real: the faces' sprites, their regions and materials, the ground's own art gone from under them, the
///   liquid's boxes; the beach cut along its slope, its sea laid over the sunken sand in front of the swimmers and
///   the pool under it left its surface only; the hill as one mass — its strip cut along the slopes, a crest on the
///   ground's line, a root over the seam with the pile under the line, no foot strip and no end; a terrace's tiers,
///   each another stretch of the strip, a foot strip on every seam and an end piece at every open end; all of it
///   behind the fighters;
/// • walked for real: a fighter on Windmill Hill's own collision, from the spawn over the hill and back — never off
///   the floor, never stopped on a slope, its picture drawn on the ground's line (`SlopeStance`); the cart's bed
///   holds it; a crab climbs from its nest. And on every map: no turned thing has a top to stand on.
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

    public override async void _Ready()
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
            ProbeMoonBridge();
            foreach (var (id, drop) in Maps) ProbeMap(id, drop);
            ProbeBuilt();
        }
        catch (Exception e) { _problems.Add("the check threw: " + e); }
        // walked for real: a fighter on the hill's own collision, at four times the clock's pace
        int tps = Engine.PhysicsTicksPerSecond;
        double pace = Engine.TimeScale;
        try
        {
            InputDefaults.Ensure();
            await Ticks(1);
            Engine.PhysicsTicksPerSecond = tps * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await ProbeWalk();
        }
        catch (Exception e) { _problems.Add("the walk threw: " + e); }
        finally
        {
            Engine.PhysicsTicksPerSecond = tps;
            Engine.TimeScale = pace;
        }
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
            Expect(face.Rows == GroundFaces.ApronRows || (face.Tier && face.Rows == GroundFaces.TierRows), $"face {face.Id}: {face.Rows} rows (an apron 6, a tier 3 or 6)");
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
                Expect(end.GetHeight() == face.EndRows * (int)cell && face.EndRows <= face.Rows && end.GetWidth() >= 2 * lap + (int)cell,
                    $"end piece {path}: {end.GetWidth()} x {end.GetHeight()} px ({face.EndRows} m tall, wider than twice its {face.EndLapM} m lap and a metre)");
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
            if (face.Crest != null)
            {
                // a crest lies on the ground's line where it slopes: whole along its top (no hairline on the line), clear
                // along its bottom (it ends in tufts), and its strip's own width (column for column the strip's top)
                Image crest = SourceImage(face.Crest);
                Expect(face.Tier && crest != null, $"face {face.Id}: no crest at {face.Crest} (or the face is no tier)");
                if (crest != null)
                {
                    float top = Painted(crest, 0, 0, crest.GetWidth(), 8), bottom = Painted(crest, 0, crest.GetHeight() - 2, crest.GetWidth(), 2);
                    float all = Painted(crest, 0, 0, crest.GetWidth(), crest.GetHeight());
                    Expect(crest.GetWidth() == image.GetWidth() && crest.GetHeight() <= 2 * (int)cell && top >= 0.999f && bottom == 0f && all is >= 0.3f and <= 0.9f,
                        $"crest {face.Crest}: {crest.GetWidth()} x {crest.GetHeight()} px, {top:0.000} of its top rows, {bottom:0.000} of its last rows and {all:0.00} of it are paint (its strip's width, 2 m at most, whole along the top, clear along the bottom)");
                }
            }
            if (face.Root != null)
            {
                // a root lies over the seam of a mass with the same pile under the line: clear along its top and its
                // bottom (it ends in things, not in a line), whole across the walking line and the apron's top light
                Image root = SourceImage(face.Root);
                Expect(face.Tier && root != null, $"face {face.Id}: no root at {face.Root} (or the face is no tier)");
                if (root != null)
                {
                    int over = Mathf.RoundToInt(face.RootOverM * cell);
                    float top = Painted(root, 0, 0, root.GetWidth(), 2), bottom = Painted(root, 0, root.GetHeight() - 2, root.GetWidth(), 2);
                    float across = Painted(root, 0, over + 4, root.GetWidth(), (int)(0.6f * cell));
                    Expect(root.GetWidth() == image.GetWidth() && over > 0 && root.GetHeight() >= over + (int)cell && top == 0f && bottom == 0f && across >= 0.999f,
                        $"root {face.Root}: {root.GetWidth()} x {root.GetHeight()} px with {face.RootOverM} m over the line; {top:0.000} of its first rows, {bottom:0.000} of its last and {across:0.000} of the 0.6 m under the line are paint (clear, clear, whole)");
                }
            }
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
        Expect(risers.Count == 3 && risers.TrueForAll(r => r.Face.Id == "vk.rocks_rise" && r.Face.Tier), "terraces: three stretches of the hill's boulder tiers");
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

        // ground that CLIMBS without a wall (a hill's shoulder: cells a metre a step under the slope's own line) is
        // one raised stretch from its foot over its top, cut along that line; a wall ends it, and stands open
        GroundFacePlan rise = PlanOf(Rise());
        List<FaceRun> shoulders = rise.Runs.FindAll(r => !r.Apron);
        Expect(rise.Line == 10 && shoulders.Count == 1 && shoulders[0] is { X0: 4, X1: 16, Row0: 6, Rows: 4, EndWest: 0, EndEast: 4 } && shoulders[0].Face.Id == "vk.rocks_rise"
               && shoulders[0].TopPx is { Length: 13 },
            $"a slope up to a plateau and a wall down: one raised stretch from the slope's foot (x 4) to the wall (x 16), its west end on the line and its east end 4 rows open ({shoulders.Count} stretches)");
        if (shoulders.Count == 1 && shoulders[0].TopPx is { Length: 13 } climb)
        {
            bool at(int column, float row) => Mathf.Abs(climb[column] - row * cell) < 0.05f;
            Expect(at(0, 10f) && at(1, 9.5f) && at(2, 9f) && at(5, 7.5f) && at(8, 6f) && at(12, 6f),
                $"the raised stretch's top is the slope's own line, column boundary by boundary, then the plateau ({climb[0] / cell:0.000} {climb[1] / cell:0.000} {climb[8] / cell:0.000} {climb[12] / cell:0.000})");
            // the cell a slope's line passes over is air; the first whole cell of ground under it is faced and hidden
            Expect(!rise.Covers(4, 9) && !rise.Covers(6, 8) && rise.Covers(6, 9) && rise.Hides(6, 9) && rise.Covers(12, 6) && !rise.Covers(12, 5) && !rise.Covers(16, 9),
                "under a slope that climbs each column is faced from its own first whole cell of ground");
        }
        Expect(rise.Runs.Exists(r => r is { Apron: true, X0: 0, X1: 24, Row0: 10, TopPx: null }), "a slope that climbs: the apron runs unbroken and level under it");
        // a terrace whose top is not on a row's line (half a metre up) is cut along its line too, not hung from a row
        MapDocument half = Ground(24, 16, "ground.vk_grass", _ => 10);
        Slope(half.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield), (8, 9.5f), (16, 9.5f), (16, 10.5f), (8, 10.5f));
        FaceRun step2 = PlanOf(half).Runs.Find(r => !r.Apron);
        Expect(step2.Face != null && step2 is { X0: 8, X1: 16, Row0: 9, Rows: 1, EndWest: 0, EndEast: 0 } && step2.TopPx is { Length: 9 } halfTop
               && Mathf.Abs(halfTop[0] - 9.5f * cell) < 0.05f && Mathf.Abs(halfTop[8] - 9.5f * cell) < 0.05f,
            "a terrace half a metre high is a raised stretch whose top is its own line (9.5), its ends too low to stand open");
        Expect(down.Runs.Count == 1 && down.Runs[0] is { X0: 0, X1: 24, Row0: 10 } && down.Runs[0].TopPx is { Length: 25 } tops
               && Mathf.Abs(tops[8] - 10f * cell) < 0.05f && Mathf.Abs(tops[11] - 11f * cell) < 0.05f && Mathf.Abs(tops[13] - 11f * cell) < 0.05f
               && Mathf.Abs(tops[16] - 10f * cell) < 0.05f && GroundFace.SeaOf(down, down.Runs[0]) == null,
            "a meadow follows a dry hollow down and up again, and has no sea");
    }

    /// <summary>Made-up ground that climbs: level at row 10, a 1:2 slope from x 4 up to a plateau at row 6 (x 12..16),
    /// then a wall straight down to the line. Under the slope the cells are a metre a step; the slope's own line is
    /// a hidden solid.</summary>
    private static MapDocument Rise()
    {
        MapDocument doc = Ground(24, 16, "ground.vk_grass", x => x < 4 || x >= 16 ? 10 : x >= 12 ? 6 : 10 - (x - 4) / 2);
        Slope(doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield), (4, 10f), (12, 6f), (12, 11f), (4, 11f));
        return doc;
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

    private void ProbeMoonBridge()
    {
        var plan = PlanOf(LoadMap("bm_wangyue_lou"));
        Expect(plan.PoolBoxes.Count == 1 && plan.Sheets.Count == 2,
            "望月楼 needs one channel between two walkable quays");
        if (plan.PoolBoxes.Count != 1 || plan.Sheets.Count != 2) return;
        var pool = plan.PoolBoxes[0];
        var west = plan.Sheets[0];
        var east = plan.Sheets[1];
        float cell = MapGrid.PixelsPerCell;
        Expect(west.Joined && east.Joined && west.X0 == 0 && west.X1 == pool.X0
            && east.X0 == pool.X1 && east.X1 == plan.GridW * cell
            && west.Top == pool.Top && east.Top == pool.Top && pool.Bottom == plan.GridH * cell,
            "望月楼 water must reach both edges and the bottom of the frame");
        Expect(plan.GroundAt(pool.X0 - cell / 2) == plan.Line * cell
            && plan.GroundAt(pool.X1 + cell / 2) == plan.Line * cell,
            "望月楼 needs standing room on both sides of the arch");
    }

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

        // a thing with a top to stand on is not turned: a one-way top turns with its copy, and tilted it is a wall
        // for whoever walks up into its low end
        int walls = 0;
        foreach (PlacedObject o in field.Objects ?? new List<PlacedObject>())
        {
            if (Mathf.Abs(o.Rot) < 0.01f || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind turned) || turned.Greybox) continue;
            foreach (ColliderDef collider in turned.Colliders ?? new List<ColliderDef>())
                if (collider.Role == ColliderRoles.OneWay) { walls++; break; }
        }
        Expect(walls == 0, $"{id}: {walls} turned things have a top to stand on (a tilted one-way stops whoever walks up into its low end)");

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

        // ground that slopes: under the line its face never stands over the line, over it never under; either way it
        // covers only cells that lie wholly under the slope — the air over a slope is where bodies walk
        foreach (FaceRun run in plan.Runs)
        {
            if (run.TopPx == null) continue;
            int wrongSide = 0, early = 0;
            for (int i = 0; i + 1 < run.TopPx.Length; i++)
            {
                float a = run.TopPx[i], b = run.TopPx[i + 1];
                if (run.Apron ? a < line * cell - 0.5f || b < line * cell - 0.5f : a > line * cell + 0.5f || b > line * cell + 0.5f) wrongSide++;
                float lower = Mathf.Max(a, b);       // the lower of the column's two sides
                for (int y = run.Apron ? line : run.Row0; y < (run.Apron ? h : line) && y * cell < lower - 0.5f; y++)
                    if (plan.Covers(run.X0 + i, y)) early++;
            }
            Expect(wrongSide == 0 && early == 0, $"{id}: the face at {run.X0}..{run.X1} m follows a slope: {wrongSide} columns of its top stand on the wrong side of the walking line, {early} cells the slope's line passes over are faced (bodies walk there)");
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
        if (id == "vk_windmill_hill")
        {
            Expect(doc.Front?.Apron == "vk.rocks", "Windmill Hill stands on the concept's pile of boulders (the map's own apron)");
            // the hill is the blueprint's: a flat foot, 1:2 slopes, a plateau at 6 m — one raised stretch, no wall in it
            List<FaceRun> raised = plan.Runs.FindAll(r => !r.Apron);
            FaceRun mound = raised.Count == 1 ? raised[0] : default;
            Expect(raised.Count == 1 && mound is { X0: 7, X1: 49, Rows: 6, EndWest: 0, EndEast: 0 } && mound.Row0 == line - 6 && mound.Face.Id == "vk.rocks_rise" && mound.TopPx is { Length: 43 },
                $"Windmill Hill: one raised stretch from x 7 to x 49, 6 m high, with no open end ({raised.Count} stretches)");
            if (mound.TopPx is { Length: 43 } top)
            {
                int off = 0;
                for (int i = 0; i <= 42; i++)
                {
                    float want = line - Mathf.Min(6f, Mathf.Min(i, 42 - i) * 0.5f);       // 1:2 up, the plateau, 1:2 down
                    if (Mathf.Abs(top[i] - want * cell) > 0.05f) off++;
                }
                Expect(off == 0, $"Windmill Hill: its top climbs 1 in 2 from each foot to a plateau at 6 m (x 19..37); {off} of 43 points are off that line");
            }
            // what stands on the hill stands on its ground: markers on the ground's own line, things where it is level
            // and unturned (a thing is drawn before the ground's face: its foot on a slope shows)
            int floating = 0, tilted = 0, stood = 0;
            foreach (PlacedObject o in field.Objects)
            {
                if (o.Parent != null || !ObjectKindRegistry.TryGet(o.Kind, out ObjectKind kind) || kind.Greybox) continue;
                bool marker = o.Kind is "core.spawn" or "core.respawn" || (o.Kind == "core.nest" && o.Prop("foe") == "crab");
                if (!marker && !o.Kind.StartsWith("vk.")) continue;
                stood++;
                float ground = plan.GroundAt(o.X);
                if (Mathf.Abs(ground - o.Y) > 1f) floating++;
                if (!marker && (Mathf.Abs(plan.GroundAt(o.X - 0.4f * cell) - ground) > 0.5f || Mathf.Abs(plan.GroundAt(o.X + 0.4f * cell) - ground) > 0.5f || o.Rot != 0f)) tilted++;
            }
            Expect(stood >= 13 && floating == 0 && tilted == 0, $"Windmill Hill: of {stood} things and markers on its ground, {floating} do not stand on the ground's line and {tilted} things stand where it slopes, or turned");
            PlacedObject cart = field.Objects.Find(o => o.Id == "cart");
            Expect(cart != null && cart.X > 49f * cell && Mathf.Abs(cart.Y - line * cell) <= 1f, "Windmill Hill: the hay cart stands level at the east slope's foot");
        }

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

        // the hill: its pile of boulders under the line, and over it ONE mass — the strip where it is, cut along the
        // slopes; a crest on the ground's line; a root over the seam with the pile under the line; no foot strip, no end
        (Node2D hill, GroundFacePlan hillPlan, MapLayerData hillField) = Build("vk_windmill_hill");
        float hillLine = hillPlan.Line * cell;
        List<Node2D> hillFaces = Faces(hill);
        Expect(hillFaces.Count == hillPlan.Runs.Count && hillFaces.Count == 2 && Stills(hill).Count == 0, $"the hill draws its two faces (the pile under the line, the mass over it) and no water ({hillFaces.Count})");
        Sprite2D pile = hillFaces.Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.rocks")?.GetNodeOrNull<Sprite2D>("Strip");
        Expect(pile != null && pile.Material == null && Mathf.IsEqualApprox(pile.RegionRect.Position.X, hillPlan.Shift * cell)
               && pile.RegionRect.Size.IsEqualApprox(new Vector2(hillField.GridW * cell, 6f * cell)),
            "the hill stands on its pile of boulders: one still strip across the map, 6 m down, from the map's own place along it");
        Node2D mass = hillFaces.Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.rocks_rise");
        var massStrip = mass?.GetNodeOrNull<Polygon2D>("Strip");
        GroundFaces.TryGet("vk.rocks_rise", out GroundFaceDef rocks);
        Expect(massStrip != null && mass.GetChildCount() == 1 && massStrip.TextureRepeat == CanvasItem.TextureRepeatEnum.Enabled && massStrip.Texture == pile?.Texture
               && mass.Position.IsEqualApprox(new Vector2(7f * cell, hillLine - 6f * cell)),
            "the hill over the line is one polygon of the pile's own strip, from the west slope's foot, as high as the plateau");
        if (massStrip != null)
        {
            Rect2 box = BoundsOf(massStrip.Polygon);
            int off = 0, moved = 0, tops = 0;
            for (int i = 0; i < massStrip.Polygon.Length; i++)
            {
                Vector2 p = massStrip.Polygon[i] + mass.Position;
                // the strip where it is: a band's top is the strip's top, and the first band over the line one step along
                if (!massStrip.UV[i].IsEqualApprox(new Vector2(p.X + (hillPlan.Shift + rocks.TierStep) * cell, p.Y - (hillLine - 6f * cell)))) moved++;
                if (p.Y > hillLine - 0.5f) continue;
                tops++;
                if (Mathf.Abs(hillPlan.GroundAt(Mathf.Clamp(p.X, 7f * cell + 0.01f, 49f * cell - 0.01f)) - p.Y) > 0.6f) off++;
            }
            Expect(box.Position.Length() < 0.5f && (box.Size - new Vector2(42f * cell, 6f * cell)).Length() < 0.5f && tops >= 2 && off == 0,
                $"the mass runs from foot to foot (42 m), and its top edge is the ground's own line: up the slope, along the plateau, down ({box}, {tops} points over the line, {off} off the ground)");
            Expect(moved == 0, "the mass's strip stays where it is under the cut, another stretch of it than the pile under the line");
        }
        List<Node2D> hillCrests = Metas(hill, GroundFace.CrestMeta), hillRoots = Metas(hill, GroundFace.RootMeta);
        var ribbon = hillCrests.Count == 1 ? hillCrests[0].GetNodeOrNull<Polygon2D>("Ribbon") : null;
        Expect(ribbon != null && ribbon.Texture.ResourcePath.Contains("vkf_rock_crest") && ribbon.TextureRepeat == CanvasItem.TextureRepeatEnum.Enabled
               && hillCrests[0].ZIndex == 0 && hillCrests[0].GetParent() == mass?.GetParent() && hillCrests[0].GetIndex() > mass.GetIndex(),
            $"one crest lies along the hill's top ({hillCrests.Count}), among the layer's pictures and over the mass");
        if (ribbon != null)
        {
            int onLine = 0, astray = 0, under = 0, slid = 0;
            float tall = ribbon.Texture.GetHeight();
            for (int i = 0; i < ribbon.Polygon.Length; i++)
            {
                Vector2 p = ribbon.Polygon[i] + hillCrests[0].Position;
                float ground = hillPlan.GroundAt(Mathf.Clamp(p.X, 7f * cell + 0.01f, 49f * cell - 0.01f));
                if (p.Y > hillLine + 0.5f) under++;
                // each column upright: a point shows the picture's row as far down as it lies under the ground's line
                if (Mathf.Abs(ribbon.UV[i].X - (p.X + hillPlan.Shift * cell)) > 0.01f || Mathf.Abs(ribbon.UV[i].Y - 0.5f - (p.Y - ground)) > 0.6f
                    || ribbon.UV[i].Y < 0.49f || ribbon.UV[i].Y > tall - 0.99f) slid++;
                if (ribbon.UV[i].Y > 1f) continue;
                onLine++;
                if (Mathf.Abs(ground - p.Y) > 0.6f) astray++;
            }
            Expect(onLine >= 4 && astray == 0 && under == 0, $"the crest's top edge is the ground's line from foot to foot, and none of it lies under the walking line ({onLine} points on the line, {astray} off it, {under} under the walking line)");
            Expect(slid == 0, $"the crest is drawn out along the slope, each column upright, the apron's own stretch of the strip, inside its picture's rows ({slid} points off)");
        }
        var band = hillRoots.Count == 1 ? hillRoots[0].GetNodeOrNull<Polygon2D>("Ribbon") : null;
        Expect(band != null && band.Texture.ResourcePath.Contains("vkf_rock_root") && hillRoots[0].ZIndex == 0 && hillRoots[0].GetParent() == mass?.GetParent()
               && hillRoots[0].GetIndex() > mass.GetIndex() && hillRoots[0].GetIndex() < hillCrests[0].GetIndex(),
            $"one root lies along the hill's foot ({hillRoots.Count}), over the mass and the pile, under the crest");
        if (band != null)
        {
            Rect2 box = BoundsOf(band.Polygon);
            box.Position += hillRoots[0].Position;
            int over = 0, shade = 0;
            for (int i = 0; i < band.Polygon.Length; i++)
            {
                Vector2 p = band.Polygon[i] + hillRoots[0].Position;
                if (p.Y < hillPlan.GroundAt(Mathf.Clamp(p.X, 7f * cell + 0.01f, 49f * cell - 0.01f)) + 0.5f * cell - 13f && p.Y < hillLine - 0.5f) over++;
                float x = p.X / cell, want = Mathf.Clamp(Mathf.Min(x - 7f, 49f - x) / 2f, 0f, 1f);      // whole where the ground has risen a metre
                if (i >= band.VertexColors.Length || Mathf.Abs(band.VertexColors[i].A - want) > 0.01f) shade++;
            }
            Expect(Mathf.Abs(box.Position.X - 7f * cell) < 0.5f && Mathf.Abs(box.End.X - 49f * cell) < 0.5f && Mathf.Abs(box.Position.Y - (hillLine - rocks.RootOverM * cell)) < 0.5f
                   && box.End.Y > hillLine + cell && over == 0,
                $"the root runs from foot to foot across the walking line, {rocks.RootOverM} m over it and more than a metre under, nowhere over the ground's own line ({box}, {over} points over the ground)");
            Expect(shade == 0 && band.VertexColors.Length == band.Polygon.Length, $"the root fades in from each slope's foot as the ground rises a metre, and is whole between ({shade} points shaded otherwise)");
        }
        Expect(Metas(hill, GroundFace.FootMeta).Count == 0 && Metas(hill, GroundFace.EndMeta).Count == 0,
            $"the hill is one mass: no foot strip on a seam ({Metas(hill, GroundFace.FootMeta).Count}), no end piece ({Metas(hill, GroundFace.EndMeta).Count})");
        Expect(GroundArtUnder(hill, hillPlan) == 0, $"{GroundArtUnder(hill, hillPlan)} pieces of the hill's own ground art are still drawn under its faces");
        hill.QueueFree();

        // a slope that ends in a WALL, on the same pile: an end piece stands at the wall's foot (a tier tall under a
        // taller wall), and the root fades in at the slope's foot and is whole at the wall
        MapDocument riseDoc = Rise();
        riseDoc.Front = new MapFrontData { Apron = "vk.rocks" };
        (Node2D riseWorld, GroundFacePlan risePlan) = BuildDoc(riseDoc, "rise");
        List<Node2D> riseEnds = Metas(riseWorld, GroundFace.EndMeta), riseRoots = Metas(riseWorld, GroundFace.RootMeta);
        Sprite2D heap = riseEnds.Count == 1 && riseEnds[0].GetChildCount() == 1 ? riseEnds[0].GetChild(0) as Sprite2D : null;
        Expect(heap?.Texture != null && riseEnds[0].Name == "End_e_16" && heap.FlipH && Mathf.Abs(heap.Texture.GetHeight() * heap.Scale.Y - 3f * cell) < 0.5f
               && Mathf.Abs(riseEnds[0].Position.Y + 3f * cell - risePlan.Line * cell) < 0.5f,
            $"a slope that ends in a wall 4 m high: one end piece at the wall ({riseEnds.Count}), 3 m tall, standing on the walking line");
        var riseBand = riseRoots.Count == 1 ? riseRoots[0].GetNodeOrNull<Polygon2D>("Ribbon") : null;
        Expect(riseBand != null && riseBand.VertexColors.Length == riseBand.Polygon.Length && riseBand.VertexColors[0].A == 0f && Mathf.Abs(riseBand.VertexColors[1].A - 0.5f) < 0.01f
               && riseBand.VertexColors[2].A == 1f && riseBand.VertexColors[12].A == 1f,
            "its root fades in over the slope's first two metres and is whole at the wall");
        Expect(Metas(riseWorld, GroundFace.CrestMeta).Count == 1 && Metas(riseWorld, GroundFace.FootMeta).Count == 0, "it carries a crest, and no foot strip (its root lies on the seam)");
        riseWorld.QueueFree();

        // a LEVEL grass terrace on a meadow: the pile's top 3 m as one tier, a heap at each open end, a foot strip on
        // its seam — and no crest (its top is the strip's own) and no root (a meadow is not its pile)
        (Node2D shelf, GroundFacePlan shelfPlan) = BuildDoc(Ground(24, 16, "ground.vk_grass", x => x is >= 8 and < 16 ? 7 : 10), "shelf");
        Sprite2D tierStrip = Faces(shelf).Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.rocks_rise")?.GetNodeOrNull<Sprite2D>("Strip");
        Expect(tierStrip != null && tierStrip.Texture.GetHeight() == 6 * (int)cell && Mathf.IsEqualApprox(tierStrip.RegionRect.Size.Y, 3f * cell)
               && Mathf.IsEqualApprox(tierStrip.RegionRect.Position.X, (8 + rocks.TierStep) * cell)
               && Metas(shelf, GroundFace.CrestMeta).Count == 0 && Metas(shelf, GroundFace.RootMeta).Count == 0,
            "a level grass terrace 3 m high shows the top 3 m of the pile's strip, one step along it, with no crest and no root");
        ProbeTiers("a grass terrace on a meadow", shelf, shelfPlan, 1, 2, "vkf_rock_end");
        shelf.QueueFree();

        // the same terrace on the pile: one mass with what is under the line — a root whole from wall to wall (an
        // end piece stands at each), and no foot strip on that seam
        MapDocument onPile = Ground(24, 16, "ground.vk_grass", x => x is >= 8 and < 16 ? 7 : 10);
        onPile.Front = new MapFrontData { Apron = "vk.rocks" };
        (Node2D ledge, _) = BuildDoc(onPile, "ledge");
        List<Node2D> ledgeRoots = Metas(ledge, GroundFace.RootMeta);
        var ledgeBand = ledgeRoots.Count == 1 ? ledgeRoots[0].GetNodeOrNull<Polygon2D>("Ribbon") : null;
        bool whole = ledgeBand != null && ledgeBand.VertexColors.Length == ledgeBand.Polygon.Length;
        if (whole)
            foreach (Color c in ledgeBand.VertexColors) whole &= c.A == 1f;
        Expect(whole && Metas(ledge, GroundFace.FootMeta).Count == 0 && Metas(ledge, GroundFace.EndMeta).Count == 2 && Metas(ledge, GroundFace.CrestMeta).Count == 0,
            $"a level terrace on its own pile: a root whole from wall to wall ({ledgeRoots.Count}), no foot strip ({Metas(ledge, GroundFace.FootMeta).Count}), a heap at each end ({Metas(ledge, GroundFace.EndMeta).Count})");
        ledge.QueueFree();

        // a slope that starts on a low wall: the wall's end piece stands at ITS foot, as tall as the wall
        MapDocument bluffDoc = Ground(24, 16, "ground.vk_grass", x => x < 4 || x >= 12 ? 10 : x >= 8 ? 6 : 8 - (x - 4) / 2);
        Slope(bluffDoc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield), (4, 8f), (8, 6f), (8, 9f), (4, 9f));
        (Node2D bluff, GroundFacePlan bluffPlan) = BuildDoc(bluffDoc, "bluff");
        FaceRun bluffRun = bluffPlan.Runs.Find(r => !r.Apron);
        Node2D lowEnd = Metas(bluff, GroundFace.EndMeta).Find(e => e.Name == "End_w_4");
        Sprite2D lowHeap = lowEnd != null && lowEnd.GetChildCount() == 1 ? lowEnd.GetChild(0) as Sprite2D : null;
        Expect(bluffRun is { X0: 4, X1: 12, Row0: 6, EndWest: 2, EndEast: 4 } && lowHeap?.Texture != null && !lowHeap.FlipH
               && Mathf.Abs(lowHeap.Texture.GetHeight() * lowHeap.Scale.Y - 2f * cell) < 0.5f && Mathf.Abs(lowEnd.Position.Y - 8f * cell) < 0.5f,
            $"a slope that starts on a wall 2 m high: that end stands 2 rows open, and its piece stands from the wall's own top (row 8) down to the walking line, 2 m tall (at row {lowEnd?.Position.Y / cell:0.00})");
        bluff.QueueFree();

        // the Bell Terraces: dressed walls, three tiers at the top, each another stretch of the strip — and one band
        // one stretch from terrace to terrace; a buttress at every open end
        (Node2D bells, GroundFacePlan bellsPlan, _) = Build("vk_bell_terraces");
        ProbeTiers("the Bell Terraces", bells, bellsPlan, 9, 6, "vkf_wall_end");
        GroundFaces.TryGet("vk.wall_tier", out GroundFaceDef wall);
        Node2D tall3 = Faces(bells).Find(f => f.GetNodeOrNull<Sprite2D>("Strip2") != null);
        Node2D low1 = Faces(bells).Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.wall_tier" && f.GetNodeOrNull<Sprite2D>("Strip1") == null);
        Sprite2D t0 = tall3?.GetNodeOrNull<Sprite2D>("Strip"), t1 = tall3?.GetNodeOrNull<Sprite2D>("Strip1"), t2 = tall3?.GetNodeOrNull<Sprite2D>("Strip2");
        Expect(t0 != null && t1 != null && t2 != null && Mathf.IsEqualApprox(t0.RegionRect.Size.Y, 3f * cell) && Mathf.IsEqualApprox(t2.Position.Y, 6f * cell)
               && Mathf.IsEqualApprox(t0.RegionRect.Position.X - t1.RegionRect.Position.X, wall.TierStep * cell)
               && Mathf.IsEqualApprox(t1.RegionRect.Position.X - t2.RegionRect.Position.X, wall.TierStep * cell)
               && Mathf.IsEqualApprox(t2.RegionRect.Position.X - tall3.Position.X, (bellsPlan.Shift + wall.TierStep) * cell),
            "the Bell Terraces' top terrace: three tiers from one 3 m strip, each another stretch of it, the lowest one step along from the apron's");
        Sprite2D single = low1?.GetNodeOrNull<Sprite2D>("Strip");
        Expect(single != null && t2 != null && Mathf.IsEqualApprox(single.RegionRect.Position.X - low1.Position.X, t2.RegionRect.Position.X - tall3.Position.X),
            "one band of the Bell Terraces shows one stretch of the strip from terrace to terrace: the stones run on behind the higher terrace");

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
            if (run.Apron || run.TopPx != null) continue;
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

    // ------------------------------------------------------------------ walked for real

    private const string FighterScene = "res://Scenes/Pomegraknight.tscn";
    private const int SpeedUp = 4;
    private readonly List<VirtualPad> _pads = new();

    // a pad is stepped by whoever owns it, once per loop, before the body that reads it (a parent runs first)
    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task<bool> Until(Func<bool> done, float seconds)
    {
        for (int i = 0, max = Mathf.Max(1, Mathf.RoundToInt(seconds * 60f)); i < max; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    /// <summary>The drawn line is the walked line. A fighter on Windmill Hill's own collision walks from the spawn up
    /// the west slope, over the plateau, down the east slope — and back again, the whole way: nothing on a slope
    /// may stop a body that climbs it. Its box rests on a corner on a slope (the middle of its base half its width
    /// times the slope over the line), and its picture is drawn that much lower (`SlopeStance`): on the line. Then
    /// the cart at the east foot holds it, level; and a crab from its nest climbs the slope the same way.</summary>
    private async Task ProbeWalk()
    {
        float cell = MapGrid.PixelsPerCell;
        MapDocument doc = LoadMap("vk_windmill_hill");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        GroundFacePlan plan = GroundFace.Plan(doc, field);
        var world = new Node2D { Name = "walk" };
        var hazards = new Node2D { Name = "walkHazards" };
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
        await Ticks(3);
        var pad = new VirtualPad { Facing = 1f };
        _pads.Add(pad);
        var body = ResourceLoader.Load<PackedScene>(FighterScene).Instantiate<CharacterController>();
        world.AddChild(body);
        Vector2 spawn = build.CharacterSpawns[0];
        body.GlobalPosition = spawn;
        body.SetSpawnPoint(spawn);
        body.UseControls(pad);
        var box = body.GetNodeOrNull<CollisionShape2D>("CollisionShape2D")?.Shape as RectangleShape2D;
        Sprite2D picture = body.GetNodeOrNull<Sprite2D>("Sprite2D");
        Expect(box != null && picture != null, "the fighter has a box to stand on and a picture");
        if (box == null || picture == null) return;
        float half = box.Size.X * 0.5f, hang = half * 0.5f;                   // on a slope of 1 in 2 a box rests on a corner
        float Gap(Node2D who, float down) => plan.GroundAt(who.GlobalPosition.X) - (who.GlobalPosition.Y + down);   // its base's middle over the ground's line
        float Drawn() => (picture.Offset.Y - 0f) * picture.Scale.Y;         // how far down its picture is drawn (its own offset is none)

        // at the spawn, the slope's foot: its box already rests on the slope's first metre
        bool landed = await Until(() => body.IsOnFloor(), 3f);
        await Ticks(30);
        float atSpawn = Gap(body, box.Size.Y * 0.5f);
        Expect(landed && atSpawn >= -1f && atSpawn <= hang + 1f && Mathf.Abs(atSpawn - body.SlopeDropPx) <= 1.5f && Mathf.Abs(Drawn() - body.SlopeDropPx) <= 0.5f,
            $"at the spawn the fighter stands on the ground, drawn on its line (its base {atSpawn:0.0} px over the line, its picture {body.SlopeDropPx:0.0} px lower, drawn {Drawn():0.0})");

        // a leg of the walk: hold a way until x passes a place; what was seen between two places on the way
        (int Ticks, int Off, float High, float Low, float Astray, float Drop) leg = default;
        async Task<bool> Go(float untilM, float fromM, float toM, bool east)
        {
            leg = (0, 0, float.NegativeInfinity, float.PositiveInfinity, 0f, 0f);
            pad.ReleaseHolds();
            pad.Hold(east ? ControlAction.MoveRight : ControlAction.MoveLeft);
            for (int waited = 0; (east ? body.GlobalPosition.X < untilM * cell : body.GlobalPosition.X > untilM * cell) && waited < 60 * 12; waited++)
            {
                await Ticks(1);
                float x = body.GlobalPosition.X;
                if (x <= fromM * cell || x >= toM * cell) continue;
                float gap = Gap(body, box.Size.Y * 0.5f);
                leg = (leg.Ticks + 1, leg.Off + (body.IsOnFloor() ? 0 : 1), Mathf.Max(leg.High, gap), Mathf.Min(leg.Low, gap),
                    Mathf.Max(leg.Astray, Mathf.Abs(gap - body.SlopeDropPx)), Mathf.Max(leg.Drop, body.SlopeDropPx));
            }
            pad.ReleaseHolds();
            return east ? body.GlobalPosition.X >= untilM * cell : body.GlobalPosition.X <= untilM * cell;
        }
        void OnSlope(string what, bool reached)
        {
            Expect(reached && leg.Ticks >= 20 && leg.Off <= 2, $"{what}: the fighter walks it without leaving the ground (reached {reached}; {leg.Off} of {leg.Ticks} ticks off the floor)");
            Expect(leg.Low >= hang - 2f && leg.High <= hang + 2f, $"{what}: its box rests on a corner, the middle of its base {hang:0.0} px over the line ({leg.Low:0.0}..{leg.High:0.0} px)");
            Expect(leg.Astray <= 2f, $"{what}: its picture is drawn on the ground's line (at worst {leg.Astray:0.0} px off it)");
        }

        bool up = await Go(19.5f, 8.5f, 17.5f, east: true);
        OnSlope("up the west slope", up);
        bool across = await Go(36.5f, 20.5f, 35.5f, east: true);
        Expect(across && leg.Off == 0 && leg.Drop == 0f && Mathf.Abs(leg.Low) <= 1f && Mathf.Abs(leg.High) <= 1f,
            $"across the plateau the fighter stands on the line and its picture is where it is ({leg.Low:0.0}..{leg.High:0.0} px over the line, lowered {leg.Drop:0.0})");
        bool down = await Go(50.5f, 38.5f, 47.5f, east: true);
        OnSlope("down the east slope", down);
        bool back = await Go(36.5f, 38.5f, 47.5f, east: false);
        OnSlope("back up the east slope", back);
        bool home = await Go(6.6f, 8.5f, 17.5f, east: false);
        OnSlope("back down the west slope", home);

        // a crab at its nest on the west slope: it stands on the slope, drawn on its line, and walks it (which way a
        // crab that sees nobody patrols is not this check's to say; that a box can climb, the fighter has shown)
        var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
        world.AddChild(crab);
        crab.GlobalPosition = new Vector2(13f * cell, plan.GroundAt(13f * cell) - cell);
        var shell = crab.GetNodeOrNull<CollisionShape2D>("CollisionShape2D")?.Shape as RectangleShape2D;
        float crabAstray = 0f, crabDrop = 0f, crabWalked = 0f;
        int crabTicks = 0;
        for (int i = 0; i < 60 * 8 && shell != null && crabWalked < 3f; i++)
        {
            await Ticks(1);
            float x = crab.GlobalPosition.X / cell;
            if (i < 20 || !crab.IsOnFloor() || x < 8.5f || x > 17.5f) continue;     // the first ticks it falls to the slope
            crabTicks++;
            crabAstray = Mathf.Max(crabAstray, Mathf.Abs(Gap(crab, shell.Size.Y * 0.5f) - crab.SlopeDropPx));
            crabDrop = Mathf.Max(crabDrop, crab.SlopeDropPx);
            crabWalked = Mathf.Max(crabWalked, Mathf.Abs(x - 13f));
        }
        Expect(shell != null && crabTicks >= 20 && crabDrop > 4f && crabAstray <= 2f && crabWalked >= 3f,
            $"a crab from its nest stands on the west slope, drawn on its line, and walks it ({crabTicks} ticks on the slope, its picture {crabDrop:0.0} px lower, at worst {crabAstray:0.0} px off the line; it walked {crabWalked:0.0} m along it)");
        crab.QueueFree();
        await Ticks(2);

        // onto the cart at the east foot: set down just over its bed (under the hut's roof, which a body on the bed
        // stands through), it stands there, level
        PlacedObject cart = field.Objects.Find(o => o.Id == "cart");
        body.Velocity = Vector2.Zero;
        body.GlobalPosition = new Vector2(cart.X, cart.Y - 1.25f * cell - box.Size.Y * 0.5f - 20f);
        await Ticks(6);                                                     // a tick or two to forget the floor it left
        bool onCart = await Until(() => body.IsOnFloor(), 3f);
        await Ticks(30);
        float bed = Gap(body, box.Size.Y * 0.5f), restX = body.GlobalPosition.X;
        await Ticks(60);
        Expect(onCart && Mathf.Abs(bed - 1.25f * cell) <= 3f && body.SlopeDropPx == 0f && Mathf.Abs(body.GlobalPosition.X - restX) < 0.5f && body.IsOnFloor(),
            $"the hay cart's bed holds a body, level, 1.25 m over the ground ({bed / cell:0.00} m; its picture lowered {body.SlopeDropPx:0.0} px)");
        world.QueueFree();
        hazards.QueueFree();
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

    /// <summary>A made-up map built as the game builds one.</summary>
    private (Node2D World, GroundFacePlan Plan) BuildDoc(MapDocument doc, string name)
    {
        var world = new Node2D { Name = name };
        AddChild(world);
        MapVisualBuilder.Build(doc, world, "ForegroundCheck");
        return (world, PlanOf(doc));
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
