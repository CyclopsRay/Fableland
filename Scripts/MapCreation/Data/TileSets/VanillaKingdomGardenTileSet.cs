namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The VanillaKingdom the Garden area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Garden/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class VanillaKingdomGardenTileSet
{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_sky", "Garden Sky and Sea", 38f, 24f, "#F4A89F", "Garden/vkg_sky", "ocean top=0.3823 sun=0.6740");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_far_1", "Far 1", 26f, 6f, "#F4A89F", "Garden/vkg_far_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_far_2", "Far 2", 10f, 4f, "#F4A89F", "Garden/vkg_far_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_far_2_refl", "Far 2 (reflection)", 10f, 4f, "#F4A89F", "Garden/vkg_far_2_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_far_3", "Far 3", 6f, 2f, "#F4A89F", "Garden/vkg_far_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_far_3_refl", "Far 3 (reflection)", 6f, 2f, "#F4A89F", "Garden/vkg_far_3_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_far_4", "Far 4", 14f, 4f, "#F4A89F", "Garden/vkg_far_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_far_5", "Far 5", 12f, 4f, "#F4A89F", "Garden/vkg_far_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_far_6", "Far 6", 8f, 2f, "#F4A89F", "Garden/vkg_far_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_far_6_refl", "Far 6 (reflection)", 8f, 2f, "#F4A89F", "Garden/vkg_far_6_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_mid_1", "Middle 1", 16f, 14f, "#F4A89F", "Garden/vkg_mid_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkg_mid_1_refl", "Middle 1 (reflection)", 16f, 6f, "#F4A89F", "Garden/vkg_mid_1_refl", "ripple");
    }
}
