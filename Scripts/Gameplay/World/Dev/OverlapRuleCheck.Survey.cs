using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// The survey (MapObjects.gdd §7a): every shipped map (`Maps/*.json`), the realms' (`Maps/Realms`) and the dev maps the
/// checks use (`Maps/Dev`), built through the real loader. It lists every place where a body could be under two blocks'
/// rules at once — standing on a one-way inside a soft volume, inside two soft volumes, a moving volume over solid
/// ground — over a whole turn of whatever moves there, and says which block is drawn in front and what the overlap rule
/// does there.
/// </summary>
public partial class OverlapRuleCheck
{
    /// <summary>One block taking part: a one-way body or a soft volume, its owner's name and whether it moves.</summary>
    private sealed class Block
    {
        public Node2D Node;
        public string Name;
        public long Rank;
        public bool Moves;
        public bool IsVolume => Node is SoftVolume;
    }

    /// <summary>A place found by the survey: two blocks, how many times and samples they met, and what the rule says.</summary>
    private sealed class Meeting
    {
        public string Map, What, A, B, Front, Rule;
        public bool Moves;
        public int Samples;
        public float Metres;
        public override string ToString() =>
            $"{Map,-28} {What,-14} {A} × {B}  moves:{(Moves ? "yes" : "no")}  met at {Samples} samples ({Metres:0.0} m)  front: {Front}  rule: {Rule}";
    }

    /// <summary>The survey, as data: the meetings of one map (the check reads it too).</summary>
    private async Task<List<Meeting>> SurveyMap(string path)
    {
        var found = new List<Meeting>();
        MapDocument doc = MapJson.Load(path, out _);
        if (doc?.Layers == null) return found;
        string map = Path.GetFileNameWithoutExtension(path);
        var world = new Node2D { Name = "survey" };
        var hazards = new Node2D { Name = "surveyHazards" };
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards);
        await Ticks(1);

        var blocks = new List<Block>();
        var solids = new List<StaticBody2D>();
        foreach (Node node in Walk(world))
        {
            if (node is SoftVolume v)
                blocks.Add(new Block { Node = v, Name = Describe(doc, v), Rank = v.DrawRank, Moves = v.MotionCarry != null });
            else if (node is StaticBody2D b && b.GetCollisionLayerValue(Units.LayerPlatform))
                blocks.Add(new Block { Node = b, Name = Describe(doc, b), Rank = MapDrawRank.Read(b), Moves = b is AnimatableBody2D });
            else if (node is StaticBody2D g && g.GetCollisionLayerValue(Units.LayerGround)) solids.Add(g);
        }
        bool anyMoves = blocks.Exists(b => b.Moves);
        var meetings = new Dictionary<(Block, Block), Meeting>();
        var metres = new Dictionary<(Block, Block), HashSet<int>>();
        double[] times = anyMoves ? Enumerable.Range(0, 145).Select(i => i * 0.25).ToArray() : new[] { 0.0 };
        foreach (double t in times)
        {
            if (anyMoves)
            {
                build.Motion.SetTime(t);
                await Ticks(1);   // a body synced to physics shows its pose after a step
            }
            foreach (Block p in blocks.Where(b => !b.IsVolume))
            foreach (Block v in blocks.Where(b => b.IsVolume))
            {
                if (!p.Moves && !v.Moves && t > 0.0) continue;
                var volume = (SoftVolume)v.Node;
                foreach (Vector2 top in TopPoints((StaticBody2D)p.Node))
                {
                    bool covers = volume.Covers(top + new Vector2(0f, -4f)) || volume.Covers(top + new Vector2(0f, -64f))
                                  || volume.Covers(top + new Vector2(0f, -124f));
                    if (!covers) continue;
                    Note(meetings, metres, map, "one-way×soft", p, v, top);
                }
            }
            List<Block> volumes = blocks.Where(b => b.IsVolume).ToList();
            for (int i = 0; i < volumes.Count; i++)
            for (int j = i + 1; j < volumes.Count; j++)
            {
                Block a = volumes[i], b = volumes[j];
                if (!a.Moves && !b.Moves && t > 0.0) continue;
                Rect2 ra = Bounds((SoftVolume)a.Node), rb = Bounds((SoftVolume)b.Node);
                if (!ra.Intersects(rb)) continue;
                Rect2 both = ra.Intersection(rb);
                for (float x = both.Position.X + 8f; x < both.End.X; x += 16f)
                for (float y = both.Position.Y + 8f; y < both.End.Y; y += 16f)
                {
                    var p = new Vector2(x, y);
                    if (((SoftVolume)a.Node).Covers(p) && ((SoftVolume)b.Node).Covers(p)) Note(meetings, metres, map, "soft×soft", a, b, p);
                }
            }
            // a moving volume over solid ground (solids take no part: listed so the list is whole)
            PhysicsDirectSpaceState2D space = world.GetWorld2D().DirectSpaceState;
            foreach (Block v in blocks.Where(b => b.IsVolume && b.Moves))
            {
                Rect2 r = Bounds((SoftVolume)v.Node);
                for (float x = r.Position.X + 16f; x < r.End.X; x += 32f)
                for (float y = r.Position.Y + 16f; y < r.End.Y; y += 32f)
                {
                    var p = new Vector2(x, y);
                    if (!((SoftVolume)v.Node).Covers(p)) continue;
                    var query = new PhysicsPointQueryParameters2D { Position = p, CollisionMask = 1u << (Units.LayerGround - 1), CollideWithBodies = true };
                    foreach (Godot.Collections.Dictionary hit in space.IntersectPoint(query, 4))
                    {
                        if (hit["collider"].AsGodotObject() is not StaticBody2D g || g is AnimatableBody2D) continue;
                        var solid = new Block { Node = g, Name = Describe(doc, g), Rank = MapDrawRank.None };
                        Note(meetings, metres, map, "moving soft×solid", v, solid, p, key: (v, blocks[0]));
                    }
                }
            }
        }
        foreach (((Block A, Block B) key, Meeting m) in meetings)
        {
            m.Metres = metres[key].Count * 8f / Units.PixelsPerMeter;
            found.Add(m);
        }
        world.QueueFree();
        hazards.QueueFree();
        await Ticks(1);
        return found;
    }

    private static void Note(Dictionary<(Block, Block), Meeting> meetings, Dictionary<(Block, Block), HashSet<int>> metres,
        string map, string what, Block a, Block b, Vector2 at, (Block, Block)? key = null)
    {
        (Block, Block) k = key ?? (a, b);
        if (!meetings.TryGetValue(k, out Meeting m))
        {
            string front, rule;
            if (what == "moving soft×solid") { front = "-"; rule = "none: a solid takes no part"; }
            else if (what == "soft×soft") { front = FrontOf(a, b); rule = "none: two volumes add up, as by design"; }
            else
            {
                front = FrontOf(a, b);
                rule = a.Rank < 0 || b.Rank < 0 ? "none: a block nothing draws takes no part"
                     : a.Rank == b.Rank ? "none: one picture (a tie)"
                     : b.Rank > a.Rank ? "the one-way is left out for a body in the volume"
                     : "the volume is left out for a body standing on the one-way";
            }
            m = new Meeting { Map = map, What = what, A = a.Name, B = b.Name, Front = front, Rule = rule, Moves = a.Moves || b.Moves };
            meetings[k] = m;
            metres[k] = new HashSet<int>();
        }
        m.Samples++;
        metres[k].Add(Mathf.RoundToInt(at.X / 8f) * 100003 + Mathf.RoundToInt(at.Y / 8f));
    }

    private static string FrontOf(Block a, Block b) =>
        a.Rank < 0 || b.Rank < 0 ? "unknown (no rank)" : a.Rank == b.Rank ? "tie" : a.Rank > b.Rank ? "first" : "second";

    /// <summary>Points every 8 px along the tops of a one-way body's shapes, in the world.</summary>
    private static IEnumerable<Vector2> TopPoints(StaticBody2D body)
    {
        foreach (Node child in body.GetChildren())
        {
            if (child is not CollisionShape2D { Disabled: false } node || node.Shape == null) continue;
            Transform2D xf = node.GlobalTransform;
            var edges = new List<(Vector2, Vector2)>();
            switch (node.Shape)
            {
                case SegmentShape2D seg: edges.Add((xf * seg.A, xf * seg.B)); break;
                case RectangleShape2D rect:
                {
                    Vector2 h = rect.Size * 0.5f;
                    edges.Add((xf * new Vector2(-h.X, -h.Y), xf * new Vector2(h.X, -h.Y)));
                    break;
                }
                case ConvexPolygonShape2D poly when poly.Points.Length >= 3:
                {
                    Vector2[] pts = poly.Points.Select(p => xf * p).ToArray();
                    Vector2 c = pts.Aggregate(Vector2.Zero, (s, p) => s + p) / pts.Length;
                    for (int i = 0; i < pts.Length; i++)
                    {
                        Vector2 a = pts[i], b = pts[(i + 1) % pts.Length];
                        Vector2 n = new Vector2(b.Y - a.Y, a.X - b.X).Normalized();
                        if (n.Dot((a + b) * 0.5f - c) < 0f) n = -n;
                        if (n.Y < -0.3f) edges.Add((a, b));
                    }
                    break;
                }
                default:
                {
                    Rect2 r = node.Shape.GetRect();
                    edges.Add((xf * r.Position, xf * new Vector2(r.End.X, r.Position.Y)));
                    break;
                }
            }
            foreach ((Vector2 a, Vector2 b) in edges)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(a.DistanceTo(b) / 8f));
                for (int i = 0; i <= steps; i++) yield return a.Lerp(b, i / (float)steps);
            }
        }
    }

    /// <summary>A volume's box in the world, from its shapes.</summary>
    private static Rect2 Bounds(SoftVolume volume)
    {
        Rect2? box = null;
        foreach (Node child in volume.GetChildren())
        {
            if (child is not CollisionShape2D { Disabled: false } node || node.Shape == null) continue;
            Rect2 r = node.Shape.GetRect();
            foreach (Vector2 corner in new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) })
            {
                Vector2 w = node.GlobalTransform * corner;
                box = box == null ? new Rect2(w, Vector2.Zero) : box.Value.Expand(w);
            }
        }
        return box ?? new Rect2(volume.GlobalPosition, Vector2.Zero);
    }

    /// <summary>"o7 vk.palm (piece 0)", "tile 41 softvolume.bush", or the node's name for a block the map did not rank.</summary>
    private static string Describe(MapDocument doc, Node node)
    {
        long rank = MapDrawRank.Read(node);
        string owner = node.HasMeta(MapObjectPhysics.ObjectMeta) ? node.GetMeta(MapObjectPhysics.ObjectMeta).AsString() : null;
        string tags = node.HasMeta("map_tags") ? "[" + node.GetMeta("map_tags").AsString() + "]" : "";
        if (rank < 0) return (owner ?? node.Name.ToString()) + tags + " (unranked)";
        int layer = (int)((rank >> 34) & 255), stretch = (int)((rank >> 32) & 3), item = (int)((rank >> 12) & 0xFFFFF), piece = (int)(rank & 0xFFF);
        int z = (int)((rank >> 42) & 63) - 32;
        MapLayerData l = layer < doc.Layers.Count ? doc.Layers[layer] : null;
        string where = $"{l?.Name ?? "?"}#{item}" + (piece > 0 ? $".{piece}" : "") + (z != 0 ? $" z{z}" : "");
        if (stretch == MapDrawRank.StretchTiles)
        {
            string id = l?.Tiles != null && item < l.Tiles.Count ? l.Tiles[item]?.DefId : "?";
            return $"tile {id} @{where}";
        }
        string kind = l?.Objects != null && item < l.Objects.Count ? l.Objects[item]?.Kind : "?";
        return $"{owner ?? "?"} {kind}{tags} @{where}";
    }

    private async Task Survey()
    {
        var files = new List<string>();
        foreach (string dir in new[] { "res://Maps", "res://Maps/Realms", "res://Maps/Dev" })
            files.AddRange(Directory.GetFiles(ProjectSettings.GlobalizePath(dir), "*.json").OrderBy(f => f, StringComparer.Ordinal));
        int maps = 0;
        var all = new List<Meeting>();
        foreach (string path in files)
        {
            List<Meeting> found = await SurveyMap(path);
            maps++;
            all.AddRange(found);
            foreach (Meeting m in found) GD.Print("SURVEY  " + m);
        }
        GD.Print($"SURVEY  {maps} maps; {all.Count} meetings: " +
                 $"{all.Count(m => m.What == "one-way×soft")} one-way×soft ({all.Count(m => m.What == "one-way×soft" && m.Rule.StartsWith("the "))} the rule acts on), " +
                 $"{all.Count(m => m.What == "soft×soft")} soft×soft, {all.Count(m => m.What == "moving soft×solid")} moving soft×solid");
    }
}
