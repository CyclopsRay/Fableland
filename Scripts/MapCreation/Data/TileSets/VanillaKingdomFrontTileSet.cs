namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The VanillaKingdom the Front area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/VanillaKingdom/Backdrop/Front/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class VanillaKingdomFrontTileSet
{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_dark_rocks", "Dark rocks", 6f, 2f, "#F4A89F", "Front/vkf_dark_rocks");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_beach_boulders", "Shore boulders", 10f, 4f, "#F4A89F", "Front/vkf_beach_boulders");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_beach_reef", "Reef and surf", 12f, 4f, "#F4A89F", "Front/vkf_beach_reef");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_driftwood", "Driftwood", 6f, 2f, "#F4A89F", "Front/vkf_driftwood");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_dune_grass", "Dune grass", 4f, 2f, "#F4A89F", "Front/vkf_dune_grass");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_hibiscus", "Dark leaves and red flowers", 10f, 4f, "#F4A89F", "Front/vkf_hibiscus");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_boulder_moss", "Mossy boulder", 4f, 4f, "#F4A89F", "Front/vkf_boulder_moss");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_boulders_three", "Three boulders", 8f, 4f, "#F4A89F", "Front/vkf_boulders_three");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_white_bush", "White-flowered bush", 6f, 2f, "#F4A89F", "Front/vkf_white_bush");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_roses_a", "Rose bush A", 8f, 4f, "#F4A89F", "Front/vkf_roses_a");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_roses_b", "Rose bush B", 8f, 6f, "#F4A89F", "Front/vkf_roses_b");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_urn", "Flower urn", 2f, 4f, "#F4A89F", "Front/vkf_urn");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_box_hedge", "Box hedge", 8f, 2f, "#F4A89F", "Front/vkf_box_hedge");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_orange_leaves", "Dark leaves and oranges", 8f, 4f, "#F4A89F", "Front/vkf_orange_leaves");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_rowboat", "Rowing boat", 6f, 2f, "#F4A89F", "Front/vkf_rowboat");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_mooring_posts", "Mooring posts", 4f, 4f, "#F4A89F", "Front/vkf_mooring_posts");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.vkf_white_leaves", "Dark leaves and white flowers", 8f, 4f, "#F4A89F", "Front/vkf_white_leaves");
    }
}
