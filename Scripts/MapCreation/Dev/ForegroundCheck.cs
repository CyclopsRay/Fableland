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
///   face that is not open), an open face names solid steps, a living face's shader compiles;
/// • the rule, on made-up ground: where the walking line is found, what an apron, a riser, a step and a bed are,
///   what a map's own say changes, and that ground that stands on nothing has no face;
/// • the ten Vanilla Kingdom maps: each has its walking line 6 m over its bottom edge (7 m where a basin is deeper);
///   every faced cell is ground, so no cell a body can reach from the spawn is behind a face; no paint of a front
///   layer stands over the walking line or over water a body can swim in, wherever the camera carries it; the water
///   before a quay is one sheet with the basin beside it, and each mirror lies on the water it mirrors;
/// • built for real: the faces' sprites, their regions and materials, the ground's own art gone from under them, the
///   liquid's boxes.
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
        Expect(risers.Count == 3 && risers.TrueForAll(r => r.Face.Id == "vk.drystone" && r.Face.Tier), "terraces: three stretches of dry-stone tiers");
        Expect(risers.Exists(r => r is { X0: 8, X1: 10, Row0: 7, Rows: 3 }) && risers.Exists(r => r is { X0: 10, X1: 14, Row0: 4, Rows: 6 })
               && risers.Exists(r => r is { X0: 14, X1: 16, Row0: 7, Rows: 3 }), "terraces: each tier runs from its terrace's surface down to the line");
        Expect(zig.Runs.Exists(r => r is { Apron: true, X0: 0, X1: 24, Row0: 10 }), "terraces: the apron runs unbroken under them");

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

        // the beach: the strand's sprite with its wave, the sea bed's sand, the ground's own art gone from under them
        (Node2D beach, GroundFacePlan beachPlan, MapLayerData beachField) = Build("vk_sunset_beach");
        List<Node2D> faces = Faces(beach);
        Expect(faces.Count == beachPlan.Runs.Count && faces.Count >= 2, $"the beach draws {faces.Count} stretches of face for {beachPlan.Runs.Count} planned");
        Node2D strand = faces.Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.strand");
        var strip = strand?.GetNodeOrNull<Sprite2D>("Strip");
        Expect(strip != null && strip.RegionEnabled && strip.TextureRepeat == CanvasItem.TextureRepeatEnum.Enabled
               && Mathf.IsEqualApprox(strip.RegionRect.Size.X, 63f * cell) && Mathf.IsEqualApprox(strip.RegionRect.Size.Y, 6f * cell)
               && Mathf.IsEqualApprox(strand.Position.Y, beachPlan.Line * cell),
            "the strand is one repeating strip, 63 m of sand from the walking line down 6 m");
        var wave = strip?.Material as ShaderMaterial;
        Expect(wave != null && wave.Shader.GetShaderUniformList().Count > 0 && ((Vector2)wave.GetShaderParameter(WaterFx.StripSetting)).IsEqualApprox(new Vector2(34f, 6f))
               && wave.GetShaderParameter("foam_tex").As<Texture2D>() != null,
            "the strand carries the shore effect, told its strip's size and its painted foam");
        Expect(faces.Exists(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.sand" && f.GetNodeOrNull<Sprite2D>("Strip")?.Material == null),
            "the sea's bed shows the still sand");
        Expect(GroundArtUnder(beach, beachPlan) == 0, $"{GroundArtUnder(beach, beachPlan)} pieces of the beach's own ground art are still drawn under its faces");
        Expect(Stills(beach).Count == 1 && Stills(beach)[0].More.Count == 0, "the beach's sea is the map's own, alone (a strand has no water sheet)");
        beach.QueueFree();

        // the harbour: the quay's water and the harbour's are one body
        (Node2D harbour, GroundFacePlan harbourPlan, _) = Build("vk_harbour_quay");
        List<StillLiquid> waters = Stills(harbour);
        Expect(harbourPlan.Sheets.Count == 1 && harbourPlan.Sheets[0].Joined, "the harbour: one sheet of water before the quay, joined to the harbour");
        Expect(waters.Count == 1 && waters[0].More.Count == 1 && waters[0].LiquidId == "Water"
               && waters[0].GetNodeOrNull<Area2D>("Watch") != null,
            $"the harbour: one body of water drawn ({waters.Count}), the quay's sheet taken into it ({(waters.Count > 0 ? waters[0].More.Count : 0)})");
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

        // the hill: tiers that repeat downwards
        (Node2D hill, GroundFacePlan hillPlan, _) = Build("vk_windmill_hill");
        List<Node2D> hillFaces = Faces(hill);
        Node2D tall = hillFaces.Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.drystone" && f.GetNode<Sprite2D>("Strip").RegionRect.Size.Y > 3.5f * cell);
        Expect(tall != null && Mathf.IsEqualApprox(tall.GetNode<Sprite2D>("Strip").RegionRect.Size.Y, 6f * cell)
               && tall.GetNode<Sprite2D>("Strip").Texture.GetHeight() == 3 * (int)cell,
            "the hill's upper terrace: two tiers of dry stone from one 3 m strip");
        Expect(hillFaces.Count == hillPlan.Runs.Count && Stills(hill).Count == 0, "the hill draws its planned faces and no water");
        hill.QueueFree();

        // maps that share a face open on different stretches of it
        (Node2D orchard, GroundFacePlan orchardPlan, _) = Build("vk_pomegranate_orchard");
        Sprite2D orchardStrip = Faces(orchard).Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.meadow")?.GetNodeOrNull<Sprite2D>("Strip");
        Sprite2D hillStrip = hillFaces.Find(f => (string)f.GetMeta(GroundFace.FaceMeta) == "vk.meadow")?.GetNodeOrNull<Sprite2D>("Strip");
        Expect(orchardPlan.Shift > 0 && orchardStrip != null && hillStrip != null
               && Mathf.IsEqualApprox(orchardStrip.RegionRect.Position.X, orchardPlan.Shift * cell)
               && !Mathf.IsEqualApprox(orchardStrip.RegionRect.Position.X, hillStrip.RegionRect.Position.X),
            "the orchard's meadow starts further along the strip than the hill's");
        orchard.QueueFree();
        var grass = hillStrip?.Material as ShaderMaterial;
        Expect(grass != null && grass.Shader.GetShaderUniformList().Count > 0 && ((Vector2)grass.GetShaderParameter(WaterFx.StripSetting)).IsEqualApprox(new Vector2(34f, 6f)),
            "the hill's meadow carries the sway effect, told its strip's size");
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
