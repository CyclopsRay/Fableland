namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The VanillaKingdom the Castle area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Castle/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class VanillaKingdomCastleTileSet
{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_sky", "Castle Sky", 38f, 14f, "#F4A89F", "Castle/vkc_sky");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_sun", "Castle Sun", 8f, 8f, "#F4A89F", "Castle/vkc_sun");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_clouds", "Castle Clouds", 38f, 8f, "#F4A89F", "Castle/vkc_clouds");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_range_a", "Far Range A", 10f, 4f, "#F4A89F", "Castle/vkc_range_a");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_range_b", "Far Range B", 10f, 4f, "#F4A89F", "Castle/vkc_range_b");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_lighthouse", "Lighthouse Islet", 6f, 6f, "#F4A89F", "Castle/vkc_lighthouse");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_boat_a", "Sailing Boat A", 4f, 2f, "#F4A89F", "Castle/vkc_boat_a");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_boat_b", "Sailing Boat B", 4f, 2f, "#F4A89F", "Castle/vkc_boat_b");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_sea_stack", "Sea Stack", 4f, 4f, "#F4A89F", "Castle/vkc_sea_stack");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_headland", "Headland Town", 16f, 14f, "#F4A89F", "Castle/vkc_headland");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_sea", "Castle Sea", 40f, 14f, "#F4A89F", "Castle/vkc_sea", "ocean top=0.0225 sun=0.6628");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_lighthouse_refl", "Lighthouse Islet (reflection)", 6f, 4f, "#F4A89F", "Castle/vkc_lighthouse_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_boat_a_refl", "Sailing Boat A (reflection)", 2f, 2f, "#F4A89F", "Castle/vkc_boat_a_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_boat_b_refl", "Sailing Boat B (reflection)", 2f, 2f, "#F4A89F", "Castle/vkc_boat_b_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_sea_stack_refl", "Sea Stack (reflection)", 4f, 2f, "#F4A89F", "Castle/vkc_sea_stack_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_headland_refl", "Headland Town (reflection)", 16f, 4f, "#F4A89F", "Castle/vkc_headland_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_rocks", "Rocks and Surf", 50f, 6f, "#F4A89F", "Castle/vkc_rocks");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_leaves_a", "Near Leaves A", 10f, 10f, "#F4A89F", "Castle/vkc_leaves_a");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_leaves_b", "Near Leaves B", 10f, 8f, "#F4A89F", "Castle/vkc_leaves_b");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_parapet", "Parapet (module)", 20f, 4f, "#F4A89F", "Castle/vkc_parapet");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_arcade", "Arcade (module)", 28f, 6f, "#F4A89F", "Castle/vkc_arcade");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_gatehouse", "Gatehouse", 10f, 8f, "#F4A89F", "Castle/vkc_gatehouse");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_tub_tree", "Potted Pomegranate", 6f, 6f, "#F4A89F", "Castle/vkc_tub_tree");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_tower", "Sea Tower", 10f, 22f, "#F4A89F", "Castle/vkc_tower");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkc_annex", "Tower Annex", 6f, 8f, "#F4A89F", "Castle/vkc_annex");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_1", "Island 1", 6f, 4f, "#F4A89F", "Castle/vkv_island_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_1_refl", "Island 1 (reflection)", 6f, 2f, "#F4A89F", "Castle/vkv_island_1_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_2", "Island 2", 6f, 2f, "#F4A89F", "Castle/vkv_island_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_2_refl", "Island 2 (reflection)", 6f, 2f, "#F4A89F", "Castle/vkv_island_2_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_3", "Island 3", 6f, 4f, "#F4A89F", "Castle/vkv_island_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_3_refl", "Island 3 (reflection)", 6f, 2f, "#F4A89F", "Castle/vkv_island_3_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_4", "Island 4", 8f, 2f, "#F4A89F", "Castle/vkv_island_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_4_refl", "Island 4 (reflection)", 8f, 2f, "#F4A89F", "Castle/vkv_island_4_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_5", "Island 5", 6f, 2f, "#F4A89F", "Castle/vkv_island_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_5_refl", "Island 5 (reflection)", 6f, 2f, "#F4A89F", "Castle/vkv_island_5_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_6", "Island 6", 6f, 4f, "#F4A89F", "Castle/vkv_island_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_island_6_refl", "Island 6 (reflection)", 6f, 2f, "#F4A89F", "Castle/vkv_island_6_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_lighthouse_1", "Lighthouse 1", 8f, 6f, "#F4A89F", "Castle/vkv_lighthouse_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_lighthouse_1_refl", "Lighthouse 1 (reflection)", 8f, 2f, "#F4A89F", "Castle/vkv_lighthouse_1_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_lighthouse_2", "Lighthouse 2", 8f, 4f, "#F4A89F", "Castle/vkv_lighthouse_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_lighthouse_2_refl", "Lighthouse 2 (reflection)", 8f, 2f, "#F4A89F", "Castle/vkv_lighthouse_2_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_lighthouse_3", "Lighthouse 3", 8f, 6f, "#F4A89F", "Castle/vkv_lighthouse_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_lighthouse_3_refl", "Lighthouse 3 (reflection)", 8f, 2f, "#F4A89F", "Castle/vkv_lighthouse_3_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_lighthouse_4", "Lighthouse 4", 8f, 4f, "#F4A89F", "Castle/vkv_lighthouse_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_lighthouse_4_refl", "Lighthouse 4 (reflection)", 8f, 2f, "#F4A89F", "Castle/vkv_lighthouse_4_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_1", "Boat 1", 4f, 4f, "#F4A89F", "Castle/vkv_boat_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_1_refl", "Boat 1 (reflection)", 4f, 2f, "#F4A89F", "Castle/vkv_boat_1_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_2", "Boat 2", 4f, 4f, "#F4A89F", "Castle/vkv_boat_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_2_refl", "Boat 2 (reflection)", 4f, 2f, "#F4A89F", "Castle/vkv_boat_2_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_3", "Boat 3", 4f, 4f, "#F4A89F", "Castle/vkv_boat_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_3_refl", "Boat 3 (reflection)", 4f, 2f, "#F4A89F", "Castle/vkv_boat_3_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_4", "Boat 4", 4f, 2f, "#F4A89F", "Castle/vkv_boat_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_4_refl", "Boat 4 (reflection)", 4f, 2f, "#F4A89F", "Castle/vkv_boat_4_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_5", "Boat 5", 4f, 2f, "#F4A89F", "Castle/vkv_boat_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_5_refl", "Boat 5 (reflection)", 4f, 2f, "#F4A89F", "Castle/vkv_boat_5_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_6", "Boat 6", 4f, 2f, "#F4A89F", "Castle/vkv_boat_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_6_refl", "Boat 6 (reflection)", 4f, 2f, "#F4A89F", "Castle/vkv_boat_6_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_7", "Boat 7", 4f, 2f, "#F4A89F", "Castle/vkv_boat_7");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_7_refl", "Boat 7 (reflection)", 4f, 2f, "#F4A89F", "Castle/vkv_boat_7_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_8", "Boat 8", 4f, 2f, "#F4A89F", "Castle/vkv_boat_8");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_boat_8_refl", "Boat 8 (reflection)", 4f, 2f, "#F4A89F", "Castle/vkv_boat_8_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_waterhouse_1", "Waterhouse 1", 6f, 6f, "#F4A89F", "Castle/vkv_waterhouse_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_waterhouse_1_refl", "Waterhouse 1 (reflection)", 6f, 2f, "#F4A89F", "Castle/vkv_waterhouse_1_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_waterhouse_2", "Waterhouse 2", 8f, 6f, "#F4A89F", "Castle/vkv_waterhouse_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_waterhouse_2_refl", "Waterhouse 2 (reflection)", 8f, 2f, "#F4A89F", "Castle/vkv_waterhouse_2_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_waterhouse_3", "Waterhouse 3", 8f, 6f, "#F4A89F", "Castle/vkv_waterhouse_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_waterhouse_3_refl", "Waterhouse 3 (reflection)", 8f, 2f, "#F4A89F", "Castle/vkv_waterhouse_3_refl", "ripple");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_waterhouse_4", "Waterhouse 4", 6f, 6f, "#F4A89F", "Castle/vkv_waterhouse_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkv_waterhouse_4_refl", "Waterhouse 4 (reflection)", 6f, 2f, "#F4A89F", "Castle/vkv_waterhouse_4_refl", "ripple");
        yield return RealmTiles.Ground(Set, Dir, "ground.vkc_walk", "Castle Walk Stone", "#CFB77D", "ground_vkc_walk", "terrain.vkc_walk");
        yield return RealmTiles.Platform(Set, Dir, "platform.vkc_gate_top", "Gatehouse Top", 8, 2, "#F2E6CF", "platform_vkc_gate_top");
        yield return RealmTiles.Platform(Set, Dir, "platform.vkc_annex_top", "Annex Top", 2, 2, "#F2E6CF", "platform_vkc_annex_top");
        yield return RealmTiles.Platform(Set, Dir, "platform.vkc_balcony", "Tower Balcony", 6, 2, "#F2E6CF", "platform_vkc_balcony");
    }
}
