namespace Fableland.MapCreation.Data;

/// <summary>
/// The authoring/runtime scale of one map cell: ONE METRE, on every layer — ground,
/// platforms, soft volumes, hazards and decoration (the owner's house rule of 2026-11-28; a
/// cell was 2 m before). A cell is 64 px, the world's own density, so a cell of art is a
/// 64 × 64 picture shown 1:1.
/// </summary>
public static class MapGrid
{
    public const float MetersPerCell = 1f;

    /// <summary>64 px. Use this for every map-cell coordinate, footprint, effect area, grid
    /// line, and runtime map placement.</summary>
    public static readonly float PixelsPerCell = Units.Px(MetersPerCell);

    /// <summary>
    /// Two cells: 2 m, a fighter's height, and the cell the first nine tile kits were drawn
    /// and measured on. A kind from those kits writes its effect area as fractions of this
    /// module, so the shape keeps its size in metres; a kind drawn for the 1 m grid writes
    /// cells. (128 px.)
    /// </summary>
    public const int ModuleCells = 2;

    /// <inheritdoc cref="ModuleCells"/>
    public static readonly float ModulePx = ModuleCells * PixelsPerCell;
}
