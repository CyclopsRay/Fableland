namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The KingdomOfHorror the Wood area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/KingdomOfHorror/Backdrop/Wood/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class KingdomOfHorrorWoodTileSet
{
    private const string Set = TileSets.KingdomOfHorror;
    private const string Dir = "KingdomOfHorror";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_far", "Wood Far", 34f, 12f, "#433262", "Wood/khw_far");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_middle", "Wood Middle", 34f, 12f, "#433262", "Wood/khw_middle");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_fore", "Wood Foreground", 34f, 6f, "#433262", "Wood/khw_fore");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_near_trees", "Wood Near Trees", 24f, 20f, "#433262", "Wood/khw_near_trees");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_near_lantern", "Wood Near Lantern", 4f, 8f, "#433262", "Wood/khw_near_lantern");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_path", "Wood Path", 36f, 6f, "#433262", "Wood/khw_path");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_back", "Wood Back", 36f, 8f, "#433262", "Wood/khw_back");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_ledge_1_body", "Wood Ledge 1 Body", 6f, 2f, "#433262", "Wood/khw_ledge_1_body");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_ledge_2_body", "Wood Ledge 2 Body", 6f, 2f, "#433262", "Wood/khw_ledge_2_body");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_ledge_3_body", "Wood Ledge 3 Body", 6f, 4f, "#433262", "Wood/khw_ledge_3_body");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_ledge_4_body", "Wood Ledge 4 Body", 6f, 2f, "#433262", "Wood/khw_ledge_4_body");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree", "Wood Tree", 12f, 12f, "#433262", "Wood/khw_tree");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_stump", "Wood Stump", 4f, 4f, "#433262", "Wood/khw_stump");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_lantern", "Wood Lantern", 6f, 6f, "#433262", "Wood/khw_lantern");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_mushrooms", "Wood Mushrooms", 2f, 2f, "#433262", "Wood/khw_mushrooms");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_gravestone", "Wood Gravestone", 2f, 2f, "#433262", "Wood/khw_gravestone");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree_2", "Wood Tree 2", 10f, 14f, "#433262", "Wood/khw_tree_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree_3", "Wood Tree 3", 12f, 10f, "#433262", "Wood/khw_tree_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree_4", "Wood Tree 4", 6f, 14f, "#433262", "Wood/khw_tree_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree_5", "Wood Tree 5", 10f, 12f, "#433262", "Wood/khw_tree_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree_6", "Wood Tree 6", 10f, 10f, "#433262", "Wood/khw_tree_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree_7", "Wood Tree 7", 12f, 12f, "#433262", "Wood/khw_tree_7");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree_8", "Wood Tree 8", 12f, 10f, "#433262", "Wood/khw_tree_8");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree_9", "Wood Tree 9", 6f, 10f, "#433262", "Wood/khw_tree_9");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_tree_10", "Wood Tree 10", 20f, 12f, "#433262", "Wood/khw_tree_10");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_stump_2", "Wood Stump 2", 4f, 4f, "#433262", "Wood/khw_stump_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_stump_3", "Wood Stump 3", 4f, 2f, "#433262", "Wood/khw_stump_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_log", "Wood Log", 4f, 2f, "#433262", "Wood/khw_log");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_root_arch", "Wood Root Arch", 4f, 4f, "#433262", "Wood/khw_root_arch");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_2", "Wood Grave 2", 2f, 2f, "#433262", "Wood/khw_grave_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_3", "Wood Grave 3", 2f, 2f, "#433262", "Wood/khw_grave_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_4", "Wood Grave 4", 2f, 2f, "#433262", "Wood/khw_grave_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_5", "Wood Grave 5", 2f, 2f, "#433262", "Wood/khw_grave_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_6", "Wood Grave 6", 2f, 2f, "#433262", "Wood/khw_grave_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_7", "Wood Grave 7", 2f, 2f, "#433262", "Wood/khw_grave_7");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_8", "Wood Grave 8", 4f, 2f, "#433262", "Wood/khw_grave_8");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_9", "Wood Grave 9", 2f, 2f, "#433262", "Wood/khw_grave_9");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_10", "Wood Grave 10", 2f, 2f, "#433262", "Wood/khw_grave_10");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_11", "Wood Grave 11", 4f, 2f, "#433262", "Wood/khw_grave_11");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_grave_12", "Wood Grave 12", 2f, 2f, "#433262", "Wood/khw_grave_12");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_lantern_2", "Wood Lantern 2", 4f, 6f, "#433262", "Wood/khw_lantern_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_lantern_3", "Wood Lantern 3", 4f, 6f, "#433262", "Wood/khw_lantern_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_lantern_iron", "Wood Lantern Iron", 2f, 4f, "#433262", "Wood/khw_lantern_iron");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khw_candles", "Wood Candles", 2f, 2f, "#433262", "Wood/khw_candles");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_ledge_1", "Wood Ledge 1", 5, 1, "#649D7E", "platform_khw_ledge_1");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_ledge_1", "Wood Ledge 1 (picture)", 5, 1, "#649D7E", "deco_khw_ledge_1");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_ledge_2", "Wood Ledge 2", 6, 1, "#9DC297", "platform_khw_ledge_2");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_ledge_2", "Wood Ledge 2 (picture)", 6, 1, "#9DC297", "deco_khw_ledge_2");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_ledge_3", "Wood Ledge 3", 4, 1, "#81BD8D", "platform_khw_ledge_3");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_ledge_3", "Wood Ledge 3 (picture)", 4, 1, "#81BD8D", "deco_khw_ledge_3");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_ledge_4", "Wood Ledge 4", 4, 1, "#639F84", "platform_khw_ledge_4");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_ledge_4", "Wood Ledge 4 (picture)", 4, 1, "#639F84", "deco_khw_ledge_4");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_l", "Wood Limb L", 3, 2, "#8DCE94", "platform_khw_limb_l");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_limb_l", "Wood Limb L (picture)", 3, 2, "#8DCE94", "deco_khw_limb_l");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_a", "Wood Limb A", 2, 2, "#A8E59F", "platform_khw_limb_a");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_limb_a", "Wood Limb A (picture)", 2, 2, "#A8E59F", "deco_khw_limb_a");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_b", "Wood Limb B", 2, 2, "#A8E4A0", "platform_khw_limb_b");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_limb_b", "Wood Limb B (picture)", 2, 2, "#A8E4A0", "deco_khw_limb_b");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_r", "Wood Limb R", 4, 2, "#9EDE9B", "platform_khw_limb_r");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_limb_r", "Wood Limb R (picture)", 4, 2, "#9EDE9B", "deco_khw_limb_r");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_ra", "Wood Limb RA", 4, 2, "#9EDE9B", "platform_khw_limb_ra");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_limb_ra", "Wood Limb RA (picture)", 4, 2, "#9EDE9B", "deco_khw_limb_ra");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_root_step", "Wood Root Step", 4, 1, "#A4E19F", "platform_khw_root_step");
        yield return RealmTiles.Deco(Set, Dir, "deco.khw_root_step", "Wood Root Step (picture)", 4, 1, "#A4E19F", "deco_khw_root_step");
        yield return RealmTiles.Ground(Set, Dir, "ground.khw_path", "Wood Path Earth", "#1E272C", "ground_khw_path", "terrain.khw_path");
        yield return RealmTiles.Slope(Set, Dir, "ground.khw_slope", "Wood Path Slope", run: 4, rise: 2, solidRows: 2, "#1E272C", "ground_khw_slope", "terrain.khw_path");
    }
}
