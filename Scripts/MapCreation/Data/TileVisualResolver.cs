namespace Fableland.MapCreation.Data;

using System;
using System.Globalization;

/// <summary>
/// What a placed tile draws with: a texture path and, for atlas-backed terrain, the one
/// cell of that atlas to use.
/// </summary>
public readonly struct TileVisual
{
    /// <summary>`res://` path, or null when the tile kind has no art yet (draw its
    /// <see cref="TileDef.EditorColor"/> quad).</summary>
    public readonly string TexturePath;

    /// <summary>True when only one cell of <see cref="TexturePath"/> is drawn.</summary>
    public readonly bool HasRegion;

    public readonly int Col;
    public readonly int Row;
    public readonly int Cols;
    public readonly int Rows;

    /// <summary>How many map cells the atlas cell spans each way (1 unless the atlas says
    /// otherwise, <see cref="TileProps.AutotileSpan"/>), and which part of it this map cell
    /// draws: (<see cref="SubCol"/>, <see cref="SubRow"/>) of Span × Span.</summary>
    public readonly int Span;
    public readonly int SubCol;
    public readonly int SubRow;

    public TileVisual(string texturePath)
    {
        TexturePath = texturePath;
        HasRegion = false;
        Col = Row = SubCol = SubRow = 0;
        Cols = Rows = Span = 1;
    }

    public TileVisual(string texturePath, int col, int row, int cols, int rows)
        : this(texturePath, col, row, cols, rows, 1, 0, 0) { }

    public TileVisual(string texturePath, int col, int row, int cols, int rows, int span, int subCol, int subRow)
    {
        TexturePath = texturePath;
        HasRegion = true;
        Col = col;
        Row = row;
        Cols = cols;
        Rows = rows;
        Span = Math.Max(1, span);
        SubCol = subCol;
        SubRow = subRow;
    }

    /// <summary>The pixels of a <paramref name="textureWidth"/> × <paramref name="textureHeight"/>
    /// sheet this cell draws. The cell size is DERIVED from the sheet, never typed, so an
    /// atlas can be re-exported at another resolution without touching code. With
    /// <paramref name="wholeAtlasCell"/> the answer is the full atlas cell, for a caller that
    /// draws a complete Span × Span block in one piece.</summary>
    public void Region(float textureWidth, float textureHeight, bool wholeAtlasCell,
        out float x, out float y, out float width, out float height)
    {
        float cellW = textureWidth / Math.Max(1, Cols), cellH = textureHeight / Math.Max(1, Rows);
        if (!HasRegion) { x = y = 0f; width = textureWidth; height = textureHeight; return; }
        if (wholeAtlasCell || Span <= 1) { x = Col * cellW; y = Row * cellH; width = cellW; height = cellH; return; }
        width = cellW / Span;
        height = cellH / Span;
        x = Col * cellW + SubCol * width;
        y = Row * cellH + SubRow * height;
    }
}

/// <summary>
/// GDD §2.5 — the ONE place that decides which art a placed tile shows. The map editor's
/// canvas, the editor Playtest and the real combat arena all call this, so the three can
/// only differ where this class says they do. Pure C# — callers load the texture and turn
/// (col, row, cols, rows) into pixels.
///
/// Dispatch is by tile data (<c>Props["autotileKind"]</c>), never by tile id (T00 rule 1):
///
///   kind                                    | editor canvas | play (playtest + arena)
///   ----------------------------------------|---------------|------------------------
///   <see cref="HillAutotile.KindStrip"/>    | atlas cell    | atlas cell
///   <see cref="HillAutotile.KindSheet"/>    | atlas cell    | plain SpriteSlot
///   (absent: two-state north-edge lookup)   | atlas cell    | plain SpriteSlot
///
/// Strip atlases are painted by code against this exact classifier, so they are safe to
/// show in play. The two older beach lookups stay authoring-time approximations, exactly as
/// GDD §2.5 already recorded: their sheets were hand-assembled and the play view of the
/// beach keeps its seamless fill until that art is re-cut and reviewed.
/// A kind this build does not know degrades to the def's plain <see cref="TileDef.SpriteSlot"/>.
/// </summary>
public static class TileVisualResolver
{
    /// <param name="cellX">The placed tile's map column (selects a strip atlas' variant group).</param>
    /// <param name="cellY">The placed tile's map row (with <paramref name="cellX"/>, where the
    /// cell falls on a spanning atlas' lattice).</param>
    /// <param name="sameGroupAt">(dx, dy) → does the cell at that offset hold a tile of the same
    /// <see cref="TileDef.AutotileGroup"/>? Out of bounds / empty / other group = false. Ask
    /// <see cref="AutotileProbe.SameGroup"/> with <see cref="SpanOf"/> as its span.</param>
    /// <param name="authoringView">True for the editor canvas, false for anything played.</param>
    public static TileVisual Resolve(TileDef def, int cellX, int cellY, Func<int, int, bool> sameGroupAt, bool authoringView)
    {
        if (def == null) return new TileVisual(null);

        if (sameGroupAt != null && !string.IsNullOrEmpty(def.AutotileGroup) && def.Props != null &&
            def.Props.TryGetValue(TileProps.ArtSource, out string atlas) && !string.IsNullOrWhiteSpace(atlas))
        {
            def.Props.TryGetValue(TileProps.AutotileKind, out string kind);

            if (kind == HillAutotile.KindStrip)
            {
                int span = SpanOf(def);
                HillAutotile.ClassifyStrip(sameGroupAt, cellX, cellY, VariantsOf(def), span,
                    out int row, out int col, out int cols, out int subCol, out int subRow);
                return new TileVisual(atlas, col, row, cols, HillAutotile.Rows, span, subCol, subRow);
            }

            if (authoringView && kind == HillAutotile.KindSheet)
            {
                HillAutotile.ClassifyAndGetCell(sameGroupAt, out int row, out int col);
                return new TileVisual(atlas, col, row, HillAutotile.Cols, HillAutotile.Rows);
            }

            if (authoringView && string.IsNullOrEmpty(kind) &&
                AutotileAtlas.TryGetCell(def.AutotileGroup, sameGroupAt(0, -1), out int legacyRow, out int legacyCol))
                return new TileVisual(atlas, legacyCol, legacyRow, AutotileAtlas.Cols, AutotileAtlas.Rows);
        }

        return new TileVisual(string.IsNullOrWhiteSpace(def.SpriteSlot) ? null : def.SpriteSlot);
    }

    /// <summary>Variant-group count of a strip atlas (<c>Props["autotileVariants"]</c>, default 1).</summary>
    public static int VariantsOf(TileDef def)
    {
        if (def?.Props != null && def.Props.TryGetValue(TileProps.AutotileVariants, out string raw) &&
            int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int variants) && variants >= 1)
            return variants;
        return 1;
    }

    /// <summary>How many map cells one cell of this kind's strip atlas spans
    /// (<c>Props["autotileSpan"]</c>, default 1). 1 for anything that is not a strip atlas.</summary>
    public static int SpanOf(TileDef def)
    {
        if (def?.Props != null && def.Props.TryGetValue(TileProps.AutotileKind, out string kind) &&
            kind == HillAutotile.KindStrip && def.Props.TryGetValue(TileProps.AutotileSpan, out string raw) &&
            int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int span) && span >= 1)
            return span;
        return 1;
    }

    /// <summary>Structural guard: every dispatch branch, on synthetic defs.</summary>
    public static System.Collections.Generic.List<string> SelfTest()
    {
        var failures = new System.Collections.Generic.List<string>();
        void Check(bool ok, string what) { if (!ok) failures.Add("TileVisualResolver mismatch: " + what); }

        Func<int, int, bool> alone = (dx, dy) => false;
        Func<int, int, bool> buried = (dx, dy) => true;

        var plain = new TileDef { Id = "t.plain", SpriteSlot = "res://plain.png" };
        var v = Resolve(plain, 0, 0, alone, authoringView: false);
        Check(!v.HasRegion && v.TexturePath == "res://plain.png", "plain def uses SpriteSlot");

        Check(Resolve(new TileDef { Id = "t.none" }, 0, 0, alone, false).TexturePath == null, "art-less def has no texture");
        Check(Resolve(null, 0, 0, alone, false).TexturePath == null, "null def has no texture");

        var strip = new TileDef
        {
            Id = "t.strip", SpriteSlot = "res://swatch.png", AutotileGroup = "terrain.t",
            Props = new System.Collections.Generic.Dictionary<string, string>
            {
                [TileProps.ArtSource] = "res://atlas.png", [TileProps.AutotileKind] = HillAutotile.KindStrip,
                [TileProps.AutotileVariants] = "4",
            },
        };
        foreach (bool authoring in new[] { true, false })
        {
            v = Resolve(strip, 5, 0, alone, authoring);    // isolated cell: Layer 1, Peak, group 5 mod 4 = 1
            Check(v.HasRegion && v.TexturePath == "res://atlas.png" && v.Row == 0 && v.Col == 1 * 4 + 3 &&
                  v.Cols == 16 && v.Rows == 4, "strip atlas, isolated cell at x=5 (authoring=" + authoring + ")");
            v = Resolve(strip, 2, 0, buried, authoring);   // fully surrounded: Layer 3, Mid, group 2
            Check(v.Row == 2 && v.Col == 2 * 4 + 1, "strip atlas, buried cell at x=2 (authoring=" + authoring + ")");
        }

        var sheet = new TileDef
        {
            Id = "t.sheet", SpriteSlot = "res://swatch.png", AutotileGroup = "terrain.t",
            Props = new System.Collections.Generic.Dictionary<string, string>
            {
                [TileProps.ArtSource] = "res://sheet.png", [TileProps.AutotileKind] = HillAutotile.KindSheet,
            },
        };
        v = Resolve(sheet, 9, 0, alone, authoringView: true);
        Check(v.HasRegion && v.Row == 0 && v.Col == 3 && v.Cols == 4 && v.Rows == 4, "4x4 sheet, isolated cell, editor");
        v = Resolve(sheet, 9, 0, alone, authoringView: false);
        Check(!v.HasRegion && v.TexturePath == "res://swatch.png", "4x4 sheet stays authoring-only: play uses SpriteSlot");

        var unknownKind = new TileDef
        {
            Id = "t.future", SpriteSlot = "res://swatch.png", AutotileGroup = "terrain.t",
            Props = new System.Collections.Generic.Dictionary<string, string>
            {
                [TileProps.ArtSource] = "res://atlas.png", [TileProps.AutotileKind] = "a_kind_from_the_future",
            },
        };
        v = Resolve(unknownKind, 0, 0, alone, authoringView: true);
        Check(!v.HasRegion && v.TexturePath == "res://swatch.png", "unknown kind degrades to SpriteSlot");

        Check(VariantsOf(strip) == 4 && VariantsOf(sheet) == 1, "VariantsOf");

        // A spanning atlas: the same strip, one atlas cell per 2 x 2 map cells.
        var wide = new TileDef
        {
            Id = "t.wide", SpriteSlot = "res://swatch.png", AutotileGroup = "terrain.t",
            Props = new System.Collections.Generic.Dictionary<string, string>(strip.Props) { [TileProps.AutotileSpan] = "2" },
        };
        Check(SpanOf(wide) == 2 && SpanOf(strip) == 1 && SpanOf(plain) == 1, "SpanOf");
        v = Resolve(wide, 7, 5, buried, authoringView: false);   // deep fill: lattice column 3, part (1, 1)
        Check(v.Span == 2 && v.Row == 2 && v.Col == 3 * 4 + 1 && v.SubCol == 1 && v.SubRow == 1, "spanning atlas, buried cell at (7,5)");
        v.Region(1024f, 256f, wholeAtlasCell: false, out float rx, out float ry, out float rw, out float rh);
        Check(rx == 13 * 64f + 32f && ry == 2 * 64f + 32f && rw == 32f && rh == 32f, "spanning atlas: a map cell draws a quarter of its atlas cell");
        v.Region(1024f, 256f, wholeAtlasCell: true, out rx, out ry, out rw, out rh);
        Check(rx == 13 * 64f && ry == 2 * 64f && rw == 64f && rh == 64f, "spanning atlas: the whole atlas cell on request");
        return failures;
    }
}
