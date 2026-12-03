namespace Fableland.MapCreation.Editor;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Editor.Tools;

/// <summary>
/// GDD §7.6 — the dedicated world-draw child. ALL world content (grid, tiles, ghosts,
/// sketchlines, effect areas, preview, selection, hover cell) is drawn HERE, never in
/// the editor root's own `_Draw`: a Godot node's own `_Draw` renders BEHIND its
/// children, so the old v0.5.x editor's opaque background child occluded its whole
/// canvas. `MapEditor` keeps `_Draw` empty/absent and relies entirely on this control,
/// placed above the canvas backdrop and below the UI panels (GDD §11.3).
///
/// Manual screen-space pan/zoom, NO `Camera2D` — mirrors the overworld map pattern
/// (KNOWLEDGE v0.3.3): `_pan` (screen-space offset) + `_zoom` (scalar), so UI panels
/// stay static while only this control's drawn content moves.
/// </summary>
public partial class GridView : Control
{
    public EditorState State;

    /// <summary>null = cursor is outside the current layer's grid.</summary>
    public event Action<Vector2I?> CursorCellChanged;

    /// <summary>Pan or zoom changed — `MapEditor` refreshes the zoom % label.</summary>
    public event Action ViewChanged;

    // MC4 plumbing: routed by MapEditor to the active tool (looked up fresh each event).
    public event Action<Vector2I, InputEventMouseButton> CellPressed;
    public event Action<Vector2I> CellDragged;
    public event Action<Vector2I> CellReleased;

    /// <summary>MC4 — MapEditor assigns this once; called every `_Draw` to fetch the
    /// active tool's (or paste-mode's) ghost, if any. Null return = nothing drawn.</summary>
    public Func<GhostInfo> GhostProvider;

    /// <summary>The cell the mouse is currently hovering, or null if outside the
    /// current layer's grid — tools read this directly (via their `View` reference)
    /// to build a live cursor-following ghost without MapEditor relaying motion
    /// events separately.</summary>
    public Vector2I? HoverCell => _lastCursorCell;

    private Vector2 _pan = Vector2.Zero;
    // The canvas opens at the game's own view: a metre is 32 design pixels (Units.ViewZoom).
    private float _zoom = Units.ViewZoom;
    public float Zoom => _zoom;

    private const float ZoomMin = 0.125f;
    private const float ZoomMax = 4.0f;
    private const float ZoomFactor = 1.1f;

    private Vector2I? _lastCursorCell;
    private Vector2I? _lastValidStrokeCell;

    private bool _leftDown;
    private bool _mousePanning;
    private bool _spacePanning;

    /// <summary>True while either middle-drag or Space+left-drag panning is active. No
    /// cell events (`CellPressed`/`CellDragged`/`CellReleased`/`CursorCellChanged`) fire
    /// while this is true.</summary>
    public bool IsPanning { get; private set; }

    private static readonly Color MagentaFallback = new(1f, 0f, 1f);
    private sealed class SpriteTexture
    {
        public Texture2D Texture;
        public Rect2 SourceRect;
    }

    private readonly Dictionary<string, SpriteTexture> _textureCache = new();

    public override void _Ready()
    {
        // Must receive GUI input directly; UI panels are siblings drawn ABOVE this
        // control and get first crack at clicks that land on them.
        MouseFilter = Control.MouseFilterEnum.Stop;
    }

    // ------------------------------------------------------------ transform

    public Vector2 WorldToScreen(Vector2 worldPx) => worldPx * _zoom + _pan;
    public Vector2 ScreenToWorld(Vector2 screenPx) => (screenPx - _pan) / _zoom;

    /// <summary>Cell under a screen-space point, or null if it falls outside the
    /// CURRENT layer's grid (there is no "current layer" without a document either).</summary>
    public Vector2I? CellAtScreen(Vector2 screenPos)
    {
        var layer = State?.CurrentLayer;
        if (layer == null) return null;

        Vector2 world = ScreenToWorld(screenPos);
        int cx = Mathf.FloorToInt(world.X / MapGrid.PixelsPerCell);
        int cy = Mathf.FloorToInt(world.Y / MapGrid.PixelsPerCell);

        if (cx < 0 || cy < 0 || cx >= layer.GridW || cy >= layer.GridH) return null;
        return new Vector2I(cx, cy);
    }

    /// <summary>×1.1 step toward the view center, clamped 0.25×-4.0× (the `+`/`-` shortcuts).</summary>
    public void ZoomStep(int dir)
    {
        Vector2 center = Size / 2f;
        ApplyZoom(dir > 0 ? _zoom * ZoomFactor : _zoom / ZoomFactor, center);
    }

    /// <summary>Resets to 100%, keeping the current view center fixed (the `0` shortcut).</summary>
    public void ZoomReset()
    {
        Vector2 center = Size / 2f;
        Vector2 worldAtCenter = ScreenToWorld(center);
        _zoom = Units.ViewZoom;
        _pan = center - worldAtCenter * _zoom;
        ViewChanged?.Invoke();
        QueueRedraw();
    }

    private void ApplyZoom(float newZoom, Vector2 screenAnchor)
    {
        newZoom = Mathf.Clamp(newZoom, ZoomMin, ZoomMax);
        if (Mathf.IsEqualApprox(newZoom, _zoom)) return;

        // Keep the world point under `screenAnchor` fixed on screen.
        Vector2 worldUnderAnchor = ScreenToWorld(screenAnchor);
        _zoom = newZoom;
        _pan = screenAnchor - worldUnderAnchor * _zoom;
        ViewChanged?.Invoke();
        QueueRedraw();
    }

    // ------------------------------------------------------------ input

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            HandleMouseButton(mb);
            return;
        }

        if (@event is InputEventMouseMotion mm)
        {
            HandleMouseMotion(mm);
            return;
        }

        if (@event is InputEventPanGesture pan)
        {
            HandlePanGesture(pan);
        }
    }

    /// <summary>Bug-fix (user report) — Mac trackpad two-finger swipe up/down: Godot
    /// surfaces this as `InputEventPanGesture` (never `InputEventMouseButton` wheel
    /// events), so without this handler a trackpad swipe did nothing at all. Only the
    /// vertical component drives zoom (horizontal swipe is left alone — no trackpad-pan
    /// feature was requested); `PanZoomSensitivity` converts the gesture's pixel-ish
    /// delta into the same ZoomFactor-per-step curve the wheel/keys already use, so all
    /// three input paths feel consistent.</summary>
    private const float PanZoomSensitivity = 0.02f;

    private void HandlePanGesture(InputEventPanGesture pan)
    {
        float steps = -pan.Delta.Y * PanZoomSensitivity;
        if (Mathf.IsZeroApprox(steps)) return;

        ApplyZoom(_zoom * Mathf.Pow(ZoomFactor, steps), pan.Position);
        AcceptEvent();
    }

    private void HandleMouseButton(InputEventMouseButton mb)
    {
        _lastMouse = mb.Position;
        if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
        {
            ApplyZoom(_zoom * ZoomFactor, mb.Position);
            AcceptEvent();
            return;
        }

        if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
        {
            ApplyZoom(_zoom / ZoomFactor, mb.Position);
            AcceptEvent();
            return;
        }

        if (mb.ButtonIndex == MouseButton.Middle)
        {
            _mousePanning = mb.Pressed;
            RefreshPanning();
            AcceptEvent();
            return;
        }

        if (mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                _leftDown = true;
                RefreshPanning();
                if (IsPanning) { AcceptEvent(); return; }

                var cell = CellAtScreen(mb.Position);
                if (cell.HasValue)
                {
                    _lastValidStrokeCell = cell;
                    CellPressed?.Invoke(cell.Value, mb);
                }
            }
            else
            {
                bool wasPanning = IsPanning;
                _leftDown = false;
                RefreshPanning();

                if (!wasPanning)
                {
                    // Emit even if the cursor has left the grid, using the last valid
                    // cell, so strokes always close (GDD §7.2/§7.7 stroke = one command).
                    var cell = CellAtScreen(mb.Position) ?? _lastValidStrokeCell;
                    if (cell.HasValue) CellReleased?.Invoke(cell.Value);
                }
                _lastValidStrokeCell = null;
            }
            AcceptEvent();
        }
    }

    private void HandleMouseMotion(InputEventMouseMotion mm)
    {
        _lastMouse = mm.Position;
        RefreshPanning();

        if (IsPanning)
        {
            _pan += mm.Relative;
            ViewChanged?.Invoke();
            QueueRedraw();
            AcceptEvent();
            return;
        }

        var cell = CellAtScreen(mm.Position);
        if (cell != _lastCursorCell)
        {
            _lastCursorCell = cell;
            CursorCellChanged?.Invoke(cell);
            QueueRedraw(); // hover-cell outline moved
        }

        if (_leftDown && cell.HasValue)
        {
            _lastValidStrokeCell = cell;
            CellDragged?.Invoke(cell.Value);
        }

        AcceptEvent();
    }

    private void RefreshPanning()
    {
        _spacePanning = Input.IsActionPressed("mapedit_pan");
        IsPanning = _mousePanning || (_leftDown && _spacePanning);
    }

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        var doc = State?.Document;
        if (doc?.Layers == null) return;

        // In-editor, every layer draws aligned at world origin — parallax, autoscroll,
        // and sway are RUNTIME-only visuals (GDD §1.2/§4); the authoring view
        // deliberately ignores them so tiles stay where the designer clicked them.
        for (int i = 0; i < doc.Layers.Count; i++)
        {
            var layer = doc.Layers[i];
            if (layer == null) continue;
            DrawLayerTiles(i, layer);
            DrawLayerObjects(i, layer);   // MapObjects.gdd §10: a layer's objects after its tiles
        }

        var currentLayer = State.CurrentLayer;
        (int vx0, int vy0, int vx1, int vy1) visible = default;
        if (currentLayer != null)
        {
            visible = VisibleCellRange(currentLayer);
            var occ = State.OccupancyOf(State.CurrentLayerIndex);
            DrawSketchline(occ, State.AccentOf(State.CurrentLayerIndex), visible);
            DrawNudgeTethers(currentLayer, State.AccentOf(State.CurrentLayerIndex), visible);

            if (State.ShowEffectAreas)
            {
                DrawEffectAreas(currentLayer, visible);
                DrawObjectOverlays(currentLayer);
            }
        }

        DrawPreview();
        DrawSelection();
        DrawObjectSelection(currentLayer);
        DrawObjectGhost(currentLayer);
        DrawGhost(); // GDD §7.2 tool ghosts — above selection, below grid lines (brief §C)

        if (currentLayer != null)
        {
            if (State.ShowGrid) DrawGrid(currentLayer, visible);
            if (_lastCursorCell.HasValue)
                DrawHoverCell(_lastCursorCell.Value, State.AccentOf(State.CurrentLayerIndex));
        }
    }

    /// <summary>Visible world-cell range for `layer`, clamped to its own grid — grid
    /// lines and effect-area/selection sweeps use this so a zoomed-out 512-wide map
    /// never issues an off-screen draw call (GDD §7.5).</summary>
    private (int x0, int y0, int x1, int y1) VisibleCellRange(MapLayerData layer)
    {
        Vector2 topLeftWorld = ScreenToWorld(Vector2.Zero);
        Vector2 bottomRightWorld = ScreenToWorld(Size);
        float cell = MapGrid.PixelsPerCell;

        int x0 = Mathf.Clamp(Mathf.FloorToInt(topLeftWorld.X / cell) - 1, 0, layer.GridW);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(topLeftWorld.Y / cell) - 1, 0, layer.GridH);
        int x1 = Mathf.Clamp(Mathf.CeilToInt(bottomRightWorld.X / cell) + 1, 0, layer.GridW);
        int y1 = Mathf.Clamp(Mathf.CeilToInt(bottomRightWorld.Y / cell) + 1, 0, layer.GridH);

        return (x0, y0, x1, y1);
    }

    private void DrawLayerTiles(int layerIndex, MapLayerData layer)
    {
        if (layer.Tiles == null) return;

        var (vx0, vy0, vx1, vy1) = VisibleCellRange(layer);
        bool isCurrent = layerIndex == (State?.CurrentLayerIndex ?? -1);
        float layerAlphaMul = layer.Opacity * (isCurrent ? 1f : 0.35f); // never 0 (GDD §7.4)
        Color? tint = string.IsNullOrEmpty(layer.Tint) ? null : ColorFromHex(layer.Tint, Colors.White);

        foreach (var tile in layer.Tiles)
        {
            TileRegistry.TryGet(tile.DefId, out var def); // def may stay null: unknown id -> magenta 1x1
            int fw = def?.FootprintW ?? 1;
            int fh = def?.FootprintH ?? 1;

            // Culled by anchor cells: VisibleCellRange pads a cell on every side, and a
            // sub-cell nudge is always less than one cell.
            if (tile.X + fw <= vx0 || tile.X >= vx1 || tile.Y + fh <= vy0 || tile.Y >= vy1)
                continue;

            Color baseColor = def != null ? ColorFromHex(def.EditorColor) : MagentaFallback;
            bool hatched = def != null && def.Category == TileCategory.Rule;
            SpriteTexture texture = ResolveTexture(layerIndex, tile, def);

            DrawTileQuad(TileOrigin(tile, def), fw, fh, baseColor, layerAlphaMul, tint, hatched,
                texture, def?.SpriteFillFootprint ?? false, tile.FlipX);
        }
    }

    /// <summary>A placed tile's footprint corner in world pixels: its anchor cell plus its
    /// sub-cell nudge (GDD §2.3). Every tile-shaped thing this view draws — art, effect area,
    /// selection — starts here, and it is the same <see cref="TilePlacement"/> answer the
    /// Playtest and the arena build from.</summary>
    private static Vector2 TileOrigin(PlacedTile tile, TileDef def)
    {
        (float x, float y) = TilePlacement.Origin(tile, def);
        return new Vector2(x, y);
    }

    /// <summary>The texture (and, for atlas-backed terrain, the one atlas cell) a placed tile
    /// draws with on the editor canvas. Which art that is comes from
    /// <see cref="TileVisualResolver"/> — the same class the Playtest and the combat arena
    /// ask — so this method only turns its answer into pixels. Null = flat color quad.</summary>
    private SpriteTexture ResolveTexture(int layerIndex, PlacedTile tile, TileDef def)
    {
        if (def == null) return null;

        int span = TileVisualResolver.SpanOf(def);
        TileVisual visual = TileVisualResolver.Resolve(def, tile.X, tile.Y,
            (dx, dy) => NeighborSharesGroup(layerIndex, tile.X + dx, tile.Y + dy, def.AutotileGroup, span),
            authoringView: true);

        SpriteTexture texture = TextureFor(visual.TexturePath);
        if (!visual.HasRegion) return texture;

        // Atlas missing on disk: degrade to the kind's plain swatch instead of a wrong region.
        if (texture?.Texture == null) return TextureFor(def.SpriteSlot);

        // The part of the sheet is DERIVED from the sheet's size (never a typed pixel rect),
        // so an atlas can be re-exported at another resolution without touching code.
        Vector2 texSize = texture.Texture.GetSize();
        visual.Region(texSize.X, texSize.Y, wholeAtlasCell: false, out float rx, out float ry, out float rw, out float rh);
        return new SpriteTexture
        {
            Texture = texture.Texture,
            SourceRect = new Rect2(rx, ry, rw, rh),
        };
    }

    /// <summary>Whether the cell at (x, y) on `layerIndex` holds a tile whose def shares
    /// `autotileGroup`. Delegates to <see cref="AutotileProbe"/> — the same neighbour and
    /// map-edge rule the play view uses — and only tests each placed tile's anchor cell, which
    /// is exact while every AutotileGroup-tagged def is 1x1 (TileRegistry.Validate enforces
    /// that for strip atlases).</summary>
    private bool NeighborSharesGroup(int layerIndex, int x, int y, string autotileGroup, int span = 1)
    {
        var layers = State?.Document?.Layers;
        if (layers == null || layerIndex < 0 || layerIndex >= layers.Count || layers[layerIndex] == null) return false;
        return AutotileProbe.SameGroup(State.OccupancyOf(layerIndex), layers[layerIndex].GridW, layers[layerIndex].GridH,
            x, y, autotileGroup, id => TileRegistry.TryGet(id, out var def) ? def : null, span);
    }

    private SpriteTexture TextureFor(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (_textureCache.TryGetValue(path, out var cached)) return cached;

        var texture = ResourceLoader.Load<Texture2D>(path);
        if (texture == null)
        {
            _textureCache[path] = null;
            return null;
        }

        var image = texture.GetImage();
        Rect2I used = image?.GetUsedRect() ?? new Rect2I(0, 0, texture.GetWidth(), texture.GetHeight());
        if (used.Size.X <= 0 || used.Size.Y <= 0)
            used = new Rect2I(0, 0, texture.GetWidth(), texture.GetHeight());

        var result = new SpriteTexture { Texture = texture, SourceRect = used };
        _textureCache[path] = result;
        return result;
    }

    private void DrawTileQuad(Vector2 originWorld, int fw, int fh, Color baseColor, float alphaMul, Color? tint,
        bool hatched, SpriteTexture sprite = null, bool fillFootprint = false, bool flipX = false)
    {
        float cell = MapGrid.PixelsPerCell;
        Vector2 screenTL = WorldToScreen(originWorld);
        Vector2 screenSize = new Vector2(fw * cell, fh * cell) * _zoom;
        DrawTileVisual(new Rect2(screenTL, screenSize), baseColor, alphaMul, tint, hatched, sprite, fillFootprint, flipX);
    }

    /// <summary>Draws one tile into an already-computed SCREEN rect. Split out of
    /// <see cref="DrawTileQuad"/> so the Play preview (which positions each layer by parallax,
    /// not by the authoring pan/zoom) reuses the exact same sprite fit / tint / flip / hatch
    /// look. Preview never passes <paramref name="hatched"/> (rule tiles are invisible there).</summary>
    private void DrawTileVisual(Rect2 rect, Color baseColor, float alphaMul, Color? tint,
        bool hatched, SpriteTexture sprite, bool fillFootprint, bool flipX)
    {
        Color color = baseColor;
        if (tint.HasValue)
        {
            var t = tint.Value;
            color = new Color(color.R * t.R, color.G * t.G, color.B * t.B, color.A);
        }

        if (hatched)
        {
            Color fill = color;
            fill.A *= 0.25f * alphaMul;
            DrawRect(rect, fill);

            Color lineColor = color;
            lineColor.A *= alphaMul;
            DrawHatch(rect, lineColor);
        }
        else
        {
            color.A *= alphaMul;
            if (sprite != null)
            {
                Color spriteModulate = tint ?? Colors.White;
                spriteModulate.A *= alphaMul;
                Rect2 drawRect = rect;
                // `fillFootprint` controls destination fitting only. The source region must
                // always be honored: atlas-backed terrain supplies one selected cell here,
                // while ordinary textures already carry their full image as SourceRect.
                Rect2 sourceRect = sprite.SourceRect;

                if (!fillFootprint)
                {
                    float scale = Mathf.Min(rect.Size.X / sourceRect.Size.X, rect.Size.Y / sourceRect.Size.Y);
                    Vector2 fittedSize = sourceRect.Size * scale;
                    drawRect = new Rect2(
                        new Vector2(rect.Position.X + (rect.Size.X - fittedSize.X) * 0.5f,
                            rect.End.Y - fittedSize.Y),
                        fittedSize);
                }

                Vector2 center = drawRect.GetCenter();
                DrawSetTransform(center, 0f, new Vector2(flipX ? -1f : 1f, 1f));
                DrawTextureRectRegion(sprite.Texture,
                    new Rect2(-drawRect.Size * 0.5f, drawRect.Size), sourceRect, spriteModulate);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
            else
                DrawRect(rect, color);
        }
    }

    /// <summary>Diagonal hatch (~6 world px spacing, so it scales with zoom like the
    /// tile it decorates), analytically clipped to `rect` (GDD §6 rule-zone overlay).</summary>
    private void DrawHatch(Rect2 rect, Color lineColor)
    {
        float spacing = Mathf.Max(1f, 6f * _zoom);
        float x0 = rect.Position.X, x1 = rect.Position.X + rect.Size.X;
        float y0 = rect.Position.Y, y1 = rect.Position.Y + rect.Size.Y;

        for (float off = 0; off < rect.Size.X + rect.Size.Y; off += spacing)
        {
            float sx = x0 + off, sy = y0;
            if (sx > x1) { sy += sx - x1; sx = x1; }

            float ex = x0, ey = y0 + off;
            if (ey > y1) { ex += ey - y1; ey = y1; }

            if (sx < x0 || ey < y0 || sy > y1 || ex > x1) continue;
            DrawLine(new Vector2(sx, sy), new Vector2(ex, ey), lineColor, 1f);
        }
    }

    /// <summary>GDD §7.4 — 1.5 px boundary trace around each contiguous group of
    /// occupied cells on the current layer (boundary-edge tracing; no polyline
    /// assembly needed: draw an edge segment wherever the 4-neighbor is unoccupied).</summary>
    private void DrawSketchline(LayerOccupancy occ, Color accent, (int x0, int y0, int x1, int y1) visible)
    {
        float cell = MapGrid.PixelsPerCell;
        foreach (var (cx, cy) in occ.Cells.Keys)
        {
            if (cx < visible.x0 - 1 || cx > visible.x1 || cy < visible.y0 - 1 || cy > visible.y1) continue;

            bool up = occ.Cells.ContainsKey((cx, cy - 1));
            bool down = occ.Cells.ContainsKey((cx, cy + 1));
            bool left = occ.Cells.ContainsKey((cx - 1, cy));
            bool right = occ.Cells.ContainsKey((cx + 1, cy));

            Vector2 tl = WorldToScreen(new Vector2(cx * cell, cy * cell));
            Vector2 tr = WorldToScreen(new Vector2((cx + 1) * cell, cy * cell));
            Vector2 bl = WorldToScreen(new Vector2(cx * cell, (cy + 1) * cell));
            Vector2 br = WorldToScreen(new Vector2((cx + 1) * cell, (cy + 1) * cell));

            if (!up) DrawLine(tl, tr, accent, 1.5f);
            if (!down) DrawLine(bl, br, accent, 1.5f);
            if (!left) DrawLine(tl, bl, accent, 1.5f);
            if (!right) DrawLine(tr, br, accent, 1.5f);
        }
    }

    /// <summary>GDD §2.3 — a nudged tile is drawn away from the cells it owns, and those
    /// cells (traced by the sketchline) are still where it is clicked, erased and selected.
    /// A short tether from the middle of its home footprint to the middle of the drawn one,
    /// with a dot on the home end, says which art belongs to which cells.</summary>
    private void DrawNudgeTethers(MapLayerData layer, Color accent, (int x0, int y0, int x1, int y1) visible)
    {
        if (layer.Tiles == null) return;
        float cell = MapGrid.PixelsPerCell;
        Color line = accent;
        line.A = 0.85f;

        foreach (var tile in layer.Tiles)
        {
            if (!TileRegistry.TryGet(tile.DefId, out var def) || !TilePlacement.IsNudged(tile, def)) continue;
            if (tile.X + def.FootprintW <= visible.x0 || tile.X >= visible.x1 ||
                tile.Y + def.FootprintH <= visible.y0 || tile.Y >= visible.y1)
                continue;

            Vector2 half = new Vector2(def.FootprintW * cell, def.FootprintH * cell) * 0.5f;
            Vector2 home = WorldToScreen(new Vector2(tile.X * cell, tile.Y * cell) + half);
            Vector2 drawn = WorldToScreen(TileOrigin(tile, def) + half);
            DrawLine(home, drawn, line, 1.5f);
            DrawCircle(home, 3f, line);
        }
    }

    /// <summary>GDD §2.4 — orange outline of every visible non-Rule tile's effect area
    /// on the current layer (null EffectArea = outline the footprint rect).</summary>
    private void DrawEffectAreas(MapLayerData layer, (int x0, int y0, int x1, int y1) visible)
    {
        if (layer.Tiles == null) return;
        Color orange = new(1f, 0.55f, 0f);
        float cell = MapGrid.PixelsPerCell;

        foreach (var tile in layer.Tiles)
        {
            if (!TileRegistry.TryGet(tile.DefId, out var def) || def.Category == TileCategory.Rule) continue;
            if (tile.X + def.FootprintW <= visible.x0 || tile.X >= visible.x1 ||
                tile.Y + def.FootprintH <= visible.y0 || tile.Y >= visible.y1)
                continue;

            // The effect area rides with the tile: its frame is the nudged footprint corner,
            // exactly the origin the runtime colliders are placed at.
            Vector2 anchorWorld = TileOrigin(tile, def);

            // A sub-cell override (or code-default mask) is mirrored across the whole
            // footprint before it is drawn, matching the runtime collision transform.
            var shape = TileEffectStore.EffectAreaOf(def);
            if (TileEffectStore.HasOverride(def.Id) || shape?.Kind == ShapeDef.KindSubcellMask)
            {
                int[] masks = TileEffectStore.OpeningMasksFor(def);
                if (tile.FlipX)
                    masks = EffectAreaTransform.FlipMasksHorizontally(masks, def.FootprintW, def.FootprintH);
                DrawSubcellMasksFootprint(anchorWorld, def.FootprintW, def.FootprintH, masks, cell, orange);
                continue;
            }

            // GDD §2.4 — the per-tile-kind effect painter's override (if any) wins over the
            // def's code default (TileEffectStore, item 6). null = footprint rect.
            if (tile.FlipX)
                shape = EffectAreaTransform.FlipHorizontally(shape, def.FootprintW * cell);

            if (shape == null)
            {
                Vector2 tl = WorldToScreen(anchorWorld);
                Vector2 size = new Vector2(def.FootprintW * cell, def.FootprintH * cell) * _zoom;
                DrawRect(new Rect2(tl, size), orange, filled: false, width: 1.5f);
                continue;
            }

            switch (shape.Kind)
            {
                case ShapeDef.KindSubcellMask:
                {
                    // Single-cell mask (code default or v1 override) — draw in the anchor cell.
                    DrawSubcellMaskCell(anchorWorld, shape.Mask, cell, orange);
                    break;
                }
                case ShapeDef.KindRect:
                {
                    Vector2 tl = WorldToScreen(anchorWorld + new Vector2(shape.OffsetX, shape.OffsetY));
                    Vector2 size = new Vector2(shape.W, shape.H) * _zoom;
                    DrawRect(new Rect2(tl, size), orange, filled: false, width: 1.5f);
                    break;
                }
                case ShapeDef.KindCircle:
                {
                    Vector2 center = WorldToScreen(anchorWorld + new Vector2(shape.OffsetX, shape.OffsetY));
                    DrawArc(center, shape.Radius * _zoom, 0f, Mathf.Tau, 32, orange, 1.5f);
                    break;
                }
                case ShapeDef.KindPolygon:
                {
                    if (shape.Points == null || shape.Points.Length < 4) break;
                    int n = shape.Points.Length / 2;
                    var pts = new Vector2[n + 1]; // +1 to close the loop
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 local = new(shape.Points[i * 2], shape.Points[i * 2 + 1]);
                        pts[i] = WorldToScreen(anchorWorld + local);
                    }
                    pts[n] = pts[0];
                    DrawPolyline(pts, orange, 1.5f);
                    break;
                }
            }
        }
    }

    /// <summary>Draw per-footprint-cell sub-cell masks across the tile's full footprint.
    /// <paramref name="masks"/> is row-major, length = fw × fh, each element a 16-bit mask.</summary>
    private void DrawSubcellMasksFootprint(Vector2 anchorWorld, int fw, int fh, int[] masks,
        float cell, Color orange)
    {
        float subPx = cell / ShapeDef.SubcellsPerAxis;
        Color subFill = orange; subFill.A = 0.28f;

        for (int cy = 0; cy < fh; cy++)
        {
            for (int cx = 0; cx < fw; cx++)
            {
                int idx = cy * fw + cx;
                if (idx >= masks.Length) continue;
                int mask = masks[idx];

                Vector2 cellOrigin = anchorWorld + new Vector2(cx * cell, cy * cell);
                for (int r = 0; r < ShapeDef.SubcellsPerAxis; r++)
                {
                    for (int c = 0; c < ShapeDef.SubcellsPerAxis; c++)
                    {
                        if ((mask & (1 << (r * ShapeDef.SubcellsPerAxis + c))) == 0) continue;
                        Vector2 tl = WorldToScreen(cellOrigin + new Vector2(c * subPx, r * subPx));
                        Vector2 size = new Vector2(subPx, subPx) * _zoom;
                        var sr = new Rect2(tl, size);
                        DrawRect(sr, subFill);
                        DrawRect(sr, orange, filled: false, width: 1f);
                    }
                }
            }
        }
    }

    /// <summary>Draw a single-cell 4×4 sub-cell mask (code default or v1 fallback).</summary>
    private void DrawSubcellMaskCell(Vector2 anchorWorld, int mask, float cell, Color orange)
    {
        float subPx = cell / ShapeDef.SubcellsPerAxis;
        Color subFill = orange; subFill.A = 0.28f;
        for (int r = 0; r < ShapeDef.SubcellsPerAxis; r++)
            for (int c = 0; c < ShapeDef.SubcellsPerAxis; c++)
            {
                if ((mask & (1 << (r * ShapeDef.SubcellsPerAxis + c))) == 0) continue;
                Vector2 tl = WorldToScreen(anchorWorld + new Vector2(c * subPx, r * subPx));
                Vector2 size = new Vector2(subPx, subPx) * _zoom;
                var sr = new Rect2(tl, size);
                DrawRect(sr, subFill);
                DrawRect(sr, orange, filled: false, width: 1f);
            }
    }

    /// <summary>GDD §6 — each resolved preview spawn as a translucent quad + white
    /// outline; null <see cref="EditorState.Preview"/> draws nothing.</summary>
    private void DrawPreview()
    {
        if (State?.Preview == null) return;
        float cell = MapGrid.PixelsPerCell;

        foreach (var spawn in State.Preview)
        {
            // v0.16.11: a zone may deal objects (the realm's clouds): drawn as they will stand.
            if (RuleResolver.ObjectFor(spawn, "preview") is PlacedObject dealt &&
                ObjectKindRegistry.TryGet(dealt.Kind, out ObjectKind dealtKind))
            {
                DrawObject(dealt, dealtKind, ObjectPlacement.FrameOf(dealt, null, T), new Color(1f, 1f, 1f, 0.55f), isCurrent: true);
                continue;
            }
            if (!TileRegistry.TryGet(spawn.DefId, out var def)) continue;

            Vector2 tl = WorldToScreen(new Vector2(spawn.X * cell, spawn.Y * cell));
            Vector2 size = new Vector2(def.FootprintW * cell, def.FootprintH * cell) * _zoom;
            var rect = new Rect2(tl, size);

            Color fill = ColorFromHex(def.EditorColor);
            fill.A = 0.5f;
            DrawRect(rect, fill);
            DrawRect(rect, Colors.White, filled: false, width: 1f);
        }
    }

    private void DrawSelection()
    {
        if (State?.Selection == null || State.Selection.Count == 0) return;
        float cell = MapGrid.PixelsPerCell;
        Color yellow = new(1f, 1f, 0.2f);

        foreach (var tile in State.Selection)
        {
            int fw = 1, fh = 1;
            if (TileRegistry.TryGet(tile.DefId, out var def)) { fw = def.FootprintW; fh = def.FootprintH; }
            Vector2 size = new Vector2(fw * cell, fh * cell) * _zoom;

            // The solid outline follows the tile to where it is drawn; a nudged tile also
            // gets a dashed one on the cells it still owns (GDD §2.3).
            if (TilePlacement.IsNudged(tile, def))
                DrawDashedRect(new Rect2(WorldToScreen(new Vector2(tile.X * cell, tile.Y * cell)), size), yellow, 1f);

            DrawRect(new Rect2(WorldToScreen(TileOrigin(tile, def)), size), yellow, filled: false, width: 2f);
        }
    }

    /// <summary>A dashed rectangle outline: "the cells this piece owns", as opposed to the
    /// solid outline of where it is drawn.</summary>
    private void DrawDashedRect(Rect2 rect, Color color, float width)
    {
        Vector2 tl = rect.Position, br = rect.End;
        Vector2 tr = new(br.X, tl.Y), bl = new(tl.X, br.Y);
        const float dash = 5f;
        DrawDashedLine(tl, tr, color, width, dash);
        DrawDashedLine(tr, br, color, width, dash);
        DrawDashedLine(br, bl, color, width, dash);
        DrawDashedLine(bl, tl, color, width, dash);
    }

    /// <summary>MC4 — draws whatever the active tool (or MapEditor's paste-mode
    /// pseudo-tool) reports via <see cref="GhostProvider"/>: footprint-rect ghosts
    /// (paint/erase/bucket/move/paste), a drag rectangle (rect fill/marquee), and/or
    /// an in-progress lasso polyline. Legal = green-tinted fill + outline; illegal =
    /// red (GDD §2.3 "red ghost preview" on rejected placement).</summary>
    private void DrawGhost()
    {
        var ghost = GhostProvider?.Invoke();
        if (ghost == null) return;

        float cell = MapGrid.PixelsPerCell;
        Color fill = ghost.Valid ? new Color(0.3f, 1f, 0.3f, 0.4f) : new Color(1f, 0.15f, 0.15f, 0.45f);
        Color outline = ghost.Valid ? new Color(0.6f, 1f, 0.6f, 0.9f) : new Color(1f, 0.3f, 0.3f, 0.9f);

        if (ghost.Cells != null)
        {
            foreach (var (c, w, h, _, subX, subY) in ghost.Cells)
            {
                // The filled ghost is where the piece will be drawn (anchor + nudge); for a
                // nudged piece a dashed outline adds the cells it will own — the ones a
                // move or paste overwrites.
                Vector2 homeWorld = new(c.X * cell, c.Y * cell);
                Vector2 nudgeWorld = new(subX * TilePlacement.SubcellPx, subY * TilePlacement.SubcellPx);
                Vector2 size = new Vector2(w * cell, h * cell) * _zoom;
                var rect = new Rect2(WorldToScreen(homeWorld + nudgeWorld), size);
                DrawRect(rect, fill);
                DrawRect(rect, outline, filled: false, width: 1.5f);
                if (subX != 0 || subY != 0)
                    DrawDashedRect(new Rect2(WorldToScreen(homeWorld), size), outline, 1f);
            }
        }

        if (ghost.RectCells.HasValue)
        {
            var r = ghost.RectCells.Value;
            Vector2 tl = WorldToScreen(new Vector2(r.Position.X * cell, r.Position.Y * cell));
            Vector2 size = new Vector2(r.Size.X * cell, r.Size.Y * cell) * _zoom;
            var rect = new Rect2(tl, size);
            DrawRect(rect, fill);
            DrawRect(rect, outline, filled: false, width: 1.5f);
        }

        if (ghost.LassoPointsWorld != null && ghost.LassoPointsWorld.Count > 1)
        {
            var screenPts = new Vector2[ghost.LassoPointsWorld.Count];
            for (int i = 0; i < screenPts.Length; i++) screenPts[i] = WorldToScreen(ghost.LassoPointsWorld[i]);
            DrawPolyline(screenPts, outline, 1.5f);
        }
    }

    /// <summary>GDD §7.5 — 1 px lines every cell across the visible rect only, majors
    /// every 8 cells, LOD fade below 50% zoom (gone at/below 25%).</summary>
    private void DrawGrid(MapLayerData layer, (int x0, int y0, int x1, int y1) visible)
    {
        float cell = MapGrid.PixelsPerCell;
        float lod = Mathf.Clamp((_zoom - ZoomMin) / ZoomMin, 0f, 1f); // full >=0.5x, 0 at <=0.25x
        Color minor = new(1f, 1f, 1f, 0.12f * lod);
        Color major = new(1f, 1f, 1f, 0.30f);

        for (int x = visible.x0; x <= visible.x1; x++)
        {
            bool isMajor = x % 8 == 0;
            if (!isMajor && lod <= 0f) continue;
            Vector2 top = WorldToScreen(new Vector2(x * cell, visible.y0 * cell));
            Vector2 bottom = WorldToScreen(new Vector2(x * cell, visible.y1 * cell));
            DrawLine(top, bottom, isMajor ? major : minor, 1f);
        }

        for (int y = visible.y0; y <= visible.y1; y++)
        {
            bool isMajor = y % 8 == 0;
            if (!isMajor && lod <= 0f) continue;
            Vector2 left = WorldToScreen(new Vector2(visible.x0 * cell, y * cell));
            Vector2 right = WorldToScreen(new Vector2(visible.x1 * cell, y * cell));
            DrawLine(left, right, isMajor ? major : minor, 1f);
        }

        // Full grid-border rect, brighter, so the map bounds always read clearly.
        Vector2 borderTL = WorldToScreen(Vector2.Zero);
        Vector2 borderBR = WorldToScreen(new Vector2(layer.GridW * cell, layer.GridH * cell));
        DrawRect(new Rect2(borderTL, borderBR - borderTL), new Color(1f, 1f, 1f, 0.6f), filled: false, width: 1.5f);
    }

    private void DrawHoverCell(Vector2I cell, Color accent)
    {
        float cellPx = MapGrid.PixelsPerCell;
        Vector2 tl = WorldToScreen(new Vector2(cell.X * cellPx, cell.Y * cellPx));
        Vector2 size = new Vector2(cellPx, cellPx) * _zoom;
        DrawRect(new Rect2(tl, size), accent, filled: false, width: 1f);
    }

    /// <summary>Hex string (`"#RRGGBB"`/`"#RRGGBBAA"`) to Color, magenta on anything
    /// `new Color(string)` can't parse.</summary>
    private static Color ColorFromHex(string hex, Color? fallback = null)
    {
        Color fb = fallback ?? MagentaFallback;
        if (string.IsNullOrEmpty(hex)) return fb;
        try { return new Color(hex); }
        catch { return fb; }
    }
}
