namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The VanillaKingdom the Orchard area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Orchard/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class VanillaKingdomOrchardTileSet
{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vko_sky", "Orchard Sky and Sea", 38f, 24f, "#F4A89F", "Orchard/vko_sky", "ocean top=0.3948 sun=0.7720");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vko_far_1", "Far 1", 28f, 6f, "#F4A89F", "Orchard/vko_far_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vko_far_2", "Far 2", 12f, 4f, "#F4A89F", "Orchard/vko_far_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vko_far_2_refl", "Far 2 (reflection)", 4f, 2f, "#F4A89F", "Orchard/vko_far_2_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vko_far_3", "Far 3", 12f, 6f, "#F4A89F", "Orchard/vko_far_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vko_far_4", "Far 4", 8f, 2f, "#F4A89F", "Orchard/vko_far_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vko_mid_1", "Middle 1", 32f, 10f, "#F4A89F", "Orchard/vko_mid_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vko_mid_1_refl", "Middle 1 (reflection)", 28f, 8f, "#F4A89F", "Orchard/vko_mid_1_refl", "ripple");
    }
}
