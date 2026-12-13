namespace Fableland.Foes.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Map;
using Fableland.MapCreation.Runtime;
using Fableland.Missions;
using Fableland.Run;

/// <summary>
/// The seagulls, headless (FOES.gdd §4: Patrol, Turning round) — the owner's "birds at different
/// heights, no bird against bird, turning round at the map's edge and at obstacles" (2026-12-13).
///
///  • heights: one draw gives a height in the band, apart from the gulls already flying where the band
///    allows and as far from them as it can be where it does not; over five seeds the heights differ;
///    under a ceiling or the map's top the band slides down; every gull keeps its own height; no gull
///    is put down over another, and none that fly one way come to be;
///  • no bird against bird: two gulls flown through each other neither slow nor leave their heights,
///    nor does a gull flown through a crab; a gull is still hit, shoved and stopped by terrain;
///  • turning round: at a wall, a block in the air, rising ground and the map's open edge a patrolling
///    gull turns within <see cref="TurnWithinSec"/> and is never still longer than
///    <see cref="StillAtMostSec"/>; so does a chasing one, which then flies the other way for its
///    file's <c>turnAwaySec</c>; a dive ends at the first solid thing it touches;
///  • the spawner's stream: three seeds still deal the same kinds at the same nests as before;
///  • real arenas: on every shipped map gulls are fielded in free air, on the map, in a nest's band,
///    none over another; at three or more heights; no gull leaves a sealed map or is stuck on it; a
///    map's own wall turns a gull; the legacy arena likewise.
///
///     Godot --headless --path . res://Scenes/Foes/SeagullCheck.tscn      # exit 0 = clean
///
/// In a window, <c>-- --shots=/abs/dir</c> stages the real Arena on Sunset Beach and saves pictures
/// instead: five gulls at their heights by one nest, and the same five a few seconds on.
/// </summary>
public partial class SeagullCheck : Node2D
{
    private readonly List<string> _problems = new();
    private int _checks;
    private const int SpeedUp = 8;
    private const string VkMap = "res://Maps/vk_sunset_beach.json";
    private const string OpenMap = "res://Maps/forgotten_sea_level.json";
    private const string HillMap = "res://Maps/vk_windmill_hill.json";
    private static readonly string[] Seeds = { "gulls-1", "gulls-2", "gulls-3", "gulls-4", "gulls-5" };

    /// <summary>The stated times (FOES.gdd §4, Turning round): from touching what stops it to flying
    /// away at a quarter of its speed or more; and the longest a patrolling or chasing gull is ever
    /// under a tenth of its speed.</summary>
    private const float TurnWithinSec = 0.15f;
    private const float StillAtMostSec = 0.1f;

    private static readonly float FloorY = Units.Px(40f);
    private static readonly float StageWidth = Units.Px(80f);
    private static float M(float metres) => Units.Px(metres);
    private static string Mm(float px) => (px / Units.PixelsPerMeter).ToString("0.00");
    private static SeagullNumbers Nums => Balance.Load<SeagullNumbers>(SeagullNumbers.Path);
    /// <summary>A gull's patrol speed at a level, px/s.</summary>
    private static float Cruise(int level) =>
        M(Balance.Section<FoeBodyNumbers>(SeagullNumbers.Path, "body").MoveSpeedMps) * FoeStats.ForLevel(level).SpdMult;
    /// <summary>A fighter's centre when it stands on the floor.</summary>
    private static float BodyY => FloorY - M(1f);
    private static uint Ground => 1u << (Units.LayerGround - 1);

    private Node2D _stage;
    private VirtualPad _pad;
    private string _shots;

    public override void _Process(double delta) => _pad?.StepProcess();
    public override void _PhysicsProcess(double delta) => _pad?.StepPhysics();

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
        }
        if (DisplayServer.GetName() == "headless") _shots = null;
        InputDefaults.Ensure();

        if (_shots != null)
        {
            try { await Captures(); }
            catch (Exception e) { _problems.Add("seagull shots threw: " + e); }
            Finish("SeagullCheck (shots)");
            return;
        }

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(2);
            ProbePick();
            await ProbeAbove();
            await ProbeNoBirdAgainstBird();
            await ProbeStillATarget();
            await ProbePatrolTurns();
            await ProbePastItsReach();
            await ProbeUnderAnOverhang();
            await ProbeChaseTurns();
            await ProbeDiveAtAWall();
            await ProbeDiveAtTheGround();
            await ProbeArenas();
            await ProbeLegacyArena();
            await ProbeEveryMap();
        }
        catch (Exception e)
        {
            _problems.Add("seagull check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }
        Finish("SeagullCheck");
    }

    private void Finish(string name)
    {
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"{name}: OK ({_checks} checks)" : $"{name}: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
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

    private float Tick => (float)GetPhysicsProcessDeltaTime();
    private int TicksFor(float seconds) => Mathf.RoundToInt(seconds / Tick);

    private async Task<bool> Until(Func<bool> done, int maxTicks)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            if (done()) return true;
            await Ticks(1);
        }
        return done();
    }

    // ---------------------------------------------------------------- the stage

    private Node2D Stage()
    {
        _pad = null;
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        Box(stage, new Rect2(0f, FloorY, StageWidth, M(3f)));
        _stage = stage;
        return stage;
    }

    private async Task Strike(params Node[] nodes)
    {
        _pad = null;
        foreach (Node node in nodes) node.QueueFree();
        await Ticks(4);
    }

    private static StaticBody2D Box(Node2D parent, Rect2 rect, bool oneWay = false)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(oneWay ? Units.LayerPlatform : Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size }, OneWayCollision = oneWay });
        body.AddChild(new ColorRect { Position = -rect.Size * 0.5f, Size = rect.Size, Color = new Color(0.32f, 0.3f, 0.36f), MouseFilter = Control.MouseFilterEnum.Ignore });
        parent.AddChild(body);
        return body;
    }

    /// <summary>Solid ground that rises 1 in 2 to the right from <paramref name="foot"/>, <paramref name="rise"/> high.</summary>
    private static void Slope(Node2D parent, Vector2 foot, float rise)
    {
        var body = new StaticBody2D { CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        var points = new[] { foot, foot + new Vector2(2f * rise, -rise), foot + new Vector2(2f * rise, 0f) };
        body.AddChild(new CollisionShape2D { Shape = new ConvexPolygonShape2D { Points = points } });
        parent.AddChild(body);
    }

    /// <summary>The battlefield's rectangle and nothing else: what a gull takes for the map's edge.</summary>
    private ArenaRealmSpaces Field(Rect2 bounds)
    {
        var spaces = new ArenaRealmSpaces { Name = "RealmSpaces" };
        AddChild(spaces);
        spaces.Prepare(Array.Empty<string>(), bounds);
        return spaces;
    }

    /// <summary>Pomegraknight standing at <paramref name="x"/>, idle on a pad of ours.</summary>
    private CharacterController Fighter(float x, bool hurtable)
    {
        var body = ResourceLoader.Load<PackedScene>("res://Scenes/Pomegraknight.tscn").Instantiate<CharacterController>();
        body.Name = "Pomegraknight";
        _stage.AddChild(body);
        var at = new Vector2(x, BodyY);
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        _pad = new VirtualPad();
        body.UseControls(_pad);
        body.Invincible = !hurtable;
        return body;
    }

    /// <summary>A gull at <paramref name="at"/>. A gull heads left or right by its own random stream:
    /// to head it one way, seeds are tried until one does (<paramref name="heading"/> −1 or +1; 0 = any).</summary>
    private SeagullFoe Gull(Vector2 at, int level, float heading = 0f, Node parent = null)
    {
        var scene = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/SeagullFoe.tscn");
        parent ??= _stage;
        for (ulong seed = 1; seed <= 64; seed++)
        {
            var gull = scene.Instantiate<SeagullFoe>();
            gull.Rng = new RandomNumberGenerator { Seed = seed };
            parent.AddChild(gull);
            if (heading == 0f || gull.Heading == heading)
            {
                gull.GlobalPosition = at;
                gull.Init(level);
                return gull;
            }
            parent.RemoveChild(gull);
            gull.Free();
        }
        throw new InvalidOperationException($"no seed in 64 heads a gull {heading}");
    }

    private static bool Alive(GodotObject node) => node != null && GodotObject.IsInstanceValid(node) && !((Node)node).IsQueuedForDeletion();

    /// <summary>True when the gull's own collision shape, where it is, overlaps no solid ground.</summary>
    private bool InFreeAir(SeagullFoe gull)
    {
        var shape = gull.GetNode<CollisionShape2D>("CollisionShape2D");
        var query = new PhysicsShapeQueryParameters2D { Shape = shape.Shape, Transform = new Transform2D(0f, gull.GlobalPosition + shape.Position), CollisionMask = Ground };
        return GetWorld2D().DirectSpaceState.IntersectShape(query, 1).Count == 0;
    }

    private static float HalfHeight(SeagullFoe gull) =>
        ((RectangleShape2D)gull.GetNode<CollisionShape2D>("CollisionShape2D").Shape).Size.Y * 0.5f;

    // ---------------------------------------------------------------- a flight, read from positions

    private readonly struct Step
    {
        public readonly Vector2 At, Vel;
        public readonly bool Skip;      // not judged: in a soft volume, or showing red before a dive
        public Step(Vector2 at, Vector2 vel, bool skip) { At = at; Vel = vel; Skip = skip; }
    }

    /// <summary>Fly <paramref name="gull"/> for <paramref name="seconds"/>: each tick's place and its
    /// speed, read from its positions. <paramref name="each"/> runs every tick, before the tick is read.</summary>
    private async Task<List<Step>> Fly(SeagullFoe gull, float seconds, Action each = null)
    {
        var log = new List<Step>();
        Vector2 before = gull.GlobalPosition;
        int ticks = TicksFor(seconds);
        for (int i = 0; i < ticks; i++)
        {
            await Ticks(1);
            if (!Alive(gull)) break;
            each?.Invoke();
            Vector2 now = gull.GlobalPosition;
            bool skip = (gull.FeedbackState & FeedbackState.Submerged) != 0 || gull.Telegraphing;
            log.Add(new Step(now, (now - before) / Tick, skip));
            before = now;
        }
        return log;
    }

    /// <summary>The longest stretch, in seconds, a flight spent under a tenth of <paramref name="cruise"/>.</summary>
    private float LongestStill(List<Step> log, float cruise)
    {
        int longest = 0, run = 0;
        foreach (Step step in log)
        {
            run = !step.Skip && step.Vel.Length() < cruise * 0.1f ? run + 1 : 0;
            longest = Mathf.Max(longest, run);
        }
        return longest * Tick;
    }

    /// <summary>
    /// Every time the flight came to a face — <paramref name="touching"/> its place, having been clear of
    /// it — the seconds until it flew away from it (<paramref name="away"/>: −1 left, +1 right) at a
    /// quarter of <paramref name="cruise"/> or more. Infinity for a touch it never flew away from.
    /// </summary>
    private List<float> TurnTimes(List<Step> log, float cruise, Func<Vector2, bool> touching, float away)
    {
        var times = new List<float>();
        bool clear = true;
        for (int i = 0; i < log.Count; i++)
        {
            if (!touching(log[i].At)) { clear = true; continue; }
            if (!clear) continue;
            clear = false;
            int j = i;
            while (j < log.Count && log[j].Vel.X * away < cruise * 0.25f) j++;
            times.Add(j < log.Count ? (j - i) * Tick : float.PositiveInfinity);
        }
        return times;
    }

    private static string Secs(IEnumerable<float> times) => string.Join(", ", times.Select(t => float.IsInfinity(t) ? "never" : t.ToString("0.000")));

    // ---------------------------------------------------------------- the pick (pure)

    /// <summary>How far the best height of a band is from every taken height, by brute force (a 2000-step scan).</summary>
    private static float BestRoom(float low, float high, IReadOnlyList<float> taken)
    {
        float best = 0f;
        for (int i = 0; i <= 2000; i++)
        {
            float h = Mathf.Lerp(low, high, i / 2000f);
            best = Mathf.Max(best, Nearest(h, taken));
        }
        return best;
    }

    /// <summary>How many pairs of gulls are picture over picture: nearer than <paramref name="gap"/> both
    /// across and in height (of those that fly the same way only, when asked).</summary>
    private static int Overlapping(List<SeagullFoe> gulls, float gap, bool sameWayOnly)
    {
        int pairs = 0;
        for (int a = 0; a < gulls.Count; a++)
            for (int b = a + 1; b < gulls.Count; b++)
            {
                if (!Alive(gulls[a]) || !Alive(gulls[b])) continue;
                if (sameWayOnly && gulls[a].Heading != gulls[b].Heading) continue;
                Vector2 d = gulls[a].GlobalPosition - gulls[b].GlobalPosition;
                if (Mathf.Abs(d.X) < gap && Mathf.Abs(d.Y) < gap) pairs++;
            }
        return pairs;
    }

    /// <summary>How many gulls of one band are always a whole <c>apartM</c> apart: each shuts two gaps'
    /// worth of the band at most.</summary>
    private static int Sure(SeagullSpawn n) => Mathf.FloorToInt((n.MaxHeightM - n.MinHeightM) / (2f * n.ApartM)) + 1;

    /// <summary>The least distance between any two of the first <paramref name="count"/> heights.</summary>
    private static float NearestTwo(IReadOnlyList<float> heights, int count)
    {
        float nearest = float.PositiveInfinity;
        for (int a = 0; a < Mathf.Min(count, heights.Count); a++)
            for (int b = a + 1; b < Mathf.Min(count, heights.Count); b++)
                nearest = Mathf.Min(nearest, Mathf.Abs(heights[a] - heights[b]));
        return nearest;
    }

    private static float Nearest(float height, IReadOnlyList<float> taken)
    {
        float nearest = float.PositiveInfinity;
        foreach (float t in taken) nearest = Mathf.Min(nearest, Mathf.Abs(height - t));
        return nearest;
    }

    /// <summary>One draw → a height: in the band; apart from the gulls already flying where the band
    /// allows, else as far from them as the band lets it be; the same inputs, the same height.</summary>
    private void ProbePick()
    {
        SeagullSpawn n = Nums.Spawn;
        float low = n.MinHeightM, high = n.MaxHeightM, apart = n.ApartM;
        int sure = Sure(n);
        float third = Mathf.Min(apart, (high - low) / 4f);   // what a third gull always gets
        Expect(sure >= 2, $"pick: premise — the band ({low}–{high} m, {apart} m apart) always has room for two gulls (it has for {sure})");

        foreach (string seed in Seeds)
        {
            // An empty sky: anywhere in the band.
            var rng = new DetRandom(seed);
            var alone = new List<float>();
            for (int i = 0; i < 40; i++) alone.Add(SeagullSky.PickHeight(rng.NextDouble(), low, high, apart, Array.Empty<float>()));
            Expect(alone.All(h => h >= low && h <= high), $"pick ({seed}): forty heights over an empty sky lie in the band ({alone.Min():0.00}–{alone.Max():0.00} m)");
            Expect(alone.Distinct().Count() >= 38 && alone.Max() - alone.Min() >= (high - low) * 0.75f,
                $"pick ({seed}): they differ and spread over the band ({alone.Distinct().Count()} different, {alone.Min():0.00}–{alone.Max():0.00} m)");

            // Ten gulls, one after another, over one nest.
            var taken = new List<float>();
            var gaps = new List<float>();
            bool inBand = true, kept = true;
            string worst = "";
            for (int k = 0; k < 10; k++)
            {
                float h = SeagullSky.PickHeight(rng.NextDouble(), low, high, apart, taken);
                inBand &= h >= low && h <= high;
                if (taken.Count > 0)
                {
                    float nearest = Nearest(h, taken), owed = Mathf.Min(apart, BestRoom(low, high, taken));
                    gaps.Add(nearest);
                    if (nearest < owed - 0.004f) { kept = false; worst = $"gull {k + 1} at {h:0.00} m is {nearest:0.00} m from the nearest; the band had {owed:0.00} m to give"; }
                }
                taken.Add(h);
            }
            Expect(inBand, $"pick ({seed}): ten gulls over one nest all fly in the band");
            Expect(kept, $"pick ({seed}): a new gull is {apart} m from every gull flying, or as far from them as the band lets it be — {worst}");
            Expect(gaps.Take(sure - 1).All(g => g >= apart - 0.001f),
                $"pick ({seed}): the first {sure} gulls are {apart} m apart or more (nearest: {string.Join(", ", gaps.Take(sure - 1).Select(g => g.ToString("0.00")))})");
            Expect(gaps.Take(2).All(g => g >= third - 0.001f), $"pick ({seed}): a third gull is never nearer than {third} m to the two flying ({string.Join(", ", gaps.Take(2).Select(g => g.ToString("0.00")))})");
            Expect(gaps.All(g => g > 0.05f), $"pick ({seed}): no two of the ten share a height (the nearest two {gaps.Min():0.00} m apart)");
        }

        float[] two = { low + 1f, high - 1f };
        Expect(SeagullSky.PickHeight(0.3, 5f, 5f, apart, two) == 5f && SeagullSky.PickHeight(0.3, 6f, 4f, apart, two) == 6f,
            "pick: a band with no room (a ceiling at its foot) gives its foot");
        float[] one = { low + 0.5f };   // one gull flying near the band's foot: room is left above it
        float once = SeagullSky.PickHeight(0.37, low, high, apart, one), again = SeagullSky.PickHeight(0.37, low, high, apart, new[] { one[0] });
        float other = SeagullSky.PickHeight(0.83, low, high, apart, one);
        Expect(once == again && once != other && Mathf.Abs(once - one[0]) >= apart - 0.001f && Mathf.Abs(other - one[0]) >= apart - 0.001f,
            $"pick: the same draw gives the same height, another draw another, both {apart} m from the gull flying at {one[0]} m ({once:0.00}, {again:0.00}, {other:0.00})");
    }

    // ---------------------------------------------------------------- over a nest (real gulls)

    /// <summary>Real gulls placed over one nest by <see cref="SeagullSky.Above"/>: gulls put down in the
    /// same frame already count; every gull keeps the height it was given; a ceiling over the nest and
    /// the map's top cut the band.</summary>
    private async Task ProbeAbove()
    {
        SeagullSpawn n = Nums.Spawn;
        int sure = Sure(n);
        float third = Mathf.Min(n.ApartM, (n.MaxHeightM - n.MinHeightM) / 4f);
        Vector2 nest = new(M(40f), FloorY - M(0.5f));
        var all = new List<float>();
        foreach (string seed in Seeds)
        {
            Node2D stage = Stage();
            var rng = new DetRandom(seed);
            var gulls = new List<SeagullFoe>();
            for (int i = 0; i < 4; i++)   // no tick between them: a wave arrives in one frame
            {
                SeagullFoe gull = Gull(Vector2.Zero, 1);
                gull.GlobalPosition = SeagullSky.Above(this, nest, rng.NextDouble(), gull);
                gulls.Add(gull);
            }
            List<float> heights = gulls.Select(g => (nest.Y - g.GlobalPosition.Y) / Units.PixelsPerMeter).ToList();
            all.AddRange(heights);
            string list = string.Join(", ", heights.Select(h => h.ToString("0.00")));
            Expect(heights.All(h => h >= n.MinHeightM - 0.001f && h <= n.MaxHeightM + 0.001f), $"above ({seed}): four gulls over one nest fly {n.MinHeightM}–{n.MaxHeightM} m above it ({list})");
            Expect(NearestTwo(heights, sure) >= n.ApartM - 0.001f && NearestTwo(heights, 3) >= third - 0.001f,
                $"above ({seed}): gulls put down in one frame keep apart — the first {sure} are {n.ApartM} m apart or more, the first three {third} m ({list}; nearest {NearestTwo(heights, sure):0.00} and {NearestTwo(heights, 3):0.00})");
            Expect(NearestTwo(heights, 4) > 0.05f, $"above ({seed}): four gulls, four heights ({list})");

            await Fly(gulls[0], 3f);
            bool keeps = gulls.All(g => Mathf.Abs(g.GlobalPosition.Y - g.PatrolHeightY) < 1f && Mathf.Abs(nest.Y - g.PatrolHeightY - heights[gulls.IndexOf(g)] * Units.PixelsPerMeter) < 0.01f);
            Expect(keeps, $"above ({seed}): after 3 s every gull flies at the height it was given");
            await Strike(stage);
        }
        Expect(all.Max() - all.Min() >= (n.MaxHeightM - n.MinHeightM) * 0.75f, $"above: over five seeds the heights spread over the band ({all.Min():0.00}–{all.Max():0.00} m)");

        float tall = n.MaxHeightM - n.MinHeightM, overGround = (FloorY - nest.Y) / Units.PixelsPerMeter;
        float gap = M(n.ApartM);

        // Eight gulls over one nest in one frame — more than its band holds apart: none is put down
        // over another, and flying one way at one speed they never come to be.
        foreach (string seed in Seeds.Take(3))
        {
            Node2D stage = Stage();
            var rng = new DetRandom(seed + "-flock");
            var gulls = new List<SeagullFoe>();
            for (int i = 0; i < 8; i++)
            {
                SeagullFoe gull = Gull(Vector2.Zero, 1);
                gull.GlobalPosition = SeagullSky.Above(this, nest, rng.NextDouble(), gull);
                gulls.Add(gull);
            }
            int beside = gulls.Count(g => Mathf.Abs(g.GlobalPosition.X - nest.X) > 0.5f);
            Expect(beside >= 1 && gulls.All(g => Mathf.Abs(g.GlobalPosition.X - nest.X) <= SeagullSky.BesideSteps * gap + 0.5f),
                $"flock ({seed}): premise — eight gulls do not fit one column: some start beside it, within {SeagullSky.BesideSteps} gaps ({beside} beside)");
            Expect(Overlapping(gulls, gap, sameWayOnly: false) == 0 && gulls.All(InFreeAir),
                $"flock ({seed}): no gull is put down over another — no two pictures overlap ({Overlapping(gulls, gap, sameWayOnly: false)} pairs do), each in free air");
            int worst = 0;
            await Fly(gulls[0], 4f, () => worst = Mathf.Max(worst, Overlapping(gulls, gap - 2f, sameWayOnly: true)));
            Expect(worst == 0, $"flock ({seed}): flying 4 s, no two gulls that fly the same way come one over the other ({worst} pairs at worst)");
            await Strike(stage);
        }

        // A wall 1.5 m to the right of the nest's column: the gulls that start beside it start to the left.
        {
            Node2D stage = Stage();
            Box(stage, new Rect2(nest.X + M(1.5f), FloorY - M(14f), M(1f), M(14f)));
            await Ticks(2);
            var rng = new DetRandom("gulls-wall");
            var gulls = new List<SeagullFoe>();
            for (int i = 0; i < 6; i++)
            {
                SeagullFoe gull = Gull(Vector2.Zero, 1);
                gull.GlobalPosition = SeagullSky.Above(this, nest, rng.NextDouble(), gull);
                gulls.Add(gull);
            }
            int beside = gulls.Count(g => g.GlobalPosition.X < nest.X - 0.5f), wrong = gulls.Count(g => g.GlobalPosition.X > nest.X + 0.5f);
            Expect(beside >= 1 && wrong == 0 && gulls.All(InFreeAir),
                $"flock: beside a wall, a gull that starts beside the column starts on the open side, in free air ({beside} on the open side, {wrong} towards the wall)");
            await Strike(stage);
        }

        // A ceiling 6 m over a nest on the ground: the band ends under it, and its foot comes down
        // only as far as the least height over the ground.
        {
            Node2D stage = Stage();
            float ceiling = 6f;
            Box(stage, new Rect2(nest.X - M(4f), nest.Y - M(ceiling) - M(1f), M(8f), M(1f)));
            await Ticks(2);
            Expect(ceiling < n.MaxHeightM + n.ClearanceM, "above: premise — the ceiling is under the band's top");
            var rng = new DetRandom("gulls-ceiling");
            var heights = new List<float>();
            for (int i = 0; i < 40; i++) heights.Add((nest.Y - SeagullSky.Above(this, nest, rng.NextDouble()).Y) / Units.PixelsPerMeter);
            float foot = n.MinHeightM - overGround, top = ceiling - n.ClearanceM;
            Expect(heights.All(h => h >= foot - 0.001f && h <= top + 0.001f) && heights.Max() > top - 0.5f && heights.Min() < foot + 0.5f,
                $"above: under a ceiling {ceiling} m over a nest on the ground a gull flies from {n.MinHeightM} m over the ground to {n.ClearanceM} m under the ceiling — {foot:0.00}–{top:0.00} m over the nest ({heights.Min():0.00}–{heights.Max():0.00})");
            await Strike(stage);
        }

        // A ceiling 2 m over the nest, lower than the band's foot: as high as it leaves room, in free air.
        {
            Node2D stage = Stage();
            float ceiling = 2f;
            Box(stage, new Rect2(nest.X - M(4f), nest.Y - M(ceiling) - M(1f), M(8f), M(1f)));
            await Ticks(2);
            SeagullFoe gull = Gull(Vector2.Zero, 1);
            gull.GlobalPosition = SeagullSky.Above(this, nest, 0.6, gull);
            float h = (nest.Y - gull.GlobalPosition.Y) / Units.PixelsPerMeter;
            Expect(Mathf.Abs(h - (ceiling - n.ClearanceM)) < 0.001f && InFreeAir(gull),
                $"above: under a ceiling lower than the band a gull flies as high as it leaves room, in free air ({h:0.00} m up; free: {InFreeAir(gull)})");
            await Strike(stage);
        }

        // A nest in the sky, 20 m over the ground, the map's top 4 m over it (the Vanilla Kingdom's
        // gull nests): the whole band slides down under the top, and the gulls fly around their nest.
        {
            Node2D stage = Stage();
            float over = 4f;
            Vector2 sky = new(M(40f), FloorY - M(20f));
            ArenaRealmSpaces field = Field(new Rect2(0f, sky.Y - M(over), StageWidth, M(over + 24f)));
            await Ticks(2);
            float top = over - n.ClearanceM, foot = top - tall;
            Expect(top < n.MaxHeightM, "above: premise — the map's top is nearer the nest than the band's top");
            var rng = new DetRandom("gulls-sky");
            var heights = new List<float>();
            for (int i = 0; i < 40; i++) heights.Add((sky.Y - SeagullSky.Above(this, sky, rng.NextDouble()).Y) / Units.PixelsPerMeter);
            Expect(heights.All(h => h >= foot - 0.001f && h <= top + 0.001f),
                $"above: a nest in the sky, the map's top {over} m over it — its gulls keep {n.ClearanceM} m under the top, in a band as tall as ever: {foot:0.00}–{top:0.00} m over the nest ({heights.Min():0.00}–{heights.Max():0.00})");
            Expect(heights.Max() - heights.Min() >= tall * 0.75f, $"above: a nest in the sky — its gulls spread over a band as tall as ever, slid down under the top ({heights.Min():0.00}–{heights.Max():0.00} m over the nest)");
            var gulls = new List<SeagullFoe>();
            for (int i = 0; i < 3; i++)
            {
                SeagullFoe gull = Gull(Vector2.Zero, 1);
                gull.GlobalPosition = SeagullSky.Above(this, sky, rng.NextDouble(), gull);
                gulls.Add(gull);
            }
            List<float> flying = gulls.Select(g => -g.GlobalPosition.Y / Units.PixelsPerMeter).ToList();
            Expect(NearestTwo(flying, sure) >= n.ApartM - 0.001f && NearestTwo(flying, 3) >= third - 0.001f && gulls.All(g => g.GlobalPosition.Y - M(n.ClearanceM) >= sky.Y - M(over) - 0.01f),
                $"above: a nest in the sky — the first {sure} of its gulls are {n.ApartM} m apart or more, three {third} m, each {n.ClearanceM} m under the top or more (nearest {NearestTwo(flying, sure):0.00} and {NearestTwo(flying, 3):0.00} m)");
            await Strike(stage, field);
        }

        // The map's top 5 m over a nest on the ground: cut, not slid under the least height.
        {
            Node2D stage = Stage();
            float over = 5f;
            ArenaRealmSpaces field = Field(new Rect2(0f, nest.Y - M(over), StageWidth, M(over + 4f)));
            await Ticks(2);
            var rng = new DetRandom("gulls-top");
            var heights = new List<float>();
            for (int i = 0; i < 40; i++) heights.Add((nest.Y - SeagullSky.Above(this, nest, rng.NextDouble()).Y) / Units.PixelsPerMeter);
            float foot = n.MinHeightM - overGround, top = over - n.ClearanceM;
            Expect(heights.All(h => h >= foot - 0.001f && h <= top + 0.001f),
                $"above: the map's top {over} m over a nest on the ground — a gull flies {foot:0.00}–{top:0.00} m over the nest, never lower than {n.MinHeightM} m over the ground ({heights.Min():0.00}–{heights.Max():0.00})");
            await Strike(stage, field);
        }
    }

    // ---------------------------------------------------------------- no bird against bird

    /// <summary>Two gulls at one height flown at each other pass through each other at full speed and
    /// level; a gull flown through a crab likewise, and the crab walks on.</summary>
    private async Task ProbeNoBirdAgainstBird()
    {
        float cruise = Cruise(1);
        {
            Node2D stage = Stage();
            float y = FloorY - M(6f);
            SeagullFoe a = Gull(new Vector2(M(30f), y), 1, heading: 1f), b = Gull(new Vector2(M(42f), y), 1, heading: -1f);
            await Ticks(TicksFor(0.5f));   // both at their speed
            bool met = false, level = true, full = true;
            float slowest = cruise;
            Vector2 pa = a.GlobalPosition, pb = b.GlobalPosition;
            for (int i = 0; i < TicksFor(1.6f); i++)
            {
                await Ticks(1);
                float va = (a.GlobalPosition.X - pa.X) / Tick, vb = (pb.X - b.GlobalPosition.X) / Tick;
                pa = a.GlobalPosition; pb = b.GlobalPosition;
                met |= Mathf.Abs(pa.X - pb.X) < a.HitRadius;
                level &= Mathf.Abs(pa.Y - y) < 0.5f && Mathf.Abs(pb.Y - y) < 0.5f;
                slowest = Mathf.Min(slowest, Mathf.Min(va, vb));
                full &= va > cruise * 0.99f && vb > cruise * 0.99f;
            }
            GD.Print($"  birds    two gulls through each other: slowest {Mm(slowest)} of {Mm(cruise)} m/s, level: {level}");
            Expect(met, "no bird against bird: premise — the two gulls met, one body over the other");
            Expect(full && level && a.GlobalPosition.X > b.GlobalPosition.X + M(2f),
                $"no bird against bird: two gulls flown through each other neither stop nor deflect (slowest {Mm(slowest)} of {Mm(cruise)} m/s, level: {level}, passed: {a.GlobalPosition.X > b.GlobalPosition.X})");
            Expect(a.CollisionMask == Ground && a.CollisionLayer == 1u << (Units.LayerFoes - 1),
                $"no bird against bird: only terrain stops a gull — its mask is Ground alone, its layer Foes (mask {a.CollisionMask}, layer {a.CollisionLayer})");
            await Strike(stage);
        }
        {
            Node2D stage = Stage();
            var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
            crab.Rng = new RandomNumberGenerator { Seed = 3 };
            stage.AddChild(crab);
            crab.GlobalPosition = new Vector2(M(40f), FloorY - M(0.7f));
            crab.Init(1);
            await Ticks(TicksFor(0.5f));   // it stands and walks
            float lane = crab.GlobalPosition.Y;
            SeagullFoe gull = Gull(new Vector2(crab.GlobalPosition.X - M(5f), lane), 1, heading: 1f);
            await Ticks(TicksFor(0.4f));
            float crabSpeed = 0f, crabSlowest = float.PositiveInfinity, gullSlowest = cruise;
            bool met = false;
            Vector2 pc = crab.GlobalPosition, pg = gull.GlobalPosition;
            for (int i = 0; i < TicksFor(1.6f); i++)
            {
                await Ticks(1);
                float vc = Mathf.Abs(crab.GlobalPosition.X - pc.X) / Tick, vg = (gull.GlobalPosition.X - pg.X) / Tick;
                pc = crab.GlobalPosition; pg = gull.GlobalPosition;
                if (i == 0) crabSpeed = vc;
                met |= Mathf.Abs(pc.X - pg.X) < gull.HitRadius && Mathf.Abs(pc.Y - pg.Y) < HalfHeight(gull);
                crabSlowest = Mathf.Min(crabSlowest, vc);
                gullSlowest = Mathf.Min(gullSlowest, vg);
            }
            Expect(met && crabSpeed > 1f, $"bird and crab: premise — a walking crab ({Mm(crabSpeed)} m/s) and the gull met, one body over the other ({met})");
            Expect(gullSlowest > cruise * 0.99f && crabSlowest > crabSpeed * 0.99f && Mathf.Abs(gull.GlobalPosition.Y - lane) < 0.5f,
                $"bird and crab: a gull flies through a crab, and the crab walks on (gull slowest {Mm(gullSlowest)} of {Mm(cruise)} m/s, crab slowest {Mm(crabSlowest)} of {Mm(crabSpeed)} m/s)");
            Expect(crab.CollisionMask == (Ground | 1u << (Units.LayerPlatform - 1)) && crab.CollisionLayer == 1u << (Units.LayerFoes - 1),
                $"bird and crab: the crab is as it was — mask Ground and Platform, layer Foes (mask {crab.CollisionMask}, layer {crab.CollisionLayer})");
            await Strike(stage);
        }
    }

    /// <summary>A gull is hit as before: a target of the player's side, it takes the blow whole, is
    /// shoved by it, and flies back to its own height.</summary>
    private async Task ProbeStillATarget()
    {
        Node2D stage = Stage();
        SeagullFoe gull = Gull(new Vector2(M(40f), FloorY - M(6f)), 1);
        await Ticks(4);
        float hp = gull.CurrentHp, own = gull.PatrolHeightY;
        Expect(CombatTargets.HostileTo(GetTree(), CombatSide.Player).Contains(gull), "hit: a gull is a target of the player's side");
        gull.TakeHit(new HitInfo(10f, new Vector2(0f, -M(12f)), 0f), gull.GlobalPosition + new Vector2(0f, M(1f)));
        float highest = own;
        await Fly(gull, 0.5f, () => highest = Mathf.Min(highest, gull.GlobalPosition.Y));
        Expect(Mathf.IsEqualApprox(hp - gull.CurrentHp, 10f) && own - highest > M(1f),
            $"hit: a blow of 10 takes 10 HP and shoves it ({hp - gull.CurrentHp} HP, {Mm(own - highest)} m up)");
        bool back = await Until(() => Mathf.Abs(gull.GlobalPosition.Y - own) < M(0.1f), TicksFor(3f));
        Expect(back && gull.PatrolHeightY == own, $"hit: shoved, it flies back to its own height ({Mm(gull.GlobalPosition.Y - own)} m off)");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- turning round: patrol

    /// <summary>A level-1 gull (it only patrols) between two faces: at each it turns within the stated
    /// time, never passes it, and is never still. The faces: a wall, a block in the air, ground that
    /// rises 1 in 2, and the map's edge with no wall at it.</summary>
    private async Task ProbePatrolTurns()
    {
        float cruise = Cruise(1), lane = FloorY - M(5f);
        float left = M(30f), right = M(50f);   // the faces it flies between

        foreach (string what in new[] { "a wall", "a block in the air", "rising ground", "the map's open edge" })
        {
            Node2D stage = Stage();
            ArenaRealmSpaces field = null;
            float face = right;         // where its body meets what stops it, on the right
            float slack = 0.5f;         // how far past the face its body may be, px
            Box(stage, new Rect2(left - M(1f), FloorY - M(14f), M(1f), M(14f)));   // a wall on the left, always
            switch (what)
            {
                case "a wall": Box(stage, new Rect2(right, FloorY - M(14f), M(1f), M(14f))); break;
                case "a block in the air": Box(stage, new Rect2(right, lane - M(1f), M(2f), M(2f))); break;
                case "rising ground":
                    // Its lower right corner meets the slope where the slope is as high as its feet.
                    Slope(stage, new Vector2(right - 2f * (M(5f) - 28f), FloorY), M(8f));
                    slack = M(0.2f);   // the tick it meets a slope it slides a little way up it
                    break;
                case "the map's open edge":
                    field = Field(new Rect2(0f, FloorY - M(30f), right, M(34f)));
                    slack = cruise * Tick + 0.5f;   // nothing is there to stop it: it is over by a tick's flight at most
                    break;
            }
            await Ticks(2);
            SeagullFoe gull = Gull(new Vector2(M(40f), lane), 1, heading: 1f);
            float r = gull.HitRadius;
            if (what == "the map's open edge")
            {
                var ray = PhysicsRayQueryParameters2D.Create(new Vector2(right - M(3f), lane), new Vector2(right + M(6f), lane), Ground);
                Expect(GetWorld2D().DirectSpaceState.IntersectRay(ray).Count == 0, "patrol at the map's open edge: premise — nothing solid is at the edge");
            }
            List<Step> log = await Fly(gull, 16f);
            float past = log.Max(s => s.At.X + r - face), pastLeft = log.Max(s => left - (s.At.X - r));
            List<float> turnsRight = TurnTimes(log, cruise, p => p.X + r >= face - 1f, away: -1f);
            List<float> turnsLeft = TurnTimes(log, cruise, p => p.X - r <= left + 1f, away: 1f);
            float still = LongestStill(log, cruise);
            GD.Print($"  turns    patrol at {what,-22} turned in {Secs(turnsRight)} s (the wall behind: {Secs(turnsLeft)}); longest still {still:0.000} s; {Mm(Mathf.Max(past, 0f))} m past it at most");
            Expect(turnsRight.Count >= 2 && turnsLeft.Count >= 1, $"patrol at {what}: premise — in 16 s it came to it twice or more, and to the wall behind it ({turnsRight.Count}, {turnsLeft.Count})");
            Expect(turnsRight.All(t => t <= TurnWithinSec) && turnsLeft.All(t => t <= TurnWithinSec),
                $"patrol at {what}: it turns round within {TurnWithinSec} s of touching it ({Secs(turnsRight)}; at the wall behind: {Secs(turnsLeft)})");
            Expect(past <= slack && pastLeft <= 0.5f, $"patrol at {what}: it never passes it ({Mm(past)} m past it at most)");
            Expect(still <= StillAtMostSec, $"patrol at {what}: it is never stuck — never under a tenth of its speed for more than {StillAtMostSec} s (longest {still:0.000} s)");
            Expect(Mathf.Abs(gull.PatrolHeightY - lane) < 0.01f && Mathf.Abs(gull.GlobalPosition.Y - lane) < M(0.5f),
                $"patrol at {what}: it keeps its height ({Mm(gull.GlobalPosition.Y - lane)} m off)");
            await Strike(field != null ? new Node[] { stage, field } : new Node[] { stage });
        }
    }

    /// <summary>Past its patrol reach with a wall on its way home, a gull is not stuck against the wall:
    /// it turns there as anywhere. (Told "home" for as long as it is past its reach, it would fly into
    /// the wall again every other tick.)</summary>
    private async Task ProbePastItsReach()
    {
        float cruise = Cruise(1), lane = FloorY - M(5f), reach = M(Nums.Flight.PatrolReachM);
        // A stage of its own, wider than its reach: spawned at x = 4 m it is put down again past a wall
        // that stands between it and its reach's end.
        _pad = null;
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        _stage = stage;
        float wall = M(4f) + reach + M(6f);
        Box(stage, new Rect2(0f, FloorY, wall + M(40f), M(3f)));
        Box(stage, new Rect2(wall, FloorY - M(14f), M(1f), M(14f)));
        Box(stage, new Rect2(wall + M(30f), FloorY - M(14f), M(1f), M(14f)));
        await Ticks(2);
        SeagullFoe gull = Gull(new Vector2(M(4f), lane), 1, heading: 1f);
        await Ticks(3);                                                // its spawn is taken: x = 4 m
        gull.GlobalPosition = new Vector2(wall + M(1f) + M(12f), lane);   // 12 m past the wall, past its reach
        float r = gull.HitRadius, face = wall + M(1f);
        List<Step> log = await Fly(gull, 14f);
        Expect(log.All(s => s.At.X - M(4f) > reach), $"past its reach: premise — the whole time it is more than {Nums.Flight.PatrolReachM} m from where it was spawned, the wall on its way home");
        List<float> turns = TurnTimes(log, cruise, p => p.X - r <= face + 1f, away: 1f);
        float still = LongestStill(log, cruise);
        Expect(turns.Count >= 1 && turns.All(t => t <= TurnWithinSec) && still <= StillAtMostSec,
            $"past its reach: at the wall on its way home it turns round and flies on, never stuck (turns: {Secs(turns)}; longest still {still:0.000} s)");
        await Strike(stage);
    }

    /// <summary>Held under an overhang built of 1 m blocks (map ground is laid a tile at a time), its
    /// own height above it, a gull flies along the underside to its end and climbs out: the joints
    /// between blocks are not obstacles.</summary>
    private async Task ProbeUnderAnOverhang()
    {
        float cruise = Cruise(1), lane = FloorY - M(9f), under = FloorY - M(6f);
        Node2D stage = Stage();
        for (int i = 0; i < 20; i++) Box(stage, new Rect2(M(30f + i), under - M(6f), M(1f), M(6f)));   // x 30–50 m, its underside 6 m up
        await Ticks(2);
        SeagullFoe gull = Gull(new Vector2(M(60f), lane), 1, heading: 1f);
        await Ticks(3);                                              // its height is taken: 9 m up
        gull.GlobalPosition = new Vector2(M(38f), under + M(2f));    // put under the overhang
        float r = gull.HitRadius, half = HalfHeight(gull);
        List<Step> log = await Fly(gull, 6f);
        int pressed = log.Count(s => s.At.X < M(50f) && s.At.Y - half < under + 2f);
        int outAt = log.FindIndex(s => s.At.X - r > M(50f));
        bool back = log.Take(outAt < 0 ? log.Count : outAt).Any(s => s.Vel.X < 0f);
        Expect(pressed >= TicksFor(1f), $"under an overhang: premise — it flew pressed to the underside for a second or more ({pressed * Tick:0.00} s)");
        Expect(outAt >= 0 && !back, $"under an overhang: it flies along the underside to its end, never turned by a joint between blocks (out: {(outAt < 0 ? "never" : (outAt * Tick).ToString("0.00") + " s")}, turned back: {back})");
        Expect(outAt >= 0 && log.Skip(outAt).Any(s => Mathf.Abs(s.At.Y - lane) < M(0.25f)), "under an overhang: past its end it climbs to its own height");
        float still = LongestStill(log, cruise);
        Expect(still <= StillAtMostSec, $"under an overhang: it is never stuck (longest still {still:0.000} s)");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- turning round: the chase

    /// <summary>A level-3 gull chasing a player who stands behind a wall: at the wall it turns round,
    /// flies the other way for its file's time, comes back, and is never stuck against it.</summary>
    private async Task ProbeChaseTurns()
    {
        const int level = 3;
        float cruise = Cruise(level), lane = FloorY - M(4f), wall = M(50f), away = Nums.Flight.TurnAwaySec;
        Node2D stage = Stage();
        Box(stage, new Rect2(wall, FloorY - M(14f), M(1f), M(14f)));
        Fighter(wall + M(4f), hurtable: false);
        await Ticks(4);
        SeagullFoe gull = Gull(new Vector2(wall - M(8f), lane), level);
        float r = gull.HitRadius;
        // The premise the probe holds: the gull has the player in mind the whole time (a gull that
        // flies away looks away, and would give them up after three looks).
        bool chasing = true;
        var awayFor = new List<float>();
        int awayTicks = 0;
        List<Step> log = await Fly(gull, 12f, () =>
        {
            gull.Provoke();
            chasing &= gull.Aggroed;
            if (gull.TurnedAway) awayTicks++;
            else if (awayTicks > 0) { awayFor.Add(awayTicks * Tick); awayTicks = 0; }
        });
        List<float> turns = TurnTimes(log, cruise, p => p.X + r >= wall - 1f, away: -1f);
        float still = LongestStill(log, cruise), past = log.Max(s => s.At.X + r - wall), farthest = log.Min(s => s.At.X);
        GD.Print($"  turns    chase at a wall                turned in {Secs(turns)} s; away for {Secs(awayFor)} s; longest still {still:0.000} s; {Mm(wall - r - farthest)} m clear of it at most");
        Expect(chasing, "chase at a wall: premise — it chases the whole 12 s");
        Expect(turns.Count >= 2, $"chase at a wall: premise — it came to the wall twice or more: it came back for the player ({turns.Count})");
        Expect(turns.All(t => t <= TurnWithinSec), $"chase at a wall: it turns round within {TurnWithinSec} s of touching it ({Secs(turns)})");
        Expect(still <= StillAtMostSec, $"chase at a wall: it never presses on it — never under a tenth of its speed for more than {StillAtMostSec} s (longest {still:0.000} s)");
        Expect(past <= 0.5f, $"chase at a wall: it never passes it ({Mm(past)} m)");
        Expect(awayFor.Count >= 2 && awayFor.All(t => Mathf.Abs(t - away) <= 2.5f * Tick),
            $"chase at a wall: turned, it flies the other way {away} s before it steers at the player again ({Secs(awayFor)})");
        Expect(wall - r - farthest >= cruise * away * 0.5f, $"chase at a wall: it flies well clear of the wall ({Mm(wall - r - farthest)} m)");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- a dive

    /// <summary>The first dive of a level-6 gull: the ticks it dived, and its flight from the tick the
    /// dive began, with whether it still dived on each tick.</summary>
    private async Task<(bool Dived, int DiveTicks, List<Step> After, List<bool> Diving)> Dive(SeagullFoe gull, float seconds)
    {
        bool told = await Until(() => { gull.Provoke(); return gull.Telegraphing; }, TicksFor(1f));
        bool dived = told && await Until(() => gull.Dashing, TicksFor(Nums.Skill2.TelegraphSec + 0.5f));
        var diving = new List<bool>();
        List<Step> after = dived ? await Fly(gull, seconds, () => { gull.Provoke(); diving.Add(gull.Dashing); }) : new List<Step>();
        int diveTicks = 1 + diving.TakeWhile(d => d).Count();   // the tick it began, and each tick after it still dived
        return (dived, diveTicks, after, diving);
    }

    /// <summary>A dive into a wall ends at the wall: the gull turns round and climbs back, where it used
    /// to grind on the wall for the rest of the dive.</summary>
    private async Task ProbeDiveAtAWall()
    {
        const int level = 6;
        float cruise = Cruise(level), lane = FloorY - M(6f), wall = M(50f);
        Node2D stage = Stage();
        Box(stage, new Rect2(wall, FloorY - M(14f), M(1f), M(14f)));
        Fighter(wall + M(5f), hurtable: false);
        await Ticks(4);
        SeagullFoe gull = Gull(new Vector2(wall - M(6f), lane), level);
        float r = gull.HitRadius;
        (bool dived, int diveTicks, List<Step> log, List<bool> diving) = await Dive(gull, 5f);
        Expect(dived, "dive at a wall: premise — the gull showed red and dived");
        if (dived)
        {
            int touch = log.FindIndex(s => s.At.X + r >= wall - 1f);
            float whole = Nums.Skill2.DurationSec;
            Expect(touch >= 0 && (touch + 1) * Tick < whole - 0.1f, $"dive at a wall: premise — it reached the wall with dive to spare ({(touch + 1) * Tick:0.000} s of {whole} s)");
            Expect(touch >= 0 && !diving[Mathf.Min(touch + 2, diving.Count - 1)] && diveTicks * Tick < whole - 0.1f,
                $"dive at a wall: the dive ends where the wall stops it ({diveTicks * Tick:0.000} s of its {whole} s)");
            List<float> turns = TurnTimes(log, cruise, p => p.X + r >= wall - 1f, away: -1f);
            Expect(turns.Count >= 1 && turns[0] <= TurnWithinSec, $"dive at a wall: it turns round within {TurnWithinSec} s of touching it ({Secs(turns)})");
            Expect(log.Max(s => s.At.X + r - wall) <= 0.5f, "dive at a wall: it never passes the wall");
            int home = log.FindIndex(touch < 0 ? 0 : touch, s => Mathf.Abs(s.At.Y - lane) < M(0.25f));
            Expect(home >= 0 && (home - touch) * Tick <= 2.5f, $"dive at a wall: it climbs back to its height within 2.5 s ({(home < 0 ? "never" : ((home - touch) * Tick).ToString("0.00") + " s")})");
            float still = LongestStill(log, cruise);
            Expect(still <= StillAtMostSec, $"dive at a wall: it is never stuck (longest still {still:0.000} s)");
            GD.Print($"  dive     at a wall: dived {diveTicks * Tick:0.000} s of {whole} s; turned in {Secs(turns.Take(1))} s; at its height {(home < 0 ? "never" : ((home - touch) * Tick).ToString("0.00") + " s")} after the touch; longest still {still:0.000} s");
        }
        await Strike(stage);
    }

    /// <summary>A dive at a player on level ground: through a one-way ledge on its way, its blow lands,
    /// and it ends on the ground it touches — the gull flies on the way it was going and climbs back.</summary>
    private async Task ProbeDiveAtTheGround()
    {
        const int level = 6;
        float lane = FloorY - M(6f), ledge = FloorY - M(3f);
        foreach (bool hurtable in new[] { false, true })
        {
            Node2D stage = Stage();
            Box(stage, new Rect2(M(30f), ledge, M(20f), M(0.3f)), oneWay: true);
            CharacterController player = Fighter(M(44f), hurtable);
            await Ticks(4);
            SeagullFoe gull = Gull(new Vector2(M(36f), lane), level);
            float hp = player.CurrentHP, half = HalfHeight(gull);
            (bool dived, int diveTicks, List<Step> log, List<bool> diving) = await Dive(gull, 4f);
            string who = hurtable ? "dive at a player" : "dive at the ground";
            Expect(dived, $"{who}: premise — the gull showed red and dived");
            if (!dived) { await Strike(stage); continue; }
            int touch = log.FindIndex(s => s.At.Y + half >= FloorY - 1f);
            if (hurtable)
            {
                float dealt = hp - player.CurrentHP, owed = Nums.Skill2.Damage * FoeStats.ForLevel(level).AtkMult;
                Expect(Mathf.Abs(dealt - owed) < 0.01f, $"{who}: the dive's blow lands whole before it touches the ground ({dealt} of {owed})");
                int home = touch < 0 ? -1 : log.FindIndex(touch, s => Mathf.Abs(s.At.Y - lane) < M(0.25f));
                Expect(home >= 0, $"{who}: it touches the ground and climbs back to its height");
                await Strike(stage);
                continue;
            }
            float whole = Nums.Skill2.DurationSec;
            Expect(touch >= 0 && (touch + 1) * Tick < whole - 0.05f, $"{who}: premise — it reached the ground with dive to spare ({(touch + 1) * Tick:0.000} s of {whole} s)");
            bool through = false;
            for (int i = 0; i < log.Count && i < diving.Count; i++) through |= diving[i] && log[i].At.Y - half > ledge + M(0.3f);
            Expect(through, "dive at the ground: it dives through a one-way ledge on its way");
            Expect(touch >= 0 && !diving[Mathf.Min(touch + 2, diving.Count - 1)] && diveTicks * Tick < whole - 0.05f,
                $"dive at the ground: the dive ends on the ground it touches ({diveTicks * Tick:0.000} s of its {whole} s)");
            int rising = touch < 0 ? -1 : log.FindIndex(touch, s => s.Vel.Y < -Cruise(level) * 0.25f);
            Expect(rising >= 0 && (rising - touch) * Tick <= TurnWithinSec, $"dive at the ground: it does not press on the ground — within {TurnWithinSec} s it is climbing ({(rising < 0 ? "never" : ((rising - touch) * Tick).ToString("0.000") + " s")})");
            Expect(touch >= 0 && log.Skip(touch).Take(TicksFor(0.3f)).All(s => s.Vel.X > 0f), "dive at the ground: off level ground it flies on the way it was going");
            int back = touch < 0 ? -1 : log.FindIndex(touch, s => Mathf.Abs(s.At.Y - lane) < M(0.25f));
            GD.Print($"  dive     at the ground: dived {diveTicks * Tick:0.000} s of {whole} s; climbing {(rising < 0 ? "never" : ((rising - touch) * Tick).ToString("0.000") + " s")} after the touch; at its height {(back < 0 ? "never" : ((back - touch) * Tick).ToString("0.00") + " s")} after it");
            Expect(back >= 0 && (back - touch) * Tick <= 2.5f, $"dive at the ground: it climbs back to its height within 2.5 s ({(back < 0 ? "never" : ((back - touch) * Tick).ToString("0.00") + " s")})");
            await Strike(stage);
        }
    }

    // ---------------------------------------------------------------- real arenas

    private async Task<GameManager> Arena(string map, MissionType mission)
    {
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = mission;
        arena.DebugNodeLevel = 1;
        arena.DebugFoeLevel = 1;
        arena.DebugCombatMapPath = map == "" ? "" : ProjectSettings.GlobalizePath(map);   // none: the legacy arena
        arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(arena);
        await Until(() => arena.Spawner != null && arena.Spawner.SpawnGateOpen, TicksFor(3f));
        await Ticks(2);
        CharacterController.LocalPlayer?.SetInvincible("check", true);
        arena.Spawner.Enabled = false;   // nothing but what the check spawns
        return arena;
    }

    /// <summary>A spawner of our own on the arena, dealing from <paramref name="seed"/>.</summary>
    private static FoeSpawner SpawnerOn(GameManager arena, string seed, int crab, int gull)
    {
        var spawner = new FoeSpawner(arena, new DetRandom(seed));
        spawner.SetComposition(crab, gull);
        spawner.OpenSpawnGate();
        return spawner;
    }

    /// <summary>The nest a gull was put by: the nearest nest that serves gulls, its column no farther
    /// across than a gull may start beside it.</summary>
    private static Vector2? NestOf(GameManager arena, SeagullFoe gull)
    {
        Vector2? found = null;
        float reach = SeagullSky.BesideSteps * M(Nums.Spawn.ApartM) + 0.5f;
        foreach (CombatMapSpawnPoint point in arena.EnemySpawnPoints)
        {
            if (point.Foe != null && point.Foe != "gull") continue;
            if (Mathf.Abs(point.Position.X - gull.GlobalPosition.X) > reach) continue;
            if (found == null || point.Position.DistanceTo(gull.GlobalPosition) < found.Value.DistanceTo(gull.GlobalPosition)) found = point.Position;
        }
        return found;
    }

    /// <summary>
    /// What three seeds dealt before the heights changed (recorded at e20c9a5, with the spawner still
    /// drawing a whole number of metres from 3 to 5): each foe's kind and the X of its nest, in order.
    /// The height's draw is still ONE draw of the spawner's own stream, so every later draw is the one
    /// it was.
    /// </summary>
    private static readonly (string Map, string Seed, int Crab, int Gull, string[] Dealt)[] PinnedDeals =
    {
        (VkMap, "gulls-pin", 60, 40, new[]
        {
            "C2112", "C2112", "C1216", "G768", "C3936", "G768", "G768", "C2112", "C2112", "C3936", "G768", "C2112",
            "C3936", "G768", "C3936", "C3936", "C2112", "G3840", "C3936", "C1216", "C2112", "G3840", "C3936", "C1216",
        }),
        (OpenMap, "gulls-pin-2", 50, 50, new[]
        {
            "C1728", "C3520", "G4928", "G4416", "G2240", "G1728", "C4928", "C4416", "C1728", "G3520", "G1728", "C4928",
            "C1728", "C4928", "C2240", "G1728", "C2240", "G2240", "G2240", "C1728", "C1728", "G2240", "G4416", "C4928",
        }),
        (HillMap, "gulls-pin-3", 35, 65, new[]
        {
            "G448", "G3136", "G448", "G448", "C832", "G448", "G3136", "G448", "G3136", "G448", "C832", "G3136",
            "G448", "C832", "C832", "C832", "C2752", "G3136", "G3136", "C2752", "C2752", "C832", "C832", "G3136",
        }),
    };

    /// <summary>Three shipped maps: the stream's pin; six gulls fielded by the spawner, in free air, on
    /// the map, in their nests' bands, at three or more heights; then a flight on a sealed map and the
    /// wall of a map that walls itself.</summary>
    private async Task ProbeArenas()
    {
        SeagullSpawn n = Nums.Spawn;
        float cruise = Cruise(1);
        foreach ((string map, string seed, int crab, int gullWeight, string[] pinned) in PinnedDeals)
        {
            string name = map.GetFile().GetBaseName();
            GameManager arena = await Arena(map, MissionType.Collection);
            Vector2 size = arena.AuthoredMapSize;

            // 1. The stream is in step.
            FoeSpawner spawner = SpawnerOn(arena, seed, crab, gullWeight);
            var dealt = new List<string>();
            for (int i = 0; i < 24; i++)
            {
                BaseFoe foe = spawner.SpawnOne(1);
                if (foe == null) { dealt.Add("none"); continue; }
                dealt.Add((foe is SeagullFoe ? "G" : foe is CrabFoe ? "C" : "?") + Mathf.RoundToInt(foe.GlobalPosition.X));
                foe.QueueFree();
            }
            Expect(dealt.SequenceEqual(pinned),
                $"stream ({name}): the seed '{seed}' still deals the same kinds at the same nests as before the heights changed — dealt\n      \"" +
                string.Join("\", \"", dealt) + "\"");
            await Ticks(3);

            // 2. Six gulls from the arena's own spawner, in one frame.
            var gulls = new List<SeagullFoe>();
            for (int i = 0; i < 6; i++) gulls.Add(arena.Spawner.SpawnSeagull(1));
            Expect(gulls.All(g => g != null), $"arena ({name}): premise — the arena's own spawner fields six gulls");
            gulls.RemoveAll(g => g == null);
            var heights = new List<float>();
            bool free = true, onMap = true, inBand = true;
            string off = "";
            foreach (SeagullFoe gull in gulls)
            {
                Vector2 at = gull.GlobalPosition;
                free &= InFreeAir(gull);
                onMap &= at.X - gull.HitRadius >= 0f && at.X + gull.HitRadius <= size.X && at.Y >= 0f && at.Y <= size.Y;
                heights.Add(-at.Y / Units.PixelsPerMeter);
                if (NestOf(arena, gull) is not Vector2 nest) { inBand = false; off = $"a gull at {Mm(at.X)}, {Mm(at.Y)} m is over no nest"; continue; }
                float up = (nest.Y - at.Y) / Units.PixelsPerMeter;
                if (up > n.MaxHeightM + 0.001f || up < -(n.MaxHeightM - n.MinHeightM)) { inBand = false; off = $"a gull is {up:0.00} m over its nest"; }
            }
            var sorted = heights.OrderBy(h => h).ToList();
            int different = 1;
            for (int i = 1; i < sorted.Count; i++) if (sorted[i] - sorted[i - 1] >= 0.25f) different++;
            int sure = Sure(n);
            float third = Mathf.Min(n.ApartM, (n.MaxHeightM - n.MinHeightM) / 4f);
            string list = string.Join(", ", gulls.Select(g => $"{Mm(g.GlobalPosition.X)}:{(NestOf(arena, g) is Vector2 under ? Mm(under.Y - g.GlobalPosition.Y) : "?")}"));
            GD.Print($"  gulls    {name,-22} x:height over nest (m) — {list}");
            Expect(Overlapping(gulls, M(n.ApartM), sameWayOnly: false) == 0, $"arena ({name}): no gull is fielded over another ({Overlapping(gulls, M(n.ApartM), sameWayOnly: false)} pairs are)");
            Expect(free, $"arena ({name}): every gull is fielded in free air, inside no ground");
            Expect(onMap, $"arena ({name}): every gull is fielded on the map");
            Expect(inBand, $"arena ({name}): every gull is fielded in the band of a nest of its kind — {off}");
            Expect(different >= 3, $"arena ({name}): six gulls fly at three or more heights ({different} that differ by 0.25 m or more)");
            Expect(NearestTwo(heights, sure) >= n.ApartM - 0.01f && NearestTwo(heights, 3) >= third - 0.01f,
                $"arena ({name}): the first {sure} are {n.ApartM} m apart in height or more, the first three {third} m (nearest {NearestTwo(heights, sure):0.00} and {NearestTwo(heights, 3):0.00} m)");

            // 3. They fly: on the map, never stuck.
            if (map == VkMap)
            {
                var logs = new List<List<Step>>();
                var before = gulls.Select(g => g.GlobalPosition).ToList();
                foreach (SeagullFoe _ in gulls) logs.Add(new List<Step>());
                float r = gulls[0].HitRadius;
                for (int t = 0; t < TicksFor(14f); t++)
                {
                    await Ticks(1);
                    for (int i = 0; i < gulls.Count; i++)
                    {
                        if (!Alive(gulls[i])) continue;
                        Vector2 now = gulls[i].GlobalPosition;
                        logs[i].Add(new Step(now, (now - before[i]) / Tick, (gulls[i].FeedbackState & FeedbackState.Submerged) != 0));
                        before[i] = now;
                    }
                }
                float still = logs.Max(log => LongestStill(log, cruise));
                float outside = logs.Max(log => log.Max(s => Mathf.Max(-(s.At.X - r), s.At.X + r - size.X)));
                int turns = logs.Sum(log => Enumerable.Range(1, log.Count - 1).Count(i => log[i].Vel.X * log[i - 1].Vel.X < 0f));
                Expect(turns >= 3, $"arena ({name}): premise — in 14 s the six gulls turned round three times or more ({turns})");
                Expect(still <= StillAtMostSec, $"arena ({name}): in 14 s no gull is stuck — none under a tenth of its speed for more than {StillAtMostSec} s outside a soft volume (longest {still:0.000} s)");
                Expect(outside <= 0.5f, $"arena ({name}): on a sealed map no gull's body leaves the map ({Mm(outside)} m past its edge at most)");
            }
            foreach (SeagullFoe gull in gulls) if (Alive(gull)) gull.QueueFree();
            await Ticks(3);

            // 4. A map walled by its own ground (the older maps: three columns of ground at each side):
            // a gull flown at the east wall turns there.
            if (map == OpenMap)
            {
                float lane = 0f, face = 0f;
                PhysicsDirectSpaceState2D space = GetWorld2D().DirectSpaceState;
                for (float y = M(4f); y < size.Y && face == 0f; y += M(1f))   // the highest lane with 12 m of free air before the wall
                {
                    var air = new PhysicsShapeQueryParameters2D { Shape = new RectangleShape2D { Size = new Vector2(M(12f), M(1.5f)) }, Transform = new Transform2D(0f, new Vector2(size.X - M(12f), y)), CollisionMask = Ground };
                    if (space.IntersectShape(air, 1).Count > 0) continue;
                    Godot.Collections.Dictionary hit = space.IntersectRay(PhysicsRayQueryParameters2D.Create(new Vector2(size.X - M(12f), y), new Vector2(size.X + M(2f), y), Ground));
                    if (hit.Count > 0) { lane = y; face = hit["position"].AsVector2().X; }
                }
                Expect(face > 0f, $"arena ({name}): premise — the map's east side is walled by its own ground, with free air before it");
                if (face > 0f)
                {
                    SeagullFoe gull = Gull(new Vector2(face - M(8f), lane), 1, heading: 1f, parent: arena.Entities);
                    float r = gull.HitRadius;
                    List<Step> log = await Fly(gull, 6f);
                    List<float> turns = TurnTimes(log, cruise, p => p.X + r >= face - 1f, away: -1f);
                    float past = log.Max(s => s.At.X + r - face), still = LongestStill(log, cruise);
                    Expect(turns.Count >= 1 && turns.All(t => t <= TurnWithinSec) && past <= 0.5f && still <= StillAtMostSec,
                        $"arena ({name}): at the map's own east wall ({Mm(size.X - face)} m in), {Mm(lane)} m down, a gull turns round, never past it, never stuck (turns: {Secs(turns)}; {Mm(past)} m past; longest still {still:0.000} s)");
                    gull.QueueFree();
                }
            }
            arena.QueueFree();
            await Ticks(4);
        }
    }

    /// <summary>The legacy arena (what a fight gets when no shipped map suits it): its gulls come from
    /// its ground, 3–8 m over it, in free air, at heights of their own, and fly without getting stuck.</summary>
    private async Task ProbeLegacyArena()
    {
        SeagullSpawn n = Nums.Spawn;
        float cruise = Cruise(1);
        GameManager arena = await Arena("", MissionType.Collection);
        Expect(!arena.UsesAuthoredMap, "legacy arena: premise — a debug arena with no map named is the legacy arena");
        var gulls = new List<SeagullFoe>();
        for (int i = 0; i < 6; i++) gulls.Add(arena.Spawner.SpawnSeagull(1));
        Expect(gulls.All(g => g != null), "legacy arena: premise — its spawner fields six gulls");
        gulls.RemoveAll(g => g == null);
        List<float> ups = gulls.Select(g => (ArenaBuilder.GroundTopY - g.GlobalPosition.Y) / Units.PixelsPerMeter).ToList();
        string list = string.Join(", ", ups.Select(u => u.ToString("0.00")));
        GD.Print($"  gulls    the legacy arena       height over its ground (m) — {list}");
        Expect(ups.All(u => u >= n.MinHeightM - 0.001f && u <= n.MaxHeightM + 0.001f) && gulls.All(InFreeAir),
            $"legacy arena: six gulls fly {n.MinHeightM}–{n.MaxHeightM} m over its ground, in free air ({list})");
        int sure = Sure(n);
        float third = Mathf.Min(n.ApartM, (n.MaxHeightM - n.MinHeightM) / 4f);
        Expect(NearestTwo(ups, sure) >= n.ApartM - 0.01f && NearestTwo(ups, 3) >= third - 0.01f && NearestTwo(ups, 6) > 0.05f,
            $"legacy arena: the first {sure} are {n.ApartM} m apart or more, the first three {third} m, and no two of the six share a height (nearest {NearestTwo(ups, sure):0.00}, {NearestTwo(ups, 3):0.00} and {NearestTwo(ups, 6):0.00} m)");
        var logs = gulls.Select(_ => new List<Step>()).ToList();
        var before = gulls.Select(g => g.GlobalPosition).ToList();
        for (int t = 0; t < TicksFor(10f); t++)
        {
            await Ticks(1);
            for (int i = 0; i < gulls.Count; i++)
            {
                if (!Alive(gulls[i])) continue;
                Vector2 now = gulls[i].GlobalPosition;
                logs[i].Add(new Step(now, (now - before[i]) / Tick, (gulls[i].FeedbackState & FeedbackState.Submerged) != 0));
                before[i] = now;
            }
        }
        float still = logs.Max(log => LongestStill(log, cruise));
        Expect(still <= StillAtMostSec, $"legacy arena: in 10 s no gull is stuck (longest still {still:0.000} s)");
        arena.QueueFree();
        await Ticks(4);
    }

    /// <summary>Every shipped map with a nest for gulls: eight gulls fielded by the arena's spawner in
    /// one frame are in free air, on the map, in the band of a nest, none over another.</summary>
    private async Task ProbeEveryMap()
    {
        SeagullSpawn n = Nums.Spawn;
        string folder = ProjectSettings.GlobalizePath("res://Maps");
        int maps = 0, fielded = 0;
        foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            GameManager arena = await Arena("res://Maps/" + Path.GetFileName(path), MissionType.Collection);
            if (!arena.UsesAuthoredMap || !arena.HasFoeSpawnFor(aerial: true))
            {
                GD.Print($"  gulls    {name,-30} no nest for a gull");
                arena.QueueFree();
                await Ticks(4);
                continue;
            }
            maps++;
            Vector2 size = arena.AuthoredMapSize;
            var problems = new List<string>();
            var ups = new List<float>();
            var flock = new List<SeagullFoe>();
            for (int i = 0; i < 8; i++)
            {
                SeagullFoe gull = arena.Spawner.SpawnSeagull(1);
                if (gull == null) { problems.Add("no gull"); continue; }
                fielded++;
                flock.Add(gull);
                Vector2 at = gull.GlobalPosition;
                if (!InFreeAir(gull)) problems.Add($"inside ground at {Mm(at.X)}, {Mm(at.Y)} m");
                if (at.X - gull.HitRadius < 0f || at.X + gull.HitRadius > size.X || at.Y < 0f || at.Y > size.Y) problems.Add($"off the map at {Mm(at.X)}, {Mm(at.Y)} m");
                if (NestOf(arena, gull) is Vector2 nest)
                {
                    float up = (nest.Y - at.Y) / Units.PixelsPerMeter;
                    ups.Add(up);
                    if (up > n.MaxHeightM + 0.001f || up < -(n.MaxHeightM - n.MinHeightM)) problems.Add($"{up:0.00} m over its nest");
                }
                else problems.Add($"over no nest at {Mm(at.X)}, {Mm(at.Y)} m");
            }
            int over = Overlapping(flock, M(n.ApartM), sameWayOnly: false);
            if (over > 0) problems.Add($"{over} pairs one over the other");
            GD.Print($"  gulls    {name,-30} {string.Join(", ", ups.Select(u => u.ToString("0.0")))}");
            Expect(problems.Count == 0, $"every map ({name}): eight gulls are fielded in free air, on the map, in the band of a nest, none over another — {string.Join("; ", problems)}");
            arena.QueueFree();
            await Ticks(4);
        }
        Expect(maps >= 30 && fielded >= maps * 8, $"every map: premise — thirty shipped maps or more field gulls ({maps} maps, {fielded} gulls)");
    }

    // ---------------------------------------------------------------- pictures

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        string path = Path.Combine(_shots, name + ".png");
        image.SavePng(path);
        GD.Print("  shot     " + path);
    }

    /// <summary>The real arena on Sunset Beach, nothing else spawning: five gulls put over the nest
    /// nearest the player by the game's own rule, a moment after they appear and a few seconds on.</summary>
    private async Task Captures()
    {
        Directory.CreateDirectory(_shots);
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Collection;
        arena.DebugNodeLevel = 1;
        arena.DebugFoeLevel = 1;
        arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(VkMap);
        arena.PreCombatCountdownSeconds = 900f;   // nothing spawns while we compose
        AddChild(arena);
        if (GetNodeOrNull("/root/DebugManager") is CanvasLayer debugLayer) debugLayer.Visible = false;
        else if (GetNodeOrNull("/root/DebugManager") is CanvasItem debug) debug.Visible = false;
        await Frames(20);
        if (arena.GetNodeOrNull("Hud") is CanvasLayer hud) hud.Visible = false;   // no countdown over the pictures
        CharacterController player = CharacterController.LocalPlayer;
        player.SetInvincible("check", true);
        player.ShowDebugRanges = false;
        player.QueueRedraw();

        // The gull nest nearest the player. Sunset Beach's are in the sky, 20 m over the sand, out of
        // her camera's sight from the beach: the pictures are taken by a camera of their own, on the
        // nest's sky, at the game's own zoom.
        Vector2 nest = arena.EnemySpawnPoints.Where(p => p.Foe == null || p.Foe == "gull")
            .OrderBy(p => p.Position.DistanceTo(player.GlobalPosition)).First().Position;
        Vector2 size = arena.AuthoredMapSize, view = Units.ViewSize(GetViewportRect().Size);
        var eye = new Camera2D { Name = "GullEye", Zoom = Units.ViewZoomVector };
        arena.AddChild(eye);
        eye.GlobalPosition = new Vector2(Mathf.Clamp(nest.X + M(6f), view.X * 0.5f, size.X - view.X * 0.5f), Mathf.Clamp(nest.Y + M(4f), view.Y * 0.5f, size.Y - view.Y * 0.5f));
        eye.MakeCurrent();
        await Frames(30);

        var rng = new DetRandom("gulls-shot");
        var gulls = new List<SeagullFoe>();
        for (int i = 0; i < 5; i++)
        {
            SeagullFoe gull = Gull(Vector2.Zero, 1, heading: i % 2 == 0 ? 1f : -1f, parent: arena.Entities);
            gull.GlobalPosition = SeagullSky.Above(arena, nest, rng.NextDouble(), gull);
            gulls.Add(gull);
        }
        GD.Print("  heights  " + string.Join(", ", gulls.Select(g => Mm(nest.Y - g.GlobalPosition.Y))) + " m over the nest; "
            + string.Join(", ", gulls.Select(g => Mm(g.GlobalPosition.Y))) + " m under the map's top");
        await Frames(50);
        await Shot("seagull_heights");
        await Frames(170);
        await Shot("seagull_heights_later");
        arena.QueueFree();
        await Frames(4);
    }
}
