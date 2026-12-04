namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The KingdomOfHorror the Sky area's layer set and kit: one Decoration tile per separated feature (sky,
/// sun, each cloud bank, far land, the sea's strips, near foliage, the structure's modules).
/// WRITTEN BY `Tools/realm_art/backdrop.py` from the realm's recipe — do not edit by hand;
/// change the recipe and run it. Sizes are metres. Which layer each piece lies on, its
/// parallax and its place are in `Assets/Sprites/Tiles/KingdomOfHorror/Backdrop/Sky/backdrop.json`,
/// which `Tools/realm_maps/backdrops.py` lays behind a map. Method: `Docs/Art/RealmRepaintPipeline.md`.
/// </summary>
internal static class KingdomOfHorrorSkyTileSet
{
    private const string Set = TileSets.KingdomOfHorror;
    private const string Dir = "KingdomOfHorror";

    public static IEnumerable<TileDef> Defs()
    {
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khs_sky", "Hollow Castle Sky", 40f, 28f, "#433262", "Sky/khs_sky");
        yield return RealmTiles.Backdrop(Set, Dir, "deco.khs_moon", "Hollow Castle Moon", 6f, 6f, "#433262", "Sky/khs_moon");
    }
}
