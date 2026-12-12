namespace Fableland.MapCreation.Runtime;

using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.Presentation.Liquids;

/// <summary>
/// Draws a battlefield's ground faces (MapCreation.gdd §1.3): under the walking line the ground is shown from the
/// front — the strand with its wave, the quay's stones over the harbour's water, a bridge's arches, the hill's pile
/// of boulders, the meadow — instead of the flat cut of its fill. Where they lie is <see cref="GroundFacePlan"/>'s
/// answer, read from the map: solid ground only, so a face can never stand before a body, and wherever a body CAN
/// go under the line (a harbour, a canal) the map keeps its cut-away view.
///
/// Everything here is added after the layer's tiles and before its objects — behind every actor:
///
///   • a stretch under the line is one sprite, a region of the face's strip repeating sideways from the map's west
///     edge; where its ground slopes away (a beach into its sea) it is a polygon of the same strip, cut along the
///     ground's line;
///   • a raised terrace's face is laid tier by tier, each tier another stretch of its strip;
///   • along a tier's FOOT, where it stands on what is under it, a strip of plants: the seam is not a ruled line;
///   • at a tier's END, where the ground beside it is lower, its end piece (a heap of boulders, a buttress) leans
///     out over the lower ground: the terrace does not end in a vertical cut. It is scenery behind the fighters;
///   • a face with a liquid lays that liquid at rest before it, at the level of the map's own pool, so one sheet
///     of water runs across the cut and the front;
///   • a STRAND whose sand goes down under a pool is an OPEN SEA there, not a tank: the wave's edge sweeps up the
///     sand to the shore, and from the shore out the strand's own sea is laid over the sunken sand, in front of
///     whoever swims in it (<see cref="SeaOf"/>); the pool's own picture keeps only its surface.
/// </summary>
public static class GroundFace
{
    /// <summary>How far a foot strip's base line lies under the seam it grows along, px.</summary>
    private const float FootSinkPx = 6f;

    public static GroundFacePlan Plan(MapDocument document, MapLayerData layer) =>
        GroundFacePlan.For(document, layer, id => TileRegistry.TryGet(id, out TileDef def) ? def : null);

    /// <summary>Adds the plan's pictures to the layer's node; returns how many stretches it drew.</summary>
    public static int Build(GroundFacePlan plan, MapParallaxLayer node, string logTag)
    {
        if (plan == null || node == null) return 0;
        float cell = MapGrid.PixelsPerCell;
        int drawn = 0;

        // under the line: the aprons, the steps, the beds
        foreach (FaceRun run in plan.Runs)
        {
            if (!run.Apron) continue;
            Texture2D texture = Load(run.Face.Texture, run.Face.Id, logTag);
            if (texture == null) continue;
            float width = (run.X1 - run.X0) * cell;
            Node2D host = Host(run, new Vector2(run.X0 * cell, run.Row0 * cell));
            CanvasItem strip;
            if (run.TopPx == null)
            {
                strip = new Sprite2D
                {
                    Name = "Strip",
                    Texture = texture,
                    Centered = false,
                    RegionEnabled = true,
                    // the strip's phase is the map's: a stretch starts where its column lies along the strip (and a
                    // map may start further along it: maps that share a face open on different stretches)
                    RegionRect = new Rect2((run.X0 + plan.Shift) * cell, run.StripRow * cell, width, run.Rows * cell),
                    TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
                };
            }
            else
            {
                // ground that slopes away under the line: the same strip, in the same place, cut along the ground
                float bottom = run.Rows * cell, y0 = run.Row0 * cell;
                var points = new List<Vector2>();
                for (int i = 0; i < run.TopPx.Length; i++)
                {
                    if (i > 0 && i + 1 < run.TopPx.Length && Mathf.IsEqualApprox(run.TopPx[i - 1], run.TopPx[i])
                        && Mathf.IsEqualApprox(run.TopPx[i + 1], run.TopPx[i])) continue;      // a point on a level stretch
                    points.Add(new Vector2(i * cell, Mathf.Min(run.TopPx[i] - y0, bottom)));
                }
                points.Add(new Vector2(width, bottom));
                points.Add(new Vector2(0f, bottom));
                var uv = new Vector2[points.Count];
                for (int i = 0; i < uv.Length; i++) uv[i] = points[i] + new Vector2((run.X0 + plan.Shift) * cell, 0f);
                strip = new Polygon2D
                {
                    Name = "Strip",
                    Texture = texture,
                    Polygon = points.ToArray(),
                    UV = uv,
                    TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
                };
            }
            host.AddChild(strip);
            ShaderMaterial living = WaterFx.ApplySpec(strip, run.Face.Fx, texture.GetSize() / cell);
            node.AddVisual(host);
            drawn++;
            if (living == null || SeaOf(plan, run) is not { } sea) continue;
            TellDip(living, plan, run, sea.Top, sea.Shore);
            Node2D over = SeaSheet(plan, run, sea, texture, living);
            if (over != null) node.AddVisual(over);
        }

        // over the line: a terrace's face, tier by tier, each another stretch of its strip
        var feet = new List<Node2D>();
        var ends = new List<Node2D>();
        foreach (FaceRun run in plan.Runs)
        {
            if (run.Apron) continue;
            Texture2D texture = Load(run.Face.Texture, run.Face.Id, logTag);
            if (texture == null) continue;
            float width = (run.X1 - run.X0) * cell;
            Node2D host = Host(run, new Vector2(run.X0 * cell, run.Row0 * cell));
            int tier = Mathf.Max(1, run.Face.Rows);
            Texture2D foot = run.Face.Foot != null ? Load(run.Face.Foot, run.Face.Id, logTag) : null;
            for (int k = 0; k * tier < run.Rows; k++)
            {
                int rows = Mathf.Min(tier, run.Rows - k * tier);
                // which band of the map this tier lies in, counted up from the walking line: every stretch of one
                // band shows the same part of the strip (a band runs unbroken under a higher terrace), and each
                // band another part (tier over tier is not the same stones twice)
                int band = (plan.Line - (run.Row0 + k * tier) - 1) / tier;
                host.AddChild(new Sprite2D
                {
                    Name = k == 0 ? "Strip" : "Strip" + k,
                    Texture = texture,
                    Centered = false,
                    RegionEnabled = true,
                    RegionRect = new Rect2((run.X0 + plan.Shift + band * run.Face.TierStep) * cell, 0f, width, rows * cell),
                    TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
                    Position = new Vector2(0f, k * tier * cell),
                });
                if (foot == null) continue;
                // what grows along this tier's foot, over the seam with what it stands on
                var fringe = new Node2D { Name = "Foot_" + run.X0 + "_" + k, Position = new Vector2(run.X0 * cell, (run.Row0 + k * tier + rows) * cell) };
                fringe.SetMeta(FootMeta, run.Face.Id);
                fringe.AddChild(new Sprite2D
                {
                    Texture = foot,
                    Centered = false,
                    RegionEnabled = true,
                    RegionRect = new Rect2((run.X0 + plan.Shift + band * 5) * cell, 0f, width, foot.GetHeight()),
                    TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
                    Position = new Vector2(0f, FootSinkPx - foot.GetHeight()),
                });
                feet.Add(fringe);
            }
            node.AddVisual(host);
            drawn++;

            // its ends, where the ground beside it is lower: a piece that leans out over that ground
            if (run.Face.Ends is { Length: > 0 })
            {
                if (run.EndWest > 0) ends.Add(End(run, west: true, run.EndWest, logTag));
                if (run.EndEast > 0) ends.Add(End(run, west: false, run.EndEast, logTag));
            }
        }
        foreach (Node2D fringe in feet) node.AddVisual(fringe);
        foreach (Node2D end in ends)
            if (end != null) node.AddVisual(end);

        // The liquid before the faces. A sheet beside a pool of the map's is drawn by that pool's own picture
        // (MapObjectArt asks Current for it): one box, one surface. A sheet on its own gets its picture here.
        foreach (LiquidSheet sheet in plan.Sheets)
        {
            if (sheet.Joined || sheet.Bottom - sheet.Top <= 0.25f * cell) continue;
            var water = new Node2D { Name = "FaceLiquid_" + Mathf.RoundToInt(sheet.X0 / cell) };
            water.AddChild(new StillLiquid(sheet.Liquid,
                new Rect2(sheet.X0, sheet.Top, sheet.X1 - sheet.X0, sheet.Bottom - sheet.Top), watch: false));
            node.AddVisual(water);
        }
        return drawn;
    }

    private static Node2D Host(FaceRun run, Vector2 at)
    {
        var host = new Node2D { Name = "Face_" + run.Face.Id.Replace('.', '_') + "_" + run.X0, Position = at };
        host.SetMeta(FaceMeta, run.Face.Id);
        return host;
    }

    private static Texture2D Load(string path, string faceId, string logTag)
    {
        Texture2D texture = ResourceLoader.Load<Texture2D>(path);
        if (texture == null) GD.PushWarning($"[{logTag}] ground face '{faceId}': no picture at {path}");
        return texture;
    }

    /// <summary>A tier's end piece at its west or east end: one tier tall (less where less stands open), at the FOOT
    /// of the open end — a taller end rises straight behind it, as a wall behind its buttress — its straight side a
    /// little inside the face, the rest of it leaning out over the lower ground. The pictures are painted for a west
    /// end (straight side on the right) and mirrored for an east one; which of them stands where follows the place.</summary>
    private static Node2D End(FaceRun run, bool west, int openRows, string logTag)
    {
        float cell = MapGrid.PixelsPerCell;
        string[] pictures = run.Face.Ends;
        Texture2D texture = Load(pictures[Mathf.Abs((west ? run.X0 : run.X1) + run.Row0) % pictures.Length], run.Face.Id, logTag);
        if (texture == null) return null;
        float tall = Mathf.Min(openRows, run.Face.Rows) * cell, scale = tall / texture.GetHeight(), wide = texture.GetWidth() * scale;
        float lap = run.Face.EndLapM * cell * scale;
        float edge = (west ? run.X0 : run.X1) * cell;
        var end = new Node2D
        {
            Name = "End_" + (west ? "w" : "e") + "_" + (west ? run.X0 : run.X1),
            Position = new Vector2(west ? edge + lap - wide : edge - lap, (run.Row0 + openRows) * cell - tall),
        };
        end.SetMeta(EndMeta, run.Face.Id);
        end.AddChild(new Sprite2D { Texture = texture, Centered = false, Scale = new Vector2(scale, scale), FlipH = !west });
        return end;
    }

    /// <summary>The sea a strand goes down into: the pool that lies on the stretch's slope, under the walking line —
    /// its walls and its level, and the SHORE, where the sand reaches that level (layer px). Null: the stretch is
    /// level or no strand (`WaterFx` shore), no liquid lies on it, or its sand does not go down eastward (the
    /// effect knows a sea to the east; a beach that faced west would stay a cut, with its pool's own picture).</summary>
    public static (float X0, float X1, float Top, float Bottom, float Shore)? SeaOf(GroundFacePlan plan, FaceRun run)
    {
        if (plan == null || !run.Apron || run.TopPx == null || WaterFx.Parse(run.Face.Fx, out _) != WaterFx.Shore) return null;
        float cell = MapGrid.PixelsPerCell, line = run.Row0 * cell;
        float deepest = line;
        foreach (float top in run.TopPx) deepest = Mathf.Max(deepest, top);
        (float X0, float X1, float Top, float Bottom, float Shore)? best = null;
        foreach (var pool in plan.PoolBoxes)
        {
            if (pool.X1 <= run.X0 * cell || pool.X0 >= run.X1 * cell) continue;
            if (pool.Top < line || pool.Top >= deepest - 0.5f) continue;       // over the line, or under all of its ground
            if (best != null && best.Value.Top <= pool.Top) continue;
            // the shore: where the sand, going east, first goes under that level
            for (int i = 0; i + 1 < run.TopPx.Length; i++)
            {
                if (run.TopPx[i] > pool.Top || run.TopPx[i + 1] <= pool.Top) continue;
                float shore = (run.X0 + i + (pool.Top - run.TopPx[i]) / (run.TopPx[i + 1] - run.TopPx[i])) * cell;
                if (shore < pool.X1 - 0.5f) best = (pool.X0, pool.X1, pool.Top, pool.Bottom, shore);
                break;
            }
        }
        return best;
    }

    /// <summary>The strand's sea over the sand that has gone under it: one sheet from the shore out to the pool's
    /// east wall, from the sea's level down to the sand, the strand's own strokes in the strand's own place
    /// (`over` in the shore effect), in FRONT of the fighters — who swims there is seen through it. What stands
    /// under the sand's line is the strand itself, so the two are one sea with the sand's line showing in it.</summary>
    private static Node2D SeaSheet(GroundFacePlan plan, FaceRun run, (float X0, float X1, float Top, float Bottom, float Shore) sea,
        Texture2D texture, ShaderMaterial living)
    {
        float cell = MapGrid.PixelsPerCell, x0 = run.X0 * cell, y0 = run.Row0 * cell;
        float west = Mathf.Max(sea.Shore, sea.X0), east = Mathf.Min(sea.X1, run.X1 * cell);
        if (east - west < 0.25f * cell) return null;
        float bed(float x) => Mathf.Clamp(plan.GroundAt(x), sea.Top, sea.Bottom);
        var points = new List<Vector2> { new(west - x0, sea.Top - y0), new(east - x0, sea.Top - y0), new(east - x0, bed(east - 0.01f) - y0) };
        for (int c = Mathf.CeilToInt(east / cell) - 1; c * cell > west + 0.5f; c--)
            if (c * cell < east - 0.5f) points.Add(new Vector2(c * cell - x0, bed(c * cell) - y0));
        if (bed(west + 0.01f) > sea.Top + 0.5f) points.Add(new Vector2(west - x0, bed(west + 0.01f) - y0));      // a pool that starts past the shore
        if (points.Count < 3) return null;
        var uv = new Vector2[points.Count];
        for (int i = 0; i < uv.Length; i++) uv[i] = points[i] + new Vector2((run.X0 + plan.Shift) * cell, 0f);
        var material = (ShaderMaterial)living.Duplicate();
        material.SetShaderParameter("over", 1f);
        var host = new Node2D { Name = "FaceSea_" + run.X0, Position = new Vector2(x0, y0), ZIndex = LiquidView.ZOrder };
        host.SetMeta(SeaMeta, run.Face.Id);
        host.AddChild(new Polygon2D
        {
            Name = "Sheet",
            Texture = texture,
            Polygon = points.ToArray(),
            UV = uv,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
            Material = material,
            // Its strip is the effect's input, not a picture to show: the effect draws the sea whatever this
            // says, and anything that swaps the material for a whole-map look (the VOID, `MapVisualBuilder.Restyle`)
            // then draws nothing here — not a slab of sand in front of the swimmers.
            SelfModulate = new Color(1f, 1f, 1f, 0f),
        });
        return host;
    }

    /// <summary>Tells a strand how its ground goes down into the sea (`WaterFx` shore): the line of the sand along
    /// the strip as up to four points (`dip_x` metres along the strip, `dip_y` metres under the walking line), how
    /// far under the walking line the sea's level is (`sea_m`) and where the sand reaches it (`shore_x`) — so the
    /// wave's edge sweeps up to meet the shore where the sand goes under, and the sand shows through the water
    /// along its own line.</summary>
    private static void TellDip(ShaderMaterial living, GroundFacePlan plan, FaceRun run, float seaTop, float shore)
    {
        float cell = MapGrid.PixelsPerCell, line = run.Row0 * cell;
        // the points where the sand's line turns
        var knots = new List<int>();
        for (int i = 0; i < run.TopPx.Length; i++)
        {
            float before = i > 0 ? run.TopPx[i] - run.TopPx[i - 1] : 0f, after = i + 1 < run.TopPx.Length ? run.TopPx[i + 1] - run.TopPx[i] : 0f;
            if (Mathf.Abs(after - before) > 0.75f) knots.Add(i);
        }
        if (knots.Count < 2) return;
        while (knots.Count > 4) knots.RemoveAt(knots.Count / 2);        // more turns than the effect follows: the ends matter most
        var xs = new float[4];
        var ys = new float[4];
        for (int i = 0; i < 4; i++)
        {
            int k = knots[Mathf.Min(i, knots.Count - 1)];
            xs[i] = run.X0 + k + plan.Shift + (i >= knots.Count ? (i - knots.Count + 1) * 0.01f : 0f);     // in the strip's own metres
            ys[i] = (run.TopPx[k] - line) / cell;
        }
        living.SetShaderParameter("dip_x", new Vector4(xs[0], xs[1], xs[2], xs[3]));
        living.SetShaderParameter("dip_y", new Vector4(ys[0], ys[1], ys[2], ys[3]));
        living.SetShaderParameter("sea_m", (seaTop - line) / cell);
        living.SetShaderParameter("shore_x", shore / cell + plan.Shift);
    }

    /// <summary>Meta on a face's node: its face id (the checks find the faces by it); on a foot strip; on an end; on
    /// the sea a strand lays over its sunken sand.</summary>
    public const string FaceMeta = "ground_face", FootMeta = "ground_face_foot", EndMeta = "ground_face_end", SeaMeta = "ground_face_sea";

    /// <summary>The plan of the layer whose objects are being built (set by <see cref="MapVisualBuilder"/> around
    /// them): a pool's picture asks it for the ground it lies on and the sheets it takes in. Null outside that.</summary>
    public static GroundFacePlan Current { get; set; }

    /// <summary>Lets a pool's picture take in the sheets joined to it (<see cref="LiquidSheet.Joined"/>):
    /// <paramref name="box"/> is the pool's box in the node's space, <paramref name="at"/> the node's place in the
    /// layer. A sheet reaches a hair into the pool, so the two boxes are one body with no seam.</summary>
    public static void Join(StillLiquid pool, string liquid, Rect2 box, Vector2 at)
    {
        if (Current == null || pool == null) return;
        foreach (LiquidSheet sheet in Current.SheetsOf(liquid, box.Position.X + at.X, box.End.X + at.X))
        {
            const float lap = 3f;
            float x0 = sheet.X0 - lap, x1 = sheet.X1 + lap;
            pool.Also(new Rect2(x0 - at.X, sheet.Top - at.Y, x1 - x0, sheet.Bottom - sheet.Top));
        }
    }

    /// <summary>Shapes a pool's picture to the ground it lies on (Liquids.gdd §8.4): from its level down to the
    /// ground under it, column by column — a sea over a sloping beach thins to nothing at the shore, and a stepped
    /// bed is not painted over. <paramref name="box"/> is the pool's box in the node's space, <paramref name="at"/>
    /// the node's place in the layer. Without a plan, or where no ground stands under it, the box is the picture.</summary>
    public static void Bed(StillLiquid pool, Rect2 box, Vector2 at)
    {
        if (Current == null || pool == null) return;
        float cell = MapGrid.PixelsPerCell;
        float level = box.Position.Y + at.Y, floor = box.End.Y + at.Y, x0 = box.Position.X + at.X, x1 = box.End.X + at.X;
        // a pool on a strand's slope is the strand's open sea: the strand draws it (Build laid its sheet), the pool
        // keeps its surface — whatever becomes of its shape below
        foreach (FaceRun run in Current.Runs)
            if (SeaOf(Current, run) is { } sea && Mathf.Abs(sea.Top - level) < 1f && Mathf.Abs(sea.X0 - x0) < 1f && Mathf.Abs(sea.X1 - x1) < 1f)
            {
                pool.Open();
                break;
            }
        var parts = new List<(float X0, float X1, float BedWest, float BedEast)>();
        float from = x0;
        while (from < x1 - 0.5f)
        {
            float to = Mathf.Min(x1, (Mathf.Floor(from / cell + 1e-3f) + 1f) * cell);
            float west = Mathf.Min(Current.GroundAt(from + 0.01f), floor), east = Mathf.Min(Current.GroundAt(to - 0.01f), floor);
            if (west > level + 0.5f || east > level + 0.5f)
            {
                west = Mathf.Max(west, level);
                east = Mathf.Max(east, level);
                if (parts.Count > 0)
                {
                    // one more column of the same straight bed joins the part before it
                    var (px0, px1, pw, pe) = parts[^1];
                    float slope = (pe - pw) / Mathf.Max(px1 - px0, 1f), here = (east - west) / Mathf.Max(to - from, 1f);
                    if (Mathf.Abs(px1 - from) < 0.5f && Mathf.Abs(pe - west) < 0.5f && Mathf.Abs(slope - here) < 0.01f)
                    {
                        parts[^1] = (px0, to, pw, east);
                        from = to;
                        continue;
                    }
                }
                parts.Add((from, to, west, east));
            }
            from = to;
        }
        if (parts.Count == 0 || parts.Count > LiquidSurface.MaxPools - 4) return;    // nothing under it, or too broken a bed: the box
        pool.Shape(parts.ConvertAll(p => (p.X0 - at.X, p.X1 - at.X, p.BedWest - at.Y, p.BedEast - at.Y)));
    }
}
