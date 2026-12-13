using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Fableland.Bosses;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Playtest;
using Fableland.MapCreation.Runtime;

/// <summary>
/// The overlap rule's check (Docs/MapObjects.gdd §7a), headless, with the real Pomegraknight and a real crab on the
/// maps' own collision, built as a fight builds them:
///
///     HOME=/scratch Godot --headless --path . res://Scenes/Dev/OverlapRuleCheck.tscn      # exit 0 = clean
///
///   sums      — a left-out volume adds nothing up, given back it adds what it did; one moving frame carries once;
///   ranks     — "in front" is what is drawn in front: a part over its object's picture, a later object over an
///               earlier, the battlefield over a far layer;
///   windmill  — a fighter set down on the balcony under the turning sails trembled before the rule (the premise, the
///               rule switched off) and does not now: it is in the sail alone, the balcony left out for it, and goes
///               round with it; one let go over the balcony never stands on it; a crab alike; a fighter in a sail
///               reaches a sail-tip goal point; the grain sacks drawn before a sail's tip hold a body still while the tip
///               passes; a body in two sails is carried once;
///   harbour   — a fighter standing on a bobbing boat's deck is no longer in and out of the sea with every bob: the sea
///               is left out while it stands; it rides the boat; off the deck it is in the sea again;
///   unchanged — a shell platform in Loong's Nest's sea (neither moves: the water still counts, the shell still holds), a
///               crown over a rose arch (the same), a current inside the sea (it carries, the sea holds), a solid floor
///               under moving water, a kit's volume (no rank); and the control, a still one-way under moving water.
///
/// `-- --trace=DIR [--label=NAME]` writes what a body did tick by tick on the windmill's balcony, the rule off and on,
/// and prints the numbers; `-- --survey` lists every place on every map where two blocks meet (OverlapRuleCheck.Survey.cs).
/// </summary>
public partial class OverlapRuleCheck : Node
{
    private const string FighterScene = "res://Scenes/Pomegraknight.tscn";
    private const string CrabScene = "res://Scenes/Foes/CrabFoe.tscn";
    private const string SoftVolumeScene = "res://Scenes/SoftVolume.tscn";
    private const string FlowSource = "softvolume.flow";
    private const int SpeedUp = 8;
    private const float Tick = 1f / 60f;
    /// <summary>The windmill's sails turn this fast (its kind's motion, degrees a second, clockwise).</summary>
    private const float SailDegPerSec = 20f;

    private readonly List<string> _problems = new();
    private int _checks;
    private readonly List<VirtualPad> _pads = new();
    private string _traceDir, _shotsDir, _label = "run";
    private bool _survey;

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--trace=")) _traceDir = arg.Substring("--trace=".Length);
            else if (arg.StartsWith("--label=")) _label = arg.Substring("--label=".Length);
            else if (arg == "--survey") _survey = true;
            else if (arg.StartsWith("--shots=")) _shotsDir = arg.Substring("--shots=".Length);
        }
        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            if (_shotsDir == null)
            {
                Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
                Engine.TimeScale = SpeedUp;
            }
            await Ticks(1);
            if (_shotsDir != null) await ShotsOfTheMill();
            else if (_survey) await Survey();
            else if (_traceDir != null) await TraceMill();
            else
            {
                ProbeSums();
                await ProbeMill();
                await ProbeHarbour();
                await ProbeUnchanged();
            }
        }
        catch (Exception e)
        {
            _problems.Add("the overlap check threw: " + e);
        }
        finally
        {
            OverlapRule.SwitchedOff = false;
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"OverlapRuleCheck: OK ({_checks} checks)" : $"OverlapRuleCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ── harness ───────────────────────────────────────────────────────────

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

    private async Task<bool> Until(Func<bool> done, int limit)
    {
        for (int i = 0; i < limit; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    private static string M(float px) => (px / Units.PixelsPerMeter).ToString("0.00", CultureInfo.InvariantCulture);

    private static IEnumerable<Node> Walk(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            yield return child;
            foreach (Node grand in Walk(child)) yield return grand;
        }
    }

    // ── a map, built as a fight builds it ──────────────────────────────────

    private sealed class Built
    {
        public string Id;
        public MapDocument Doc;
        public Node2D World, Hazards;
        public CombatMapBuild Build;
        public MapObjectMotion Motion => Build.Motion;

        public IEnumerable<T> Owned<T>(string owner) where T : Node =>
            Walk(World).OfType<T>().Where(n => n.HasMeta(MapObjectPhysics.ObjectMeta) && n.GetMeta(MapObjectPhysics.ObjectMeta).AsString() == owner);

        public StaticBody2D OneWayOf(string owner) =>
            Owned<StaticBody2D>(owner).FirstOrDefault(b => b.GetCollisionLayerValue(Units.LayerPlatform));

        /// <summary>The collider a layer's tile became, found by the rank the builder stamped on it.</summary>
        public Node2D TileNode(string layerName, int tileIndex)
        {
            int layer = Doc.Layers.FindIndex(l => l?.Name == layerName);
            if (layer < 0) return null;
            long rank = MapDrawRank.OfTile(Doc.Layers[layer], layer, tileIndex);
            return Walk(World).OfType<Node2D>().FirstOrDefault(n => (n is SoftVolume || n is StaticBody2D) && MapDrawRank.Read(n) == rank);
        }
    }

    private async Task<Built> BuildMap(string id)
    {
        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath("res://Maps/" + id + ".json"), out _);
        Expect(doc != null, $"{id}: the map loads");
        if (doc == null) return null;
        var built = new Built { Id = id, Doc = doc, World = new Node2D { Name = "map_" + id }, Hazards = new Node2D { Name = "hazards_" + id } };
        AddChild(built.World);
        AddChild(built.Hazards);
        built.Build = CombatMapRuntime.Build(doc, built.World, built.Hazards);
        await Ticks(3);
        return built;
    }

    private async Task Free(Built built)
    {
        if (built == null) return;
        built.World.QueueFree();
        built.Hazards.QueueFree();
        await Ticks(2);
    }

    /// <summary>The world points along the top of a one-way body's shapes, every 8 px (OverlapRuleCheck.Survey.cs).</summary>
    private static List<Vector2> Tops(StaticBody2D body) => TopPoints(body).ToList();

    /// <summary>A point on a one-way's top where a body standing there would be inside <paramref name="volume"/>.</summary>
    private static Vector2? WhereCovered(StaticBody2D platform, SoftVolume volume)
    {
        foreach (Vector2 top in TopPoints(platform))
            if (volume.Covers(top + new Vector2(0f, -4f)) || volume.Covers(top + new Vector2(0f, -64f)) || volume.Covers(top + new Vector2(0f, -124f)))
                return top;
        return null;
    }

    // ── a body on a map, tick by tick ──────────────────────────────────────

    /// <summary>One tick of what a body did.</summary>
    private struct Row
    {
        public int Tick;
        public double Time;
        public float X, FeetY;
        public bool OnFloor, InMedium, Covered, LeftOutWatched, LeftOutVolume;
        public int Sails;
        public Vector2 Carry, Position;
    }

    /// <summary>How a stage is set up.</summary>
    private sealed class Setup
    {
        public Vector2 Feet;                     // where the body's feet are set down
        public bool Crab;
        public string Scene;                     // another fighter (a BOSS: its brain asleep, its own pad kept)
        public bool Walk;                        // to and fro, 0.75 s each way
        public ControlAction? Hold;              // one button held all the stage
        public Func<Vector2> SteerTo;            // steered toward this point every tick
        public bool RuleOn = true;               // the overlap rule while the stage runs
        public bool SetDownStanding = true;      // set down with the rule off first (a balcony then holds under a sail)
        public float DropM;                      // instead: let go this far over the feet point, the rule as said
        public double StartAt = 0.5;             // the motion's clock when the stage starts
        public float Seconds = 5f;
        public bool Clock = true;                // the motion runs during the stage
        public Func<Rect2, bool> Covered;        // what "under the moving block" means for this stage
        public Func<Rect2, int> Sails;           // how many of the mill's sails reach into the body's box
        public CollisionObject2D Watch;          // the one-way whose leaving-out is recorded
        public float SetDownWithinPx = 3f;       // how near the feet point it must come to rest
        public Action<int> EachTick;             // called after every tick of the stage
        public Func<int, Task> AfterTick;        // awaited after every tick (the pictures)
        public Action<Node2D> OnBody;            // called once the body is in the map
    }

    /// <summary>What a stage measured: over the stretch the moving block covered the body, or the whole stage.</summary>
    private sealed class Stage
    {
        public string Name;
        public readonly List<Row> Rows = new();
        public int FloorFlips, MediumFlips, Reversals, CoveredTicks;
        public float JitterPeakToPeak, YRange, XRange;
        public bool SetDown = true;

        public void Measure()
        {
            List<Row> span = Rows;
            int first = Rows.FindIndex(r => r.Covered), last = Rows.FindLastIndex(r => r.Covered);
            CoveredTicks = Rows.Count(r => r.Covered);
            if (first >= 0) span = Rows.GetRange(first, last - first + 1);
            if (span.Count < 3) return;
            for (int i = 1; i < span.Count; i++)
            {
                if (span[i].OnFloor != span[i - 1].OnFloor) FloorFlips++;
                if (span[i].InMedium != span[i - 1].InMedium) MediumFlips++;
            }
            float lastDy = 0f;
            for (int i = 1; i < span.Count; i++)
            {
                float dy = span[i].FeetY - span[i - 1].FeetY;
                if (Mathf.Abs(dy) < 0.05f) continue;
                if (lastDy != 0f && Mathf.Sign(dy) != Mathf.Sign(lastDy)) Reversals++;
                lastDy = dy;
            }
            // the shake: what is left of the height once a moving mean over 9 ticks (0.15 s) is taken away
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            for (int i = 4; i < span.Count - 4; i++)
            {
                float mean = 0f;
                for (int k = -4; k <= 4; k++) mean += span[i + k].FeetY;
                float r = span[i].FeetY - mean / 9f;
                lo = Mathf.Min(lo, r);
                hi = Mathf.Max(hi, r);
            }
            JitterPeakToPeak = hi > lo ? hi - lo : 0f;
            YRange = span.Max(r => r.FeetY) - span.Min(r => r.FeetY);
            XRange = span.Max(r => r.X) - span.Min(r => r.X);
        }

        public string Summary() =>
            $"{Name}: {CoveredTicks} ticks under the moving block; floor flips {FloorFlips}, medium flips {MediumFlips}, " +
            $"height reversals {Reversals}, shake {JitterPeakToPeak:0.00} px peak to peak, height range {YRange:0.0} px, across {XRange:0.0} px";
    }

    /// <summary>A fighter (or a crab) on a map: set down standing at <see cref="Setup.Feet"/> (the rule off first, so a
    /// one-way holds it even under a sail, as before the rule) or let go over it; then the rule as the stage says, the
    /// clock running, and what it did, tick by tick.</summary>
    private async Task<Stage> OnMap(Built map, string name, Setup setup)
    {
        var stage = new Stage { Name = name };
        Node2D body;
        VirtualPad pad = null;
        Vector2 half;
        if (setup.Crab)
        {
            var foe = ResourceLoader.Load<PackedScene>(CrabScene).Instantiate<CrabFoe>();
            map.World.AddChild(foe);
            body = foe;
            half = new Vector2(44f, 44f);
        }
        else
        {
            var fighter = ResourceLoader.Load<PackedScene>(setup.Scene ?? FighterScene).Instantiate<CharacterController>();
            map.World.AddChild(fighter);
            if (setup.Scene == null)
            {
                pad = new VirtualPad { Facing = 1f };     // a fighter on a pad, as a BOSS is
                _pads.Add(pad);
                fighter.UseControls(pad);
            }
            else
                foreach (BossBrain brain in fighter.GetChildren().OfType<BossBrain>()) brain.Sleep();   // stands still on its own pad
            body = fighter;
            half = new Vector2(48f, 64f);
        }
        var cbody = (CharacterBody2D)body;
        setup.OnBody?.Invoke(body);
        try
        {
            map.Motion.Stop();
            map.Motion.SetTime(setup.StartAt);
            if (setup.DropM <= 0f)
            {
                OverlapRule.SwitchedOff = setup.SetDownStanding || !setup.RuleOn;
                body.GlobalPosition = setup.Feet + new Vector2(0f, -half.Y - 2f);
                cbody.Velocity = Vector2.Zero;
                await Ticks(4);
                bool landed = await Until(() => cbody.IsOnFloor(), 120);
                await Ticks(20);
                stage.SetDown = landed && Mathf.Abs(Feet(body).Y - setup.Feet.Y) < setup.SetDownWithinPx;
                Expect(stage.SetDown, $"{map.Id} {name}: the body is set down where the stage stands it ({M(setup.Feet.Y - Feet(body).Y)} m over it)");
            }
            else
            {
                body.GlobalPosition = setup.Feet + new Vector2(0f, -half.Y - Units.Px(setup.DropM));
                cbody.Velocity = Vector2.Zero;
            }
            OverlapRule.SwitchedOff = !setup.RuleOn;
            if (setup.Clock) map.Motion.Start();
            int total = Mathf.RoundToInt(setup.Seconds / Tick);
            for (int i = 0; i < total; i++)
            {
                if (setup.Crab) ((BaseFoe)body).ApplyTrapped(0.2f);    // held where it is: no walk of its own
                if (pad != null)
                {
                    pad.ReleaseHolds();
                    if (setup.Walk) pad.Hold((i / 45) % 2 == 0 ? ControlAction.MoveRight : ControlAction.MoveLeft);
                    if (setup.Hold is ControlAction held) pad.Hold(held);
                    if (setup.SteerTo != null)
                    {
                        Vector2 to = setup.SteerTo() - body.GlobalPosition;
                        if (to.X > 12f) pad.Hold(ControlAction.MoveRight);
                        else if (to.X < -12f) pad.Hold(ControlAction.MoveLeft);
                        if (to.Y > 12f) pad.Hold(ControlAction.MoveDown);
                        else if (to.Y < -12f) pad.Hold(ControlAction.MoveUp);
                    }
                }
                await Ticks(1);
                FeedbackState state = body is CharacterController cc ? cc.FeedbackState : ((BaseFoe)body).FeedbackState;
                Vector2 carry = body is CharacterController c2 ? c2.ContinuousExternalVelocityOf(FlowSource) : Vector2.Zero;
                OverlapRule rule = body is CharacterController c3 ? c3.Overlap : ((BaseFoe)body).Overlap;
                var box = new Rect2(body.GlobalPosition - half, 2f * half);
                stage.Rows.Add(new Row
                {
                    Tick = i, Time = map.Motion.Time, X = body.GlobalPosition.X, FeetY = Feet(body).Y,
                    OnFloor = cbody.IsOnFloor(), InMedium = (state & FeedbackState.Submerged) != 0,
                    Covered = setup.Covered?.Invoke(box) ?? false, Sails = setup.Sails?.Invoke(box) ?? 0, Carry = carry,
                    LeftOutWatched = setup.Watch != null && rule.OmittedPlatforms.Contains(setup.Watch),
                    LeftOutVolume = rule.OmittedVolumes.Any(), Position = body.GlobalPosition,
                });
                setup.EachTick?.Invoke(i);
                if (setup.AfterTick != null) await setup.AfterTick(i);
            }
        }
        finally
        {
            OverlapRule.SwitchedOff = false;
            map.Motion.Stop();
            pad?.ReleaseHolds();
            if (pad != null) _pads.Remove(pad);
            body.QueueFree();
        }
        await Ticks(2);
        stage.Measure();
        return stage;
    }

    private static Vector2 Feet(Node2D body) => body is CharacterController c ? c.Feet : ((BaseFoe)body).Feet;

    // ── the volume set's sums when a volume is left out ────────────────────────

    /// <summary>A left-out volume adds nothing up — no medium, no steady flow, no moving carry — and given back it adds
    /// what it did; the volumes of one moving frame carry once, two frames add.</summary>
    private void ProbeSums()
    {
        var sea = new SoftVolume { StagnationIndex = 0.55f, GravityScale = 0.35f, Drag = 5f, SinkSpeed = Units.Px(3f) };
        var current = new SoftVolume { IsMedium = false, StagnationIndex = 1f, GravityIndex = 0f, Flow = new Vector2(Units.Px(4f), 0f) };
        object frame = new object(), other = new object();
        var sailA = new SoftVolume { StagnationIndex = 0.3f, MotionCarry = _ => new Vector2(-80f, 0f), MotionCarrier = frame };
        var sailB = new SoftVolume { StagnationIndex = 0.3f, MotionCarry = _ => new Vector2(-80f, 0f), MotionCarrier = frame };
        var boat = new SoftVolume { StagnationIndex = 0.3f, MotionCarry = _ => new Vector2(0f, 30f), MotionCarrier = other };
        try
        {
            var set = new SoftVolumeSet();
            set.Enter(sea);
            set.Enter(current);
            Expect(set.InMedium && set.Flow == new Vector2(Units.Px(4f), 0f), "sums: a current inside a sea carries, and the sea holds (both count)");
            set.Omit(sea, true);
            Expect(!set.InMedium && Mathf.IsEqualApprox(set.GravityScale, 1f) && set.Flow == new Vector2(Units.Px(4f), 0f) && set.Inside.Contains(sea),
                "sums: a left-out sea adds nothing (no medium, all of gravity) and stays a member; the current still carries");
            set.Omit(current, true);
            Expect(set.Flow == Vector2.Zero, "sums: a left-out current carries nothing");
            set.Omit(sea, false);
            set.Omit(current, false);
            Expect(set.InMedium && Mathf.IsEqualApprox(set.SinkSpeed, Units.Px(3f)) && set.Flow == new Vector2(Units.Px(4f), 0f),
                "sums: given back, the sea holds and the current carries again");
            set.Exit(sea);
            set.Exit(current);

            set.Enter(sailA);
            set.Enter(sailB);
            Expect(set.FlowAt(Vector2.Zero) == new Vector2(-80f, 0f), $"sums: a body in two volumes of one moving frame is carried once ({set.FlowAt(Vector2.Zero)})");
            set.Enter(boat);
            Expect(set.FlowAt(Vector2.Zero) == new Vector2(-80f, 30f), "sums: volumes of two moving frames each carry");
            set.Omit(sailA, true);
            Expect(set.FlowAt(Vector2.Zero) == new Vector2(-80f, 30f), "sums: one sail left out, the other of its frame still carries");
            set.Omit(sailB, true);
            Expect(set.FlowAt(Vector2.Zero) == new Vector2(0f, 30f), "sums: both sails left out, only the other frame carries");
            Expect(set.InMedium, "sums: a medium left in still holds");
            set.Omit(boat, true);
            Expect(!set.InMedium && !set.Swims && set.FlowAt(Vector2.Zero) == Vector2.Zero, "sums: every volume left out, the set is inert");
        }
        finally
        {
            sea.Free();
            current.Free();
            sailA.Free();
            sailB.Free();
            boat.Free();
        }
    }

    // ── Windmill Hill ──────────────────────────────────────────────────────────

    private sealed class Mill
    {
        public Built Map;
        public Vector2 Hub;
        public float BalconyY, BalconyX0, BalconyX1;
        public readonly List<SoftVolume> Sails = new();
        public StaticBody2D OneWay;              // the mill's one-way body: its balcony and its cap

        /// <summary>True if any sail covers any of a box's sample points.</summary>
        public bool Covered(Rect2 box)
        {
            foreach (SoftVolume sail in Sails)
                for (int i = 0; i <= 4; i++)
                for (int j = 0; j <= 4; j++)
                    if (sail.Covers(box.Position + new Vector2(box.Size.X * i / 4f, box.Size.Y * j / 4f))) return true;
            return false;
        }

        /// <summary>How many sails reach into a box (any of its sample points).</summary>
        public int Count(Rect2 box)
        {
            int n = 0;
            foreach (SoftVolume sail in Sails)
            {
                bool any = false;
                for (int i = 0; i <= 4 && !any; i++)
                for (int j = 0; j <= 4 && !any; j++)
                    any = sail.Covers(box.Position + new Vector2(box.Size.X * i / 4f, box.Size.Y * j / 4f));
                if (any) n++;
            }
            return n;
        }
    }

    private async Task<Mill> BuildMill()
    {
        Built map = await BuildMap("vk_windmill_hill");
        if (map == null) return null;
        var mill = new Mill { Map = map };
        mill.Sails.AddRange(map.Owned<SoftVolume>("mill/sails"));
        mill.OneWay = map.OneWayOf("mill");
        Expect(mill.Sails.Count == 4 && mill.OneWay != null, $"windmill: the map builds the mill's four sails and its one-way body ({mill.Sails.Count} sails, one-way {mill.OneWay != null})");
        if (mill.Sails.Count == 0 || mill.OneWay == null) return null;
        mill.Hub = mill.Sails[0].GlobalPosition;
        foreach (Node child in mill.OneWay.GetChildren())
        {
            if (child is not CollisionShape2D { Shape: SegmentShape2D seg } shape) continue;
            if (!shape.HasMeta("map_tags") || !shape.GetMeta("map_tags").AsString().Split(',').Contains("balcony")) continue;
            Vector2 a = shape.GlobalTransform * seg.A, b = shape.GlobalTransform * seg.B;
            mill.BalconyY = a.Y;
            mill.BalconyX0 = Mathf.Min(a.X, b.X);
            mill.BalconyX1 = Mathf.Max(a.X, b.X);
        }
        Expect(mill.BalconyX1 > mill.BalconyX0, "windmill: the mill's balcony is found among its one-way's shapes");
        return mill;
    }

    private static Setup OnBalcony(Mill mill, float dx) => new()
    {
        Feet = new Vector2(mill.Hub.X + dx, mill.BalconyY), Covered = mill.Covered, Sails = mill.Count, Watch = mill.OneWay,
    };

    private async Task ProbeMill()
    {
        Mill mill = await BuildMill();
        if (mill == null) return;
        Built map = mill.Map;

        // ranks: what is drawn in front
        long millRank = MapDrawRank.Read(mill.OneWay), sailRank = mill.Sails.Min(s => s.DrawRank);
        StaticBody2D sacks = map.OneWayOf("sacks_w");
        SoftVolume cypress = map.Owned<SoftVolume>("o21").FirstOrDefault();
        Expect(millRank >= 0 && sailRank > millRank && mill.Sails.All(s => s.DrawRank == sailRank),
            "ranks: the sails (a part, drawn after its windmill's picture) are in front of the windmill's balcony; the four sails are one picture");
        Expect(sacks != null && cypress != null && MapDrawRank.Read(sacks) > sailRank && cypress.DrawRank > MapDrawRank.Read(sacks),
            "ranks: a later object is in front of an earlier — the grain sacks before the sails, the cypress before the sacks");
        Expect(mill.Sails.All(s => OverlapRule.Moves(s)) && !OverlapRule.Moves(mill.OneWay) && sacks != null && !OverlapRule.Moves(sacks),
            "ranks: the sails move; the balcony and the sacks stand still");

        // 1. a fighter set down under the hub: before the rule it trembled; now the sail takes it, alone
        Setup mid = OnBalcony(mill, 0f);
        mid.RuleOn = false;
        Stage before = await OnMap(map, "under the hub, the rule off", mid);
        mid.RuleOn = true;
        Stage after = await OnMap(map, "under the hub", mid);
        GD.Print("  windmill  " + before.Summary());
        GD.Print("  windmill  " + after.Summary());
        Expect(before.FloorFlips >= 30 && before.Reversals >= 30,
            $"windmill: premise — without the rule a fighter on the balcony under a turning sail trembles ({before.FloorFlips} floor flips, {before.Reversals} height reversals in 5 s)");
        Expect(after.FloorFlips <= 2 && after.MediumFlips <= 2 && after.Reversals <= 3,
            $"windmill: with the rule a fighter on the balcony under a turning sail does not tremble ({after.FloorFlips} floor flips, {after.MediumFlips} medium flips, {after.Reversals} height reversals in 5 s; at most 2, 2, 3)");
        Expect(after.JitterPeakToPeak <= 0.5f, $"windmill: … and its height does not shake ({after.JitterPeakToPeak:0.00} px peak to peak about its own 0.15 s mean; at most 0.5)");
        List<Row> inSail = after.Rows.Where(r => r.InMedium).ToList();
        Expect(after.Rows.Count(r => r.InMedium && r.OnFloor) == 0,
            "windmill: the sail decides — the body is never in the sail and standing on the balcony on the same tick");
        bool OverBalcony(Row r) => Mathf.Abs(r.FeetY - mill.BalconyY) < Units.Px(1.5f) && r.X > mill.BalconyX0 - 40f && r.X < mill.BalconyX1 + 40f;
        int near = inSail.Count(OverBalcony);
        int leftOut = inSail.Count(r => OverBalcony(r) && r.LeftOutWatched);
        Expect(near >= 30 && leftOut == near,
            $"windmill: the balcony is left out for the body on every tick it is in a sail and meets the balcony ({leftOut} of {near} ticks)");
        float firstSecond = after.Rows[Mathf.Min(59, after.Rows.Count - 1)].X - after.Rows[0].X;
        Expect(firstSecond <= -Units.Px(0.8f) && after.Rows.Take(60).All(r => !r.OnFloor),
            $"windmill: … and the sail carries it round with it (it went {M(firstSecond)} m in the first second; the sail's cloth there moves 1.3 m/s west)");

        // the carry of one frame counts once, though the body is in two sails (at the clock's start two reach it)
        Setup twoSetup = OnBalcony(mill, 0f);
        twoSetup.StartAt = 0.0;
        twoSetup.Seconds = 1f;
        Stage twoSails = await OnMap(map, "in two sails", twoSetup);
        List<Row> two = twoSails.Rows.Where(r => r.Sails >= 2 && r.Carry != Vector2.Zero).ToList();
        float worst = 0f;
        foreach (Row r in two)
            worst = Mathf.Max(worst, r.Carry.Length() / (Mathf.DegToRad(SailDegPerSec) * r.Position.DistanceTo(mill.Hub)));
        GD.Print($"  windmill  in two sails at once for {two.Count} ticks: carried at most {worst:0.00} × ω·r (before the fix: 2 × ω·r)");
        Expect(two.Count >= 5 && worst <= 1.1f,
            $"windmill: a body in two sails at once is carried as one sail carries it, ω·r ({two.Count} ticks in two sails, the carry at most {worst:0.00} × ω·r)");

        // the DBG collision overlay shows the player what is left out for it now
        var overlay = new Fableland.Debug.CollisionOverlay { Name = "DbgOverlay" };
        AddChild(overlay);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        foreach (bool on in new[] { true, false })
        {
            int looked = 0, marked = 0, balconyDashed = 0;
            Setup seen = OnBalcony(mill, 0f);
            seen.Seconds = 1.5f;
            seen.RuleOn = on;
            seen.EachTick = i =>
            {
                if (i == 1) overlay.Refresh();
                if (i < 20) return;
                looked++;
                if (overlay.LeftOutCount > 0) marked++;
                if (overlay.Entries.Any(e => e.Owner == mill.OneWay && e.LeftOut)) balconyDashed++;
            };
            await OnMap(map, on ? "under the hub, seen in DBG" : "under the hub, seen in DBG, the rule off", seen);
            if (on)
                Expect(looked > 0 && marked >= looked * 0.9f && balconyDashed >= looked * 0.9f,
                    $"DBG: the collision overlay marks the balcony left out for the player while it is in a sail ({balconyDashed} of {looked} ticks dashed, the legend's count up {marked})");
            else
                Expect(looked > 0 && marked == 0 && balconyDashed == 0, $"DBG: with nothing left out the overlay marks nothing ({marked} of {looked} ticks marked)");
        }
        overlay.QueueFree();
        await Ticks(2);

        // 2. let go over the balcony's middle: it never stands there; it floats into the sail
        Setup dropSetup = OnBalcony(mill, 0f);
        dropSetup.DropM = 2f;
        Stage drop = await OnMap(map, "let go over the hub", dropSetup);
        int stood = drop.Rows.Count(r => r.OnFloor && Mathf.Abs(r.FeetY - mill.BalconyY) < 4f);
        int inMedium3s = drop.Rows.Take(180).Count(r => r.InMedium);
        Expect(stood == 0 && drop.FloorFlips <= 1 && inMedium3s >= 150,
            $"windmill: a fighter let go over the balcony under the sails never stands on it and floats in the sail ({stood} ticks standing on it, {drop.FloorFlips} floor flips, in a sail {inMedium3s} of the first 180 ticks)");

        // 3. a crab alike
        Setup crabSetup = OnBalcony(mill, 150f);
        crabSetup.Crab = true;
        crabSetup.RuleOn = false;
        Stage crabBefore = await OnMap(map, "a crab 2.3 m east, the rule off", crabSetup);
        crabSetup.RuleOn = true;
        Stage crabAfter = await OnMap(map, "a crab 2.3 m east", crabSetup);
        GD.Print("  windmill  " + crabBefore.Summary());
        GD.Print("  windmill  " + crabAfter.Summary());
        Expect(crabBefore.FloorFlips >= 30, $"windmill: premise — without the rule a crab on the balcony under a turning sail trembles ({crabBefore.FloorFlips} floor flips)");
        Expect(crabAfter.FloorFlips <= 2 && crabAfter.Reversals <= 3 && crabAfter.Rows.Count(r => r.InMedium && r.OnFloor) == 0,
            $"windmill: with the rule a crab there does not tremble either ({crabAfter.FloorFlips} floor flips, {crabAfter.Reversals} height reversals; never in a sail and on the balcony at once)");

        // … and a BOSS: a fighter on the Foe side, on its own brain's pad (asleep, so it stands)
        Setup bossSetup = OnBalcony(mill, 0f);
        bossSetup.Scene = "res://Scenes/Bosses/BossPomegraknight.tscn";
        bossSetup.RuleOn = false;
        Stage bossBefore = await OnMap(map, "BOSS Pomegraknight under the hub, the rule off", bossSetup);
        bossSetup.RuleOn = true;
        Stage bossAfter = await OnMap(map, "BOSS Pomegraknight under the hub", bossSetup);
        GD.Print("  windmill  " + bossBefore.Summary());
        GD.Print("  windmill  " + bossAfter.Summary());
        Expect(bossBefore.FloorFlips >= 30 && bossAfter.FloorFlips <= 2 && bossAfter.Rows.Count(r => r.InMedium && r.OnFloor) == 0,
            $"windmill: a BOSS (a Foe-side fighter) is under the same rule — {bossBefore.FloorFlips} floor flips without it, {bossAfter.FloorFlips} with it, never in a sail and on the balcony at once");

        // 4. a fighter in a sail reaches a sail-tip goal point
        List<Node2D> anchors = map.Build.LevelGoalAnchors.Where(a => a != null).ToList();
        Expect(anchors.Count == 4, $"windmill: the map's four goal points ride the sail tips ({anchors.Count} anchors)");
        if (anchors.Count > 0)
        {
            map.Motion.SetTime(0.5);
            Node2D tip = anchors.OrderBy(a => a.GlobalPosition.Y).Last();   // the lowest tip now
            Vector2 start = mill.Hub + (tip.GlobalPosition - mill.Hub) * 0.45f;
            Stage ride = await OnMap(map, "to a sail tip", new Setup
            {
                Feet = start, DropM = 0.001f, SteerTo = () => tip.GlobalPosition, Covered = mill.Covered, Seconds = 8f,
            });
            float closest = float.MaxValue;
            foreach (Row r in ride.Rows) closest = Mathf.Min(closest, r.Position.DistanceTo(TipAt(map, tip, r.Time)));
            GD.Print($"  windmill  a fighter in a sail steering to a sail-tip goal point came within {M(closest)} m of it in 8 s");
            Expect(closest <= Units.Px(1.5f) && ride.Rows.Count(r => r.InMedium) >= 60,
                $"windmill: a fighter in a sail swims to a sail-tip goal point (it came within {M(closest)} m of it; in a sail {ride.Rows.Count(r => r.InMedium)} ticks)");
        }

        // 5. the grain sacks are drawn before the sails: standing on them, a passing sail tip is left out
        if (sacks != null)
        {
            Vector2 top = RestOn(sacks, sacks.GlobalPosition.X);
            var stand = new Rect2(top + new Vector2(-48f, -128f), new Vector2(96f, 128f));
            double startAt = -1.0;
            for (double t = 0.0; t < 18.0 && startAt < 0.0; t += 1.0 / 30.0)
            {
                map.Motion.SetTime(t);
                if (mill.Covered(stand)) continue;
                map.Motion.SetTime(t + 0.5);
                if (mill.Covered(stand)) startAt = t;
            }
            Expect(startAt >= 0.0, "windmill: a sail's tip passes over the west grain sacks");
            if (startAt >= 0.0)
            {
                var sackSetup = new Setup { Feet = top, StartAt = startAt, Seconds = 4f, Covered = mill.Covered, RuleOn = false, SetDownStanding = false, SetDownWithinPx = 6f };
                Stage sackBefore = await OnMap(map, "on the grain sacks, the rule off", sackSetup);
                sackSetup.RuleOn = true;
                Stage sackAfter = await OnMap(map, "on the grain sacks", sackSetup);
                GD.Print("  windmill  " + sackBefore.Summary());
                GD.Print("  windmill  " + sackAfter.Summary());
                Expect(sackBefore.CoveredTicks >= 1 && (sackBefore.XRange >= Units.Px(0.1f) || sackBefore.FloorFlips > 0),
                    $"windmill: premise — without the rule a sail's tip drags a body on the sacks ({sackBefore.CoveredTicks} ticks under it; it went {M(sackBefore.XRange)} m, {sackBefore.FloorFlips} floor flips)");
                List<Row> under = sackAfter.Rows.Where(r => r.Covered).ToList();
                // (the cypress's crown also reaches the sacks, and still counts: the body is in a medium, but nothing carries it)
                Expect(under.Count >= 10 && under.All(r => r.OnFloor && r.Carry == Vector2.Zero) && sackAfter.XRange <= Units.Px(0.05f) && under.All(r => r.LeftOutVolume),
                    $"windmill: with the rule the sacks hold a body still while the tip passes over it — the sail left out ({under.Count} ticks under it: " +
                    $"{under.Count(r => r.OnFloor)} standing, {under.Count(r => r.Carry != Vector2.Zero)} carried, {under.Count(r => r.LeftOutVolume)} with the sail left out; it went {M(sackAfter.XRange)} m)");
            }

            // unchanged: the cypress's crown is drawn before the same sacks, and neither moves — they hold a body in it
            if (cypress != null)
            {
                Vector2? inCrown = null;
                foreach (Vector2 p in Tops(sacks).OrderBy(p => p.X))
                {
                    Vector2 rest = RestOn(sacks, p.X);
                    if (cypress.Covers(rest + new Vector2(0f, -4f)) || cypress.Covers(rest + new Vector2(0f, -64f)) || cypress.Covers(rest + new Vector2(0f, -124f))) { inCrown = rest; break; }
                }
                double calm = -1.0;
                for (double t = 0.0; inCrown != null && t < 18.0 && calm < 0.0; t += 1.0 / 30.0)
                {
                    bool free = true;
                    for (double u = t; u < t + 2.6 && free; u += 1.0 / 30.0)
                    {
                        map.Motion.SetTime(u);
                        free = !mill.Covered(new Rect2(inCrown.Value + new Vector2(-56f, -136f), new Vector2(112f, 140f)));
                    }
                    if (free) calm = t;
                }
                Expect(inCrown != null && calm >= 0.0, $"unchanged: the cypress's crown reaches over the west grain sacks (at {inCrown}), at a moment no sail does (from {calm:0.00} s)");
                if (inCrown != null && calm >= 0.0)
                {
                    Stage s = await OnMap(map, "on the sacks in the cypress", new Setup
                    {
                        Feet = inCrown.Value, StartAt = calm, Seconds = 2f, SetDownStanding = false, SetDownWithinPx = 6f, Watch = sacks,
                    });
                    Expect(s.SetDown && s.Rows.All(r => r.OnFloor && !r.LeftOutWatched && !r.LeftOutVolume) && s.Rows.Count(r => r.InMedium) >= s.Rows.Count / 2,
                        $"unchanged: a fighter on the sacks inside the cypress's crown stands on them, in the crown — neither moves ({s.Rows.Count(r => r.OnFloor)} of {s.Rows.Count} ticks standing, {s.Rows.Count(r => r.InMedium)} in the crown)");
                }
            }
        }
        await Free(map);
    }

    /// <summary>Where a body's feet rest on a bumpy one-way with its middle at <paramref name="x"/>: on the highest of
    /// the top points under its 96 px box.</summary>
    private static Vector2 RestOn(StaticBody2D platform, float x)
    {
        float y = float.PositiveInfinity;
        foreach (Vector2 p in TopPoints(platform))
            if (Mathf.Abs(p.X - x) <= 48f) y = Mathf.Min(y, p.Y);
        return new Vector2(x, y);
    }

    /// <summary>Where a sail-tip goal point is at a moment of the clock (its anchor is posed by the motion).</summary>
    private static Vector2 TipAt(Built map, Node2D anchor, double time)
    {
        double now = map.Motion.Time;
        map.Motion.SetTime(time);
        Vector2 at = anchor.GlobalPosition;
        map.Motion.SetTime(now);
        return at;
    }

    // ── the harbour: a boat's deck before the sea ──────────────────────────────

    private async Task ProbeHarbour()
    {
        Built map = await BuildMap("vk_harbour_quay");
        if (map == null) return;
        StaticBody2D boat = map.OneWayOf("boat_fishing");
        SoftVolume sea = map.Owned<SoftVolume>("o10").FirstOrDefault();
        Expect(boat is AnimatableBody2D && sea != null && MapDrawRank.Read(boat) > sea.DrawRank,
            "harbour: the fishing boat's deck moves (it bobs) and is drawn before the sea");
        if (boat == null || sea == null) { await Free(map); return; }
        map.Motion.SetTime(0.0);
        await Ticks(2);
        Vector2 deck = DeckMiddle(boat);
        bool Sea(Rect2 box) => sea.Covers(new Vector2(box.GetCenter().X, box.End.Y - 4f));
        var setup = new Setup { Feet = deck, StartAt = 0.0, Seconds = 9f, Covered = Sea, RuleOn = false, SetDownStanding = false };
        Stage before = await OnMap(map, "on the fishing boat, the rule off", setup);
        setup.RuleOn = true;
        Stage after = await OnMap(map, "on the fishing boat", setup);
        GD.Print("  harbour   " + before.Summary());
        GD.Print("  harbour   " + after.Summary());
        int wetBefore = before.Rows.Count(r => r.OnFloor && r.InMedium), wetAfter = after.Rows.Count(r => r.OnFloor && r.InMedium);
        GD.Print($"  harbour   standing on the deck for 9 s: in the sea while standing {wetBefore} ticks before the rule, {wetAfter} with it; medium flips {before.MediumFlips} → {after.MediumFlips}");
        Expect(wetBefore >= 30 && before.MediumFlips >= 2,
            $"harbour: premise — without the rule a fighter standing on the bobbing deck is in the sea while it stands ({wetBefore} ticks) and in and out of it with the bob ({before.MediumFlips} medium flips)");
        Expect(wetAfter == 0 && after.MediumFlips == 0 && after.Rows.Count(r => r.OnFloor) >= after.Rows.Count * 0.95f,
            $"harbour: with the rule the sea is left out while it stands on the deck ({wetAfter} ticks in the sea standing, {after.MediumFlips} medium flips), and it stands ({after.Rows.Count(r => r.OnFloor)} of {after.Rows.Count} ticks)");
        float drift = after.Rows.Max(r => Mathf.Abs(r.X - deck.X));
        Expect(drift <= Units.Px(0.25f), $"harbour: … and it rides the boat (at most {M(drift)} m from where it stood)");

        // off the deck, into the sea: the sea is the body's again
        Stage off = await OnMap(map, "off the boat into the sea", new Setup
        {
            Feet = deck, StartAt = 0.0, Seconds = 3f, Hold = ControlAction.MoveRight, SetDownStanding = false, Covered = Sea,
        });
        // in the sea, off every deck for longer than the grace: the sea is its again
        int lastStood = -1, swum = 0, dry = 0;
        foreach (Row r in off.Rows)
        {
            if (r.OnFloor) { lastStood = r.Tick; continue; }
            if (!r.Covered || r.Tick - lastStood <= 10) continue;
            if (r.InMedium && !r.LeftOutVolume) swum++;
            else dry++;
        }
        Expect(lastStood >= 0 && swum >= 30 && dry == 0,
            $"harbour: a fighter that walks off the decks into the sea is in the sea again ({swum} ticks in the sea off the decks, {dry} not)");
        await Free(map);
    }

    /// <summary>The middle of a boat's deck (its one-way tagged deck), in the world.</summary>
    private static Vector2 DeckMiddle(StaticBody2D boat)
    {
        foreach (Node child in boat.GetChildren())
            if (child is CollisionShape2D { Shape: SegmentShape2D seg } shape && shape.HasMeta("map_tags") && shape.GetMeta("map_tags").AsString().Contains("deck"))
                return (shape.GlobalTransform * seg.A + shape.GlobalTransform * seg.B) * 0.5f;
        return boat.GlobalPosition;
    }

    // ── what must not change ───────────────────────────────────────────────────

    private async Task ProbeUnchanged()
    {
        // Loong's Nest: a shell platform (battlefield) in the sea (a far layer, behind it); neither moves
        Built nest = await BuildMap("loongs_nest_sea_level");
        if (nest != null)
        {
            var shell = nest.TileNode("Battlefield", 880) as StaticBody2D;
            var water = nest.TileNode("Sea", 7) as SoftVolume;
            Expect(shell != null && water != null && MapDrawRank.Read(shell) > water.DrawRank,
                "ranks: a battlefield tile is in front of a far layer's (Loong's Nest's shell before its sea)");
            Vector2? at = shell != null && water != null ? WhereCovered(shell, water) : null;
            Expect(at != null, "unchanged: Loong's Nest's sea reaches over its shell platform");
            if (at != null)
            {
                Stage s = await OnMap(nest, "on a shell in the sea", new Setup { Feet = at.Value + new Vector2(16f, 0f), SetDownStanding = false, Seconds = 2f, Watch = shell });
                Expect(s.SetDown && s.Rows.All(r => r.OnFloor && r.InMedium && !r.LeftOutVolume && !r.LeftOutWatched),
                    $"unchanged: a fighter on a shell platform in Loong's Nest's sea stands on it and is in the water, nothing left out — neither moves ({s.Rows.Count(r => r.OnFloor)} ticks standing, {s.Rows.Count(r => r.InMedium)} in the water, of {s.Rows.Count})");
            }
            await Free(nest);
        }

        // a current inside the sea: it carries, and the sea still holds
        Built court = await BuildMap("loongs_nest_sunken_court");
        if (court != null)
        {
            var current = court.TileNode("Battlefield", 1605) as SoftVolume;
            Expect(current != null && current.Flow != Vector2.Zero, "unchanged: the sunken court has its current");
            if (current != null)
            {
                Rect2 box = Bounds(current);
                Stage s = await OnMap(court, "in a current in the sea", new Setup { Feet = box.GetCenter() + new Vector2(0f, 64f), DropM = 0.001f, Seconds = 0.5f });
                Row r = s.Rows[Mathf.Min(10, s.Rows.Count - 1)];
                Expect(r.InMedium && (r.Carry - current.Flow).Length() < 1f && s.Rows.All(x => !x.LeftOutVolume),
                    $"unchanged: a fighter in a current inside the sea is in the water and carried by the current ({r.Carry} against {current.Flow}), nothing left out");
            }
            await Free(court);
        }

        await ProbeMadeUp();
        await ProbePlaytestRanks();
    }

    /// <summary>Two builders, one map (MapCreation.gdd §11 pitfall 10): the editor's Playtest stamps the same ranks as the
    /// arena on the same map's one-ways and volumes — tiles, a far layer's water, objects.</summary>
    private async Task ProbePlaytestRanks()
    {
        foreach (string id in new[] { "loongs_nest_sea_level", "vk_windmill_hill" })
        {
            Built arena = await BuildMap(id);
            if (arena == null) continue;
            var playtest = new MapPlaytestController();
            playtest.Initialize(arena.Doc);
            AddChild(playtest);
            await Ticks(3);
            static List<long> Ranks(Node root) => Walk(root)
                .Where(n => n is SoftVolume || n is StaticBody2D b && b.GetCollisionLayerValue(Units.LayerPlatform))
                .Select(n => MapDrawRank.Read(n)).OrderBy(r => r).ToList();
            List<long> a = Ranks(arena.World), p = Ranks(playtest);
            Expect(a.Count > 0 && a.SequenceEqual(p) && a.Count(r => r >= 0) >= a.Count / 2,
                $"ranks: the Playtest stamps the arena's ranks on {id}'s one-ways and volumes ({a.Count} in the arena, {p.Count} in the Playtest, {a.Count(r => r < 0)} unranked)");
            playtest.QueueFree();
            await Free(arena);
        }
    }

    /// <summary>On made-up ground: a solid floor under moving water drawn in front (a pool's bed), a still one-way under
    /// still water drawn in front, a moving one-way inside a kit's volume (no rank), and the control — a still one-way
    /// under moving water drawn in front, which the rule leaves out.</summary>
    private async Task ProbeMadeUp()
    {
        var stage = new Node2D { Name = "madeUp" };
        AddChild(stage);
        var motion = new MapObjectMotion();
        stage.AddChild(motion);
        var map = new Built { Id = "made-up ground", World = stage, Hazards = new Node2D { Name = "madeUpHazards" }, Build = new CombatMapBuild { Motion = motion } };
        AddChild(map.Hazards);
        float floorY = Units.Px(40f);
        AddBody(stage, new Rect2(0f, floorY, Units.Px(80f), Units.Px(4f)), Units.LayerGround, MapDrawRank.Of(0, 5, 0, 1, 0), moving: false);
        SoftVolume Water(Rect2 r, long rank, bool moving)
        {
            var v = ResourceLoader.Load<PackedScene>(SoftVolumeScene).Instantiate<SoftVolume>();
            v.StagnationIndex = 0.55f;
            v.GravityScale = 0.35f;
            v.Drag = 5f;
            v.SinkSpeed = Units.Px(3f);
            v.ConfigureRuntimeCollision(new Shape2D[] { new RectangleShape2D { Size = r.Size } }, new[] { Vector2.Zero });
            v.Position = r.GetCenter();
            if (moving)
            {
                v.MotionCarry = _ => new Vector2(Units.Px(1f), 0f);
                v.MotionCarrier = v;
            }
            MapDrawRank.Stamp(v, rank);
            stage.AddChild(v);
            return v;
        }
        // A: moving water over the solid floor (x 2..12 m)
        Water(new Rect2(Units.Px(2f), floorY - Units.Px(4f), Units.Px(10f), Units.Px(4f)), MapDrawRank.Of(0, 5, 2, 9, 0), moving: true);
        // B: a still one-way at 3 m under still water drawn in front (x 20..30 m)
        CollisionObject2D b = AddBody(stage, new Rect2(Units.Px(20f), floorY - Units.Px(3f), Units.Px(10f), Units.Px(0.5f)), Units.LayerPlatform, MapDrawRank.Of(0, 5, 2, 2, 0), moving: false);
        Water(new Rect2(Units.Px(20f), floorY - Units.Px(6f), Units.Px(10f), Units.Px(6f)), MapDrawRank.Of(0, 5, 2, 8, 0), moving: false);
        // C: a moving one-way at 3 m inside a kit's volume — no rank (x 40..50 m)
        CollisionObject2D c = AddBody(stage, new Rect2(Units.Px(40f), floorY - Units.Px(3f), Units.Px(10f), Units.Px(0.5f)), Units.LayerPlatform, MapDrawRank.Of(0, 5, 2, 3, 0), moving: true);
        Water(new Rect2(Units.Px(40f), floorY - Units.Px(6f), Units.Px(10f), Units.Px(6f)), MapDrawRank.None, moving: false);
        // D (control): a still one-way at 3 m under moving water drawn in front (x 60..70 m)
        CollisionObject2D d = AddBody(stage, new Rect2(Units.Px(60f), floorY - Units.Px(3f), Units.Px(10f), Units.Px(0.5f)), Units.LayerPlatform, MapDrawRank.Of(0, 5, 2, 4, 0), moving: false);
        Water(new Rect2(Units.Px(60f), floorY - Units.Px(6f), Units.Px(10f), Units.Px(6f)), MapDrawRank.Of(0, 5, 2, 10, 0), moving: true);
        await Ticks(3);

        Stage a = await OnMap(map, "on a pool's bed under moving water", new Setup { Feet = new Vector2(Units.Px(7f), floorY), SetDownStanding = false, Seconds = 1.5f, Clock = false });
        Expect(a.SetDown && a.Rows.All(r => r.OnFloor && r.InMedium) && a.Rows.Max(r => r.FeetY) - floorY < 1f,
            "unchanged: a solid floor is never left out — a fighter on a pool's bed under moving water drawn in front stands on it, in the water");
        Stage sb = await OnMap(map, "on a still one-way under still water", new Setup { Feet = new Vector2(Units.Px(25f), floorY - Units.Px(3f)), SetDownStanding = false, Seconds = 1.5f, Clock = false, Watch = b });
        Expect(sb.SetDown && sb.Rows.All(r => r.OnFloor && r.InMedium && !r.LeftOutWatched),
            "unchanged: where neither moves nothing is decided — a still one-way under still water drawn in front holds a fighter, in the water");
        Stage sc = await OnMap(map, "on a moving one-way in a kit's volume", new Setup { Feet = new Vector2(Units.Px(45f), floorY - Units.Px(3f)), SetDownStanding = false, Seconds = 1.5f, Clock = false, Watch = c });
        Expect(sc.SetDown && sc.Rows.All(r => r.OnFloor && r.InMedium && !r.LeftOutWatched && !r.LeftOutVolume),
            "unchanged: a volume the map did not draw (a kit's, a liquid's) takes no part — a moving one-way inside one holds a fighter, in it");
        Stage sd = await OnMap(map, "on a still one-way under moving water", new Setup { Feet = new Vector2(Units.Px(65f), floorY - Units.Px(3f)), Seconds = 1.5f, Clock = false, Watch = d });
        float sunk = sd.Rows.Count > 0 ? sd.Rows.Last().FeetY - (floorY - Units.Px(3f)) : 0f;
        Expect(sd.SetDown && sd.Rows.Take(10).All(r => r.LeftOutWatched) && sunk > Units.Px(0.5f),
            $"control: a still one-way under moving water drawn in front is left out for a fighter in the water, which sinks through it ({M(sunk)} m under it after 1.5 s)");
        stage.QueueFree();
        map.Hazards.QueueFree();
        await Ticks(2);
    }

    private static CollisionObject2D AddBody(Node2D stage, Rect2 rect, int layer, long rank, bool moving)
    {
        StaticBody2D body = moving ? new AnimatableBody2D { SyncToPhysics = true } : new StaticBody2D();
        body.Position = rect.GetCenter();
        body.CollisionLayer = 0;
        body.CollisionMask = 0;
        body.SetCollisionLayerValue(layer, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size }, OneWayCollision = layer == Units.LayerPlatform });
        MapDrawRank.Stamp(body, rank);
        stage.AddChild(body);
        return body;
    }

    // ── the pictures: the windmill's balcony as a sail passes (a window; never headless) ─────

    /// <summary>`-- --shots=DIR`, in a window: the fighter on the balcony under the turning sails with DBG's collision
    /// overlay on — the rule off (before) and on (after) — each moment frozen (the tree paused) and saved as a PNG.</summary>
    private async Task ShotsOfTheMill()
    {
        Directory.CreateDirectory(_shotsDir);
        ProcessMode = ProcessModeEnum.Always;
        Mill mill = await BuildMill();
        if (mill == null) return;
        if (mill.Map.Build.CharacterSpawns.Count > 0) mill.Map.Build.AnchorParallax(mill.Map.Build.CharacterSpawns[0]);   // as the arena does
        var camera = new Camera2D { Position = mill.Hub + new Vector2(-Units.Px(2.4f), Units.Px(3.2f)), Zoom = Vector2.One };
        AddChild(camera);
        camera.MakeCurrent();
        var overlay = new Fableland.Debug.CollisionOverlay { Name = "DbgOverlay" };
        AddChild(overlay);
        foreach ((bool on, float[] at) in new[] { (false, new[] { 1.5f }), (true, new[] { 0.1f, 1.5f, 3.5f }) })
        {
            Setup setup = OnBalcony(mill, 0f);
            setup.RuleOn = on;
            setup.Seconds = at.Max() + 0.1f;
            setup.OnBody = b =>
            {
                if (b.GetNodeOrNull<Camera2D>("Camera2D") is { } own) own.Enabled = false;
                camera.MakeCurrent();
            };
            setup.AfterTick = async i =>
            {
                if (i == 1) overlay.Refresh();
                foreach (float t in at)
                {
                    if (i != Mathf.RoundToInt(t / Tick)) continue;
                    GetTree().Paused = true;
                    for (int f = 0; f < 3; f++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    Image picture = GetViewport().GetTexture().GetImage();
                    string file = Path.Combine(_shotsDir, $"windmill_balcony_{(on ? "after" : "before")}_{t:0.0}s.png");
                    picture.SavePng(file);
                    GD.Print($"shot: {file} (left out for the player: {overlay.LeftOutCount})");
                    GetTree().Paused = false;
                }
            };
            await OnMap(mill.Map, on ? "the pictures, the rule on" : "the pictures, the rule off", setup);
        }
        overlay.QueueFree();
        await Free(mill.Map);
    }

    // ── the trace: the windmill's balcony, the rule off and on ───────────────────

    private static void WriteCsv(string path, Stage s, float balconyY)
    {
        var csv = new StringBuilder("tick,time,x,feet_y,feet_over_balcony_px,on_floor,in_medium,covered,left_out_balcony,left_out_volume,carry_x,carry_y\n");
        foreach (Row r in s.Rows)
            csv.AppendLine(string.Join(",", r.Tick, r.Time.ToString("0.0000", CultureInfo.InvariantCulture),
                r.X.ToString("0.00", CultureInfo.InvariantCulture), r.FeetY.ToString("0.00", CultureInfo.InvariantCulture),
                (balconyY - r.FeetY).ToString("0.00", CultureInfo.InvariantCulture), r.OnFloor ? 1 : 0, r.InMedium ? 1 : 0,
                r.Covered ? 1 : 0, r.LeftOutWatched ? 1 : 0, r.LeftOutVolume ? 1 : 0,
                r.Carry.X.ToString("0.0", CultureInfo.InvariantCulture), r.Carry.Y.ToString("0.0", CultureInfo.InvariantCulture)));
        File.WriteAllText(path, csv.ToString());
    }

    private async Task TraceMill()
    {
        Mill mill = await BuildMill();
        if (mill == null) return;
        GD.Print($"mill: hub ({mill.Hub.X:0.0}, {mill.Hub.Y:0.0}); balcony y {mill.BalconyY:0.0}, x {mill.BalconyX0:0.0}..{mill.BalconyX1:0.0}");
        Directory.CreateDirectory(_traceDir);
        var stages = new List<(string, float, bool, bool)>
        {
            ("stand_west", -150f, false, false), ("stand_mid", 0f, false, false), ("stand_east", 150f, false, false),
            ("walk", 0f, false, true), ("crab_west", -150f, true, false), ("crab_east", 150f, true, false),
        };
        foreach ((string name, float dx, bool crab, bool walk) in stages)
            foreach (bool on in new[] { false, true })
            {
                Setup setup = OnBalcony(mill, dx);
                setup.Crab = crab;
                setup.Walk = walk;
                setup.RuleOn = on;
                Stage s = await OnMap(mill.Map, name, setup);
                string label = on ? _label + "-on" : _label + "-off";
                GD.Print($"[{label}] " + s.Summary());
                WriteCsv(Path.Combine(_traceDir, $"{label}_{name}.csv"), s, mill.BalconyY);
            }
        Setup dropSetup = OnBalcony(mill, 0f);
        dropSetup.DropM = 2f;
        Stage drop = await OnMap(mill.Map, "drop_mid", dropSetup);
        GD.Print($"[{_label}-on] " + drop.Summary());
        WriteCsv(Path.Combine(_traceDir, $"{_label}-on_drop_mid.csv"), drop, mill.BalconyY);
        await Free(mill.Map);
    }
}
