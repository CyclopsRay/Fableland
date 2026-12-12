namespace Fableland.MapCreation.Runtime;

using Godot;
using Fableland.MapCreation.Data;
using Fableland.Presentation.Liquids;

/// <summary>
/// Draws a battlefield's ground faces (MapCreation.gdd §1.3): under the walking line the ground is shown from the
/// front — the strand with its wave, the quay's stones over the harbour's water, a bridge's arches, a terrace's
/// wall, the meadow — instead of the flat cut of its fill. Where they lie is <see cref="GroundFacePlan"/>'s answer,
/// read from the map: solid ground only, so a face can never stand before a body, and wherever a body CAN go
/// under the line (a sea, a canal) the map keeps its cut-away view.
///
/// Each stretch is one sprite: a region of the face's strip, repeating sideways from the map's west edge (and, for
/// a tier, downwards), added after the layer's tiles and before its objects — behind every actor. A face with a
/// liquid lays that liquid at rest before it, at the level of the map's own pool, so one sheet of water runs across
/// the cut and the front.
/// </summary>
public static class GroundFace
{
    public static GroundFacePlan Plan(MapDocument document, MapLayerData layer) =>
        GroundFacePlan.For(document, layer, id => TileRegistry.TryGet(id, out TileDef def) ? def : null);

    /// <summary>Adds the plan's pictures to the layer's node; returns how many stretches it drew.</summary>
    public static int Build(GroundFacePlan plan, MapParallaxLayer node, string logTag)
    {
        if (plan == null || node == null) return 0;
        float cell = MapGrid.PixelsPerCell;
        int drawn = 0;
        foreach (FaceRun run in plan.Runs)
        {
            Texture2D texture = ResourceLoader.Load<Texture2D>(run.Face.Texture);
            if (texture == null)
            {
                GD.PushWarning($"[{logTag}] ground face '{run.Face.Id}': no picture at {run.Face.Texture}");
                continue;
            }
            float width = (run.X1 - run.X0) * cell;
            var host = new Node2D
            {
                Name = "Face_" + run.Face.Id.Replace('.', '_') + "_" + run.X0,
                Position = new Vector2(run.X0 * cell, run.Row0 * cell),
            };
            host.SetMeta(FaceMeta, run.Face.Id);
            var sprite = new Sprite2D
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
            host.AddChild(sprite);
            WaterFx.ApplySpec(sprite, run.Face.Fx, texture.GetSize() / cell);

            node.AddVisual(host);
            drawn++;
        }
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

    /// <summary>The plan of the layer whose objects are being built (set by <see cref="MapVisualBuilder"/> around
    /// them): a pool's picture asks it for the sheets it takes in. Null outside that.</summary>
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

    /// <summary>Meta on a face's node: its face id (the checks find the faces by it).</summary>
    public const string FaceMeta = "ground_face";
}
