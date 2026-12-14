using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Fableland.Bosses;
using Fableland.MapCreation.Runtime;

/// <summary>
/// The ground point rule's probes (2026-12-14; the owner: "all softvolumn should be like that, only check the ground point
/// rather than any parts of the protagonist"): a body is in a soft volume while its ground point is inside the volume's
/// shape, and not otherwise. On made-up ground, for a fighter (on a pad), a BOSS (BOSS Pomegraknight, its brain asleep,
/// on its own pad) and a crab (held where it is): a volume over the upper body alone, still and moving, does nothing;
/// one that reaches the ground point takes hold, from the side, from above and from below, still and moving; on every
/// tick the body is in the volume exactly when the rule says (its ground point and the volume where the body decided);
/// the crossing cues fire once per crossing.
/// </summary>
public partial class OverlapRuleCheck
{
    private const string BossScene = "res://Scenes/Bosses/BossPomegraknight.tscn";

    /// <summary>A body on made-up ground: its node and the pad that steers it.</summary>
    private sealed class GpBody
    {
        public string Kind;
        public CharacterBody2D Node;
        public VirtualPad Pad;
        public bool OwnPad;            // a pad the check steps (else the BOSS's brain steps it)
        public bool Crab => Node is BaseFoe;
        public Vector2 GroundPoint => Node is CharacterController c ? c.GroundPoint : ((BaseFoe)Node).GroundPoint;
        public bool In(SoftVolume v) => Node is CharacterController c ? c.InSoftVolume(v) : ((BaseFoe)Node).InSoftVolume(v);
        public bool Near(SoftVolume v) => (Node is CharacterController c ? c.SoftVolumesNear : ((BaseFoe)Node).SoftVolumesNear).Contains(v);
        public bool Medium => ((Node is CharacterController c ? c.FeedbackState : ((BaseFoe)Node).FeedbackState) & FeedbackState.Submerged) != 0;

        /// <summary>The body's collision box in the world.</summary>
        public Rect2 Box
        {
            get
            {
                CollisionShape2D shape = GroundPointRule.BoxOf(Node);
                Rect2 r = shape.Shape.GetRect();
                Vector2 a = shape.GlobalTransform * r.Position, b = shape.GlobalTransform * r.End;
                return new Rect2(new Vector2(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y)), (b - a).Abs());
            }
        }
    }

    /// <summary>One tick of a ground point stage: what the rule says (from the ground point and the volume where the body
    /// decided) and what the body did.</summary>
    private struct GpRow
    {
        public bool In, Medium, Predicted, Touch, PointIn, OnFloor;
        public Vector2 Point;
    }

    /// <summary>What a stage measured.</summary>
    private sealed class GpStage
    {
        public string Name;
        public readonly List<GpRow> Rows = new();
        public bool StartedIn;              // in the volume before the stage's first tick
        public int Enters, Exits;           // crossing cues raised for the body
        public int Mismatches => Rows.Count(r => r.In != r.Predicted);
        public int Ins => Transitions(true);
        public int Outs => Transitions(false);
        public int TouchOnly => Rows.Count(r => r.Touch && !r.In);
        public int Flickers
        {
            get
            {
                // a crossing undone within 3 ticks
                var at = new List<int>();
                for (int i = 1; i < Rows.Count; i++) if (Rows[i].In != Rows[i - 1].In) at.Add(i);
                int n = 0;
                for (int k = 1; k < at.Count; k++) if (at[k] - at[k - 1] <= 3) n++;
                return n;
            }
        }

        private int Transitions(bool into)
        {
            int n = 0;
            bool was = StartedIn;
            foreach (GpRow r in Rows)
            {
                if (r.In == into && was != into) n++;
                was = r.In;
            }
            return n;
        }

        public string Summary() =>
            $"{Name}: in {Rows.Count(r => r.In)} of {Rows.Count} ticks, the box touching it out of it {TouchOnly}; crossings in {Ins} out {Outs}; " +
            $"cues enter {Enters} exit {Exits}; off the rule {Mismatches}";
    }

    private async Task<GpBody> GpSpawn(Node2D stage, string kind, Vector2 soles)
    {
        var b = new GpBody { Kind = kind };
        if (kind == "crab")
        {
            var foe = ResourceLoader.Load<PackedScene>(CrabScene).Instantiate<CrabFoe>();
            stage.AddChild(foe);
            foe.GlobalPosition = soles - new Vector2(0f, 44f + 2f);
            b.Node = foe;
        }
        else
        {
            var fighter = ResourceLoader.Load<PackedScene>(kind == "BOSS" ? BossScene : FighterScene).Instantiate<CharacterController>();
            stage.AddChild(fighter);
            fighter.GlobalPosition = soles - new Vector2(0f, 64f + 2f);
            BossBrain brain = fighter.GetChildren().OfType<BossBrain>().FirstOrDefault();
            if (brain != null)
            {
                brain.Sleep();
                b.Pad = brain.Pad;
            }
            else
            {
                b.Pad = new VirtualPad { Facing = 1f };
                b.OwnPad = true;
                _pads.Add(b.Pad);
                fighter.UseControls(b.Pad);
            }
            b.Node = fighter;
        }
        await Ticks(4);
        await Until(() => { Hold(b); return b.Node.IsOnFloor(); }, 120);
        for (int i = 0; i < 10; i++) { Hold(b); await Ticks(1); }
        return b;
    }

    private static void Hold(GpBody b)
    {
        if (b.Crab) ((BaseFoe)b.Node).ApplyTrapped(0.2f);   // held where it is: no walk of its own
    }

    private void GpFree(GpBody b)
    {
        if (b == null) return;
        if (b.OwnPad) _pads.Remove(b.Pad);
        b.Pad?.ReleaseAll();
        b.Node.QueueFree();
    }

    private static SoftVolume GpVolume(Node2D stage, Rect2 r)
    {
        var v = ResourceLoader.Load<PackedScene>(SoftVolumeScene).Instantiate<SoftVolume>();
        v.StagnationIndex = 0.3f;     // a cloud's
        v.GravityIndex = 0.1f;
        v.ConfigureRuntimeCollision(new Shape2D[] { new RectangleShape2D { Size = r.Size } }, new[] { Vector2.Zero });
        v.Position = r.GetCenter();
        stage.AddChild(v);
        return v;
    }

    /// <summary>
    /// Runs a stage: before each tick the body is steered (<paramref name="drive"/>) and the volume put where it is now
    /// (<paramref name="volumeAt"/>); what the rule says for that tick is worked out from the body's ground point and the
    /// volume there (and whether the engine has named the volume near the body); after the tick, what the body did.
    /// </summary>
    private async Task<GpStage> GpRun(string name, GpBody b, SoftVolume v, int ticks, Func<int, Vector2?> volumeAt = null,
        Action<int> drive = null, Func<int, bool> until = null)
    {
        var stage = new GpStage { Name = $"{b.Kind}: {name}" };
        int enters = 0, exits = 0;
        void Heard(Cue c)
        {
            if (c.Owner != CueOwners.World || !ReferenceEquals(c.Source, b.Node)) return;
            if (c.Action == "soft.enter") enters++;
            else if (c.Action == "soft.exit") exits++;
        }
        CueBus.Raised += Heard;
        try
        {
            bool wasIn = b.In(v);
            stage.StartedIn = wasIn;
            float margin = GroundPointRule.EdgeMarginPx;
            for (int i = 0; i < ticks; i++)
            {
                Hold(b);
                drive?.Invoke(i);
                if (volumeAt?.Invoke(i) is Vector2 at) v.GlobalPosition = at;
                Vector2 point = b.GroundPoint;
                bool near = b.Near(v);
                bool pointIn = v.Covers(point), held = v.Holds(point, margin);
                bool predicted = near && (wasIn ? held : pointIn);
                bool touch = TouchesBox(v, b.Box);
                await Ticks(1);
                bool now = b.In(v);
                stage.Rows.Add(new GpRow
                {
                    In = now, Medium = b.Medium, Predicted = predicted, Touch = touch, PointIn = pointIn, OnFloor = b.Node.IsOnFloor(), Point = point,
                });
                wasIn = now;
                if (until != null && until(i)) break;
            }
        }
        finally
        {
            CueBus.Raised -= Heard;
            b.Pad?.ReleaseHolds();
        }
        stage.Enters = enters;
        stage.Exits = exits;
        GD.Print("  ground    " + stage.Summary());
        return stage;
    }

    /// <summary>True if the volume's shapes reach into a box (sampled every 4 px).</summary>
    private static bool TouchesBox(SoftVolume v, Rect2 box)
    {
        for (float y = box.Position.Y + 1f; y < box.End.Y; y += 4f)
            for (float x = box.Position.X + 1f; x < box.End.X; x += 4f)
                if (v.Covers(new Vector2(x, y))) return true;
        return false;
    }

    /// <summary>The rule's lines for one stage: on every tick as the rule says, one cue per crossing, no flicker.</summary>
    private void ExpectByRule(GpStage s)
    {
        Expect(s.Rows.Count > 0 && s.Mismatches == 0,
            $"ground point: {s.Name} — on every tick the body is in the volume exactly while its ground point is ({s.Mismatches} of {s.Rows.Count} ticks off the rule)");
        Expect(s.Enters == s.Ins && s.Exits == s.Outs,
            $"ground point: {s.Name} — one crossing cue per crossing (soft.enter {s.Enters} for {s.Ins} crossings in, soft.exit {s.Exits} for {s.Outs} out)");
        Expect(s.Flickers == 0, $"ground point: {s.Name} — no crossing is undone within 3 ticks ({s.Flickers})");
    }

    private async Task ProbeGroundPoint()
    {
        foreach (string kind in new[] { "fighter", "BOSS", "crab" })
        {
            var stage = new Node2D { Name = "groundPoint_" + kind };
            AddChild(stage);
            float floorY = Units.Px(40f), x = Units.Px(30f);
            AddBody(stage, new Rect2(0f, floorY, Units.Px(120f), Units.Px(4f)), Units.LayerGround, MapDrawRank.None, moving: false);
            await Ticks(3);
            var soles = new Vector2(x, floorY);
            GpBody b = null;
            try
            {
                b = await GpSpawn(stage, kind, soles);
                Expect(b.Node.IsOnFloor(), $"ground point: {kind} — premise: it stands on the floor");
                Vector2 gp = b.GroundPoint;
                Expect(Mathf.Abs(gp.X - b.Box.GetCenter().X) < 0.5f && Mathf.Abs(b.Box.End.Y - gp.Y - GroundPointRule.InsetPx) < 0.5f,
                    $"ground point: {kind} — its ground point is the middle of its box's bottom, {GroundPointRule.InsetPx / Units.PixelsPerMeter:0.00} m up " +
                    $"(at {gp}, the box {b.Box})");
                soles = new Vector2(b.GroundPoint.X, b.GroundPoint.Y + GroundPointRule.InsetPx);
                float h = b.Box.Size.Y;

                // A. a still volume over the upper body alone: nothing
                SoftVolume over = GpVolume(stage, new Rect2(soles.X - Units.Px(1.5f), soles.Y - h - Units.Px(1f), Units.Px(3f), h + Units.Px(1f) - Units.Px(0.3f)));
                GpStage a = await GpRun("a still volume over its upper body (from 0.3 m over its soles up)", b, over, 40);
                ExpectByRule(a);
                Expect(a.Rows.All(r => r.Touch && !r.In && !r.Medium) && a.Enters == 0,
                    $"ground point: {kind} — a volume over the upper body alone does nothing: never in, never in a medium, no cue ({a.Rows.Count(r => r.Touch)} ticks touching its box, {a.Rows.Count(r => r.In)} in)");
                over.QueueFree();
                await Ticks(2);

                // B. a moving volume over the upper body alone, swept across: nothing
                SoftVolume sweep = GpVolume(stage, new Rect2(soles.X - Units.Px(5f), soles.Y - h - Units.Px(1f), Units.Px(2f), h + Units.Px(1f) - Units.Px(0.3f)));
                Vector2 sweepFrom = sweep.GlobalPosition;
                GpStage bs = await GpRun("a volume swept across its upper body", b, sweep, 75, i => sweepFrom + new Vector2(Units.Px(10f) * i / 75f, 0f));
                ExpectByRule(bs);
                Expect(bs.Rows.Count(r => r.Touch) >= 10 && bs.Rows.All(r => !r.In) && bs.Enters == 0,
                    $"ground point: {kind} — a moving volume over the upper body alone does nothing ({bs.Rows.Count(r => r.Touch)} ticks touching its box, {bs.Rows.Count(r => r.In)} in)");
                sweep.QueueFree();
                await Ticks(2);

                // C. from the side, still: the body goes into a volume laid on the floor
                float edge = soles.X + Units.Px(2.5f);
                SoftVolume side = GpVolume(stage, new Rect2(edge, soles.Y - Units.Px(3f), Units.Px(4f), Units.Px(3.5f)));
                await Ticks(2);
                GpStage c = await GpRun("into a still volume from the side", b, side, 150,
                    drive: i =>
                    {
                        if (b.Crab) b.Node.GlobalPosition += new Vector2(3f, 0f);   // carried a step a tick
                        else b.Pad.Hold(ControlAction.MoveRight);
                    },
                    until: i => b.GroundPoint.X > edge + Units.Px(1f));
                ExpectByRule(c);
                int firstIn = c.Rows.FindIndex(r => r.In);
                float entryX = firstIn > 0 ? c.Rows[firstIn].Point.X : float.NaN;
                Expect(firstIn > 0 && c.Rows.Take(firstIn).Count(r => r.Touch) >= 3 && entryX >= edge - 0.5f && entryX <= edge + Units.Px(0.25f),
                    $"ground point: {kind} — from the side it goes in when its ground point crosses the edge, not when its box does " +
                    $"(in at {(entryX - edge) / Units.PixelsPerMeter:0.00} m past the edge, after {c.Rows.Take(Math.Max(firstIn, 0)).Count(r => r.Touch)} ticks of its box touching it)");
                // … and back out of it the same way (the volume moved away under it)
                Vector2 sideAt = side.GlobalPosition;
                GpStage c2 = await GpRun("left behind by the volume moving off it sideways", b, side, 120,
                    i => sideAt + new Vector2(Units.Px(6f) * i / 90f, 0f), until: i => i > 100);
                ExpectByRule(c2);
                Expect(c2.Outs == 1 && c2.Exits == 1, $"ground point: {kind} — a volume moving off it sideways lets it go once, one soft.exit ({c2.Outs} out, {c2.Exits} cues)");
                side.QueueFree();
                await Ticks(2);
                await Settle(b, soles.X, floorY);

                // D. from the side, moving: a volume laid on the floor sweeps over the still body
                soles = new Vector2(b.GroundPoint.X, floorY);
                SoftVolume wave = GpVolume(stage, new Rect2(soles.X + Units.Px(1.5f), soles.Y - Units.Px(3f), Units.Px(3f), Units.Px(3.5f)));
                Vector2 waveFrom = wave.GlobalPosition;
                GpStage d = await GpRun("a volume laid on the floor sweeping over it", b, wave, 110, i => waveFrom - new Vector2(Units.Px(6f) * i / 100f, 0f));
                ExpectByRule(d);
                Expect(d.Ins == 1 && d.Outs == 1 && d.Enters == 1 && d.Exits == 1 && d.TouchOnly >= 10,
                    $"ground point: {kind} — a volume sweeping over its feet takes hold once and lets go once ({d.Ins} in, {d.Outs} out, cues {d.Enters}/{d.Exits}; its box touched out of it {d.TouchOnly} ticks)");
                wave.QueueFree();
                await Ticks(2);
                await Settle(b, soles.X, floorY);

                // E. from above, still: let go over a volume laid on the floor
                soles = new Vector2(b.GroundPoint.X, floorY);
                b.Node.GlobalPosition += new Vector2(0f, -Units.Px(4f));   // over where the volume will be, then the volume
                b.Node.Velocity = Vector2.Zero;
                SoftVolume bed = GpVolume(stage, new Rect2(soles.X - Units.Px(2f), soles.Y - Units.Px(2.5f), Units.Px(4f), Units.Px(3f)));
                GpStage e = await GpRun("let go over a still volume", b, bed, 90);
                ExpectByRule(e);
                int eIn = e.Rows.FindIndex(r => r.In);
                float top = soles.Y - Units.Px(2.5f);
                Expect(eIn > 0 && e.Ins == 1 && e.Enters == 1 && e.Rows[eIn].Point.Y > top - 1f,
                    $"ground point: {kind} — from above it goes in when its ground point passes the top (its point {(eIn > 0 ? (e.Rows[eIn].Point.Y - top) / Units.PixelsPerMeter : float.NaN):0.00} m under it; {e.Ins} in, {e.Enters} cue)");
                bed.QueueFree();
                await Ticks(2);
                await Settle(b, soles.X, floorY);

                // F. from above, moving: a volume rises out of the floor past its feet
                soles = new Vector2(b.GroundPoint.X, floorY);
                SoftVolume rise = GpVolume(stage, new Rect2(soles.X - Units.Px(2f), soles.Y + Units.Px(0.5f), Units.Px(4f), Units.Px(3f)));
                Vector2 riseFrom = rise.GlobalPosition;
                GpStage f = await GpRun("a volume rising out of the floor past its feet", b, rise, 90, i => riseFrom - new Vector2(0f, Units.Px(3f) * Mathf.Min(i, 80) / 80f));
                ExpectByRule(f);
                Expect(f.Ins == 1 && f.Enters == 1 && f.Rows.Last().In, $"ground point: {kind} — a volume rising past its feet takes hold once ({f.Ins} in, {f.Enters} cue)");
                rise.QueueFree();
                await Ticks(2);
                await Settle(b, soles.X, floorY);

                // G. from below, moving: a volume comes down onto it — its head first, then its feet
                soles = new Vector2(b.GroundPoint.X, floorY);
                SoftVolume lid = GpVolume(stage, new Rect2(soles.X - Units.Px(2f), soles.Y - Units.Px(6f), Units.Px(4f), Units.Px(3.5f)));
                Vector2 lidFrom = lid.GlobalPosition;
                GpStage g = await GpRun("a volume coming down onto it", b, lid, 100, i => lidFrom + new Vector2(0f, Units.Px(3f) * Mathf.Min(i, 90) / 90f));
                ExpectByRule(g);
                Expect(g.Ins == 1 && g.Enters == 1 && g.TouchOnly >= 10 && g.Rows.Last().In,
                    $"ground point: {kind} — a volume coming down onto it holds it only once it reaches its feet ({g.TouchOnly} ticks over its head alone, then in: {g.Ins} in, {g.Enters} cue)");
                lid.QueueFree();
                await Ticks(2);
                await Settle(b, soles.X, floorY);

                // I. the edge margin: a volume moved off the body until its ground point is just outside (within
                //    edgeMarginM) and held there — it stays in; a little further — it is out
                soles = new Vector2(b.GroundPoint.X, floorY);
                float margin = GroundPointRule.EdgeMarginPx;
                SoftVolume edgeVol = GpVolume(stage, new Rect2(soles.X - Units.Px(1f), soles.Y - Units.Px(3f), Units.Px(3f), Units.Px(3.5f)));
                await Ticks(3);
                Vector2 edgeFrom = edgeVol.GlobalPosition;
                float pointX = b.GroundPoint.X;
                // its west edge: from 1 m west of the point to margin × 0.6 east of it (the point that far out), held
                // 30 ticks, then to margin × 2 east (out)
                float near1 = Units.Px(1f) + margin * 0.6f, far1 = Units.Px(1f) + margin * 2f;
                GpStage i1 = await GpRun("a volume's edge moved just past its ground point and held, then further", b, edgeVol, 110, i =>
                {
                    float dx = i < 30 ? near1 * i / 30f : i < 70 ? near1 : i < 80 ? near1 + (far1 - near1) * (i - 70) / 10f : far1;
                    return edgeFrom + new Vector2(dx, 0f);
                });
                ExpectByRule(i1);
                bool heldInBand = i1.Rows.Skip(32).Take(36).All(r => r.In && !r.PointIn);
                Expect(heldInBand && i1.Outs == 1 && !i1.Rows.Last().In,
                    $"ground point: {kind} — once in, it stays in while its ground point is within the edge margin ({GroundPointRule.EdgeMarginPx / Units.PixelsPerMeter:0.00} m) outside, and is out past it " +
                    $"(in on {i1.Rows.Skip(32).Take(36).Count(r => r.In)} of 36 ticks held {margin * 0.6f / Units.PixelsPerMeter:0.000} m out; {i1.Outs} out)");
                edgeVol.QueueFree();
                await Ticks(2);
                await Settle(b, pointX, floorY);

                // J. two tiles of one medium with a hair's gap between them pass under the body: it never drops out
                soles = new Vector2(b.GroundPoint.X, floorY);
                SoftVolume tileA = GpVolume(stage, new Rect2(soles.X - Units.Px(1f), soles.Y - Units.Px(3f), Units.Px(2f), Units.Px(3.5f)));
                SoftVolume tileB = GpVolume(stage, new Rect2(soles.X + Units.Px(1f) + 1.5f, soles.Y - Units.Px(3f), Units.Px(2f), Units.Px(3.5f)));
                await Ticks(3);
                Vector2 aFrom = tileA.GlobalPosition, bFrom = tileB.GlobalPosition;
                int joinEnters = 0, joinExits = 0, dry = 0;
                void HeardJoint(Cue c)
                {
                    if (c.Owner != CueOwners.World || !ReferenceEquals(c.Source, b.Node)) return;
                    if (c.Action == "soft.enter") joinEnters++;
                    else if (c.Action == "soft.exit") joinExits++;
                }
                CueBus.Raised += HeardJoint;
                try
                {
                    for (int i = 0; i < 80; i++)
                    {
                        Hold(b);
                        var step = new Vector2(-Units.Px(2f) * i / 80f, 0f);   // the joint passes the point at 1.6 px a tick
                        tileA.GlobalPosition = aFrom + step;
                        tileB.GlobalPosition = bFrom + step;
                        await Ticks(1);
                        if (!b.Medium) dry++;
                    }
                }
                finally { CueBus.Raised -= HeardJoint; }
                Expect(dry == 0 && joinEnters == 0 && joinExits == 0 && b.In(tileB),
                    $"ground point: {kind} — two tiles of one medium with a 1.5 px gap pass under it: it never drops out of the medium " +
                    $"({dry} ticks out, {joinEnters} soft.enter, {joinExits} soft.exit; in the second tile {b.In(tileB)})");
                tileA.QueueFree();
                tileB.QueueFree();
                await Ticks(2);
                await Settle(b, soles.X, floorY);

                // H. from below, still: a fighter jumps up into a volume over it (a crab does not jump)
                if (!b.Crab)
                {
                    soles = new Vector2(b.GroundPoint.X, floorY);
                    SoftVolume cloud = GpVolume(stage, new Rect2(soles.X - Units.Px(2f), soles.Y - Units.Px(6.2f), Units.Px(4f), Units.Px(5f)));
                    await Ticks(2);
                    GpStage j = await GpRun("jumping up into a still volume over it", b, cloud, 150, drive: i => { if (i == 0) b.Pad.Tap(ControlAction.Jump); });
                    ExpectByRule(j);
                    int jIn = j.Rows.FindIndex(r => r.In);
                    Expect(jIn > 0 && j.Rows.Take(jIn).Count(r => r.Touch) >= 2 && j.Enters == j.Ins && j.Ins >= 1,
                        $"ground point: {kind} — jumping up into a volume, it is in once its feet are, not once its head is ({j.Rows.Take(Math.Max(jIn, 0)).Count(r => r.Touch)} ticks of its head in it first; {j.Ins} crossings in)");
                    cloud.QueueFree();
                    await Ticks(2);
                }
            }
            finally
            {
                GpFree(b);
                stage.QueueFree();
                await Ticks(2);
            }
        }
    }

    /// <summary>`-- --rhythm=DIR`: the windmill's balcony over two turns of its sails, for the chart — where the spot under
    /// the feet is under a sail at the middle and at both ends (geometry, 60 a second: rhythm_geometry.csv), and a real
    /// fighter set down in every gap at the middle (8) and at each end (4 each): how long it stood, how long it was in
    /// the sail that took it, where it was let go (rhythm_passages.csv).</summary>
    private async Task RhythmCsv(string dir)
    {
        Directory.CreateDirectory(dir);
        Mill mill = await BuildMill();
        if (mill == null) return;
        float mid = mill.Hub.X, west = mill.BalconyX0 + 48f, east = mill.BalconyX1 - 48f;
        var spots = new[] { (Name: "middle", X: mid), (Name: "west end", X: west), (Name: "east end", X: east) };
        var rhythms = spots.Select(sp => MeasureRhythm(mill, sp.Name, sp.X, 36.0)).ToList();
        var geo = new StringBuilder("t,middle,west,east\n");
        for (int i = 0; i < rhythms[0].Ticks.Count; i++)
            geo.AppendLine(string.Join(",", (i / 60.0).ToString("0.0000", CultureInfo.InvariantCulture),
                rhythms[0].Ticks[i] ? 1 : 0, rhythms[1].Ticks[i] ? 1 : 0, rhythms[2].Ticks[i] ? 1 : 0));
        File.WriteAllText(Path.Combine(dir, "rhythm_geometry.csv"), geo.ToString());
        var csv = new StringBuilder("spot,passage,free_from,free_to,start,stood,in_sail,let_go,let_go_x_m,let_go_up_m,floor_flips,medium_flips\n");
        string F(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        for (int k = 0; k < spots.Length; k++)
        {
            int n = 0;
            foreach ((double From, double To) free in rhythms[k].Free.Take(k == 0 ? 8 : 4))
            {
                Passage p = await OnePassage(mill, $"{spots[k].Name}, passage {++n}", spots[k].X, free, ride: 20f);
                csv.AppendLine(string.Join(",", spots[k].Name, n, F(free.From), F(free.To), F(free.From + 0.15), F(p.Stood), F(p.InSail), p.LetGo ? 1 : 0,
                    F(p.LetGoAt.X / Units.PixelsPerMeter), F(-p.LetGoAt.Y / Units.PixelsPerMeter), p.FloorFlips, p.MediumFlips));
            }
        }
        File.WriteAllText(Path.Combine(dir, "rhythm_passages.csv"), csv.ToString());
        GD.Print("rhythm: wrote " + Path.Combine(dir, "rhythm_geometry.csv") + " and rhythm_passages.csv");
        await Free(mill.Map);
    }

    /// <summary>Puts a body back on the floor where it stood, at rest (between stages).</summary>
    private async Task Settle(GpBody b, float x, float floorY)
    {
        b.Pad?.ReleaseHolds();
        float footOff = b.Box.End.Y - b.Node.GlobalPosition.Y;
        b.Node.GlobalPosition = new Vector2(x, floorY - 2f - footOff);
        b.Node.Velocity = Vector2.Zero;
        for (int i = 0; i < 6; i++) { Hold(b); await Ticks(1); }
        for (int i = 0; i < 120 && !b.Node.IsOnFloor(); i++) { Hold(b); await Ticks(1); }
        for (int i = 0; i < 20; i++) { Hold(b); await Ticks(1); }
    }
}
