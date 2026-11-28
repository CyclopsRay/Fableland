namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The VanillaKingdom backdrop's layer set: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage). WRITTEN BY
/// `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand; change the
/// recipe and run it. Sizes are metres. Which layer each piece lies on, its parallax and its
/// place are in `Assets/Sprites/Tiles/VanillaKingdom/Backdrop/backdrop.json`, which
/// `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class VanillaKingdomBackdropTileSet
{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {
        yield break;
    }
}
