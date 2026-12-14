namespace Fableland.Run.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Items;
using Fableland.Map;
using Fableland.MapCreation.Runtime;
using Fableland.Menu;
using Fableland.Shelter;
using Fableland.UI;

/// <summary>
/// Headless check for how a game starts (NODES.gdd §7.5, §11; MainPage.gdd §5c; v0.22) — each rule was
/// broken once to prove a line here catches it (40-QA.md §2):
///
///     Godot --headless --path . res://Scenes/Run/GameStartCheck.tscn      # exit 0 = clean
///
/// <list type="bullet">
/// <item><b>The stories</b> (a run's difficulty): five, gentlest first; each one's numbers are its numeric
/// file's; the two not written yet are told as tribulation; the picker's words come from the numbers.</item>
/// <item><b>The ship</b>: a new run starts aboard it, at sea off its home realm, on a map the generator made
/// exactly as before; every town of the realm's lowest level is a landing; each has a mooring off the
/// coast with a lane that stays on the realm's land, clear of other pins; landing moors the ship one step
/// from its town, once; the VOID takes the ship with its town, and the map warns of it.</item>
/// <item><b>The sea chest and the altar</b>, by story: what the chest shows and how many may be taken, the
/// same for a seed; an item taken goes to the lead's hand; the altar enchants free while the story allows.</item>
/// <item><b>The ship's whetstone and anvil</b> (2026-12-14): as many sharpenings between them as the story
/// gives, at the cost the story sets (the day and its stamina, or nothing); used, both stand cold; a story's
/// file can take them away, make them free, or change any other shelter number, with no code.</item>
/// <item><b>Saves</b>: the story and the ship are kept (at sea, moored, what was taken); a save from before
/// the ship loads with none and plays on; a story this build does not know is kept and told as the gentlest.</item>
/// <item><b>A save never holds a fight</b>: every load opens on the map; a fight quit before its goal
/// resolves leaves the run as it was before the step into it; a fight quit after it keeps its result; a
/// save an older build made inside a fight wakes before it.</item>
/// <item><b>In the real scenes</b>: the map asks where to land and answers nothing else; a click on a
/// ringed town brings the ship in and opens its room; the room's stations, walked to and used; the
/// gangway leads back to the map; the pause menu says what quitting a fight does; and the save book's
/// bubble asks the story first, then the kingdom, with the arrow back.</item>
/// </list>
///
/// It drives the real scenes through real scene changes, so it lives under the root, not as the current
/// scene; saves go to a scratch folder. To LOOK at the start, run it in a window with
/// <c>-- --shots=/abs/dir</c>: it saves the bubble's two steps, the landing, the drift, the ship's room,
/// its chest and altar, and the moored ship there. Headless, it saves nothing.
/// </summary>
public partial class GameStartCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;
    private const int SpeedUp = 8;
    private readonly List<VirtualPad> _pads = new();
    private string _shots;
    private Fableland.Map.Pages.PageModel _islandAtSea;   // the island as cut before the landing

    private static readonly string[] ShipStations =
    {
        ShelterTable.Gangway, ShelterTable.SeaChest, ShelterTable.EnchantingAltar, ShelterTable.TeamBoard, ShelterTable.Lantern,
        ShelterTable.Whetstone, ShelterTable.Anvil,     // the owner, 2026-12-14: "The initial boat also should have the whetstone and the anvil"
    };

    public override void _Ready()
    {
        ProcessPriority = -100;
        ProcessPhysicsPriority = -100;
        CallDeferred(MethodName.Begin);
    }

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    private async void Begin()
    {
        // Scene changes free the current scene; giving that up keeps this node alive across them.
        GetTree().CurrentScene = null;

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        string scratch = Path.Combine(Path.GetTempPath(), "fableland-gamestart-" + Guid.NewGuid().ToString("N"));
        string savesBefore = SaveGameService.DirectoryOverride;
        bool allBefore = RunState.DebugAllProtagonistsOnNewRun;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
            if (arg.StartsWith("--scan-moorings=") && int.TryParse(arg["--scan-moorings=".Length..], out int seeds))
            {
                ScanMoorings(seeds);
                GetTree().Quit(0);
                return;
            }
        }
        if (_shots != null && DisplayServer.GetName() == "headless") _shots = null;   // nothing is drawn headless
        if (_shots != null) Directory.CreateDirectory(_shots);
        try
        {
            Directory.CreateDirectory(scratch);
            SaveGameService.DirectoryOverride = scratch;      // never the player's own slots
            CombatMapCatalog.UserMapsEnabled = false;         // never the player's own maps
            RunState.DebugAllProtagonistsOnNewRun = false;    // the rules, not a tester's switch
            if (Fableland.Debug.DebugManager.Instance is { } debug) debug.Visible = false;   // its DBG button is in every picture otherwise
            InputDefaults.Ensure();

            CheckStories();
            CheckTheShipOnTheMap();
            CheckLanding();
            CheckChestAndAltar();
            CheckTheShipsSharpening();
            CheckAStoryChangesTheNumbers();
            CheckSaves();
            CheckHearts();
            CheckTheVoidTakesTheShip();
            CheckASaveFromInsideAFight();

            // The real scenes. The book's pictures first, at the engine's own pace (they are looked at).
            await TheBookAsksTheStory();
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(1);
            ShelterController ship = await TheMapAsksWhereToLand();
            MapController map = ship == null ? null : await AboardTheShip(ship);
            if (map != null) map = await AFightQuitUnfinished(map);
            if (map != null) await TheHeartsOfARun(map);
            await TheBossTimerAndTwistedReality();
            await AFallAcrossTheBridge();
            await TheVoidTakesTheGround();
            await TheShipsWhetstone();
        }
        catch (Exception e)
        {
            _problems.Add("game start check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            SaveGameService.DirectoryOverride = savesBefore;
            GameProgress.Reload();
            CombatMapCatalog.UserMapsEnabled = true;
            RunState.DebugAllProtagonistsOnNewRun = allBefore;
            try { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); }
            catch { /* a leftover scratch folder in the temp directory is harmless */ }
        }

        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"GameStartCheck: OK ({_checks} checks)"
            : $"GameStartCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    // ================================================================ the stories

    private void CheckStories()
    {
        foreach (string problem in StoryTable.Validate()) Expect(false, "stories: " + problem);
        string[] order = { StoryTable.Friendship, StoryTable.Adventure, StoryTable.Tribulation, StoryTable.Catastrophe, StoryTable.Annihilation };
        Expect(StoryTable.All.Count == order.Length, $"stories: {StoryTable.All.Count} stories; the owner named five");
        for (int i = 0; i < order.Length && i < StoryTable.All.Count; i++)
            Expect(StoryTable.All[i].Id == order[i] && StoryTable.All[i].Word == order[i],
                $"stories: story {i + 1} is '{StoryTable.All[i].Id}' ('{StoryTable.All[i].Word}'); gentlest first, it is '{order[i]}'");

        // What each one's ship gives: its own file's numbers, the owner's three rules.
        (string Id, int Choices, int Picks, int Enchants)[] rules =
        {
            (StoryTable.Friendship, 3, 1, 1),      // "friendship (as it is now)": one of three, and one enchantment
            (StoryTable.Adventure, 1, 1, 1),       // "you don't have a choice to choose the starting item"
            (StoryTable.Tribulation, 1, 1, 0),     // "you don't get starting enchant"
            (StoryTable.Catastrophe, 1, 1, 0),     // "for the rest just keep them as tribulation for now"
            (StoryTable.Annihilation, 1, 1, 0),
        };
        foreach ((string id, int choices, int picks, int enchants) in rules)
        {
            ShipNumbers ship = StoryTable.Of(id)?.Numbers.Ship;
            Expect(ship != null && ship.ChestChoices == choices && ship.ChestPicks == picks && ship.FreeEnchants == enchants,
                $"stories: {id}'s ship gives {ship?.ChestPicks} of {ship?.ChestChoices} and {ship?.FreeEnchants} enchantment(s); it is {picks} of {choices} and {enchants}");
            Expect(ship != null && ship.ChestPool.Length >= 3 && Array.TrueForAll(ship.ChestPool, ItemCatalog.Contains),
                $"stories: {id}'s chest pool must hold three items or more, every one in the catalog");
            // The whetstone and the anvil aboard (2026-12-14): one sharpening between them, at a Blessing's
            // cost, in every story so far.
            Expect(ship != null && ship.Sharpens == 1 && ship.SharpenTakesTheDay,
                $"stories: {id}'s ship gives {ship?.Sharpens} sharpening(s), taking the day: {ship?.SharpenTakesTheDay}; it is one, at a Blessing's cost");
        }
        Expect(StoryTable.Of(StoryTable.Friendship).Written && StoryTable.Of(StoryTable.Tribulation).Written
               && !StoryTable.Of(StoryTable.Catastrophe).Written && !StoryTable.Of(StoryTable.Annihilation).Written,
            "stories: catastrophe and annihilation are not written yet (they are told as tribulation); the first three are");
        // The picker's words come from the numbers.
        string gentle = StoryTable.ShipLine(StoryTable.Of(StoryTable.Friendship).Numbers.Ship);
        string road = StoryTable.ShipLine(StoryTable.Of(StoryTable.Adventure).Numbers.Ship);
        string hard = StoryTable.ShipLine(StoryTable.Of(StoryTable.Tribulation).Numbers.Ship);
        Expect(gentle.Contains("Choose one of three") && gentle.Contains("one enchantment"), $"stories: friendship's ship line is '{gentle}'");
        Expect(road.Contains("not yours to choose") && road.Contains("one enchantment"), $"stories: adventure's ship line is '{road}'");
        Expect(hard.Contains("not yours to choose") && hard.Contains("no enchantment"), $"stories: tribulation's ship line is '{hard}'");
        Expect(StoryTable.ShipLine(StoryTable.Of(StoryTable.Annihilation).Numbers.Ship) == hard, "stories: annihilation is told as tribulation, and must say the same");
        Expect(StoryTable.Of("ADVENTURE")?.Id == StoryTable.Adventure && StoryTable.Of("epilogue") == null && StoryTable.OrDefault("epilogue").Id == StoryTable.Default,
            "stories: a story is found whatever its case; one this build does not know reads as the gentlest");
        GD.Print($"  start    stories        five, gentlest first; friendship 1 of 3 + 1 enchantment, adventure 1 of 1 + 1, tribulation 1 of 1 + 0; catastrophe and annihilation told as tribulation; '{gentle}'");
    }

    // ================================================================ the ship on the map

    private static readonly string[] Homes = { "VK", "KH", "SL", "BM", "TF" };

    private void CheckTheShipOnTheMap()
    {
        RunState run = RunState.Instance;
        int maps = 0, landings = 0;
        float tightest = float.MaxValue, longest = 0f;
        string tightestAt = "", longestAt = "";
        foreach (string home in Homes)
        {
            for (int n = 0; n < 4; n++)
            {
                string seed = $"GSTART{home}{n}";
                run.NewRun(seed, home);
                MapGraph graph = run.Graph;
                MapNode ship = run.Ship;
                string where = $"ship {seed}";
                maps++;
                Expect(ship != null && ship.IsShip && ship.Kind == NodeKind.Shelter && ship.Id == MapGraph.ShipIdOf(home) && ship.Zone == home && ship.WorldIndex == 0,
                    $"{where}: a new run has no ship of its home realm ({ship?.Id}, {ship?.Kind}, {ship?.Zone})");
                if (ship == null) continue;
                Expect(run.AtSea && run.ShipLandingId == "" && run.CurrentNodeId == ship.Id && run.PreviousNodeId == ship.Id,
                    $"{where}: a new run starts aboard the ship, at sea (at sea {run.AtSea}, stands on {run.CurrentNodeId})");
                Expect(run.VisitedNodeIds.Count == 1 && run.VisitedNodeIds.Contains(ship.Id) && run.NodesTraversed == 1 && run.WorldsVisited == 1,
                    $"{where}: aboard, only the ship is visited ({run.VisitedNodeIds.Count} nodes, {run.WorldsVisited} worlds)");
                Expect(new List<MapEdge>(graph.EdgesOf(ship)).Count == 0, $"{where}: at sea the ship is joined to nothing");
                Expect(ShelterController.KindOf(ship) == ShelterKind.Ship && run.FindNode(ship.Id) == ship, $"{where}: the ship's node must open as the Ship and be found by id");
                Expect(run.Story == StoryTable.Default, $"{where}: a run that names no story tells '{run.Story}'");

                // The generator's map is what it always was: the ship is added after it.
                MapGraph plain = MapGenerator.Generate(seed, home, WorldDef.Resolve(run.WorldPool));
                bool same = plain.Nodes.Count == graph.Nodes.Count - 1 && plain.Edges.Count == graph.Edges.Count && plain.StartNode.Id == graph.StartNode.Id;
                for (int i = 0; same && i < plain.Nodes.Count; i++)
                    same = plain.Nodes[i].Id == graph.Nodes[i].Id && plain.Nodes[i].Pos.IsEqualApprox(graph.Nodes[i].Pos) && plain.Nodes[i].Mission == graph.Nodes[i].Mission;
                Expect(same, $"{where}: the run's map must be the generator's own with the ship added at the end");

                // Out at sea: past the coast, on no realm's land.
                WorldLandmass land = graph.Landmasses[0];
                float coast = graph.CoastRadiusToward(ship.Pos - graph.Center);
                Expect(ship.Pos.DistanceTo(graph.Center) > coast + 60f && !graph.Landmasses.Exists(mass => mass.Contains(ship.Pos)),
                    $"{where}: the ship waits {ship.Pos.DistanceTo(graph.Center) - coast:0} px past the coast; it must be well out at sea");

                // Where it may land: every town of the home realm's lowest level, the seed's own start among them.
                List<MapNode> choices = run.LandingChoices();
                var lowest = graph.Nodes.FindAll(node => node.WorldIndex == 0 && node.IsCombat && node.Level == 1);
                Expect(choices.Count == lowest.Count && choices.Count >= 6 && choices.TrueForAll(lowest.Contains) && choices.Contains(graph.StartNode),
                    $"{where}: {choices.Count} landings; they are the home realm's {lowest.Count} level-1 towns, the seed's own start among them");
                Expect(!graph.IsLandingChoice(ship) && !graph.Nodes.Exists(node => node.WorldIndex != 0 && graph.IsLandingChoice(node))
                       && !graph.Nodes.Exists(node => node.Level != 1 && graph.IsLandingChoice(node)),
                    $"{where}: a landing is a level-1 town of the home realm, nothing else");

                foreach (MapNode city in choices)
                {
                    landings++;
                    Vector2 mooring = graph.MooringOf(city);
                    float shore = graph.CoastRadiusToward(mooring - graph.Center);
                    float out_ = mooring.DistanceTo(graph.Center) - shore;
                    Expect(out_ > MapGenTable.ShipMooringOffset - 3f && out_ < MapGenTable.ShipMooringOffset + 3f && !land.Contains(mooring),
                        $"{where}: {city.Id}'s mooring is {out_:0.0} px off the coast; it is {MapGenTable.ShipMooringOffset} px, on the water");
                    Expect(graph.MooringOf(city).IsEqualApprox(mooring), $"{where}: {city.Id} has two moorings (it must not depend on a draw)");
                    // The lane ashore stays on the realm's land once it is over the coast.
                    Vector2 landfall = graph.Center + (mooring - graph.Center).Normalized() * shore;
                    bool onLand = true;
                    for (int i = 3; i <= 16 && onLand; i++) onLand = land.Contains(landfall.Lerp(city.Pos, i / 16f));
                    Expect(onLand, $"{where}: the lane from the mooring to {city.Id} leaves its realm's land (over a river, or the sea again)");
                    float room = float.MaxValue;
                    foreach (MapNode other in graph.Nodes)
                        if (other != city && !other.IsShip && other.WorldIndex == 0) room = Mathf.Min(room, DistanceToSegment(other.Pos, mooring, city.Pos));
                    if (room < tightest) { tightest = room; tightestAt = $"{seed} {city.Id}"; }
                    float length = mooring.DistanceTo(city.Pos);
                    if (length > longest) { longest = length; longestAt = $"{seed} {city.Id}"; }
                }
            }
        }
        // On these maps no lane runs over another node's pin (a town's is 12.5 px, a hub's 8.5).
        Expect(tightest >= MapGenTable.ShipLanePinRoom, $"ship: the tightest lane passes {tightest:0.0} px from another node ({tightestAt}); a pin needs {MapGenTable.ShipLanePinRoom}");

        // The mooring's rules, each on a map where it changes the answer (found by `-- --scan-moorings`):
        // a lane that would cross a road goes round it; a lane that would run over a pin makes the mooring
        // look past the fan, further along the coast.
        int ruleCases = 0;
        foreach ((string home, string seed, string cityId, bool road) in new[]
                 {
                     ("VK", "MOORVK8", "VK-1-6", true), ("VK", "MOORVK15", "VK-1-7", true), ("SL", "MOORSL44", "SL-1-7", false),
                 })
        {
            run.NewRun(seed, home);
            MapGraph graph = run.Graph;
            MapNode city = run.FindNode(cityId);
            string where = $"mooring {seed} {cityId}";
            Expect(city != null && graph.IsLandingChoice(city), $"{where}: premise — it is a landing of this map");
            if (city == null) continue;
            Vector2 straight = graph.MooringStraightOutFrom(city), chosen = graph.MooringOf(city);
            float turned = Mathf.Abs(Mathf.RadToDeg(Mathf.AngleDifference((straight - graph.Center).Angle(), (chosen - graph.Center).Angle())));
            if (road)
            {
                Expect(graph.LaneRoadCrossings(straight, city) > 0, $"{where}: premise — the lane straight out crosses a road");
                Expect(graph.LaneRoadCrossings(chosen, city) == 0 && turned > 1f && turned <= MapGenTable.ShipFanDeg + 0.1f,
                    $"{where}: the mooring must turn aside within the fan to a lane that crosses no road (turned {turned:0.0}°, {graph.LaneRoadCrossings(chosen, city)} crossing(s))");
            }
            else
            {
                Expect(graph.LaneRoom(straight, city) < MapGenTable.ShipLanePinRoom, $"{where}: premise — the lane straight out runs over a pin ({graph.LaneRoom(straight, city):0.0} px)");
                Expect(graph.LaneRoom(chosen, city) >= MapGenTable.ShipLanePinRoom && turned > MapGenTable.ShipFanDeg,
                    $"{where}: the mooring must look past the fan for a lane clear of every pin (turned {turned:0.0}°, room {graph.LaneRoom(chosen, city):0.0} px)");
            }
            ruleCases++;
        }
        GD.Print($"  start    ship           {maps} maps of {Homes.Length} homes: aboard at sea, the generator's map untouched; {landings} landings, each with one mooring {MapGenTable.ShipMooringOffset} px off the coast and a lane on its own land; the tightest lane {tightest:0} px from a pin ({tightestAt}), the longest {longest:0} px ({longestAt})");
    }

    /// <summary>A probe, not a check (<c>-- --scan-moorings=N</c>): over N seeds of each home, how often the
    /// lane straight out from a landing would cross a road or pass too near a pin, and what the mooring
    /// chosen does instead. It names the seeds the check walks for those rules.</summary>
    private void ScanMoorings(int seeds)
    {
        RunState run = RunState.Instance;
        int landings = 0, straightCrosses = 0, chosenCrosses = 0, straightTight = 0, chosenTight = 0;
        int overAPin = 0, twoRoads = 0, offLand = 0, maps = 0, mapsWithACleanLanding = 0;
        float least = float.MaxValue;
        string leastAt = "";
        var crossingSeeds = new List<string>();
        foreach (string home in Homes)
        {
            for (int n = 0; n < seeds; n++)
            {
                string seed = $"MOOR{home}{n}";
                run.NewRun(seed, home);
                MapGraph graph = run.Graph;
                maps++;
                bool clean = false;
                foreach (MapNode city in run.LandingChoices())
                {
                    landings++;
                    Vector2 straight = graph.MooringStraightOutFrom(city), chosen = graph.MooringOf(city);
                    int before = graph.LaneRoadCrossings(straight, city), after = graph.LaneRoadCrossings(chosen, city);
                    float room = graph.LaneRoom(chosen, city);
                    if (room < least) { least = room; leastAt = $"{seed} {city.Id}"; }
                    if (room < 14f) overAPin++;
                    if (after > 1) twoRoads++;
                    Vector2 landfall = graph.Center + (chosen - graph.Center).Normalized() * graph.CoastRadiusToward(chosen - graph.Center);
                    bool onLand = true;
                    for (int i = 3; i <= 16 && onLand; i++) onLand = graph.Landmasses[0].Contains(landfall.Lerp(city.Pos, i / 16f));
                    if (!onLand) offLand++;
                    if (after == 0 && room >= MapGenTable.ShipLaneClearance && onLand) clean = true;
                    if (before > 0) { straightCrosses++; if (crossingSeeds.Count < 12) crossingSeeds.Add($"{home}:{seed}:{city.Id}({before}→{after})"); }
                    if (after > 0) chosenCrosses++;
                    if (graph.LaneRoom(straight, city) < MapGenTable.ShipLaneClearance) straightTight++;
                    if (graph.LaneRoom(chosen, city) < MapGenTable.ShipLaneClearance) chosenTight++;
                }
                if (clean) mapsWithACleanLanding++;
            }
        }
        GD.Print($"  the chosen lane: least room {least:0.0} px ({leastAt}); under 14 px (over a pin) at {overAPin}; across two roads at {twoRoads}; off its land at {offLand}");
        GD.Print($"  maps with at least one landing whose lane is clear of everything: {mapsWithACleanLanding} of {maps}");
        GD.Print($"moorings: {landings} landings over {seeds} seeds of {Homes.Length} homes");
        GD.Print($"  the straight lane crosses a road at {straightCrosses}; the chosen one at {chosenCrosses}");
        GD.Print($"  the straight lane passes within {MapGenTable.ShipLaneClearance} px of a pin at {straightTight}; the chosen one at {chosenTight}");
        GD.Print("  crossings: " + string.Join(", ", crossingSeeds));
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.LengthSquared() <= 0.0001f ? 0f : Mathf.Clamp((point - a).Dot(ab) / ab.LengthSquared(), 0f, 1f);
        return point.DistanceTo(a + ab * t);
    }

    private void CheckLanding()
    {
        RunState run = RunState.Instance;
        Expect(run.StartNewRunInSlot(0, "GSTARTLAND", "VK", StoryTable.Friendship, out string error), "landing: the run could not start: " + error);
        MapGraph graph = run.Graph;
        MapNode ship = run.Ship;
        List<MapNode> choices = run.LandingChoices();
        MapNode city = choices[choices.Count / 2];
        MapNode inland = graph.Nodes.Find(node => node.WorldIndex == 0 && node.IsCombat && node.Level == 2);
        MapNode abroad = graph.Nodes.Find(node => node.WorldIndex == 1 && node.IsCombat && node.Level == 1);
        MapNode hub = graph.Nodes.Find(node => node.WorldIndex == 0 && node.Kind == NodeKind.TransportHub);
        foreach (MapNode no in new[] { inland, abroad, hub, ship })
            Expect(!run.TryLandAt(no.Id, out string why) && run.AtSea && !string.IsNullOrEmpty(why), $"landing: the ship landed at {no.Id} ({no.Kind}, level {no.Level}, realm {no.Zone})");
        Expect(!run.TryLandAt("NOWHERE", out _) && run.AtSea, "landing: the ship landed at a node that does not exist");
        city.Devoured = true;
        Expect(!run.TryLandAt(city.Id, out _) && run.AtSea, "landing: the ship landed at a town the VOID has taken");
        city.Devoured = false;

        Vector2 mooring = graph.MooringOf(city);
        Vector2 atSea = ship.Pos;
        Expect(run.TryLandAt(city.Id, out error), $"landing: the ship could not land at {city.Id}: {error}");
        Expect(!run.AtSea && run.ShipLandingId == city.Id && graph.ShipLanding == city && ship.Pos.IsEqualApprox(mooring) && !ship.Pos.IsEqualApprox(atSea),
            $"landing: landed, the ship must be moored by {city.Id} at its mooring (at sea {run.AtSea}, by '{run.ShipLandingId}', at {ship.Pos} for {mooring})");
        MapEdge lane = new List<MapEdge>(graph.EdgesOf(ship)).Find(edge => edge.Other(ship) == city);
        Expect(lane != null && lane.Kind == MapEdgeKind.SeaLane && new List<MapEdge>(graph.EdgesOf(ship)).Count == 1 && graph.HasEdge(ship, city),
            $"landing: one lane must join the ship to {city.Id}, and nothing else ({new List<MapEdge>(graph.EdgesOf(ship)).Count} edges, kind {lane?.Kind})");
        Expect(graph.StepsFrom(ship).TryGetValue(city, out int steps) && steps == 1, "landing: the town must be one step from the ship");
        Expect(run.CurrentNodeId == ship.Id && run.Stamina == RunState.MaxStamina && run.Day == 1 && !run.VisitedNodeIds.Contains(city.Id),
            $"landing: landing costs nothing and enters nothing (on {run.CurrentNodeId}, stamina {run.Stamina}, day {run.Day})");
        Expect(!run.TryLandAt(choices[0].Id, out _) && run.ShipLandingId == city.Id, "landing: a ship already in landed a second time");
        Expect(run.LandingChoices().Count == choices.Count, "landing: the landings are the realm's towns whether or not the ship is in");
        // Saved at the click: a run quit during the drift wakes moored.
        Expect(SaveGameService.TryRead(0, out RunSaveData save, out error) && save.Map?.Ship?.LandingNodeId == city.Id,
            $"landing: the landing was not saved at once ('{save?.Map?.Ship?.LandingNodeId}'; {error})");
        GD.Print($"  start    landing        refused at a level-2 town, another realm's, a hub, the ship, a devoured town; at {city.Id} the ship moors, one lane, one step away, nothing spent; once; saved at the click");
    }

    // ================================================================ the sea chest and the altar

    private void CheckChestAndAltar()
    {
        RunState run = RunState.Instance;
        var offers = new HashSet<string>();
        foreach (StoryDef story in StoryTable.All)
        {
            ShipNumbers rules = story.Numbers.Ship;
            string where = $"chest ({story.Id})";
            run.NewRun("GSTARTCHEST", "VK", story.Id);
            Expect(run.Story == story.Id && run.ShipRules == rules, $"{where}: the run does not tell its story ('{run.Story}')");
            List<string> offer = run.ShipChestOffer();
            Expect(offer.Count == rules.ChestChoices && new HashSet<string>(offer).Count == offer.Count && offer.TrueForAll(id => Array.IndexOf(rules.ChestPool, id) >= 0),
                $"{where}: the chest shows [{string.Join(", ", offer)}]; it is {rules.ChestChoices} different items of the story's pool");
            Expect(string.Join(",", run.ShipChestOffer()) == string.Join(",", offer), $"{where}: the chest showed something else when asked again");
            Expect(run.ShipChestPicksLeft == Math.Min(rules.ChestPicks, rules.ChestChoices) && run.ShipChestIsAChoice == (rules.ChestChoices > rules.ChestPicks),
                $"{where}: {run.ShipChestPicksLeft} to take, a choice: {run.ShipChestIsAChoice}");
            ProtagonistState lead = run.FindProtagonist(run.ActiveBuild[0]);
            string wanted = offer[^1];
            string notOffered = Array.Find(rules.ChestPool, id => !offer.Contains(id));

            // The chest is aboard: from the shore it gives nothing. (Aboard is where the run starts.)
            MapNode city = run.LandingChoices()[0];
            Expect(run.TryLandAt(city.Id, out _), $"{where}: could not land");
            run.CurrentNodeId = city.Id;
            Expect(!run.TryTakeFromShipChest(wanted, out string why) && why.Contains("aboard") && !run.EnchantIsFree,
                $"{where}: from the shore the chest gave an item, or the altar a free enchantment ('{why}')");
            run.CurrentNodeId = run.Ship.Id;
            if (notOffered != null)
                Expect(!run.TryTakeFromShipChest(notOffered, out _) && run.Items.Count == 0, $"{where}: the chest gave {notOffered}, which it does not show");
            Expect(!run.TryTakeFromShipChest("twisted_reality", out _), $"{where}: the chest gave TwistedReality");

            Expect(run.TryTakeFromShipChest(wanted, out why), $"{where}: {wanted} could not be taken: {why}");
            Expect(lead.HeldItemDefId == wanted && lead.HeldItemFromBackpack && run.Items.Count == 0 && run.ItemsCollected == 1 && run.ShipChestTaken.Count == 1,
                $"{where}: {wanted} must be in the lead's hand, a real item ({lead.HeldItemDefId}, backpack {run.Items.Count}, collected {run.ItemsCollected})");
            Expect(run.ShipChestPicksLeft == 0 && !run.TryTakeFromShipChest(offer[0], out why) && why.Contains("given") && run.ShipChestTaken.Count == 1,
                $"{where}: a second item came out of the chest ('{why}')");

            // The altar: free while the story allows, on any item, with no Blessing; then a hub's altar.
            string held = lead.HeldItemInstanceId;
            Expect(run.ShipFreeEnchantsLeft == rules.FreeEnchants && run.EnchantIsFree == (rules.FreeEnchants > 0),
                $"{where}: {run.ShipFreeEnchantsLeft} free enchantment(s) left; the story gives {rules.FreeEnchants}");
            bool enchanted = run.TryEnchantPossession(held, out why);
            if (rules.FreeEnchants > 0)
            {
                Expect(enchanted && run.Ledger.EnchantedPossession.Contains(held) && run.ShipEnchantsUsed == 1 && lead.HeldItemDefId == wanted,
                    $"{where}: the ship's altar must enchant {wanted} with no Blessing, and leave it held ({why})");
                Expect(run.ShipFreeEnchantsLeft == rules.FreeEnchants - 1, $"{where}: the free enchantment was not used up");
            }
            else
            {
                Expect(!enchanted && why.Contains("Blessing of Shieldon") && !run.Ledger.EnchantedPossession.Contains(held),
                    $"{where}: a story with no enchantment to start with enchanted {wanted} ('{why}')");
            }
            // Once the ship's own are used, the altar asks for the Blessing, and spends it.
            run.AddItem("fanchens_heart");
            run.AddItem("yukais_rope");
            string other = run.Items.Find(item => item.DefId != wanted && !run.Ledger.EnchantedPossession.Contains(item.InstanceId))?.InstanceId;
            // (Bounded: on a build where the ship's own never run out, the check must fail, not spin.)
            int more = 0;
            while (run.EnchantIsFree && more < 8) { run.TryEnchantPossession(run.Items[^1].InstanceId, out _); more++; }
            Expect(!run.EnchantIsFree && more <= Math.Max(0, rules.FreeEnchants - 1),
                $"{where}: after the first, the ship's altar gave {more} more free enchantment(s) and is {(run.EnchantIsFree ? "still" : "no longer")} free; the story allows {rules.FreeEnchants} in all");
            Expect(!run.TryEnchantPossession(other, out why) && why.Contains("Blessing of Shieldon"), $"{where}: with the ship's own used, the altar enchanted without the Blessing ('{why}')");
            offers.Add(string.Join(",", offer));
        }
        // The seed deals the chest: another seed, another chest (of six seeds, not all the same).
        var bySeed = new HashSet<string>();
        for (int n = 0; n < 6; n++)
        {
            run.NewRun("GSTARTDEAL" + n, "VK", StoryTable.Friendship);
            bySeed.Add(string.Join(",", run.ShipChestOffer()));
        }
        Expect(bySeed.Count > 1, "chest: six seeds were dealt the same three items; the seed deals the chest");
        GD.Print($"  start    chest & altar  five stories: the chest shows its story's count, the same every time; from the shore it gives nothing; an item taken is in the lead's hand; no second one; the altar enchants free while the story allows, then asks for the Blessing; {bySeed.Count} different chests over six seeds");
    }

    // ================================================================ the ship's whetstone and anvil

    /// <summary>The ship's sharpenings (the owner, 2026-12-14: "The initial boat also should have the whetstone and
    /// the anvil"): as many as the story gives, between the two; aboard only; at the cost the story sets.</summary>
    private void CheckTheShipsSharpening()
    {
        RunState run = RunState.Instance;
        foreach (StoryDef story in StoryTable.All)
        {
            ShipNumbers rules = story.Numbers.Ship;
            BlessingNumbers blessing = story.Numbers.Blessing;
            string where = $"sharpening ({story.Id})";
            run.NewRun("GSTARTEDGE", "VK", story.Id);
            Expect(run.ShipSharpensLeft == rules.Sharpens && run.ShipSharpensUsed == 0, $"{where}: a new ship has {run.ShipSharpensLeft} sharpening(s) to give; the story gives {rules.Sharpens}");
            MapNode city = run.LandingChoices()[0];
            Expect(run.TryLandAt(city.Id, out _), $"{where}: could not land");
            run.CurrentNodeId = city.Id;
            Expect(!run.TryUseShipSharpening(out string why) && why.Contains("aboard") && run.ShipSharpensUsed == 0, $"{where}: from the shore the ship's whetstone sharpened ('{why}')");
            run.CurrentNodeId = run.Ship.Id;
            if (rules.SharpenTakesTheDay && blessing.StaminaNeeded > 0)
            {
                run.Stamina = blessing.StaminaNeeded - 1;
                Expect(!run.TryUseShipSharpening(out why) && why.Contains("stamina") && run.ShipSharpensUsed == 0,
                    $"{where}: with {run.Stamina} stamina a sharpening that takes the day's stamina (it asks for {blessing.StaminaNeeded}) was given ('{why}')");
                run.Stamina = RunState.MaxStamina;
            }
            // Bounded: on a build where the sharpenings never run out, the check must fail, not spin.
            int used = 0;
            while (used < 8 && run.TryUseShipSharpening(out _)) used++;
            Expect(used == rules.Sharpens && run.ShipSharpensLeft == 0 && !run.TryUseShipSharpening(out why) && why.Contains("no sharpening"),
                $"{where}: the ship gave {used} sharpening(s); the story gives {rules.Sharpens} in all, between the whetstone and the anvil ('{why}')");
            // What a sharpening is: the story's ATK or DEF, to every fighter.
            run.GrantProtagonist("Pixolotl");
            run.SharpenWeapon();
            run.SharpenArmor();
            run.SharpenArmor();
            Expect(run.Owned.Count == 2 && run.Owned.TrueForAll(p => p.BonusAtk == blessing.SharpenAtk && p.BonusDef == 2 * blessing.SharpenDef),
                $"{where}: Sharpen Weapon once and Sharpen Armor twice gave ATK [{string.Join(", ", run.Owned.ConvertAll(p => p.BonusAtk))}] and DEF [{string.Join(", ", run.Owned.ConvertAll(p => p.BonusDef))}]; the story's are +{blessing.SharpenAtk} and +{blessing.SharpenDef} each, to every fighter");
        }
        GD.Print("  start    sharpening     five stories: the ship has its story's sharpenings between the whetstone and the anvil; none from the shore; none without the stamina it takes; no more than the story gives; a sharpening is the story's ATK or DEF to every fighter");
    }

    /// <summary>
    /// "Don't hard code those options" (the owner, 2026-12-13): every shelter number is a story's, so a story's
    /// file alone changes it. Three files are patched in memory, as a designer would write them, and the game
    /// must follow with no code: a ship with no sharpening, a ship whose sharpening is free, a fire with two
    /// weaker spirits, a Blessing that asks for no stamina, hubs with no chest and hubs that all have one.
    /// </summary>
    private void CheckAStoryChangesTheNumbers()
    {
        RunState run = RunState.Instance;
        Func<string, string> read = Balance.ReadText;
        var patches = new Dictionary<string, (string Key, string Json)[]>
        {
            // "Nothing is given twice": no sharpening aboard, no chest in any hub, one heart (2026-12-14).
            ["Stories/Tribulation"] = new[] { ("ship", "\"sharpens\": 0"), ("hub", "\"chestShare\": 0"), ("lives", "\"hearts\": 1") },
            // A gift, like the enchantment; a smaller fire; every hub with a chest; five hearts.
            ["Stories/Adventure"] = new[] { ("ship", "\"sharpenTakesTheDay\": false, \"sharpens\": 2"), ("blessing", "\"fireSpirits\": 2, \"fireSpiritHealShare\": 0.2, \"fireSpiritExcessPerMaxHp\": 2, \"staminaNeeded\": 0, \"sharpenAtk\": 4"), ("hub", "\"chestShare\": 1"), ("lives", "\"hearts\": 5") },
        };
        try
        {
            Balance.ReadText = file =>
            {
                string text = read(file);
                foreach (KeyValuePair<string, (string Key, string Json)[]> patch in patches)
                {
                    if (text == null || file != Balance.FileOf(patch.Key)) continue;
                    var tree = System.Text.Json.Nodes.JsonNode.Parse(text).AsObject();
                    foreach ((string key, string json) in patch.Value)
                    {
                        var section = tree[key] as System.Text.Json.Nodes.JsonObject ?? new System.Text.Json.Nodes.JsonObject();
                        foreach (KeyValuePair<string, System.Text.Json.Nodes.JsonNode> pair in System.Text.Json.Nodes.JsonNode.Parse("{" + json + "}").AsObject())
                            section[pair.Key] = pair.Value.DeepClone();
                        tree[key] = section;
                    }
                    return tree.ToJsonString();
                }
                return text;
            };
            Balance.Forget();
            foreach (string problem in StoryTable.Validate()) Expect(false, "story numbers: a patched story does not read: " + problem);

            // Tribulation, with the sharpening and the chests taken away.
            run.NewRun("GSTARTDIAL", "VK", StoryTable.Tribulation);
            MapNode city = run.LandingChoices()[0];
            run.TryLandAt(city.Id, out _);
            Expect(run.ShipRules.Sharpens == 0 && run.ShipSharpensLeft == 0 && !run.TryUseShipSharpening(out _), "story numbers: a story whose file gives the ship no sharpening still sharpens aboard");
            StationOffer cold = ShipOffer(run, ShelterTable.Whetstone, RunState.MaxStamina);
            Expect(!cold.Enabled && cold.Reason.Contains("tribulation") && cold.Reason.Contains("cold") && !cold.ShowsCost,
                $"story numbers: with no sharpening in its story the ship's whetstone must be closed and say so ('{cold.Reason}')");
            Expect(StoryTable.ShipLine(run.ShipRules).Contains("no sharpening"), $"story numbers: the picker's line for a ship with no sharpening is '{StoryTable.ShipLine(run.ShipRules)}'");
            int hubs = 0, chests = 0;
            foreach (MapNode node in run.Graph.Nodes)
                if (node.Kind == NodeKind.TransportHub && !node.IsShip) { hubs++; if (run.HubHasChest(node.Id)) chests++; }
            Expect(hubs > 5 && chests == 0, $"story numbers: with hub.chestShare 0, {chests} of {hubs} hubs hold a chest");
            Expect(run.Hearts == 1 && run.HeartsShown == 1 && !run.CanSpareAHeart, $"story numbers: with lives.hearts 1 a run must begin on one heart, with none to spare ({run.Hearts} of {run.HeartsShown})");

            // Adventure, with a free sharpening (two of them), a smaller fire and a chest in every hub.
            run.NewRun("GSTARTDIAL", "VK", StoryTable.Adventure);
            run.TryLandAt(run.LandingChoices()[0].Id, out _);
            BlessingNumbers blessing = run.BlessingRules;
            Expect(run.ShipSharpensLeft == 2 && !run.ShipRules.SharpenTakesTheDay && blessing.FireSpirits == 2 && blessing.StaminaNeeded == 0,
                $"story numbers: the patched adventure reads {run.ShipSharpensLeft} sharpenings, taking the day {run.ShipRules.SharpenTakesTheDay}, {blessing.FireSpirits} spirits, {blessing.StaminaNeeded} stamina");
            StationOffer free = ShipOffer(run, ShelterTable.Anvil, stamina: 0);
            Expect(free.Enabled && !free.TakesStamina && !free.ShowsCost && free.Line.Contains("free") && free.Line.Contains("2 left"),
                $"story numbers: a sharpening the story gives for nothing must be open with no stamina, and wear no sign of a cost ('{free.Line}', takes stamina {free.TakesStamina})");
            run.Stamina = 0;
            Expect(run.TryUseShipSharpening(out _) && run.ShipSharpensLeft == 1, "story numbers: a free sharpening was refused for want of stamina");
            run.SharpenWeapon();
            Expect(run.Owned[0].BonusAtk == 4, $"story numbers: Sharpen Weapon gave +{run.Owned[0].BonusAtk} ATK; the patched story says 4");
            // The fire: two spirits, 20 % each, half of the excess.
            ProtagonistState lead = run.FindProtagonist(run.ActiveBuild[0]);
            lead.HpRatio = 1f;
            Expect(!run.TryGiveFireSpirits(new Dictionary<string, int> { [lead.Id] = 3 }, out _) && run.TryGiveFireSpirits(new Dictionary<string, int> { [lead.Id] = 2 }, out _)
                   && Mathf.IsEqualApprox(lead.SpiritMaxHpPoints, 2f * 20f / 2f),
                $"story numbers: a full fighter given the patched fire's two spirits grew {lead.SpiritMaxHpPoints:0.##} points; two of 20, halved, are 20 (and a third spirit is refused)");
            Expect(Fableland.Shelter.FireSpiritPanel.Explanation(blessing).Contains("two fire spirits") && Fableland.Shelter.FireSpiritPanel.Explanation(blessing).Contains("20%") && Fableland.Shelter.FireSpiritPanel.Explanation(blessing).Contains("half"),
                $"story numbers: the fire's question mark would say '{Fableland.Shelter.FireSpiritPanel.Explanation(blessing)}'");
            // A Blessing that asks for no stamina is open with none left, as before 2026-12-14.
            var tired = ShelterController.Exits(eidolon: false, blessed: true, canCross: false, stamina: 0, blessing.StaminaNeeded);
            Expect(tired.Blessings && run.HasStaminaForABlessing, "story numbers: with blessing.staminaNeeded 0 a hub's Blessing must be open with no stamina left");
            hubs = chests = 0;
            foreach (MapNode node in run.Graph.Nodes)
                if (node.Kind == NodeKind.TransportHub && !node.IsShip) { hubs++; if (run.HubHasChest(node.Id)) chests++; }
            Expect(hubs > 5 && chests == hubs, $"story numbers: with hub.chestShare 1, {chests} of {hubs} hubs hold a chest");
            // Five hearts; and a save from before hearts telling this story loads with its five.
            Expect(run.Hearts == 5 && run.HeartsShown == 5, $"story numbers: with lives.hearts 5 a run must begin on five hearts ({run.Hearts} of {run.HeartsShown})");
            Expect(run.StartNewRunInSlot(2, "GSTARTDIAL", "VK", StoryTable.Adventure, out string error), "story numbers: the patched adventure could not start in a slot: " + error);
            ForgetTheHearts(2);
            run.NewRun("OTHER");   // friendship: three hearts in memory, so only the save's story can give five
            Expect(run.TryLoadRunFromSlot(2, out error) && run.Story == StoryTable.Adventure && run.Hearts == 5,
                $"story numbers: a save from before hearts telling the patched adventure must load with its five ({run.Hearts}; {error})");
            SaveGameService.DeleteSlot(2, out _);
        }
        finally
        {
            Balance.ReadText = read;
            Balance.Forget();
        }
        // The files' own numbers are back.
        Expect(StoryTable.Of(StoryTable.Tribulation).Numbers.Ship.Sharpens == 1 && StoryTable.Of(StoryTable.Adventure).Numbers.Blessing.FireSpirits == 3,
            "story numbers: the stories' own files were not read again after the patched ones");
        GD.Print("  start    story numbers  a story's file alone takes the ship's sharpening away (its whetstone says so, and the picker), makes it free (open with no stamina, no sign of a cost), changes the fire's spirits, what a Blessing asks of stamina, how many hubs hold a chest, and how many hearts a run begins with (an old save of that story loads with them)");
    }

    /// <summary>What a ship's station offers a run standing aboard with that much stamina.</summary>
    private static StationOffer ShipOffer(RunState run, string stationId, int stamina) =>
        ShelterStations.Get(stationId).Offer(new ShelterVisit
        {
            Run = run,
            NodeId = run.Ship.Id,
            Kind = ShelterKind.Ship,
            Blessed = true,
            Stamina = stamina,
            Exits = ShelterController.Exits(eidolon: false, blessed: true, canCross: false, stamina, run.BlessingRules.StaminaNeeded),
        });

    // ================================================================ saves

    private void CheckSaves()
    {
        RunState run = RunState.Instance;
        // At sea.
        Expect(run.StartNewRunInSlot(1, "GSTARTSAVE", "KH", StoryTable.Tribulation, out string error), "saves: the run could not start: " + error);
        Expect(SaveGameService.TryRead(1, out RunSaveData save, out error) && save.Story == StoryTable.Tribulation && save.Map?.Ship != null
               && save.Map.Ship.LandingNodeId == "" && save.CurrentNodeId == "KH-SHIP" && save.ResumeBattleNodeId == "",
            $"saves: a new game's save must hold its story and its ship at sea (story '{save?.Story}', ship {save?.Map?.Ship != null}, on '{save?.CurrentNodeId}'; {error})");
        run.NewRun("OTHER");
        Expect(run.TryLoadRunFromSlot(1, out error) && run.AtSea && run.Story == StoryTable.Tribulation && run.CurrentNodeId == "KH-SHIP" && run.HomeWorld == "KH",
            $"saves: loaded, the run must be at sea aboard its ship, telling its story (at sea {run.AtSea}, '{run.Story}', on {run.CurrentNodeId}; {error})");

        // Moored, with what was taken.
        Expect(run.StartNewRunInSlot(1, "GSTARTSAVE", "VK", StoryTable.Friendship, out error), "saves: the second run could not start: " + error);
        MapNode city = run.LandingChoices()[1];
        run.TryLandAt(city.Id, out _);
        Vector2 mooring = run.Ship.Pos;
        string item = run.ShipChestOffer()[0];
        run.TryTakeFromShipChest(item, out _);
        string held = run.FindProtagonist(run.ActiveBuild[0]).HeldItemInstanceId;
        run.TryEnchantPossession(held, out _);
        Expect(run.TryUseShipSharpening(out _) && run.SaveActiveRun(out _), "saves: the ship's sharpening could not be used and saved");
        run.NewRun("OTHER");
        Expect(run.ShipSharpensUsed == 0, "saves: a new run began with the ship's sharpening used");
        Expect(run.TryLoadRunFromSlot(1, out error), "saves: the moored save did not load: " + error);
        Expect(run.ShipSharpensUsed == 1 && run.ShipSharpensLeft == run.ShipRules.Sharpens - 1, $"saves: loaded, the ship's sharpening must still be used ({run.ShipSharpensUsed} used, {run.ShipSharpensLeft} left)");
        MapNode ship = run.Ship;
        Expect(ship != null && !run.AtSea && run.ShipLandingId == city.Id && ship.Pos.IsEqualApprox(mooring) && run.Graph.HasEdge(ship, run.FindNode(city.Id)),
            $"saves: loaded, the ship must be moored by {city.Id} where it was (by '{run.ShipLandingId}', at {ship?.Pos} for {mooring})");
        Expect(run.ShipChestTaken.Count == 1 && run.ShipChestTaken[0] == item && run.ShipChestPicksLeft == 0 && run.ShipEnchantsUsed == 1 && run.ShipFreeEnchantsLeft == 0
               && run.Ledger.EnchantedPossession.Contains(held) && run.FindProtagonist(run.ActiveBuild[0]).HeldItemDefId == item,
            $"saves: loaded, the chest must be taken from and the altar's enchantment used ({run.ShipChestTaken.Count} taken, {run.ShipEnchantsUsed} used)");

        // A save from before the ship: no ship, no landing to choose, the town it stood on.
        Expect(SaveGameService.TryRead(1, out save, out _), "saves: the save could not be read back");
        MapGraph plain = MapGenerator.Generate(save.Seed, "VK", WorldDef.Resolve(save.WorldPool));
        save.Story = null;
        save.Map.Ship = null;
        save.CurrentNodeId = plain.StartNode.Id;
        save.PreviousNodeId = plain.StartNode.Id;
        save.VisitedNodeIds = new List<string> { plain.StartNode.Id };
        save.LastDayCheckpoint = null;
        Expect(SaveGameService.TryWrite(2, save, out error), "saves: the old save could not be written: " + error);
        Expect(run.TryLoadRunFromSlot(2, out error), "saves: a save from before the ship did not load: " + error);
        Expect(run.Ship == null && !run.AtSea && run.Graph.Nodes.Count == plain.Nodes.Count && run.CurrentNodeId == plain.StartNode.Id && run.Story == StoryTable.Default,
            $"saves: a save from before the ship must load with none, on the town it stood on, as the gentlest story (ship {run.Ship?.Id}, on {run.CurrentNodeId}, '{run.Story}')");
        Expect(run.LandingChoices().Count == 0 && run.ShipChestOffer().Count == 0 && run.ShipChestPicksLeft == 0 && run.ShipFreeEnchantsLeft == 0 && !run.EnchantIsFree
               && run.ShipSharpensLeft == 0 && !run.TryUseShipSharpening(out _),
            "saves: a run with no ship has no landing, no chest, no free enchantment and no sharpening of the ship's");
        Expect(run.SaveActiveRun(out error) && SaveGameService.TryRead(2, out RunSaveData rewritten, out _) && rewritten.Map.Ship == null,
            "saves: written again, a run with no ship was given one");

        // A story this build does not know is kept, and told as the gentlest.
        Expect(SaveGameService.TryRead(1, out save, out _), "saves: the save could not be read back");
        save.Story = "epilogue";
        SaveGameService.TryWrite(1, save, out _);
        Expect(run.TryLoadRunFromSlot(1, out error) && run.Story == "epilogue" && run.StoryRow.Id == StoryTable.Default
               && run.SaveActiveRun(out _) && SaveGameService.TryRead(1, out rewritten, out _) && rewritten.Story == "epilogue",
            $"saves: a story this build does not know must be kept and told as the gentlest ('{run.Story}' → '{run.StoryRow.Id}'; {error})");
        Expect(!run.StartNewRunInSlot(0, "GSTARTBAD", "VK", "epilogue", out error) && error.Contains("story"), "saves: a new game began a story that does not exist");
        GD.Print("  start    saves          the story and the ship are kept: at sea, moored (the mooring, what was taken, the enchantment used); a save from before the ship loads with none and plays on; an unknown story is kept and told as friendship");
    }

    // ================================================================ the VOID

    private void CheckTheVoidTakesTheShip()
    {
        RunState run = RunState.Instance;
        run.NewRun("GSTARTVOID");
        MapGraph graph = run.Graph;
        MapNode ship = run.Ship;
        MapNode early = run.LandingChoices().Find(node => VoidSchedule.ShouldDevour(graph, node, VoidSchedule.FirstLevelHalfDay));
        Expect(early != null, "void: no landing of this map falls on day 10");
        if (early == null) return;
        Expect(!VoidSchedule.IsFlickering(graph, ship, VoidSchedule.FirstLevelHalfDay) && !VoidSchedule.FunctionFalls(graph, ship),
            "void: at sea the ship is joined to no town; nothing takes it");
        run.TryLandAt(early.Id, out _);
        Expect(VoidSchedule.IsFunction(ship) && VoidSchedule.IsFlickering(graph, ship, VoidSchedule.FirstLevelHalfDay) && !VoidSchedule.IsFlickering(graph, ship, VoidSchedule.FirstLevelHalfDay - 1),
            $"void: moored by {early.Id}, which falls at the end of day 10, the ship must flicker on day 10 and not on day 9");
        // A hub too: the warning was only ever given for towns (a hub's fall killed without one).
        MapNode hub = graph.Nodes.Find(node => node.Kind == NodeKind.TransportHub && node.WorldIndex >= 0
            && VoidSchedule.FunctionFalls(graph, node, VoidSchedule.AllOuterCitiesDay));
        Expect(hub != null && VoidSchedule.IsFlickering(graph, hub, VoidSchedule.AllOuterCitiesDay), "void: a hub whose towns all fall tonight must flicker");
        // The run's own word for it — what every door that ends a day asks before it does: aboard the
        // ship on day 10, and on that hub on its last day; not the day before, and not for a run that is over.
        run.Day = VoidSchedule.FirstLevelHalfDay;
        bool shipTonight = run.GroundFallsTonight;
        run.Day = VoidSchedule.FirstLevelHalfDay - 1;
        Expect(run.CurrentNodeId == ship.Id && shipTonight && !run.GroundFallsTonight,
            $"void: aboard the ship moored by {early.Id} the ground falls tonight on day 10 ({shipTonight}) and not on day 9 ({run.GroundFallsTonight})");
        if (hub != null)
        {
            run.CurrentNodeId = hub.Id;
            run.Day = VoidSchedule.AllOuterCitiesDay;
            Expect(run.GroundFallsTonight, $"void: standing on the hub {hub.Id} on the day its towns all fall, the ground falls tonight");
            run.Day = 1;
            Expect(!run.GroundFallsTonight, $"void: standing on the hub {hub.Id} on day 1, nothing falls tonight");
            run.CurrentNodeId = ship.Id;
        }
        Expect(RunState.VoidTonightWarning.Contains("ENDS THE RUN"), "void: the warning must say the run ends");

        // The day's end: the town goes, and the ship moored by it with it. (The player stands elsewhere.)
        MapNode capital = graph.Nodes.Find(node => node.WorldIndex == 0 && node.Kind == NodeKind.Boss);
        run.CurrentNodeId = capital.Id;
        run.Day = VoidSchedule.FirstLevelHalfDay + 1;        // the step reads the day that just ended
        new VoidDevourStep().Run(run);
        Expect(early.Devoured && ship.Devoured && !run.RunFinished, $"void: at the end of day 10 {early.Id} fell ({early.Devoured}) and the ship moored by it must go with it ({ship.Devoured})");

        // A ship moored by a town of the inner half outlasts day 10 and goes on day 20.
        run.NewRun("GSTARTVOID");
        graph = run.Graph;
        ship = run.Ship;
        MapNode late = run.LandingChoices().Find(node => !VoidSchedule.ShouldDevour(graph, node, VoidSchedule.FirstLevelHalfDay));
        run.TryLandAt(late.Id, out _);
        run.CurrentNodeId = graph.Nodes.Find(node => node.WorldIndex == 0 && node.Kind == NodeKind.Boss).Id;
        run.Day = VoidSchedule.FirstLevelHalfDay + 1;
        new VoidDevourStep().Run(run);
        bool lastedTen = !ship.Devoured;
        run.Day = VoidSchedule.FirstLevelAllDay + 1;
        new VoidDevourStep().Run(run);
        Expect(lastedTen && ship.Devoured, $"void: moored by {late.Id} the ship must outlast day 10 ({lastedTen}) and go on day 20 ({ship.Devoured})");
        GD.Print($"  start    the VOID       at sea nothing takes the ship; moored by {early.Id} it flickers on day 10 and goes with its town; by {late.Id} it lasts until day 20; a hub whose towns fall tonight flickers too");
    }

    // ================================================================ a save an older build made in a fight

    private void CheckASaveFromInsideAFight()
    {
        RunState run = RunState.Instance;
        Expect(run.StartNewRunInSlot(2, "GSTARTOLD", "VK", StoryTable.Friendship, out string error), "old fight save: the run could not start: " + error);
        MapNode city = run.LandingChoices()[0];
        run.TryLandAt(city.Id, out _);
        Expect(SaveGameService.TryRead(2, out RunSaveData save, out _), "old fight save: the save could not be read");
        // As v0.21 wrote it from a fight's pause menu: on the fight's node, the day's stamina spent.
        save.CurrentNodeId = city.Id;
        save.PreviousNodeId = run.Ship.Id;
        save.Stamina = 0;
        save.VisitedNodeIds.Add(city.Id);
        save.ResumeBattleNodeId = city.Id;
        save.Owned[0].HpRatio = 0.35f;
        SaveGameService.TryWrite(2, save, out _);
        Expect(run.TryLoadRunFromSlot(2, out error), "old fight save: it did not load: " + error);
        Expect(run.CurrentNodeId == run.Ship.Id && run.Stamina == 1 && !run.CompletedNodeIds.Contains(city.Id) && run.CurrentAdventure == null,
            $"old fight save: it must wake where the player set out from, with the step's one stamina point (on {run.CurrentNodeId}, stamina {run.Stamina})");
        Expect(run.SaveActiveRun(out _) && SaveGameService.TryRead(2, out save, out _) && save.ResumeBattleNodeId == "",
            "old fight save: written again, the save still names a fight to resume");
        // A won fight is not undone: the same mark on a conquered node changes nothing.
        save.CurrentNodeId = city.Id;
        save.CompletedNodeIds.Add(city.Id);
        save.ResumeBattleNodeId = city.Id;
        save.Stamina = 0;
        SaveGameService.TryWrite(2, save, out _);
        Expect(run.TryLoadRunFromSlot(2, out _) && run.CurrentNodeId == city.Id && run.Stamina == 0, "old fight save: a conquered node was treated as a fight in progress");
        GD.Print("  start    old saves      a save v0.21 made inside a fight wakes where the player set out from, with one stamina point, and names no fight when written again");
    }

    // ================================================================ the real scenes

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<T> SceneIs<T>(int budgetTicks) where T : Node
    {
        for (int i = 0; i < budgetTicks; i++)
        {
            if (GetTree().CurrentScene is T scene && scene.IsNodeReady()) return scene;
            await Ticks(1);
        }
        return null;
    }

    private async Task<bool> SceneAt(string path, int budgetTicks)
    {
        for (int i = 0; i < budgetTicks; i++)
        {
            if (GetTree().CurrentScene is { } scene && scene.SceneFilePath == path && scene.IsNodeReady()) return true;
            await Ticks(1);
        }
        return false;
    }

    /// <summary>A picture of the screen, when asked for one (<c>--shots</c>, in a window). A window hidden behind
    /// another draws no frame: two drawn frames, or 3 s of real time at most (TestingCheck's rule).</summary>
    private async Task Shot(string name)
    {
        if (_shots == null) return;
        ulong until = Time.GetTicksMsec() + 3000;
        for (int drawn = 0; drawn < 2; drawn++)
        {
            SignalAwaiter frame = ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            while (!frame.IsCompleted && Time.GetTicksMsec() < until) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!frame.IsCompleted)
            {
                GD.Print($"  shot     no picture '{name}': the window drew no frame in 3 s (is it hidden behind another window?)");
                return;
            }
        }
        Image image = GetViewport().GetTexture().GetImage();
        image?.SavePng(Path.Combine(_shots, name + ".png"));
        GD.Print("  shot     " + Path.Combine(_shots, name + ".png"));
    }

    private async Task Click(Vector2 at)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        await Frames(1);
        foreach (bool pressed in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton
            {
                Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left,
                ButtonMask = pressed ? MouseButtonMask.Left : 0, Pressed = pressed,
            }, true);
        await Frames(2);
    }

    private static void ResetRecord(int newGames, params string[] bosses)
    {
        string path = GameProgress.FilePath;
        if (File.Exists(path)) File.Delete(path);
        GameProgress.Reload();
        GameProgress progress = GameProgress.Current;
        progress.NewGamesStarted = newGames;
        progress.BossesDefeated = new List<string>(bosses);
        progress.Save();
    }

    /// <summary>The save book's bubble: the story first, then the kingdom, with the arrow back; the very
    /// first game is asked its story only.</summary>
    private async Task TheBookAsksTheStory()
    {
        RunState run = RunState.Instance;
        foreach (int slot in new[] { 0, 1, 2 }) SaveGameService.DeleteSlot(slot, out _);
        ResetRecord(newGames: 0);
        int left = 0;
        SaveBook book = SaveBook.Open(this);
        book.LeaveForTheGame = () => left++;
        book.MintSeed = () => "GSBOOK01";
        book.DebugOn = () => false;
        await Frames(3);

        // The very first game: the story, and nothing else.
        book.TakeQuill();
        book.ClickPage();
        WorldPicker picker = book.Picker;
        Expect(book.PickingWorld && picker.Step == WorldPicker.Steps.Story && picker.Story == null && !picker.BackArrowShown && picker.StoryTold == "",
            $"book: a new game must open the bubble on the story (open {book.PickingWorld}, step {picker.Step})");
        foreach (StoryDef story in StoryTable.All)
            Expect(picker.StoryWordShown(story.Id) == story.Word && picker.StoryLineShown(story.Id) == story.Line
                   && picker.StoryShipShown(story.Id) == StoryTable.ShipLine(story.Numbers.Ship),
                $"book: the bubble does not show '{story.Word}' with its line and what its ship gives ('{picker.StoryWordShown(story.Id)}': '{picker.StoryLineShown(story.Id)}' / '{picker.StoryShipShown(story.Id)}')");
        Expect(picker.StoryLineShown(StoryTable.Catastrophe).Contains("told as tribulation"), "book: a story not written yet must say what it is told as");
        picker.ClickPage("VK");
        Expect(picker.Picked == null && left == 0, "book: a kingdom's page answered while the bubble asked the story");
        await Shot("start_book_story");
        picker.ClickStory("nonsense");
        Expect(picker.Step == WorldPicker.Steps.Story && left == 0, "book: a story that does not exist was picked");
        picker.ClickStory(StoryTable.Adventure);
        await Frames(2);
        Expect(left == 1 && !book.PickingWorld && SaveGameService.TryRead(0, out RunSaveData first, out _) && first.Story == StoryTable.Adventure && first.HomeWorld == "VK"
               && first.Seed == "GSBOOK01" && GameProgress.Current.NewGamesStarted == 1,
            $"book: the very first game must start at once in the Vanilla Kingdom, telling the story picked (left {left}, story '{(SaveGameService.TryRead(0, out RunSaveData read, out _) ? read.Story : "no save")}')");
        Expect(run.Story == StoryTable.Adventure && run.AtSea && run.CurrentNodeId == "VK-SHIP", $"book: the run begun is not aboard its ship telling adventure ('{run.Story}', on {run.CurrentNodeId})");

        // A later game: the story, then the kingdom; the arrow goes back.
        ResetRecord(newGames: 1, "KH");
        book.ShowPage(1);
        book.TakeQuill();
        book.ClickPage();
        Expect(book.PickingWorld && book.NewGameSlot == 1 && picker.Step == WorldPicker.Steps.Story, "book: a later game did not open the bubble on the story");
        picker.ClickStory(StoryTable.Tribulation);
        Expect(picker.Step == WorldPicker.Steps.World && picker.Story == StoryTable.Tribulation && picker.StoryTold == "This is a story about tribulation." && picker.BackArrowShown
               && picker.StoryWordShown(StoryTable.Friendship) == "",
            $"book: with a story picked the bubble must ask the kingdom, say the story and show the arrow back (step {picker.Step}, '{picker.StoryTold}', arrow {picker.BackArrowShown})");
        picker.ClickPage("KH");
        Expect(picker.Picked == "KH" && picker.NameShown == "The Kingdom of Horror?", $"book: picking a kingdom shows '{picker.NameShown}'");
        await Shot("start_book_kingdom");
        picker.BackToStories();
        Expect(picker.Step == WorldPicker.Steps.Story && picker.Story == null && picker.Picked == null && picker.NameShown == "" && !picker.BackArrowShown
               && picker.StoryWordShown(StoryTable.Friendship) == "friendship" && left == 1,
            $"book: the arrow must go back to the stories with nothing picked (step {picker.Step}, story '{picker.Story}', '{picker.NameShown}')");
        picker.ClickName();
        Expect(left == 1, "book: the kingdom's name started a game from the story step");
        picker.ClickStory(StoryTable.Friendship);
        picker.ClickPage("KH");
        picker.ClickPage("KH");
        await Frames(2);
        Expect(left == 2 && SaveGameService.TryRead(1, out RunSaveData second, out _) && second.Story == StoryTable.Friendship && second.HomeWorld == "KH",
            $"book: the game must start in the kingdom picked, telling the story picked last (left {left})");

        // Esc from either step puts the bubble away, and only the bubble.
        book.ShowPage(2);
        book.TakeQuill();
        book.ClickPage();
        book.Escape();
        bool fromStory = !book.PickingWorld && book.QuillInHand;
        book.ClickPage();
        picker.ClickStory(StoryTable.Adventure);
        book.Escape();
        Expect(fromStory && !book.PickingWorld && book.QuillInHand && !File.Exists(Path.Combine(SaveGameService.DirectoryOverride, "slot_3.json")),
            "book: Esc must put the bubble away from either step, the quill still in hand and nothing written");
        // The page says what its story is about.
        book.PutQuillBack();
        book.ShowPage(0);
        await Frames(2);
        Label told = book.RightWriting.FindChild("Story", true, false) as Label;
        Label atSea = book.RightWriting.FindChild("AtSea", true, false) as Label;
        Expect(told?.Text == "A story about adventure." && atSea != null && book.RightWriting.FindChild("BattleWaits", true, false) == null,
            $"book: a page must say what its story is about, and that its ship is still at sea ('{told?.Text}', at sea {atSea != null})");
        if (_shots != null) await Frames(40);   // the page's ink fades in
        await Shot("start_book_page");
        book.Close();
        await Frames(2);
        foreach (int slot in new[] { 0, 1, 2 }) SaveGameService.DeleteSlot(slot, out _);
        GD.Print("  start    the book       the bubble asks the story first (five words, each with its line and what its ship gives); the first game starts at once in the Vanilla Kingdom; a later one goes on to the kingdoms, says the story, and its arrow goes back; a page says what its story is about");
    }

    /// <summary>The map of a new game: it asks where to land, answers nothing else, and a ringed town
    /// brings the ship in and opens its room.</summary>
    private async Task<ShelterController> TheMapAsksWhereToLand()
    {
        RunState run = RunState.Instance;
        Expect(run.StartNewRunInSlot(0, "GSTARTMAP", "VK", StoryTable.Friendship, out string error), "map: the run could not start: " + error);
        run.ResumeLoadedRun();
        MapController map = await SceneIs<MapController>(600);
        Expect(map != null, "map: a new game did not open on the map");
        if (map == null) return null;
        await Ticks(12);
        MapNode ship = run.Ship;
        Expect(map.LandingMode && map.LandingBannerText == "Choose where to land", $"map: a run at sea must ask where to land (landing mode {map.LandingMode}, banner '{map.LandingBannerText}')");
        await Shot("start_map_landing");

        // Nothing else answers: the ship itself, a town that is no landing, Finish the Day.
        MapNode inland = run.Graph.Nodes.Find(node => node.WorldIndex == 0 && node.IsCombat && node.Level == 2);
        await Click(map.ScreenOf(ship));
        await Click(map.ScreenOf(inland));
        map.GetNode<Button>("UI/FinishDayButton").EmitSignal(BaseButton.SignalName.Pressed);
        await Ticks(4);
        bool asked = false;
        foreach (Node child in map.GetChildren()) if (child is ConfirmationDialog) asked = true;
        Expect(run.AtSea && run.Day == 1 && run.Stamina == RunState.MaxStamina && !asked && GetTree().CurrentScene == map && run.CurrentAdventure == null,
            $"map: at sea only a landing answers (at sea {run.AtSea}, day {run.Day}, a Finish-the-Day question {asked}, scene {GetTree().CurrentScene?.Name})");

        // A ringed town: the ship comes in, and its room opens. The island is not cut again for it: the
        // ship and its lane are no part of the pages (a quarter of a second, and the map would hitch).
        MapNode city = run.LandingChoices()[2];
        Vector2 atSea = ship.Pos;
        Fableland.Map.Pages.PageModel island = MapController.IslandModelCut;
        Expect(island != null && island.Graph == run.Graph && ReferenceEquals(map.IslandShown, island), "map: premise — the pages view has cut this run's island and shows it");
        _islandAtSea = island;
        await Click(map.ScreenOf(city));
        Expect(!run.AtSea && run.ShipLandingId == city.Id && map.Drifting && !map.LandingMode && map.LandingBannerText == "Landfall",
            $"map: a click on {city.Id} must land the ship there and start its drift (landed '{run.ShipLandingId}', drifting {map.Drifting}, banner '{map.LandingBannerText}')");
        Expect(!map.TokenPosition.IsEqualApprox(ship.Pos), "map: the ship jumped to its mooring; it drifts in");
        await Click(map.ScreenOf(run.LandingChoices()[0]));
        Expect(run.ShipLandingId == city.Id, "map: a click during the drift changed the landing");
        float half = MapController.DriftSeconds * 0.5f;
        await Ticks(Mathf.RoundToInt(half * 60f));
        Vector2 midway = map.TokenPosition;
        Expect(map.Drifting && midway.DistanceTo(atSea) > 10f && midway.DistanceTo(ship.Pos) > 10f,
            $"map: half-way through, the ship must be between the sea and its mooring ({midway.DistanceTo(atSea):0} px from the sea, {midway.DistanceTo(ship.Pos):0} px from the mooring)");
        Expect(ReferenceEquals(MapController.IslandModelCut, island), "map: the landing made the island be cut again (the ship or its lane counted as part of its shape)");
        await Shot("start_map_drift");
        ShelterController shelter = await SceneIs<ShelterController>(900);
        Expect(shelter != null && run.CurrentAdventure?.NodeId == ship.Id, "map: after the drift the ship's room did not open");
        if (shelter != null) await Ticks(40);   // the lead lands on the floor
        GD.Print($"  start    the map        a new game opens on the map; at sea only a ringed town answers; a click on {city.Id} lands the ship (saved), it drifts in, and its room opens");
        return shelter;
    }

    private VirtualPad Pad(ShelterController shelter)
    {
        var pad = new VirtualPad();
        _pads.Add(pad);
        shelter.UseWalkerSource(pad);
        return pad;
    }

    /// <summary>Walks the lead to a station as a player would: hold toward it, let go once in its reach,
    /// come to rest; correct an overshoot.</summary>
    private async Task<bool> WalkTo(ShelterController shelter, VirtualPad pad, string stationId)
    {
        ShelterStationNode target = shelter.Station(stationId);
        if (target == null) return false;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            float dx = target.Position.X - shelter.Walker.GlobalPosition.X;
            if (Mathf.Abs(dx) <= target.WidthPx * 0.25f && shelter.CurrentStation == target) return true;
            pad.Hold(dx > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
            for (int i = 0; i < 60 * 30; i++)
            {
                await Ticks(1);
                float d = target.Position.X - shelter.Walker.GlobalPosition.X;
                if (Mathf.Abs(d) <= target.WidthPx * 0.1f || Mathf.Sign(d) != Mathf.Sign(dx)) break;
            }
            pad.ReleaseAll();
            await Ticks(45);
        }
        return shelter.CurrentStation == target;
    }

    private static T PanelOf<T>(ShelterController shelter) where T : Control
    {
        foreach (Node child in shelter.GetNode("Ui").GetChildren())
            if (child is T panel && panel.Visible && !panel.IsQueuedForDeletion()) return panel;
        return null;
    }

    /// <summary>A window's question mark (the owner, 2026-12-14): beside its title; its explanation out only
    /// while the cursor is over it. (The recruit and shelter check holds the rest: no paragraph.)</summary>
    private async Task ExpectHelp(string where, Control window)
    {
        HelpMark help = window?.FindChild("Help", true, false) as HelpMark;
        var title = window?.FindChild("Title", true, false) as Label;
        Expect(help != null && title != null && help.GetParent() == title.GetParent() && help.Explanation.Length >= 40 && !help.Showing,
            $"{where}: the window must show a \"?\" beside its title, holding its explanation, in until the cursor comes");
        if (help == null || title == null) return;
        foreach (Vector2 at in new[] { help.GetGlobalRect().GetCenter(), title.GetGlobalRect().GetCenter() })
        {
            bool onIt = at == help.GetGlobalRect().GetCenter();
            // (Pushed on every frame waited: in a window the real cursor would take a single push back.)
            for (int i = 0; i < 3; i++)
            {
                GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
                await Frames(1);
            }
            Expect(help.Showing == onIt && (help.ShownText == help.Explanation) == onIt,
                $"{where}: with the cursor {(onIt ? "on" : "off")} the \"?\" its explanation must be {(onIt ? "out" : "gone")} (out: {help.Showing})");
        }
    }

    private static void Press(Node panel, string buttonName)
    {
        if (panel?.FindChild(buttonName, true, false) is Button { Disabled: false } button) button.EmitSignal(BaseButton.SignalName.Pressed);
    }

    /// <summary>The ship's room: its five stations, the chest, the altar's own enchantment, the team board,
    /// and the gangway back to the map.</summary>
    private async Task<MapController> AboardTheShip(ShelterController shelter)
    {
        RunState run = RunState.Instance;
        const string where = "ship's room";
        Expect(shelter.Kind == ShelterKind.Ship && shelter.Layout == ShelterTable.Ship, $"{where}: opened as {shelter.Kind} in the room '{shelter.Layout?.Id}'");
        var built = new HashSet<string>();
        foreach (ShelterStationNode station in shelter.Stations)
            if (station.Usable) built.Add(station.Def.Id);
        Expect(built.SetEquals(ShipStations), $"{where}: built [{string.Join(", ", built)}]; the ship has the gangway, the sea chest, the altar, the team board, the whetstone, the anvil and the lantern");
        Expect(shelter.StatusText.Contains("friendship") && shelter.StatusText.Contains("sea chest waits") && shelter.StatusText.Contains("enchantment of its own")
               && shelter.StatusText.Contains("one sharpening between them"),
            $"{where}: the status line says '{shelter.StatusText}'");
        // What takes the day's stamina wears the sign of it: aboard, the whetstone and the anvil, and nothing else.
        foreach (ShelterStationNode station in shelter.Stations)
        {
            bool edge = station.Def.Id is ShelterTable.Whetstone or ShelterTable.Anvil;
            Expect(station.CostSignShown == edge && !station.Pale && station.Offer.TakesStamina == edge,
                $"{where}: the {station.Def.Id} wears the stamina's sign: {station.CostSignShown} (pale: {station.Pale}); aboard, with stamina and a sharpening to give, the whetstone and the anvil do and nothing else");
        }
        CharacterController walker = shelter.Walker;
        Expect(walker != null && walker.Name == "Pomegraknight" && walker.IsOnFloor() && shelter.CurrentStation == null,
            $"{where}: the lead must stand on the floor, in no station's reach ({walker?.Name} at {walker?.GlobalPosition}, at '{shelter.CurrentStation?.Def.Id}')");
        await Shot("start_ship_room");

        // The sea chest: three to choose from; one taken, to the lead's hand; then it stands open.
        VirtualPad pad = Pad(shelter);
        List<string> offer = run.ShipChestOffer();
        Expect(await WalkTo(shelter, pad, ShelterTable.SeaChest) && shelter.PromptText.Contains("Open the sea chest") && shelter.PromptText.Contains("choose 1 of the 3"),
            $"{where}: at the chest the prompt says '{shelter.PromptText}'");
        Expect(shelter.TryUseStation(), $"{where}: the sea chest could not be used");
        SeaChestPanel chest = PanelOf<SeaChestPanel>(shelter);
        Expect(chest != null && shelter.WalkerFrozen && chest.LeadText.Contains("friendship") && chest.LeadText.Contains("take one"),
            $"{where}: using the chest must open its panel and hold the walker still ('{chest?.LeadText}')");
        foreach (string id in offer)
            Expect(chest?.FindChild("Take_" + id, true, false) is Button { Disabled: false }, $"{where}: the chest shows no Take for {id}");
        await Frames(3);
        await ExpectHelp($"{where} (sea chest)", chest);
        // With a station's own screen up the room's prompt is put away: its key does nothing there, and what
        // it said ("choose 1 of the 3") stops being so the moment an item is taken.
        Expect(shelter.PromptText == "", $"{where}: with the chest's screen open the room's prompt must be put away ('{shelter.PromptText}')");
        await Ticks(4);
        await Shot("start_ship_chest");
        string wanted = offer[1];
        Press(chest, "Take_" + wanted);
        await Ticks(2);
        ProtagonistState lead = run.FindProtagonist(run.ActiveBuild[0]);
        Expect(lead.HeldItemDefId == wanted && chest.NewsText.Contains("hand") && chest.FindChild("Take_" + offer[0], true, false) is Button { Disabled: true }
               && chest.FindChild("Take_" + wanted, true, false) is Button { Text: "Taken" },
            $"{where}: taken, {wanted} must be in the lead's hand and the other Takes shut ('{chest?.NewsText}')");
        Expect(SaveGameService.TryRead(0, out RunSaveData save, out _) && save.Map.Ship.ChestTaken.Count == 1 && save.Owned[0].HeldItemDefId == wanted,
            $"{where}: the item taken was not saved at once");
        Press(chest, "Done");
        await Ticks(3);
        Expect(shelter.PromptText.Contains("sea chest", StringComparison.OrdinalIgnoreCase), $"{where}: the chest's screen closed, the room's prompt must be back ('{shelter.PromptText}')");
        StationOffer closed = shelter.Station(ShelterTable.SeaChest).Offer;
        Expect(!shelter.WalkerFrozen && !closed.Enabled && closed.Reason.Contains(ItemCatalog.DisplayName(wanted)) && !shelter.TryUseStation(),
            $"{where}: emptied, the chest must stand open and say what it gave ('{closed.Line}': '{closed.Reason}')");

        // The altar: the ship's own enchantment, with no Blessing.
        Expect(await WalkTo(shelter, pad, ShelterTable.EnchantingAltar), $"{where}: could not walk to the altar");
        StationOffer altar = shelter.Station(ShelterTable.EnchantingAltar).Offer;
        Expect(altar.Enabled && altar.Line.Contains("free") && shelter.TryUseStation(), $"{where}: the ship's altar must be open, and say its enchantment is free ('{altar.Line}')");
        EnchantPanel enchant = PanelOf<EnchantPanel>(shelter);
        await Frames(3);
        await ExpectHelp($"{where} (altar)", enchant);
        Expect(enchant != null && enchant.HelpText.Contains("ship's own enchantment") && enchant.HelpText.Contains("no Blessing of Shieldon spent"),
            $"{where}: the ship's altar's \"?\" says '{enchant?.HelpText}'");
        Press(enchant, "Enchant_" + lead.HeldItemInstanceId);
        Expect(enchant?.Asking != null && enchant.Asking.DialogText.Contains("ship's own") && enchant.Asking.DialogText.Contains("No Blessing"),
            $"{where}: the altar must ask once, saying no Blessing is spent ('{enchant?.Asking?.DialogText}')");
        enchant?.Asking?.EmitSignal(AcceptDialog.SignalName.Confirmed);
        await Ticks(3);
        Expect(run.Ledger.EnchantedPossession.Contains(lead.HeldItemInstanceId) && lead.HeldItemDefId == wanted && run.ShipFreeEnchantsLeft == 0 && enchant.NewsText.Contains("ship's own"),
            $"{where}: confirmed, {wanted} must be enchanted and still held, the ship's enchantment used ('{enchant?.NewsText}')");
        await Shot("start_ship_altar");
        Press(enchant, "Done");
        await Ticks(3);
        altar = shelter.Station(ShelterTable.EnchantingAltar).Offer;
        Expect(!altar.Enabled && altar.Reason.Contains("spent") && altar.Reason.Contains("Blessing of Shieldon"), $"{where}: used, the altar must close and say why ('{altar.Reason}')");

        // The whetstone: the ship's own sharpening, asked for as a Blessing is; No spends nothing.
        Expect(await WalkTo(shelter, pad, ShelterTable.Whetstone) && shelter.PromptText.Contains("Sharpen Weapon") && shelter.PromptText.Contains($"+{run.BlessingRules.SharpenAtk} ATK")
               && shelter.PromptText.Contains(ShelterStations.ShipSharpeningEndsTheDay),
            $"{where}: at the whetstone the prompt says '{shelter.PromptText}'");
        await Shot("start_ship_whetstone");
        Expect(shelter.TryUseStation(), $"{where}: the whetstone could not be used");
        ConfirmationDialog edgeAsked = shelter.OpenDialog();
        Expect(edgeAsked != null && edgeAsked.Title == "The Ship" && edgeAsked.DialogText.Contains("Sharpen Weapon") && edgeAsked.DialogText.Contains("all your stamina") && edgeAsked.DialogText.Contains("ship's sharpening"),
            $"{where}: the whetstone asked '{edgeAsked?.DialogText}'");
        edgeAsked?.EmitSignal(AcceptDialog.SignalName.Canceled);
        await Ticks(3);
        Expect(shelter.OpenDialog() == null && run.ShipSharpensUsed == 0 && run.Day == 1 && run.Owned[0].BonusAtk == 0, $"{where}: No at the whetstone must spend nothing");

        // The team board is a shelter's own; the lantern ends the day; the gangway leads ashore.
        Expect(await WalkTo(shelter, pad, ShelterTable.TeamBoard) && shelter.TryUseStation() && shelter.TeamBuildOpen, $"{where}: the team board did not open Team Build");
        shelter.CloseTeamBuild();
        await Ticks(20);
        Expect(shelter.Station(ShelterTable.Lantern).Offer.Enabled && shelter.Station(ShelterTable.Gangway).Offer.Enabled, $"{where}: the lantern and the gangway must be open");
        // The lantern ends the day. On the day the ship's town falls that ends the run, and the room
        // must say so as the map does (indoors, no pin flickers); on any other day it only asks.
        Expect(await WalkTo(shelter, pad, ShelterTable.Lantern), $"{where}: could not walk to the lantern");
        foreach ((int day, bool falls) in new[] { (1, false), (VoidSchedule.FirstLevelAllDay, true) })
        {
            run.Day = day;
            Expect(run.GroundFallsTonight == falls && shelter.TryUseStation(), $"{where}: on day {day} the ship's ground falls tonight: {run.GroundFallsTonight}; the lantern must answer");
            ConfirmationDialog asked = shelter.OpenDialog();
            Expect(asked != null && asked.DialogText.Contains("Finish the Day") && asked.DialogText.Contains("ENDS THE RUN") == falls,
                $"{where}: on day {day} the lantern asked '{asked?.DialogText}' (a warning: {falls})");
            asked?.EmitSignal(AcceptDialog.SignalName.Canceled);
            await Ticks(3);
            Expect(shelter.OpenDialog() == null && run.Day == day && !run.RunFinished, $"{where}: No must leave the day as it was");
        }
        run.Day = 1;
        Expect(await WalkTo(shelter, pad, ShelterTable.Gangway) && shelter.PromptText.Contains("Go ashore"), $"{where}: at the gangway the prompt says '{shelter.PromptText}'");
        Expect(shelter.TryUseStation(), $"{where}: the gangway could not be used");
        MapController map = await SceneIs<MapController>(600);
        Expect(map != null && !map.LandingMode && !map.Drifting && map.LandingBannerText == "" && run.CurrentNodeId == run.Ship.Id && run.Stamina == RunState.MaxStamina && run.Day == 1,
            $"{where}: the gangway must lead to the map, on the ship, the day untouched (on {run.CurrentNodeId}, stamina {run.Stamina})");
        if (map != null)
        {
            await Ticks(12);
            await Frames(4);
            // The map scene is made anew here and asks for the island again: it must be handed the one cut
            // before the landing. The ship and its lane are no part of the island's shape.
            Expect(_islandAtSea != null && ReferenceEquals(map.IslandShown, _islandAtSea),
                "ship's room: back on the map the island was cut again, or is not shown (the ship or its lane counted as part of its shape)");
            await Shot("start_map_moored");
        }
        GD.Print($"  start    the ship       seven stations; the chest shows three, {wanted} taken to the lead's hand and saved, then it stands open; the altar enchants it free, once; the whetstone and the anvil wear the stamina's sign, and the whetstone asks before it sharpens; Team Build; the lantern warns on the day the ship's town falls; the gangway leads back to the map");
        return map;
    }

    /// <summary>The ship's whetstone used (2026-12-14): with no stamina it is pale and closed; with stamina it asks,
    /// sharpens every fighter's weapon, uses the ship's one sharpening and ends the day; saved; after it the
    /// whetstone and the anvil both stand cold.</summary>
    private async Task TheShipsWhetstone()
    {
        RunState run = RunState.Instance;
        const string where = "ship's whetstone";
        Expect(run.StartNewRunInSlot(1, "GSTARTEDGE", "VK", StoryTable.Friendship, out string error), $"{where}: the run could not start: " + error);
        Expect(run.TryLandAt(run.LandingChoices()[0].Id, out _), $"{where}: could not land");
        run.GrantProtagonist("Pixolotl");
        int atk = run.BlessingRules.SharpenAtk;

        // No stamina: the two cannot be paid for. Pale, no sign, and they say why.
        run.Stamina = 0;
        run.BeginAdventure(run.Ship.Id);
        ShelterController shelter = await SceneIs<ShelterController>(900);
        Expect(shelter != null && shelter.Kind == ShelterKind.Ship, $"{where}: the ship's room did not open");
        if (shelter == null) return;
        await Ticks(40);
        foreach (string id in new[] { ShelterTable.Whetstone, ShelterTable.Anvil })
        {
            ShelterStationNode tired = shelter.Station(id);
            Expect(tired != null && tired.Pale && !tired.CostSignShown && !tired.Offer.Enabled && tired.Offer.Reason.Contains("stamina"),
                $"{where}: with no stamina the {id} must be pale, with no sign, closed for want of stamina (pale {tired?.Pale}, sign {tired?.CostSignShown}, '{tired?.Offer.Reason}')");
        }
        Expect(shelter.Station(ShelterTable.Lantern).Offer.Enabled && !shelter.Station(ShelterTable.Lantern).Pale, $"{where}: with no stamina the lantern must stay open, and is not pale");
        run.Stamina = RunState.MaxStamina;
        run.ReturnToMap();
        Expect(await SceneIs<MapController>(600) != null, $"{where}: the map did not open");

        // Stamina in hand: it asks, sharpens, uses the ship's sharpening and ends the day.
        run.BeginAdventure(run.Ship.Id);
        shelter = await SceneIs<ShelterController>(900);
        if (shelter == null) return;
        await Ticks(40);
        VirtualPad pad = Pad(shelter);
        Expect(shelter.Station(ShelterTable.Whetstone)?.CostSignShown == true && shelter.Station(ShelterTable.Anvil)?.CostSignShown == true, $"{where}: with stamina the whetstone and the anvil must wear the sign again");
        Expect(await WalkTo(shelter, pad, ShelterTable.Whetstone) && shelter.TryUseStation(), $"{where}: the whetstone could not be used");
        shelter.OpenDialog()?.EmitSignal(AcceptDialog.SignalName.Confirmed);
        Expect(await SceneIs<MapController>(600) != null && run.Day == 2 && run.ShipSharpensUsed == 1 && run.ShipSharpensLeft == 0 && run.Owned.Count == 2 && run.Owned.TrueForAll(p => p.BonusAtk == atk && p.BonusDef == 0),
            $"{where}: confirmed, every fighter's ATK must be +{atk}, the ship's sharpening used and the day over (day {run.Day}, {run.ShipSharpensUsed} used, ATK [{string.Join(", ", run.Owned.ConvertAll(p => p.BonusAtk))}])");
        Expect(SaveGameService.TryRead(1, out RunSaveData save, out _) && save.Map.Ship.SharpensUsed == 1 && save.Day == 2 && save.Owned.TrueForAll(p => p.BonusAtk == atk),
            $"{where}: the sharpening and what it gave were not saved");

        // Used: the whetstone and the anvil both stand cold, and say so.
        run.BeginAdventure(run.Ship.Id);
        shelter = await SceneIs<ShelterController>(900);
        if (shelter == null) return;
        await Ticks(40);
        pad = Pad(shelter);
        foreach (string id in new[] { ShelterTable.Whetstone, ShelterTable.Anvil })
        {
            ShelterStationNode cold = shelter.Station(id);
            Expect(cold != null && cold.Pale && !cold.CostSignShown && !cold.Offer.Enabled && cold.Offer.Reason.Contains("used"),
                $"{where}: with the ship's sharpening used the {id} must be pale and closed, and say why (pale {cold?.Pale}, sign {cold?.CostSignShown}, '{cold?.Offer.Reason}')");
        }
        Expect(shelter.StatusText.Contains("sharpening is used"), $"{where}: the status line says '{shelter.StatusText}'");
        Expect(shelter.Station(ShelterTable.Anvil) != null && await WalkTo(shelter, pad, ShelterTable.Anvil) && !shelter.TryUseStation() && shelter.OpenDialog() == null && run.Owned[0].BonusDef == 0,
            $"{where}: the anvil is not there, or sharpened after the ship's one sharpening was used");
        await Shot("start_ship_used");
        run.ReturnToMap();
        await SceneIs<MapController>(600);
        SaveGameService.DeleteSlot(1, out _);
        GD.Print($"  start    the whetstone  aboard with no stamina the whetstone and the anvil are pale and say why; with stamina they wear the sign; the whetstone, confirmed, gives every fighter +{atk} ATK, uses the ship's one sharpening and ends the day (saved); after it both stand cold");
    }

    /// <summary>A fight entered from the map and quit before its goal resolves leaves the run as it was
    /// before the step; quit after it resolves, its result is kept. Every load opens on the map. Returns the
    /// map it ends on (the run aboard its ship, on day 2), or null when a step failed.</summary>
    private async Task<MapController> AFightQuitUnfinished(MapController map)
    {
        RunState run = RunState.Instance;
        MapNode ship = run.Ship;
        string shipId = ship.Id;
        string cityId = run.ShipLandingId;
        string leadId = run.ActiveBuild[0];
        string where = $"fight at {cityId}";

        // A point of the day's stamina is spent already and nothing has been written since (as after a walk
        // between places already visited): what the slot must hold is the run at the step, not an older save.
        run.Stamina = RunState.MaxStamina - 1;
        // The step in: one stamina point, then the fight takes the rest.
        await Click(map.ScreenOf(run.FindNode(cityId)));
        GameManager arena = await SceneIs<GameManager>(900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == cityId && run.Stamina == 0 && run.CurrentNodeId == cityId && run.VisitedNodeIds.Contains(cityId),
            $"{where}: a click on the ship's town must open its fight (on {run.CurrentNodeId}, stamina {run.Stamina})");
        if (arena == null) return null;
        await Ticks(30);
        // The fight goes badly, and the player leaves it by the pause menu.
        arena.PlayerBody?.TakeHit(new HitInfo(40f, Vector2.Zero));
        GetViewport().PushInput(new InputEventAction { Action = "pause", Pressed = true });
        await Frames(2);
        PauseMenu pause = arena.GetNodeOrNull<PauseMenu>("PauseMenu");
        Expect(pause != null && pause.QuitText == GameManager.UndecidedQuitText && pause.QuitNote == GameManager.UndecidedQuitNote && pause.QuitNote.Contains("not saved"),
            $"{where}: in a fight not yet decided the pause menu must say what quitting does ('{pause?.QuitText}': '{pause?.QuitNote}')");
        await Shot("start_fight_pause");
        PressNamed(pause, GameManager.UndecidedQuitText);
        Expect(await SceneAt("res://Scenes/Menu.tscn", 600), $"{where}: quitting the fight did not return to the title");
        Expect(SaveGameService.TryRead(0, out RunSaveData save, out _) && save.CurrentNodeId == shipId && save.Stamina == RunState.MaxStamina - 1
               && !save.VisitedNodeIds.Contains(cityId) && save.ResumeBattleNodeId == "" && Mathf.IsEqualApprox(save.Owned[0].HpRatio, 1f),
            $"{where}: the slot must hold the run as it stood before the step (on {save?.CurrentNodeId}, stamina {save?.Stamina}, HP {save?.Owned[0].HpRatio:0.00})");

        // Continue: the map, before the fight; and the fight can be tried again.
        Expect(run.TryLoadRunFromSlot(0, out string error), $"{where}: the save did not load: {error}");
        run.ResumeLoadedRun();
        map = await SceneIs<MapController>(600);
        Expect(map != null && GetTree().CurrentScene is MapController && run.CurrentAdventure == null,
            $"{where}: Continue must open on the map, never in a fight (scene {GetTree().CurrentScene?.Name})");
        if (map == null) return null;
        await Ticks(12);
        Expect(run.CurrentNodeId == shipId && run.Stamina == RunState.MaxStamina - 1 && run.Day == 1 && !run.VisitedNodeIds.Contains(cityId) && !run.CompletedNodeIds.Contains(cityId)
               && Mathf.IsEqualApprox(run.FindProtagonist(leadId).HpRatio, 1f) && run.FindProtagonist(leadId).HeldItemDefId != null,
            $"{where}: back on the map the run must be as it was before the fight (on {run.CurrentNodeId}, stamina {run.Stamina}, HP {run.FindProtagonist(leadId).HpRatio:0.00})");
        await Click(map.ScreenOf(run.FindNode(cityId)));
        arena = await SceneIs<GameManager>(900);
        Expect(arena != null && run.CurrentAdventure?.NodeId == cityId, $"{where}: the fight could not be tried again");
        if (arena == null) return null;
        await Ticks(30);

        // Decided, a fight is the run's: Save & Quit keeps it, and Continue still opens on the map.
        arena.CurrentMission.DebugForceComplete();
        for (int i = 0; i < 600 && !arena.GoalResolved; i++) await Ticks(1);
        GetViewport().PushInput(new InputEventAction { Action = "pause", Pressed = true });
        await Frames(2);
        pause = arena.GetNodeOrNull<PauseMenu>("PauseMenu");
        Expect(arena.GoalResolved && pause != null && pause.QuitText == "Save & Quit" && pause.QuitNote == "", $"{where}: once decided, the pause menu is a plain Save & Quit ('{pause?.QuitText}')");
        PressNamed(pause, "Save & Quit");
        Expect(await SceneAt("res://Scenes/Menu.tscn", 600), $"{where}: Save & Quit did not return to the title");
        Expect(run.TryLoadRunFromSlot(0, out error) && run.CompletedNodeIds.Contains(cityId) && run.CurrentNodeId == cityId && run.Stamina == 0,
            $"{where}: a fight quit after its goal resolved must keep its result (conquered {run.CompletedNodeIds.Contains(cityId)}, on {run.CurrentNodeId}; {error})");
        run.ResumeLoadedRun();
        map = await SceneIs<MapController>(600);
        Expect(map != null, $"{where}: Continue after a decided fight did not open on the map");
        if (map == null) return null;

        // The ship stays on the map: the next day the player walks back along its lane, one step, and its
        // room opens again — the chest as it was left, the altar's own enchantment used.
        await Ticks(12);
        map.GetNode<Button>("UI/FinishDayButton").EmitSignal(BaseButton.SignalName.Pressed);
        await Ticks(4);
        foreach (Node child in map.GetChildren())
            if (child is ConfirmationDialog asked) asked.EmitSignal(AcceptDialog.SignalName.Confirmed);
        for (int i = 0; i < 900 && run.Day == 1; i++) await Ticks(1);
        map = await SceneIs<MapController>(600);
        Expect(map != null && run.Day == 2 && run.Stamina == RunState.MaxStamina && run.CurrentNodeId == cityId, $"{where}: the day did not end on the conquered town (day {run.Day}, stamina {run.Stamina})");
        if (map == null) return null;
        await Ticks(12);
        await Click(map.ScreenOf(run.Ship));
        ShelterController aboard = await SceneIs<ShelterController>(900);
        Expect(aboard != null && aboard.Kind == ShelterKind.Ship && run.CurrentNodeId == shipId && run.Stamina == RunState.MaxStamina - 1,
            $"{where}: the next day a click on the ship must walk back to it, one step, and open its room (on {run.CurrentNodeId}, stamina {run.Stamina})");
        if (aboard == null) return null;
        await Ticks(20);
        Expect(!aboard.Station(ShelterTable.SeaChest).Offer.Enabled && run.ShipChestTaken.Count == 1 && run.ShipFreeEnchantsLeft == 0,
            $"{where}: come back to, the ship is as it was left (taken {run.ShipChestTaken.Count}, free enchantments left {run.ShipFreeEnchantsLeft})");
        run.ReturnToMap();
        map = await SceneIs<MapController>(600);
        Expect(map != null, $"{where}: the ship's room did not hand back to the map");
        if (map == null) return null;
        // A fall is no fight left: the hearts' walk goes on from here (GameStartCheck.Hearts.cs) — a fall with a
        // heart left, a restart, a fight entered without the map's step, and the last heart's fall, which ends the run.
        GD.Print($"  start    a fight quit   entered from the map, quit undecided: the pause menu says so, the slot holds the run from before the step, Continue opens on the map with the stamina and HP it had, and the fight can be tried again; quit decided, its result is kept; the ship is walked back to the next day, as it was left");
        return map;
    }

    private static void PressNamed(Node root, string text)
    {
        if (root == null) return;
        foreach (Node node in root.FindChildren("*", "Button", true, false))
            if (node is Button button && button.Text == text) { button.EmitSignal(BaseButton.SignalName.Pressed); return; }
    }
}
