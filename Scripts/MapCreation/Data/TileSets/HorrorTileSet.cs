namespace Fableland.MapCreation.Data;

using System.Collections.Generic;

/// <summary>
/// Kingdom of Horror (KH) — "Dark Wood": PumpKing's realm. Scratchboard: light scratched out
/// of a black board in tangled, wandering lines — moon blue for the night, yellow for
/// anything that gives light, red for what should not be touched. The kit is a wood you get
/// caught in: limbs are the footing, bramble is a soft volume that all but holds you
/// (stagnation 0.15), fog and bare canopy hide what is in them, and the floor is sown with
/// traps. Some of its maps have a castle (<c>ground.kh_stone</c>); the wood needs none.
///
/// The castle is PumpKing's (v0.10.11, FOES.gdd §8.3): a balcony to stand on, a gate that
/// stays shut, and — the piece his boss fight is built around — <c>ground.kh_slope</c>, a
/// ramp of the wood's own earth. His head dies within a few metres on level ground and runs
/// a slope to its foot.
///
/// In the overworld pool since v0.11.0: a run can draw the Kingdom of Horror as one of its
/// five realms, and its maps are tagged "KH". Since v0.17 it is the world's primary realm —
/// the Hollow: the mire and the wood, its low ground and sea level — and the castle above
/// is the old Dungeon set (<see cref="DungeonTileSet"/>, `KingdomOfHorror.gdd` §2.3).
/// Art: `Tools/realm_art/horror.py`. Direction: `Docs/Art/RealmStyleBible.md` §Kingdom of Horror.
/// </summary>
internal static class HorrorTileSet
{
    private const string Set = TileSets.KingdomOfHorror;
    private const string Dir = "KingdomOfHorror";

    public static IEnumerable<TileDef> Defs()
    {
        float module = MapGrid.ModulePx;   // effect areas below are fractions of the 2 m module this kit was drawn on

        yield return RealmTiles.Ground(Set, Dir, "ground.kh_earth", "Rooted Earth", "#1B2D6B", "ground_kh_earth", "terrain.kh_earth");
        yield return RealmTiles.Ground(Set, Dir, "ground.kh_stone", "Castle Stone", "#3F6FD8", "ground_kh_stone", "terrain.kh_stone");
        // One module up in two along (26.6°): steep enough to read as a hill and to outrun a
        // rolling head's friction many times over, well inside what a fighter can walk (45°).
        yield return RealmTiles.Slope(Set, Dir, "ground.kh_slope", "Rooted Slope", run: 4, rise: 2, solidRows: 2, "#1B2D6B", "ground_kh_slope", "terrain.kh_earth");

        yield return RealmTiles.Platform(Set, Dir, "platform.kh_branch", "Gnarled Limb", 8, 2, "#3F6FD8", "platform_kh_branch");
        yield return RealmTiles.Platform(Set, Dir, "platform.kh_plank", "Rotten Hoarding", 6, 2, "#9DBEFF", "platform_kh_plank");
        yield return RealmTiles.Platform(Set, Dir, "platform.kh_balcony", "Castle Balcony", 8, 2, "#9DBEFF", "platform_kh_balcony");

        yield return RealmTiles.Soft(Set, Dir, "softvolume.kh_bramble", "Bramble", 6, 4, "#D8323A", "softvolume_kh_bramble", 0.15f);
        yield return RealmTiles.Soft(Set, Dir, "softvolume.kh_fog", "Ground Fog", 8, 4, "#9DBEFF", "softvolume_kh_fog", 0.45f);
        yield return RealmTiles.Soft(Set, Dir, "softvolume.kh_canopy", "Bare Canopy", 8, 6, "#3F6FD8", "softvolume_kh_canopy", 0.5f);

        yield return RealmTiles.Hazard(Set, Dir, "hazard.kh_trap", "Bear Trap", 4, 2, "#D8323A", "hazard_kh_trap",
            "res://Scenes/SpikeHazard.tscn", ShapeDef.Rect(module * 0.30f, module * 0.40f, module * 1.40f, module * 0.60f));
        yield return RealmTiles.Hazard(Set, Dir, "hazard.kh_wisp", "Will-o'-the-Wisp", 2, 4, "#FFD23F", "hazard_kh_wisp",
            "res://Scenes/FireHazard.tscn", ShapeDef.Circle(module * 0.5f, module * 1.20f, module * 0.42f));

        yield return RealmTiles.Deco(Set, Dir, "deco.kh_tree", "Dead Tree (great)", 10, 16, "#3F6FD8", "deco_kh_tree");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_tree_b", "Dead Tree", 6, 12, "#3F6FD8", "deco_kh_tree_b");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_lantern", "Jack-o'-Lantern", 2, 4, "#FFD23F", "deco_kh_lantern");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_window", "Lit Window", 2, 4, "#FFD23F", "deco_kh_window");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_fence", "Iron Railings", 6, 2, "#9DBEFF", "deco_kh_fence");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_balustrade", "Balustrade", 8, 2, "#9DBEFF", "deco_kh_balustrade");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_gate", "Castle Gate", 8, 10, "#3F6FD8", "deco_kh_gate");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_door", "Balcony Door", 4, 6, "#FFD23F", "deco_kh_door");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_battlement", "Battlements", 8, 2, "#3F6FD8", "deco_kh_battlement");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_pennant", "Pennant", 2, 4, "#D8323A", "deco_kh_pennant");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_fireflies", "Fireflies", 8, 6, "#FFD23F", "deco_kh_fireflies");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_moon", "Moon", 8, 8, "#FFD23F", "deco_kh_moon");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_castle_far", "Far Castle", 20, 16, "#070A14", "deco_kh_castle_far");
        yield return RealmTiles.Deco(Set, Dir, "deco.kh_forest_far", "Far Wood", 32, 12, "#070A14", "deco_kh_forest_far");

        // KingdomOfHorror.gdd §7.2 (v0.17): a Vine Zone, painted over the low places, deals 1 to 3 haunted
        // vines or trees in every fight (one more from node level 3), on roots with room to grow — a
        // direction, a length and a speed from the node's own stream, slow common and fast rare
        // (RuleResolver.DealObstacles). Vines three times as often as trees; 2 cells kept clear round each.
        // The vines are the four plants of the family (§5.2a), each by its kind; at a root only those that
        // fit are in the draw. The weights are the mix where all four fit: 3 bushes, 3 briars, 4 vines and
        // 2 great vines to 4 trees (12 vines to 4 trees: the old three to one).
        yield return new TileDef
        {
            Id = "rule.kh_vineZone", DisplayName = "Vine Zone (rule)", Category = TileCategory.Rule, TileSet = Set,
            AllowedRoles = LayerRoleMask.Battlefield, EditorColor = "#E0218A",
            RuleProps = new RuleProps
            {
                SpawnTable = new List<(string DefId, int Weight)>
                {
                    ("kh.haunted_bush", 3),
                    ("kh.haunted_briar", 3),
                    ("kh.haunted_vine", 4),
                    ("kh.haunted_great_vine", 2),
                    ("kh.haunted_tree", 4),
                },
                CountMin = 1,
                CountMax = 3,
                ReserveW = 2,
                ReserveH = 2,
                Tags = System.Array.Empty<string>(),
                Dealer = RuleResolver.ObstacleDealer,
                MoreFromLevel = 3,
                Options = new Dictionary<string, string> { ["speeds"] = "slow:5,medium:3,fast:1" },
            },
        };
    }
}
