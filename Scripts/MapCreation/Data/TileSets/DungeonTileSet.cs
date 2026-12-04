namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// The Kingdom of Horror's castle district — "Dungeon", HollowCastle's kit until the two worlds
/// merged in v0.17 (`KingdomOfHorror.gdd` §2.3): its maps are tagged "KH" and dealt on the
/// Kingdom's high ground only, and its fights play the Hollow Castle's theme. Lit realism:
/// stone, iron and timber shaded as true relief by a cold key light and a hot lava bounce. The
/// kit is dense and hostile — low ceilings, many short perches, chains to climb, lava pools
/// and spike plates — so its maps are crowded close-quarters gauntlets. It stays until the
/// castle's repaint replaces it (§10); the set id and the art folder keep their old name.
/// Art: `Tools/realm_art/dungeon.py`. Direction: `Docs/Art/RealmStyleBible.md` §Dungeon.
/// </summary>
internal static class DungeonTileSet
{
    private const string Set = TileSets.HollowCastle;
    private const string Dir = "HollowCastle";

    public static IEnumerable<TileDef> Defs()
    {
        float module = MapGrid.ModulePx;   // effect areas below are fractions of the 2 m module this kit was drawn on

        yield return RealmTiles.Ground(Set, Dir, "ground.hc_brick", "Dungeon Brick", "#6B7078", "ground_hc_brick", "terrain.hc_brick");
        yield return RealmTiles.Ground(Set, Dir, "ground.hc_basalt", "Cavern Basalt", "#3A3B42", "ground_hc_basalt", "terrain.hc_basalt");

        yield return RealmTiles.Platform(Set, Dir, "platform.hc_grate", "Iron Gantry", 6, 2, "#454B55", "platform_hc_grate");
        yield return RealmTiles.Platform(Set, Dir, "platform.hc_plank", "Timber Catwalk", 6, 2, "#5C4431", "platform_hc_plank");
        yield return RealmTiles.Platform(Set, Dir, "platform.hc_ledge", "Corbel Ledge", 4, 2, "#7A8089", "platform_hc_ledge");

        yield return RealmTiles.Soft(Set, Dir, "softvolume.hc_chains", "Hanging Chains", 2, 8, "#5B4A3F", "softvolume_hc_chains", 0.55f);
        // A web is the one thing in the realm that really holds you: 12% of top speed.
        yield return RealmTiles.Soft(Set, Dir, "softvolume.hc_cobweb", "Cobweb", 4, 4, "#AEB4BD", "softvolume_hc_cobweb", 0.12f);

        // Lava is painted as an area, so touching tiles fuse into one hazard (TileProps.MergeAdjacent).
        yield return RealmTiles.Fill(Set, Dir, TileCategory.Hazard, "Hazard", "hazard.hc_lava", "Lava", "#F26A0E",
            "hazard_hc_lava", "hazard.hc_lava", new Dictionary<string, string>
            {
                [TileProps.Scene] = "res://Scenes/LavaHazard.tscn",
                [TileProps.MergeAdjacent] = "true",
            });
        yield return RealmTiles.Hazard(Set, Dir, "hazard.hc_spikes", "Floor Spikes", 2, 2, "#8A2A1E", "hazard_hc_spikes",
            "res://Scenes/SpikeHazard.tscn", ShapeDef.Rect(module * 0.10f, module * 0.20f, module * 0.80f, module * 0.80f));

        yield return RealmTiles.Deco(Set, Dir, "deco.hc_torch", "Wall Torch", 6, 6, "#F26A0E", "deco_hc_torch");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_pillar", "Stone Pillar", 2, 8, "#6B7078", "deco_hc_pillar");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_arch", "Portcullis Arch", 8, 8, "#565A62", "deco_hc_arch");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_skulls", "Bone Pile", 4, 2, "#CFC6A8", "deco_hc_skulls");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_stalactites", "Stalactites", 6, 4, "#57504A", "deco_hc_stalactites");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_banner", "Tattered Banner", 2, 6, "#7A1E1E", "deco_hc_banner");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_wall_far", "Far Wall", 16, 12, "#25262C", "deco_hc_wall_far");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_cavern_far", "Far Cavern", 16, 10, "#2A0A08", "deco_hc_cavern_far");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_light_shaft", "Light Shaft", 4, 12, "#BFD4EA", "deco_hc_light_shaft");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_lava_glow", "Lava Glow", 4, 6, "#E8420A", "deco_hc_lava_glow");
        yield return RealmTiles.Deco(Set, Dir, "deco.hc_lava_glow_end", "Lava Glow (end)", 4, 6, "#E8420A", "deco_hc_lava_glow_end");
    }
}
