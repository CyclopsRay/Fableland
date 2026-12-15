namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Run;

/// <summary>
/// Headless check of 望月楼's crossing between roofs (`Docs/WulinMaps.gdd`, `Docs/WulinMaps/README.md`):
/// <code>Godot --headless --path . res://Scenes/MapCreation/WangyueCrossingCheck.tscn</code>
/// The map is built as a run builds it. Its two facing tops are found among the built one-way lines
/// between <see cref="BandLow"/> and <see cref="BandHigh"/> m: the west one whose river end is nearest
/// the player's spawn (the arch's crown), and the east one whose river end is. Every base kit, under
/// Wulin's law (Qinggong: one more jump, each 0.75 as high), stands on one of them, runs at the river
/// with the run held and jumps, in both directions, for a spread of take-off points (before the end and
/// in the coyote grace past it) and second presses:
/// 1. <b>Two presses cross</b>: some timing lands the body on the far bank at <see cref="FarTop"/> m or higher.
/// 2. <b>One press does not</b>: no take-off lands it there with a single press; it comes down on the arch,
///    in the water, on a low roof or back on its own bank.
/// 3. <b>Nor from higher up</b>: from every top above the facing one, a body that runs off its river end and
///    spends its one press at any moment of the fall (the air jump Qinggong leaves after the grace) does not
///    land on the far bank's tops either: the descent carries it on, so a high roof can bypass the second jump
///    (`fableland-maps`, v0.22.15, 望月楼 study).
/// The first landing after the take-off is what counts. Exits 0 when everything holds.
/// </summary>
public partial class WangyueCrossingCheck : Node2D
{
    private const string MapId = "bm_wangyue_lou";
    private const int Speed = 8;
    private const float BandLow = 12f, BandHigh = 18f;   // the height band the two facing tops are found in, m
    private const float FarTop = 9f;                     // a far-bank landing at or above this is a crossing, m
    private static readonly string[] Kits = { "Pomegraknight", "Pixolotl", "Cleopastar", "PumpKing", "SifuPangda" };
    private static readonly float[] TakeOffs = { -1.5f, -1f, -0.5f, 0f, 0.4f, 0.8f, 1.2f };   // m past the top's end
    private static readonly int[] Seconds = { 18, 22, 26, 30, 34, 38, 42, 46, 50, 54, 58, 62 }; // ticks after the first
    private static readonly int[] Falls = Enumerable.Range(0, 34).Select(i => i * 2).ToArray();       // ticks off the top before the press

    private readonly VirtualPad _pad = new();
    private Node2D _world;
    private float _groundY;
    private int _failures;
    private Action _onTick;

    private readonly record struct Top(float X0, float X1, float H);

    public override async void _Ready()
    {
        try
        {
            InputDefaults.Ensure();
            Engine.PhysicsTicksPerSecond = 60 * Speed;
            Engine.TimeScale = Speed;
            string path = ProjectSettings.GlobalizePath($"res://Maps/{MapId}.json");
            var doc = CombatMapCatalog.LoadDocument(path);
            var play = RuleResolver.ForPlay(doc, new DetRandom($"crossing:{MapId}"), out _, nodeLevel: 3);
            _world = new Node2D { Name = "World" };
            var hazards = new Node2D { Name = "Hazards" };
            AddChild(_world);
            AddChild(hazards);
            var build = CombatMapRuntime.Build(play, _world, hazards, new MapFight(3, new DetRandom($"crossing:{MapId}:fight")));
            _groundY = WalkingLine(path);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            float middle = build.CharacterSpawns[0].X / Units.PixelsPerMeter;
            List<Top> tops = OneWayTops();
            var band = tops.Where(t => t.H >= BandLow && t.H <= BandHigh).ToList();
            var west = band.Where(t => t.X1 < middle).OrderByDescending(t => t.X1).FirstOrDefault();
            var east = band.Where(t => t.X0 > middle).OrderBy(t => t.X0).FirstOrDefault();
            if (!Expect(west.X1 > 0f && east.X0 > 0f, $"two facing tops between {BandLow} and {BandHigh} m on either side of {middle:0.#} m"))
            {
                Finish();
                return;
            }
            GD.Print($"  crossing  west top {west.X0:0.00}..{west.X1:0.00} m at {west.H:0.00} m, east top {east.X0:0.00}..{east.X1:0.00} m at {east.H:0.00} m: " +
                     $"{east.X0 - west.X1:0.00} m apart");

            var higherWest = tops.Where(t => t.X1 < middle && t.H > west.H + 0.5f).ToList();
            var higherEast = tops.Where(t => t.X0 > middle && t.H > east.H + 0.5f).ToList();
            GD.Print($"  crossing  higher tops: {higherWest.Count} west ({string.Join(", ", higherWest.Select(t => $"{t.H:0.0} m"))}), " +
                     $"{higherEast.Count} east ({string.Join(", ", higherEast.Select(t => $"{t.H:0.0} m"))})");
            foreach (string kit in Kits)
            {
                await Direction(kit, west, +1, middle);
                await Direction(kit, east, -1, middle);
                foreach (Top top in higherWest) await FallingPress(kit, top, +1, middle);
                foreach (Top top in higherEast) await FallingPress(kit, top, -1, middle);
            }
            Finish();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }

    private void Finish()
    {
        Engine.PhysicsTicksPerSecond = 60;
        Engine.TimeScale = 1;
        GD.Print(_failures == 0 ? "WangyueCrossingCheck: PASS" : $"WangyueCrossingCheck: FAIL ({_failures})");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    public override void _Process(double delta) => _pad.StepProcess();

    public override void _PhysicsProcess(double delta)
    {
        _pad.StepPhysics();
        _onTick?.Invoke();
    }

    /// <summary>One kit off one top toward the far bank: every single press, then two presses until one crosses.</summary>
    private async Task Direction(string kit, Top from, int dir, float middle)
    {
        string way = dir > 0 ? "west → east" : "east → west";
        float end = dir > 0 ? from.X1 : from.X0;
        bool Far(Vector2 land) => (dir > 0 ? land.X > middle : land.X < middle) && land.Y >= FarTop;

        var singles = new List<string>();
        bool singleCrossed = false;
        foreach (float past in TakeOffs)
        {
            Vector2? land = await Trial(kit, from, dir, end + dir * past, -1);
            singles.Add(land is { } l ? $"{l.X:0.0}/{l.Y:0.0}" : "none");
            if (land is { } at && Far(at))
            {
                singleCrossed = true;
                Expect(false, $"{kit} {way}: one press from {past:+0.0;-0.0;0} m crossed to ({at.X:0.00}, {at.Y:0.00}) m");
            }
        }

        Vector2? crossed = null;
        string how = "";
        foreach (int second in Seconds)
        {
            foreach (float past in TakeOffs)
            {
                Vector2? land = await Trial(kit, from, dir, end + dir * past, second);
                if (land is { } at && Far(at))
                {
                    crossed = at;
                    how = $"take-off {past:+0.0;-0.0;0} m, second press after {second} ticks";
                    break;
                }
            }
            if (crossed != null) break;
        }
        Expect(crossed != null, $"{kit} {way}: no pair of presses crossed (singles landed at {string.Join(" ", singles)})");
        if (crossed is { } c && !singleCrossed)
            GD.Print($"  crossing  {kit,-13} {way}: two presses land at ({c.X:0.00}, {c.Y:0.00}) m ({how}); one press lands at {string.Join(" ", singles)} (x/h m)");
    }

    /// <summary>One kit runs off a higher top's river end and spends its one press after falling a while.</summary>
    private async Task FallingPress(string kit, Top from, int dir, float middle)
    {
        string way = dir > 0 ? "west → east" : "east → west";
        float end = dir > 0 ? from.X1 : from.X0;
        float best = dir > 0 ? float.MinValue : float.MaxValue;
        foreach (int fall in Falls)
        {
            Vector2? land = await Trial(kit, from, dir, end + dir * 30f, -1, fall);
            if (land is not { } at) continue;
            if ((dir > 0 ? at.X > middle : at.X < middle) && at.Y >= FarTop)
                Expect(false, $"{kit} {way}: off the {from.H:0.0} m top, one press after {fall} ticks of falling crossed to ({at.X:0.00}, {at.Y:0.00}) m");
            else if (dir > 0 ? at.X > best : at.X < best) best = at.X;
        }
        GD.Print($"  crossing  {kit,-13} {way}: off the {from.H:0.0} m top ({from.X0:0.0}..{from.X1:0.0} m) with one press in the fall, the farthest landing short of the far tops is at {best:0.0} m");
    }

    /// <summary>A fresh body stands on the top, runs at the river and presses Jump where its feet pass
    /// <paramref name="pressAt"/> (m), and again <paramref name="second"/> ticks later (none when −1).
    /// Returns where its feet first come to rest after leaving the top (x, h in m), or null.</summary>
    private async Task<Vector2?> Trial(string kit, Top from, int dir, float pressAt, int second, int afterFall = -1)
    {
        var body = GD.Load<PackedScene>($"res://Scenes/{kit}.tscn").Instantiate<CharacterController>();
        _pad.ReleaseAll();
        _world.AddChild(body);
        body.UseControls(_pad);
        if (body.GetNodeOrNull<Camera2D>("Camera2D") is Camera2D cam) cam.Enabled = false;
        float startX = dir > 0 ? Mathf.Max(from.X0 + 0.6f, from.X1 - 4f) : Mathf.Min(from.X1 - 0.6f, from.X0 + 4f);
        Vector2 feet = new(Units.Px(startX), _groundY - Units.Px(from.H) - 2f);
        body.GlobalPosition = feet - (body.Feet - body.GlobalPosition);
        body.SetSpawnPoint(body.GlobalPosition);
        ArenaRulesApplier.ApplyToFighter(body, ArenaRules.Build("BM", null, Zone6Role.None));

        int tick = 0, pressed = -1, settled = 0, offTop = -1;
        bool left = false, done = false;
        Vector2? result = null;
        _onTick = () =>
        {
            if (done) return;
            tick++;
            if (tick > 600) { done = true; return; }
            float x = body.Feet.X / Units.PixelsPerMeter;
            float h = (_groundY - body.Feet.Y) / Units.PixelsPerMeter;
            if (pressed < 0)
            {
                // Settle on the top, then run at the river.
                if (body.IsOnFloor()) settled++;
                if (settled < 4) return;
                _pad.Hold(dir > 0 ? ControlAction.MoveRight : ControlAction.MoveLeft);
                if (afterFall >= 0)
                {
                    // Walk off the end, then press once the feet have been off it for afterFall ticks.
                    if (offTop < 0 && !body.IsOnFloor()) offTop = tick;
                    if (offTop >= 0 && tick - offTop >= afterFall)
                    {
                        if (body.IsOnFloor()) { done = true; return; }   // landed before the press: not this trial
                        _pad.Tap(ControlAction.Jump);
                        pressed = tick;
                        left = true;
                    }
                    else if (tick > 400) done = true;
                    return;
                }
                if (dir > 0 ? x >= pressAt : x <= pressAt)
                {
                    _pad.Tap(ControlAction.Jump);
                    pressed = tick;
                }
                else if (tick > 300) done = true;   // never got there
                return;
            }
            if (second >= 0 && tick == pressed + second) _pad.Tap(ControlAction.Jump);
            if (!body.IsOnFloor()) { left = true; return; }
            if (left && tick > pressed + 2)
            {
                result = new Vector2(x, h);
                done = true;
            }
        };
        for (int i = 0; i < 700 && !done; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        _onTick = null;
        _pad.ReleaseAll();
        body.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        return result;
    }

    /// <summary>The built one-way lines, as level-ish runs in metres (x from the map's west edge, h above the walking line).</summary>
    private List<Top> OneWayTops()
    {
        var tops = new List<Top>();
        void Walk(Node node)
        {
            if (node is CollisionShape2D { OneWayCollision: true, Shape: SegmentShape2D seg } shape)
            {
                Vector2 a = shape.GlobalTransform * seg.A, b = shape.GlobalTransform * seg.B;
                float x0 = Mathf.Min(a.X, b.X) / Units.PixelsPerMeter, x1 = Mathf.Max(a.X, b.X) / Units.PixelsPerMeter;
                float h = (_groundY - Mathf.Min(a.Y, b.Y)) / Units.PixelsPerMeter;
                if (x1 - x0 > 0.2f) tops.Add(new Top(x0, x1, h));
            }
            foreach (Node child in node.GetChildren()) Walk(child);
        }
        Walk(_world);
        // A polyline is built a segment at a time: join the runs that meet, so a top's end is its line's end.
        tops.Sort((p, q) => p.X0.CompareTo(q.X0));
        var joined = new List<Top>();
        foreach (Top t in tops)
        {
            int at = joined.FindIndex(j => Mathf.Abs(j.X1 - t.X0) < 0.05f && Mathf.Abs(j.H - t.H) < 1.5f);
            if (at >= 0) joined[at] = new Top(joined[at].X0, t.X1, Mathf.Max(joined[at].H, t.H));
            else joined.Add(t);
        }
        return joined;
    }

    /// <summary>The walking line: the top of the battlefield's ground cells, read from the map file.</summary>
    private static float WalkingLine(string path)
    {
        var root = JsonNode.Parse(System.IO.File.ReadAllText(path))!;
        foreach (JsonNode layer in root["Layers"]!.AsArray())
            if ((string)layer!["Role"] == "battlefield")
                return layer["Tiles"]!.AsArray().Min(t => (int)t!["Y"]) * Units.PixelsPerMeter;
        throw new InvalidOperationException($"{path}: no battlefield layer");
    }

    private bool Expect(bool ok, string what)
    {
        if (!ok)
        {
            _failures++;
            GD.PrintErr($"  FAIL  {what}");
        }
        return ok;
    }
}
