namespace Fableland.MapCreation.Runtime;

using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// Builds a map's artwork — every layer, back to front — for anything that PLAYS a map:
/// the editor's Playtest and the combat arena. One builder means one look: before v0.10.6
/// the two each had a private `CreateTileVisual`, neither consulted a ground atlas, and
/// only the Playtest applied parallax, so a realm's layered terrain and far scenery would
/// have appeared in neither the same way as in the editor nor the same way as each other.
///
/// Contracts it holds for callers:
///   • which art a tile shows comes only from <see cref="TileVisualResolver"/> (play view);
///   • a prop sprite is trimmed to its used rect, aspect-fitted in its footprint and
///     anchored bottom-centre — the same rule the editor canvas draws by, so transparent
///     export padding can never float a prop above its footprint floor;
///   • where that footprint sits comes only from <see cref="TilePlacement"/> (anchor cell
///     plus sub-cell nudge), the same answer the collision and marker builders use;
///   • Closeview layers draw ABOVE every actor (<see cref="CloseviewZIndex"/>): that is the
///     "hide behind" in MapCreation.gdd §1, and is what lets a foreground haze or leaf
///     fringe sit over the fight.
/// </summary>
public static class MapVisualBuilder
{
    /// <summary>Above players, foes, projectiles and pickups (all default z 0), below the
    /// HUD (a separate CanvasLayer).</summary>
    public const int CloseviewZIndex = 20;

    /// <summary>Group on every hazard tile's art node. A hazard's sprite is its warning, so
    /// anything that restyles a map's art as a whole (<see cref="Restyle"/>) leaves it alone.</summary>
    public const string HazardArtGroup = "map_hazard_art";

    private static readonly Dictionary<string, Rect2> UsedRectCache = new();

    /// <summary>Adds one <see cref="MapParallaxLayer"/> per map layer under
    /// <paramref name="parent"/> and returns them so the caller can anchor the parallax.</summary>
    public static List<MapParallaxLayer> Build(MapDocument document, Node2D parent, string logTag, MapObjectMotion motion = null)
    {
        var layers = new List<MapParallaxLayer>();
        if (document?.Layers == null || parent == null) return layers;

        foreach (MapLayerData layer in document.Layers)
        {
            if (layer == null) continue;

            var node = new MapParallaxLayer(layer) { Modulate = LayerModulate(layer) };
            if (layer.Role == MapLayerData.RoleCloseview) node.ZIndex = CloseviewZIndex;
            parent.AddChild(node);
            layers.Add(node);
            if (layer.Tiles == null)
            {
                MapObjectArt.AddLayerObjects(layer, node, logTag, motion);
                continue;
            }

            LayerOccupancy occupancy = LayerOccupancy.Build(layer, Lookup);
            // MapCreation.gdd §1.3: under the walking line the battlefield's ground shows its face, not its fill
            GroundFacePlan faces = layer.Role == MapLayerData.RoleBattlefield ? GroundFace.Plan(document, layer) : null;
            foreach (PlacedTile tile in layer.Tiles)
            {
                if (tile == null) continue;
                if (!TileRegistry.TryGet(tile.DefId, out TileDef def))
                {
                    GD.PushWarning($"[{logTag}] skipped unknown tile '{tile.DefId}'.");
                    continue;
                }
                // Rule zones are generation markers and spawn/goal tiles are gameplay markers:
                // both are editor-only quads with nothing to show in play.
                if (def.Category == TileCategory.Rule || IsRuntimeMarker(def.Category)) continue;
                Node2D visual = CreateTileVisual(tile, def, occupancy, layer.GridW, layer.GridH, faces);
                if (visual == null) continue;   // its art is part of a neighbour's piece (a whole atlas cell), or a face's
                // Marked before it is added: a looping layer duplicates it, group and all.
                if (def.Category == TileCategory.Hazard) visual.AddToGroup(HazardArtGroup);
                node.AddVisual(visual);
            }
            GroundFace.Build(faces, node, logTag);      // after the tiles, before the objects: behind every actor
            // MapObjects.gdd §5: a layer's objects draw after its tiles, in list order; moving ones
            // are posed by the map's motion (§7) when the caller plays the map.
            GroundFace.Current = faces;                 // a pool's picture takes in the water before the faces beside it
            try { MapObjectArt.AddLayerObjects(layer, node, logTag, motion); }
            finally { GroundFace.Current = null; }
        }
        return layers;
    }

    /// <summary>
    /// Gives every piece of a built map's art one material — scenery, ground, platforms, soft
    /// volumes, on every layer, far and near — and leaves hazard art as it was painted
    /// (<see cref="HazardArtGroup"/>). Returns how many pieces it restyled. Used for zone 6's
    /// VOID treatment; the material is shared, so the pieces still batch.
    /// </summary>
    public static int Restyle(IEnumerable<MapParallaxLayer> layers, Material material)
    {
        int restyled = 0;
        if (layers == null) return restyled;
        foreach (MapParallaxLayer layer in layers)
            if (layer != null && GodotObject.IsInstanceValid(layer)) restyled += RestyleUnder(layer, material);
        return restyled;
    }

    private static int RestyleUnder(Node node, Material material)
    {
        if (node.IsInGroup(HazardArtGroup)) return 0;
        int restyled = 0;
        if (node is Sprite2D or Polygon2D)
        {
            ((CanvasItem)node).Material = material;
            restyled++;
        }
        foreach (Node child in node.GetChildren()) restyled += RestyleUnder(child, material);
        return restyled;
    }

    public static bool IsRuntimeMarker(TileCategory category) =>
        category == TileCategory.EnemySpawn || category == TileCategory.Respawn ||
        category == TileCategory.LevelGoal || category == TileCategory.Character;

    /// <summary>One placed tile's art, positioned at its authored cell plus its sub-cell
    /// nudge (GDD §2.3). Autotile neighbours are still probed by anchor cell: terrain is
    /// never nudged, and a nudged prop has no connected look to break.
    ///
    /// Returns null for a terrain cell whose art another cell draws: where an atlas cell
    /// spans several map cells (<see cref="TileProps.AutotileSpan"/>) and all of them show
    /// their own part of the same atlas cell, the block's first cell draws that atlas cell
    /// whole and the others draw nothing — one piece, no seam inside it, and the node count
    /// a 2 m map always had.</summary>
    public static Node2D CreateTileVisual(PlacedTile tile, TileDef def, LayerOccupancy occupancy,
        int gridW, int gridH, GroundFacePlan faces = null)
    {
        // a ground cell under a face draws nothing of its own (§1.3)
        if (faces != null && def.Category == TileCategory.Ground && faces.Hides(tile.X, tile.Y)) return null;
        float cell = MapGrid.PixelsPerCell;
        Vector2 footprint = new(def.FootprintW * cell, def.FootprintH * cell);

        int span = TileVisualResolver.SpanOf(def);
        TileVisual VisualAt(int x, int y) => TileVisualResolver.Resolve(def, x, y,
            (dx, dy) => AutotileProbe.SameGroup(occupancy, gridW, gridH, x + dx, y + dy, def.AutotileGroup, Lookup, span),
            authoringView: false);
        TileVisual visual = VisualAt(tile.X, tile.Y);

        bool wholeBlock = visual.HasRegion && visual.Span > 1 && IsWholeBlock(tile, def, occupancy, visual, VisualAt)
            && !AnyHidden(faces, tile, visual);     // a block a face cuts into is drawn cell by cell
        if (wholeBlock)
        {
            if (visual.SubCol != 0 || visual.SubRow != 0) return null;
            footprint *= visual.Span;
        }

        (float originX, float originY) = TilePlacement.Origin(tile, def);
        var host = new Node2D
        {
            Name = def.Id.Replace('.', '_'),
            Position = new Vector2(originX, originY),
        };

        string texturePath = visual.TexturePath;
        Texture2D texture = LoadTexture(texturePath);
        bool region = visual.HasRegion;
        if (texture == null && region)
        {
            // The atlas failed to load: fall back to the kind's plain swatch rather than a quad.
            texturePath = def.SpriteSlot;
            texture = LoadTexture(texturePath);
            region = false;
        }
        if (texture == null)
        {
            host.AddChild(new Polygon2D
            {
                Polygon = new[] { Vector2.Zero, new Vector2(footprint.X, 0f), footprint, new Vector2(0f, footprint.Y) },
                Color = ColorFromHex(def.EditorColor, Colors.Magenta),
            });
            return host;
        }

        Rect2 source;
        if (region)
        {
            Vector2 size = texture.GetSize();
            visual.Region(size.X, size.Y, wholeBlock, out float rx, out float ry, out float rw, out float rh);
            source = new Rect2(rx, ry, rw, rh);
        }
        else if (def.SpriteFillFootprint)
        {
            source = new Rect2(Vector2.Zero, texture.GetSize());    // a fill is the whole texture
        }
        else
        {
            source = UsedRectOf(texturePath, texture);
        }
        if (source.Size.X <= 0f || source.Size.Y <= 0f) source = new Rect2(Vector2.Zero, Vector2.One);

        Vector2 drawSize = def.SpriteFillFootprint
            ? footprint
            : source.Size * Mathf.Min(footprint.X / source.Size.X, footprint.Y / source.Size.Y);

        var sprite = new Sprite2D
        {
            Texture = texture,
            Centered = false,
            RegionEnabled = true,
            RegionRect = source,
            // Keep bilinear sampling inside the chosen atlas cell: its neighbours in the
            // sheet are other variants, not the tile's real neighbours on the map.
            RegionFilterClipEnabled = region,
            FlipH = tile.FlipX,
            Position = new Vector2((footprint.X - drawSize.X) * 0.5f, footprint.Y - drawSize.Y),
            Scale = drawSize / source.Size,
        };
        host.AddChild(sprite);
        WaterFx.Apply(sprite, def, tile);    // living water, when the kind asks for it
        return host;
    }

    /// <summary>True when this cell and the others of its atlas-cell block — located from
    /// the part this cell draws — are all the same kind, unflipped, and each draws its own
    /// part of one and the same atlas cell.</summary>
    private static bool IsWholeBlock(PlacedTile tile, TileDef def, LayerOccupancy occupancy, TileVisual visual,
        System.Func<int, int, TileVisual> visualAt)
    {
        if (tile.FlipX || def.FootprintW != 1 || def.FootprintH != 1) return false;
        int left = tile.X - visual.SubCol, top = tile.Y - visual.SubRow;
        for (int subRow = 0; subRow < visual.Span; subRow++)
        for (int subCol = 0; subCol < visual.Span; subCol++)
        {
            int x = left + subCol, y = top + subRow;
            if (x == tile.X && y == tile.Y) continue;
            PlacedTile other = occupancy?.TileAt(x, y);
            if (other == null || other.FlipX || other.DefId != tile.DefId || other.X != x || other.Y != y) return false;
            TileVisual there = visualAt(x, y);
            if (!there.HasRegion || there.TexturePath != visual.TexturePath || there.Col != visual.Col ||
                there.Row != visual.Row || there.SubCol != subCol || there.SubRow != subRow)
                return false;
        }
        return true;
    }

    /// <summary>True when a face hides any cell of the atlas-cell block this cell belongs to.</summary>
    private static bool AnyHidden(GroundFacePlan faces, PlacedTile tile, TileVisual visual)
    {
        if (faces == null || faces.IsEmpty) return false;
        int left = tile.X - visual.SubCol, top = tile.Y - visual.SubRow;
        for (int subRow = 0; subRow < visual.Span; subRow++)
        for (int subCol = 0; subCol < visual.Span; subCol++)
            if (faces.Hides(left + subCol, top + subRow)) return true;
        return false;
    }

    private static TileDef Lookup(string id) => TileRegistry.TryGet(id, out TileDef def) ? def : null;

    private static Texture2D LoadTexture(string path) =>
        string.IsNullOrWhiteSpace(path) ? null : ResourceLoader.Load<Texture2D>(path);

    /// <summary>The texture's non-transparent bounds (cached per path). Reading the image is
    /// a one-off cost per texture; a headless run has no image data, where the full rect is
    /// the right answer anyway.</summary>
    private static Rect2 UsedRectOf(string path, Texture2D texture)
    {
        Rect2 full = new(Vector2.Zero, texture.GetSize());
        if (string.IsNullOrEmpty(path)) return full;
        if (UsedRectCache.TryGetValue(path, out Rect2 cached)) return cached;

        Rect2 used = full;
        Image image = texture.GetImage();
        if (image != null && !image.IsEmpty())
        {
            Rect2I rect = image.GetUsedRect();
            if (rect.Size.X > 0 && rect.Size.Y > 0) used = new Rect2(rect.Position, rect.Size);
        }
        UsedRectCache[path] = used;
        return used;
    }

    private static Color LayerModulate(MapLayerData layer)
    {
        Color tint = ColorFromHex(layer.Tint, Colors.White);
        tint.A *= Mathf.Clamp(layer.Opacity, 0f, 1f);
        return tint;
    }

    private static Color ColorFromHex(string hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        string value = hex.Trim().TrimStart('#');
        if (value.Length != 6 && value.Length != 8) return fallback;
        foreach (char c in value)
            if (!System.Uri.IsHexDigit(c)) return fallback;
        return new Color(value);
    }
}
