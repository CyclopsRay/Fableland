using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fableland.Bosses;
using Fableland.Data;

/// <summary>
/// Pomegraknight's v0.15 pass, played on a bare stage with a virtual pad (exit 0 = clean):
///
///   arc      — E's seeds rise 5-6 m above the fire point and come down within 9.5 m of her;
///              all 24 end; none lights a fire while she is not burning.
///   patch    — burning seeds that come down on the floor light fire patches standing on it;
///              a patch burns the side its seed was thrown at and never its own; a seed landing
///              on a live patch renews it; the burn outlasts the patch by its 1.5 s.
///   spin     — the Fire Tornado plays tornado_in, tornado_loop and tornado_out at the take's size
///              while she walks and jumps, then her movement clips at size 1; BA does nothing in it.
///   landing  — a Tab arrival bursts: a foe within 3 m is hit ("switch.land") and set burning, an
///              ally is not, and she is burning.
///   ult      — a full ring bursts ("ult.burst"), spends the ring, throws 16 burning seeds that
///              light patches; an empty ring does nothing.
///
/// In a window with <c>-- --shots=/abs/dir</c> it runs at real speed and saves the screen at the
/// moments the hand-off shows (Tools/pome_art/film.py makes the GIFs):
/// <code>open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" \
///     --resolution 1152x648 res://Scenes/Dev/PomeCheck.tscn -- --shots=/abs/dir</code>
/// </summary>
public partial class PomeCheck : Node
{
    private const string PomeScene = "res://Scenes/Pomegraknight.tscn";
    private const string PatchScene = "res://Scenes/PomeFirePatch.tscn";
    private const int SpeedUp = 8;
    private static readonly float FloorY = Units.Px(20f);

    private readonly List<string> _problems = new();
    private int _checks;
    private readonly List<VirtualPad> _pads = new();
    private string _shots;
    private Camera2D _eye;
    private Node2D _follow;
    private Vector2 _eyeOffset = new(0f, -Units.Px(2.5f));
    private readonly Dictionary<PomeSeed, Line2D> _trails = new();
    private Node2D _stage;

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
        if (_eye != null && _follow != null && IsInstanceValid(_follow))
            _eye.GlobalPosition = _follow.GlobalPosition + _eyeOffset;
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
        if (_shots == null || _stage == null || !IsInstanceValid(_stage)) return;
        foreach (Node n in _stage.GetChildren())
        {
            if (n is not PomeSeed s || s.IsQueuedForDeletion()) continue;
            if (!_trails.TryGetValue(s, out Line2D line))
            {
                line = new Line2D { Width = Units.ViewPx(2f), DefaultColor = new Color(1f, 0.95f, 0.8f, 0.55f), ZIndex = -1 };
                _stage.AddChild(line);
                _trails[s] = line;
            }
            line.AddPoint(s.GlobalPosition);
        }
    }

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
        if (DisplayServer.GetName() == "headless") _shots = null;
        if (_shots != null)
        {
            Directory.CreateDirectory(_shots);
            RenderingServer.SetDefaultClearColor(new Color(0.36f, 0.38f, 0.43f));
            _eye = new Camera2D { Zoom = Units.ViewZoomVector * 2f };
            AddChild(_eye);
        }
        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            if (_shots == null)
            {
                Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
                Engine.TimeScale = SpeedUp;
            }
            await Ticks(1);
            await ProbeArc();
            await ProbePatch();
            await ProbeSpin();
            await ProbeLanding();
            await ProbeUlt();
        }
        catch (Exception e)
        {
            _problems.Add("pome check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"PomeCheck: OK ({_checks} checks)" : $"PomeCheck: {_problems.Count} problem(s) in {_checks} checks");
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

    /// <summary>A tap, and the frames it takes to be read: a kit reads its buttons in _Process,
    /// and at the check's ×8 several physics ticks pass between two process frames.</summary>
    private async Task Press(VirtualPad pad, ControlAction action)
    {
        pad.Tap(action);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await Ticks(1);
    }

    private static string M(float px) => (px / Units.PixelsPerMeter).ToString("0.00");

    private Node2D BuildStage()
    {
        _trails.Clear();
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        AddBox(stage, new Rect2(0f, FloorY, Units.Px(80f), Units.Px(4f)), true);
        AddBox(stage, new Rect2(-Units.Px(1f), FloorY - Units.Px(30f), Units.Px(1f), Units.Px(34f)), true);
        AddBox(stage, new Rect2(Units.Px(80f), FloorY - Units.Px(30f), Units.Px(1f), Units.Px(34f)), true);
        if (_shots != null)
            stage.AddChild(new Polygon2D
            {
                Color = new Color(0.27f, 0.24f, 0.22f),
                Polygon = new[] { new Vector2(0f, FloorY), new Vector2(Units.Px(80f), FloorY),
                                  new Vector2(Units.Px(80f), FloorY + Units.Px(4f)), new Vector2(0f, FloorY + Units.Px(4f)) },
            });
        _stage = stage;
        return stage;
    }

    private static void AddBox(Node2D stage, Rect2 rect, bool ground)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(ground ? Units.LayerGround : Units.LayerPlatform, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
        stage.AddChild(body);
    }

    private Pomegraknight Pome(Node2D stage, float xM, out VirtualPad pad)
    {
        var body = ResourceLoader.Load<PackedScene>(PomeScene).Instantiate<Pomegraknight>();
        stage.AddChild(body);
        Vector2 at = new(Units.Px(xM), FloorY - Units.Px(1f));
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        pad = new VirtualPad { Facing = 1f };
        body.UseControls(pad);
        _pads.Add(pad);
        if (_shots != null) body.ShowDebugRanges = false;
        return body;
    }

    /// <summary>A target that stands still and takes hits: BOSS PumpKing with his brain asleep
    /// (the flow check's dummy). He is on the Foe side.</summary>
    private CharacterController Dummy(Node2D stage, float xM)
    {
        BossDef def = BossTable.PumpKing;
        var boss = ResourceLoader.Load<PackedScene>(def.ScenePath).Instantiate<CharacterController>();
        stage.AddChild(boss);
        Vector2 at = new(Units.Px(xM), FloorY - Units.Px(1f));
        boss.GlobalPosition = at;
        boss.SetSpawnPoint(at);
        ((IBossFighter)boss).BeginFight(def, 1, new BossArena(new[] { at }, 0));
        boss.GetNode<BossBrain>("BossBrain").Sleep();
        if (_shots != null) boss.ShowDebugRanges = false;
        return boss;
    }

    private async Task Strike(Node2D stage)
    {
        _pads.Clear();
        _follow = null;
        stage.QueueFree();
        _stage = null;
        await Ticks(2);
    }

    private static bool Burning(CharacterController c) => (c.FeedbackState & FeedbackState.Burning) != 0;

    private static string Clip(CharacterController c) =>
        c.GetNodeOrNull<AnimationPlayer>("AnimationPlayer")?.CurrentAnimation ?? "";

    private List<PomeSeed> Seeds(Node2D stage) =>
        stage.GetChildren().OfType<PomeSeed>().Where(s => !s.IsQueuedForDeletion()).ToList();

    private List<PomeFirePatch> Patches() =>
        GetTree().GetNodesInGroup(PomeFirePatch.Group).OfType<PomeFirePatch>().Where(p => !p.IsQueuedForDeletion()).ToList();

    /// <summary>With --shots: the screen now, as <c>name.png</c>.</summary>
    private async Task Snap(string name)
    {
        if (_shots == null) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image screen = GetViewport().GetTexture().GetImage();
        screen?.SavePng(Path.Combine(_shots, name + ".png"));
    }

    /// <summary>Run <paramref name="frames"/> steps of <paramref name="every"/> ticks; with --shots
    /// save each as <c>state_NN.png</c>.</summary>
    private async Task Film(string state, int frames, int every, Action<int> each = null)
    {
        for (int i = 0; i < frames; i++)
        {
            await Ticks(every);
            each?.Invoke(i);
            await Snap($"{state}_{i:00}");
        }
    }

    // ── arc ────────────────────────────────────────────────────────────────

    private async Task ProbeArc()
    {
        Node2D stage = BuildStage();
        Pomegraknight pome = Pome(stage, 40f, out VirtualPad pad);
        _follow = pome;
        await Ticks(30);
        float fireY = pome.GetNode<Node2D>("FirePoint").GlobalPosition.Y;
        float x0 = pome.GlobalPosition.X;
        var ends = new List<Vector2>();
        int patchesLit = 0;
        void Heard(Cue c) { if (c.Action == "s2.seed.expire") ends.Add(c.Position); }
        void Lit(Cue c) { if (c.Action == "s2.patch") patchesLit++; }
        CueBus.Raised += Heard;
        CueBus.LoopStarted += Lit;
        var top = new Dictionary<PomeSeed, float>();
        var born = new Dictionary<PomeSeed, int>();
        var flight = new List<(float rise, int ticks)>();
        try
        {
            await Press(pad, ControlAction.Skill2);
            int tick = 0;
            for (; tick < 330 && (tick < 200 || Seeds(stage).Count > 0); tick++)
            {
                await Ticks(1);
                foreach (PomeSeed s in Seeds(stage))
                {
                    if (!born.ContainsKey(s)) born[s] = tick;
                    top[s] = Mathf.Max(top.TryGetValue(s, out float r) ? r : 0f, fireY - s.GlobalPosition.Y);
                }
                foreach (PomeSeed gone in born.Keys.Where(k => !IsInstanceValid(k) || k.IsQueuedForDeletion()).ToList())
                {
                    flight.Add((top[gone], tick - born[gone]));
                    born.Remove(gone);
                }
                if (_shots != null && (tick == 40 || tick == 75)) await Snap($"arc_{tick:000}");
            }
            await Snap("arc_end");
        }
        finally
        {
            CueBus.Raised -= Heard;
            CueBus.LoopStarted -= Lit;
        }
        float highest = flight.Count > 0 ? flight.Max(f => f.rise) : 0f;
        int longest = flight.Count > 0 ? flight.Max(f => f.ticks) : 0;
        float widest = ends.Count > 0 ? ends.Max(e => Mathf.Abs(e.X - x0)) : 0f;
        float nearest = ends.Count > 0 ? ends.Min(e => Mathf.Abs(e.X - x0)) : 0f;
        float rate = Engine.PhysicsTicksPerSecond / (float)SpeedUp;
        if (_shots != null) rate = Engine.PhysicsTicksPerSecond;
        Expect(ends.Count == 24, $"arc: {ends.Count} seeds ended, not 24");
        Expect(highest > Units.Px(5f) && highest < Units.Px(6f), $"arc: the highest seed rose {M(highest)} m above the fire point, not 5-6 m");
        Expect(widest < Units.Px(9.5f) && nearest < Units.Px(2f), $"arc: seeds came down {M(nearest)} to {M(widest)} m from her, not within 2 and 9.5 m");
        Expect(patchesLit == 0, $"arc: {patchesLit} fire patches from seeds thrown while she was not burning");
        GD.Print($"  pome     arc            highest {M(highest)} m above the fire point ({M(FloorY - fireY + highest)} m above her feet), " +
                 $"longest flight {longest / rate:0.00} s, landed {M(nearest)}-{M(widest)} m from her, {ends.Count} ends");
        await Strike(stage);
    }

    // ── fire patches ─────────────────────────────────────────────────────

    private async Task ProbePatch()
    {
        Node2D stage = BuildStage();
        Pomegraknight pome = Pome(stage, 40f, out VirtualPad pad);
        _follow = pome;
        await Ticks(30);
        var lit = new List<Cue>();
        void Lit(Cue c) { if (c.Action == "s2.patch") lit.Add(c); }
        CueBus.LoopStarted += Lit;
        int most = 0;
        try
        {
            await Press(pad, ControlAction.Skill1);   // Blush: her passive on, seeds burn
            await Ticks(6);
            await Press(pad, ControlAction.Skill2);
            for (int tick = 0; tick < 300; tick++)
            {
                await Ticks(1);
                most = Mathf.Max(most, Patches().Count);
                if (_shots != null && (tick == 90 || tick == 150 || tick == 200)) await Snap($"patch_{tick:000}");
            }
        }
        finally
        {
            CueBus.LoopStarted -= Lit;
        }
        bool onFloor = Patches().All(p => Mathf.Abs(p.GlobalPosition.Y - FloorY) < 2f);
        Expect(lit.Count > 0 && most > 0, $"patch: burning seeds lit no fire ({lit.Count} lit)");
        Expect(onFloor, "patch: a fire patch does not stand on the floor line");
        GD.Print($"  pome     patch          burning E lit {lit.Count} fires, {most} burning at once (renewals merge the rest)");
        await Strike(stage);

        // The side rules, merging and the burn's tail, on patches lit by hand.
        stage = BuildStage();
        CharacterController foe = Dummy(stage, 20f);
        Pomegraknight ally = Pome(stage, 23f, out _);
        CharacterController foe2 = Dummy(stage, 40f);
        Pomegraknight ally2 = Pome(stage, 43f, out _);
        _follow = ally;
        await Ticks(30);
        var scene = ResourceLoader.Load<PackedScene>(PatchScene);
        Vector2 Feet(Node2D n) => new(n.GlobalPosition.X, FloorY);
        PomeFirePatch mine = PomeFirePatch.Ignite(scene, stage, Feet(foe), CombatSide.Player, "pomegraknight");
        PomeFirePatch mine2 = PomeFirePatch.Ignite(scene, stage, Feet(ally), CombatSide.Player, "pomegraknight");
        PomeFirePatch theirs = PomeFirePatch.Ignite(scene, stage, Feet(foe2), CombatSide.Foe, "pomegraknight");
        PomeFirePatch theirs2 = PomeFirePatch.Ignite(scene, stage, Feet(ally2), CombatSide.Foe, "pomegraknight");
        await Ticks(18);
        await Snap("patch_sides");
        Expect(Burning(foe) && !Burning(ally), $"patch: her fire must burn the foe standing in it and not her ally (foe {Burning(foe)}, ally {Burning(ally)})");
        Expect(Burning(ally2) && !Burning(foe2), $"patch: a Foe-side fire must burn the player's side only (ally {Burning(ally2)}, foe {Burning(foe2)})");
        float before = mine.Remaining;
        PomeFirePatch again = PomeFirePatch.Ignite(scene, stage, Feet(foe) + new Vector2(Units.Px(0.5f), 0f), CombatSide.Player, "pomegraknight");
        Expect(again == mine && mine.Remaining > before, $"patch: a seed landing 0.5 m from a live patch must renew it, not light another");
        PomeFirePatch other = PomeFirePatch.Ignite(scene, stage, Feet(foe) + new Vector2(Units.Px(1.6f), 0f), CombatSide.Player, "pomegraknight");
        Expect(other != mine, "patch: a seed landing 1.6 m away must light a patch of its own");
        // Out and back: the patch ends at 3 s; the foe burns 1.5 s past it, then stops.
        await Ticks(Mathf.CeilToInt(3.05f * 60f));
        bool patchGone = !IsInstanceValid(mine) || mine.IsQueuedForDeletion();
        bool stillBurning = Burning(foe);
        await Ticks(Mathf.CeilToInt(1.6f * 60f));
        Expect(patchGone && stillBurning && !Burning(foe),
            $"patch: it must go out at 3 s and leave its burn 1.5 s (gone {patchGone}, burning after it {stillBurning}, after 1.5 s more {Burning(foe)})");
        GD.Print("  pome     patch          burns the other side only; a seed within 1 m renews it; out at 3 s, the burn 1.5 s after");
        await Strike(stage);
    }

    // ── the spin ───────────────────────────────────────────────────────────

    private async Task ProbeSpin()
    {
        Node2D stage = BuildStage();
        Pomegraknight pome = Pome(stage, 30f, out VirtualPad pad);
        CharacterController foe = Dummy(stage, 36f);
        _follow = pome;
        await Ticks(30);
        var shown = new List<string>();
        var airborneClips = new HashSet<string>();
        var walkingClips = new HashSet<string>();
        float fitInSpin = 0f;
        int spinZ = int.MaxValue;
        int slashes = 0;
        void Heard(Cue c) { if (c.Action == "ba.swing") slashes++; }
        CueBus.Raised += Heard;
        try
        {
            await Press(pad, ControlAction.Skill1);
            await Ticks(10);
            await Press(pad, ControlAction.Attack);
            Expect(pome.TornadoSpinning, "spin: Blush then BA did not start the Fire Tornado");
            pad.Hold(ControlAction.MoveRight);
            float x0 = pome.GlobalPosition.X;
            int t = 0;
            await Film("spin", 40, 4, i =>
            {
                t = i;
                string clip = Clip(pome);
                if (shown.Count == 0 || shown[^1] != clip) shown.Add(clip);
                if (pome.TornadoSpinning && clip.StartsWith("tornado")) fitInSpin = Mathf.Max(fitInSpin, pome.SpriteFit);
                if (pome.TornadoSpinning) spinZ = Mathf.Min(spinZ, pome.GetNode<Sprite2D>("Sprite2D").ZIndex);
                if (pome.TornadoSpinning && !pome.IsOnFloor()) airborneClips.Add(clip);
                if (pome.TornadoSpinning && pome.IsOnFloor() && Mathf.Abs(pome.Velocity.X) > Units.Px(1f)) walkingClips.Add(clip);
                if (i == 8) pad.Tap(ControlAction.Jump);
                if (i == 12) pad.Tap(ControlAction.Attack);   // mid-spin: nothing
                if (i == 20) { pad.ReleaseAll(); pad.Hold(ControlAction.MoveLeft); }
                if (i == 26) pad.Tap(ControlAction.Jump);
            });
            pad.ReleaseAll();
            await Ticks(10);
            float walked = Mathf.Abs(pome.GlobalPosition.X - x0);
            Expect(!pome.TornadoSpinning, "spin: still spinning 2.7 s after it began");
            Expect(shown.Contains("tornado_in") && shown.Contains("tornado_loop") && shown.Contains("tornado_out")
                   && shown.IndexOf("tornado_in") < shown.IndexOf("tornado_loop") && shown.IndexOf("tornado_loop") < shown.IndexOf("tornado_out"),
                $"spin: the clips ran {string.Join(" > ", shown)}, not tornado_in > tornado_loop > tornado_out");
            Expect(airborneClips.Count > 0 && airborneClips.All(c => c.StartsWith("tornado")),
                $"spin: in the air mid-spin she showed {string.Join(", ", airborneClips)}");
            Expect(walkingClips.Count > 0 && walkingClips.All(c => c.StartsWith("tornado")),
                $"spin: walking mid-spin she showed {string.Join(", ", walkingClips)}");
            Expect(Mathf.Abs(fitInSpin - 227f / 112f) < 0.01f && Mathf.Abs(pome.SpriteFit - 1f) < 0.001f,
                $"spin: SpriteFit {fitInSpin:0.000} in the spin (want {227f / 112f:0.000}) and {pome.SpriteFit:0.000} after (want 1)");
            Expect(slashes == 0, $"spin: a BA pressed mid-spin swung ({slashes} slashes)");
            int restZ = pome.GetNode<Sprite2D>("Sprite2D").ZIndex;
            Expect(spinZ > 30 && restZ == 0, $"spin: her sprite must draw over the effects (z > 30) while she spins and go back after (z {spinZ} in it, {restZ} after)");
            GD.Print($"  pome     spin           {string.Join(" > ", shown)}; walked {M(walked)} m and jumped in it; fit {fitInSpin:0.000}");
        }
        finally
        {
            CueBus.Raised -= Heard;
        }
        await Strike(stage);
    }

    // ── the Tab-in landing ───────────────────────────────────────────────

    private async Task ProbeLanding()
    {
        Node2D stage = BuildStage();
        Pomegraknight pome = Pome(stage, 40f, out _);
        CharacterController foe = Dummy(stage, 42.5f);
        CharacterController far = Dummy(stage, 48f);
        Pomegraknight ally = Pome(stage, 38f, out _);
        _follow = pome;
        await Ticks(30);
        var hits = new List<HitCue>();
        void Heard(HitCue h) { hits.Add(h); }
        CueBus.HitLanded += Heard;
        try
        {
            pome.NotifySwitchedIn();
            await Film("landing", 8, 3);
        }
        finally
        {
            CueBus.HitLanded -= Heard;
        }
        bool foeHit = hits.Any(h => h.Victim == foe && h.AttackAction == "switch.land");
        bool farHit = hits.Any(h => h.Victim == far);
        bool allyHit = hits.Any(h => h.Victim == ally);
        Expect(foeHit && Burning(foe), $"landing: a foe 2.5 m away was not hit and set burning (hit {foeHit}, burning {Burning(foe)})");
        Expect(!farHit && !allyHit && !Burning(ally), $"landing: it reached the foe 8 m away ({farHit}) or her ally ({allyHit}, burning {Burning(ally)})");
        Expect(Burning(pome), "landing: she did not arrive burning");
        GD.Print("  pome     landing        Tab-in: the foe within 3 m hit and burning, the one at 8 m and her ally untouched, she burns");
        await Strike(stage);
    }

    // ── the ult ───────────────────────────────────────────────────────────

    private async Task ProbeUlt()
    {
        Node2D stage = BuildStage();
        Pomegraknight pome = Pome(stage, 40f, out VirtualPad pad);
        CharacterController foe = Dummy(stage, 44f);
        _follow = pome;
        _eyeOffset = new Vector2(0f, -Units.Px(3f));
        await Ticks(30);
        await Press(pad, ControlAction.Ult);          // an empty ring: nothing
        await Ticks(4);
        Expect(Seeds(stage).Count == 0 && !Burning(pome), "ult: an empty ring still burst");
        pome.GainUltCharge(pome.MaxUltCharge);
        var hits = new List<HitCue>();
        int lit = 0;
        void Heard(HitCue h) { hits.Add(h); }
        void Lit(Cue c) { if (c.Action == "s2.patch") lit++; }
        CueBus.HitLanded += Heard;
        CueBus.LoopStarted += Lit;
        int seeds;
        try
        {
            await Press(pad, ControlAction.Ult);
            seeds = Seeds(stage).Count;
            await Film("ult", 30, 4);
            await Ticks(60);
        }
        finally
        {
            CueBus.HitLanded -= Heard;
            CueBus.LoopStarted -= Lit;
        }
        bool burst = hits.Any(h => h.Victim == foe && h.AttackAction == "ult.burst");
        Expect(burst && Burning(foe), $"ult: the foe 4 m away was not burst and set burning (hit {burst}, burning {Burning(foe)})");
        Expect(seeds == 16 && lit > 0, $"ult: {seeds} seeds thrown (want 16), {lit} fires lit");
        Expect(pome.UltCharge < pome.MaxUltCharge * 0.25f, $"ult: the ring was not spent ({pome.UltCharge:0} of {pome.MaxUltCharge:0})");
        Expect(Burning(pome), "ult: she is not alight after it");
        GD.Print($"  pome     ult            burst the foe at 4 m, threw {seeds} burning seeds that lit {lit} fires, ring {pome.UltCharge:0}/{pome.MaxUltCharge:0}");
        _eyeOffset = new Vector2(0f, -Units.Px(2.5f));
        await Strike(stage);
    }
}
