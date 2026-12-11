namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Liquids;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// The lava machines, headless (KingdomOfHorror.gdd §5.8; `lavaTrap` and `trapPlate`, Scripts/MapCreation/Runtime/
/// Objects/LavaTrapBehaviour.cs). First the data: the four machines' numeric files read, each in its mode, and the
/// names agree (the behaviour list, the registry, the liquids' sources, every kind's `numbers`). Then a stage of its
/// own, built as a fight builds a map, with kinds made here (it never waits on the realm's art): a floor 48 m long
/// under four shallow basins (each a bed on the plain floor, 0.6 m deep, no channel under the spout), and on each a
/// machine read from one of the real files — a clock (the Lava Wheel's, with a placed <c>delaySec</c>), a clock a
/// blow stops (the Lava Gargoyle's), a strike (the Witch's Cauldron's) and a touch (the Pumpkin Furnace's) set off by
/// a plate. On the fight's clock and the physics tick: a clock trips after its wait and its delay, warns, pours
/// (its source on, its basin filling), stops and waits again; a blow trips a strike machine, counts once an attack,
/// and is ignored while it cools; its part turns to its pour angle and back; a blow on a stopping clock mid-pour
/// stops it, and it rests before its clock runs again; a plate is not pressed by a foe, is pressed by a fighter, sets
/// its machine off, and held down sets it off again once it has cooled.
///
///     Godot --headless --path . res://Scenes/Liquids/LavaTrapCheck.tscn      # exit 0 = clean
/// </summary>
public partial class LavaTrapCheck : Node2D
{
    private const string PlayerScene = "res://Scenes/Pomegraknight.tscn";
    private const string CrabScene = "res://Scenes/Foes/CrabFoe.tscn";
    private const string Sprite = "res://Assets/Objects/KingdomOfHorror/brazier.png";   // any picture: 71 × 141
    private const int SpeedUp = 8;
    private const int Cols = 48, Rows = 16, FloorRow = 13;
    private const float WheelDelaySec = 3f;
    private const float PourDeg = 70f;

    private static float M(float metres) => Units.Px(metres);
    private static float FloorY => M(FloorRow);

    private readonly List<string> _problems = new();
    private int _checks;
    private bool _clockOn;
    private double _elapsed;

    public override async void _Ready()
    {
        InputDefaults.Ensure();
        int tps = Engine.PhysicsTicksPerSecond;
        double scale = Engine.TimeScale;
        try
        {
            ProbeFiles();
            Engine.PhysicsTicksPerSecond = tps * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await ProbeStage();
        }
        catch (Exception e)
        {
            _problems.Add("lava trap check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = tps;
            Engine.TimeScale = scale;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"LavaTrapCheck: OK ({_checks} checks)" : $"LavaTrapCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_clockOn) _elapsed += delta;
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>Waits until the fight's clock has run <paramref name="seconds"/> since the stage started.</summary>
    private async Task At(float seconds)
    {
        for (int guard = 0; guard < 200000 && _elapsed < seconds; guard++) await Ticks(1);
    }

    // ── 1. The data ──────────────────────────────────────────────────────────────────────

    private void ProbeFiles()
    {
        var expected = new Dictionary<string, (LavaTrapMode Mode, bool Stops)>
        {
            ["WitchCauldron"] = (LavaTrapMode.Strike, false),
            ["PumpkinFurnace"] = (LavaTrapMode.Touch, false),
            ["LavaWheel"] = (LavaTrapMode.Clock, false),
            ["LavaGargoyle"] = (LavaTrapMode.Clock, true),
        };
        foreach (var (id, (mode, stops)) in expected)
        {
            string path = LavaTrapNumbers.PathOf(id);
            Expect(BalanceRegistry.Obstacles.Any(r => r.Path == path && r.Id == id && r.Type == typeof(LavaTrapNumbers)),
                $"files: no obstacle row reads {path} as LavaTrapNumbers");
            LavaTrapNumbers n = null;
            try { n = Balance.Load<LavaTrapNumbers>(path); }
            catch (Exception e) { _problems.Add($"files: {path} does not read: {e.Message}"); }
            if (n == null) continue;
            Expect(n.Trigger.Mode == mode && n.Blow.Stops == stops, $"files: {id} is a {n.Trigger.Mode} machine (stops {n.Blow.Stops}), the design says {mode} (stops {stops})");
            Expect(!n.Validate().Any(), $"files: {id}: {string.Join("; ", n.Validate())}");
            Expect(n.Pour.Liquid == LiquidNumbers.LavaId, $"files: {id} pours '{n.Pour.Liquid}', not lava");
        }
        Expect(MapBehaviourTypes.IsKnown(LavaTrapBehaviour.Type) && MapBehaviourTypes.IsKnown(TrapPlateBehaviour.Type),
            "names: the data's behaviour list knows lavaTrap and trapPlate");
        Expect(MapBehaviourRegistry.IsKnown(LavaTrapBehaviour.Type) && MapBehaviourRegistry.IsKnown(TrapPlateBehaviour.Type),
            "names: the runtime registry builds lavaTrap and trapPlate");
        Expect(Array.IndexOf(MapLiquids.SourceBehaviours, LavaTrapBehaviour.Type) >= 0, "names: a lavaTrap is a source of the map's liquids");

        // Every kind of the realm's that is a machine names a file that reads (the realm's own kinds, when cut).
        ObjectKindRegistry.EnsureLoaded();
        int machines = 0, plates = 0;
        foreach (ObjectKind kind in ObjectKindRegistry.FileKinds)
            foreach (BehaviourDef def in kind.Behaviours ?? new List<BehaviourDef>())
            {
                if (def?.Type == TrapPlateBehaviour.Type)
                {
                    plates++;
                    Expect(kind.Colliders.Exists(c => c.Role == ColliderRoles.Trigger), $"kinds: the plate {kind.Id} has no trigger collider");
                }
                if (def?.Type != LavaTrapBehaviour.Type) continue;
                machines++;
                string id = def.Text("numbers");
                Expect(!string.IsNullOrEmpty(id) && expected.ContainsKey(id), $"kinds: {kind.Id}'s lavaTrap names the numbers '{id}', none of the machines' files");
                string spout = def.Text("spout", "attach:spout");
                Expect(kind.Sockets?.Exists(s => s.Name == spout) == true, $"kinds: {kind.Id} has no socket '{spout}' to pour from");
                string part = def.Text("part");
                Expect(part == null || kind.Parts?.Exists(p => p.Name == part) == true, $"kinds: {kind.Id} names the part '{part}', which it has not");
            }
        GD.Print($"  lava trap files        4 machines' files read; {machines} realm kind(s) are machines, {plates} are plates");
    }

    // ── 2. The stage ─────────────────────────────────────────────────────────────────────

    private static string MachineKind(string id, string numbers) => $$"""
        {
          "id": "{{id}}", "displayName": "{{id}}", "realm": "kh", "category": "structure",
          "art": { "sprite": "{{Sprite}}", "pivot": [36.5, 141] },
          "colliders": [ { "role": "trigger", "shape": "ellipse", "center": [0, -70], "size": [96, 96], "tags": ["hub"] } ],
          "sockets": [ { "name": "attach:spout", "at": [0, -150] } ],
          "parts": [ { "name": "pot", "at": [0, -70], "art": { "sprite": "{{Sprite}}", "pivot": [36.5, 70] } } ],
          "behaviours": [ { "type": "lavaTrap", "numbers": "{{numbers}}", "part": "pot", "restDeg": 0, "pourDeg": {{PourDeg}},
                            "warnShakeDeg": 6, "turnSec": 0.3, "hitRadiusM": 1.0, "collider": 0 } ]
        }
        """;

    private const string PlateKind = $$"""
        {
          "id": "check.trap_plate", "displayName": "check.trap_plate", "realm": "kh", "category": "hazard",
          "art": { "sprite": "{{Sprite}}", "pivot": [36.5, 141] },
          "colliders": [ { "role": "trigger", "shape": "polygon", "points": [[-64, -48], [64, -48], [64, 0], [-64, 0]], "tags": ["plate"] } ],
          "behaviours": [ { "type": "trapPlate", "collider": 0 } ]
        }
        """;

    private static PlacedObject Basin(string id, float x0M, float wM) => new()
    {
        Id = id,
        Kind = "core.basin",
        X = M(x0M),
        Y = FloorY,
        Props = new Dictionary<string, string> { ["liquid"] = LiquidNumbers.LavaId, ["w"] = wM.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), ["depth"] = "0.6" },
    };

    private static PlacedObject Machine(string id, string kind, float xM, Dictionary<string, string> props = null) =>
        new() { Id = id, Kind = kind, X = M(xM), Y = FloorY, Props = props };

    private static T FindIn<T>(Node root, Func<T, bool> which) where T : class
    {
        if (root is T hit && which(hit)) return hit;
        foreach (Node child in root.GetChildren())
            if (FindIn(child, which) is T found) return found;
        return null;
    }

    private static HitInfo Blow(Node2D attacker, string action) => new HitInfo(10f, Vector2.Zero) { Attacker = attacker, CueOwner = "check", CueAction = action };

    private async Task ProbeStage()
    {
        ObjectKindRegistry.EnsureLoaded();      // the file kinds first: a kind registered before them would stop them loading
        foreach (var (id, numbers) in new[] { ("check.trap_clock", "LavaWheel"), ("check.trap_stops", "LavaGargoyle"),
                                              ("check.trap_strike", "WitchCauldron"), ("check.trap_touch", "PumpkinFurnace") })
            ObjectKindRegistry.Register(ObjectKindJson.Parse(MachineKind(id, numbers)));
        ObjectKindRegistry.Register(ObjectKindJson.Parse(PlateKind));

        MapDocument doc = MapDocument.CreateNew("Lava trap check");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        field.GridW = Cols;
        field.GridH = Rows;
        for (int x = 0; x < Cols; x++)
            for (int y = FloorRow; y < Rows; y++)
                field.Tiles.Add(new PlacedTile { DefId = "ground.kh_stone", X = x, Y = y });
        field.Objects ??= new List<PlacedObject>();
        field.Objects.AddRange(new[]
        {
            Basin("pool_clock", 0f, 12f), Basin("pool_stops", 12f, 12f), Basin("pool_strike", 24f, 12f), Basin("pool_touch", 36f, 12f),
            Machine("wheel", "check.trap_clock", 3f, new Dictionary<string, string> { ["delaySec"] = WheelDelaySec.ToString(System.Globalization.CultureInfo.InvariantCulture) }),
            Machine("gargoyle", "check.trap_stops", 15f),
            Machine("cauldron", "check.trap_strike", 27f),
            Machine("furnace", "check.trap_touch", 39f),
            Machine("plate", "check.trap_plate", 44f, new Dictionary<string, string> { ["machine"] = "furnace" }),
        });

        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards, new MapFight(1, new DetRandom("lavatrap:fight")));
        await Ticks(2);

        LavaTrapBehaviour wheel = FindIn<LavaTrapBehaviour>(world, t => t.ObjectId == "wheel");
        LavaTrapBehaviour gargoyle = FindIn<LavaTrapBehaviour>(world, t => t.ObjectId == "gargoyle");
        LavaTrapBehaviour cauldron = FindIn<LavaTrapBehaviour>(world, t => t.ObjectId == "cauldron");
        LavaTrapBehaviour furnace = FindIn<LavaTrapBehaviour>(world, t => t.ObjectId == "furnace");
        TrapPlateBehaviour plate = FindIn<TrapPlateBehaviour>(world, _ => true);
        Expect(wheel != null && gargoyle != null && cauldron != null && furnace != null && plate != null,
            "stage: the map builds four machines and a plate from their kinds");
        if (wheel == null || gargoyle == null || cauldron == null || furnace == null || plate == null) return;
        LiquidWorld liquids = wheel.Liquids;
        Expect(liquids != null && liquids == furnace.Liquids, "stage: a map with machines has liquids, one world for all of them");
        if (liquids == null) return;
        foreach (LavaTrapBehaviour m in new[] { wheel, gargoyle, cauldron, furnace })
            Expect(m.Source >= 0 && !liquids.SourceOn(m.Source), $"stage: {m.ObjectId} is a source of the map's lava, off until it pours");
        Expect(cauldron.Target != null && gargoyle.Target != null && furnace.Target == null && wheel.Target == null,
            "stage: only a machine a blow trips or stops can be struck (the cauldron, the gargoyle)");
        Expect(cauldron.Target != null && cauldron.Target.IsInGroup(CombatTargets.EnemyGroup) && cauldron.Target is IObstacleTarget,
            "stage: a machine's struck circle is an obstacle target on the foe side, no foe");
        LiquidWorld.Basin poolClock = liquids.BasinNamed("pool_clock"), poolStrike = liquids.BasinNamed("pool_strike"), poolTouch = liquids.BasinNamed("pool_touch");
        Expect(poolClock != null && poolStrike != null && poolTouch != null, "stage: the four shallow basins are built");
        Expect(plate.Machine == furnace, "stage: a plate finds its machine by the object id in its prop 'machine'");

        // Before the countdown ends nothing runs: a blow does nothing.
        cauldron.Target?.TakeHit(Blow(null, "early"), cauldron.Target.GlobalPosition - new Vector2(M(1f), 0f));
        await Ticks(3);
        Expect(cauldron.State == LavaTrapBehaviour.Phase.Idle && cauldron.Trips == 0, "clock stopped: a blow before the fight starts does nothing");

        build.Motion.Start();
        _clockOn = true;
        _elapsed = 0;

        await At(0.3f);
        Expect(new[] { wheel, gargoyle, cauldron, furnace }.All(m => m.State == LavaTrapBehaviour.Phase.Idle), "start: every machine is idle");
        Expect(Mathf.Abs(wheel.Left - (wheel.N.Trigger.ArmSec + WheelDelaySec - 0.3f)) < 0.2f,
            $"start: a clock's first wait is its armSec plus the placed delaySec ({wheel.Left:0.00} s left at 0.3 s)");

        // A foe on the plate presses nothing.
        var crab = ResourceLoader.Load<PackedScene>(CrabScene).Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = 5 };
        world.AddChild(crab);
        crab.GlobalPosition = new Vector2(M(44f), FloorY - M(0.7f));
        crab.Init(1);
        await At(1.0f);
        Expect(!plate.Pressed && plate.Presses == 0 && furnace.State == LavaTrapBehaviour.Phase.Idle && furnace.Trips == 0,
            "plate: a foe standing on it presses nothing and sets nothing off");
        crab.QueueFree();

        // A blow on a clock that only a blow stops, while it waits: nothing.
        gargoyle.Target.TakeHit(Blow(null, "idle"), gargoyle.Target.GlobalPosition - new Vector2(M(1f), 0f));
        await Ticks(1);
        Expect(gargoyle.State == LavaTrapBehaviour.Phase.Idle && gargoyle.Trips == 0 && gargoyle.Blows == 1,
            "stops: a blow while it waits neither trips nor stops it");

        // A blow trips the cauldron; the same attack twice in a tick counts once.
        await At(1.2f);
        Vector2 west = cauldron.Target.GlobalPosition - new Vector2(M(1f), 0f);
        cauldron.Target.TakeHit(Blow(null, "swing"), west);
        cauldron.Target.TakeHit(Blow(null, "swing"), west);
        Expect(cauldron.State == LavaTrapBehaviour.Phase.Warn && cauldron.Trips == 1 && cauldron.Blows == 1 && cauldron.LastTrip == "strike",
            $"strike: a blow trips it into its warning, one attack counting once ({cauldron.State}, {cauldron.Blows} blow(s))");

        // A fighter steps onto the plate.
        CharacterController fighter = ResourceLoader.Load<PackedScene>(PlayerScene).Instantiate<CharacterController>();
        world.AddChild(fighter);
        var on = new Vector2(M(44f), FloorY - M(1.1f));
        fighter.GlobalPosition = on;
        fighter.SetSpawnPoint(on);
        fighter.Invincible = true;

        await At(1.2f + cauldron.N.Cycle.WarnSec + 0.1f);
        Expect(cauldron.Pouring && liquids.SourceOn(cauldron.Source), "strike: after its warning it pours, its source on");
        double strikeStart = poolStrike?.Volume ?? 0;

        await At(1.2f + cauldron.N.Cycle.WarnSec + 0.45f);
        Expect(cauldron.PartNode != null, "art: the machine's part is drawn (Part_pot under its art host)");
        if (cauldron.PartNode != null)
            Expect(Mathf.Abs(cauldron.PartNode.RotationDegrees - PourDeg) < 1f, $"art: pouring, its part stands at its pour angle ({cauldron.PartNode.RotationDegrees:0.0}°)");

        await At(2.6f);
        Expect(plate.Pressed && plate.Presses == 1, "plate: a fighter of the player's side standing on it presses it");
        Expect(furnace.Trips == 1 && plate.Tripped == 1 && furnace.LastTrip == "plate:plate" && furnace.State != LavaTrapBehaviour.Phase.Idle,
            $"plate: pressed, it sets its machine off ({furnace.State}, tripped by {furnace.LastTrip ?? "nothing"})");

        float cauldronEnd = 1.2f + cauldron.N.Cycle.WarnSec + cauldron.N.Cycle.PourSec;
        await At(cauldronEnd + 0.4f);
        Expect(cauldron.State == LavaTrapBehaviour.Phase.Cool && !liquids.SourceOn(cauldron.Source), "strike: its pour over, it cools, its source off");
        Expect(poolStrike != null && poolStrike.Volume > strikeStart + 1.0,
            $"basin: a pour onto a plain floor fills the shallow basin laid on it ({strikeStart:0.00} → {poolStrike?.Volume:0.00} m²)");
        if (cauldron.PartNode != null)
            Expect(Mathf.Abs(cauldron.PartNode.RotationDegrees) < 1f, $"art: cooling, its part is back at rest ({cauldron.PartNode.RotationDegrees:0.0}°)");
        cauldron.Target.TakeHit(Blow(null, "again"), west);
        Expect(cauldron.State == LavaTrapBehaviour.Phase.Cool && cauldron.Ignored == 1 && cauldron.Trips == 1, "strike: a blow while it cools is ignored");

        // The wheel's clock: its wait and its delay, then a warning, a pour, and back to its clock.
        float wheelTrip = wheel.N.Trigger.ArmSec + WheelDelaySec;
        await At(wheelTrip - 0.3f);
        Expect(wheel.State == LavaTrapBehaviour.Phase.Idle && wheel.Trips == 0, "clock: idle until its wait and its delay are over");
        await At(wheelTrip + 0.3f);
        Expect(wheel.State == LavaTrapBehaviour.Phase.Warn && wheel.Trips == 1 && wheel.LastTrip == "clock", $"clock: it trips itself and warns ({wheel.State})");

        // The gargoyle: its clock trips it; struck mid-pour it stops and rests.
        float garPour = gargoyle.N.Trigger.ArmSec + gargoyle.N.Cycle.WarnSec;
        await At(garPour + 0.5f);
        Expect(gargoyle.Pouring && liquids.SourceOn(gargoyle.Source), "stops: its clock sets it pouring");
        gargoyle.Target.TakeHit(Blow(null, "shut"), gargoyle.Target.GlobalPosition + new Vector2(M(1f), 0f));
        float shutAt = (float)_elapsed;
        Expect(gargoyle.State == LavaTrapBehaviour.Phase.Rest && gargoyle.Stops == 1 && !liquids.SourceOn(gargoyle.Source),
            $"stops: a blow mid-pour stops it at once and it rests ({gargoyle.State})");

        float wheelPour = wheelTrip + wheel.N.Cycle.WarnSec;
        await At(wheelPour + 0.1f);
        Expect(wheel.Pouring && liquids.SourceOn(wheel.Source), "clock: after its warning it pours");
        double clockStart = poolClock?.Volume ?? 0;
        await At(wheelPour + wheel.N.Cycle.PourSec - 0.2f);
        Expect(poolClock != null && poolClock.Volume > clockStart + 1.0, $"clock: its pour fills its basin ({clockStart:0.00} → {poolClock?.Volume:0.00} m²)");
        await At(wheelPour + wheel.N.Cycle.PourSec + wheel.N.Cycle.CoolSec + 0.3f);
        Expect(wheel.State == LavaTrapBehaviour.Phase.Idle && wheel.Pours == 1 && !liquids.SourceOn(wheel.Source)
               && Mathf.Abs(wheel.Left - (wheel.N.Trigger.ArmSec - 0.3f)) < 0.3f,
            $"clock: its pour over, it waits its armSec again, with no delay this time ({wheel.State}, {wheel.Left:0.00} s left)");

        // The plate held down sets the furnace off again once it has cooled.
        float furnaceAgain = furnace.N.Cycle.WarnSec + furnace.N.Cycle.PourSec + furnace.N.Cycle.CoolSec;
        await At(1.6f + furnaceAgain + 0.6f);
        Expect(furnace.Trips == 2 && plate.Tripped == 2 && plate.Presses == 1,
            $"plate: held down, it sets its machine off again once it can be ({furnace.Trips} trip(s), {plate.Presses} press(es))");
        fighter.QueueFree();

        // The gargoyle's rest, then its whole clock again.
        await At(shutAt + gargoyle.N.Blow.RestSec - 0.3f);
        Expect(gargoyle.State == LavaTrapBehaviour.Phase.Rest, "stops: it rests its restSec");
        await At(shutAt + gargoyle.N.Blow.RestSec + 0.3f);
        Expect(gargoyle.State == LavaTrapBehaviour.Phase.Idle && gargoyle.Trips == 1, "stops: rested, its clock runs again");
        await At(shutAt + gargoyle.N.Blow.RestSec + gargoyle.N.Trigger.ArmSec + 0.3f);
        Expect(gargoyle.State == LavaTrapBehaviour.Phase.Warn && gargoyle.Trips == 2, $"stops: after its rest and its wait it warns again ({gargoyle.State})");

        LiquidLedger ledger = liquids.LedgerOf(liquids.LiquidIndex(LiquidNumbers.LavaId));
        Expect(Math.Abs(ledger.Error) < 0.05, $"liquids: the lava poured is all accounted for (error {ledger.Error:0.000} m²)");
        GD.Print($"  lava trap stage        {_elapsed:0.0} s: wheel {wheel.Pours} pour(s), gargoyle {gargoyle.Stops} stop(s), cauldron {cauldron.Ignored} ignored, " +
                 $"furnace {furnace.Trips} trips by plate; pools {poolClock?.Volume:0.0}/{poolStrike?.Volume:0.0}/{poolTouch?.Volume:0.0} m²");

        _clockOn = false;
        world.QueueFree();
        hazards.QueueFree();
        await Ticks(2);
    }
}
