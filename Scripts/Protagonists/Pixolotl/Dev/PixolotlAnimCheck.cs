namespace Fableland.Protagonists.Dev;

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Fableland.Data;
using Godot;

/// <summary>
/// Pixolotl's animator on the real body, state by state (40-QA.md §2):
///
///     Godot --headless --path . res://Scenes/Dev/PixolotlAnimCheck.tscn      # exit 0 = clean
///
/// It reads her scene's clip library (every clip there, every key a frame that is on its
/// sheet, every clip keying its size ratio, the stun clip a loop), then puts a body through
/// each state with a virtual pad and real hits and reads which clip is on show: idle, walk,
/// jump, a bubble volley, E (overcharge, then run), the ultimate (super), hits, Shift held (rewind), water (the
/// lead-in, then the stroke) and death. After every clip of the smaller sheets the sprite
/// must be back at the scene's own scale.
///
/// Hits follow the stun rule (<c>Docs/Art/RikaAnimation.md</c> §8): the flinch at once; a
/// short stun holds it, a long one plays the stun loop once the hit-stop lets go; both end
/// in the recovery. The check reads both, the line between them, a body in the loop that
/// is shoved and presses buttons, her body with the stun clip taken out (which must hold
/// the flinch as every stun did before), death in a held flinch and in the loop, then
/// Pomegraknight, and last the three fighters whose loop is drawn from their idle pose
/// (PumpKing, BOSS PumpKing, Sifu Pangda): each library drawn at one body size, a short stun
/// held, a long one looped, idle after it; PumpKing's head riding on his collar through the
/// loop, and his soul, which has no stun pose.
///
/// What a headless run cannot see is the picture. In a window with <c>-- --shots=/abs/dir</c>
/// it saves a square around her every few ticks of each state (<c>state_NN.png</c>), under a
/// close camera of its own, with her route markers and the range overlay hidden (both are
/// drawn over her body in play); <c>Docs/Art/RikaAnimation.md</c> §8 shows how they are run
/// and joined.
/// </summary>
public partial class PixolotlAnimCheck : Node
{
    private const string ScenePath = "res://Scenes/Pixolotl.tscn";
    private const string PomegraknightPath = "res://Scenes/Pomegraknight.tscn";
    private const string PumpKingPath = "res://Scenes/PumpKing.tscn";
    private const string BossPumpKingPath = "res://Scenes/Bosses/BossPumpKing.tscn";
    private const string SifuPangdaPath = "res://Scenes/SifuPangda.tscn";
    private const int HeadlessSpeedUp = 6;
    private const int FilmEveryTicks = 4;
    private const float CloseUp = 3f;        // the shots' camera, times the world's rest zoom
    private const int ShotSide = 400;        // design pixels of screen kept around her
    private const string StunClip = CharacterController.StunClip;
    /// <summary>A stun too short for the loop whatever the hit-stop: under the line itself.</summary>
    private const float ShortStun = 0.25f;
    /// <summary>A stun that plays the loop whatever the hit-stop (a player's is 150 ms at most).</summary>
    private const float LongStun = 0.8f;

    private static readonly string[] Library =
        { "idle", "walk", "run", "jump", "attack", "dead", "hurt", "overcharge", "stun", "swim_in", "swim", "rewind", "super" };
    /// <summary>The clips drawn on the smaller sheets: these, and only these, are fitted.</summary>
    private static readonly HashSet<string> Fitted = new() { "hurt", "overcharge", "stun", "swim_in", "swim", "rewind" };

    /// <summary>What a body showed in one frame: read at the start of the frame, so it is what
    /// the frame before drew (this node runs before its children). <c>Cell</c> is the sprite's
    /// frame on a sheet cut by hframes and vframes (Sifu Pangda's clips); <c>Scale</c> its
    /// scale's x.</summary>
    private readonly record struct Look(string Clip, Texture2D Frame, float Speed, bool Playing, bool Stunned, bool HitStop,
        int Cell, float Scale);

    /// <summary>PumpKing's head in one frame, read with the <see cref="Look"/>: where it is, whether
    /// it shows, what his body says it should do, and whether he is a soul.</summary>
    private readonly record struct HeadLook(string Clip, Vector2 Head, bool HeadVisible, bool BodyVisible,
        Vector2 Sway, bool Flip, bool Stunned, bool Soul);

    private readonly List<string> _problems = new();
    private readonly List<VirtualPad> _pads = new();
    private readonly Dictionary<string, (float Min, float Max)> _fits = new();
    private int _checks;
    private string _shots;
    private Camera2D _eye;
    private CharacterController _watched;
    private bool _watchedIsHer;
    private float _restScale;
    private string _lastClip = "";
    private List<Look> _timeline;            // while set, every frame's look at the watched body
    private List<HeadLook> _heads;           // while set, every frame's look at PumpKing's head
    private Vector2 _headRest;               // where his head stood when he was made

    private static float FloorY => Units.Px(10f);
    private static Vector2 Start => new(Units.Px(30f), FloorY - Units.Px(1f));

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
        if (!IsInstanceValid(_watched)) return;
        _timeline?.Add(LookAt(_watched));
        if (_heads != null && _watched is PumpKing king)
        {
            Sprite2D head = king.GetNode<Sprite2D>("NeckHead");
            // The seat, where his jaw belongs (v0.15 round 2): the collar's keys move it exactly;
            // the head hangs on it by its jaw, with a little life of its own (PumpKing.Neck.cs).
            _heads.Add(new HeadLook(Clip(king), king.NeckSeat, head.Visible, Sprite(king).Visible,
                king.NeckSway, Sprite(king).FlipH, Stunned(king), king.CurrentState == PumpKing.PKState.Soul));
        }
        if (!_watchedIsHer) return;
        // This node runs before its children, so what it reads is the frame just shown. A
        // clip is "assigned" the moment it is asked for, but a player that had stopped (a
        // one-shot ran out) only starts again on its next frame: until then the sprite still
        // shows the clip before, frame and size together. So a clip's size is read from its
        // second frame on show.
        string clip = Player(_watched).AssignedAnimation;
        bool onShow = clip == _lastClip;
        _lastClip = clip;
        if (!onShow || clip == "" || _restScale <= 0f) return;
        float fit = Sprite(_watched).Scale.X / _restScale;
        _fits[clip] = _fits.TryGetValue(clip, out (float Min, float Max) seen)
            ? (Mathf.Min(seen.Min, fit), Mathf.Max(seen.Max, fit))
            : (fit, fit);
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
        bool headless = DisplayServer.GetName() == "headless";
        if (headless) _shots = null;   // nothing is drawn headless
        if (_shots != null)
        {
            Directory.CreateDirectory(_shots);
            RenderingServer.SetDefaultClearColor(new Color(0.36f, 0.38f, 0.43f));
            _eye = new Camera2D { Zoom = Units.ViewZoomVector * CloseUp };
            AddChild(_eye);
            // The eye is set on her after everything has moved (a Shift jump moves her
            // inside her own frame), and her route markers, which are drawn over her body,
            // are kept out of the pictures from the moment they are made.
            RenderingServer.FramePreDraw += FollowHer;
            ChildEnteredTree += HideRouteMarker;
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
            CheckLibrary();
            await ProbeGround();
            await ProbeOvercharge();
            await ProbeSuper();
            await ProbeHurt();
            await ProbeStun();
            await ProbeStunLine();
            await ProbeStunnedBody();
            await ProbeNoStunClip();
            await ProbeRewind();
            await ProbeSwim();
            await ProbeDeath();
            CheckFits();
            await ProbePomegraknight();
            await ProbePumpKing();
            await ProbeBossPumpKing();
            await ProbeSifuPangda();
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"PixolotlAnimCheck: OK ({_checks} checks)"
            : $"PixolotlAnimCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------- the library

    private void CheckLibrary()
    {
        var body = ResourceLoader.Load<PackedScene>(ScenePath).Instantiate<CharacterController>();
        AnimationPlayer player = Player(body);
        Expect(player != null, "library: her scene has no AnimationPlayer");
        if (player == null) { body.Free(); return; }
        foreach (string name in Library)
        {
            Expect(player.HasAnimation(name), $"library: no clip '{name}'");
            if (!player.HasAnimation(name)) continue;
            Animation clip = player.GetAnimation(name);
            int frames = clip.FindTrack("Sprite2D:texture", Animation.TrackType.Value);
            int fit = clip.FindTrack(".:SpriteFit", Animation.TrackType.Value);
            Expect(frames >= 0 && clip.TrackGetKeyCount(frames) > 0, $"library: '{name}' keys no frame");
            Expect(fit >= 0 && clip.TrackGetKeyCount(fit) == 1, $"library: '{name}' does not key its size ratio (SpriteFit)");
            if (frames < 0) continue;
            bool onSheet = true;
            for (int key = 0; key < clip.TrackGetKeyCount(frames); key++)
            {
                var frame = clip.TrackGetKeyValue(frames, key).As<AtlasTexture>();
                onSheet &= frame?.Atlas != null
                    && new Rect2(Vector2.Zero, frame.Atlas.GetSize()).Encloses(frame.Region);
            }
            Expect(onSheet, $"library: a key of '{name}' is not a frame on its sheet");
            if (fit >= 0 && clip.TrackGetKeyCount(fit) == 1)
            {
                float ratio = clip.TrackGetKeyValue(fit, 0).AsSingle();
                Expect(Fitted.Contains(name) ? ratio > 1.05f : Mathf.IsEqualApprox(ratio, 1f),
                    $"library: '{name}' keys the size ratio {ratio:0.###}");
            }
        }
        // A stun clip stands in for the whole stun, whose length it cannot know: it loops.
        Expect(player.HasAnimation(StunClip) && player.GetAnimation(StunClip).LoopMode != Animation.LoopModeEnum.None,
            "library: her stun clip does not loop");
        body.Free();
    }

    // ---------------------------------------------------------------- the states

    private async Task ProbeGround()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start);
        Expect(Clip(body) == "idle" && Player(body).IsPlaying(), $"ground: at rest she shows '{Clip(body)}', not idle");
        await Film(body, "idle", 16);

        pad.Hold(ControlAction.MoveRight);
        await Ticks(10);
        Expect(Clip(body) == "walk", $"ground: moving, she shows '{Clip(body)}', not walk");
        Expect(!Sprite(body).FlipH, "ground: moving right, the sprite is flipped");
        await Film(body, "walk", 14);
        pad.ReleaseAll();
        pad.Hold(ControlAction.MoveLeft);
        await Ticks(10);
        Expect(Sprite(body).FlipH, "ground: moving left, the sprite is not flipped");
        await Film(body, "walk_left", 14);
        pad.ReleaseAll();
        await Ticks(40);
        Expect(Clip(body) == "idle", $"ground: stopped, she shows '{Clip(body)}', not idle");

        pad.Tap(ControlAction.Jump);
        await Ticks(6);
        Expect(!body.IsOnFloor() && Clip(body) == "jump", $"ground: in the air she shows '{Clip(body)}', not jump");
        await Film(body, "jump", 13);
        for (int i = 0; i < 240 && !body.IsOnFloor(); i++) await Ticks(1);
        await Ticks(6);
        Expect(Clip(body) == "idle", $"ground: landed, she shows '{Clip(body)}', not idle");

        pad.Tap(ControlAction.Attack);
        await Ticks(4);
        Expect(Clip(body) == "attack" && Player(body).IsPlaying(), $"ground: a volley shows '{Clip(body)}', not attack");
        pad.Hold(ControlAction.MoveLeft);          // moving does not cut a one-shot short
        await Ticks(12);
        Expect(Clip(body) == "attack", "ground: walking cut the attack clip short");
        pad.ReleaseAll();
        await Film(body, "attack", 22);
        await Until(() => !(Clip(body) == "attack" && Player(body).IsPlaying()), 240);
        await Ticks(6);
        Expect(Clip(body) == "idle", $"ground: after the volley she shows '{Clip(body)}', not idle");
        Retire(body, pad);
    }

    private async Task ProbeOvercharge()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start);
        pad.Tap(ControlAction.Skill2);
        await Ticks(4);
        Expect(Clip(body) == "overcharge", $"E: starting it shows '{Clip(body)}', not overcharge");
        Expect(Player(body).SpeedScale > 1.2f, "E: her clips do not run at her faster clock");
        await Film(body, "overcharge", 34);        // the burst, the run clip for the rest of E, and after
        Expect(_fits.ContainsKey("run"), "E: the run clip never showed while E lasted");
        await Ticks(60);
        Expect(Clip(body) == "idle" && AtRest(body), $"E: after it she shows '{Clip(body)}' at {Fit(body):0.###}x, not idle at 1x");
        Retire(body, pad);
    }

    /// <summary>Her ultimate (v0.15): a full ring and the press show Unity's super
    /// clip once, at the scene's own scale, and idle after it.</summary>
    private async Task ProbeSuper()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start);
        body.GainUltCharge(body.MaxUltCharge);
        pad.Tap(ControlAction.Ult);
        await Until(() => Clip(body) == "super", 60);   // read in her next process frame
        Expect(Clip(body) == "super", $"ult: casting it shows '{Clip(body)}', not super");
        await Film(body, "super", 20);
        await Until(() => !(Clip(body) == "super" && Player(body).IsPlaying()), 240);
        await Ticks(6);
        Expect(Clip(body) == "idle" && AtRest(body), $"ult: after it she shows '{Clip(body)}' at {Fit(body):0.###}x, not idle at 1x");
        Retire(body, pad);
    }

    /// <summary>A hit whose stun is too short for the loop: the flinch at once, held to the end
    /// of the stun, then the rest of hurt (the recovery), then idle.</summary>
    private async Task ProbeHurt()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start);
        float hp = body.CurrentHP;
        body.TakeHit(new HitInfo(20f, Vector2.Zero, ShortStun));
        Texture2D flinch = Sprite(body).Texture;
        Expect(body.CurrentHP < hp && Clip(body) == "hurt", $"hurt: a hit shows '{Clip(body)}', not hurt");
        Expect(IsFlinch(flinch), "hurt: the frame on show at the hit is not the flinch (frame 3 of Pixo_hurt)");
        Expect(Fit(body) > 1.05f, "hurt: the flinch is on show at the scale of the larger sheets");
        _timeline = new List<Look>();
        await Film(body, "hurt", 24);
        List<Look> looks = Reel();
        Expect(HeldWhileStunned(looks, flinch), $"hurt: a {ShortStun} s stun did not hold the flinch to its end");
        await Until(() => !(Clip(body) == "hurt" && Player(body).IsPlaying()), 240);
        await Ticks(6);
        Expect(Sprite(body).Texture != flinch && Clip(body) == "idle" && AtRest(body),
            $"hurt: after it she shows '{Clip(body)}' at {Fit(body):0.###}x, not idle at 1x");
        Retire(body, pad);
    }

    /// <summary>A hit whose stun lasts: the flinch at once, held for the hit-stop, then the stun
    /// loop, moving, for the rest of the stun, then the recovery from the flinch and idle. The
    /// film runs from the hit to idle.</summary>
    private async Task ProbeStun()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start);
        body.TakeHit(LongHit());
        Texture2D flinch = Sprite(body).Texture;
        Expect(Clip(body) == "hurt" && IsFlinch(flinch), $"stun: a hit shows '{Clip(body)}', not the flinch");
        Expect(body.InHitStop, "stun: the hit did not hold her (the test's own premise)");
        _timeline = new List<Look>();
        await Film(body, "stun", 40);              // the hit-stop, 0.8 s of stun, 1.1 s of recovery, idle
        List<Look> after = ExpectStunLoop("stun", Reel(), flinch, "Pixo_stun.png");
        bool recovers = after.Count > 4 && after.GetRange(0, 4).Exists(l => l.Clip == "hurt" && l.Frame == flinch);
        Expect(recovers, "stun: the recovery after the loop is not hurt from its flinch");
        await Until(() => !(Clip(body) == "hurt" && Player(body).IsPlaying()), 240);
        await Ticks(6);
        Expect(Clip(body) == "idle" && AtRest(body), $"stun: after the recovery she shows '{Clip(body)}' at {Fit(body):0.###}x, not idle at 1x");
        Retire(body, pad);
    }

    /// <summary>The line: a stun that leaves less than <see cref="CharacterController.StunClipMinSeconds"/>
    /// once the hit-stop lets go holds the flinch, whatever the hit-stop; one that leaves more
    /// after the longest hit-stop plays the loop.</summary>
    private async Task ProbeStunLine()
    {
        float line = CharacterController.StunClipMinSeconds;
        float loops = line + FeedbackTable.PlayerVictimMaxSeconds + 0.05f;
        foreach (float stun in new[] { 0.1f, line, loops })
        {
            (CharacterController body, VirtualPad pad) = await Spawn(Start);
            body.TakeHit(new HitInfo(20f, Vector2.Zero, stun));
            Texture2D flinch = Sprite(body).Texture;
            _timeline = new List<Look>();
            await Until(() => !Stunned(body), 120);
            await Ticks(2);
            List<Look> looks = Reel();
            bool looped = looks.Exists(l => l.Clip == StunClip);
            if (stun < loops)
                Expect(!looped && HeldWhileStunned(looks, flinch), $"stun line: a {stun:0.##} s stun did not hold the flinch (the loop showed: {looped})");
            else
                Expect(looped, $"stun line: a {stun:0.##} s stun did not play the loop");
            Retire(body, pad);
        }
    }

    /// <summary>The loop moves the pose and nothing else: a body in it is still shoved, and its
    /// buttons do nothing — no walk, no volley, no E — then or after.</summary>
    private async Task ProbeStunnedBody()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start);
        body.TakeHit(new HitInfo(20f, Vector2.Zero, LongStun));
        await Until(() => Clip(body) == StunClip, 60);
        Expect(Clip(body) == StunClip, $"stunned body: the loop never showed (the test's own premise; '{Clip(body)}')");
        float x = body.GlobalPosition.X;
        pad.Hold(ControlAction.MoveLeft);
        pad.Tap(ControlAction.Attack);
        pad.Tap(ControlAction.Skill2);
        await Ticks(8);
        Expect(Mathf.Abs(body.GlobalPosition.X - x) < Units.Px(0.05f),
            $"stunned body: holding left in the loop moved her {(body.GlobalPosition.X - x) / Units.Px(1f):0.##} m");
        pad.ReleaseAll();
        x = body.GlobalPosition.X;
        body.AddImpulse(new Vector2(Units.Px(8f), 0f));
        await Ticks(8);
        Expect(body.GlobalPosition.X > x + Units.Px(0.5f),
            $"stunned body: a shove moved her {(body.GlobalPosition.X - x) / Units.Px(1f):0.##} m in the loop");
        Expect(Clip(body) == StunClip && Stunned(body), $"stunned body: pressed and shoved in the loop, she shows '{Clip(body)}'");
        await Until(() => !Stunned(body), 120);
        await Ticks(4);
        Expect(Clip(body) == "hurt" && Player(body).SpeedScale < 1.01f,
            $"stunned body: after the stun she shows '{Clip(body)}' at speed {Player(body).SpeedScale:0.##}: a button pressed in it acted");
        Retire(body, pad);
    }

    /// <summary>A fighter without a stun clip keeps the rule as it was: her body with the clip
    /// taken out of its library holds the flinch for the whole of a long stun.</summary>
    private async Task ProbeNoStunClip()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start, withoutStunClip: true);
        Expect(!Player(body).HasAnimation(StunClip), "no stun clip: it is still in her library (the test's own premise)");
        body.TakeHit(new HitInfo(20f, Vector2.Zero, LongStun));
        Texture2D flinch = Sprite(body).Texture;
        _timeline = new List<Look>();
        await Until(() => !Stunned(body), 120);
        List<Look> looks = Reel();
        Expect(IsFlinch(flinch) && HeldWhileStunned(looks, flinch), $"no stun clip: a {LongStun} s stun did not hold the flinch to its end");
        // Read on the tick the stun ended: the body's frame that ended it has already run.
        Expect(Clip(body) == "hurt" && Player(body).IsPlaying() && Player(body).SpeedScale > 0f,
            $"no stun clip: after the stun she shows '{Clip(body)}' at speed {Player(body).SpeedScale:0.##}, not the recovery running on");
        Retire(body, pad);
    }

    private async Task ProbeRewind()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start);
        pad.Hold(ControlAction.MoveRight);         // a route to rewind: eight stored frames
        await Ticks(60);
        pad.ReleaseAll();
        pad.Hold(ControlAction.MoveLeft);
        await Ticks(60);
        pad.ReleaseAll();
        await Ticks(40);
        pad.Hold(ControlAction.Skill1);
        await Ticks(6);
        Expect(body.ControlsLocked && Clip(body) == "rewind", $"Shift: held, she shows '{Clip(body)}', not rewind");
        await Film(body, "rewind", 26);
        pad.ReleaseAll();
        await Until(() => !body.ControlsLocked, 240);
        await Ticks(30);
        Expect(Clip(body) == "idle" && AtRest(body), $"Shift: after it she shows '{Clip(body)}' at {Fit(body):0.###}x, not idle at 1x");
        Retire(body, pad);
    }

    private async Task ProbeSwim()
    {
        Vector2 pool = new(Units.Px(48f), FloorY - Units.Px(3f));
        var water = new SoftVolume
        {
            Position = pool, StagnationIndex = 0.55f, GravityScale = 0.35f, SinkSpeed = Units.Px(3f), Drag = 5f,
        };
        water.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(Units.Px(14f), Units.Px(6f)) } });
        water.AddChild(Slab(new Rect2(-Units.Px(7f), -Units.Px(3f), Units.Px(14f), Units.Px(6f)), new Color(0.25f, 0.55f, 0.85f, 0.35f)));
        AddChild(water);

        (CharacterController body, VirtualPad pad) = await Spawn(pool, settle: 1);
        await Until(() => Clip(body) == "swim_in", 30);   // the volume takes a tick or two to notice her
        Expect(Clip(body) == "swim_in", $"water: in it she shows '{Clip(body)}', not the swim lead-in");
        await Film(body, "swim", 12);
        pad.Hold(ControlAction.MoveRight);
        await Film(body, "swim_stroke", 12);
        pad.ReleaseAll();
        pad.Hold(ControlAction.MoveLeft);
        await Film(body, "swim_left", 10);
        pad.ReleaseAll();
        Expect(Clip(body) == "swim" && Player(body).IsPlaying(), $"water: after the lead-in she shows '{Clip(body)}', not the stroke");
        body.GlobalPosition = Start;               // out of the water
        await Ticks(60);
        Expect(Clip(body) == "idle" && AtRest(body), $"water: out of it she shows '{Clip(body)}' at {Fit(body):0.###}x, not idle at 1x");
        Retire(body, pad);
        water.QueueFree();
    }

    /// <summary>Death in a held flinch (a short stun: the player held at speed 0) and in the
    /// stun loop: both show the death clip at speed 1, to its end; a respawn shows idle.</summary>
    private async Task ProbeDeath()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start);
        body.TakeHit(new HitInfo(10f, Vector2.Zero, ShortStun));   // stunned: the player is held at speed 0
        await Ticks(4);
        Expect(Mathf.IsZeroApprox(Player(body).SpeedScale), "death: a short stun's flinch is not held (the test's own premise)");
        body.TakeHit(new HitInfo(9999f));
        Expect(Clip(body) == "dead" && Player(body).IsPlaying() && Mathf.IsEqualApprox(Player(body).SpeedScale, 1f),
            $"death: dying in a held flinch shows '{Clip(body)}' at speed {Player(body).SpeedScale:0.##}, not dead at 1");
        await Film(body, "dead", 30);
        await Ticks(120);
        Expect(Clip(body) == "dead" && !Player(body).IsPlaying() && AtRest(body), "death: the death clip did not end and hold its last frame");
        body.Respawn();
        await Ticks(10);
        Expect(Clip(body) == "idle" && Player(body).IsPlaying(), $"death: back alive she shows '{Clip(body)}', not idle");
        Retire(body, pad);

        (body, pad) = await Spawn(Start);
        body.TakeHit(new HitInfo(10f, Vector2.Zero, LongStun));
        await Until(() => Clip(body) == StunClip, 60);
        Expect(Clip(body) == StunClip && Player(body).SpeedScale > 0f, $"death: the loop never showed (the test's own premise; '{Clip(body)}')");
        // A hit that kills shows the flinch first; a hazard tick does not: she dies out of the loop.
        body.ApplyHazard(9999f, Vector2.Zero);
        Expect(Clip(body) == "dead" && Player(body).IsPlaying() && Mathf.IsEqualApprox(Player(body).SpeedScale, 1f),
            $"death: dying in the stun loop shows '{Clip(body)}' at speed {Player(body).SpeedScale:0.##}, not dead at 1");
        await Ticks(200);
        Expect(Clip(body) == "dead" && !Player(body).IsPlaying() && AtRest(body), "death: after the loop, the death clip did not end and hold its last frame");
        Retire(body, pad);
    }

    /// <summary>Every clip that was on show, at the size its sheet needs: the scene's scale for
    /// the older sheets, a larger one for the smaller sheets.</summary>
    private void CheckFits()
    {
        foreach ((string clip, (float min, float max)) in _fits)
        {
            bool right = Fitted.Contains(clip)
                ? min > 1.05f && Mathf.IsEqualApprox(min, max)
                : Mathf.IsEqualApprox(min, 1f) && Mathf.IsEqualApprox(max, 1f);
            Expect(right, $"size: '{clip}' was on show at {min:0.###}x to {max:0.###}x of the scene's scale");
        }
        foreach (string clip in Library)
            Expect(_fits.ContainsKey(clip), $"states: '{clip}' was never on show");
    }

    /// <summary>The stun rule is the base class's, so it reaches the other fighter with a stun
    /// clip. Pomegraknight's has four frames and he has no hurt clip: a short stun holds the
    /// frame on show, as before; a long one holds it for the hit-stop, then loops his clip for
    /// the rest of the stun, longer than the clip, and his animator picks idle after it.</summary>
    private async Task ProbePomegraknight()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start, scene: PomegraknightPath);
        AnimationPlayer player = Player(body);
        Expect(player.HasAnimation(StunClip) && player.GetAnimation(StunClip).LoopMode != Animation.LoopModeEnum.None,
            "Pomegraknight: his stun clip does not loop");
        Expect(Clip(body) == "idle" && player.IsPlaying(), $"Pomegraknight: at rest he shows '{Clip(body)}', not idle");

        body.TakeHit(new HitInfo(20f, Vector2.Zero, ShortStun));
        Texture2D atHit = Sprite(body).Texture;
        _timeline = new List<Look>();
        await Until(() => !Stunned(body), 120);
        await Ticks(4);
        List<Look> looks = Reel();
        Expect(!looks.Exists(l => l.Clip == StunClip) && HeldWhileStunned(looks, atHit),
            $"Pomegraknight: a {ShortStun} s stun did not hold the frame on show");
        Expect(Clip(body) == "idle" && player.IsPlaying(), $"Pomegraknight: after a short stun he shows '{Clip(body)}', not idle");
        await Ticks(60);

        body.TakeHit(LongHit());
        atHit = Sprite(body).Texture;
        _timeline = new List<Look>();
        await Film(body, "pome_stun", 30);         // the hit-stop, 0.8 s of stun, idle
        List<Look> after = ExpectStunLoop("Pomegraknight", Reel(), atHit, "pome_stun.png");
        Expect(after.Count > 4 && after.GetRange(2, after.Count - 2).TrueForAll(l => l.Clip == "idle" && l.Playing),
            "Pomegraknight: after the loop his animator did not pick idle");

        // Killed in the loop: his kit starts no death clip, so the loop holds its frame, as a
        // body killed in a held stun is held.
        body.TakeHit(LongHit());
        await Until(() => Clip(body) == StunClip && !body.InHitStop, 60);
        await Ticks(6);
        body.TakeHit(new HitInfo(99999f));
        Texture2D atDeath = Sprite(body).Texture;
        await Ticks(30);
        Expect(body.IsDefeated && Clip(body) == StunClip && Mathf.IsZeroApprox(player.SpeedScale) && Sprite(body).Texture == atDeath,
            $"Pomegraknight: killed in the loop he shows '{Clip(body)}' at speed {player.SpeedScale:0.##}, not its frame held");
        Retire(body, pad);
    }

    // ---------------------------------------------------------------- loops drawn from the idle pose

    /// <summary>The stun rule on a fighter with no hurt clip, whose stun loop Rika drew from its
    /// idle pose at another body size (PumpKing, BOSS PumpKing, Sifu Pangda): its library is
    /// drawn at one size (<see cref="ExpectOneBodySize"/>); a short stun holds the frame on show;
    /// a long one holds it for the hit-stop, then loops, longer than the clip, at its ratio, and
    /// the animator picks idle after it, at 1x. The body is left standing for the fighter's own
    /// probes.</summary>
    private async Task<(CharacterController, VirtualPad)> ProbeLoopFromIdle(string who, string scene, string sheet, string film)
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start, scene: scene);
        AnimationPlayer player = Player(body);
        ExpectOneBodySize(who, player);
        Expect(Clip(body) == "idle" && player.IsPlaying(), $"{who}: at rest shows '{Clip(body)}', not idle");

        body.TakeHit(new HitInfo(20f, Vector2.Zero, ShortStun));
        Texture2D atHit = Sprite(body).Texture;
        int cellAtHit = Sprite(body).Frame;
        _timeline = new List<Look>();
        await Until(() => !Stunned(body), 120);
        await Ticks(4);
        List<Look> looks = Reel();
        Expect(!looks.Exists(l => l.Clip == StunClip) && HeldWhileStunned(looks, atHit, cellAtHit),
            $"{who}: a {ShortStun} s stun did not hold the frame on show");
        Expect(Clip(body) == "idle" && player.IsPlaying() && AtRest(body),
            $"{who}: after a short stun shows '{Clip(body)}' at {Fit(body):0.###}x, not idle at 1x");
        await Ticks(60);

        body.TakeHit(LongHit());
        atHit = Sprite(body).Texture;
        cellAtHit = Sprite(body).Frame;
        _timeline = new List<Look>();
        await Film(body, film, 30);                // the hit-stop, 0.8 s of stun, idle
        List<Look> after = ExpectStunLoop(who, Reel(), atHit, sheet, cellAtHit, StunFit(player));
        Expect(after.Count > 4 && after.GetRange(2, after.Count - 2).TrueForAll(
                l => l.Clip == "idle" && l.Playing && Mathf.IsEqualApprox(l.Scale, _restScale)),
            $"{who}: after the loop the animator did not pick idle at 1x");
        return (body, pad);
    }

    /// <summary>PumpKing. His head is a sprite of its own on his collar: through the loop it rides
    /// on the sway the clip keys frame by frame (mirrored when he faces left), it blinks with his
    /// body, and after it is back where it stood. A soul has no stun pose: a stunned soul holds its
    /// frame, and a soul that begins inside the loop puts a frame of its own on show at once and
    /// holds it to the end of the stun.</summary>
    private async Task ProbePumpKing()
    {
        (CharacterController body, VirtualPad pad) = await ProbeLoopFromIdle("PumpKing", PumpKingPath, "Pump_stun.png", "pump_stun");
        ExpectNeckKeys(Player(body));

        pad.Hold(ControlAction.MoveLeft);
        await Ticks(6);
        pad.ReleaseAll();
        await Until(() => Clip(body) == "idle", 120);
        await Ticks(20);
        Expect(Sprite(body).FlipH && Clip(body) == "idle", $"PumpKing: walking left did not leave him facing left at rest (the test's own premise; '{Clip(body)}')");
        // A shove, so the hit opens his i-frames and his body blinks through the stun.
        body.TakeHit(new HitInfo(20f, new Vector2(-Units.Px(2f), 0f), LongStun) { Weight = HitWeight.Heavy });
        _timeline = new List<Look>();
        _heads = new List<HeadLook>();
        await Until(() => !Stunned(body), 120);
        await Ticks(6);
        List<Look> looks = Reel();
        List<HeadLook> heads = _heads;
        _heads = null;
        List<HeadLook> inLoop = heads.FindAll(h => h.Clip == StunClip && h.Stunned);
        var sways = new HashSet<Vector2>();
        foreach (HeadLook h in inLoop) sways.Add(h.Sway);
        Expect(looks.Exists(l => l.Clip == StunClip) && inLoop.Count >= 8 && inLoop.TrueForAll(h => h.Flip),
            $"PumpKing: the loop did not show facing left (the test's own premise; {Describe(looks)})");
        Expect(sways.Count >= 3, $"PumpKing: his collar took {sways.Count} place(s) in the loop: the head did not follow it");
        HeadLook off = heads.Find(h => !h.Head.IsEqualApprox(OnCollar(h)));
        Expect(off == default, $"PumpKing: his head stood at {off.Head} with the collar's sway {off.Sway} ('{off.Clip}', facing left {off.Flip}), not at {OnCollar(off)}");
        Expect(heads.Exists(h => h.Stunned && !h.BodyVisible) && heads.TrueForAll(h => h.HeadVisible == h.BodyVisible),
            "PumpKing: his head did not blink with his body through the stun");
        HeadLook last = heads.Count > 0 ? heads[^1] : default;
        Expect(last.Clip == "idle" && last.Sway == Vector2.Zero && last.Head.IsEqualApprox(_headRest),
            $"PumpKing: after the loop his head stands at {last.Head} ('{last.Clip}'), not at {_headRest}");
        Retire(body, pad);

        // A soul is not stunned (v0.15): Soul Form is invincible and has no windup, so a long
        // stun never lands on one, and his head is gone — the soul clip plays on, headless.
        (body, pad) = await Spawn(Start, scene: PumpKingPath);
        var king = (PumpKing)body;
        pad.Tap(ControlAction.Skill1);
        await Until(() => king.CurrentState == PumpKing.PKState.Soul, 30);
        await Ticks(10);
        Expect(king.CurrentState == PumpKing.PKState.Soul && Clip(body) == "soul",
            $"PumpKing: Shift did not make him a soul (the test's own premise; '{Clip(body)}')");
        float hpBefore = body.CurrentHP;
        body.TakeHit(LongHit());
        _timeline = new List<Look>();
        _heads = new List<HeadLook>();
        await Ticks(20);
        List<Look> soulLooks = Reel();
        List<HeadLook> soulHeads = _heads;
        _heads = null;
        Expect(!Stunned(body) && Mathf.IsEqualApprox(body.CurrentHP, hpBefore),
            "PumpKing: a long stun landed on his soul; Soul Form is invincible");
        Expect(soulLooks.TrueForAll(l => l.Clip == "soul") && Player(body).IsPlaying(),
            $"PumpKing: a soul hit by a stun did not go on playing the soul clip ({Describe(soulLooks)})");
        Expect(soulHeads.TrueForAll(h => !h.HeadVisible), "PumpKing: his head showed on his soul; Shift burst it");
        Retire(body, pad);

        await ProbeHeadOnTheBody();
    }

    /// <summary>The head on the body (v0.15 round 2, PumpKing.Neck.cs): at every pump stage his jaw
    /// stands on its seat — the head grows up and out, never into the coat — and the seat rides the
    /// collar's keys in every clip; the collar's front is the body's own frame, drawn over the head
    /// while it is on; and a jump leaves the head behind no more than its cap, then it settles.</summary>
    private async Task ProbeHeadOnTheBody()
    {
        (CharacterController body, VirtualPad pad) = await Spawn(Start, scene: PumpKingPath);
        var king = (PumpKing)body;
        Sprite2D head = king.GetNode<Sprite2D>("NeckHead");
        await Ticks(30);
        float tops0 = king.NeckHeadTop;
        float worst = 0f, rise = 0f;
        for (int stage = 0; stage <= 5; stage++)
        {
            if (stage > 0)
            {
                // Tap only when the pump is ready: its own 0.5 s cooldown is 30 ticks, the same as
                // the wait below, so a tap timed by ticks alone was refused now and then (v0.15.12).
                await Until(() => king.PumpReady, 60);
                pad.Tap(ControlAction.Skill2);
                await Until(() => king.PumpStacks == stage, 60);
                await Ticks(30);
            }
            worst = Mathf.Max(worst, king.NeckJaw.DistanceTo(king.NeckSeat));
            Expect(king.PumpStacks == stage, $"PumpKing: he did not pump to {stage} (the test's own premise)");
            Expect(king.NeckJaw.DistanceTo(king.NeckSeat) < 0.05f,
                $"PumpKing: at {stage} pump(s), standing, his jaw is {king.NeckJaw.DistanceTo(king.NeckSeat):0.00} px off its seat");
            rise = tops0 - king.NeckHeadTop;
        }
        Expect(rise > 30f, $"PumpKing: five pumps raised the top of his head {rise:0} px; a head grown about its jaw grows up (~40 px)");
        Sprite2D front = king.CollarFront;
        Expect(front != null && front.Texture == Sprite(king).Texture && front.GetParent<Sprite2D>().Visible == head.Visible,
            "PumpKing: the collar's front must be the body's own frame, shown while his head is on");

        // The seat rides the collar's keys in every clip: the jump keys it through its tuck.
        pad.Tap(ControlAction.Jump);
        var seats = new HashSet<float>();
        float lag = 0f;
        for (int i = 0; i < 70; i++)
        {
            await Ticks(1);
            seats.Add(Mathf.Snapped(king.NeckSeat.Y, 0.5f));
            lag = Mathf.Max(lag, king.NeckLife.Lag.Length());
        }
        Expect(seats.Count >= 4, $"PumpKing: through a jump his seat took {seats.Count} height(s); the jump clip keys the collar");
        Expect(lag > 0.5f && lag <= PumpKing.NeckLagMaxPx + 0.01f, $"PumpKing: a jump left his head {lag:0.00} px behind; it must lag, at most {PumpKing.NeckLagMaxPx} px");
        await Ticks(40);
        Expect(king.NeckJaw.DistanceTo(king.NeckSeat) < 0.1f, "PumpKing: standing again, his head did not settle on its seat");
        GD.Print($"  anim     PumpKing head  jaw on its seat at every stage (worst {worst:0.00} px) · five pumps raise its top {rise:0} px · the seat takes {seats.Count} heights through a jump · a jump leaves it {lag:0.0} px behind, then it settles");
        Retire(body, pad);
    }

    /// <summary>BOSS PumpKing is PumpKing on the Foe side, made from his scene: the same loop.</summary>
    private async Task ProbeBossPumpKing()
    {
        (CharacterController body, VirtualPad pad) = await ProbeLoopFromIdle("BOSS PumpKing", BossPumpKingPath, "Pump_stun.png", "boss_pump_stun");
        Expect(body.Side == CombatSide.Foe, "BOSS PumpKing: he is not on the Foe side (the test's own premise)");
        Retire(body, pad);
    }

    /// <summary>Sifu Pangda: his clips cut a sheet by hframes and vframes, his loop too.</summary>
    private async Task ProbeSifuPangda()
    {
        (CharacterController body, VirtualPad pad) = await ProbeLoopFromIdle("Sifu Pangda", SifuPangdaPath, "Sifu_stun.png", "sifu_stun");
        Retire(body, pad);
    }

    /// <summary>Where PumpKing's head belongs in a frame: where it stood when he was made, moved by
    /// his collar's sway (pixels of his reference sheet, times the scene's scale), mirrored
    /// when he faces left.</summary>
    private Vector2 OnCollar(HeadLook h) =>
        _headRest + new Vector2(h.Flip ? -h.Sway.X : h.Sway.X, h.Sway.Y) * _restScale;

    /// <summary>A library drawn at two body sizes: every clip keys its size ratio once, the stun
    /// loop a ratio and every other clip 1, and the loop's body times its ratio is as tall as the
    /// idle's, so the fighter is drawn at one size whatever it shows.</summary>
    private void ExpectOneBodySize(string who, AnimationPlayer player)
    {
        bool looped = player.HasAnimation(StunClip) && player.GetAnimation(StunClip).LoopMode != Animation.LoopModeEnum.None;
        Expect(looped, $"{who}: the stun clip is missing or does not loop");
        if (!player.HasAnimation(StunClip)) return;
        foreach (StringName name in player.GetAnimationList())
        {
            Animation clip = player.GetAnimation(name);
            int fit = clip.FindTrack(".:SpriteFit", Animation.TrackType.Value);
            bool keyed = fit >= 0 && clip.TrackGetKeyCount(fit) == 1;
            Expect(keyed, $"{who}: '{name}' does not key its size ratio (SpriteFit)");
            if (!keyed) continue;
            float ratio = clip.TrackGetKeyValue(fit, 0).AsSingle();
            Expect(name == StunClip ? ratio > 1.05f : Mathf.IsEqualApprox(ratio, 1f), $"{who}: '{name}' keys the size ratio {ratio:0.###}");
        }
        float idle = BodyHeight(FirstFrame(player.GetAnimation("idle")));
        float stun = BodyHeight(FirstFrame(player.GetAnimation(StunClip)));
        float drawn = stun * StunFit(player);
        Expect(idle > 0f && Mathf.Abs(drawn / idle - 1f) < 0.02f,
            $"{who}: the loop's body is drawn {drawn:0.#} px tall to the idle's {idle:0.#} (its ratio {StunFit(player):0.####})");
    }

    /// <summary>PumpKing's clips all key his collar's sway (v0.15 round 2, PumpKing.Neck.cs): every
    /// clip his head rides — idle, walk, jump and the stun loop — keys it on each of its frames,
    /// measured on the sheets (Tools/pumpking_head/neck_rig.py); the soul, headless, and RESET key
    /// it once, at rest.</summary>
    private void ExpectNeckKeys(AnimationPlayer player)
    {
        foreach (StringName name in player.GetAnimationList())
        {
            Animation clip = player.GetAnimation(name);
            int sway = clip.FindTrack(".:NeckSway", Animation.TrackType.Value);
            Expect(sway >= 0 && clip.TrackGetKeyCount(sway) > 0, $"PumpKing: '{name}' does not key his collar's sway (NeckSway)");
            if (sway < 0) continue;
            var values = new HashSet<Vector2>();
            for (int key = 0; key < clip.TrackGetKeyCount(sway); key++) values.Add(clip.TrackGetKeyValue(sway, key).AsVector2());
            if (name == StunClip || name == "idle" || name == "walk" || name == "jump")
            {
                int frames = clip.FindTrack("Sprite2D:texture", Animation.TrackType.Value);
                Expect(frames >= 0 && clip.TrackGetKeyCount(sway) == clip.TrackGetKeyCount(frames) && values.Count >= 3,
                    $"PumpKing: '{name}' keys the sway {clip.TrackGetKeyCount(sway)} time(s), {values.Count} value(s), not once a frame");
            }
            else
            {
                Expect(values.Count == 1 && values.Contains(Vector2.Zero), $"PumpKing: '{name}' moves his collar");
            }
        }
    }

    private static float StunFit(AnimationPlayer player)
    {
        if (!player.HasAnimation(StunClip)) return 1f;
        Animation clip = player.GetAnimation(StunClip);
        int fit = clip.FindTrack(".:SpriteFit", Animation.TrackType.Value);
        return fit >= 0 && clip.TrackGetKeyCount(fit) > 0 ? clip.TrackGetKeyValue(fit, 0).AsSingle() : 1f;
    }

    /// <summary>The sheet and the rectangle of it that a clip's first key shows: an AtlasTexture's
    /// region, or a cell of a sheet cut by hframes and vframes (Sifu Pangda's clips).</summary>
    private static (Texture2D Sheet, Rect2 Region) FirstFrame(Animation clip)
    {
        int texture = clip.FindTrack("Sprite2D:texture", Animation.TrackType.Value);
        var first = clip.TrackGetKeyValue(texture, 0).As<Texture2D>();
        if (first is AtlasTexture atlas) return (atlas.Atlas, atlas.Region);
        int Key(string property, int none)
        {
            int track = clip.FindTrack($"Sprite2D:{property}", Animation.TrackType.Value);
            return track >= 0 ? clip.TrackGetKeyValue(track, 0).AsInt32() : none;
        }
        int across = Key("hframes", 1), down = Key("vframes", 1), cell = Key("frame", 0);
        Vector2 size = first.GetSize() / new Vector2(across, down);
        return (first, new Rect2(new Vector2(cell % across, cell / across) * size, size));
    }

    /// <summary>How tall the body is in a frame, in its sheet's pixels: the rows with any alpha.
    /// Read from the PNG on disk, not from the imported texture.</summary>
    private static float BodyHeight((Texture2D Sheet, Rect2 Region) frame)
    {
        if (frame.Sheet == null) return 0f;
        Image image = Image.LoadFromFile(ProjectSettings.GlobalizePath(frame.Sheet.ResourcePath));
        if (image == null || image.IsEmpty()) return 0f;
        Rect2 r = frame.Region;
        var cell = new Rect2I((int)r.Position.X, (int)r.Position.Y, (int)r.Size.X, (int)r.Size.Y);
        return image.GetRegion(cell).GetUsedRect().Size.Y;
    }

    // ---------------------------------------------------------------- reading a stun

    /// <summary>The long stun of the filmed probes. Heavy, so its hit-stop (about 0.12 s) spans
    /// several frames even headless, where a frame is drawn every two or three ticks.</summary>
    private static HitInfo LongHit() => new(20f, Vector2.Zero, LongStun) { Weight = HitWeight.Heavy };

    /// <summary>A long stun, frame by frame from the hit: the frame on show at the hit held for
    /// the hit-stop, then the stun clip playing, and moving through its sheet, for the rest of
    /// the stun, at its size ratio when one is given. A cell of -1 compares textures only.
    /// Returns the looks after the stun.</summary>
    private List<Look> ExpectStunLoop(string who, List<Look> looks, Texture2D atHit, string sheet,
        int cellAtHit = -1, float fit = float.NaN)
    {
        int i = 0;
        bool held = true;
        for (; i < looks.Count && looks[i].HitStop; i++)
            held &= Shows(looks[i], atHit, cellAtHit) && (i == 0 || Mathf.IsZeroApprox(looks[i].Speed));
        // The first look is from before the body's frame ran: a hold needs one more.
        Expect(i > 1 && held, $"{who}: the frame on show at the hit was not held for the hit-stop ({i} frames)");

        int start = i;
        while (i < looks.Count && looks[i].Stunned) i++;
        // The frame the stop let go in, and the next, may still show what was held.
        List<Look> loop = looks.GetRange(start, i - start);
        List<Look> shown = loop.Count > 2 ? loop.GetRange(2, loop.Count - 2) : new List<Look>();
        Expect(shown.Count >= 8 && shown.TrueForAll(l => l.Clip == StunClip && l.Playing && l.Speed > 0f),
            $"{who}: the stun clip did not play through the rest of the stun ({Describe(loop)})");
        var frames = new HashSet<(Texture2D, int)>();
        foreach (Look look in shown) frames.Add((look.Frame, look.Cell));
        Expect(frames.Count >= 3, $"{who}: the stun showed {frames.Count} frame(s) in {shown.Count}: it did not move");
        Expect(shown.TrueForAll(l => SheetOf(l.Frame).EndsWith(sheet)),
            $"{who}: a frame on show in the stun is not on {sheet}");
        if (!float.IsNaN(fit))
            Expect(shown.TrueForAll(l => Mathf.Abs(l.Scale / _restScale - fit) < 0.001f),
                $"{who}: the loop was not drawn at its size ratio {fit:0.####}");
        return looks.GetRange(i, looks.Count - i);
    }

    /// <summary>Whether every frame drawn while stunned showed <paramref name="held"/> (and, unless
    /// it is -1, the sheet's <paramref name="cell"/>) with the player stopped (the first look may
    /// be from before the body's frame ran).</summary>
    private static bool HeldWhileStunned(List<Look> looks, Texture2D held, int cell = -1)
    {
        bool any = false;
        for (int i = 0; i < looks.Count; i++)
        {
            if (!looks[i].Stunned) continue;
            any = true;
            if (!Shows(looks[i], held, cell) || (i > 0 && !Mathf.IsZeroApprox(looks[i].Speed))) return false;
        }
        return any;
    }

    private static bool Shows(Look look, Texture2D frame, int cell) => look.Frame == frame && (cell < 0 || look.Cell == cell);

    /// <summary>The sheet a frame is cut from: an AtlasTexture's atlas, or the texture itself.</summary>
    private static string SheetOf(Texture2D frame) =>
        frame is AtlasTexture { Atlas: not null } atlas ? atlas.Atlas.ResourcePath : frame?.ResourcePath ?? "";

    private static string Describe(List<Look> looks)
    {
        var parts = new List<string>();
        foreach (Look l in looks) parts.Add($"{l.Clip}{(l.Playing ? "" : "!")}@{l.Speed:0.#}");
        return parts.Count == 0 ? "no frame in it" : string.Join(" ", parts.Count > 12 ? parts.GetRange(0, 12) : parts);
    }

    private List<Look> Reel()
    {
        List<Look> looks = _timeline ?? new List<Look>();
        _timeline = null;
        return looks;
    }

    private static bool IsFlinch(Texture2D frame) =>
        frame is AtlasTexture { Atlas: not null } first && first.Atlas.ResourcePath.EndsWith("Pixo_hurt.png")
        && first.Region.Position == new Vector2(768f, 0f);

    private static bool Stunned(CharacterController body) => (body.FeedbackState & FeedbackState.Stunned) != 0;

    private static Look LookAt(CharacterController body) => new(
        Clip(body), Sprite(body).Texture, Player(body).SpeedScale, Player(body).IsPlaying(), Stunned(body), body.InHitStop,
        Sprite(body).Frame, Sprite(body).Scale.X);

    // ---------------------------------------------------------------- stage and helpers

    private async Task<(CharacterController, VirtualPad)> Spawn(
        Vector2 at, int settle = 40, string scene = ScenePath, bool withoutStunClip = false)
    {
        if (GetNodeOrNull("Floor") == null)
        {
            var floor = new StaticBody2D { Name = "Floor", Position = new Vector2(Units.Px(30f), FloorY + Units.Px(2f)), CollisionLayer = 0, CollisionMask = 0 };
            floor.SetCollisionLayerValue(Units.LayerGround, true);
            floor.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(Units.Px(60f), Units.Px(4f)) } });
            floor.AddChild(Slab(new Rect2(-Units.Px(30f), -Units.Px(2f), Units.Px(60f), Units.Px(4f)), new Color(0.22f, 0.23f, 0.27f)));
            for (int metre = -30; metre <= 30; metre += 2)   // something to move against
                floor.AddChild(Slab(new Rect2(Units.Px(metre), -Units.Px(2f), Units.ViewPx(2f), Units.Px(0.4f)), new Color(0.5f, 0.52f, 0.58f)));
            AddChild(floor);
        }
        var body = ResourceLoader.Load<PackedScene>(scene).Instantiate<CharacterController>();
        if (withoutStunClip) TakeOutStunClip(body);
        AddChild(body);
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        var pad = new VirtualPad();
        body.UseControls(pad);
        _pads.Add(pad);
        if (_shots != null) body.ShowDebugRanges = false;
        _restScale = Sprite(body).Scale.X;     // read before any clip has played
        _headRest = body is PumpKing restKing ? restKing.NeckSeat : Vector2.Zero;   // his seat at rest
        _watched = body;
        _watchedIsHer = scene == ScenePath;    // her clip sizes are measured; another fighter's are not hers
        _lastClip = "";
        _eye?.MakeCurrent();
        await Ticks(settle);
        return (body, pad);
    }

    /// <summary>Give a body, before it enters the tree, a library of its own without the stun
    /// clip (the scene's library is shared with every other body made from it).</summary>
    private static void TakeOutStunClip(CharacterController body)
    {
        AnimationPlayer player = Player(body);
        AnimationLibrary all = player.GetAnimationLibrary("");
        var bare = new AnimationLibrary();
        foreach (StringName name in all.GetAnimationList())
            if (name != StunClip) bare.AddAnimation(name, all.GetAnimation(name));
        player.RemoveAnimationLibrary("");
        player.AddAnimationLibrary("", bare);
    }

    private void FollowHer()
    {
        if (IsInstanceValid(_watched)) _eye.GlobalPosition = _watched.GlobalPosition;
    }

    private static void HideRouteMarker(Node child)
    {
        if (child is PapelPicadoTrail marker) marker.Modulate = Colors.Transparent;
    }

    public override void _ExitTree()
    {
        if (_eye != null) RenderingServer.FramePreDraw -= FollowHer;
    }

    private void Retire(CharacterController body, VirtualPad pad)
    {
        _watched = null;
        _timeline = null;
        _pads.Remove(pad);
        body.QueueFree();
    }

    private static Polygon2D Slab(Rect2 rect, Color colour) => new()
    {
        Color = colour,
        ZIndex = -1,
        Polygon = new[] { rect.Position, new Vector2(rect.End.X, rect.Position.Y), rect.End, new Vector2(rect.Position.X, rect.End.Y) },
    };

    private static AnimationPlayer Player(Node body) => body.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
    private static Sprite2D Sprite(Node body) => body.GetNode<Sprite2D>("Sprite2D");
    private static string Clip(Node body) => Player(body).AssignedAnimation;
    private float Fit(Node body) => Sprite(body).Scale.X / _restScale;
    private bool AtRest(Node body) => Mathf.IsEqualApprox(Fit(body), 1f);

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

    private async Task Until(System.Func<bool> done, int atMost)
    {
        for (int i = 0; i < atMost && !done(); i++) await Ticks(1);
    }

    /// <summary>Let a state run for <paramref name="frames"/> steps of a few ticks; with
    /// <c>--shots</c>, in a window, save the square of screen around her at each step.</summary>
    private async Task Film(CharacterController body, string state, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            await Ticks(FilmEveryTicks);
            if (_shots == null) continue;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Image screen = GetViewport().GetTexture().GetImage();
            if (screen == null) continue;
            // Around where she was DRAWN, not the middle of the screen: in the frame of a Shift
            // jump the eye is still where she was.
            float perDesignPixel = screen.GetWidth() / 1152f;
            int side = Mathf.Min(screen.GetHeight(), Mathf.RoundToInt(ShotSide * perDesignPixel));
            Vector2 drawn = body.GetGlobalTransformWithCanvas().Origin * perDesignPixel;
            var corner = new Vector2I(
                Mathf.Clamp(Mathf.RoundToInt(drawn.X) - side / 2, 0, screen.GetWidth() - side),
                Mathf.Clamp(Mathf.RoundToInt(drawn.Y) - side / 2, 0, screen.GetHeight() - side));
            Image square = screen.GetRegion(new Rect2I(corner, new Vector2I(side, side)));
            square.SavePng(Path.Combine(_shots, $"{state}_{i:00}.png"));
        }
    }
}
