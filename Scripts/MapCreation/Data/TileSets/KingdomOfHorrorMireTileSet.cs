namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The KingdomOfHorror the Mire area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/KingdomOfHorror/Backdrop/Mire/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class KingdomOfHorrorMireTileSet
{
    private const string Set = TileSets.KingdomOfHorror;
    private const string Dir = "KingdomOfHorror";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_far", "Mire Far", 34f, 8f, "#433262", "Mire/khm_far");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_middle", "Mire Middle", 34f, 10f, "#433262", "Mire/khm_middle");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_fore_1", "Mire Foreground 1", 14f, 8f, "#433262", "Mire/khm_fore_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_fore_2", "Mire Foreground 2", 6f, 4f, "#433262", "Mire/khm_fore_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_fore_3", "Mire Foreground 3", 6f, 2f, "#433262", "Mire/khm_fore_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_fore_4", "Mire Foreground 4", 10f, 8f, "#433262", "Mire/khm_fore_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_back_water", "Mire Back Water", 34f, 6f, "#433262", "Mire/khm_back_water", "sea top=0.15 drift=0.002 speed=0.25");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_near_tree", "Mire Near Tree", 14f, 14f, "#433262", "Mire/khm_near_tree");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_near_lantern", "Mire Near Lantern", 4f, 8f, "#433262", "Mire/khm_near_lantern");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_near_tree_b", "Mire Near Tree B", 8f, 12f, "#433262", "Mire/khm_near_tree_b");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_bank_1", "Mire Bank 1", 12f, 4f, "#433262", "Mire/khm_bank_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_bank_2", "Mire Bank 2", 10f, 4f, "#433262", "Mire/khm_bank_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_bank_3", "Mire Bank 3", 8f, 4f, "#433262", "Mire/khm_bank_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_bank_1_back", "Mire Bank 1 Back", 14f, 8f, "#433262", "Mire/khm_bank_1_back");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_bank_2_back", "Mire Bank 2 Back", 10f, 8f, "#433262", "Mire/khm_bank_2_back");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_bank_3_back", "Mire Bank 3 Back", 8f, 4f, "#433262", "Mire/khm_bank_3_back");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_water", "Mire Swamp Water", 8f, 4f, "#433262", "Mire/khm_water", "sea top=0.02 drift=0.003 speed=0.3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_water_deep", "Mire Water Depth", 8f, 2f, "#433262", "Mire/khm_water_deep", "sea top=0.02 drift=0.003 speed=0.3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_mirror", "Mire Water Mirror", 8f, 4f, "#433262", "Mire/khm_mirror", "mirror top=0 tint=#151C21 tint_amount=0.35 strength=0.6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree", "Mire Swamp Tree", 10f, 12f, "#433262", "Mire/khm_swamp_tree");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_lily_pads", "Mire Lily Pads", 4f, 2f, "#433262", "Mire/khm_lily_pads");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree_2", "Mire Swamp Tree 2", 12f, 12f, "#433262", "Mire/khm_swamp_tree_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree_3", "Mire Swamp Tree 3", 6f, 8f, "#433262", "Mire/khm_swamp_tree_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree_4", "Mire Swamp Tree 4", 12f, 12f, "#433262", "Mire/khm_swamp_tree_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree_5", "Mire Swamp Tree 5", 12f, 8f, "#433262", "Mire/khm_swamp_tree_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree_6", "Mire Swamp Tree 6", 10f, 8f, "#433262", "Mire/khm_swamp_tree_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree_7", "Mire Swamp Tree 7", 10f, 8f, "#433262", "Mire/khm_swamp_tree_7");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree_8", "Mire Swamp Tree 8", 10f, 10f, "#433262", "Mire/khm_swamp_tree_8");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree_9", "Mire Swamp Tree 9", 6f, 8f, "#433262", "Mire/khm_swamp_tree_9");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_tree_10", "Mire Swamp Tree 10", 14f, 10f, "#433262", "Mire/khm_swamp_tree_10");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_stone_1", "Mire Stone 1", 6f, 4f, "#433262", "Mire/khm_stone_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_stone_2", "Mire Stone 2", 2f, 2f, "#433262", "Mire/khm_stone_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_stone_3", "Mire Stone 3", 4f, 2f, "#433262", "Mire/khm_stone_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_stone_4", "Mire Stone 4", 6f, 2f, "#433262", "Mire/khm_stone_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_stone_5", "Mire Stone 5", 4f, 2f, "#433262", "Mire/khm_stone_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_stone_6", "Mire Stone 6", 4f, 2f, "#433262", "Mire/khm_stone_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_reeds_1", "Mire Reeds 1", 2f, 4f, "#433262", "Mire/khm_reeds_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_reeds_2", "Mire Reeds 2", 2f, 4f, "#433262", "Mire/khm_reeds_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_reeds_3", "Mire Reeds 3", 2f, 2f, "#433262", "Mire/khm_reeds_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_flat_stone", "Mire Flat Stone", 4f, 2f, "#433262", "Mire/khm_flat_stone");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_low_rock", "Mire Low Rock", 4f, 2f, "#433262", "Mire/khm_low_rock");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_mushrooms_2", "Mire Mushrooms 2", 2f, 2f, "#433262", "Mire/khm_mushrooms_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_mushrooms_3", "Mire Mushrooms 3", 2f, 2f, "#433262", "Mire/khm_mushrooms_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_lily_flower", "Mire Lily Flower", 4f, 2f, "#433262", "Mire/khm_lily_flower");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_swamp_grass", "Mire Swamp Grass", 2f, 2f, "#433262", "Mire/khm_swamp_grass");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khm_hanging_moss", "Mire Hanging Moss", 2f, 4f, "#433262", "Mire/khm_hanging_moss");
        yield return RealmTiles.Platform(Set, Dir, "platform.khm_trunk", "Mire Trunk", 4, 1, "#6AA584", "platform_khm_trunk");
        yield return RealmTiles.Deco(Set, Dir, "deco.khm_trunk", "Mire Trunk (picture)", 4, 1, "#6AA584", "deco_khm_trunk");
        yield return RealmTiles.Platform(Set, Dir, "platform.khm_round", "Mire Round", 5, 1, "#9EC088", "platform_khm_round");
        yield return RealmTiles.Deco(Set, Dir, "deco.khm_round", "Mire Round (picture)", 5, 1, "#9EC088", "deco_khm_round");
        yield return RealmTiles.Platform(Set, Dir, "platform.khm_planks_l", "Mire Planks L", 3, 1, "#90C8A2", "platform_khm_planks_l");
        yield return RealmTiles.Deco(Set, Dir, "deco.khm_planks_l", "Mire Planks L (picture)", 3, 1, "#90C8A2", "deco_khm_planks_l");
        yield return RealmTiles.Platform(Set, Dir, "platform.khm_planks_a", "Mire Planks A", 2, 1, "#95CAA4", "platform_khm_planks_a");
        yield return RealmTiles.Deco(Set, Dir, "deco.khm_planks_a", "Mire Planks A (picture)", 2, 1, "#95CAA4", "deco_khm_planks_a");
        yield return RealmTiles.Platform(Set, Dir, "platform.khm_planks_b", "Mire Planks B", 2, 1, "#92CFA8", "platform_khm_planks_b");
        yield return RealmTiles.Deco(Set, Dir, "deco.khm_planks_b", "Mire Planks B (picture)", 2, 1, "#92CFA8", "deco_khm_planks_b");
        yield return RealmTiles.Platform(Set, Dir, "platform.khm_planks_r", "Mire Planks R", 4, 1, "#95CAA2", "platform_khm_planks_r");
        yield return RealmTiles.Deco(Set, Dir, "deco.khm_planks_r", "Mire Planks R (picture)", 4, 1, "#95CAA2", "deco_khm_planks_r");
        yield return RealmTiles.Platform(Set, Dir, "platform.khm_planks_ra", "Mire Planks RA", 4, 1, "#93C9A3", "platform_khm_planks_ra");
        yield return RealmTiles.Deco(Set, Dir, "deco.khm_planks_ra", "Mire Planks RA (picture)", 4, 1, "#93C9A3", "deco_khm_planks_ra");
        yield return RealmTiles.Ground(Set, Dir, "ground.khm_bank", "Mire Bank Mud", "#1C2420", "ground_khm_bank", "terrain.khm_bank");
    }
}
