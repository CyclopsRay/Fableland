namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The VanillaKingdom the Beach area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Beach/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class VanillaKingdomBeachTileSet
{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_sky", "Beach Sky and Sea", 38f, 24f, "#F4A89F", "Beach/vks_sky", "ocean top=0.4752 sun=0.6654");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_far_1", "Far 1", 24f, 6f, "#F4A89F", "Beach/vks_far_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_far_1_refl", "Far 1 (reflection)", 14f, 4f, "#F4A89F", "Beach/vks_far_1_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_far_2", "Far 2", 20f, 6f, "#F4A89F", "Beach/vks_far_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_far_3", "Far 3", 14f, 4f, "#F4A89F", "Beach/vks_far_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_far_4", "Far 4", 16f, 4f, "#F4A89F", "Beach/vks_far_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_far_5", "Far 5", 12f, 4f, "#F4A89F", "Beach/vks_far_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_far_6", "Far 6", 6f, 2f, "#F4A89F", "Beach/vks_far_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_mid_1", "Middle 1", 18f, 10f, "#F4A89F", "Beach/vks_mid_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vks_mid_1_refl", "Middle 1 (reflection)", 18f, 4f, "#F4A89F", "Beach/vks_mid_1_refl", "ripple");
        yield return RealmTiles.Ground(Set, Dir, "ground.vk_sand", "Sunset Sand", "#E3BE8D", "ground_vk_sand", "terrain.vk_sand");
    }
}
