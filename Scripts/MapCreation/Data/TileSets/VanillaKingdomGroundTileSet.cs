namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The Vanilla Kingdom's grass and terrace grounds (look C): two layered strip atlases and a 1:2
/// slope block of each. WRITTEN BY `Tools/realm_art/vk_grounds.py` — do not edit by hand; change
/// the recipe and run it. Method: `Docs/Art/RealmStyleBible.md` §2.3, §2.3a.
/// </summary>
internal static class VanillaKingdomGroundTileSet
{
    private const string Set = TileSets.VanillaKingdom;
    private const string Dir = "VanillaKingdom";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Ground(Set, Dir, "ground.vk_grass", "Hill Grass", "#875B2F", "ground_vk_grass", "terrain.vk_grass");
        yield return RealmTiles.Slope(Set, Dir, "ground.vk_grass_slope", "Grass Slope", run: 4, rise: 2, solidRows: 2, "#875B2F", "ground_vk_grass_slope", "terrain.vk_grass");
        yield return RealmTiles.Ground(Set, Dir, "ground.vk_terrace", "Terrace Stone", "#BFA690", "ground_vk_terrace", "terrain.vk_terrace");
        yield return RealmTiles.Slope(Set, Dir, "ground.vk_terrace_slope", "Terrace Ramp", run: 4, rise: 2, solidRows: 2, "#BFA690", "ground_vk_terrace_slope", "terrain.vk_terrace");
    }
}
