namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The VanillaKingdom the Town area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Town/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class VanillaKingdomTownTileSet
{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_sky", "Town Sky and Sea", 38f, 24f, "#F4A89F", "Town/vkt_sky", "ocean top=0.3672 sun=0.6736");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_far_1", "Far 1", 18f, 6f, "#F4A89F", "Town/vkt_far_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_far_2", "Far 2", 8f, 4f, "#F4A89F", "Town/vkt_far_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_far_3", "Far 3", 14f, 12f, "#F4A89F", "Town/vkt_far_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_far_3_refl", "Far 3 (reflection)", 10f, 4f, "#F4A89F", "Town/vkt_far_3_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_mid_1", "Hillside 1", 16f, 10f, "#F4A89F", "Town/vkt_mid_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_mid_1_refl", "Hillside 1 (reflection)", 14f, 6f, "#F4A89F", "Town/vkt_mid_1_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_harbour_1", "Harbour 1", 14f, 8f, "#F4A89F", "Town/vkt_harbour_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_harbour_1_refl", "Harbour 1 (reflection)", 14f, 8f, "#F4A89F", "Town/vkt_harbour_1_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_fore_leaves", "Foreground leaves", 14f, 8f, "#F4A89F", "Town/vkt_fore_leaves");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_fore_palm", "Foreground palm", 12f, 8f, "#F4A89F", "Town/vkt_fore_palm");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_fore_rocks", "Foreground rocks", 6f, 4f, "#F4A89F", "Town/vkt_fore_rocks");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_fore_boat", "Foreground boat", 10f, 10f, "#F4A89F", "Town/vkt_fore_boat");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_quay_back", "Quay paving (far band)", 56f, 2f, "#F4A89F", "Town/vkt_quay_back");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_building_1", "Building 1", 14f, 14f, "#F4A89F", "Town/vkt_building_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_building_2", "Building 2", 10f, 10f, "#F4A89F", "Town/vkt_building_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_prop_1", "Quay Prop 1", 30f, 8f, "#F4A89F", "Town/vkt_prop_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_quay_top", "Quay top", 56f, 2f, "#F4A89F", "Town/vkt_quay_top");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_quay_face", "Quay face", 56f, 6f, "#F4A89F", "Town/vkt_quay_face");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_foam_strip_1", "Foam strip 1", 6f, 2f, "#F4A89F", "Town/vkt_foam_strip_1", "foam");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_foam_strip_2", "Foam strip 2", 6f, 2f, "#F4A89F", "Town/vkt_foam_strip_2", "foam");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_foam_strip_3", "Foam strip 3", 6f, 2f, "#F4A89F", "Town/vkt_foam_strip_3", "foam");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_foam_splash_1", "Foam splash 1", 4f, 2f, "#F4A89F", "Town/vkt_foam_splash_1", "foam");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_foam_splash_2", "Foam splash 2", 4f, 2f, "#F4A89F", "Town/vkt_foam_splash_2", "foam");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_foam_splash_3", "Foam splash 3", 4f, 2f, "#F4A89F", "Town/vkt_foam_splash_3", "foam");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkt_mirror", "Near water mirror", 8f, 4f, "#F4A89F", "Town/vkt_mirror", "mirror top=0.3438 tint=#6C8B89");
        yield return RealmTiles.Ground(Set, Dir, "ground.vkt_quay", "Quay Stone", "#BE865D", "ground_vkt_quay", "terrain.vkt_quay");
    }
}
