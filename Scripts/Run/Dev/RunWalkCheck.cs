namespace Fableland.Run.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Bosses;
using Fableland.Data;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Missions;

/// <summary>
/// Headless check that the game is playable AS A RUN, across the whole world pool
/// (40-QA.md §2, MapGDD.md §2):
///
///     Godot --headless --path . res://Scenes/Run/RunWalkCheck.tscn      # exit 0 = clean
///
/// 1. The pool — the seven worlds, each with a realm kit, a colour of its own and a boss;
///    every seed draws five of them, home first, and today's seven generate what they did
///    when the pool became seven (recorded signatures). HollowCastle is retired (v0.17): the
///    six worlds of saves from before v0.11.0 and the eight of saves made until v0.17 still
///    generate the maps those saves were made on. What zone 6 is dealt: the same map every
///    time for a seed, and always a map of one of that run's own worlds.
/// 2. Saves — a save from before the pool grew wakes up on its own worlds and stays there;
///    a new run records the pool it was made from.
/// 3. Every shipped map, entered — the player stands on it, the mission starts; a boss arena
///    gives its boss two perches and the boss stands on one — and the LV6 core's stand-in
///    stands on one too.
/// 4. The walk — a real run per world: three nodes, one per altitude band, each entered
///    through the Adventure handshake, played to its goal and ended with the day; then the
///    world's 4-1, on a different day for each world, where the boss's HP, its bar and its
///    damage must be the day's (FOES.gdd §2, §8.2). Cloud Court, entered through a run's own
///    high-ground Palace of LOOING node. Then zone 6, once per variant (Docs/Zone6.gdd): all
///    five gates and the core, each a boss of the variant's on an authored map drawn
///    VOID-touched in the variant's look and tagged as the variant; a gate lost and the run
///    going on (HP floored, the node unconquered, the penalty paid), won and the reward paid;
///    the Void Frontier's gravity on the bodies of the next fight; Avīci's seals on every body,
///    through a switch, a day's end and a save and a load; Māra weakened by what was sealed;
///    the Unwritten's Styx Tide on its empty floor; victory, and the core's permadeath.
/// 5. A retired world — a save on the pool of eight that holds HollowCastle wakes up on its
///    own map, its fights dealt the Kingdom of Horror's maps by altitude (the castle on high
///    ground, scored as the Hollow Castle), PumpKing standing in at its 4-1, nobody recruited.
///
/// It drives the real scenes (Arena, Map, RunOver) through real scene changes, so it lives
/// under the root, not as the current scene. It never touches the player's saves or maps:
/// slot files go to a scratch folder and only shipped maps are dealt.
///
/// To ask "do MY saves survive this build?", name a folder of slot files after `--`:
///
///     Godot --headless --path . res://Scenes/Run/RunWalkCheck.tscn -- --saves="/path/to/saves"
///
/// They are COPIED into the scratch folder and loaded there; every node a save mentions
/// must exist on the map it wakes up on. The originals are only ever read.
/// </summary>
public partial class RunWalkCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;

    private const int SpeedUp = 8;
    private const string Home = MapGenerator.PomegraknightHome;
    private static readonly string[] Bands = { CombatMapTerrain.Lowground, CombatMapTerrain.SeaLevel, CombatMapTerrain.High };
    private static readonly MissionType[] Ordinary = { MissionType.Collection, MissionType.Protect, MissionType.Destroy, MissionType.Slaughter };

    /// <summary>What the six-world pool generated for these seeds before v0.11.0 (recorded
    /// from v0.10.11). A save keeps only its seed, so these must never change.</summary>
    private static readonly (string Seed, string Signature)[] BeforeV4 =
    {
        ("DEBUG", "VK,BM,HC,PL,SL · 136 nodes · 179 roads · d07941a36c34c23b"),
        ("FABLELAND", "VK,PL,SL,HC,BM · 133 nodes · 172 roads · 3017c3e2eb26f66c"),
        ("PUMPKING", "VK,PL,HC,TD,BM · 136 nodes · 176 roads · 9f2bc4107d958cfe"),
        ("0", "VK,TD,SL,HC,PL · 128 nodes · 163 roads · e953f40ea8bdda5f"),
        ("ZZZZ9", "VK,BM,PL,TD,HC · 137 nodes · 184 roads · 8ee5f0c88158182a"),
        ("SAVE1234", "VK,TD,SL,PL,HC · 142 nodes · 190 roads · 831f2cf2e25b0212"),
    };

    /// <summary>The pool every save recorded from v0.11.0 until HollowCastle retired in v0.17
    /// (save version 4 records it): such a save regrows its map from these eight.</summary>
    private static readonly string[] PoolOfEight = { "SL", "HC", "VK", "TD", "PL", "BM", "KH", "TF" };

    /// <summary>What the pool of eight generates for these seeds, recorded on v0.11.1 —
    /// before zone 6 was dealt maps and Cloud Court joined the Palace. Dealing a node its map
    /// is a new seeded choice; it must draw from a stream of its own, so none of this moves.
    /// Since v0.17 a save made on that pool is the only run that regrows from it.</summary>
    private static readonly (string Seed, string Signature)[] OnThePoolOfEight =
    {
        ("DEBUG", "VK,SL,KH,HC,BM · 136 nodes · 175 roads · 1b2d03e614a32f1b"),
        ("FABLELAND", "VK,BM,KH,PL,TD · 136 nodes · 185 roads · bca640e6815966ce"),
        ("PUMPKING", "VK,TD,TF,KH,HC · 142 nodes · 184 roads · 2f63bad16832892a"),
        ("0", "VK,SL,HC,TF,TD · 128 nodes · 171 roads · 41e20de3e14752f9"),
        ("ZZZZ9", "VK,SL,TD,BM,PL · 138 nodes · 182 roads · fd0759b6bd7811b0"),
        ("SAVE1234", "VK,KH,SL,TF,BM · 135 nodes · 168 roads · f72a216207820503"),
        ("POOL5", "VK,HC,SL,KH,TF · 136 nodes · 186 roads · bf3cde17cae4928b"),
        ("WALKVOID", "VK,KH,PL,TD,HC · 137 nodes · 187 roads · af75d950503e34f8"),
    };

    /// <summary>What today's pool of seven generates for these seeds, recorded on the day
    /// HollowCastle retired (v0.17, kh-merge). A new run records its pool, so this must never
    /// move either.</summary>
    private static readonly (string Seed, string Signature)[] OnThePoolOfSeven =
    {
        ("DEBUG", "VK,TF,SL,PL,TD · 138 nodes · 184 roads · 9c99e3f795636a30"),
        ("FABLELAND", "VK,BM,TF,PL,KH · 135 nodes · 177 roads · e4f8d8b1eacb4227"),
        ("PUMPKING", "VK,BM,TD,SL,TF · 139 nodes · 183 roads · d70fcfbfd039e7c4"),
        ("0", "VK,TF,TD,PL,KH · 129 nodes · 173 roads · 02b61c34790da3ef"),
        ("ZZZZ9", "VK,SL,PL,TD,KH · 138 nodes · 182 roads · 2600b7776345e9ab"),
        ("SAVE1234", "VK,SL,PL,TF,TD · 140 nodes · 186 roads · a3c92b570811914c"),
        ("POOL5", "VK,KH,TF,SL,TD · 138 nodes · 187 roads · 4c5e888c49f2f9f6"),
        ("WALKVOID", "VK,KH,TF,BM,TD · 138 nodes · 183 roads · 8bf79f32a4daad11"),
    };

    public override void _Ready() => CallDeferred(MethodName.Begin);

    private async void Begin()
    {
        // Scene changes free the current scene. This node is the current scene when the
        // check is launched; giving that up keeps it alive across every change below.
        GetTree().CurrentScene = null;

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        string scratch = Path.Combine(Path.GetTempPath(), "fableland-runwalk-" + Guid.NewGuid().ToString("N"));
        string savesBefore = SaveGameService.DirectoryOverride;
        try
        {
            Directory.CreateDirectory(scratch);
            SaveGameService.DirectoryOverride = scratch;      // never the player's own slots
            CombatMapCatalog.UserMapsEnabled = false;         // never the player's own maps

            CheckPool();
            CheckWhatZoneSixIsDealt();
            CheckSavesKeepTheirWorlds();

            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(1);
            await EnterEveryShippedMap();
            await StandInOnEveryBossArena();
            await WalkEveryWorld();
            await WalkToTheCloudCourt();
            await WalkTheVoid();
            await WalkThePhantoms();
            await WalkTheUltRings();
            await WakeTheHollowCastle();
        }
        catch (Exception e)
        {
            _problems.Add("run walk threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            SaveGameService.DirectoryOverride = savesBefore;
            CombatMapCatalog.UserMapsEnabled = true;
            try { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); }
            catch { /* a leftover scratch folder in the temp directory is harmless */ }
        }

        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"RunWalkCheck: OK ({_checks} checks, {WorldDef.Pool.Count} worlds)"
            : $"RunWalkCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    // The run map opens on the torn pages (the owner's pick, OW-B; v0.13.1) and keeps one model
    // of the island for the run: coming back to the map must not cut the pages again — a quarter
    // of a second, against a scene swap's 200 ms (T40 §1, OverworldStyle.md §8).
    private Fableland.Map.Pages.PageModel _islandSeen;
    private int _islandNodes, _islandEdges, _mapsOnPages, _islandReused;

    private async Task ExpectTornPages(string where, MapController map)
    {
        // The pages are cut at the map's first draw, after its _Ready.
        for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(map)) return;
        MapGraph graph = RunState.Instance?.Graph;
        var pages = map.GetNodeOrNull<Fableland.Map.Pages.OverworldPageView>("PagesView");
        bool shown = graph != null && pages is { Visible: true } && pages.Model?.Graph == graph;
        Expect(shown, $"{where}: the map did not open on the torn pages");
        if (!shown) return;
        _mapsOnPages++;
        if (_islandSeen != null && _islandSeen.Graph == graph && _islandNodes == graph.Nodes.Count && _islandEdges == graph.Edges.Count)
        {
            Expect(ReferenceEquals(pages.Model, _islandSeen), $"{where}: coming back to the map cut the island's pages again");
            _islandReused++;
        }
        _islandSeen = pages.Model;
        _islandNodes = graph.Nodes.Count;
        _islandEdges = graph.Edges.Count;
    }

    private static string M(float px) => (px / Units.PixelsPerMeter).ToString("0.0");

    // ---------------------------------------------------------------- 1. the pool

    private void CheckPool()
    {
        string[] expected = { "SL", "VK", "TD", "PL", "BM", "KH", "TF" };
        Expect(string.Join(",", WorldDef.PoolAbbrs()) == string.Join(",", expected),
            $"pool: the world pool is {string.Join(",", WorldDef.PoolAbbrs())}; its order is data (a world joins at the end and leaves by retiring) and must be {string.Join(",", expected)}");

        // The retired world (KingdomOfHorror.gdd §2.4): no new seed draws it, a save still
        // resolves it — its name, its colour, its land on the run map — its fights are dealt
        // the Kingdom of Horror's maps, PumpKing stands in at its 4-1 and nobody lives there.
        WorldDef hollow = WorldDef.ByAbbr("HC");
        Expect(hollow != null && WorldDef.InPool("HC") == null && WorldDef.Retired.Contains(hollow) && hollow.Name == "HollowCastle",
            "pool: HollowCastle must be a retired world — known to a save, drawn by no new seed");
        Expect(WorldDef.DealtAs("HC") == "KH" && WorldDef.DealtAs("KH") == "KH" && WorldDef.DealtAs("VK") == "VK",
            "pool: a retired HollowCastle is dealt the Kingdom of Horror's maps; a pool world its own");
        Expect(MapRenderModel.ThemeFor("HC").Abbr == "HC" && BossTable.ForWorld("HC") == BossTable.StandIn && WorldDef.HomeProtagonistOf("HC") == null,
            "pool: a retired HollowCastle keeps its land colour on the atlas, fields the stand-in at its 4-1 and recruits nobody");
        List<WorldDef> eight = WorldDef.Resolve(PoolOfEight);
        Expect(eight.Count == PoolOfEight.Length, $"pool: the pool of eight resolves to {eight.Count} worlds; a save made on it would wake up elsewhere");

        float closestNode = float.MaxValue, closestLand = float.MaxValue;
        string closestNodePair = "", closestLandPair = "";
        for (int i = 0; i < WorldDef.Pool.Count; i++)
        {
            WorldDef world = WorldDef.Pool[i];
            Expect(TileSets.ForWorldAbbr(world.Abbr) != null, $"pool: {world.Abbr} ({world.Name}) has no realm tile set");
            Expect(MapRenderModel.ThemeFor(world.Abbr).Abbr == world.Abbr, $"pool: {world.Abbr} ({world.Name}) has no land colour on the atlas");
            Expect(BossTable.ForWorld(world.Abbr) != null, $"pool: {world.Abbr} ({world.Name}) fields no boss at its 4-1");
            for (int j = i + 1; j < WorldDef.Pool.Count; j++)
            {
                WorldDef other = WorldDef.Pool[j];
                float node = Distance(world.Color, other.Color);
                float land = Distance(MapRenderModel.ThemeFor(world.Abbr).Land, MapRenderModel.ThemeFor(other.Abbr).Land);
                if (node < closestNode) { closestNode = node; closestNodePair = world.Abbr + "/" + other.Abbr; }
                if (land < closestLand) { closestLand = land; closestLandPair = world.Abbr + "/" + other.Abbr; }
            }
        }
        Expect(closestNode > 0.20f, $"pool: {closestNodePair} have nearly the same city colour ({closestNode:0.00} apart); two realms must not look alike on the map");
        Expect(closestLand > 0.12f, $"pool: {closestLandPair} have nearly the same land colour ({closestLand:0.00} apart)");

        // Old saves: the six-world pool must generate exactly what it did.
        List<WorldDef> six = WorldDef.Resolve(SaveGameService.WorldPoolBeforeV4);
        foreach ((string seed, string signature) in BeforeV4)
        {
            string now = Signature(MapGenerator.Generate(seed, Home, six));
            Expect(now == signature, $"pool: seed '{seed}' on the six-world pool now generates '{now}'; a save from before v0.11.0 was made on '{signature}'");
        }

        // Saves made on the pool of eight must regrow exactly what they did, too — same
        // realms, same nodes, same missions, same roads.
        foreach ((string seed, string signature) in OnThePoolOfEight)
        {
            string now = Signature(MapGenerator.Generate(seed, Home, eight));
            Expect(now == signature, $"pool: seed '{seed}' on the pool of eight now generates '{now}'; on v0.11.1 it generated '{signature}' — something new is drawing from the overworld's streams");
        }

        // Today's runs: the pool of seven must generate what it did when it was born.
        foreach ((string seed, string signature) in OnThePoolOfSeven)
        {
            string now = Signature(MapGenerator.Generate(seed));
            Expect(now == signature, $"pool: seed '{seed}' now generates '{now}'; on the pool of seven it generated '{signature}' — something new is drawing from the overworld's streams");
        }

        // New runs: five realms from the seven, home first, and every world gets drawn.
        var drawn = new Dictionary<string, int>();
        string newcomers = null;                     // a seed to type in to see both new worlds
        for (int i = 0; i < 60; i++)
        {
            MapGraph graph = MapGenerator.Generate("POOL" + i);
            if (newcomers == null && graph.Worlds.Exists(w => w.Abbr == "KH") && graph.Worlds.Exists(w => w.Abbr == "TF"))
                newcomers = $"POOL{i} ({string.Join(",", graph.Worlds.ConvertAll(w => w.Abbr))})";
            var seen = new HashSet<string>();
            bool fromPool = true;
            foreach (WorldDef world in graph.Worlds)
            {
                fromPool &= WorldDef.ByAbbr(world.Abbr) != null && seen.Add(world.Abbr);
                drawn[world.Abbr] = drawn.GetValueOrDefault(world.Abbr) + 1;
            }
            Expect(graph.Worlds.Count == MapGenTable.RealmCount && fromPool && graph.Worlds[0].Abbr == Home,
                $"pool: seed 'POOL{i}' drew {string.Join(",", graph.Worlds.ConvertAll(w => w.Abbr))}; a run is five different pool worlds, home first");

            foreach (WorldDef world in graph.Worlds)
            {
                int capitals = 0;
                bool banded = true;
                foreach (MapNode node in graph.Nodes)
                {
                    if (node.Zone != world.Abbr || !node.IsCombat) continue;
                    if (node.Level == 4) capitals += node.Kind == NodeKind.Boss && node.Mission == MissionType.Boss ? 1 : 100;
                    banded &= Array.IndexOf(Bands, node.Terrain) >= 0;
                }
                if (capitals != 1 || !banded)
                    _problems.Add($"pool: seed 'POOL{i}', realm {world.Abbr}: {capitals} capital(s), terrain labels valid: {banded}");
            }
        }
        _checks++;
        var never = new List<string>();
        foreach (WorldDef world in WorldDef.Pool)
            if (!drawn.ContainsKey(world.Abbr)) never.Add(world.Abbr);
        Expect(never.Count == 0, $"pool: sixty seeds never drew {string.Join(", ", never)}");

        var tally = new List<string>();
        foreach (WorldDef world in WorldDef.Pool) tally.Add($"{world.Abbr} {drawn.GetValueOrDefault(world.Abbr)}");
        GD.Print($"  run      the pool       {WorldDef.Pool.Count} worlds, five per run, home ({Home}) first · drawn in 60 seeds: {string.Join(" · ", tally)} · closest colours {closestNodePair} ({closestNode:0.00}), land {closestLandPair} ({closestLand:0.00}) · a seed with both new worlds: {newcomers ?? "none in sixty"}");
    }

    private static float Distance(Color a, Color b) =>
        Mathf.Sqrt((a.R - b.R) * (a.R - b.R) + (a.G - b.G) * (a.G - b.G) + (a.B - b.B) * (a.B - b.B));

    /// <summary>
    /// Zone 6 wears the run's worlds (MapGDD §7). For a seed, each of its six combat nodes is
    /// dealt the same map every time it is asked — whatever order the run's worlds are handed
    /// over in — and always a map of one of THAT run's five worlds, for the mission the node
    /// rolled: a boss arena for the core, never one for a gate. Since v0.12.0 every one is
    /// FOUGHT as a boss (the variant's five mini-bosses and its final boss, Docs/Zone6.gdd §3),
    /// and a variant's final boss with an arena of its own is always dealt that one. The rule
    /// asked is the run's own (<see cref="RunState.DealCombatMap"/>), so the two cannot disagree.
    /// </summary>
    private void CheckWhatZoneSixIsDealt()
    {
        const int Seeds = 12;
        var worn = new Dictionary<string, int>();
        var maps = new HashSet<string>();
        int nodes = 0;
        for (int i = 0; i < Seeds; i++)
        {
            string seed = "POOL" + i;
            MapGraph graph = MapGenerator.Generate(seed);
            List<string> worlds = graph.Worlds.ConvertAll(world => world.Abbr);
            var reversed = new List<string>(worlds);
            reversed.Reverse();
            Zone6VariantDef variant = Zone6Table.Variant(Zone6State.VariantFor(seed));

            foreach (MapNode node in graph.Nodes)
            {
                if (node.WorldIndex != -1 || !node.IsCombat) continue;
                nodes++;
                MissionType mission = RunState.EffectiveMission(node);
                string where = $"zone 6: seed '{seed}' {node.Id} ({variant?.Id}, rolled {node.Mission}, fought as {mission})";
                Expect(mission == MissionType.Boss, $"{where}: every zone-6 combat node is a boss fight");
                string goal = CombatMapCatalog.GoalFor(node.Mission);
                CombatMapSelection dealt = RunState.DealCombatMap(seed, node, worlds, variant, node.Mission, node.Terrain);
                Expect(dealt != null, $"{where}: was dealt no map and would open the legacy arena");
                if (dealt == null) continue;

                CombatMapSelection again = RunState.DealCombatMap(seed, node, reversed, variant, node.Mission, node.Terrain);
                string fixedArena = RunState.Zone6RoleOf(node) == Zone6Role.Final ? variant?.FinalArenaMapId : null;
                if (!string.IsNullOrEmpty(fixedArena))
                {
                    Expect(dealt.Document.Id == fixedArena && again?.Document.Id == fixedArena,
                        $"{where}: the final boss must always fight on '{fixedArena}', not '{dealt.Document.Id}'");
                    maps.Add(dealt.Document.Id);
                    continue;
                }
                Expect(again != null && again.AbsolutePath == dealt.AbsolutePath && again.World == dealt.World,
                    $"{where}: was dealt '{dealt.Document.Name}' and then '{again?.Document.Name ?? "nothing"}'; for a seed the choice must be the same every time, whatever order its worlds are listed in");
                Expect(worlds.Contains(dealt.World) && dealt.Document.Worlds.Contains(dealt.World),
                    $"{where}: was dealt '{dealt.Document.Name}' (worlds {string.Join("/", dealt.Document.Worlds)}) as '{dealt.World}'; this run's worlds are {string.Join(",", worlds)}");
                Expect(dealt.Document.Goals.Contains(goal),
                    $"{where}: was dealt '{dealt.Document.Name}' (goals {string.Join("/", dealt.Document.Goals)}), which is not a '{goal}' map");
                Expect(again != null && again.AbsolutePath == dealt.AbsolutePath, $"{where}: the run's rule dealt two different maps");
                worn[dealt.World] = worn.GetValueOrDefault(dealt.World) + 1;
                maps.Add(dealt.Document.Id);
            }
        }

        Expect(nodes == Seeds * 6, $"zone 6: {Seeds} seeds hold {nodes} zone-6 combat nodes; each has five LV5 nodes and a core");
        var never = new List<string>();
        var tally = new List<string>();
        foreach (WorldDef world in WorldDef.Pool)
        {
            if (!worn.ContainsKey(world.Abbr)) never.Add(world.Abbr);
            tally.Add($"{world.Abbr} {worn.GetValueOrDefault(world.Abbr)}");
        }
        Expect(never.Count == 0, $"zone 6: across {Seeds} seeds it never wore {string.Join(", ", never)}");
        GD.Print($"  run      zone 6 dealt   {nodes} zone-6 nodes of {Seeds} seeds, every one fought as a boss: each dealt the same map twice — a map of one of its run's own five worlds for the mission it rolled, or its variant's own final arena · {maps.Count} different maps · worn: {string.Join(" · ", tally)}");
    }

    /// <summary>What a save relies on of the map its seed generates: the realms, and every node's id,
    /// kind, level and mission, and how many roads there are. Positions are left out on purpose — they
    /// are floats, and this must read the same on every machine. The ship a run starts on and its lane
    /// ashore are left out too (v0.22): they are the run's own, added after the generator and saved by
    /// name, and `GameStartCheck` holds them.</summary>
    public static string Signature(MapGraph graph)
    {
        List<MapNode> nodes = graph.Nodes.FindAll(node => !node.IsShip);
        int roads = graph.Edges.FindAll(edge => edge.Kind != MapEdgeKind.SeaLane).Count;
        nodes.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        ulong hash = 14695981039346656037UL;
        void Mix(string text)
        {
            foreach (char c in text) { hash ^= c; hash *= 1099511628211UL; }
            hash ^= '|';
            hash *= 1099511628211UL;
        }
        var worlds = new List<string>();
        foreach (WorldDef world in graph.Worlds) { worlds.Add(world.Abbr); Mix(world.Abbr); }
        foreach (MapNode node in nodes)
        {
            Mix(node.Id);
            Mix(node.Kind.ToString());
            Mix(node.Level.ToString());
            Mix(node.Mission.ToString());
        }
        Mix(roads.ToString());
        return $"{string.Join(",", worlds)} · {nodes.Count} nodes · {roads} roads · {hash:x16}";
    }

    // ---------------------------------------------------------------- 2. saves

    private void CheckSavesKeepTheirWorlds()
    {
        RunState run = RunState.Instance;
        Expect(run != null, "saves: there is no RunState autoload");
        if (run == null) return;

        // A v3 DTO gains the pool of its day.
        var old = new RunSaveData { Version = 3, Seed = "DEBUG" };
        bool migrated = SaveGameService.Migrate(old, out string error);
        Expect(migrated && old.Version == SaveGameService.CurrentVersion
            && string.Join(",", old.WorldPool) == string.Join(",", SaveGameService.WorldPoolBeforeV4),
            $"saves: a version-3 save must migrate to the six-world pool (got '{string.Join(",", old.WorldPool ?? new List<string>())}', {error})");

        // A v3 FILE, as it sits in a player's slot: loads onto the map it was saved on,
        // and stays on it when written again.
        string slotTwo = Path.Combine(SaveGameService.DirectoryOverride, "slot_2.json");
        File.WriteAllText(slotTwo, "{\"version\":3,\"seed\":\"DEBUG\",\"day\":4,\"stamina\":3,\"map\":{\"devouredNodeIds\":[]},"
            + "\"owned\":[{\"id\":\"Pixolotl\",\"hpRatio\":1}],\"activeBuild\":[\"Pixolotl\"]}");
        bool loaded = run.TryLoadRunFromSlot(1, out error);
        Expect(loaded, "saves: a version-3 slot file does not load: " + error);
        if (loaded)
        {
            Expect(Signature(run.Graph) == BeforeV4[0].Signature,
                $"saves: a version-3 save of seed DEBUG woke up on '{Signature(run.Graph)}', not the map it was saved on ('{BeforeV4[0].Signature}')");
            Expect(run.Day == 4, $"saves: the loaded run is on day {run.Day}, not 4");
            Expect(run.SaveActiveRun(out error), "saves: the migrated run does not save: " + error);
            string written = File.ReadAllText(slotTwo);
            Expect(written.Contains("\"version\": 4") && written.Contains("\"worldPool\"") && !written.Contains("\"KH\""),
                "saves: a migrated save must be written as version 4 with its own six-world pool");
            Expect(run.TryLoadRunFromSlot(1, out error) && Signature(run.Graph) == BeforeV4[0].Signature,
                "saves: a migrated save moved to other worlds when loaded a second time");
        }

        CheckSavesFrom(run);

        // A new run records the pool of today and comes back on the same map. The seed is
        // one that draws both new worlds: a run that forgot its pool could not come back.
        bool started = run.StartNewRunInSlot(0, "POOL5", out error);
        Expect(started, "saves: a new run does not start in a slot: " + error);
        if (started)
        {
            string made = Signature(run.Graph);
            Expect(string.Join(",", run.WorldPool) == string.Join(",", WorldDef.PoolAbbrs()),
                $"saves: a new run recorded the pool '{string.Join(",", run.WorldPool)}'");
            Expect(run.TryLoadRunFromSlot(0, out error) && Signature(run.Graph) == made,
                $"saves: a new run did not come back on the map it was made on ({error})");
            Expect(made.Contains("KH") && made.Contains("TF"), $"saves: seed POOL5 is meant to draw both new worlds; it drew {made.Split(' ')[0]}");
            GD.Print($"  run      saves          a version-3 save of DEBUG wakes up on {BeforeV4[0].Signature.Split(' ')[0]} · a new run records all {run.WorldPool.Count} worlds · POOL5 drew {made.Split(' ')[0]} and came back on it");
        }
    }

    /// <summary>`-- --saves=dir`: real slot files, copied and loaded in the scratch folder.</summary>
    private void CheckSavesFrom(RunState run)
    {
        string source = null;
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--saves=", StringComparison.Ordinal)) source = arg.Substring("--saves=".Length).Trim('"');
        if (string.IsNullOrWhiteSpace(source)) return;
        Expect(Directory.Exists(source), $"saves: '{source}' is not a folder");
        if (!Directory.Exists(source)) return;

        for (int slot = 0; slot < SaveGameService.SlotCount; slot++)
        {
            string name = $"slot_{slot + 1}.json";
            string original = Path.Combine(source, name);
            if (!File.Exists(original)) continue;
            File.Copy(original, Path.Combine(SaveGameService.DirectoryOverride, name), overwrite: true);

            bool read = SaveGameService.TryRead(slot, out RunSaveData save, out string error);
            Expect(read, $"saves: {name} does not read: {error}");
            if (!read) continue;
            bool loaded = run.TryLoadRunFromSlot(slot, out error);
            Expect(loaded, $"saves: {name} (seed {save.Seed}) does not load: {error}");
            if (!loaded) continue;

            var mentioned = new List<string>();
            mentioned.AddRange(save.VisitedNodeIds ?? new List<string>());
            mentioned.AddRange(save.CompletedNodeIds ?? new List<string>());
            mentioned.AddRange(save.MundaneShelterIds ?? new List<string>());
            mentioned.AddRange(save.ResolvedEventIds ?? new List<string>());
            mentioned.AddRange(save.Map?.DevouredNodeIds ?? new List<string>());
            if (!string.IsNullOrEmpty(save.CurrentNodeId)) mentioned.Add(save.CurrentNodeId);
            if (!string.IsNullOrEmpty(save.PreviousNodeId)) mentioned.Add(save.PreviousNodeId);
            var lost = new List<string>();
            foreach (string id in mentioned)
                if (run.FindNode(id) == null && !lost.Contains(id)) lost.Add(id);
            Expect(lost.Count == 0, $"saves: {name} (seed {save.Seed}) mentions {lost.Count} node(s) its map no longer has — e.g. {string.Join(", ", lost.GetRange(0, Math.Min(4, lost.Count)))}");
            Expect(string.IsNullOrEmpty(save.CurrentNodeId) || run.CurrentNodeId == save.CurrentNodeId,
                $"saves: {name} was saved standing on {save.CurrentNodeId} and wakes up on {run.CurrentNodeId}");
            GD.Print($"  run      your save      {name}: seed {save.Seed}, day {save.Day} — wakes up on {string.Join(",", run.Graph.Worlds.ConvertAll(w => w.Abbr))}, standing on {run.CurrentNodeId}; all {mentioned.Count} nodes it mentions exist");
            File.Delete(Path.Combine(SaveGameService.DirectoryOverride, name));
        }
    }

    // ---------------------------------------------------------------- 3. every shipped map

    private static CharacterController Player(SceneTree tree) =>
        tree.GetFirstNodeInGroup(CombatTargets.PlayerGroup) as CharacterController;

    private static CharacterController BossOf(SceneTree tree)
    {
        foreach (Node node in tree.GetNodesInGroup(CombatTargets.EnemyGroup))
            if (node is CharacterController { Side: CombatSide.Foe } boss && !boss.IsDefeated) return boss;
        return null;
    }

    /// <summary>The player is somewhere a fight can happen: inside the map and not falling
    /// through it. (Undersea, a body sinks slowly to the floor; it is never "falling out".)</summary>
    private void ExpectPlayerStands(string where, GameManager arena, CharacterController player)
    {
        Expect(player != null && !player.IsDefeated, $"{where}: there is no living player");
        if (player == null) return;
        Vector2 size = arena.AuthoredMapSize;
        Vector2 at = player.GlobalPosition;
        Expect(at.X > 0f && at.X < size.X && at.Y > 0f && at.Y < size.Y,
            $"{where}: the player is at ({M(at.X)}, {M(at.Y)}) m, outside the {M(size.X)} × {M(size.Y)} m map");
        Expect(player.IsOnFloor() || Mathf.Abs(player.Velocity.Y) < Units.Px(4f),
            $"{where}: the player is falling at {M(player.Velocity.Y)} m/s a second after entering");
    }

    private async Task EnterEveryShippedMap()
    {
        string directory = ProjectSettings.GlobalizePath("res://Maps");
        string[] paths = Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly);
        Array.Sort(paths, StringComparer.Ordinal);
        int entered = 0, arenas = 0, fought = 0, realmsBuilt = 0;
        var scene = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn");

        for (int i = 0; i < paths.Length; i++)
        {
            MapDocument doc = CombatMapCatalog.LoadDocument(paths[i]);
            string name = Path.GetFileName(paths[i]);
            Expect(doc != null, $"maps: {name} does not load");
            if (doc == null) continue;
            bool bossMap = doc.Goals != null && doc.Goals.Contains(CombatMapGoals.Boss);
            // A map that serves bosses and ordinary missions is entered as a boss fight.
            MissionType mission = bossMap ? MissionType.Boss : Ordinary[i % Ordinary.Length];

            var arena = scene.Instantiate<GameManager>();
            arena.DebugMission = mission;
            arena.DebugNodeLevel = bossMap ? 4 : doc.HardshipLevels is { Count: > 0 } ? doc.HardshipLevels[0] : 1 + i % 3;
            arena.DebugBossId = bossMap ? BossTable.StandIn.Id : "";
            arena.DebugCombatMapPath = paths[i];
            arena.PreCombatCountdownSeconds = 0.2f;
            AddChild(arena);
            await Ticks(70);

            string where = $"maps: {name} ({mission})";
            Expect(arena.UsesAuthoredMap, $"{where}: the arena fell back to the legacy stage");
            Expect(arena.CurrentMission is { Status: MissionStatus.Running }, $"{where}: the mission is not running a second in");
            ExpectPlayerStands(where, arena, Player(GetTree()));
            if (bossMap)
            {
                arenas++;
                CharacterController boss = BossOf(GetTree());
                // The arena built the boss's realms before the countdown ended (Realms.gdd §15).
                var spaces = arena.GetNodeOrNull<ArenaRealmSpaces>("RealmSpaces");
                int wanted = RealmTable.SourcesOf(BossTable.StandIn.Id).Count;
                int built = 0;
                if (spaces != null) foreach (ArenaRealmSpaces.Prepared prepared in spaces.Spaces) if (prepared.Space.Def.Id == RealmTable.BlackPrisonId) built++;
                Expect(wanted > 0 && built >= 1, $"{where}: the arena must have built BOSS PumpKing's Black Prison before the fight ({built} built)");
                if (built > 0) realmsBuilt++;
                Expect(arena.LevelGoalPoints.Count >= 2, $"{where}: a boss arena needs two perches (Level Goal markers); it has {arena.LevelGoalPoints.Count}");
                Expect(boss != null, $"{where}: no boss was staged");
                if (boss != null)
                {
                    float off = float.MaxValue;
                    foreach (Vector2 perch in arena.LevelGoalPoints) off = Mathf.Min(off, boss.GlobalPosition.DistanceTo(perch));
                    Expect(off < Units.Px(1.5f) && boss.IsOnFloor(), $"{where}: the boss is {M(off)} m from its nearest perch, on the floor: {boss.IsOnFloor()}");
                    if (arena.LevelGoalPoints.Count >= 2)
                    {
                        float apart = arena.LevelGoalPoints[0].DistanceTo(arena.LevelGoalPoints[1]);
                        // A Soul Form flight is 4 s at 10.5 m/s since v0.15 round 2: about 30 m with the climb.
                        Expect(apart < Units.Px(32f), $"{where}: its two perches are {M(apart)} m apart; a Soul Form flight covers about 30 m with the climb");
                    }

                    // And he fights there: with a player who only stands, he must get a head
                    // away within half a minute, on every realm's arena — the sea included.
                    CharacterController hero = Player(GetTree());
                    if (hero != null) hero.Invincible = true;
                    bool threw = false;
                    for (int t = 0; t < 60 * 30 && !threw && GodotObject.IsInstanceValid(boss); t++)
                    {
                        await Ticks(1);
                        threw = boss is PumpKing { HasLiveHead: true };
                    }
                    Expect(threw, $"{where}: in 30 s the boss never threw his head");
                    if (GodotObject.IsInstanceValid(boss))
                    {
                        Vector2 size = arena.AuthoredMapSize, at = boss.GlobalPosition;
                        Expect(at.X > 0f && at.X < size.X && at.Y > 0f && at.Y < size.Y, $"{where}: the boss ended up at ({M(at.X)}, {M(at.Y)}) m, outside the map");
                    }
                    if (threw) fought++;
                }
            }
            entered++;
            arena.QueueFree();
            await Ticks(3);
        }
        GD.Print($"  run      every map      {entered} shipped maps entered: the player stands and the mission runs on each · {arenas} boss arenas each stage the boss on a perch, and on {fought} of them he gets a head away at a player who only stands · on {realmsBuilt} the arena built his Black Prison before the fight");
    }

    /// <summary>The LV6 core's boss: still the stand-in crab (FOES.gdd §8.1).</summary>
    private static BossCrab StandIn(SceneTree tree)
    {
        foreach (string group in new[] { CombatTargets.EnemyGroup, "foe" })
            foreach (Node node in tree.GetNodesInGroup(group))
                if (node is BossCrab crab && GodotObject.IsInstanceValid(crab) && !crab.IsQueuedForDeletion()) return crab;
        return null;
    }

    /// <summary>
    /// The LV6 core is dealt a boss arena of one of the run's worlds (MapGDD §7), and its boss
    /// is still the stand-in crab — which until zone 6 was dealt maps had only ever stood in
    /// the legacy arena. Any of the boss arenas can be the core's: on each one the stand-in
    /// must be staged on a perch, come to rest on a floor, and stay inside the map.
    /// </summary>
    private async Task StandInOnEveryBossArena()
    {
        string directory = ProjectSettings.GlobalizePath("res://Maps");
        string[] paths = Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly);
        Array.Sort(paths, StringComparer.Ordinal);
        var scene = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn");
        int arenas = 0, stood = 0;

        foreach (string path in paths)
        {
            MapDocument doc = CombatMapCatalog.LoadDocument(path);
            if (doc?.Goals == null || !doc.Goals.Contains(CombatMapGoals.Boss)) continue;
            arenas++;
            string where = $"maps: {Path.GetFileName(path)} (the core's stand-in)";

            var arena = scene.Instantiate<GameManager>();
            arena.DebugMission = MissionType.Boss;
            arena.DebugNodeLevel = 6;
            arena.DebugBossId = "";                       // the core names no boss: the stand-in is fielded
            arena.DebugCombatMapPath = path;
            arena.PreCombatCountdownSeconds = 0.2f;
            AddChild(arena);

            BossCrab crab = null;
            for (int t = 0; t < 240 && crab == null; t++)
            {
                await Ticks(1);
                crab = StandIn(GetTree());
            }
            Expect(arena.UsesAuthoredMap && arena.CurrentMission is BossMission { IsFinalBoss: true },
                $"{where}: the arena is not a final-boss fight on the authored map");
            Expect(crab != null, $"{where}: no stand-in boss was staged");
            if (crab != null)
            {
                float off = float.MaxValue;
                foreach (Vector2 perch in arena.LevelGoalPoints) off = Mathf.Min(off, crab.GlobalPosition.DistanceTo(perch));
                Expect(off < Units.Px(2.5f), $"{where}: the stand-in was staged {M(off)} m from the nearest perch");

                bool rests = false;
                for (int t = 0; t < 60 * 6 && !rests && GodotObject.IsInstanceValid(crab); t++)
                {
                    await Ticks(1);
                    rests = crab.IsOnFloor();
                }
                Vector2 size = arena.AuthoredMapSize, at = GodotObject.IsInstanceValid(crab) ? crab.GlobalPosition : Vector2.Zero;
                bool inside = at.X > 0f && at.X < size.X && at.Y > 0f && at.Y < size.Y;
                Expect(rests && inside, $"{where}: the stand-in is at ({M(at.X)}, {M(at.Y)}) m of a {M(size.X)} × {M(size.Y)} m map, on a floor: {rests}");
                if (rests && inside) stood++;
            }
            arena.QueueFree();
            await Ticks(3);
        }
        GD.Print($"  run      the stand-in   on {stood} of {arenas} boss arenas the core's stand-in crab is staged on a perch and stands inside the map");
    }

    // ---------------------------------------------------------------- 4. the walk

    private async Task<T> SceneIs<T>(int budgetTicks) where T : Node
    {
        for (int i = 0; i < budgetTicks; i++)
        {
            if (GetTree().CurrentScene is T scene && scene.IsNodeReady()) return scene;
            await Ticks(1);
        }
        return null;
    }

    /// <summary>A seed whose run includes this world (the home world is in every run).</summary>
    private static string SeedWith(string abbr)
    {
        for (int i = 0; i < 200; i++)
        {
            string seed = $"WALK{abbr}{i}";
            foreach (WorldDef world in MapGenerator.Generate(seed).Worlds)
                if (world.Abbr == abbr) return seed;
        }
        return null;
    }

    /// <summary>Enters a node the way the map screen does and waits for its arena.</summary>
    private async Task<GameManager> Enter(string where, MapNode node)
    {
        RunState run = RunState.Instance;
        run.BeginAdventure(node.Id);
        // The scene swap is deferred: wait for an arena that belongs to THIS adventure.
        GameManager arena = null;
        for (int i = 0; i < 600 && arena == null; i++)
        {
            await Ticks(1);
            if (GetTree().CurrentScene is GameManager current && current.IsNodeReady()
                && run.CurrentAdventure?.NodeId == node.Id && current.CurrentMission != null
                && current != _lastArena) arena = current;
        }
        Expect(arena != null, $"{where}: entering {node.Id} never reached the arena");
        _lastArena = arena ?? _lastArena;
        return arena;
    }

    private GameManager _lastArena;

    /// <summary>Waits for the arena of a node some other path (a resume) is opening.</summary>
    private async Task<GameManager> ArenaFor(string nodeId)
    {
        RunState run = RunState.Instance;
        for (int i = 0; i < 600; i++)
        {
            await Ticks(1);
            if (GetTree().CurrentScene is GameManager current && current.IsNodeReady()
                && run.CurrentAdventure?.NodeId == nodeId && current.CurrentMission != null && current != _lastArena)
            {
                _lastArena = current;
                return current;
            }
        }
        return null;
    }

    /// <summary>
    /// THE VOID's phantoms through real scene changes (ITEMS.gdd §7.2, v0.12.8): entering a
    /// combat node draws a phantom one road nearer; a battle left with Save &amp; Quit before its goal
    /// resolved is not saved (v0.22, NODES §7.5), so the phantom is back where it stood, Continue opens
    /// on the map, and the challenge taken again draws it its one road again; and a phantom that
    /// arrives touches the party before the fight.
    /// </summary>
    private async Task WalkThePhantoms()
    {
        RunState run = RunState.Instance;
        run.NewRun("WALKPHANTOMS");
        run.AddItem(RunState.VoidItemId);
        MapNode fight = null, haunt = null;
        foreach (MapNode node in run.Graph.Nodes)
        {
            if (node.Kind != NodeKind.Combat || node.Devoured || node.WorldIndex != 0) continue;
            foreach ((MapNode other, int roads) in ItemLedger.Distances(run.Graph, node))
                if (roads == 2 && !other.Devoured) { haunt = other; break; }
            if (haunt != null) { fight = node; break; }
        }
        Expect(fight != null, "phantoms: no home combat node with a node two roads away");
        if (fight == null) return;
        string where = $"phantoms: {fight.Id}";
        int RoadsLeft() => run.Ledger.Phantoms.Count == 1
            ? ItemLedger.Distances(run.Graph, fight).GetValueOrDefault(run.FindNode(run.Ledger.Phantoms[0]), -1) : -1;
        ProtagonistState lead = run.FindProtagonist(run.ActiveBuild[0]);
        run.Ledger.Phantoms.Clear();
        run.Ledger.Phantoms.Add(haunt.Id);

        GameManager arena = await Enter(where, fight);
        if (arena == null) return;
        Expect(RoadsLeft() == 1 && Mathf.IsEqualApprox(lead.HpRatio, 1f) && run.LastPhantomNote.Length == 0,
            $"{where}: the challenge must draw the phantom one road nearer without touching (roads {RoadsLeft()}, HP {lead.HpRatio:0.00})");

        // Save & Quit mid-battle: nothing of the fight is kept (v0.22). The slot holds the run from
        // before the challenge — the phantom back where it stood, the node not entered — and Continue
        // opens on the map. The challenge taken again is a new one: the phantom takes its road, once.
        Expect(run.SaveAndQuit(fightUnfinished: true), $"{where}: Save & Quit in battle failed");
        await Ticks(5);
        Expect(run.TryLoadRunFromSlot(run.ActiveSaveSlot, out string error), $"{where}: the save from before the battle did not load: {error}");
        // A load regenerates the graph: every MapNode held from before it is a stranger to the
        // new one (its edges are keyed by node), so look the fight up again by id.
        fight = run.FindNode(fight.Id);
        lead = run.FindProtagonist(run.ActiveBuild[0]);
        Expect(RoadsLeft() == 2 && !run.VisitedNodeIds.Contains(fight.Id) && run.Stamina == RunState.MaxStamina && Mathf.IsEqualApprox(lead.HpRatio, 1f),
            $"{where}: a battle quit undecided must leave the run as it was before the challenge (roads {RoadsLeft()}, visited {run.VisitedNodeIds.Contains(fight.Id)}, stamina {run.Stamina})");
        run.ResumeLoadedRun();
        Expect(await SceneIs<MapController>(600) != null && run.CurrentAdventure == null, $"{where}: Continue must open on the map, never in the battle");
        GameManager resumed = await Enter(where, fight);
        Expect(resumed != null, $"{where}: the battle could not be challenged again");
        Expect(RoadsLeft() == 1 && Mathf.IsEqualApprox(lead.HpRatio, 1f),
            $"{where}: challenged again, the phantom must take its one road once more without touching (roads {RoadsLeft()}, HP {lead.HpRatio:0.00})");

        // A phantom one road from a node you challenge reaches you: a quarter of every fighter's HP.
        MapNode next = null;
        MapNode at = run.FindNode(run.Ledger.Phantoms[0]);
        foreach (MapEdge edge in run.Graph.EdgesOf(at))
        {
            MapNode other = edge.Other(at);
            if (other.Kind == NodeKind.Combat && !other.Devoured && other != fight) { next = other; break; }
        }
        if (next == null)
        {
            next = fight;   // the phantom stands beside the fight it came for
            run.CompletedNodeIds.Remove(fight.Id);
        }
        GameManager touched = await Enter($"phantoms: {next.Id}", next);
        Expect(touched != null && run.Ledger.Phantoms.Count == 0 && Mathf.IsEqualApprox(lead.HpRatio, 1f - ItemLedger.PhantomTouchHpShare)
               && run.LastPhantomNote.Length > 0,
            $"phantoms: {next.Id}: a phantom one road away must reach you and touch the party for a quarter of its HP ({run.Ledger.Phantoms.Count} left, HP {lead.HpRatio:0.00})");
        GD.Print($"  run      phantoms       a challenge draws THE VOID's phantom a road nearer; a battle quit undecided is not saved (the phantom back where it stood, Continue on the map); its touch costs {ItemLedger.PhantomTouchHpShare:P0} HP");
    }

    /// <summary>
    /// Each protagonist's own ult ring, kept from fight to fight (the owner, v0.12.13), through
    /// real scene changes: a new run starts empty; a Tab switch brings in the other fighter's own
    /// ring and leaves the first one's with them; winning, the day's end, its save and a load keep
    /// both; the next fight opens with the lead's ring as they left it.
    /// </summary>
    private async Task WalkTheUltRings()
    {
        RunState run = RunState.Instance;
        run.NewRun("WALKULT");
        run.DebugRecruitAll();
        Expect(run.TrySetActiveBuild(new[] { "Pomegraknight", "PumpKing" }, out string teamError), $"ult rings: the party could not be set: {teamError}");
        var fights = run.Graph.Nodes.FindAll(node => node.Kind == NodeKind.Combat && !node.Devoured && node.WorldIndex == 0);
        Expect(fights.Count >= 2, $"ult rings: the home world has {fights.Count} combat node(s); the walk needs two");
        if (fights.Count < 2) return;
        string firstId = fights[0].Id, nextId = fights[1].Id;
        ProtagonistState Lead() => run.FindProtagonist("Pomegraknight");
        ProtagonistState Second() => run.FindProtagonist("PumpKing");

        GameManager arena = await Enter($"ult rings: {firstId}", fights[0]);
        if (arena == null) return;
        CharacterController lead = Player(GetTree());
        Expect(lead is Pomegraknight && lead.UltCharge == 0f, $"ult rings: a new run's lead must be Pomegraknight with an empty ring ({lead?.Name}: {lead?.UltCharge:0})");
        lead?.GainUltCharge(600f);

        Input.ActionPress("switch_protagonist");
        await Ticks(3);
        Input.ActionRelease("switch_protagonist");
        await Ticks(10);
        CharacterController second = Player(GetTree());
        Expect(second is PumpKing && second != lead && second.UltCharge == 0f && Mathf.IsEqualApprox(Lead().UltCharge, 600f),
            $"ult rings: switched in, PumpKing must bring his own empty ring and leave Pomegraknight's 600 with her (he has {second?.UltCharge:0}, she keeps {Lead().UltCharge:0})");
        second?.GainUltCharge(250f);

        arena.CurrentMission.DebugForceComplete();
        for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
        Expect(arena.GoalResolved && Mathf.IsEqualApprox(Lead().UltCharge, 600f) && Mathf.IsEqualApprox(Second().UltCharge, 250f),
            $"ult rings: winning must keep both rings (Pomegraknight {Lead().UltCharge:0} of 600, PumpKing {Second().UltCharge:0} of 250)");
        run.EndDay();
        Expect(await SceneIs<MapController>(600) != null, "ult rings: the day did not end back on the map");
        Expect(Mathf.IsEqualApprox(Lead().UltCharge, 600f) && Mathf.IsEqualApprox(Second().UltCharge, 250f),
            $"ult rings: the day's end must not clear them (Pomegraknight {Lead().UltCharge:0}, PumpKing {Second().UltCharge:0})");

        Expect(run.TryLoadRunFromSlot(run.ActiveSaveSlot, out string error), $"ult rings: the run did not load from its day-end save: {error}");
        Expect(Mathf.IsEqualApprox(Lead().UltCharge, 600f) && Mathf.IsEqualApprox(Second().UltCharge, 250f),
            $"ult rings: a save and a load must keep them (Pomegraknight {Lead().UltCharge:0}, PumpKing {Second().UltCharge:0})");
        run.ResumeLoadedRun();
        await SceneIs<MapController>(600);

        GameManager next = await Enter($"ult rings: {nextId}", run.FindNode(nextId));
        CharacterController back = Player(GetTree());
        Expect(next != null && back is Pomegraknight && Mathf.IsEqualApprox(back.UltCharge, 600f),
            $"ult rings: the next fight must open with the lead's own ring ({back?.Name}: {back?.UltCharge:0} of 600)");
        GD.Print("  run      ult rings      each fighter keeps their own ring: through a switch, a won fight, the day's end, a save and a load, into the next fight");
    }

    private async Task WalkEveryWorld()
    {
        RunState run = RunState.Instance;
        // One day band per world, so the boss is met on every band of FOES.gdd §2.
        int[] bossDays = { 1, 11, 21, 31, 36, 41, 45, 8 };
        var bossLines = new List<string>();
        int nodesWalked = 0, stopsWalked = 0;

        for (int w = 0; w < WorldDef.Pool.Count; w++)
        {
            WorldDef world = WorldDef.Pool[w];
            string seed = SeedWith(world.Abbr);
            Expect(seed != null, $"walk: no seed among 200 draws {world.Abbr}");
            if (seed == null) continue;
            run.NewRun(seed);

            var cities = new List<MapNode>();
            MapNode capital = null;
            foreach (MapNode node in run.Graph.Nodes)
            {
                if (node.Zone != world.Abbr || !node.IsCombat) continue;
                if (node.Level == 4) capital = node;
                else if (node.Level <= 3) cities.Add(node);
            }
            cities.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            Expect(cities.Count >= Bands.Length && capital != null, $"walk: {world.Abbr} has {cities.Count} cities and {(capital == null ? "no" : "a")} capital");
            if (cities.Count < Bands.Length || capital == null) continue;

            // Three cities, one per altitude band. The overworld hands out bands from its
            // height field and missions from a roll; a seed may not hold every pair, so the
            // node is given the band and the mission this step is about.
            for (int b = 0; b < Bands.Length; b++)
            {
                MapNode node = cities[b * (cities.Count - 1) / (Bands.Length - 1)];   // first, middle, last: levels differ
                node.Terrain = Bands[b];
                node.Mission = Ordinary[(w + b) % Ordinary.Length];
                int day = run.Day;
                string where = $"walk: {world.Abbr} {node.Id} ({Bands[b]}, {node.Mission}, day {day})";

                GameManager arena = await Enter(where, node);
                if (arena == null) continue;
                await Ticks(60 * 4);                                             // past the 3 s countdown

                AdventureContext adventure = run.CurrentAdventure;
                MapDocument dealt = CombatMapCatalog.LoadDocument(adventure?.CombatMapPath);
                Expect(dealt != null && arena.UsesAuthoredMap, $"{where}: no shipped map was dealt (the legacy stage opened)");
                if (dealt != null)
                {
                    string terrain = (dealt.Terrain ?? "").Trim();
                    Expect(dealt.Worlds.Contains(world.Abbr) && (terrain == "*" || terrain == Bands[b]),
                        $"{where}: was dealt '{dealt.Name}' (worlds {string.Join(",", dealt.Worlds)}, terrain {terrain})");
                }
                // The Kingdom of Horror's high ground is its castle, scored as the Hollow Castle
                // (KingdomOfHorror.gdd §2.5); every other fight as the world it is in.
                string tag = world.Abbr == "KH" && Bands[b] == CombatMapTerrain.High ? "HC" : world.Abbr;
                Expect(arena.ArenaTag == tag, $"{where}: the fight on '{dealt?.Name}' is tagged '{arena.ArenaTag}' for its music and effects; it must be '{tag}'");
                Expect(arena.FoeLevel == FoeStats.LevelForDay(day), $"{where}: foe level {arena.FoeLevel}, the day gives {FoeStats.LevelForDay(day)}");
                Expect(arena.CurrentMission is { Status: MissionStatus.Running }, $"{where}: the mission is not running");
                ExpectPlayerStands(where, arena, Player(GetTree()));
                ExpectRealmLaw(where, world.Abbr, arena, Player(GetTree()));

                arena.CurrentMission.DebugForceComplete();
                for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
                Expect(arena.GoalResolved && run.CompletedNodeIds.Contains(node.Id), $"{where}: reaching the goal did not complete the node");

                run.EndDay();
                MapController map = await SceneIs<MapController>(600);
                Expect(map != null && !run.RunFinished, $"{where}: ending the day did not return to the map (run finished: {run.RunFinished})");
                Expect(run.Day == day + 1, $"{where}: the day went from {day} to {run.Day}");
                Expect(File.Exists(Path.Combine(SaveGameService.DirectoryOverride, "slot_1.json")), $"{where}: the day end wrote no checkpoint");
                nodesWalked++;
                if (map == null) break;
                await ExpectTornPages(where, map);
            }

            // The stops between fights: a Transportation Hub and an event, in this world.
            foreach ((NodeKind kind, string what) in new[] { (NodeKind.TransportHub, "hub"), (NodeKind.Event, "event") })
            {
                MapNode stop = null;
                foreach (MapNode node in run.Graph.Nodes)
                    if (node.Zone == world.Abbr && node.Kind == kind && (stop == null || string.CompareOrdinal(node.Id, stop.Id) < 0)) stop = node;
                Expect(stop != null, $"walk: {world.Abbr} has no {what}");
                if (stop == null) continue;
                run.BeginAdventure(stop.Id);
                Node scene = kind == NodeKind.TransportHub ? await SceneIs<ShelterController>(600) : await SceneIs<EventController>(600);
                Expect(scene != null, $"walk: {world.Abbr} {stop.Id}: entering the {what} did not open its scene");
                run.ReturnToMap();
                MapController back = await SceneIs<MapController>(600);
                Expect(back != null, $"walk: {world.Abbr} {stop.Id}: leaving the {what} did not return to the map");
                if (back != null) await ExpectTornPages($"walk: {world.Abbr} {stop.Id}: back from the {what}", back);
                stopsWalked++;
            }

            // The capital: this world's boss, met on its own day band.
            {
                run.Day = bossDays[w];
                FoeStats.LevelStats level = FoeStats.ForLevel(FoeStats.LevelForDay(run.Day));
                BossDef def = BossTable.ForWorld(world.Abbr);
                capital.Terrain = Bands[w % Bands.Length];
                string where = $"walk: {world.Abbr} {capital.Id} (boss, day {run.Day})";

                GameManager arena = await Enter(where, capital);
                if (arena == null) continue;
                var mission = arena.CurrentMission as BossMission;
                for (int i = 0; i < 600 && mission is { FieldsRealBoss: false }; i++) await Ticks(1);
                await Ticks(40);
                CharacterController boss = BossOf(GetTree());

                MapDocument dealt = CombatMapCatalog.LoadDocument(run.CurrentAdventure?.CombatMapPath);
                Expect(dealt != null && dealt.Goals.Contains(CombatMapGoals.Boss) && dealt.Worlds.Contains(world.Abbr),
                    $"{where}: the boss was dealt '{dealt?.Name ?? "no map"}', not this world's boss arena");
                Expect(arena.BossId == def.Id && mission is { FieldsRealBoss: true } && boss != null,
                    $"{where}: the 4-1 must field {def.DisplayName} (arena names '{arena.BossId}', staged: {boss != null})");
                Expect(arena.FoeLevel == level.Level, $"{where}: foe level {arena.FoeLevel}, the day gives {level.Level}");
                if (boss != null && mission != null)
                {
                    float hp = def.BaseHp * level.HpMult;
                    float damage = def.DamageScale * level.AtkMult;
                    Expect(Mathf.IsEqualApprox(boss.MaxHP, hp) && Mathf.IsEqualApprox(boss.CurrentHP, hp),
                        $"{where}: the boss has {boss.CurrentHP:0}/{boss.MaxHP:0} HP; its row gives {def.BaseHp:0} × {level.HpMult} = {hp:0} at foe level {level.Level}");
                    BossBarState? bar = mission.BossBar;
                    Expect(bar is { Alive: true } b && Mathf.IsEqualApprox(b.MaxHp, boss.MaxHP) && Mathf.IsEqualApprox(b.Hp, boss.CurrentHP)
                           && b.FaceId == def.ProtagonistId && !mission.HasSecondaryBar,
                        $"{where}: the boss bar reads {bar?.Hp:0}/{bar?.MaxHp:0} with {bar?.FaceId ?? "no"} face (old bar shown: {mission.HasSecondaryBar}), the boss has {boss.CurrentHP:0}/{boss.MaxHP:0} and is {def.ProtagonistId}");
                    Expect(Mathf.IsEqualApprox(boss.DamageDealtScale, damage),
                        $"{where}: the boss deals ×{boss.DamageDealtScale:0.00}; its row gives {def.DamageScale} × {level.AtkMult} = ×{damage:0.00}");
                    Expect(Mathf.IsEqualApprox(mission.TimeRemaining, MissionTable.BossTimeLimit(4), 2f),
                        $"{where}: the boss timer reads {mission.TimeRemaining:0} s; an LV4 boss is {MissionTable.BossTimeLimit(4):0} s");
                    ExpectPlayerStands(where, arena, Player(GetTree()));
                    ExpectRealmLaw(where, world.Abbr, arena, Player(GetTree()));
                    ExpectRealmLaw(where + " (the boss)", world.Abbr, arena, boss);
                    bossLines.Add($"{world.Abbr} day {run.Day} L{level.Level}: {boss.MaxHP:0} HP ×{boss.DamageDealtScale:0.00}");

                    // Beating him: the node completes, the first capital of the home realm
                    // yields TwistedReality, and the REALM's own protagonist joins, once —
                    // whichever kit held the capital (NODES §4.5, v0.12.9: a run starts with
                    // one fighter; the stand-in PumpKing beaten in the Banboo Maze brings Sifu
                    // Pangda, not himself). A realm with no protagonist yet recruits nobody.
                    string recruit = WorldDef.HomeProtagonistOf(world.Abbr);
                    bool owned = recruit != null && run.FindProtagonist(recruit) != null;
                    bool kitOwned = run.FindProtagonist(def.ProtagonistId) != null;
                    int roster = run.Owned.Count;
                    Expect(arena.RecruitId == (recruit ?? ""), $"{where}: the arena would recruit '{arena.RecruitId}'; {world.Abbr}'s own is '{recruit ?? "nobody"}'");
                    arena.CurrentMission.DebugForceComplete();
                    for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
                    Expect(arena.GoalResolved && run.CompletedNodeIds.Contains(capital.Id), $"{where}: beating the boss did not complete the capital");
                    Expect((recruit == null || run.FindProtagonist(recruit) != null) && run.Owned.Count == roster + (recruit == null || owned ? 0 : 1),
                        $"{where}: beating the capital must put {recruit ?? "nobody"} on the roster once (was owned: {owned}; roster {roster} → {run.Owned.Count})");
                    if (def.ProtagonistId != recruit)
                        Expect((run.FindProtagonist(def.ProtagonistId) != null) == kitOwned,
                            $"{where}: the stand-in's own protagonist ({def.ProtagonistId}) joined — the recruit belongs to the realm, not the kit");
                    if (world.Abbr == Home)
                        Expect(run.HasTwistedReality(), $"{where}: the home realm's capital must yield TwistedReality");
                }
                nodesWalked++;
            }
        }

        GD.Print($"  run      the walk       {nodesWalked} fights entered through the run across {WorldDef.Pool.Count} worlds — each altitude band and each capital — and played to their goal · {stopsWalked} hubs and events opened");
        GD.Print($"  run      the run map    opened on the torn pages {_mapsOnPages} times; {_islandReused} of those returns kept the island the run had already cut");
        GD.Print($"  run      boss by day    {string.Join(" · ", bossLines)}");
    }

    /// <summary>A realm's law (MapGDD §2.3) is on every fighter in its realm's fights — the
    /// player's and a boss alike — and shown on the HUD; a realm with no law yet shows none.</summary>
    private void ExpectRealmLaw(string where, string world, GameManager arena, CharacterController body)
    {
        RealmLawDef law = RealmLawTable.ForWorld(world);
        Expect(arena.Rules.HasLaw == (law != null) && (law == null || arena.Rules.LawId == law.Id),
            $"{where}: the fight carries {(arena.Rules.HasLaw ? arena.Rules.LawId : "no law")}; {world}'s realm has {law?.Id ?? "none"}");
        if (body == null) return;
        int jumps = law?.ExtraJumps ?? 0;
        float height = law?.JumpHeightScale ?? 1f;
        Expect(body.ExtraJumps == jumps && Mathf.IsEqualApprox(body.JumpHeightScale, height),
            $"{where}: {body.Name} has {body.ExtraJumps} extra jump(s) at ×{body.JumpHeightScale:0.00} height; {world}'s law gives {jumps} at ×{height:0.00}");
        string shown = arena.GetNodeOrNull<global::Hud>("Hud")?.RulesText ?? "";
        Expect(law == null ? shown.Length == 0 : shown.Contains(law.Line), $"{where}: the HUD shows '{shown}'");
    }

    // ---------------------------------------------------------------- 5. Cloud Court

    private const string CloudCourtMapId = "cloud_court_heavens_pl";

    /// <summary>
    /// Cloud Court is the Palace of LOOING's sky district (style bible §7C): a Palace node on
    /// high ground may be dealt it. This finds a run with such a node — its own band, its own
    /// mission, nothing written onto it — and goes in the way the map screen does.
    /// </summary>
    private async Task WalkToTheCloudCourt()
    {
        RunState run = RunState.Instance;
        string seed = null, nodeId = null;
        for (int i = 0; i < 300 && seed == null; i++)
        {
            string candidate = "COURT" + i;
            MapGraph graph = MapGenerator.Generate(candidate);
            if (!graph.Worlds.Exists(world => world.Abbr == "PL")) continue;
            List<MapNode> high = graph.Nodes.FindAll(node =>
                node.Zone == "PL" && node.IsCombat && node.Level <= 3 && node.Terrain == CombatMapTerrain.High);
            high.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (MapNode node in high)
            {
                CombatMapSelection dealt = CombatMapCatalog.Select(candidate, node.Id, node.Zone, node.Level, node.Mission, node.Terrain);
                if (dealt?.Document.Id != CloudCourtMapId) continue;
                seed = candidate;
                nodeId = node.Id;
                break;
            }
        }
        Expect(seed != null, "cloud court: in 300 seeds no high-ground Palace of LOOING node is dealt Cloud Court; no run can open it");
        if (seed == null) return;

        run.NewRun(seed);
        MapNode city = run.FindNode(nodeId);
        string where = $"cloud court: seed '{seed}' {nodeId} ({city.Terrain}, {city.Mission})";
        GameManager arena = await Enter(where, city);
        if (arena == null) return;
        await Ticks(60 * 4);                                                 // past the 3 s countdown

        AdventureContext adventure = run.CurrentAdventure;
        MapDocument opened = CombatMapCatalog.LoadDocument(adventure?.CombatMapPath);
        Expect(opened?.Id == CloudCourtMapId && arena.UsesAuthoredMap, $"{where}: the node opened '{opened?.Name ?? "the legacy stage"}', not Cloud Court");
        Expect(MapRealm.Of(opened, "PL") == TileSets.PalaceOfLoong, $"{where}: the map it opened is not built from the Cloud Court set");
        Expect(adventure is { VoidTouched: false } && !VoidTreatment.IsOn(arena.GetNodeOrNull<ColorRect>("Background")),
            $"{where}: a fight in an outer world must not be VOID-touched");
        Expect(arena.CurrentMission is { Status: MissionStatus.Running }, $"{where}: the mission is not running");
        ExpectPlayerStands(where, arena, Player(GetTree()));

        arena.CurrentMission.DebugForceComplete();
        for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
        Expect(arena.GoalResolved && run.CompletedNodeIds.Contains(nodeId), $"{where}: reaching the goal did not complete the node");

        // High ground only: the same node on either other band is never dealt it.
        foreach (string band in Bands)
        {
            if (band == CombatMapTerrain.High) continue;
            for (int level = 1; level <= 3; level++)
                Expect(!CombatMapCatalog.Candidates("PL", level, CombatMapCatalog.GoalFor(city.Mission), band, includeUserMaps: false)
                        .Exists(map => map.Document.Id == CloudCourtMapId),
                    $"cloud court: a Palace of LOOING LV{level} node on {band} could be dealt Cloud Court; it belongs to the high ground");
        }
        GD.Print($"  run      cloud court    entered through the run: seed {seed}, {nodeId} — the Palace of LOOING, {city.Terrain}, {city.Mission} — and played to its goal");
    }

    // ---------------------------------------------------------------- 6. the void

    /// <summary>Counts the drawn pieces under a node — all of them, and those wearing the
    /// VOID treatment — with hazard art (its own group) tallied apart.</summary>
    private static void TallyTreatment(Node node, bool hazard, ref int art, ref int drained, ref int hazardArt, ref int hazardDrained)
    {
        if (node == null) return;
        hazard |= node.IsInGroup(MapVisualBuilder.HazardArtGroup);
        if (node is Sprite2D or Polygon2D)
        {
            bool on = VoidTreatment.IsOn((CanvasItem)node);
            if (hazard) { hazardArt++; if (on) hazardDrained++; }
            else { art++; if (on) drained++; }
        }
        foreach (Node child in node.GetChildren()) TallyTreatment(child, hazard, ref art, ref drained, ref hazardArt, ref hazardDrained);
    }

    private static int Treated(Node node)
    {
        if (node == null) return 0;
        int count = node is CanvasItem item && VoidTreatment.IsOn(item) ? 1 : 0;
        foreach (Node child in node.GetChildren()) count += Treated(child);
        return count;
    }

    /// <summary>
    /// What a zone-6 arena must be (MapGDD §7): an authored map of one of the run's worlds,
    /// for the node's mission, and VOID-touched — the backdrop and every piece of the map's
    /// art drained, and nothing that fights or warns: not a hazard's sprite, not a hazard,
    /// not a foe, not the player.
    /// </summary>
    private MapDocument ExpectVoidMap(string where, GameManager arena, List<string> worlds, MissionType mission,
        Zone6VariantDef variant = null, string fixedArena = null)
    {
        AdventureContext adventure = RunState.Instance.CurrentAdventure;
        MapDocument dealt = CombatMapCatalog.LoadDocument(adventure?.CombatMapPath);
        Expect(dealt != null && arena.UsesAuthoredMap, $"{where}: zone 6 opened the legacy stage, not an authored map of one of the run's worlds");
        if (dealt == null) return null;

        string goal = CombatMapCatalog.GoalFor(mission);
        if (!string.IsNullOrEmpty(fixedArena))
            Expect(dealt.Id == fixedArena, $"{where}: was dealt '{dealt.Id}'; this fight is always on '{fixedArena}'");
        else
        {
            Expect(dealt.Worlds.Exists(worlds.Contains),
                $"{where}: was dealt '{dealt.Name}' (worlds {string.Join("/", dealt.Worlds)}); this run's worlds are {string.Join(",", worlds)}");
            Expect(dealt.Goals.Contains(goal), $"{where}: was dealt '{dealt.Name}' (goals {string.Join("/", dealt.Goals)}), which is not a '{goal}' map");
        }
        Expect(adventure.VoidTouched, $"{where}: the handshake does not say the map is VOID-touched");
        if (variant != null && arena.GetNodeOrNull<ColorRect>("Background")?.Material is ShaderMaterial look)
        {
            float kept = look.GetShaderParameter("colour_kept").AsSingle();
            Vector3 shade = look.GetShaderParameter("shade").AsVector3();
            Vector3 lift = look.GetShaderParameter("lift").AsVector3();
            Expect(Mathf.IsEqualApprox(kept, variant.Look.ColourKept) && shade.IsEqualApprox(new Vector3(variant.Look.ShadeR, variant.Look.ShadeG, variant.Look.ShadeB))
                   && lift.IsEqualApprox(new Vector3(variant.Look.LiftR, variant.Look.LiftG, variant.Look.LiftB)),
                $"{where}: the map is drained with colour {kept:0.00}, shade {shade}, lift {lift}; {variant.Id}'s look is {variant.Look.ColourKept:0.00}");
        }

        int art = 0, drained = 0, hazardArt = 0, hazardDrained = 0;
        TallyTreatment(arena.GetNodeOrNull("World/AuthoredMapVisuals"), false, ref art, ref drained, ref hazardArt, ref hazardDrained);
        Expect(VoidTreatment.IsOn(arena.GetNodeOrNull<ColorRect>("Background")), $"{where}: the backdrop is not VOID-touched");
        Expect(art > 0 && drained == art, $"{where}: {drained} of the map's {art} pieces of art are VOID-touched; all of them must be");
        Expect(hazardDrained == 0, $"{where}: {hazardDrained} of {hazardArt} hazard sprites were drained; a hazard keeps its colours");
        int fighting = Treated(arena.Entities) + Treated(arena.GetNodeOrNull("Hazards")) + Treated(Player(GetTree()));
        Expect(fighting == 0, $"{where}: {fighting} nodes of the fight (player, foes, hazards) are VOID-touched; only the map may be");
        return dealt;
    }

    private async Task WalkTheVoid()
    {
        // The treatment is a shader. The walk below proves which nodes carry its material;
        // this proves the engine accepts it (the headless renderer parses shaders too).
        Expect(VoidTreatment.ShaderCompiles(), "void: the VOID treatment's shader does not compile; a zone-6 map would be drawn wrong");
        var entered = new List<Cue>();
        void Heard(Cue cue)
        {
            if (cue.Owner == CueOwners.Flow && cue.Action == "arena.enter") entered.Add(cue);
        }
        CueBus.Raised += Heard;
        try
        {
            await WalkZoneSix(Zone6Table.VoidFrontier, entered);
            await WalkZoneSix(Zone6Table.Avici, entered);
        }
        finally
        {
            CueBus.Raised -= Heard;
        }
    }

    /// <summary>A seed whose zone 6 is this variant, drawn the way a run draws it.</summary>
    private static string SeedFor(Zone6VariantDef variant)
    {
        for (int i = 0; i < 200; i++)
        {
            string seed = i == 0 ? "WALKVOID" : "WALKVOID" + i;
            if (Zone6Table.VariantForSeed(seed) == variant.Id) return seed;
        }
        return null;
    }

    /// <summary>
    /// One zone 6, played through the run: the five gates — each the variant's mini-boss on a
    /// boss arena of one of the run's worlds — with defeats the run survives, then the core.
    /// The Void Frontier: lose the first gate (gravity ×1.1), win it and the rest (×0.8 each),
    /// meet the Unwritten on its empty floor at the gravity earned, the Styx rising, and win.
    /// Avīci: lose Greed and Pride (a seal each) and Doubt twice — once by falling, once by its
    /// timer — win the other four, carry the seals through a switch, a day's end and a save
    /// and a load, and fall to Māra, weakened by four sealed powers: the core keeps permadeath.
    /// </summary>
    private async Task WalkZoneSix(Zone6VariantDef variant, List<Cue> entered)
    {
        RunState run = RunState.Instance;
        string seed = SeedFor(variant);
        Expect(seed != null, $"void: no seed among 200 draws {variant.Id}");
        if (seed == null) return;
        run.NewRun(seed);
        // The walk switches fighters mid-fight (Avīci's seals on every body), so it needs a
        // party. Since v0.12.9 a run starts with one protagonist and a run that reaches zone 6
        // has recruited on the way; the debug path stands in for that, with the team every run
        // fielded before (so the walk's fighters are the ones it was written for).
        run.DebugRecruitAll();
        Expect(run.TrySetActiveBuild(new[] { "Sifu Pangda", "Pixolotl", "Cleopastar" }, out string teamError), $"void: the party could not be set: {teamError}");
        string tag = $"void {variant.Id} ({seed})";
        Expect(run.Zone6.VariantId == variant.Id && run.Zone6.Nodes.Count == 0, $"{tag}: a new run of this seed is not an empty {variant.Id}");
        MapNode core = run.FindNode("XX-6-1");
        List<MapNode> ring = run.Graph.Nodes.FindAll(node => node.WorldIndex == -1 && node.IsCombat && node.Level == 5);
        ring.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        Expect(ring.Count == 5 && core != null, $"{tag}: the run has {ring.Count} LV5 nodes and {(core == null ? "no" : "a")} core; zone 6 is five and one");
        if (ring.Count != 5 || core == null) return;
        List<string> worlds = run.Graph.Worlds.ConvertAll(world => world.Abbr);
        MapGraph untouched = MapGenerator.Generate(seed);
        bool frontier = variant.Id == Zone6Table.VoidFrontierId;
        run.Day = 3;
        // Across the singularity, as a run gets here: the outer ring is gone and the player
        // walks the gates from the river hub — where a lost gate sends them back to. (Standing
        // on an outer node instead, a later day's VOID would eat the ground under them.)
        run.EnterVoid();
        run.MarkNodeVisited("XX-R");
        run.CurrentNodeId = run.PreviousNodeId = "XX-R";

        // Each gate's plan: how many times it is lost before it is won (-1: never won).
        int[] losses = frontier ? new[] { 1, 0, 0, 0, 0 } : new[] { 1, 1, 0, 1, 2 };
        bool[] wins = frontier ? new[] { true, true, true, true, true } : new[] { true, true, true, true, false };
        var opened = new List<string>();
        bool switched = false, reloaded = false;
        for (int k = 0; k < ring.Count; k++)
        {
            MapNode node = ring[k];
            int fights = losses[k] + (wins[k] ? 1 : 0);
            for (int f = 0; f < fights; f++)
            {
                bool win = f == losses[k];
                string where = $"{tag}: {node.Id} ({variant.MiniBossIds[k]}, fight {f + 1}: {(win ? "won" : "lost")})";
                (GameManager arena, CharacterController boss) = await EnterGate(where, node, variant, k, worlds, entered);
                if (arena == null) continue;
                Expect(untouched.Nodes.Find(n => n.Id == node.Id)?.Mission == node.Mission,
                    $"{where}: entering the gate changed the mission the generator rolled into the graph");
                ExpectRulesOnBodies(where, arena, boss, run.Zone6);

                // Avīci's seals are on every protagonist: the one switched in mid-fight too.
                if (!frontier && !switched && run.Zone6.SealCount > 0)
                {
                    switched = true;
                    CharacterController before = Player(GetTree());
                    Input.ActionPress("switch_protagonist");
                    await Ticks(3);
                    Input.ActionRelease("switch_protagonist");
                    await Ticks(10);
                    CharacterController after = Player(GetTree());
                    Expect(after != null && after != before, $"{where}: the switch did not bring another protagonist in");
                    if (after != null && after != before) ExpectRulesOnBodies(where + " (switched in)", arena, boss, run.Zone6);
                }

                if (win) await WinGate(where, arena, node, variant, k);
                else await LoseGate(where, arena, node, variant, k, byTimer: !frontier && k == 4 && f == 1);
                if (arena.GoalResolved) opened.Add($"{node.Id} {(win ? "won" : "lost")} on {CombatMapCatalog.LoadDocument(run.CurrentAdventure?.CombatMapPath)?.Name ?? "?"}");

                run.EndDay();
                Expect(await SceneIs<MapController>(600) != null && !run.RunFinished, $"{where}: the day did not end back on the map");

                // A save and a load in the middle of Avīci: the seals and Māra's seals hold.
                if (!frontier && !reloaded && run.Zone6.SealCount > 0 && run.Zone6.MaraSealed.Count > 0)
                {
                    reloaded = true;
                    string status = run.Zone6.StatusLine();
                    Expect(run.TryLoadRunFromSlot(run.ActiveSaveSlot, out string error), $"{where}: the run did not load from its own day-end save: {error}");
                    Expect(run.Zone6.StatusLine() == status, $"{where}: zone 6 was '{status}' and loads as '{run.Zone6.StatusLine()}'");
                    run.ResumeLoadedRun();
                    await SceneIs<MapController>(600);
                }
            }
        }

        // The ladder and the seals as the run carries them to the core.
        if (frontier)
        {
            float expected = 1.1f * Mathf.Pow(0.8f, 5);
            Expect(Mathf.IsEqualApprox(run.Zone6.Gravity, expected, 1e-4f),
                $"{tag}: a loss then five wins must leave gravity ×{expected:0.000}, not ×{run.Zone6.Gravity:0.000}");
        }
        else
        {
            Expect(run.Zone6.SealStacks("greed") == 1 && run.Zone6.SealStacks("anger") == 1 && run.Zone6.SealStacks("pride") == 1
                   && run.Zone6.SealStacks("doubt") == 2 && run.Zone6.MaraSealed.Count == 4 && !run.Zone6.MaraSealed.Contains("doubt"),
                $"{tag}: after the gates zone 6 is '{run.Zone6.StatusLine()}'; it must be Hunger ×1, Smoulder ×1, Burden ×1, Hesitation ×2, four powers sealed in Māra and Doubt not");
        }

        // The core, stepped into from where the gates left the player (the river hub after a loss).
        string beforeCore = run.CurrentNodeId;
        GameManager throne = await Enter($"{tag}: XX-6-1", core);
        if (throne == null) return;
        var mission = throne.CurrentMission as BossMission;
        for (int i = 0; i < 600 && mission is { FieldsRealBoss: false }; i++) await Ticks(1);
        await Ticks(20);
        CharacterController final = BossOf(GetTree());
        CharacterController player = Player(GetTree());
        BossDef finalDef = BossTable.TryGet(variant.FinalBossId, out BossDef d) ? d : null;
        string coreWhere = $"{tag}: XX-6-1 ({variant.FinalBossId})";
        MapDocument arenaDealt = ExpectVoidMap(coreWhere, throne, worlds, MissionType.Boss, variant, variant.FinalArenaMapId);
        Expect(throne.FoeLevel == 8, $"{coreWhere}: the core fights at foe level {throne.FoeLevel}; the design fixes it at 8");
        Expect(throne.BossId == variant.FinalBossId && mission is { IsFinalBoss: true, FieldsRealBoss: true } && final != null,
            $"{coreWhere}: the core must field {variant.FinalBossId} (arena names '{throne.BossId}', staged: {final != null})");
        Expect(throne.Rules.Zone6Role == Zone6Role.Final && !throne.Rules.SurvivableDefeat, $"{coreWhere}: the core is not a final fight, one whose defeat no rule of zone 6 survives (a heart may: NODES §2.2)");
        Expect(mission != null && Mathf.IsEqualApprox(mission.TimeRemaining, MissionTable.BossTimeLimit(6), 5f),
            $"{coreWhere}: the final boss timer reads {mission?.TimeRemaining:0} s; the design gives {MissionTable.BossTimeLimit(6):0} s");
        ExpectPlayerStands(coreWhere, throne, player);
        ExpectRulesOnBodies(coreWhere, throne, final, run.Zone6);
        string coreLine;
        if (frontier)
        {
            // The Unwritten's Styx Tide rises from the horizon and runs along the floor.
            if (player != null) player.Invincible = true;
            StyxTideHazard wave = null;
            for (int t = 0; t < 60 * 9 && wave == null; t++)
            {
                await Ticks(1);
                foreach (Node child in throne.HazardLayer.GetChildren())
                    if (child is StyxTideHazard rising) wave = rising;
            }
            Expect(mission?.StyxTide != null && wave != null, $"{coreWhere}: no Styx Tide rose in nine seconds");
            float feet = player != null ? player.GlobalPosition.Y + Units.PlayerHeightPx * 0.5f : 0f;
            if (wave != null)
                Expect(Mathf.Abs(wave.FloorY - throne.FloorY) < Units.Px(0.03125f) && player != null && Mathf.Abs(feet - throne.FloorY) < Units.Px(0.1875f),
                    $"{coreWhere}: the wave runs at y {wave.FloorY:0}, the floor is at {throne.FloorY:0} and the player stands at {feet:0}");
            coreLine = $"the Unwritten on {arenaDealt?.Name ?? "no map"} at gravity ×{run.Zone6.Gravity:0.000}, the Styx rising ({mission?.StyxTide?.WavesLaunched} wave(s))";
            throne.CurrentMission.DebugForceComplete();
            RunOverController over = await SceneIs<RunOverController>(900);
            Expect(over != null && run.RunFinished && run.LastEndKind == RunEndKind.Victory, $"{coreWhere}: beating the final boss did not end the run in victory");
        }
        else
        {
            // Māra on his own kit, his wheel turning behind him: the four powers sealed in him
            // are four realms it skips — Hell, the one left, and the human realm take turns.
            FoeStats.LevelStats level = FoeStats.ForLevel(8);
            float hp = finalDef.BaseHp * level.HpMult;
            WheelOfBecomingField wheel = mission?.Wheel;
            float barMax = mission?.BossBar?.MaxHp ?? 0f;
            Expect(final is Mara && Mathf.IsEqualApprox(final.MaxHP, hp, 0.5f) && Mathf.IsEqualApprox(barMax, final.MaxHP, 0.5f),
                $"{coreWhere}: Māra must field his own kit with his row's {hp:0} HP — the seals no longer cut it ({final?.GetType().Name}, {final?.MaxHP:0} HP, bar {barMax:0})");
            bool skips = wheel != null;
            if (wheel != null)
                foreach (WheelRealmDef realm in WheelTable.Realms)
                    skips &= wheel.Wheel.IsSealed(realm.Realm) == (realm.PoisonId.Length > 0 && run.Zone6.MaraSealed.Contains(realm.PoisonId));
            Expect(wheel != null && wheel.Realm == WheelRealm.Hell && skips && wheel.Wheel.Next(WheelRealm.Hell) == WheelRealm.Humans
                   && wheel.Wheel.Next(WheelRealm.Humans) == WheelRealm.Hell && Mathf.IsEqualApprox(final.HpFloor, final.MaxHP * WheelTable.LockShare, 0.5f),
                $"{coreWhere}: the wheel must turn from Hell, skip the four sealed realms and hold the lock ({wheel?.Realm}, skips {skips}, floor {final?.HpFloor:0})");
            BossBarState? maraBar = mission?.BossBar;
            Expect(maraBar is { } mb && Mathf.IsEqualApprox(mb.LockShare, WheelTable.LockShare) && mb.Caption == WheelTable.Of(WheelRealm.Hell).Title
                   && string.IsNullOrEmpty(mb.FaceId),
                $"{coreWhere}: the boss bar must show the lock and the wheel's realm, on the generic faces (lock {maraBar?.LockShare}, caption '{maraBar?.Caption}', face '{maraBar?.FaceId}')");
            coreLine = $"Māra on {arenaDealt?.Name ?? "no map"} with {final?.MaxHP:0} HP, his wheel on {wheel?.Realm} ({throne.Rules.FinalBossLine})";
            // The core is a fight like any other since 2026-12-14 (NODES §2.2, mine): a fall with a heart to spare
            // costs that heart and wakes the player where they stood — the river hub — the core unbeaten.
            int hearts = run.Hearts;
            string standing = beforeCore;
            string zone6Status = run.Zone6.StatusLine();
            Expect(hearts > 1, $"{coreWhere}: premise — the walk reaches the core with a heart to spare ({hearts})");
            player?.TakeHit(new HitInfo(player.MaxHP * 100f + 1e5f, Vector2.Zero), player.GlobalPosition);
            for (int i = 0; i < 300 && IsInstanceValid(throne) && !throne.Dying; i++) await Ticks(1);
            Expect(IsInstanceValid(throne) && throne.SpendingAHeart && SaveGameService.TryRead(0, out RunSaveData written, out _) && written.Hearts == hearts - 1 && written.CurrentNodeId == standing,
                $"{coreWhere}: falling to the final boss with {hearts} hearts must cost one, written in the beat, the slot standing on {standing}");
            Expect(await SceneIs<MapController>(900) != null && !run.RunFinished && run.Hearts == hearts - 1 && run.CurrentNodeId == standing && !run.CompletedNodeIds.Contains(core.Id) && run.Zone6.StatusLine() == zone6Status,
                $"{coreWhere}: after the fall the map must open on {standing} with {hearts - 1} hearts, the core unbeaten, zone 6 as it was (finished {run.RunFinished}, on {run.CurrentNodeId}, hearts {run.Hearts})");
            // The last heart (a save holding one, as two more falls would leave it): falling to Māra ends the run.
            bool readBack = SaveGameService.TryRead(0, out written, out _) && !run.RunFinished;
            Expect(readBack, $"{coreWhere}: the run's save could not be read, or the run is over");
            if (!readBack) return;   // a broken build must fail by its lines, not by a throw
            written.Hearts = 1;
            SaveGameService.TryWrite(0, written, out _);
            Expect(run.TryLoadRunFromSlot(0, out string loadError) && run.Hearts == 1, $"{coreWhere}: the run on its last heart did not load ({loadError})");
            run.ResumeLoadedRun();
            await SceneIs<MapController>(600);
            throne = await Enter($"{coreWhere} (the last heart)", run.FindNode(core.Id));
            if (throne == null) return;
            mission = throne.CurrentMission as BossMission;
            for (int i = 0; i < 600 && mission is { FieldsRealBoss: false }; i++) await Ticks(1);
            await Ticks(20);
            player = Player(GetTree());
            player?.TakeHit(new HitInfo(player.MaxHP * 100f + 1e5f, Vector2.Zero), player.GlobalPosition);
            RunOverController over = await SceneIs<RunOverController>(900);
            Expect(over != null && run.RunFinished && run.LastEndKind == RunEndKind.Death, $"{coreWhere}: falling to the final boss on the last heart must end the run (finished {run.RunFinished}, {run.LastEndKind})");
            coreLine += $"; a fall with {hearts} hearts costs one and wakes on {standing}, the core unbeaten; on the last heart the fall ends the run";
        }
        Expect(!File.Exists(Path.Combine(SaveGameService.DirectoryOverride, "slot_1.json")), $"{coreWhere}: a finished run left its save behind");
        GD.Print($"  run      {variant.Id,-14} seed {seed} ({string.Join(",", worlds)}): {string.Join(" · ", opened)}");
        GD.Print($"  run      {variant.Id,-14} then {run.Zone6.StatusLine()} · {coreLine}");
    }

    /// <summary>Enters a zone-6 gate and waits for its mini-boss; checks what the gate is.</summary>
    private async Task<(GameManager Arena, CharacterController Boss)> EnterGate(string where, MapNode node, Zone6VariantDef variant, int slot,
        List<string> worlds, List<Cue> entered)
    {
        RunState run = RunState.Instance;
        entered.Clear();
        GameManager arena = await Enter(where, node);
        if (arena == null) return (null, null);
        var mission = arena.CurrentMission as BossMission;
        for (int i = 0; i < 600 && mission is { FieldsRealBoss: false }; i++) await Ticks(1);
        await Ticks(20);
        CharacterController boss = BossOf(GetTree());
        string expected = variant.MiniBossIds[slot];

        Expect(run.CurrentAdventure?.Mission == MissionType.Boss && arena.BossId == expected && mission is { FieldsRealBoss: true, IsFinalBoss: false } && boss != null,
            $"{where}: the gate must field {expected} (arena names '{arena.BossId}', mission {run.CurrentAdventure?.Mission}, staged: {boss != null})");
        Expect(arena.FoeLevel == 7, $"{where}: an LV5 node fights at foe level {arena.FoeLevel}; the design fixes it at 7");
        // The two guardians with kits of their own (v0.12.1) field them; the rest the stand-in.
        string kit = expected == BossTable.Ferryman.Id ? nameof(Fableland.Bosses.Ferryman)
            : expected == BossTable.Asura.Id ? nameof(Fableland.Bosses.AsuraWrath) : nameof(Fableland.Bosses.BossPumpKing);
        Expect(boss == null || boss.GetType().Name == kit, $"{where}: {expected} fields {boss?.GetType().Name}; its kit is {kit}");
        Expect(mission != null && Mathf.IsEqualApprox(mission.TimeRemaining, MissionTable.BossTimeLimit(5), 5f),
            $"{where}: the mini-boss timer reads {mission?.TimeRemaining:0} s; the design gives {MissionTable.BossTimeLimit(5):0} s");
        Expect(arena.Rules.Zone6Role == Zone6Role.MiniBoss && arena.Rules.SurvivableDefeat && !arena.Rules.HasLaw,
            $"{where}: the rules are not a survivable zone-6 mini-boss fight without a borrowed law");
        ExpectVoidMap(where, arena, worlds, node.Mission, variant);   // the map the gate rolled; a boss's fight on it
        ExpectPlayerStands(where, arena, Player(GetTree()));

        // flow/arena.enter names the variant and says how light the drained backdrop is.
        Cue? cue = entered.Count > 0 ? entered[entered.Count - 1] : null;
        var backdrop = arena.GetNodeOrNull<ColorRect>("Background");
        float lightness = backdrop != null ? VoidTreatment.DrawnLightness(backdrop.Color, variant.Look) : -1f;
        Expect(cue.HasValue && cue.Value.Tag == variant.Id && Mathf.IsEqualApprox(cue.Value.Magnitude, lightness, 1e-3f),
            $"{where}: flow/arena.enter said '{cue?.Tag}' at lightness {cue?.Magnitude:0.000}; zone 6 is '{variant.Id}' at {lightness:0.000} once drained");
        return (arena, boss);
    }

    /// <summary>The rules on the bodies in a zone-6 fight: the Void Frontier's gravity on the
    /// fighter and the boss, Avīci's seals on the fighter only — whatever the zone-6 state.</summary>
    private void ExpectRulesOnBodies(string where, GameManager arena, CharacterController boss, Zone6State zone6)
    {
        CharacterController player = Player(GetTree());
        if (player == null) return;
        ArenaRules rules = arena.Rules;
        float gravity = zone6.IsVoidFrontier ? zone6.Gravity : 1f;
        Expect(Mathf.IsEqualApprox(player.GravityScale, gravity, 1e-4f) && (boss == null || Mathf.IsEqualApprox(boss.GravityScale, gravity, 1e-4f)),
            $"{where}: the fighter feels gravity ×{player.GravityScale:0.000} and the boss ×{boss?.GravityScale:0.000}; zone 6 is at ×{gravity:0.000}");
        Expect(Mathf.IsEqualApprox(player.ReloadScale, rules.SealReloadScale, 1e-4f) && Mathf.IsEqualApprox(player.MoveSpeedScale, rules.SealMoveSpeedScale, 1e-4f)
               && Mathf.IsEqualApprox(player.CooldownScale, rules.SealCooldownScale, 1e-4f),
            $"{where}: the fighter carries reload ×{player.ReloadScale}, move ×{player.MoveSpeedScale}, cooldowns ×{player.CooldownScale}; the seals give ×{rules.SealReloadScale}, ×{rules.SealMoveSpeedScale}, ×{rules.SealCooldownScale}");
        Expect(boss == null || (Mathf.IsEqualApprox(boss.ReloadScale, 1f) && Mathf.IsEqualApprox(boss.MoveSpeedScale, 1f)),
            $"{where}: a seal is on the boss; seals are on the player's side only");
        string expected = zone6.StatusLine();
        Expect(arena.GetNodeOrNull<global::Hud>("Hud") is not { } hud || (hud.RulesText.Contains(zone6.Variant.Name) && (!rules.HasSeals || hud.RulesText.Contains(rules.SealLine))),
            $"{where}: the HUD's rules read '{(arena.GetNodeOrNull<global::Hud>("Hud")?.RulesText ?? "")}'");
    }

    /// <summary>Beats a gate: the node is conquered and the variant pays its reward.</summary>
    private async Task WinGate(string where, GameManager arena, MapNode node, Zone6VariantDef variant, int slot)
    {
        RunState run = RunState.Instance;
        float gravity = run.Zone6.Gravity;
        int sealedInMara = run.Zone6.MaraSealed.Count;
        int roster = run.Owned.Count;
        arena.CurrentMission.DebugForceComplete();
        for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
        Expect(arena.GoalResolved && run.CompletedNodeIds.Contains(node.Id) && !run.RunFinished, $"{where}: beating the gate did not conquer it");
        Expect(run.Owned.Count == roster && !run.Items.Exists(item => item.DefId == "yukais_rope"), $"{where}: a zone-6 boss recruited someone or paid Yukai's Rope");
        if (variant.Id == Zone6Table.VoidFrontierId)
            Expect(Mathf.IsEqualApprox(run.Zone6.Gravity, Mathf.Max(Zone6Table.GravityMin, gravity * Zone6Table.GravityWinFactor), 1e-4f),
                $"{where}: gravity went ×{gravity:0.000} → ×{run.Zone6.Gravity:0.000}; a win takes 20%");
        else
            Expect(run.Zone6.MaraSealed.Contains(Zone6Table.Poisons[slot].Id) && run.Zone6.MaraSealed.Count == sealedInMara + 1,
                $"{where}: beating {Zone6Table.Poisons[slot].Name} did not seal {Zone6Table.Poisons[slot].MaraAbility} in Māra ({run.Zone6.StatusLine()})");
        Expect(run.Zone6.Nodes.TryGetValue(node.Id, out Zone6NodeRecord record) && record.Wins == 1, $"{where}: the gate's record does not count the win");
    }

    /// <summary>Loses a gate — by falling, or by its timer — and the run goes on.</summary>
    private async Task LoseGate(string where, GameManager arena, MapNode node, Zone6VariantDef variant, int slot, bool byTimer)
    {
        RunState run = RunState.Instance;
        float gravity = run.Zone6.Gravity;
        int stacks = run.Zone6.SealStacks(Zone6Table.Poisons[slot].Id);
        int hearts = run.Hearts;
        string[] team = run.CurrentAdventure?.BattleTeam?.MemberIds ?? Array.Empty<string>();
        if (byTimer)
        {
            // The mini-boss's own clock runs out: a defeat, never the fatal timer of a realm's boss.
            var timer = typeof(BossMission).GetField("_timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            timer?.SetValue(arena.CurrentMission, 0.05f);
        }
        else
        {
            CharacterController player = Player(GetTree());
            player?.TakeHit(new HitInfo(player.MaxHP * 100f + 1e5f, Vector2.Zero), player.GlobalPosition);
        }
        for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
        string how = byTimer ? "the timer running out" : "falling";
        Expect(arena.GoalResolved && !run.RunFinished && arena.CurrentMission.Status == MissionStatus.Failed,
            $"{where}: {how} to a mini-boss must lose the fight and not the run (resolved {arena.GoalResolved}, run finished {run.RunFinished})");
        Expect(!run.CompletedNodeIds.Contains(node.Id) && run.CurrentNodeId == "XX-R",
            $"{where}: after {how} the gate must stay unconquered and the player be sent back to the river (stands on {run.CurrentNodeId})");
        int floored = 0;
        foreach (string id in team)
            if (run.FindProtagonist(id) is { } member && member.HpRatio >= Zone6Table.DefeatHpFloor - 1e-4f) floored++;
        Expect(team.Length > 0 && floored == team.Length, $"{where}: after {how} {floored} of {team.Length} fighters came back with at least a quarter of their HP");
        if (variant.Id == Zone6Table.VoidFrontierId)
            Expect(Mathf.IsEqualApprox(run.Zone6.Gravity, Mathf.Min(Zone6Table.GravityMax, gravity * Zone6Table.GravityLossFactor), 1e-4f),
                $"{where}: gravity went ×{gravity:0.000} → ×{run.Zone6.Gravity:0.000}; a loss adds 10%");
        else
            Expect(run.Zone6.SealStacks(Zone6Table.Poisons[slot].Id) == Math.Min(Zone6Table.SealStackCap, stacks + 1),
                $"{where}: losing to {Zone6Table.Poisons[slot].Name} did not seal {Zone6Table.Poisons[slot].SealName} in you ({run.Zone6.StatusLine()})");
        Expect(run.Zone6.Nodes.TryGetValue(node.Id, out Zone6NodeRecord record) && record.Losses >= 1, $"{where}: the gate's record does not count the loss");
        Expect(!string.IsNullOrEmpty(run.LastZone6Note), $"{where}: the defeat left no line for the player");
        // The mini-boss's defeat is its own rule (NODES §2.2, 2026-12-14, mine): it has its price, and costs no heart.
        RunSaveData written = SaveGameService.TryRead(run.ActiveSaveSlot, out RunSaveData read, out _) ? read : null;
        Expect(run.Hearts == hearts && written?.Hearts == hearts && !arena.SpendingAHeart && arena.GetNode<global::Hud>("Hud").Lives.Remaining == hearts,
            $"{where}: {how} to a mini-boss must cost no heart ({hearts} → {run.Hearts}; the slot holds {written?.Hearts})");
        await Ticks(2);
    }

    // ---------------------------------------------------------------- 5. a retired world

    /// <summary>
    /// HollowCastle left the pool in v0.17 and became the Kingdom of Horror's castle
    /// (KingdomOfHorror.gdd §2.4). A save that holds it — a version-4 slot file on the pool of
    /// eight, as every save of those builds sits in a player's slot — must wake up on its own
    /// map, node for node, and play: its fights are dealt the Kingdom's maps by altitude (the
    /// castle on its high ground, scored as the Hollow Castle; the wood below as the Kingdom),
    /// the run map still draws its realm, PumpKing stands in at its 4-1 and nobody joins there.
    /// </summary>
    /// <summary>The medium the Kingdom of Horror's castle district is drawn in: the one its realm sets carry
    /// (`TileSets.Info.Medium`), read from the table, never an id.</summary>
    private static string CastleMedium()
    {
        foreach (TileSets.Info set in TileSets.AllForWorldAbbr("KH"))
            if (!string.IsNullOrEmpty(set.Medium)) return set.Medium;
        return null;
    }

    private async Task WakeTheHollowCastle()
    {
        RunState run = RunState.Instance;
        const string seed = "POOL5";                         // on the pool of eight it drew VK,HC,SL,KH,TF
        const int slot = 2;
        string recorded = Array.Find(OnThePoolOfEight, pin => pin.Seed == seed).Signature;
        var save = new RunSaveData { Seed = seed, WorldPool = new List<string>(PoolOfEight), HomeWorld = Home, Day = 9, Stamina = 3 };
        Expect(SaveGameService.TryWrite(slot, save, out string error), "hollow castle: the save does not write: " + error);
        bool loaded = run.TryLoadRunFromSlot(slot, out error);
        Expect(loaded, "hollow castle: a save that holds HollowCastle does not load: " + error);
        if (!loaded) return;
        Expect(Signature(run.Graph) == recorded,
            $"hollow castle: the save woke up on '{Signature(run.Graph)}', not the map it was made on ('{recorded}')");
        Expect(string.Join(",", run.WorldPool) == string.Join(",", PoolOfEight), "hollow castle: the woken run forgot the pool it was made from");
        run.ResumeLoadedRun();
        MapController opened = await SceneIs<MapController>(600);
        Expect(opened != null, "hollow castle: the woken run did not open on the map");
        if (opened == null) return;
        await ExpectTornPages("hollow castle: the woken run's map", opened);

        var cities = new List<MapNode>();
        MapNode capital = null;
        foreach (MapNode node in run.Graph.Nodes)
        {
            if (node.Zone != "HC" || !node.IsCombat) continue;
            if (node.Level == 4) capital = node;
            else if (node.Level <= 3) cities.Add(node);
        }
        cities.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        Expect(cities.Count >= Bands.Length && capital != null,
            $"hollow castle: the save's HollowCastle has {cities.Count} cities and {(capital == null ? "no" : "a")} capital");
        if (cities.Count < Bands.Length || capital == null) return;

        var lines = new List<string>();
        for (int b = 0; b < Bands.Length; b++)
        {
            MapNode node = cities[b * (cities.Count - 1) / (Bands.Length - 1)];
            node.Terrain = Bands[b];
            node.Mission = Ordinary[b];
            string where = $"hollow castle: {node.Id} ({Bands[b]}, {node.Mission})";
            GameManager arena = await Enter(where, node);
            if (arena == null) continue;
            await Ticks(60 * 4);                                             // past the 3 s countdown

            MapDocument dealt = CombatMapCatalog.LoadDocument(run.CurrentAdventure?.CombatMapPath);
            Expect(dealt != null && arena.UsesAuthoredMap, $"{where}: no shipped map was dealt (the legacy stage opened)");
            if (dealt != null)
            {
                string terrain = (dealt.Terrain ?? "").Trim();
                // "castle" is a realm drawn in the castle's medium (TileSets.Info.Medium), asked of the table: the
                // old Dungeon kit (`hc`) and the painted castle are both the castle district's
                string realm = MapRealm.Of(dealt, "KH");
                bool castle = realm != null && TileSets.TryGet(realm, out TileSets.Info realmInfo)
                              && !string.IsNullOrEmpty(realmInfo.Medium) && realmInfo.Medium == CastleMedium();
                Expect(dealt.Worlds.Contains("KH") && (terrain == "*" || terrain == Bands[b]),
                    $"{where}: was dealt '{dealt.Name}' (worlds {string.Join(",", dealt.Worlds)}, terrain {terrain}); a HollowCastle fight gets the Kingdom of Horror's map of its band");
                Expect(castle == (Bands[b] == CombatMapTerrain.High),
                    $"{where}: '{dealt.Name}' is {(castle ? "" : "not ")}a castle map; the castle holds the high ground, and only it");
                Expect(arena.ArenaTag == (castle ? "HC" : "KH"),
                    $"{where}: the fight is tagged '{arena.ArenaTag}'; the castle plays the Hollow Castle's theme and the wood the Kingdom's");
                lines.Add($"{Bands[b]} {dealt.Id} as {arena.ArenaTag}");
            }
            ExpectPlayerStands(where, arena, Player(GetTree()));

            arena.CurrentMission.DebugForceComplete();
            for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
            Expect(arena.GoalResolved && run.CompletedNodeIds.Contains(node.Id), $"{where}: reaching the goal did not complete the node");
            run.EndDay();
            MapController map = await SceneIs<MapController>(600);
            Expect(map != null && !run.RunFinished, $"{where}: ending the day did not return to the map (run finished: {run.RunFinished})");
            if (map == null) return;
        }

        // Saved and loaded again, it is still the same run on the same pool.
        bool again = run.SaveActiveRun(out error) && run.TryLoadRunFromSlot(slot, out error);
        Expect(again && Signature(run.Graph) == recorded && string.Join(",", run.WorldPool) == string.Join(",", PoolOfEight),
            $"hollow castle: saved and loaded again, the run moved or lost its pool ({error})");
        if (!again) return;
        run.ResumeLoadedRun();
        await SceneIs<MapController>(600);
        capital = run.FindNode(capital.Id);

        // Its 4-1: PumpKing stands in, on his castle, and nobody joins.
        {
            string where = $"hollow castle: {capital.Id} (boss)";
            BossDef def = BossTable.ForWorld("HC");
            GameManager arena = await Enter(where, capital);
            if (arena == null) return;
            var mission = arena.CurrentMission as BossMission;
            for (int i = 0; i < 600 && mission is { FieldsRealBoss: false }; i++) await Ticks(1);
            MapDocument dealt = CombatMapCatalog.LoadDocument(run.CurrentAdventure?.CombatMapPath);
            Expect(dealt != null && dealt.Goals.Contains(CombatMapGoals.Boss) && dealt.Worlds.Contains("KH"),
                $"{where}: the boss was dealt '{dealt?.Name ?? "no map"}', not the Kingdom of Horror's boss map");
            Expect(def == BossTable.StandIn && arena.BossId == def.Id && mission is { FieldsRealBoss: true },
                $"{where}: the 4-1 must field the stand-in {BossTable.StandIn.DisplayName} (arena names '{arena.BossId}')");
            Expect(arena.RecruitId == "", $"{where}: the arena would recruit '{arena.RecruitId}'; HollowCastle has nobody");
            int roster = run.Owned.Count;
            arena.CurrentMission.DebugForceComplete();
            for (int i = 0; i < 300 && !arena.GoalResolved; i++) await Ticks(1);
            Expect(arena.GoalResolved && run.CompletedNodeIds.Contains(capital.Id) && run.Owned.Count == roster,
                $"{where}: beating the stand-in must complete the capital and recruit nobody (roster {roster} → {run.Owned.Count})");
            lines.Add($"4-1 {dealt?.Id} vs {arena.BossId}");
        }
        GD.Print($"  run      retired world  a save of {seed} on the pool of eight wakes up on {recorded.Split(' ')[0]}, keeps its pool through a save and a load, and plays HollowCastle on the Kingdom of Horror's maps: {string.Join(" · ", lines)}; nobody joins");
    }
}
