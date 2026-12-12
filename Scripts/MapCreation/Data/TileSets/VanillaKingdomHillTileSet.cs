namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The VanillaKingdom the Hill area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Hill/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class VanillaKingdomHillTileSet
{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_sky", "Hill Sky and Sea", 38f, 24f, "#F4A89F", "Hill/vkh_sky", "ocean top=0.5003 sun=0.8046");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_far_1", "Far 1", 22f, 8f, "#F4A89F", "Hill/vkh_far_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_far_2", "Far 2", 20f, 4f, "#F4A89F", "Hill/vkh_far_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_far_3", "Far 3", 10f, 2f, "#F4A89F", "Hill/vkh_far_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_far_4", "Far 4", 12f, 6f, "#F4A89F", "Hill/vkh_far_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_far_5", "Far 5", 10f, 2f, "#F4A89F", "Hill/vkh_far_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_far_6", "Far 6", 8f, 4f, "#F4A89F", "Hill/vkh_far_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_far_6_refl", "Far 6 (reflection)", 2f, 2f, "#F4A89F", "Hill/vkh_far_6_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_mid_1", "Middle 1", 32f, 10f, "#F4A89F", "Hill/vkh_mid_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkh_mid_1_refl", "Middle 1 (reflection)", 32f, 6f, "#F4A89F", "Hill/vkh_mid_1_refl", "ripple");
    }
}
