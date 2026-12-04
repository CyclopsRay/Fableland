namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The KingdomOfHorror the Castle area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/KingdomOfHorror/Backdrop/Castle/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class KingdomOfHorrorCastleTileSet
{
    private const string Set = TileSets.HollowCastle;
    private const string Dir = "KingdomOfHorror";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_far", "Castle Far", 34f, 12f, "#433262", "Castle/khc_far");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_middle", "Castle Middle", 32f, 10f, "#433262", "Castle/khc_middle");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_fore", "Castle Foreground", 34f, 6f, "#433262", "Castle/khc_fore");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_near_tower", "Castle Near Tower", 10f, 16f, "#433262", "Castle/khc_near_tower");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_near_cauldron", "Castle Near Cauldron", 6f, 12f, "#433262", "Castle/khc_near_cauldron");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_near_wall", "Castle Near Wall", 8f, 16f, "#433262", "Castle/khc_near_wall");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_bridge", "Castle Bridge", 34f, 4f, "#433262", "Castle/khc_bridge");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_bridge_back", "Castle Bridge Moss", 34f, 2f, "#433262", "Castle/khc_bridge_back");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_ledge_1_body", "Castle Ledge 1 Body", 8f, 6f, "#433262", "Castle/khc_ledge_1_body");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_post", "Castle Post", 4f, 2f, "#433262", "Castle/khc_post");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_ledge_2_body", "Castle Ledge 2 Body", 6f, 6f, "#433262", "Castle/khc_ledge_2_body");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_dais_body", "Castle Dais Body", 8f, 4f, "#433262", "Castle/khc_dais_body");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_ledge_3_body", "Castle Ledge 3 Body", 8f, 6f, "#433262", "Castle/khc_ledge_3_body");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_wall_block", "Castle Wall Block", 4f, 4f, "#433262", "Castle/khc_wall_block");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_battlement", "Castle Battlement", 6f, 2f, "#433262", "Castle/khc_battlement");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_gateway", "Castle Gateway", 8f, 6f, "#433262", "Castle/khc_gateway");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_tower", "Castle Tower", 4f, 12f, "#433262", "Castle/khc_tower");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_cone_roof", "Castle Cone Roof", 6f, 8f, "#433262", "Castle/khc_cone_roof");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_window", "Castle Window", 2f, 4f, "#433262", "Castle/khc_window");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_window_slit", "Castle Arrow Slit", 2f, 2f, "#433262", "Castle/khc_window_slit");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_torch", "Castle Torch", 4f, 4f, "#433262", "Castle/khc_torch");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_torch_b", "Castle Torch B", 4f, 4f, "#433262", "Castle/khc_torch_b");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_spout", "Dragon Spout", 4f, 4f, "#433262", "Castle/khc_spout");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_banner_1", "Castle Banner 1", 4f, 6f, "#433262", "Castle/khc_banner_1");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_banner_2", "Castle Banner 2", 2f, 4f, "#433262", "Castle/khc_banner_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_banner_3", "Castle Banner 3", 4f, 6f, "#433262", "Castle/khc_banner_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_lava", "Castle Lava", 8f, 4f, "#433262", "Castle/khc_lava", "sea top=0.02 drift=0.004 speed=0.25");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_lava_deep", "Castle Lava Depth", 8f, 2f, "#433262", "Castle/khc_lava_deep", "sea top=0.02 drift=0.004 speed=0.25");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_lavafall_top", "Lava Fall Mouth", 2f, 2f, "#433262", "Castle/khc_lavafall_top", "sea top=0 drift=0.006 speed=0.45");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_lavafall", "Lava Fall", 2f, 4f, "#433262", "Castle/khc_lavafall", "sea top=0 drift=0.006 speed=0.45");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_lavafall_foot", "Lava Fall Foot", 2f, 2f, "#433262", "Castle/khc_lavafall_foot", "sea top=0 drift=0.006 speed=0.45");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_splash", "Lava Splash", 4f, 4f, "#433262", "Castle/khc_splash", "foam drift=0.01");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_wall_block_2", "Castle Wall Block 2", 4f, 4f, "#433262", "Castle/khc_wall_block_2");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_wall_block_3", "Castle Wall Block 3", 4f, 4f, "#433262", "Castle/khc_wall_block_3");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_wall_block_4", "Castle Wall Block 4", 4f, 4f, "#433262", "Castle/khc_wall_block_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_wall_block_5", "Castle Wall Block 5", 4f, 4f, "#433262", "Castle/khc_wall_block_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_wall_block_6", "Castle Wall Block 6", 4f, 4f, "#433262", "Castle/khc_wall_block_6");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_wall_block_7", "Castle Wall Block 7", 4f, 4f, "#433262", "Castle/khc_wall_block_7");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_window_arch", "Castle Window Arch", 2f, 4f, "#433262", "Castle/khc_window_arch");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_window_round", "Castle Window Round", 2f, 2f, "#433262", "Castle/khc_window_round");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_window_slit_b", "Castle Window Slit B", 2f, 2f, "#433262", "Castle/khc_window_slit_b");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_window_barred", "Castle Window Barred", 2f, 2f, "#433262", "Castle/khc_window_barred");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_window_shutter", "Castle Window Shutter", 2f, 4f, "#433262", "Castle/khc_window_shutter");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_banner_4", "Castle Banner 4", 4f, 6f, "#433262", "Castle/khc_banner_4");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_banner_5", "Castle Banner 5", 4f, 4f, "#433262", "Castle/khc_banner_5");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_torch_c", "Castle Torch C", 2f, 4f, "#433262", "Castle/khc_torch_c");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_torch_d", "Castle Torch D", 2f, 2f, "#433262", "Castle/khc_torch_d");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_chain", "Castle Chain", 2f, 4f, "#433262", "Castle/khc_chain");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_spout_side", "Castle Spout Side", 2f, 4f, "#433262", "Castle/khc_spout_side");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_spout_front", "Castle Spout Front", 2f, 4f, "#433262", "Castle/khc_spout_front");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_cauldron_chains", "Castle Cauldron Chains", 6f, 8f, "#433262", "Castle/khc_cauldron_chains");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_brazier", "Castle Brazier", 2f, 2f, "#433262", "Castle/khc_brazier");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_bridge_face", "Castle Bridge Face", 8f, 4f, "#433262", "Castle/khc_bridge_face");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_bridge_parapet", "Castle Bridge Parapet", 8f, 2f, "#433262", "Castle/khc_bridge_parapet");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_bridge_section", "Castle Bridge Section", 8f, 4f, "#433262", "Castle/khc_bridge_section");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_bridge_pier", "Castle Bridge Pier", 4f, 6f, "#433262", "Castle/khc_bridge_pier");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_balcony", "Castle Balcony", 4f, 4f, "#433262", "Castle/khc_balcony");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_keep", "Castle Keep", 10f, 22f, "#433262", "Castle/khc_keep");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khc_corner_turret", "Castle Corner Turret", 6f, 12f, "#433262", "Castle/khc_corner_turret");
        yield return RealmTiles.Platform(Set, Dir, "platform.khc_ledge_1", "Castle Ledge 1", 7, 1, "#5E3F62", "platform_khc_ledge_1");
        yield return RealmTiles.Deco(Set, Dir, "deco.khc_ledge_1", "Castle Ledge 1 (picture)", 7, 1, "#5E3F62", "deco_khc_ledge_1");
        yield return RealmTiles.Platform(Set, Dir, "platform.khc_ledge_2", "Castle Ledge 2", 5, 1, "#9AB87C", "platform_khc_ledge_2");
        yield return RealmTiles.Deco(Set, Dir, "deco.khc_ledge_2", "Castle Ledge 2 (picture)", 5, 1, "#9AB87C", "deco_khc_ledge_2");
        yield return RealmTiles.Platform(Set, Dir, "platform.khc_dais", "Castle Dais", 6, 1, "#5D875A", "platform_khc_dais");
        yield return RealmTiles.Deco(Set, Dir, "deco.khc_dais", "Castle Dais (picture)", 6, 1, "#5D875A", "deco_khc_dais");
        yield return RealmTiles.Platform(Set, Dir, "platform.khc_ledge_3", "Castle Ledge 3", 6, 1, "#89B78F", "platform_khc_ledge_3");
        yield return RealmTiles.Deco(Set, Dir, "deco.khc_ledge_3", "Castle Ledge 3 (picture)", 6, 1, "#89B78F", "deco_khc_ledge_3");
        yield return RealmTiles.Platform(Set, Dir, "platform.khc_hoarding", "Castle Hoarding", 6, 4, "#7F796C", "platform_khc_hoarding");
        yield return RealmTiles.Deco(Set, Dir, "deco.khc_hoarding", "Castle Hoarding (picture)", 6, 4, "#7F796C", "deco_khc_hoarding");
        yield return RealmTiles.Platform(Set, Dir, "platform.khc_stone_ledge", "Castle Stone Ledge", 3, 2, "#A4E4A8", "platform_khc_stone_ledge");
        yield return RealmTiles.Deco(Set, Dir, "deco.khc_stone_ledge", "Castle Stone Ledge (picture)", 3, 2, "#A4E4A8", "deco_khc_stone_ledge");
        yield return RealmTiles.Ground(Set, Dir, "ground.khc_walk", "Castle Bridge Stone", "#30242A", "ground_khc_walk", "terrain.khc_walk");
        yield return RealmTiles.Ground(TileSets.KingdomOfHorror, Dir, "ground.khc_rock", "Castle Hill Rock", "#30242A", "ground_khc_rock", "terrain.khc_rock");
    }
}
