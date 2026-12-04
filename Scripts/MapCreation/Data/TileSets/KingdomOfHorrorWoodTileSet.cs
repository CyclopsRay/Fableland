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
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_ledge_1", "Wood Ledge 1", 5, 1, "#649D7E", "platform_khw_ledge_1");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_ledge_2", "Wood Ledge 2", 6, 1, "#9DC297", "platform_khw_ledge_2");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_ledge_3", "Wood Ledge 3", 4, 1, "#81BD8D", "platform_khw_ledge_3");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_ledge_4", "Wood Ledge 4", 4, 1, "#639F84", "platform_khw_ledge_4");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_l", "Wood Limb L", 3, 2, "#8DCE94", "platform_khw_limb_l");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_a", "Wood Limb A", 2, 2, "#A8E59F", "platform_khw_limb_a");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_b", "Wood Limb B", 2, 2, "#A8E4A0", "platform_khw_limb_b");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_r", "Wood Limb R", 4, 2, "#9EDE9B", "platform_khw_limb_r");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_limb_ra", "Wood Limb RA", 4, 2, "#9EDE9B", "platform_khw_limb_ra");
        yield return RealmTiles.Platform(Set, Dir, "platform.khw_root_step", "Wood Root Step", 4, 1, "#A4E19F", "platform_khw_root_step");
        yield return RealmTiles.Ground(Set, Dir, "ground.khw_path", "Wood Path Earth", "#1E272C", "ground_khw_path", "terrain.khw_path");
    }
}
