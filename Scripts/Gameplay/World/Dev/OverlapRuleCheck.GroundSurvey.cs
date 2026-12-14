using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// The ground point survey (2026-12-14, the ground point rule: a body is in a soft volume while its ground point is
/// inside the volume's shape): every shipped map (`Maps/*.json`), the realms' (`Maps/Realms`) and the dev maps the checks
/// use (`Maps/Dev`), built through the real loader. For a fighter's 1.5 × 2 m box standing on every floor of the map
/// (every ground top and one-way top where the box fits, every 0.25 m), it compares the old membership (the box touches
/// the volume) with the rule (the ground point is inside), and lists every place where they differ: the volume over the
/// upper body alone ("over": a crown over a head, a cloud over the shoulders) or beside the body at its feet ("side": a
/// volume brushed by the box's edge), with how much floor it covers and how high over the soles the volume begins there.
/// Where something moves, every quarter second of 18 s (a windmill's whole turn). `-- --groundsurvey[=FILE]`.
/// </summary>
public partial class OverlapRuleCheck
{
    private const float SurveyStep = 16f;          // px between two stands along a floor (0.25 m)
    private const float SideBand = 16f;            // px over the soles: a volume reaching this low beside the point is "side"

    private sealed class GroundChange
    {
        public string Map, Volume, Floor, Class, Kind;
        public bool Moves;
        public int Samples, Times;
        public readonly HashSet<int> Xs = new();
        public float LowM = float.MaxValue, HighM = float.MinValue;
        public float X0 = float.MaxValue, X1 = float.MinValue;
    }

    /// <summary>One stand: where the soles are, and what it stands on.</summary>
    private readonly record struct GroundStand(Vector2 Soles, Node2D Floor);

    private async Task<(List<GroundChange> Changes, int Volumes, int InSamples, List<string> Odd)> GroundSurveyMap(string path)
    {
        var changes = new Dictionary<(SoftVolume, string, string), GroundChange>();
        int joints = 0;
        var odd = new List<string>();
        int inSamples = 0;
        MapDocument doc = MapJson.Load(path, out _);
        if (doc?.Layers == null) return (new List<GroundChange>(), 0, 0, odd);
        string map = Path.GetFileNameWithoutExtension(path);
        var world = new Node2D { Name = "groundSurvey" };
        var hazards = new Node2D { Name = "groundSurveyHazards" };
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
        await Ticks(1);

        var volumes = new List<SoftVolume>();
        var floors = new List<StaticBody2D>();
        bool anyMoves = false;
        foreach (Node node in Walk(world))
        {
            if (node is SoftVolume v)
            {
                volumes.Add(v);
                anyMoves |= v.MotionCarry != null;
                foreach (Node child in v.GetChildren())
                    if (child is CollisionShape2D { Shape: SegmentShape2D or ConcavePolygonShape2D } line)
                        odd.Add($"{map}: {Describe(doc, v)} has a {line.Shape.GetType().Name}: a shape with no inside, nobody is ever in it by the rule");
            }
            else if (node is StaticBody2D b && (b.GetCollisionLayerValue(Units.LayerGround) || b.GetCollisionLayerValue(Units.LayerPlatform)))
            {
                floors.Add(b);
                anyMoves |= b is AnimatableBody2D;
            }
        }
        double[] times = anyMoves ? Enumerable.Range(0, 72).Select(i => i * 0.25).ToArray() : new[] { 0.0 };
        PhysicsDirectSpaceState2D space = world.GetWorld2D().DirectSpaceState;
        var probe = new RectangleShape2D { Size = new Vector2(96f - 2f, 128f - 2f) };
        var query = new PhysicsShapeQueryParameters2D { Shape = probe, CollisionMask = 1u << (Units.LayerGround - 1), CollideWithBodies = true, CollideWithAreas = false };
        float inset = GroundPointRule.InsetPx;

        foreach (double t in times)
        {
            if (anyMoves)
            {
                build.Motion.SetTime(t);
                await Ticks(1);   // a body synced to physics shows its pose after a step
            }
            // every stand: a top of ground or of a one-way where the box fits, one per 0.25 m of floor
            var stands = new Dictionary<(int, int), GroundStand>();
            foreach (StaticBody2D floor in floors)
                foreach (Vector2 top in TopPoints(floor))
                {
                    var key = (Mathf.RoundToInt(top.X / SurveyStep), Mathf.RoundToInt(top.Y / 4f));
                    if (stands.ContainsKey(key)) continue;
                    var soles = new Vector2(key.Item1 * SurveyStep, top.Y);
                    query.Transform = new Transform2D(0f, soles + new Vector2(0f, -64f - 0.5f));
                    if (space.IntersectShape(query, 1).Count > 0) continue;       // the box would be in the ground
                    stands[key] = new GroundStand(soles, floor);
                }
            foreach (GroundStand s in stands.Values)
            {
                var box = new Rect2(s.Soles + new Vector2(-48f, -128f), new Vector2(96f, 128f));
                Vector2 point = s.Soles - new Vector2(0f, inset);
                foreach (SoftVolume v in volumes)
                {
                    if (!anyMoves && t > 0.0) continue;
                    if (v.MotionCarry == null && t > 0.0 && !(s.Floor is AnimatableBody2D)) continue;   // still on still: once
                    if (!Bounds(v).Intersects(box)) continue;
                    bool touches = BoxTouches(v, box, out float lowest, out bool side);
                    bool inside = v.Covers(point);
                    if (inside && !touches) odd.Add($"{map}: {Describe(doc, v)} holds the ground point at {point} but its shapes do not touch the box");
                    if (inside) { inSamples++; continue; }
                    if (!touches) continue;
                    // a joint: the point is in another tile of the same stream or medium (the body is in it all the same)
                    if (volumes.Any(w => w != v && SameTuning(v, w) && w.Covers(point))) { joints++; continue; }
                    string cls = side ? "side" : "over";
                    string floorName = s.Floor is CollisionObject2D co && co.GetCollisionLayerValue(Units.LayerGround) ? "ground" : Describe(doc, s.Floor);
                    var key = (v, floorName, cls);
                    if (!changes.TryGetValue(key, out GroundChange c))
                    {
                        changes[key] = c = new GroundChange
                        {
                            Map = map, Volume = Describe(doc, v), Floor = floorName, Class = cls, Kind = v.MediumKind,
                            Moves = v.MotionCarry != null || s.Floor is AnimatableBody2D,
                        };
                    }
                    c.Samples++;
                    c.Xs.Add(Mathf.RoundToInt(s.Soles.X / SurveyStep));
                    float h = (s.Soles.Y - lowest) / Units.PixelsPerMeter;
                    c.LowM = Mathf.Min(c.LowM, h);
                    c.HighM = Mathf.Max(c.HighM, h);
                    c.X0 = Mathf.Min(c.X0, s.Soles.X / Units.PixelsPerMeter);
                    c.X1 = Mathf.Max(c.X1, s.Soles.X / Units.PixelsPerMeter);
                }
            }
        }
        foreach (GroundChange c in changes.Values) c.Times = times.Length;
        if (joints > 0) odd.Add($"{map}: {joints} stand samples at a joint of two tiles of one medium (the point in the next tile: no change)");
        world.QueueFree();
        hazards.QueueFree();
        await Ticks(1);
        return (changes.Values.ToList(), volumes.Count, inSamples, odd);
    }

    /// <summary>Two volumes that do the same to a body (tiles of one sea, one stream).</summary>
    private static bool SameTuning(SoftVolume a, SoftVolume b) =>
        a.MediumKind == b.MediumKind && a.IsMedium == b.IsMedium && a.Swimmable == b.Swimmable && Mathf.IsEqualApprox(a.StagnationIndex, b.StagnationIndex)
        && Mathf.IsEqualApprox(a.SinkSpeed, b.SinkSpeed) && a.Flow == b.Flow && ReferenceEquals(a.MotionCarrier, b.MotionCarrier);

    /// <summary>True if a volume's shapes reach into a box (sampled every 4 px down and 8 px across); the lowest point
    /// they reach there, and whether they reach the box's bottom band beside its middle (a side brush, not a cover).</summary>
    private static bool BoxTouches(SoftVolume v, Rect2 box, out float lowest, out bool side)
    {
        lowest = float.NegativeInfinity;
        side = false;
        bool any = false;
        for (float y = box.End.Y - 1f; y >= box.Position.Y + 1f; y -= 4f)
            for (float x = box.Position.X + 1f; x <= box.End.X - 1f; x += 8f)
            {
                if (!v.Covers(new Vector2(x, y))) continue;
                if (!any) lowest = y;
                any = true;
                if (box.End.Y - y <= SideBand) side = true;
                break;
            }
        return any;
    }

    private async Task GroundSurvey(string file)
    {
        var paths = new List<string>();
        foreach (string dir in new[] { "res://Maps", "res://Maps/Realms", "res://Maps/Dev" })
            paths.AddRange(Directory.GetFiles(ProjectSettings.GlobalizePath(dir), "*.json").OrderBy(f => f, StringComparer.Ordinal));
        var lines = new List<string>();
        int maps = 0, volumes = 0, inSamples = 0;
        var all = new List<GroundChange>();
        var odd = new List<string>();
        foreach (string path in paths)
        {
            (List<GroundChange> found, int v, int ins, List<string> o) = await GroundSurveyMap(path);
            maps++;
            volumes += v;
            inSamples += ins;
            odd.AddRange(o);
            all.AddRange(found);
        }
        string F(float m) => m.ToString("0.00", CultureInfo.InvariantCulture);
        foreach (GroundChange c in all.OrderBy(c => c.Map, StringComparer.Ordinal).ThenBy(c => c.Volume, StringComparer.Ordinal))
        {
            string time = c.Moves ? $"  {c.Samples} samples over {c.Times} moments" : "";
            lines.Add($"GPSURVEY  {c.Map,-28} {c.Class,-4} {c.Kind,-8} {c.Volume}  on {c.Floor}  {F(c.Xs.Count * SurveyStep / Units.PixelsPerMeter)} m of floor " +
                      $"(x {F(c.X0)}..{F(c.X1)} m), it begins {F(c.LowM)}..{F(c.HighM)} m over the soles{time}");
        }
        foreach (string o in odd.Distinct()) lines.Add("GPODD     " + o);
        lines.Add($"GPSURVEY  {maps} maps, {volumes} soft volumes; where a body stands: {all.Count(c => c.Class == "over")} places a volume is over the upper body alone, " +
                  $"{all.Count(c => c.Class == "side")} where it is beside the body at its feet ({all.Where(c => c.Class == "over").Sum(c => c.Xs.Count) * 0.25f:0} m and " +
                  $"{all.Where(c => c.Class == "side").Sum(c => c.Xs.Count) * 0.25f:0} m of floor); {inSamples} stand samples in a volume by the ground point (unchanged)");
        foreach (string line in lines) GD.Print(line);
        if (!string.IsNullOrEmpty(file)) File.WriteAllLines(file, lines);
    }
}
