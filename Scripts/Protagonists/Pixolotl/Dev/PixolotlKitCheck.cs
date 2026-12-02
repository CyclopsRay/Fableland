namespace Fableland.Protagonists.Dev;

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Fableland.Data;
using Fableland.Missions;
using Godot;

/// <summary>
/// Pixolotl's v0.15 kit on the real body, each rule on a stage of its own (40-QA.md §2):
///
///     Godot --headless --path . res://Scenes/Dev/PixolotlKitCheck.tscn      # exit 0 = clean
///
/// - <b>speed</b>: she walks at 7 m/s.
/// - <b>platform</b>: a volley under a one-way platform — every bubble lives, two rise through it.
/// - <b>wall</b>: a volley beside solid ground — the two bubbles that reach it pop there, once
///   each, and say so (<c>pixolotl / ba.bubble.pop</c>, tag <c>terrain</c>).
/// - <b>reach</b>: a foe whose top passes 0.75 m under a level bubble — outside the drawn bubble
///   (0.45 m), inside its foe trigger (1 m) — is hit once, by a ranged hit named
///   <c>pixolotl / ba.bubble</c>.
///
/// In a window with <c>-- --shots=/abs/dir</c> it saves a picture of each stage at the moments
/// that show it (<c>stage_NN.png</c>), under a camera of its own: the captures in
/// <c>Docs/_handoff/pixo/</c> are made this way.
/// </summary>
public partial class PixolotlKitCheck : Node2D
{
    private const string ScenePath = "res://Scenes/Pixolotl.tscn";
    private const string DummyScene = "res://Scenes/Missions/DestroyObjective.tscn";
    private const int HeadlessSpeedUp = 6;

    private readonly List<string> _problems = new();
    private readonly List<VirtualPad> _pads = new();
    private readonly List<Cue> _cues = new();
    private readonly List<HitCue> _hits = new();
    private int _checks;
    private string _shots;
    private Camera2D _eye;
    private Node2D _stage;

    private static float FloorY => Units.Px(10f);
    private static float M(float metres) => Units.Px(metres);

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    public override void _EnterTree()
    {
        CueBus.Raised += OnCue;
        CueBus.HitLanded += OnHit;
    }

    public override void _ExitTree()
    {
        CueBus.Raised -= OnCue;
        CueBus.HitLanded -= OnHit;
    }

    private void OnCue(Cue cue) => _cues.Add(cue);
    private void OnHit(HitCue hit) => _hits.Add(hit);

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
        bool headless = DisplayServer.GetName() == "headless";
        if (headless) _shots = null;
        if (_shots != null)
        {
            Directory.CreateDirectory(_shots);
            RenderingServer.SetDefaultClearColor(new Color(0.16f, 0.17f, 0.22f));
            _eye = new Camera2D { Zoom = Units.ViewZoomVector * 1.6f };
            AddChild(_eye);
        }

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        if (headless)
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * HeadlessSpeedUp;
            Engine.TimeScale = HeadlessSpeedUp;
        }
        try
        {
            await ProbeSpeed();
            await ProbePlatform();
            await ProbeWall();
            await ProbeReach();
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"PixolotlKitCheck: OK ({_checks} checks)"
            : $"PixolotlKitCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------- movement

    private async Task ProbeSpeed()
    {
        await NewStage();
        Floor(0f, 80f);
        (Pixolotl her, VirtualPad pad) = await Spawn(new Vector2(M(10f), FloorY - M(1f)));
        Expect(Mathf.IsEqualApprox(her.MoveSpeed, M(7f)), $"speed: her move speed is {her.MoveSpeed / M(1f):0.##} m/s, not 7");
        pad.Hold(ControlAction.MoveRight);
        await Ticks(90);
        float vx = her.Velocity.X / M(1f);
        Expect(Mathf.Abs(vx - 7f) < 0.05f, $"speed: walking right she moves at {vx:0.##} m/s, not 7");
        pad.ReleaseAll();
        Retire(her, pad);
    }

    // ---------------------------------------------------------------- bubbles

    /// <summary>A volley under a one-way platform 2.5 m above her fire point: nothing pops, and
    /// the two steep bubbles (65° and 115°) are above it 1.2 s later.</summary>
    private async Task ProbePlatform()
    {
        await NewStage();
        Floor(0f, 80f);
        Vector2 at = new(M(40f), FloorY - M(1f));
        float fireY = at.Y - M(0.625f);
        float platformY = fireY - M(2.5f);
        Platform(at.X - M(4f), platformY, M(8f));
        (Pixolotl her, VirtualPad pad) = await Spawn(at);
        Look(at + new Vector2(0f, -M(3f)));
        int pops = CountPops("terrain");
        pad.Tap(ControlAction.Attack);
        await Ticks(30);
        await Shot("platform_00");
        await Ticks(42);
        await Shot("platform_01");
        List<PixolotlBubble> live = LiveBubbles();
        int above = 0;
        foreach (PixolotlBubble bubble in live)
            if (bubble.GlobalPosition.Y < platformY - PixolotlBubble.VisualDiameterPx * 0.5f
                && Mathf.Abs(bubble.GlobalPosition.X - at.X) < M(4f)) above++;   // over the platform, not beside it
        Expect(live.Count == 6, $"platform: {live.Count} of the volley's 6 bubbles are alive 1.2 s after it");
        Expect(above == 2, $"platform: {above} bubbles rose through the one-way platform, not 2");
        Expect(CountPops("terrain") == pops, "platform: a bubble popped on the platform");
        await Ticks(60);
        await Shot("platform_02");
        Retire(her, pad);
    }

    /// <summary>A volley beside a 3 m solid wall 3 m to her left: the level and the 155° bubble
    /// pop there; the other four fly on.</summary>
    private async Task ProbeWall()
    {
        await NewStage();
        Floor(0f, 80f);
        Vector2 at = new(M(40f), FloorY - M(1f));
        Block(new Rect2(at.X - M(4f), FloorY - M(5f), M(1f), M(5f)));
        (Pixolotl her, VirtualPad pad) = await Spawn(at);
        Look(at + new Vector2(-M(1f), -M(2f)));
        int before = CountPops("terrain");
        pad.Tap(ControlAction.Attack);
        await Ticks(34);
        await Shot("wall_00");
        await Ticks(26);
        await Shot("wall_01");
        int popped = CountPops("terrain") - before;
        Expect(popped == 2, $"wall: {popped} bubbles popped on the wall, not 2");
        Expect(LiveBubbles().Count == 4, $"wall: {LiveBubbles().Count} bubbles fly on, not 4");
        bool sized = true;
        foreach (Cue cue in _cues)
            if (cue.Action == "ba.bubble.pop" && cue.Tag == "terrain")
                sized &= cue.Owner == "pixolotl" && cue.OwnerClass == CueOwners.Projectile
                         && Mathf.IsEqualApprox(cue.Size, PixolotlBubble.VisualDiameterPx * 0.5f);
        Expect(sized, "wall: a pop cue is not pixolotl / projectile on the bubble's drawn radius");
        Retire(her, pad);
    }

    /// <summary>She stands on a 0.5 m step; a dummy on the floor 6 m right of her has its top
    /// 0.75 m under the level bubble's path. It is hit once — by the bubble's reach, not by its
    /// picture.</summary>
    private async Task ProbeReach()
    {
        await NewStage();
        Floor(0f, 80f);
        Vector2 at = new(M(40f), FloorY - M(0.5f) - M(1f));
        Block(new Rect2(at.X - M(3f), FloorY - M(0.5f), M(6f), M(0.5f)));
        var dummy = ResourceLoader.Load<PackedScene>(DummyScene).Instantiate<DestroyObjective>();
        _stage.AddChild(dummy);
        dummy.GlobalPosition = new Vector2(at.X + M(6f), FloorY - M(0.6875f));
        dummy.OverrideMaxHp(100000f);
        (Pixolotl her, VirtualPad pad) = await Spawn(at);
        Look(at + new Vector2(M(3f), -M(1f)));
        await Ticks(20);
        float pathY = at.Y - M(0.625f);
        float top = dummy.GlobalPosition.Y - M(0.6875f);
        float gap = (top - pathY) / M(1f);
        Expect(gap > CharacterTable.Pixolotl.BubbleVisualDiameterM * 0.5f && gap < CharacterTable.Pixolotl.BubbleFoeDiameterM * 0.5f,
            $"reach: the stage is wrong — the dummy's top is {gap:0.##} m under the path");
        int hits = _hits.Count;
        float hp = dummy.CurrentHp;
        pad.Tap(ControlAction.Attack);
        await Ticks(50);
        await Shot("reach_00");
        await Ticks(30);
        int landed = 0;
        bool named = true;
        for (int i = hits; i < _hits.Count; i++)
        {
            if (!ReferenceEquals(_hits[i].Victim, dummy)) continue;
            landed++;
            named &= _hits[i].AttackOwner == "pixolotl" && _hits[i].AttackAction == "ba.bubble" && _hits[i].Ranged;
        }
        Expect(landed == 1, $"reach: the dummy was hit {landed} times by the volley, not once");
        Expect(named, "reach: the bubble's hit is not a ranged pixolotl / ba.bubble");
        Expect(Mathf.IsEqualApprox(hp - dummy.CurrentHp, CharacterTable.Pixolotl.BubbleDamage),
            $"reach: the dummy lost {hp - dummy.CurrentHp:0.#} HP, not {CharacterTable.Pixolotl.BubbleDamage}");
        Retire(her, pad);
    }

    // ---------------------------------------------------------------- stage and helpers

    /// <summary>A clean stage. The bubbles of the last one are freed and GONE before she is made
    /// again: a body that enters adopts every bubble still in the group (a Tab switch keeps
    /// them), so one made in the same frame would adopt 18 bubbles about to be freed.</summary>
    private async Task NewStage()
    {
        foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble")) node.QueueFree();
        _stage?.QueueFree();
        await Ticks(2);
        _stage = new Node2D { Name = "Stage" };
        AddChild(_stage);
    }

    private void Floor(float fromM, float toM) =>
        Block(new Rect2(M(fromM), FloorY, M(toM - fromM), M(4f)));

    private void Block(Rect2 rect)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
        body.AddChild(Slab(new Rect2(-rect.Size * 0.5f, rect.Size), new Color(0.36f, 0.33f, 0.42f)));
        _stage.AddChild(body);
    }

    private void Platform(float x, float y, float width)
    {
        var body = new StaticBody2D { Position = new Vector2(x + width * 0.5f, y + M(0.15f)), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerPlatform, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(width, M(0.3f)) }, OneWayCollision = true });
        body.AddChild(Slab(new Rect2(-width * 0.5f, -M(0.15f), width, M(0.3f)), new Color(0.62f, 0.48f, 0.3f)));
        _stage.AddChild(body);
    }

    private static Polygon2D Slab(Rect2 rect, Color colour) => new()
    {
        Color = colour,
        ZIndex = -1,
        Polygon = new[] { rect.Position, new Vector2(rect.End.X, rect.Position.Y), rect.End, new Vector2(rect.Position.X, rect.End.Y) },
    };

    private async Task<(Pixolotl, VirtualPad)> Spawn(Vector2 at, int settle = 20)
    {
        var body = ResourceLoader.Load<PackedScene>(ScenePath).Instantiate<Pixolotl>();
        _stage.AddChild(body);
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        var pad = new VirtualPad();
        body.UseControls(pad);
        _pads.Add(pad);
        body.ShowDebugRanges = false;
        _eye?.MakeCurrent();
        await Ticks(settle);
        return (body, pad);
    }

    private void Retire(CharacterController body, VirtualPad pad)
    {
        _pads.Remove(pad);
        body.QueueFree();
    }

    private void Look(Vector2 at)
    {
        if (_eye != null) _eye.GlobalPosition = at;
    }

    private List<PixolotlBubble> LiveBubbles()
    {
        var live = new List<PixolotlBubble>();
        foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble"))
            if (node is PixolotlBubble bubble && bubble.Active && !bubble.IsQueuedForDeletion()) live.Add(bubble);
        return live;
    }

    private int CountPops(string tag)
    {
        int count = 0;
        foreach (Cue cue in _cues)
            if (cue.Owner == "pixolotl" && cue.Action == "ba.bubble.pop" && cue.Tag == tag) count++;
        return count;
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

    /// <summary>With <c>--shots</c>, in a window: save what the eye sees now.</summary>
    private async Task Shot(string name)
    {
        if (_shots == null) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image screen = GetViewport().GetTexture().GetImage();
        screen?.SavePng(Path.Combine(_shots, name + ".png"));
    }
}
