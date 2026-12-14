namespace Fableland.Bosses.Dev;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Missions;
using Fableland.Run;
using Fableland.Realms;
using Fableland.MapCreation.Runtime;

/// <summary>
/// Headless check for the boss-fight system (40-QA.md §2, FOES.gdd §8):
///
///     Godot --headless --path . res://Scenes/Bosses/BossFightCheck.tscn      # exit 0 = clean
///
/// 1. Pure logic — the virtual pad's edges, the rule scheduler, the boss table.
/// 2. Content — every boss row's scene is a Foe-side boss fighter with no camera.
/// 3. Physics, on a stage built from plain colliders: PumpKing's head bounces, rolls and
///    stops on the flat and runs a slope at its roll cap; a fighter walking a slope keeps its
///    feet on it; a boss is hit by the player's side and hits the player's side, and only
///    those; in a sea each side swims on its own controller only — the player's Up / Down
///    leave a boss sinking, and his pad's leave the player sinking (v0.11.1); and each of
///    the boss's rules does its own job in the one situation it is for
///    (back to his perch on foot and by jumping, facing the player, setting his head off
///    beside them, calling it back when it has rolled past).
/// 4. The fight — the real Arena scene, staged the way debug mode stages it, on the map the
///    run's own selection deals: the boss opens on its perch, bowls its head down the slope
///    at a player who stands still, and beating it resolves the mission and recruits it.
/// 5. Zone 6's own kits, and PumpKing's ultimate, the Black Prison (PumpKing.gdd): its second
///    of warning touches nobody; for four seconds a foe inside walks at half speed, jumps
///    half as high, starts no skill and is blind past one cell, while one outside is
///    untouched; a pumpkin every half second; the recast blinks him into the mouth for his
///    head's biggest blast; the cast range holds; and on either side — a BOSS PumpKing's
///    prison holds the player (silenced, slowed, low jumps, the view darkened), the player's
///    holds a boss (silenced, and his brain loses the player).
/// 8. BOSS Cleopastar (v0.21.4, FOES.gdd §8.3d; `BossFightCheck.Cleopastar.cs`): the rule read through her
///    file; each of her rules on a stage (she closes to her reach and throws after her tell, her stars on the
///    Foe side and never the player's Cleopastar's; she backs away and vaults a player who corners her; Nut's
///    Decree sends her stars at rest at the player; the Eye of Ra makes a sun by them and flares it; the Duat
///    Gate: she dives in, lays lasers through her way out and bursts out); and her fight on Starland's boss
///    arena, to the recruit.
/// 7. BOSS Pixolotl (v0.19.3, FOES.gdd §8.3c; `BossFightCheck.Pixolotl.cs`): the rule read through her
///    file; each of her rules on a stage (she closes to her reach and fires after her tell, on the Foe side;
///    she backs away and vaults a player who corners her; RANIBOBER traps a player on her garland, pops one
///    beside her and carries her off from one in her face; Sobrecarga; ledges; Camino de Cempasúchil); and
///    her fight on the Forgotten's boss arena, kept off by her and RANIBOBER, to the recruit.
/// 6. BOSS Pomegraknight (v0.19.0, FOES.gdd §8.3b; `BossFightCheck.Pomegraknight.cs`): the rule
///    every realm boss follows, read through her file; each of her rules on a stage (she closes on
///    a player and cuts only after her tell; Blush and the Fire Tornado kept on the player; her seeds
///    at a player out of reach, held for a player on a ledge across the arena; up a ledge and down
///    through it; the Grenade); and her fight on each Vanilla Kingdom boss map, to the recruit.
///
/// Like the map content check it drives the game's own input actions and reads positions.
/// Each failure prints on its own `FAIL` line; measured numbers print as `boss` lines and
/// are the ones to quote in a design doc.
/// </summary>
public partial class BossFightCheck : Node
{
    private readonly List<string> _problems = new();
    private int _checks;

    /// <summary>The simulation runs this many times faster than real time; each physics
    /// tick still advances exactly 1/60 s of game time (KNOWLEDGE v0.10.9).</summary>
    private const int SpeedUp = 8;
    private const float Tick = 1f / 60f;

    /// <summary>One design pixel (1/32 m) in world pixels. The stages of this check were laid
    /// out in typed pixels when a pixel was 1/32 m; a number written `3000f * Dp` is that
    /// same place, in metres, at any density.</summary>
    private const float Dp = Units.WorldPerViewPixel;

    /// <summary>Pads a probe presses that no boss brain steps (a player-side fighter's): this
    /// node runs before the stage it owns, so a tap is seen by the body that same frame.</summary>
    private readonly List<VirtualPad> _pads = new();

    /// <summary>The process frames run so far, and the game time they carried (the sum of their deltas): the clock of
    /// everything that steps once a frame — a fighter's cooldowns and ult ring, a boss brain's decisions (v0.22.14).
    /// This node runs before the stage, so a body's cue reads it with its own frame counted, and a probe reading it
    /// between two physics ticks sees every frame the stage has had.</summary>
    private long _frames;
    private double _frameSeconds;

    public override void _Process(double delta)
    {
        _frames++;
        _frameSeconds += delta;
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    public override async void _Ready()
    {
        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            RunLogicSelfTests();
            CheckBossContent();
            PrepareRealmSpaces();

            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(1);          // every stage starts at the same point of a tick
            await ProbeHeadBurstsOnContact();
            await ProbeVolley();
            await ProbeSoulKeepsNoMomentum();
            await ProbeWalkingASlope();
            await ProbeSides();
            await ProbeSwimmingTakesSides();
            await ProbeTheTape();
            await ProbeHisRules();
            await ProbeTheFight();
            await ProbeTheFerryman();
            await ProbeTheAsura();
            await ProbeMara();
            await ProbeTheBlackPrison();
            await ProbeBlackPrisonOnFoes();
            await ProbePrisonPumpkins();
            await ProbePrisonTakesSides();
            await ProbeBossUlt();
            await ProbeBossPomegraknight();
            await ProbeBossPixolotl();
            await ProbeBossCleopastar();
            await ProbeBossSizeAndGait();
        }
        catch (Exception e)
        {
            _problems.Add("boss check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            foreach (StringName action in new StringName[] { "move_left", "move_right", InputDefaults.MoveUp, "move_down", "jump", "attack" })
                if (InputMap.HasAction(action)) Input.ActionRelease(action);
        }

        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"BossFightCheck: OK ({_checks} checks, {BossTable.All.Count} boss(es))"
            : $"BossFightCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private void Absorb(string suite, List<string> failures)
    {
        _checks++;
        foreach (string failure in failures) _problems.Add(suite + ": " + failure);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>At least <paramref name="ticks"/> physics ticks and <paramref name="frames"/> process frames, whichever
    /// is the longer. A <see cref="VirtualPad.Tap"/> is pressed on the pad's next process frame and let go on the one
    /// after; a second tap of that button before then is read as the same hold and lost — and at a check's 8×, ten
    /// ticks can hold a single frame (v0.22.14).</summary>
    private async Task TicksAndFrames(int ticks, int frames)
    {
        long until = _frames + frames;
        await Ticks(ticks);
        for (int i = 0; i < 600 && _frames < until; i++) await Ticks(1);
    }

    /// <summary>Returns on the first physics tick after a process frame: whatever steps once a frame has stepped for
    /// every frame on <see cref="_frameSeconds"/>, and no tick has run since. Between two such edges the ticks and the
    /// frames have carried the same game time (to within a tick when the pace is not fixed), whichever loop a measured
    /// thing steps in (v0.22.14).</summary>
    private async Task FrameEdge()
    {
        long seen = _frames;
        for (int i = 0; i < 600 && _frames == seen; i++) await Ticks(1);
    }

    /// <summary>A boss's tell clock (its <c>TellProgress</c>: seconds the player has been in her sights, below 0 while
    /// they are not), read every tick (v0.22.14). It steps once a decision, by the decision's time, and a decision comes
    /// every <c>decisionSec</c> rounded up to whole process frames: when a frame holds eight ticks, a decision comes
    /// every 0.27 s and her 0.30 s tell is over at 0.53 s. So a tell is judged on her own clock, never in ticks.</summary>
    private sealed class TellWatch
    {
        /// <summary>The tick she first had the player in her sights; −1 until then.</summary>
        public int Seen = -1;

        /// <summary>The frames' clock (<see cref="_frameSeconds"/>) when the sighting she is on began.</summary>
        public double From = -1;

        /// <summary>The clock's last reading and the one before it: each is a decision's.</summary>
        public float Last = -1f, Before = -1f;

        public void Sample(float progress, int tick, double frameSeconds)
        {
            if (progress >= 0f && (Last < 0f || progress < Last))
            {
                From = frameSeconds;
                if (Seen < 0) Seen = tick;
            }
            if (progress != Last)
            {
                Before = Last;
                Last = progress;
            }
        }

        /// <summary>The reading of the decision before the one that read <paramref name="atStrike"/>.</summary>
        public float BeforeStrike(float atStrike) => Last < atStrike ? Last : Before;
    }

    /// <summary>Her tell on her own clock (v0.22.14): when she struck it had run her whole tell; at the decision before,
    /// it had not, so she struck at the first decision her tell allowed; and it had kept the game's time, the frames'
    /// clock having moved as far since the sighting began. <paramref name="atStrike"/> and
    /// <paramref name="strikeFrames"/> are read in her strike's cue.</summary>
    private void ExpectTell(string who, string verb, float tellSec, TellWatch watch, float atStrike, double strikeFrames)
    {
        float before = watch.BeforeStrike(atStrike), passed = (float)(strikeFrames - watch.From);
        Expect(atStrike + 0.001f >= tellSec,
            $"{who}: she {verb} when her tell clock read {atStrike:0.00} s; her tell is {tellSec:0.00} s");
        Expect(before + 0.001f < tellSec,
            $"{who}: she {verb} a decision late — at the decision before, her tell clock already read {before:0.00} s of her {tellSec:0.00} s");
        Expect(Mathf.Abs(atStrike - passed) <= 0.02f,
            $"{who}: her tell clock read {atStrike:0.00} s when she {verb}, but {passed:0.00} s of game time had passed since she first had the player in her sights");
    }

    /// <summary>A boss's legs through a vault, read every tick (FOES.gdd §8: over the player "for 0.8 s and on until
    /// she lands"; v0.22.14). Before that version the vault let go of her legs when its 0.8 s ran out, in the air if
    /// she was still there, and "flee" turned her back toward the wall: past the player or not depended on how her
    /// decisions fell on the frames.</summary>
    private sealed class VaultWatch
    {
        /// <summary>The vault held her legs in the air.</summary>
        public bool Flew;

        /// <summary>The rule that took her legs from the vault before she landed; null if none did.</summary>
        public string LetGoTo;

        private bool _vaulting;

        public void Sample(Node boss)
        {
            string legs = boss.GetNode<BossBrain>("BossBrain").Rules.Holding(BossBrain.Move)?.Name;
            bool air = boss is CharacterController body && !body.IsOnFloor();
            if (!air) _vaulting = false;
            else if (legs == "vault") _vaulting = Flew = true;
            else if (_vaulting) LetGoTo ??= legs ?? "no rule";
        }
    }

    private static string M(float px) => (px / Units.PixelsPerMeter).ToString("0.0");

    /// <summary>"2.5 m/s up" / "3.0 m/s down", for a vertical speed in px/s (down positive).</summary>
    private static string Vertical(float down) => $"{M(Mathf.Abs(down))} m/s {(down < 0f ? "up" : "down")}";

    // ---------------------------------------------------------------- 1. logic

    private void RunLogicSelfTests()
    {
        Absorb("VirtualPad", VirtualPad.SelfTest());
        Absorb("BossRuleSet", BossRuleSet.SelfTest());
        // The dial's gate and the measure (v0.22.5, FOES.gdd §8.4b); the pace itself is BossAggressionCheck's.
        Absorb("BossRestGate", BossRestGate.SelfTest());
        Absorb("BossAggressionMeter", BossAggressionMeter.SelfTest());
        Absorb("BossTable", BossTable.Validate());
    }

    // ---------------------------------------------------------------- 2. content

    private void CheckBossContent()
    {
        foreach (BossDef def in BossTable.All)
        {
            var scene = ResourceLoader.Load<PackedScene>(def.ScenePath);
            Expect(scene != null, $"{def.Id}: scene '{def.ScenePath}' does not load");
            if (scene == null) continue;

            Node node = scene.Instantiate();
            Expect(node is CharacterController { Side: CombatSide.Foe }, $"{def.Id}: its scene is not rooted in a Foe-side fighter");
            Expect(node is IBossFighter, $"{def.Id}: its scene's root does not implement IBossFighter");
            // A realm boss recruits its protagonist; a zone-6 boss (Docs/Zone6.gdd) recruits nobody.
            if (def.Recruits)
                Expect(Debug.ProtagonistRoster.GetScene(def.ProtagonistId) != null,
                    $"{def.Id}: recruits '{def.ProtagonistId}', which is not a protagonist");
            else
                Expect(def.Role != BossRole.Realm && string.IsNullOrEmpty(def.ProtagonistId),
                    $"{def.Id}: a boss that recruits nobody must be a zone-6 boss with no protagonist (role {def.Role}, '{def.ProtagonistId}')");
            node.Free();
        }
    }

    // ---------------------------------------------------------------- stage

    private const float FloorY = 600f * Dp;

    /// <summary>A stage of plain colliders on the Ground layer: a floor from x0 to x1 at
    /// <see cref="FloorY"/>, and optionally a ramp rising to the right at 1:2 — the grade
    /// of the slope tile — from (rampX, FloorY) up by `rampRise`, with a plateau after it.</summary>
    private Node2D BuildStage(float x0, float x1, float rampX = 0f, float rampRise = 0f, float plateau = 0f)
    {
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        AddBox(stage, new Rect2(x0, FloorY, x1 - x0, 200f * Dp));
        AddBox(stage, new Rect2(x0 - 40f * Dp, FloorY - 2000f * Dp, 40f * Dp, 2200f * Dp));     // walls: nothing leaves the stage
        AddBox(stage, new Rect2(x1, FloorY - 2000f * Dp, 40f * Dp, 2200f * Dp));
        if (rampRise > 0f)
        {
            float run = rampRise * 2f;
            var ramp = new StaticBody2D { CollisionLayer = 0, CollisionMask = 0 };
            ramp.SetCollisionLayerValue(Units.LayerGround, true);
            ramp.AddChild(new CollisionShape2D
            {
                Shape = new ConvexPolygonShape2D
                {
                    Points = new[] { new Vector2(rampX, FloorY), new Vector2(rampX + run, FloorY - rampRise), new Vector2(rampX + run, FloorY) },
                },
            });
            stage.AddChild(ramp);
            if (plateau > 0f) AddBox(stage, new Rect2(rampX + run, FloorY - rampRise, plateau, rampRise));
        }
        return stage;
    }

    private static void AddBox(Node2D stage, Rect2 rect)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
        stage.AddChild(body);
    }

    private async Task Strike(Node2D stage)
    {
        stage.QueueFree();
        await Ticks(2);
    }

    /// <summary>
    /// The owner, 2026-12-12: "The BOSS usually looks bigger than the normal player, and move slower, so we
    /// can give player a chance to fight back" (FOES.gdd §8.2). Every boss in a hero's body — the realm
    /// bosses, and zone 6's on the stand-in — is fielded 1.5 × its body, grown where it stands (its feet
    /// stay on the floor), its reach for blows with it. A boss drawn as a boss (its own kit) keeps its size.
    /// And every boss runs at one share of its kit's pace, below 1 (the owner's pick of 2026-12-12: 0.8 for
    /// all; v0.19.1 had 0.6 for a hero's body and 1 for the rest).
    /// </summary>
    private async Task ProbeBossSizeAndGait()
    {
        float gait = BossTable.All[0].GaitScale;
        var lines = new List<string>();
        foreach (BossDef def in BossTable.All)
        {
            Node2D stage = BuildStage(0f, 6000f * Dp);
            (CharacterController boss, VirtualPad pad) = StageAsleep(stage, def, new Vector2(1500f * Dp, FloorY - 32f * Dp));
            await Ticks(20);
            // A boss drawn as a boss: a zone-6 boss on its own kit. Every realm boss, and every zone-6 boss on
            // the stand-in, wears a hero's body.
            bool ownKit = def.Role != BossRole.Realm && def.ScenePath != BossTable.PumpKing.ScenePath;
            Expect(Mathf.IsEqualApprox(boss.BodyScale, def.SizeScale) && Mathf.IsEqualApprox(boss.GaitScale, def.GaitScale),
                $"size: {def.DisplayName} is fielded at ×{boss.BodyScale} size and ×{boss.GaitScale} pace; its file says ×{def.SizeScale} and ×{def.GaitScale}");
            Expect(ownKit ? Mathf.IsEqualApprox(def.SizeScale, 1f) : def.SizeScale >= 1.5f - 0.001f,
                $"size: {def.DisplayName} {(ownKit ? "is drawn as a boss: its own size" : "wears a hero's body: it must be larger (×1.5)")} (×{def.SizeScale})");
            Expect(Mathf.IsEqualApprox(def.GaitScale, gait) && gait < 1f,
                $"size: {def.DisplayName} runs at ×{def.GaitScale} of its kit's pace; every boss runs at one share of it, below 1 ({BossTable.All[0].DisplayName}'s ×{gait})");
            Expect(boss.IsOnFloor() && Mathf.Abs(boss.Feet.Y - FloorY) < Units.Px(0.1f),
                $"size: {def.DisplayName} grows where it stands — its feet {M(boss.Feet.Y - FloorY)} m off the floor");

            // Its pace, measured: run right a second once up to speed.
            pad.Hold(ControlAction.MoveRight);
            await Ticks(40);
            float from = boss.Feet.X;
            await Ticks(60);
            float metre = Units.Px(1f);
            float pace = (boss.Feet.X - from) / (60 * Tick) / metre;
            pad.Hold(ControlAction.MoveRight, false);
            float expected = boss.MoveSpeed * boss.GaitScale / metre;
            Expect(Mathf.Abs(pace - expected) < 0.3f && pace < boss.MoveSpeed / metre,
                $"size: {def.DisplayName} runs {pace:0.0} m/s; its kit's {boss.MoveSpeed / metre:0.0} m/s × {boss.GaitScale} is {expected:0.0}, and it must be slower than its kit");
            lines.Add($"{def.Id} ×{boss.BodyScale:0.#}/{pace:0.0} m/s");
            await Strike(stage);
        }

        // The hero beside her: her blows find a body half again as wide as the player's.
        Node2D heroStage = BuildStage(0f, 6000f * Dp);
        CharacterController hero = Spawn<CharacterController>(heroStage, PlayerScene, new Vector2(1500f * Dp, FloorY - 32f * Dp));
        (CharacterController her, _) = StageAsleep(heroStage, BossTable.Pomegraknight, new Vector2(3500f * Dp, FloorY - 32f * Dp));
        await Ticks(10);
        Expect(Mathf.IsEqualApprox(her.HitRadius, hero.HitRadius * BossTable.Pomegraknight.SizeScale),
            $"size: her hit radius is the hero's × {BossTable.Pomegraknight.SizeScale} ({M(her.HitRadius)} m, the hero's {M(hero.HitRadius)} m)");
        await Strike(heroStage);
        GD.Print($"  boss     size and pace  {string.Join(" · ", lines)} (every boss at ×{gait} of its kit's pace)");
    }

    /// <summary>Sets a body down with its feet at <paramref name="feet"/>. A boss is larger than the player
    /// (FOES.gdd §8.2), so its centre stands higher over the same floor: a probe that moves a fielded boss
    /// places, and measures, its feet.</summary>
    private static void StandAt(CharacterController body, Vector2 feet)
    {
        body.GlobalPosition += feet - body.Feet;
        body.Velocity = Vector2.Zero;
    }

    private static T Spawn<T>(Node parent, string scenePath, Vector2 at) where T : Node2D
    {
        var node = ResourceLoader.Load<PackedScene>(scenePath).Instantiate<T>();
        parent.AddChild(node);
        node.GlobalPosition = at;
        if (node is CharacterController body) body.SetSpawnPoint(at);
        return node;
    }

    private const string HeadScene = "res://Scenes/PumpKingHead.tscn";
    private static int PumpKingBossHeads => Fableland.Bosses.BossPumpKing.BossHeadsPerThrow;
    private const string PlayerScene = "res://Scenes/Pomegraknight.tscn";

    private static PumpKingHead LaunchHead(Node parent, Vector2 at, Vector2 velocity, CombatSide side = CombatSide.Player)
    {
        PumpKingHead head = Spawn<PumpKingHead>(parent, HeadScene, at);
        head.Init(velocity, null, 1f, 1f, Units.Px(3f), 50f, Units.Px(15f), null, side);
        return head;
    }

    // ---------------------------------------------------------------- 3a. the head bursts on contact

    /// <summary>The head's collision circle, world px (its scene's, times its node's scale).</summary>
    private static float HeadRadius(PumpKingHead head)
    {
        var shape = head.GetNode<CollisionShape2D>("CollisionShape2D");
        return ((CircleShape2D)shape.Shape).Radius * shape.Scale.Y * head.Scale.Y;
    }

    /// <summary>Fly a head until it goes off (or <paramref name="maxTicks"/>): the ticks it flew,
    /// the highest point it reached (smallest y) after its first tick, and whether its height
    /// ever went back up once it had started to fall (a bounce).</summary>
    private async Task<(int Ticks, float Highest, bool RoseAgain)> Fly(PumpKingHead head, int maxTicks)
    {
        int ticks = 0;
        float highest = head.GlobalPosition.Y, lastY = head.GlobalPosition.Y;
        bool falling = false, roseAgain = false;
        while (GodotObject.IsInstanceValid(head) && !head.Exploded && ticks < maxTicks)
        {
            await Ticks(1);
            ticks++;
            if (!GodotObject.IsInstanceValid(head)) break;
            float y = head.GlobalPosition.Y;
            highest = Mathf.Min(highest, y);
            if (y > lastY + 0.01f) falling = true;
            else if (falling && y < lastY - 0.01f) roseAgain = true;
            lastY = y;
        }
        return (ticks, highest, roseAgain);
    }

    /// <summary>v0.15.7 (the review): Soul Form writes his velocity itself and never runs the base
    /// tick, so the base's velocity channels must not keep what he had, or what pushed him while he
    /// flew invincible. A jump cast into Soul Form, and ten pushes taken in it (a tsunami's), must
    /// not throw him when the soul ends.</summary>
    private async Task ProbeSoulKeepsNoMomentum()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        (CharacterController boss, VirtualPad pad) = StageAsleep(stage, BossTable.PumpKing, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        var pk = (PumpKing)boss;
        await Ticks(20);
        pad.Tap(ControlAction.Jump);
        await ProcessFrames(2);
        await Ticks(4);                                                   // rising
        pad.Tap(ControlAction.Skill1);
        await ProcessFrames(2);
        for (int i = 0; i < 60 && pk.CurrentState != PumpKing.PKState.Soul; i++) await Ticks(1);
        Expect(pk.CurrentState == PumpKing.PKState.Soul, "soul momentum: Shift pressed in a jump never made a soul (its premise)");
        if (pk.CurrentState != PumpKing.PKState.Soul) { await Strike(stage); return; }
        for (int i = 0; i < 10; i++) { boss.AddImpulse(new Vector2(Units.Px(6f), 0f)); await Ticks(6); }
        for (int i = 0; i < 60 * 6 && pk.CurrentState == PumpKing.PKState.Soul; i++) await Ticks(1);
        Expect(pk.CurrentState != PumpKing.PKState.Soul, "soul momentum: the soul never ended");
        Vector2 from = boss.GlobalPosition;
        float rose = 0f, drift = 0f;
        for (int i = 0; i < 30; i++)
        {
            await Ticks(1);
            rose = Mathf.Max(rose, from.Y - boss.GlobalPosition.Y);
            drift = Mathf.Max(drift, Mathf.Abs(boss.GlobalPosition.X - from.X));
        }
        Expect(rose < Units.Px(0.5f), $"soul momentum: when the soul ended he rose {M(rose)} m — the jump he cast it from was kept");
        Expect(drift < Units.Px(0.5f), $"soul momentum: when the soul ended he was carried {M(drift)} m — the pushes taken in it were kept");
        GD.Print($"  boss     soul momentum  a soul cast in a jump and pushed ten times ends still: rose {M(rose)} m, carried {M(drift)} m");
        await Strike(stage);
    }

    /// <summary>Since v0.15 his head is a lobbed bomb (the owner: no bounce, it explodes on hit).
    /// It goes off on the first thing it touches — the floor, a wall, a ceiling, a slope, a
    /// one-way platform it comes down onto — where it touched it: no bounce, no roll. It flies up
    /// through a one-way platform (the platform's own rule). One that touches nothing (thrown off
    /// the world) goes off at its lifetime.</summary>
    private async Task ProbeHeadBurstsOnContact()
    {
        Node2D stage = BuildStage(0f, 4000f * Dp);
        float neck = Units.Px(2.5f);                                     // his neck over his feet
        float v = Units.Px(16f);

        // The flat: a level throw at the kit's launch speed falls to the floor and bursts there.
        PumpKingHead head = LaunchHead(stage, new Vector2(400f * Dp, FloorY - neck), new Vector2(v, 0f));
        float r = HeadRadius(head);
        float startX = head.GlobalPosition.X;
        (int flatTicks, _, bool bounced) = await Fly(head, 60 * 5);
        float fall = neck - r;
        float expectT = Mathf.Sqrt(2f * fall / Units.Gravity);
        float travel = head.GlobalPosition.X - startX;
        Expect(head.Exploded, "head bursts: a level throw never went off");
        Expect(!bounced, "head bursts: a level throw rose again — it bounced");
        Expect(Mathf.Abs(head.GlobalPosition.Y - (FloorY - r)) < 3f * Dp,
            $"head bursts: a level throw went off {M(FloorY - r - head.GlobalPosition.Y)} m above the floor; it must go off on it");
        Expect(Mathf.Abs(travel - v * expectT) < Units.Px(0.4f),
            $"head bursts: a level 16 m/s throw went off {M(travel)} m out; falling {M(fall)} m it lands at {M(v * expectT)} m");
        Expect(Mathf.Abs(flatTicks * Tick - expectT) <= 2f * Tick,
            $"head bursts: a level throw went off after {flatTicks * Tick:0.000} s; it lands at {expectT:0.000} s");
        await Strike(stage);

        // A wall: thrown level at a wall 2 m off, it goes off against the wall, in the air.
        stage = BuildStage(0f, 4000f * Dp);
        float wallX = 400f * Dp + Units.Px(2f);
        AddBox(stage, new Rect2(wallX, FloorY - Units.Px(6f), 40f * Dp, Units.Px(6f)));
        head = LaunchHead(stage, new Vector2(400f * Dp, FloorY - neck), new Vector2(v, 0f));
        await Fly(head, 60 * 5);
        Expect(head.Exploded && Mathf.Abs(head.GlobalPosition.X - (wallX - r)) < 3f * Dp && head.GlobalPosition.Y < FloorY - r - Units.Px(0.5f),
            $"head bursts: thrown at a wall it went off at ({M(head.GlobalPosition.X - wallX)}, {M(FloorY - head.GlobalPosition.Y)} up) m from it; it must go off against it, in the air");

        // A ceiling: thrown straight up under a slab 1 m over its top, it goes off against it.
        float ceiling = FloorY - neck - r - Units.Px(1f);
        AddBox(stage, new Rect2(700f * Dp, ceiling - 40f * Dp, Units.Px(4f), 40f * Dp));
        head = LaunchHead(stage, new Vector2(700f * Dp + Units.Px(2f), FloorY - neck), new Vector2(0f, -Units.Px(15f)));
        await Fly(head, 60 * 5);
        Expect(head.Exploded && Mathf.Abs(head.GlobalPosition.Y - (ceiling + r)) < 3f * Dp,
            $"head bursts: thrown up at a ceiling it went off {M(head.GlobalPosition.Y - ceiling - r)} m under it; it must go off against it");
        await Strike(stage);

        // A one-way platform: thrown up from under a thin one, it flies up through it, comes
        // down onto it and goes off on its top.
        stage = BuildStage(0f, 4000f * Dp);
        float ledgeTop = FloorY - Units.Px(4f);
        AddLedge(stage, new Rect2(1000f * Dp - Units.Px(2f), ledgeTop, Units.Px(4f), 1f * Dp));
        float under = ledgeTop + 1f * Dp + r + 1f * Dp;                    // just under it: 15 m/s up rises ~1.6 m
        head = LaunchHead(stage, new Vector2(1000f * Dp, under), new Vector2(0f, -Units.Px(15f)));
        (int ledgeTicks, float apex, _) = await Fly(head, 60 * 5);
        Expect(apex + r < ledgeTop, $"head bursts: thrown up under a one-way platform it rose to {M(ledgeTop - apex - r)} m over it; the probe needs it to clear it (its own premise)");
        Expect(head.Exploded && Mathf.Abs(head.GlobalPosition.Y - (ledgeTop - r)) < 3f * Dp,
            $"head bursts: a head that rose through a one-way platform went off {M(ledgeTop - r - head.GlobalPosition.Y)} m from its top; it must fly up through it and go off on it");
        await Strike(stage);

        // A slope: dropped onto the middle of a 1:2 slope it goes off where it lands — it does
        // not run down it (until v0.15 it rolled the whole slope at 6 m/s).
        float rise = Units.Px(8f);
        stage = BuildStage(0f, 4000f * Dp, rampX: 800f * Dp, rampRise: rise, plateau: 300f * Dp);
        float dropX = 800f * Dp + rise;                                   // half way up the run
        head = LaunchHead(stage, new Vector2(dropX, FloorY - rise * 0.5f - Units.Px(3f)), Vector2.Zero);
        await Fly(head, 60 * 5);
        Expect(head.Exploded && Mathf.Abs(head.GlobalPosition.X - dropX) < 2f * Dp,
            $"head bursts: dropped on a slope it went off {M(head.GlobalPosition.X - dropX)} m from where it fell; it must go off where it lands");
        await Strike(stage);

        // The void: past the stage's last wall nothing is under it, and it goes off at its lifetime.
        stage = BuildStage(0f, 4000f * Dp);
        head = LaunchHead(stage, new Vector2(4400f * Dp, FloorY - neck), new Vector2(0f, 0f));
        float lifetime = PumpKingNumbers.Protagonist.Shots.Head.LifetimeSec;
        (int voidTicks, _, _) = await Fly(head, 60 * 8);
        Expect(head.Exploded && Mathf.Abs(voidTicks * Tick - lifetime) <= 2f * Tick,
            $"head bursts: a head falling through nothing went off after {voidTicks * Tick:0.00} s; its lifetime is {lifetime:0.0} s");

        GD.Print($"  boss     head bursts    a level 16 m/s throw lands and goes off {M(travel)} m out after {flatTicks * Tick:0.00} s, no bounce · "
            + $"against a wall and a ceiling where it meets them · up through a one-way platform and off on its top ({ledgeTicks * Tick:0.00} s) · where it lands on a slope · {lifetime:0} s in the void");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- 3b. heads falling together

    /// <summary>v0.15 round 3 (the owner): a hit from another head within half a second of a
    /// head's full hit on the same body deals a quarter of its damage; one head's own blast after
    /// its own contact stays whole, and past the window a head hits in full again.</summary>
    private async Task ProbeVolley()
    {
        Node2D stage = BuildStage(0f, 4000f * Dp);
        var crab = Spawn<CrabFoe>(stage, "res://Scenes/Foes/CrabFoe.tscn", new Vector2(2000f * Dp, FloorY - 22f * Dp));
        crab.Init(6);
        await Ticks(5);
        crab.SetPhysicsProcess(false);                                  // still: the probe owns every hit
        Vector2 beside = crab.GlobalPosition + new Vector2(-Units.Px(1.5f), 0f);   // level with it: not from above
        float Blast()
        {
            float hp = crab.CurrentHp;
            LaunchHead(stage, beside, Vector2.Zero).Explode("air");
            return hp - crab.CurrentHp;
        }
        float first = Blast();
        await Ticks(6);
        float second = Blast();                                          // 0.1 s later: inside the window
        int gap = Mathf.CeilToInt(PumpKingHead.VolleyWindowSeconds * 60f) + 10;
        await Ticks(gap);
        float third = Blast();                                           // past it
        Expect(first > 0f && Mathf.Abs(second - first * PumpKingHead.VolleyShare) <= first * 0.05f,
            $"volley: a second head's blast 0.1 s after a first's dealt {second:0.0} to the first's {first:0.0}; it must deal {PumpKingHead.VolleyShare:P0}");
        Expect(Mathf.Abs(third - first) <= first * 0.05f,
            $"volley: a head's blast {(gap + 6) / 60f:0.00} s after the first dealt {third:0.0}; past the {PumpKingHead.VolleyWindowSeconds} s window it must deal in full ({first:0.0})");
        GD.Print($"  boss     volley         a second head within {PumpKingHead.VolleyWindowSeconds:0.0} s of a full hit deals {PumpKingHead.VolleyShare:P0}: blasts of {first:0.0}, {second:0.0} (0.1 s later), {third:0.0} ({(gap + 6) / 60f:0.00} s later) on a level-6 crab");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- 3c. walking a slope

    /// <summary>A fighter running down a 1:2 slope must stay on it every tick (floor snap),
    /// climbing must cost speed and descending must not, and a jump from a slope must still
    /// be a full jump.</summary>
    private async Task ProbeWalkingASlope()
    {
        float rise = Units.Px(12f);
        Node2D stage = BuildStage(0f, 4000f * Dp, rampX: 800f * Dp, rampRise: rise, plateau: 600f * Dp);
        float topX = 800f * Dp + rise * 2f;

        CharacterController walker = Spawn<CharacterController>(stage, PlayerScene, new Vector2(topX + 200f * Dp, FloorY - rise - 32f * Dp));
        await Ticks(20);                                                    // settle on the plateau
        Expect(walker.IsOnFloor(), "walking a slope: the fighter did not settle on the plateau");
        float runSpeed = walker.MoveSpeed;

        Input.ActionPress("move_left");
        int offFloor = 0, onSlope = 0;
        float downFrom = 0f, downTicks = 0f;
        for (int i = 0; i < 60 * 6 && walker.GlobalPosition.X > 800f * Dp + 40f * Dp; i++)
        {
            float before = walker.GlobalPosition.X;
            await Ticks(1);
            bool overRamp = walker.GlobalPosition.X < topX - 40f * Dp && walker.GlobalPosition.X > 800f * Dp + 40f * Dp;
            if (!overRamp) continue;
            onSlope++;
            if (!walker.IsOnFloor()) offFloor++;
            if (onSlope > 20) { downFrom += before - walker.GlobalPosition.X; downTicks++; }
        }
        Input.ActionRelease("move_left");
        float downSpeed = downTicks > 0 ? downFrom / (downTicks * Tick) : 0f;
        Expect(onSlope > 30, "walking a slope: the fighter never walked the slope");
        Expect(offFloor == 0, $"walking a slope: running downhill the fighter left the floor on {offFloor} of {onSlope} ticks (floor snap)");
        Expect(Mathf.Abs(downSpeed - runSpeed) < runSpeed * 0.08f,
            $"walking a slope: downhill it covered {M(downSpeed)} m/s across; its run speed is {M(runSpeed)}");

        await Ticks(30);
        Input.ActionPress("move_right");
        float upFrom = 0f, upTicks = 0f;
        int upSlope = 0, upOff = 0;
        for (int i = 0; i < 60 * 8 && walker.GlobalPosition.X < topX - 40f * Dp; i++)
        {
            float before = walker.GlobalPosition.X;
            await Ticks(1);
            bool overRamp = walker.GlobalPosition.X < topX - 40f * Dp && walker.GlobalPosition.X > 800f * Dp + 40f * Dp;
            if (!overRamp) continue;
            upSlope++;
            if (!walker.IsOnFloor()) upOff++;
            if (upSlope > 20) { upFrom += walker.GlobalPosition.X - before; upTicks++; }
        }
        Input.ActionRelease("move_right");
        float upSpeed = upTicks > 0 ? upFrom / (upTicks * Tick) : 0f;
        Expect(upOff == 0, $"walking a slope: climbing, the fighter left the floor on {upOff} of {upSlope} ticks");
        Expect(upSpeed > runSpeed * 0.6f && upSpeed < runSpeed * 0.97f,
            $"walking a slope: uphill it covered {M(upSpeed)} m/s across against {M(runSpeed)} on the flat; a 1:2 climb should cost some speed, not most of it");

        // A jump from the slope is still the standard jump. The key is held to its top: this
        // walker reads the player's own keys, whose tap is the low jump (Gameplay.gdd §A.2.4).
        await Ticks(20);
        float startY = walker.GlobalPosition.Y, apex = startY;
        Input.ActionPress("jump");
        await Ticks(1);
        for (int i = 0; i < 70; i++)
        {
            await Ticks(1);
            apex = Mathf.Min(apex, walker.GlobalPosition.Y);
        }
        Input.ActionRelease("jump");
        float jump = startY - apex;
        Expect(Mathf.Abs(jump - Units.Px(8f)) < Units.Px(0.6f), $"walking a slope: a jump from the slope rose {M(jump)} m; the standard jump is 8 m");

        GD.Print($"  boss     fighter, slope runs {M(runSpeed)} m/s on the flat · {M(downSpeed)} down a 1:2 slope · {M(upSpeed)} up it · never leaves the floor · jumps {M(jump)} m from it");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- 3d. sides

    /// <summary>The same kit on two sides: who is in which group, who owns the view, who
    /// reads the keyboard, and whose attacks land on whom.</summary>
    private async Task ProbeSides()
    {
        Node2D stage = BuildStage(0f, 4000f * Dp);
        BossDef def = BossTable.PumpKing;

        CharacterController player = Spawn<CharacterController>(stage, PlayerScene, new Vector2(900f * Dp, FloorY - 32f * Dp));
        CharacterController boss = Spawn<CharacterController>(stage, def.ScenePath, new Vector2(1500f * Dp, FloorY - 32f * Dp));
        var fighter = (IBossFighter)boss;
        Expect(boss.Controls is VirtualPad, "sides: a Foe-side fighter must not read the keyboard even before a brain is attached");
        fighter.BeginFight(def, 1, Unbound(boss.GlobalPosition));
        await Ticks(10);

        Expect(player.IsInGroup(CombatTargets.PlayerGroup) && !player.IsInGroup(CombatTargets.EnemyGroup), "sides: the player's body must be in 'player' only");
        Expect(boss.IsInGroup(CombatTargets.EnemyGroup) && !boss.IsInGroup(CombatTargets.PlayerGroup) && !boss.IsInGroup("foe"),
            "sides: a boss must be in 'enemy' (the player's attacks iterate it) and in neither 'player' nor 'foe' (the spawn cap)");
        Expect(CharacterController.LocalPlayer == player, "sides: a boss must never become CharacterController.LocalPlayer");
        Expect(boss.GetNodeOrNull("Camera2D") == null, "sides: a boss must not keep its protagonist scene's camera");
        Expect(ShakeCamera2D.Instance != null && ShakeCamera2D.Instance.GetParent() == player, "sides: the shake camera must still be the player's");
        Expect(boss.Controls is VirtualPad && player.Controls is PlayerControls, "sides: a boss reads a virtual pad, the player the keyboard");
        Expect(boss.GetCollisionLayerValue(Units.LayerFoes) && !boss.GetCollisionLayerValue(Units.LayerPlayer), "sides: a boss sits on the Foes collision layer");
        Expect(Mathf.IsEqualApprox(boss.MaxHP, def.BaseHp) && Mathf.IsEqualApprox(boss.CurrentHP, def.BaseHp),
            $"sides: at foe level 1 the boss has its row's HP ({def.BaseHp}), not {boss.MaxHP}");

        var seenByPlayer = new List<ICombatTarget>(CombatTargets.HostileTo(GetTree(), CombatSide.Player));
        var seenByBoss = new List<ICombatTarget>(CombatTargets.HostileTo(GetTree(), CombatSide.Foe));
        Expect(seenByPlayer.Count == 1 && ReferenceEquals(seenByPlayer[0], boss), "sides: the player's side must see exactly the boss as a target");
        Expect(seenByBoss.Count == 1 && ReferenceEquals(seenByBoss[0], player), "sides: the boss's side must see exactly the player as a target");
        // Groups say where to look; the side says whom to hit. A body in the wrong group
        // must still never be a target of its own side.
        player.AddToGroup(CombatTargets.EnemyGroup);
        var withStray = new List<ICombatTarget>(CombatTargets.HostileTo(GetTree(), CombatSide.Player));
        player.RemoveFromGroup(CombatTargets.EnemyGroup);
        Expect(withStray.Count == 1 && ReferenceEquals(withStray[0], boss), "sides: a side must never be offered one of its own as a target, whatever group it is in");

        // From here on this probe counts HP hit by hit, so nothing may be thrown that it did
        // not throw itself: his brain goes to sleep (the pad stays his), and any head it
        // already bowled is allowed to finish. What the brain does is ProbeHisRules' subject.
        boss.GetNode<BossBrain>("BossBrain").Sleep();
        for (int i = 0; i < 60 * 12 && ((PumpKing)boss).HasLiveHead; i++) await Ticks(1);
        Expect(!((PumpKing)boss).HasLiveHead, "sides: a head the boss threw before his brain slept never went off");

        // The player's keyboard must not move the boss.
        float bossX = boss.GlobalPosition.X, playerX = player.GlobalPosition.X;
        Input.ActionPress("move_right");
        await Ticks(30);
        Input.ActionRelease("move_right");
        Expect(player.GlobalPosition.X > playerX + 40f * Dp, "sides: the player did not move on its own keys");
        Expect(Mathf.Abs(boss.GlobalPosition.X - bossX) < 2f, "sides: the boss moved when the PLAYER's key was held");
        await Ticks(20);

        // The boss takes every hit (no i-frames), with poise; the player keeps its i-frames.
        ICombatTarget target = boss;
        float hp = boss.CurrentHP + boss.Shield;
        float first = target.TakeHit(new HitInfo(20f, new Vector2(300f * Dp, 0f)), player.GlobalPosition);
        float second = target.TakeHit(new HitInfo(20f, new Vector2(300f * Dp, 0f)), player.GlobalPosition);
        Expect(Mathf.IsEqualApprox(first, 20f) && Mathf.IsEqualApprox(second, 20f), $"sides: two hits in one frame must both land on a boss (dealt {first} and {second})");
        Expect(Mathf.IsEqualApprox(hp - (boss.CurrentHP + boss.Shield), 40f), "sides: the boss's HP + shell did not drop by the damage dealt");
        float pushed = boss.Velocity.X;
        // Hit-stop (v0.11.2): the boss holds still for the stop those hits earned and the
        // shove carries it when the stop lets go — so the speed is read then, not on the
        // tick after the hit. The bound is unchanged.
        for (int i = 0; i < 30 && boss.InHitStop; i++) await Ticks(1);
        await Ticks(1);
        pushed = Mathf.Max(pushed, boss.Velocity.X);
        Expect(pushed > 0f && pushed < 600f * Dp * def.KnockbackTaken + 60f * Dp, $"sides: two 300 px/s shoves moved the boss at {pushed:0} px/s; its poise takes {def.KnockbackTaken:0.0#} of a shove");

        // His head and the player's head are the same scene on different sides. Each head
        // is thrown level at its target from 2 m off (since v0.15 a head bursts on the floor,
        // so it must reach its target in the air); the target may be walking away at a
        // crab's pace.
        var crab = Spawn<CrabFoe>(stage, "res://Scenes/Foes/CrabFoe.tscn", new Vector2(2400f * Dp, FloorY - 22f * Dp));
        crab.Init(1);
        await Ticks(2);
        float crabHp = crab.CurrentHp;
        LaunchHead(stage, crab.GlobalPosition + new Vector2(-Units.Px(2f), -Units.Px(0.3f)), new Vector2(Units.Px(16f), 0f), CombatSide.Foe);
        await Ticks(120);
        Expect(GodotObject.IsInstanceValid(crab) && Mathf.IsEqualApprox(crab.CurrentHp, crabHp), "sides: a BOSS's head must pass a foe by — it fights for the same side");
        if (GodotObject.IsInstanceValid(crab))
        {
            LaunchHead(stage, crab.GlobalPosition + new Vector2(-Units.Px(2f), -Units.Px(0.3f)), new Vector2(Units.Px(16f), 0f), CombatSide.Player);
            for (int i = 0; i < 120 && GodotObject.IsInstanceValid(crab) && crab.CurrentHp >= crabHp; i++) await Ticks(1);
            await Ticks(2);
            Expect(!GodotObject.IsInstanceValid(crab) || crab.CurrentHp < crabHp - 60f,
                "sides: the PLAYER's head must still strike a foe (30 on contact, 50 from the blast)");
        }
        // A boss's head thrown at the player lands; the player's own head flies through them.
        float beforeHead = player.CurrentHP;
        LaunchHead(stage, player.GlobalPosition + new Vector2(Units.Px(2f), -Units.Px(0.3f)), new Vector2(-Units.Px(16f), 0f), CombatSide.Player);
        await Ticks(120);
        Expect(Mathf.IsEqualApprox(player.CurrentHP, beforeHead), "sides: the player's own head must not hurt the player");
        LaunchHead(stage, player.GlobalPosition + new Vector2(Units.Px(2f), -Units.Px(0.3f)), new Vector2(-Units.Px(16f), 0f), CombatSide.Foe);
        for (int i = 0; i < 120 && player.CurrentHP >= beforeHead; i++) await Ticks(1);
        Expect(player.CurrentHP < beforeHead, "sides: a BOSS's head must strike the player");
        // What a touch costs is a design number worth knowing (FOES.gdd §8.3): the head deals
        // its contact damage and then goes off, and the player takes BOTH — a hit with no
        // knockback starts no i-frames, and the contact hit carries none. (Measured, because
        // the opposite looked obvious from the code: 80 here, not 30.)
        GD.Print($"  boss     sides          a head that touches the player costs them {beforeHead - player.CurrentHP:0} at ×1: contact and blast both land (a hit with no knockback starts no i-frames)");
        await Ticks(70);                                                       // past the i-frames that hit left

        ICombatTarget victim = player;
        float playerHp = player.CurrentHP;
        float hitA = victim.TakeHit(new HitInfo(10f, new Vector2(-200f * Dp, 0f)), boss.GlobalPosition);
        float hitB = victim.TakeHit(new HitInfo(10f, new Vector2(-200f * Dp, 0f)), boss.GlobalPosition);
        Expect(hitA > 0f && hitB == 0f && Mathf.IsEqualApprox(playerHp - player.CurrentHP, hitA),
            "sides: the player's post-hit i-frames must still swallow a second hit in the same window");

        // The killing blow usually comes from a projectile, inside a physics callback. The
        // player's own head finishes him here, and he must still fade and free himself.
        target.TakeHit(new HitInfo(boss.CurrentHP + boss.Shield - 10f), player.GlobalPosition);
        LaunchHead(stage, boss.GlobalPosition + new Vector2(-80f * Dp, 9.9f * Dp), new Vector2(190f * Dp, 0f), CombatSide.Player);
        for (int i = 0; i < 180 && GodotObject.IsInstanceValid(boss) && !boss.IsDefeated; i++) await Ticks(1);
        Expect(!GodotObject.IsInstanceValid(boss) || boss.IsDefeated, "sides: the player's head must be able to finish a boss");
        for (int i = 0; i < 150 && GodotObject.IsInstanceValid(boss); i++) await Ticks(1);
        Expect(!GodotObject.IsInstanceValid(boss), "sides: a boss finished by a projectile must fade and free itself");

        await Strike(stage);
        Expect(CharacterController.LocalPlayer == null, "sides: LocalPlayer must clear when the player's body leaves");
    }

    // ---------------------------------------------------------------- 3e. swimming takes sides

    private const string SeaTile = "softvolume.ln_water";

    /// <summary>A body of the shipped sea, built by the factory the arena and the Playtest
    /// build theirs with — the game's own volume scene, collision mask included.</summary>
    private SoftVolume AddSea(Node2D stage, Rect2 rect)
    {
        if (!MapCreation.Data.TileRegistry.TryGet(SeaTile, out MapCreation.Data.TileDef def)) return null;
        var box = new MapCreation.Runtime.MapCollisionSpec(
            new RectangleShape2D { Size = rect.Size }, rect.Size * 0.5f, new Rect2(Vector2.Zero, rect.Size));
        SoftVolume sea = MapCreation.Runtime.MapCollision.CreateSoftVolume(def, false, rect.Position, new[] { box }, "BossFightCheck");
        if (sea != null) stage.AddChild(sea);
        return sea;
    }

    /// <summary>How fast two bodies moved downward over the same `ticks`, in px/s, after
    /// `settle` ticks for whatever was just pressed to take hold.</summary>
    private async Task<(float A, float B)> Sinking(Node2D a, Node2D b, int settle = 20, int ticks = 20)
    {
        await Ticks(settle);
        float fromA = a.GlobalPosition.Y, fromB = b.GlobalPosition.Y;
        await Ticks(ticks);
        return ((a.GlobalPosition.Y - fromA) / (ticks * Tick), (b.GlobalPosition.Y - fromB) / (ticks * Tick));
    }

    /// <summary>
    /// A fighter swims in every soft volume — Up and Down steer it there (v0.11.1, the
    /// v0.10.10 work) — and a BOSS is a fighter. So swimming has to take sides like every
    /// other button: it is read from the body's own <see cref="CharacterController.Controls"/>.
    /// The swimming work was written before sides existed and read the keyboard, which is
    /// exactly how the player's W and S would have swum the boss.
    ///
    /// One sea, the player and a boss side by side in it, his brain asleep so that nothing
    /// is pressed that this probe does not press. Each side's Up and Down must swim that
    /// side — at the speeds the sea's tuning promises — and leave the other sinking at the
    /// sea's drop, as a fighter does when nothing is held.
    /// </summary>
    private async Task ProbeSwimmingTakesSides()
    {
        BossDef def = BossTable.PumpKing;
        Node2D stage = BuildStage(0f, 4000f * Dp);
        const float depth = 1700f * Dp;
        SoftVolume sea = AddSea(stage, new Rect2(400f * Dp, FloorY - depth, 3200f * Dp, depth));
        Expect(sea is { IsMedium: true, Swimmable: true } && sea.SinkSpeed > 0f,
            $"swimming: the shipped sea ('{SeaTile}') did not build as a medium with a drop that fighters swim in");
        if (sea == null) { await Strike(stage); return; }

        float middle = FloorY - depth * 0.5f;
        CharacterController player = Spawn<CharacterController>(stage, PlayerScene, new Vector2(1200f * Dp, middle));
        CharacterController boss = Spawn<CharacterController>(stage, def.ScenePath, new Vector2(2600f * Dp, middle));
        ((IBossFighter)boss).BeginFight(def, 1, Unbound(boss.GlobalPosition));
        BossBrain brain = boss.GetNode<BossBrain>("BossBrain");
        brain.Sleep();                       // before its first decision: he throws nothing, holds nothing
        VirtualPad pad = brain.Pad;          // …and stays on this pad, which the sleeping brain still steps
        Expect(ReferenceEquals(boss.Controls, pad) && player.Controls is PlayerControls,
            "swimming: the boss must read its brain's pad and the player the keyboard");

        // The game registers move_up itself (InputDefaults); this check never does, so a
        // player's controls that stopped registering it fail here, by name.
        var unknown = new List<string>();
        foreach (ControlAction action in Enum.GetValues<ControlAction>())
            if (!InputMap.HasAction(PlayerControls.ActionName(action))) unknown.Add($"{action} ('{PlayerControls.ActionName(action)}')");
        Expect(unknown.Count == 0,
            $"swimming: the player's controls read {string.Join(", ", unknown)}, which the InputMap does not have — the game registers move_up itself (InputDefaults.Ensure)");

        float drop = sea.SinkSpeed;
        float playerSwim = sea.StagnationIndex * player.MoveSpeed, bossSwim = sea.StagnationIndex * boss.MoveSpeed;
        float near = Units.Px(0.3f);
        bool Is(float measured, float expected) => Mathf.Abs(measured - expected) <= near;

        // Nothing held: both float down at the sea's drop — a boss is in the water as the player is.
        (float playerIdle, float bossIdle) = await Sinking(player, boss);
        Expect(Is(playerIdle, drop), $"swimming: left alone in the sea the player moves {Vertical(playerIdle)}; it must float down at the sea's drop, {M(drop)} m/s");
        Expect(Is(bossIdle, drop), $"swimming: left alone in the sea a boss moves {Vertical(bossIdle)}; a fighter on either side floats down at the sea's drop, {M(drop)} m/s");

        // The PLAYER's Up, then Down: the player swims, the boss must go on sinking.
        if (unknown.Count == 0) Input.ActionPress(InputDefaults.MoveUp);
        (float playerUp, float bossUnderPlayersUp) = await Sinking(player, boss);
        if (unknown.Count == 0) Input.ActionRelease(InputDefaults.MoveUp);
        Expect(Is(playerUp, drop - playerSwim), $"swimming: holding Up in the sea the player moves {Vertical(playerUp)}; its swimming speed less the drop is {Vertical(drop - playerSwim)}");
        Expect(Is(bossUnderPlayersUp, drop),
            $"swimming: the boss swam when the PLAYER's Up key was held — he moves {Vertical(bossUnderPlayersUp)} where a body left alone sinks {M(drop)} m/s (a fighter reads Controls, never Input)");

        Input.ActionPress("move_down");
        (float playerDown, float bossUnderPlayersDown) = await Sinking(player, boss);
        Input.ActionRelease("move_down");
        Expect(Is(playerDown, drop + playerSwim), $"swimming: holding Down in the sea the player moves {Vertical(playerDown)}; its swimming speed plus the drop is {Vertical(drop + playerSwim)}");
        Expect(Is(bossUnderPlayersDown, drop),
            $"swimming: the boss dived when the PLAYER's Down key was held — he moves {Vertical(bossUnderPlayersDown)} where a body left alone sinks {M(drop)} m/s (a fighter reads Controls, never Input)");

        // The boss's own pad, Up then Down: he swims, and now the player must go on sinking.
        pad.Hold(ControlAction.MoveUp);
        (float playerUnderHisUp, float bossUp) = await Sinking(player, boss);
        pad.Hold(ControlAction.MoveUp, false);
        Expect(Is(bossUp, drop - bossSwim),
            $"swimming: a boss whose pad holds Up must swim up — he moves {Vertical(bossUp)}; his swimming speed less the drop is {Vertical(drop - bossSwim)}");
        Expect(Is(playerUnderHisUp, drop), $"swimming: the player swam when the BOSS's pad held Up — it moves {Vertical(playerUnderHisUp)} where a body left alone sinks {M(drop)} m/s");

        pad.Hold(ControlAction.MoveDown);
        (float playerUnderHisDown, float bossDown) = await Sinking(player, boss);
        pad.Hold(ControlAction.MoveDown, false);
        Expect(Is(bossDown, drop + bossSwim),
            $"swimming: a boss whose pad holds Down must swim down — he moves {Vertical(bossDown)}; his swimming speed plus the drop is {Vertical(drop + bossSwim)}");
        Expect(Is(playerUnderHisDown, drop), $"swimming: the player dived when the BOSS's pad held Down — it moves {Vertical(playerUnderHisDown)} where a body left alone sinks {M(drop)} m/s");

        GD.Print($"  boss     swimming       in the sea (drop {M(drop)} m/s) the player's Up / Down swim the player {M(-playerUp)} m/s up / {M(playerDown)} down and leave a boss sinking {M(bossUnderPlayersUp)} / {M(bossUnderPlayersDown)} · " +
                 $"his own pad swims him {M(-bossUp)} m/s up / {M(bossDown)} down and leaves the player sinking {M(playerUnderHisUp)} / {M(playerUnderHisDown)}");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- 3f. his rules, one at a time

    private static BossRule Rule(Node boss, string name)
    {
        foreach (BossRule rule in boss.GetNode<BossBrain>("BossBrain").Rules.Rules)
            if (rule.Name == name) return rule;
        return null;
    }

    // ---------------------------------------------------------------- 5. zone 6's own kits (v0.12.1)

    /// <summary>A zone-6 boss on its own kit, its brain asleep: the check presses its buttons.</summary>
    private (CharacterController Boss, VirtualPad Pad) StageAsleep(Node2D stage, BossDef def, Vector2 at)
    {
        CharacterController boss = StageBoss(stage, def, at);
        boss.GetNode<BossBrain>("BossBrain").Sleep();
        return (boss, (VirtualPad)boss.Controls);
    }

    /// <summary>A player that stands where it is put (its own pad, never pressed).</summary>
    private static CharacterController StillPlayer(Node2D stage, float x)
    {
        CharacterController player = Spawn<CharacterController>(stage, PlayerScene, new Vector2(x, FloorY - 32f * Dp));
        player.UseControls(new VirtualPad());
        return player;
    }

    /// <summary>
    /// The Ferryman (Zone6.gdd §4.1) on his own kit: the Undertow drags a still player toward
    /// him at its speed and he sweeps at its end; an obol takes its toll of ult charge; the
    /// Skiff Ram waits out its telegraph, rides at its speed and throws up what it hits.
    /// </summary>
    private async Task ProbeTheFerryman()
    {
        BossDef def = BossTable.Ferryman;
        Node2D stage = BuildStage(0f, 6000f * Dp);
        (CharacterController boss, VirtualPad pad) = StageAsleep(stage, def, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        Expect(boss is Ferryman && def.ScenePath.EndsWith("Ferryman.tscn"), "ferryman: the row does not field the Ferryman's own kit");
        var ferryman = boss as Ferryman;
        if (ferryman == null) { await Strike(stage); return; }
        CharacterController player = StillPlayer(stage, 3000f * Dp - Units.Px(11f));
        await Ticks(20);

        // Undertow: 2 s of pull measured on a player who does not move.
        float hp0 = player.CurrentHP;
        pad.Facing = -1f;
        pad.Tap(ControlAction.Skill2);
        // A button is read on the body's process frame, which need not fall in the next tick.
        for (int i = 0; i < 30 && !ferryman.Undertowing; i++) await Ticks(1);
        Expect(ferryman.Undertowing, "ferryman: Skill2 did not start the Undertow");
        float x0 = player.GlobalPosition.X;
        await Ticks(120);
        float pulled = (player.GlobalPosition.X - x0) / Units.PixelsPerMeter;
        float expected = Ferryman.UndertowPullMps * 2f;
        Expect(Mathf.Abs(pulled - expected) <= expected * 0.15f, $"ferryman: the Undertow dragged a still player {pulled:0.0} m in 2 s; at {Ferryman.UndertowPullMps} m/s it is {expected:0.0} m");
        for (int i = 0; i < 60 && ferryman.Undertowing; i++) await Ticks(1);
        await Ticks(3);
        Expect(!ferryman.Undertowing && player.CurrentHP < hp0, $"ferryman: the Undertow's end must deliver the player to his oar (HP {hp0:0} → {player.CurrentHP:0})");
        GD.Print($"  boss     ferryman       the Undertow drags a still player {pulled:0.0} m in 2 s (design {expected:0.0}) and ends in a sweep that lands");
        await Strike(stage);

        // The toll: an obol that lands takes 150 of the player's ult charge.
        stage = BuildStage(0f, 6000f * Dp);
        (boss, pad) = StageAsleep(stage, def, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        ferryman = (Ferryman)boss;
        player = StillPlayer(stage, 3000f * Dp - Units.Px(8f));
        await Ticks(20);
        player.GainUltCharge(600f);
        float charge = player.UltCharge;
        // His senses feed the throw's reach; the brain is asleep, so take one reading by hand.
        pad.Facing = -1f;
        pad.Aim = player.GlobalPosition;
        boss.GetNode<BossBrain>("BossBrain").Sense?.Invoke(0.1f);
        pad.Tap(ControlAction.Skill1);
        for (int i = 0; i < 120 && Mathf.IsEqualApprox(player.UltCharge, charge); i++) await Ticks(1);
        float toll = charge - player.UltCharge;
        Expect(toll >= Ferryman.ObolUltToll - 0.5f && Mathf.Abs(toll % Ferryman.ObolUltToll) < 0.5f,
            $"ferryman: an obol took {toll:0} ult charge from a player 8 m away; the toll is {Ferryman.ObolUltToll:0} a coin");
        GD.Print($"  boss     ferryman       the obols (a fan at 45°, aimed by range under the place's gravity) take {toll:0} ult charge from a player 8 m away");
        await Strike(stage);

        // The Skiff Ram: below half HP; still through the telegraph, then a ride at its speed.
        stage = BuildStage(0f, 8000f * Dp);
        (boss, pad) = StageAsleep(stage, def, new Vector2(2000f * Dp, FloorY - 32f * Dp));
        ferryman = (Ferryman)boss;
        player = StillPlayer(stage, 2000f * Dp + Units.Px(9f));
        await Ticks(20);
        boss.TakeHit(new HitInfo(boss.MaxHP * 0.6f), boss.GlobalPosition + new Vector2(-50f * Dp, 0f));
        Expect(ferryman.InPhaseTwo, "ferryman: at 40% HP he is not in phase two");
        boss.GetNode<BossBrain>("BossBrain").Sense?.Invoke(0.1f);
        float startX = boss.GlobalPosition.X;
        hp0 = player.CurrentHP;
        ferryman.BeginRam();
        await Ticks(Mathf.FloorToInt(Ferryman.RamTelegraph * 60f) - 4);
        float duringTelegraph = boss.GlobalPosition.X - startX;
        float speed = 0f, knockUp = 0f;
        for (int i = 0; i < 90 && ferryman.Ramming; i++)
        {
            await Ticks(1);
            speed = Mathf.Max(speed, boss.Velocity.X);
            knockUp = Mathf.Min(knockUp, player.Velocity.Y);
        }
        Expect(Mathf.Abs(duringTelegraph) < Units.Px(0.5f), $"ferryman: he moved {duringTelegraph / Units.PixelsPerMeter:0.0} m during the ram's telegraph");
        Expect(Mathf.Abs(speed / Units.PixelsPerMeter - Ferryman.RamSpeedMps) <= 1.5f, $"ferryman: the skiff rode at {speed / Units.PixelsPerMeter:0.0} m/s; the design is {Ferryman.RamSpeedMps} m/s");
        Expect(player.CurrentHP < hp0 && knockUp < -Units.Px(8f), $"ferryman: the ram must hit the player in its path and throw it up (HP {hp0:0} → {player.CurrentHP:0}, up {-knockUp / Units.PixelsPerMeter:0.0} m/s)");
        GD.Print($"  boss     ferryman       the Skiff Ram holds still through its {Ferryman.RamTelegraph} s telegraph, rides at {speed / Units.PixelsPerMeter:0.0} m/s, throws the player up at {-knockUp / Units.PixelsPerMeter:0.0} m/s");
        await Strike(stage);
    }

    /// <summary>
    /// The Asura of Wrath (Zone6.gdd §5.1) on its own kit: Rising Wrath scales its cooldowns
    /// and attack interval with the HP it has lost; below half it is enraged — the cue, and a
    /// fourth arm in the flurry; the vajra strikes on its way out and again on its way back.
    /// </summary>
    private async Task ProbeTheAsura()
    {
        BossDef def = BossTable.Asura;
        Node2D stage = BuildStage(0f, 6000f * Dp);
        (CharacterController boss, VirtualPad pad) = StageAsleep(stage, def, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        Expect(boss is AsuraWrath && def.ScenePath.EndsWith("AsuraWrath.tscn"), "asura: the row does not field the Asura's own kit");
        var asura = boss as AsuraWrath;
        if (asura == null) { await Strike(stage); return; }
        CharacterController player = StillPlayer(stage, 3000f * Dp - Units.Px(2.5f));
        var enrages = new List<Cue>();
        void Heard(Cue cue) { if (cue.Owner == "asura_wrath" && cue.Action == "passive.wrath.enrage") enrages.Add(cue); }
        CueBus.Raised += Heard;
        try
        {
            await Ticks(10);
            float interval = asura.AttackIntervalSeconds;
            Expect(Mathf.IsEqualApprox(boss.CooldownScale, 1f) && !asura.Enraged, "asura: at full HP its wrath must scale nothing");

            // 51%: wrath ×0.804, not yet enraged. A flurry is three arms.
            boss.TakeHit(new HitInfo(boss.MaxHP * 0.49f), boss.GlobalPosition + new Vector2(50f * Dp, 0f));
            await Ticks(2);
            Expect(Mathf.IsEqualApprox(boss.CooldownScale, 1f - 0.4f * 0.49f, 1e-3f) && Mathf.IsEqualApprox(asura.AttackIntervalSeconds, interval * (1f - 0.4f * 0.49f), 1e-3f),
                $"asura: at 51% HP Rising Wrath must scale cooldowns and the attack interval ×{1f - 0.4f * 0.49f:0.000} (×{boss.CooldownScale:0.000}, {asura.AttackIntervalSeconds:0.00} s of {interval:0.00} s)");
            Expect(!asura.Enraged && enrages.Count == 0, "asura: enraged above half HP");
            await Ticks(45);                      // past the stun of a blow that size
            pad.Facing = -1f;
            float beforeFlurry = player.CurrentHP;
            pad.Tap(ControlAction.Attack);
            await Ticks(40);
            Expect(asura.LastFlurryHits == AsuraWrath.FlurryHits, $"asura: a flurry at 51% HP was {asura.LastFlurryHits} arms; it is {AsuraWrath.FlurryHits}");
            float flurried = beforeFlurry - player.CurrentHP;
            float flurryWants = AsuraWrath.FlurryHits * AsuraWrath.FlurryDamage * boss.DamageDealtScale;
            Expect(Mathf.IsEqualApprox(flurried, flurryWants, 0.05f),
                $"asura: a flurry dealt {flurried:0.#}; every arm must land ({AsuraWrath.FlurryHits} × {AsuraWrath.FlurryDamage} × {boss.DamageDealtScale:0.00} = {flurryWants:0.#}) — only the last arm shoves (KNOWLEDGE v0.12.3)");

            // 49%: enraged, once; four arms.
            boss.TakeHit(new HitInfo(boss.MaxHP * 0.02f), boss.GlobalPosition + new Vector2(50f * Dp, 0f));
            await Ticks(2);
            Expect(asura.Enraged && enrages.Count == 1, $"asura: below half HP it must be enraged and say so once ({enrages.Count} cue(s))");
            await Ticks(Mathf.CeilToInt(asura.AttackIntervalSeconds * 60f) + 20);
            pad.Tap(ControlAction.Attack);
            await Ticks(40);
            Expect(asura.LastFlurryHits == AsuraWrath.EnragedFlurryHits, $"asura: an enraged flurry was {asura.LastFlurryHits} arms; it is {AsuraWrath.EnragedFlurryHits}");
            boss.TakeHit(new HitInfo(boss.MaxHP * 0.24f), boss.GlobalPosition + new Vector2(50f * Dp, 0f));
            await Ticks(2);
            Expect(Mathf.IsEqualApprox(boss.CooldownScale, 0.7f, 2e-3f) && enrages.Count == 1, $"asura: at 25% HP wrath must be ×0.70 (×{boss.CooldownScale:0.000}) and the enrage not said again");
            GD.Print($"  boss     asura          Rising Wrath ×1.00 → ×{1f - 0.4f * 0.49f:0.00} at 51% → ×0.70 at 25% on cooldowns and the attack interval · enraged once below 50%: the flurry goes from {AsuraWrath.FlurryHits} arms to {asura.LastFlurryHits}");
        }
        finally
        {
            CueBus.Raised -= Heard;
        }
        await Strike(stage);

        // The vajra: out 12 m and back; a player 4 m away is struck going and coming (the two
        // blows land more than the player's 0.8 s of post-hit grace apart).
        stage = BuildStage(0f, 6000f * Dp);
        (boss, pad) = StageAsleep(stage, def, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        asura = (AsuraWrath)boss;
        player = StillPlayer(stage, 3000f * Dp - Units.Px(4f));
        await Ticks(20);
        float hp0 = player.CurrentHP;
        pad.Facing = -1f;
        pad.Tap(ControlAction.Skill2);
        Vajra vajra = null;
        for (int i = 0; i < 10 && vajra == null; i++)
        {
            await Ticks(1);
            foreach (Node child in stage.GetChildren()) if (child is Vajra thrown) vajra = thrown;
        }
        int hitsOut = 0, hitsBack = 0;
        bool turned = false;
        for (int i = 0; i < 180 && vajra != null && GodotObject.IsInstanceValid(vajra); i++)
        {
            hitsOut = vajra.HitsOut;
            hitsBack = vajra.HitsBack;
            turned |= vajra.Returning;
            await Ticks(1);
        }
        Expect(vajra != null && turned, "asura: the vajra was not thrown, or never turned back");
        Expect(hitsOut == 1 && hitsBack == 1, $"asura: the vajra struck a player 4 m away {hitsOut} time(s) going and {hitsBack} coming back; once each way");
        Expect(player.CurrentHP < hp0, "asura: the vajra's blows did no damage");
        GD.Print($"  boss     asura          the vajra flies {AsuraWrath.VajraReachM} m and back: {hitsOut} blow going, {hitsBack} coming back, {hp0 - player.CurrentHP:0} damage");
        await Strike(stage);
    }

    /// <summary>
    /// Māra (Mara.gdd §5–§6) on his own kit, the wheel's realms pushed by hand as the wheel
    /// would push them: Claw Rake's two swipes after its tell, three under Wrath, every one
    /// landing; the Noose yanks and bites a fighter on the floor and passes under one a metre up;
    /// the Hand slams where the player stood and throws them up; Doubt doubles a tell and a
    /// Hand, only one of them real; each realm's arrival — the leap to the throne and back, Wrath
    /// Fire, the Gorge's pull and bite, the Chain Hooks, the Blind Charge and its two images,
    /// which pop without hurting him and go when the realm does.
    /// </summary>
    private async Task ProbeMara()
    {
        BossDef def = BossTable.Mara;
        Node2D stage = BuildStage(0f, 8000f * Dp);
        (CharacterController boss, VirtualPad pad) = StageAsleep(stage, def, new Vector2(4000f * Dp, FloorY - 32f * Dp));
        Expect(boss is Mara && def.ScenePath.EndsWith("Mara.tscn") && def.Signature == WheelTable.Signature, "māra: the row does not field Māra's own kit and his wheel");
        var mara = boss as Mara;
        if (mara == null) { await Strike(stage); return; }
        CharacterController player = StillPlayer(stage, 4000f * Dp - Units.Px(3f));
        await Ticks(20);
        float scale = boss.DamageDealtScale;

        // Claw Rake: a tell, then two swipes; only the last shoves, so both land.
        float hp0 = player.CurrentHP;
        pad.Facing = -1f;
        pad.Tap(ControlAction.Attack);
        for (int i = 0; i < 30 && !mara.TellShowing; i++) await Ticks(1);
        bool told = mara.TellShowing && !mara.TellDoubled;
        await Ticks(Mathf.CeilToInt((Mara.ClawTell + Mara.ClawGap) * 60f) + 6);
        float raked = hp0 - player.CurrentHP;
        Expect(told && mara.LastSwipes == Mara.ClawSwipes && Mathf.IsEqualApprox(raked, Mara.ClawSwipes * Mara.ClawDamage * scale, 0.05f),
            $"māra: Claw Rake must show a single tell, then {Mara.ClawSwipes} swipes that both land ({mara.LastSwipes} swipe(s), {raked:0.#} damage; {Mara.ClawSwipes} × {Mara.ClawDamage} × {scale:0.00})");
        // Under Wrath, three.
        mara.RealmLanded(WheelRealm.Asuras, arrival: false);
        await Ticks(Mathf.CeilToInt(boss.AttackIntervalSeconds * 60f) + 40);
        pad.Tap(ControlAction.Attack);
        await Ticks(Mathf.CeilToInt((Mara.ClawTell + 2f * Mara.ClawGap) * 60f) + 10);
        Expect(mara.LastSwipes == Mara.WrathClawSwipes, $"māra: under Wrath a rake must be {Mara.WrathClawSwipes} swipes, not {mara.LastSwipes}");
        GD.Print($"  boss     māra           Claw Rake: a {Mara.ClawTell} s tell, {Mara.ClawSwipes} swipes for {raked:0.#} at level 1 (both land: only the last shoves) · {mara.LastSwipes} under Wrath");
        await Strike(stage);

        // The Noose: on the floor it catches, yanks and bites; a metre up it passes under.
        stage = BuildStage(0f, 8000f * Dp);
        (boss, pad) = StageAsleep(stage, def, new Vector2(4000f * Dp, FloorY - 32f * Dp));
        mara = (Mara)boss;
        player = StillPlayer(stage, 4000f * Dp - Units.Px(9f));
        AddBox(stage, new Rect2(4000f * Dp + Units.Px(8f), FloorY - Units.Px(1f), Units.Px(2f), Units.Px(1f)));
        CharacterController above = StillPlayer(stage, 4000f * Dp + Units.Px(9f));
        above.GlobalPosition = new Vector2(4000f * Dp + Units.Px(9f), FloorY - Units.Px(1f) - 32f * Dp);
        await Ticks(20);
        hp0 = player.CurrentHP;
        float aboveHp = above.CurrentHP;
        float x0 = player.GlobalPosition.X;
        pad.Facing = -1f;
        pad.Tap(ControlAction.Skill1);
        bool yanked = false;
        for (int i = 0; i < 120 && player.CurrentHP >= hp0 - 0.01f; i++)
        {
            await Ticks(1);
            yanked |= mara.Yanking;
        }
        float pulled = (player.GlobalPosition.X - x0) / Units.PixelsPerMeter;
        Expect(yanked && pulled > 4f && Mathf.IsEqualApprox(hp0 - player.CurrentHP, Mara.NooseDamage * scale, 0.05f),
            $"māra: the Noose must catch a fighter on the floor 9 m away, yank them to his claws and bite for {Mara.NooseDamage * scale:0.#} (yanked {yanked}, pulled {pulled:0.0} m, {hp0 - player.CurrentHP:0.#} damage)");
        // The other way, at the fighter a metre up: the noose passes under.
        await Ticks(Mathf.CeilToInt(Mara.NooseCooldown * 60f) + 10);
        pad.Facing = 1f;
        pad.Tap(ControlAction.Skill1);
        MaraNoose thrown = null;
        for (int i = 0; i < 60 && thrown == null; i++)
        {
            await Ticks(1);
            foreach (Node child in stage.GetChildren()) if (child is MaraNoose noose && noose.Position.X > 4000f * Dp) thrown = noose;
        }
        for (int i = 0; i < 90 && thrown != null && GodotObject.IsInstanceValid(thrown); i++) await Ticks(1);
        Expect(thrown != null && Mathf.IsEqualApprox(above.CurrentHP, aboveHp) && !mara.Yanking, $"māra: a fighter a metre up must clear the Noose ({aboveHp:0} → {above.CurrentHP:0})");
        GD.Print($"  boss     māra           the Noose catches a fighter 9 m away on the floor, drags them {pulled:0.0} m in {Mara.NooseYankSeconds} s and bites for {hp0 - player.CurrentHP:0.#}; a metre up it passes under");
        await Strike(stage);

        // The Hand of the Wheel: where the player stood, after a 1 s shadow — a slam and a throw up.
        stage = BuildStage(0f, 8000f * Dp);
        (boss, pad) = StageAsleep(stage, def, new Vector2(4000f * Dp, FloorY - 32f * Dp));
        mara = (Mara)boss;
        player = StillPlayer(stage, 4000f * Dp - Units.Px(7f));
        await Ticks(20);
        mara.RealmLanded(WheelRealm.Animals, arrival: false);
        mara.RealmLanded(WheelRealm.Hell, arrival: false);     // Hell, as the fight opens: Doubt holds
        mara.RealmLanded(WheelRealm.Asuras, arrival: false);   // …and then not: one plain Hand
        hp0 = player.CurrentHP;
        pad.Tap(ControlAction.Skill2);
        MaraStrike hand = null;
        for (int i = 0; i < 30 && hand == null; i++)
        {
            await Ticks(1);
            foreach (Node child in stage.GetChildren()) if (child is MaraStrike { Kind: MaraStrikeKind.Hand } strike) hand = strike;
        }
        bool offWheel = mara.HandOffWheel;
        float handX = hand != null ? hand.GlobalPosition.X : 0f;
        float knockUp = 0f;
        for (int i = 0; i < 120 && player.CurrentHP >= hp0 - 0.01f; i++)
        {
            await Ticks(1);
            knockUp = Mathf.Min(knockUp, player.Velocity.Y);
        }
        for (int i = 0; i < 10; i++) { await Ticks(1); knockUp = Mathf.Min(knockUp, player.Velocity.Y); }
        Expect(hand != null && offWheel && Mathf.Abs(handX - (4000f * Dp - Units.Px(7f))) < 2f * Dp && Mathf.IsEqualApprox(hp0 - player.CurrentHP, Mara.HandDamage * scale, 0.05f)
               && knockUp < -Units.Px(8f),
            $"māra: the Hand must fall where the player stood, hold the wheel, deal {Mara.HandDamage * scale:0.#} and throw them up (dealt {hp0 - player.CurrentHP:0.#}, up {-knockUp / Units.PixelsPerMeter:0.0} m/s)");

        // Doubt: a tell and a Hand each come in a pair; only one of the pair is real.
        mara.RealmLanded(WheelRealm.Hell, arrival: false);
        await Ticks(Mathf.CeilToInt(boss.AttackIntervalSeconds * 60f) + 30);
        pad.Facing = -1f;
        pad.Tap(ControlAction.Attack);
        for (int i = 0; i < 30 && !mara.TellShowing; i++) await Ticks(1);
        bool doubledTell = mara.TellShowing && mara.TellDoubled;
        await Ticks(60);
        for (int i = 0; i < 900 && mara.ESkillCooldown.Remaining > 0f; i++) await Ticks(1);   // the first Hand's cooldown
        pad.Tap(ControlAction.Skill2);
        var pair = new List<MaraStrike>();
        for (int i = 0; i < 30 && pair.Count < 2; i++)
        {
            await Ticks(1);
            pair.Clear();
            foreach (Node child in stage.GetChildren()) if (child is MaraStrike { Kind: MaraStrikeKind.Hand } strike && !strike.Struck) pair.Add(strike);
        }
        int real = pair.FindAll(strike => strike.Real).Count;
        MaraStrike falseHand = pair.Find(strike => !strike.Real);
        await Ticks(Mathf.CeilToInt(Mara.HandTell * 60f) + 6);
        Expect(doubledTell && pair.Count == 2 && real == 1 && (falseHand == null || !GodotObject.IsInstanceValid(falseHand)),
            $"māra: under Doubt a tell must come doubled ({doubledTell}) and the Hand in a pair, one real ({pair.Count} hands, {real} real), the false one gone before the slam");
        GD.Print($"  boss     māra           the Hand of the Wheel falls where the player stood after {Mara.HandTell} s: {Mara.HandDamage * scale:0.#} and a throw up at {-knockUp / Units.PixelsPerMeter:0.0} m/s · under Doubt a tell and a Hand come in pairs, one real");
        await Strike(stage);

        // The realms' arrivals.
        stage = BuildStage(0f, 8000f * Dp);
        var perch = new Vector2(4000f * Dp, FloorY - 32f * Dp);
        (boss, pad) = StageAsleep(stage, def, perch);
        mara = (Mara)boss;
        player = StillPlayer(stage, 4000f * Dp - Units.Px(8f));
        boss.GlobalPosition = perch + new Vector2(Units.Px(6f), 0f);
        await Ticks(20);
        Vector2 floorSpot = boss.GlobalPosition;
        mara.RealmLanded(WheelRealm.Gods, arrival: true);
        bool leapt = mara.Leaping;
        await Ticks(Mathf.CeilToInt(Mara.ThroneLeapSeconds * 60f) + 8);
        bool throned = mara.OnThrone && boss.GlobalPosition.DistanceTo(perch) < 6f;
        mara.RealmLanded(WheelRealm.Asuras, arrival: true);
        int waves = 0;
        foreach (Node child in stage.GetChildren()) if (child is WrathFireWave) waves++;
        await Ticks(Mathf.CeilToInt(Mara.ThroneLeapSeconds * 60f) + 8);
        bool down = !mara.OnThrone && boss.GlobalPosition.DistanceTo(floorSpot) < 6f;
        Expect(leapt && throned && down, $"māra: the gods' realm must take him onto the throne (his perch) and the next realm back down (leapt {leapt}, throned {throned}, back {down})");
        Expect(waves == 2, $"māra: the asuras' arrival must be Wrath Fire, two waves ({waves})");

        // Gorge: a player 8 m off is pulled in and bitten.
        await Ticks(90);
        player.GlobalPosition = new Vector2(boss.GlobalPosition.X - Units.Px(8f), FloorY - 32f * Dp);
        await Ticks(5);
        hp0 = player.CurrentHP;
        x0 = player.GlobalPosition.X;
        mara.RealmLanded(WheelRealm.HungryGhosts, arrival: true);
        bool gorging = mara.Gorging;
        await Ticks(Mathf.CeilToInt(Mara.GorgeSeconds * 60f) + 6);
        float drawn = (player.GlobalPosition.X - x0) / Units.PixelsPerMeter;
        Expect(gorging && drawn > 5f && player.CurrentHP < hp0, $"māra: the Gorge must pull a player 8 m off toward him and bite (pulled {drawn:0.0} m, HP {hp0:0} → {player.CurrentHP:0})");

        // Chain Hooks: two, one real.
        await Ticks(60);
        mara.RealmLanded(WheelRealm.Hell, arrival: true);
        var hooks = new List<ChainHook>();
        foreach (Node child in stage.GetChildren()) if (child is ChainHook hook) hooks.Add(hook);
        Expect(hooks.Count == 2 && hooks.FindAll(hook => hook.Real).Count == 1, $"māra: hell's arrival must be two Chain Hooks, one real ({hooks.Count}, {hooks.FindAll(hook => hook.Real).Count} real)");

        // Blind Charge: he charges with two images; they stay, pop without hurting him, and go with the realm.
        await Ticks(90);
        mara.RealmLanded(WheelRealm.Animals, arrival: true);
        bool charging = mara.Charging;
        float chargeSpeed = 0f;
        for (int i = 0; i < 30; i++)
        {
            await Ticks(1);
            chargeSpeed = Mathf.Max(chargeSpeed, Mathf.Abs(boss.Velocity.X));
        }
        for (int i = 0; i < 120 && mara.Charging; i++) await Ticks(1);
        int images = 0;
        foreach (MaraImage image in mara.Images) if (GodotObject.IsInstanceValid(image) && !image.Popped) images++;
        MaraImage first = mara.Images.Count > 0 ? mara.Images[0] : null;
        float bossHp = boss.CurrentHP;
        float onImage = first != null ? first.TakeHit(new HitInfo(500f), first.GlobalPosition) : -1f;
        bool popped = first != null && first.Popped;
        Expect(charging && Mathf.Abs(chargeSpeed / Units.PixelsPerMeter - Mara.ChargeSpeedMps) <= 1.5f && images == Mara.ImageCount,
            $"māra: the animals' arrival must be a Blind Charge at {Mara.ChargeSpeedMps} m/s ({chargeSpeed / Units.PixelsPerMeter:0.0}) leaving {Mara.ImageCount} images ({images})");
        Expect(onImage == 0f && popped && Mathf.IsEqualApprox(boss.CurrentHP, bossHp), $"māra: a blow on an image must pop it and hurt nobody (dealt {onImage}, popped {popped})");
        await Ticks(Mathf.CeilToInt(Mara.ImageReform * 60f) + 10);
        bool reformed = first != null && GodotObject.IsInstanceValid(first) && !first.Popped;
        mara.RealmLanded(WheelRealm.Humans, arrival: true);
        await Ticks(2);
        Expect(reformed && mara.Images.Count == 0, $"māra: a popped image must reform after {Mara.ImageReform} s ({reformed}) and the images go with the animals' realm ({mara.Images.Count} left)");
        GD.Print($"  boss     māra           arrivals: onto the throne and back · Wrath Fire ×{waves} · the Gorge pulls {drawn:0.0} m and bites · {hooks.Count} Chain Hooks, one real · a Blind Charge at {chargeSpeed / Units.PixelsPerMeter:0.0} m/s with {images} images that pop and reform");
        await Strike(stage);
    }

    private static CharacterController StageBoss(Node2D stage, BossDef def, Vector2 perch)
    {
        CharacterController boss = Spawn<CharacterController>(stage, def.ScenePath, perch);
        ((IBossFighter)boss).BeginFight(def, 1, Unbound(perch));
        return boss;
    }

    /// <summary>A one-perch arena whose boss keeps its rules' own pace (v0.22.5, FOES.gdd §8.4b): this check
    /// gives each rule the one situation it is for and times it, so the dial — which only ever holds an attack
    /// back, by the story, the node and the day — is switched off here, as a brain is put to sleep to test a kit
    /// alone. How a boss rests between attacks is BossAggressionCheck's. The fights on the shipped arenas go
    /// through the mission and fight with the dial a debug fight is given (the gentlest story's).</summary>
    private static BossArena Unbound(Vector2 perch) => new(new[] { perch }, 0) { Dial = BossAggression.Unbound };

    /// <summary>A thin one-way ledge, like the balcony: stood on from above, jumped through
    /// from below.</summary>
    private static void AddLedge(Node2D stage, Rect2 rect)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerPlatform, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size }, OneWayCollision = true });
        stage.AddChild(body);
    }

    /// <summary>
    /// BOSS PumpKing's rules, each given the one situation it exists for. The fight probe
    /// shows them working together on his own map, where a rule that never fires can hide
    /// behind another that happens to cover for it; here each has to do its own job:
    /// his legs take him back to his perch (on the level, and up onto a ledge he was knocked
    /// off), he turns to face the player, sets his head off when it is beside them, and
    /// sets it off when it has rolled on past them so that he gets it back.
    /// </summary>
    private async Task ProbeHisRules()
    {
        BossDef def = BossTable.PumpKing;
        var perch = new Vector2(3000f * Dp, FloorY - 32f * Dp);

        // --- hold perch, on the level: set down 5 m away he walks back and stays.
        Node2D stage = BuildStage(0f, 6000f * Dp);
        CharacterController boss = StageBoss(stage, def, perch);
        await Ticks(20);
        StandAt(boss, new Vector2(perch.X - Units.Px(5f), FloorY));
        int walked = -1;
        for (int i = 0; i < 60 * 4 && walked < 0; i++)
        {
            await Ticks(1);
            if (Mathf.Abs(boss.GlobalPosition.X - perch.X) < Units.Px(1f)) walked = i + 1;
        }
        Expect(walked >= 0, $"his rules: set down 5 m from his perch the boss did not walk back (he stands {M(Mathf.Abs(boss.GlobalPosition.X - perch.X))} m off it)");
        await Ticks(60);
        float wander = 0f;
        for (int i = 0; i < 120; i++)
        {
            await Ticks(1);
            wander = Mathf.Max(wander, Mathf.Abs(boss.GlobalPosition.X - perch.X));
        }
        Expect(wander < Units.Px(1.5f), $"his rules: back on his perch the boss kept wandering {M(wander)} m off it; he must stand to throw");
        await Strike(stage);

        // --- hold perch, from below: knocked off a ledge 5 m up, he walks under it and jumps back on.
        stage = BuildStage(0f, 6000f * Dp);
        float ledgeTop = FloorY - Units.Px(5f);
        AddLedge(stage, new Rect2(perch.X - Units.Px(3f), ledgeTop, Units.Px(6f), 12f * Dp));
        var high = new Vector2(perch.X, ledgeTop - 32f * Dp);
        boss = StageBoss(stage, def, high);
        await Ticks(20);
        var ledgeFeet = new Vector2(high.X, ledgeTop);
        Expect(boss.IsOnFloor() && boss.Feet.DistanceTo(ledgeFeet) < Units.Px(0.5f),
            $"his rules: the boss does not stand on a one-way ledge (his feet are {M(boss.Feet.DistanceTo(ledgeFeet))} m off it)");
        StandAt(boss, new Vector2(high.X - Units.Px(6f), FloorY));
        int climbed = -1;
        for (int i = 0; i < 60 * 6 && climbed < 0; i++)
        {
            await Ticks(1);
            if (boss.IsOnFloor() && boss.Feet.DistanceTo(ledgeFeet) < Units.Px(1f)) climbed = i + 1;
        }
        Expect(climbed >= 0, $"his rules: knocked 5 m down off his perch the boss did not get back onto it (he is {M(boss.Feet.DistanceTo(ledgeFeet))} m from it)");
        await Strike(stage);

        // --- soul home (v0.15 round 2): knocked off a perch 12 m up — more than any jump climbs,
        // a tower's top on his castle — he flies back up in Soul Form.
        stage = BuildStage(0f, 6000f * Dp);
        float towerTop = FloorY - Units.Px(12f);
        AddLedge(stage, new Rect2(perch.X - Units.Px(3f), towerTop, Units.Px(6f), 12f * Dp));
        var top = new Vector2(perch.X, towerTop - 32f * Dp);
        boss = StageBoss(stage, def, top);
        var homing = (PumpKing)boss;
        await Ticks(20);
        var topFeet = new Vector2(top.X, towerTop);
        StandAt(boss, new Vector2(top.X - Units.Px(5f), FloorY));
        int home = -1;
        bool soared = false;
        for (int i = 0; i < 60 * 10 && home < 0; i++)
        {
            await Ticks(1);
            soared |= homing.CurrentState == PumpKing.PKState.Soul;
            if (soared && homing.CurrentState != PumpKing.PKState.Soul && boss.IsOnFloor() && boss.Feet.DistanceTo(topFeet) < Units.Px(1.5f))
                home = i + 1;
        }
        Expect(soared, "his rules: knocked 12 m below his perch the boss never took to Soul Form (the 'soul home' rule)");
        Expect(home >= 0, $"his rules: knocked 12 m below his perch the boss did not get back onto it (he is {M(boss.Feet.DistanceTo(topFeet))} m off)");
        GD.Print($"  boss     soul home      knocked 12 m below his perch he flies back up in Soul Form and stands on it after {home * Tick:0.0} s");
        await Strike(stage);

        // --- bowl: with the player 6 m off on the flat he pumps once (the range calls for one)
        // and throws; the head goes off on the first thing it touches — the player, or the floor
        // beside them — and hurts them. Then the magazine gives it back. (Until v0.15 his head
        // rolled, and two more rules set it off: "detonate" beside the player and "call back"
        // when it rolled away. A head that bursts where it lands left them nothing to do.)
        stage = BuildStage(0f, 6000f * Dp);
        CharacterController player = Spawn<CharacterController>(stage, PlayerScene, perch + new Vector2(-Units.Px(6f), 0f));
        boss = StageBoss(stage, def, perch);
        var pk = (PumpKing)boss;
        float hp = player.CurrentHP;
        int thrown = -1, pumpsAtThrow = 0;
        for (int i = 0; i < 60 * 6 && thrown < 0; i++)
        {
            pumpsAtThrow = pk.PumpStacks;                                   // what he holds going into the tick he throws on
            await Ticks(1);
            if (pk.HasLiveHead) thrown = i + 1;
        }
        Expect(boss.FacingDirection.X < 0f, "his rules: on his perch the boss must turn to face a player on his left");
        Expect(Rule(boss, "detonate") == null && Rule(boss, "call back") == null,
            "his rules: a head that bursts where it lands leaves 'detonate' and 'call back' nothing to do; they must be gone");
        Expect(thrown >= 0, "his rules: with the player 6 m away the boss never threw his head");
        Expect(pumpsAtThrow == 1, $"his rules: 6 m away the range calls for one pump before a throw; he threw at {pumpsAtThrow}");
        int flew = 0;
        for (; flew < 60 * 3 && pk.HasLiveHead; flew++) await Ticks(1);
        float cost = hp - player.CurrentHP;
        Expect(!pk.HasLiveHead && flew < 60, $"his rules: his head flew {flew * Tick:0.0} s; at 6 m it lands within a second");
        Expect(cost > 0f, "his rules: the head he threw at a player 6 m away did not hurt them");
        player.Invincible = true;                                           // what he throws next is not this probe's subject
        int reload = 0;
        for (; reload < 60 * 4 && !pk.HeadReady; reload++) await Ticks(1);
        Expect(pk.HeadReady, "his rules: a head that went off must reload");
        await Strike(stage);

        GD.Print($"  boss     his rules      walks 5 m back to his perch in {walked * Tick:0.0} s and stands within {M(wander)} m of it · jumps back onto a ledge 5 m up in {climbed * Tick:0.0} s · pumps {pumpsAtThrow} and throws at a player 6 m off after {thrown * Tick:0.0} s: it lands in {flew * Tick:0.00} s and costs them {cost:0} HP · back on his neck {reload * Tick:0.0} s later");
    }

    /// <summary>The map a run's selection deals this boss's 4-1, from the shipped maps
    /// alone — like the content check's coverage walk, this check's answer must not depend
    /// on what happens to sit in one developer's <c>user://maps</c>.</summary>
    private static MapCreation.Runtime.CombatMapSelection ShippedArena(BossDef def)
    {
        List<MapCreation.Runtime.CombatMapSelection> dealt = MapCreation.Runtime.CombatMapCatalog.CandidatesFor(
            def.WorldAbbr, 4, MissionType.Boss, MapCreation.Data.CombatMapTerrain.SeaLevel, includeUserMaps: false);
        return dealt.Count > 0 ? dealt[0] : null;
    }

    /// <summary>Where the boss's arena slopes: the columns (px) its ramp tiles span, read
    /// from the same map the run's selection deals the boss.</summary>
    private static (float From, float To) SlopeSpan(BossDef def)
    {
        MapCreation.Runtime.CombatMapSelection map = ShippedArena(def);
        MapCreation.Data.MapLayerData field = MapCreation.Data.MapDocumentQueries.Battlefield(map?.Document);
        float from = float.MaxValue, to = float.MinValue;
        if (field?.Tiles == null) return (0f, 0f);
        foreach (MapCreation.Data.PlacedTile tile in field.Tiles)
        {
            if (!MapCreation.Data.TileRegistry.TryGet(tile.DefId, out MapCreation.Data.TileDef kind)) continue;
            if (kind.Category != MapCreation.Data.TileCategory.Ground || kind.EffectArea?.Kind != MapCreation.Data.ShapeDef.KindPolygon) continue;
            from = Mathf.Min(from, tile.X * MapCreation.Data.MapGrid.PixelsPerCell);
            to = Mathf.Max(to, (tile.X + kind.FootprintW) * MapCreation.Data.MapGrid.PixelsPerCell);
        }
        return to > from ? (from, to) : (0f, 0f);
    }

    // ---------------------------------------------------------------- 4. the fight

    /// <summary>The whole thing, through the real Arena: staged the way debug mode stages a
    /// boss, on the map the run's selection deals to that boss's world.</summary>
    private async Task ProbeTheFight()
    {
        BossDef def = BossTable.PumpKing;

        // What a run would deal his 4-1: his own arena, ahead of the realm's ordinary map.
        MapCreation.Runtime.CombatMapSelection dealt = ShippedArena(def);
        Expect(dealt != null && dealt.Document.Goals.Contains(MapCreation.Data.CombatMapGoals.Boss),
            $"the fight: a Boss mission in {def.WorldAbbr} must be dealt a boss arena (goal 'boss'), not '{dealt?.Document.Name ?? "nothing"}'");
        foreach (MissionType ordinary in new[] { MissionType.Collection, MissionType.Protect, MissionType.Destroy, MissionType.Slaughter })
        {
            foreach (MapCreation.Runtime.CombatMapSelection map in MapCreation.Runtime.CombatMapCatalog.CandidatesFor(
                         def.WorldAbbr, 4, ordinary, MapCreation.Data.CombatMapTerrain.SeaLevel, includeUserMaps: false))
                Expect(!map.Document.Goals.Contains(MapCreation.Data.CombatMapGoals.Boss) || map.Document.Goals.Count > 1,
                    $"the fight: a {ordinary} mission must never be dealt the boss arena '{map.Document.Name}'");
        }
        if (dealt == null) return;

        // The Arena's own debug knobs (the ones `PumpKingBossFight.tscn` presets), with the
        // dealt map named so the fight does not read this machine's user://maps.
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Boss;
        arena.DebugNodeLevel = 4;
        arena.DebugBossId = def.Id;
        arena.DebugCombatMapPath = dealt.AbsolutePath;
        arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(arena);

        await Ticks(60);
        CharacterController boss = null;
        foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.EnemyGroup))
            if (node is CharacterController { Side: CombatSide.Foe } found) boss = found;
        CharacterController player = CharacterController.LocalPlayer;

        Expect(arena.BossId == def.Id, $"the fight: the arena fields '{arena.BossId}', not the staged boss");
        Expect(arena.LevelGoalPoints.Count >= 2, $"the fight: the boss arena has {arena.LevelGoalPoints.Count} perch(es); the boss needs two to change ground");
        Expect(boss != null, "the fight: no boss was staged (was the placeholder fielded? is there a boss arena for its world?)");
        Expect(player != null, "the fight: the arena has no player");
        if (boss == null || player == null)
        {
            arena.QueueFree();
            await Ticks(2);
            return;
        }

        // He opens on the perch farthest from the player, above them.
        Vector2 open = boss.GlobalPosition;
        float farthest = 0f;
        foreach (Vector2 perch in arena.LevelGoalPoints) farthest = Mathf.Max(farthest, perch.DistanceTo(player.GlobalPosition));
        Expect(Mathf.Abs(open.DistanceTo(player.GlobalPosition) - farthest) < Units.Px(1.5f), "the fight: the boss must open on the perch farthest from the player");
        float above = player.GlobalPosition.Y - open.Y;
        Expect(above > Units.Px(6f),
            $"the fight: the boss opens {M(above)} m above the player; his arena is meant to give him the high ground");

        // Since v0.15 his head bursts where it first lands; from round 2 to v0.22.3 he threw three at
        // once, since v0.22.5 one, a few degrees off his aim (FOES.gdd §8.3), from a tower's top, and
        // only height carries a head far (it falls at its 15 m/s cap
        // while it flies 16 m/s across: a cone ~43 degrees below him, nothing steeper than ~60).
        // The player comes within it and stands still. The boss must pump, throw, and a head
        // must hurt them. Until v0.17 that was 38 m out on the climb, which his tall tower saw
        // over the short one; since the front tower became a 15 m gatehouse (KingdomOfHorror.gdd
        // §8) it hides the climb from the tall tower, so the probe stands the player on the
        // nearest ground west of his perch that his throw reaches.
        Vector2 arrival = player.GlobalPosition;
        Vector2 stand = open + new Vector2(-Units.Px(38f), 0f);
        if (boss is Fableland.Bosses.BossPumpKing finder && NearestReached(finder, open, player.HitRadius) is Vector2 reached)
            stand = reached;
        player.GlobalPosition = stand;
        player.Velocity = Vector2.Zero;
        await Ticks(3);                                                     // IsOnFloor is the last move's: let it fall first
        for (int i = 0; i < 60 * 4 && !player.IsOnFloor(); i++) await Ticks(1);
        await Ticks(10);
        Expect(player.IsOnFloor(), "the fight: set down 38 m out from his perch the player never landed (the probe's own premise)");
        if (boss is Fableland.Bosses.BossPumpKing aimer)
        {
            Vector2 dir = aimer.ThrowDirectionAt(player.GlobalPosition, player.HitRadius);
            (Vector2 at, float miss) = aimer.PredictBurst(player.GlobalPosition, dir, player.HitRadius);
            GD.Print($"  boss     his aim        at a player {M(player.GlobalPosition.X - open.X)} m across and {M(player.GlobalPosition.Y - open.Y)} m down he throws at {Mathf.RadToDeg(Mathf.Atan2(-dir.Y, Mathf.Abs(dir.X))):0} degrees, to burst {M(miss)} m from them at ({M(at.X - open.X)}, {M(at.Y - open.Y)}) m");
            // His throw from each perch at that player, as his aim sends it (one head since v0.22.5; the few
            // degrees his brain turns each throw by are its own, BossAggressionCheck's).
            foreach (Vector2 perch in arena.LevelGoalPoints)
            {
                (Vector2 At, float Seconds)[] heads = aimer.PredictVolley(perch, player.GlobalPosition, player.HitRadius);
                float lo = float.MaxValue, hi = float.MinValue, t0 = float.MaxValue, t1 = float.MinValue;
                var parts = new List<string>();
                foreach ((Vector2 burst, float seconds) in heads)
                {
                    lo = Mathf.Min(lo, burst.X); hi = Mathf.Max(hi, burst.X);
                    t0 = Mathf.Min(t0, seconds); t1 = Mathf.Max(t1, seconds);
                    parts.Add($"{M(burst.X - player.GlobalPosition.X)} m after {seconds:0.00} s");
                }
                GD.Print($"  boss     throw ×{heads.Length} {Fableland.Bosses.BossPumpKing.BossHeadSpreadDegrees:0}° from the perch at ({M(perch.X - player.GlobalPosition.X)}, {M(perch.Y - player.GlobalPosition.Y)}) m of the player: bursts at {string.Join(" · ", parts)} — {M(hi - lo)} m apart over {t1 - t0:0.00} s (window {PumpKingHead.VolleyWindowSeconds:0.0} s)");
            }
            // What each perch's throw reaches of the ground west of it (KingdomOfHorror.gdd §8: his
            // low perch is 9 m higher than before v0.17, so its reach down the climb is measured again).
            foreach (Vector2 perch in arena.LevelGoalPoints)
            {
                (float near, float far, int spots) = VolleyReach(aimer, perch, player.HitRadius);
                GD.Print(spots == 0
                    ? $"  boss     his reach      from the perch at x {M(perch.X)} m his throw reaches no ground west of it"
                    : $"  boss     his reach      from the perch at x {M(perch.X)} m, {M(arrival.Y - perch.Y)} m over the wood: his throw reaches the ground from {M(near)} to {M(far)} m west of it ({spots} of the metres between)");
            }
        }
        float playerHp = player.CurrentHP;
        int throws = 0, maxStacks = 0, maxHeads = 0;
        bool headOut = false;
        float headLowest = open.Y, headFarthest = 0f;
        var pk = (PumpKing)boss;
        for (int i = 0; i < 60 * 30 && player.CurrentHP >= playerHp; i++)
        {
            await Ticks(1);
            if (!GodotObject.IsInstanceValid(boss) || !GodotObject.IsInstanceValid(player)) break;
            maxStacks = Mathf.Max(maxStacks, pk.PumpStacks);
            maxHeads = Mathf.Max(maxHeads, pk.LiveHeadCount);
            if (pk.HasLiveHead)
            {
                if (!headOut) throws++;
                headOut = true;
                headLowest = Mathf.Max(headLowest, pk.LiveHeadPosition.Y);
                headFarthest = Mathf.Max(headFarthest, Mathf.Abs(pk.LiveHeadPosition.X - open.X));
            }
            else headOut = false;
        }
        Expect(throws >= 1, "the fight: in 30 s the boss never threw his head");
        Expect(GodotObject.IsInstanceValid(player) && player.CurrentHP < playerHp, "the fight: a player standing still within his reach was never hurt by a head");
        Expect(maxHeads == PumpKingBossHeads, $"the fight: at most {maxHeads} of his heads were out at once; a throw of his sends {PumpKingBossHeads}");
        float hurt = GodotObject.IsInstanceValid(player) ? playerHp - player.CurrentHP : 0f;

        // Climb the arena's real terraces (v0.15 round 2: ramp blocks with a 4 m riser after
        // each, 45 degrees) from the wood to the bailey: walk the ramps, hop each riser.
        player.Invincible = true;                                           // heads keep coming; this is about feet
        (float slopeFrom, float slopeTo) = SlopeSpan(def);
        Expect(slopeTo > slopeFrom, "the fight: the boss arena has no slope (a Ground tile with a ramp for its top)");
        if (slopeTo > slopeFrom)
        {
            player.GlobalPosition = new Vector2(slopeFrom - 96f * Dp, arrival.Y);
            player.Velocity = Vector2.Zero;
            await Ticks(20);
            float footY = player.GlobalPosition.Y;
            Input.ActionPress("move_right");
            int climbTicks = 0, hops = 0, held = 0;
            for (int i = 0; i < 60 * 20 && player.GlobalPosition.X < slopeTo + 64f * Dp; i++)
            {
                if (held == 0 && player.IsOnFloor() && player.IsOnWall())
                {
                    Input.ActionPress("jump");                              // a riser: hop it, a held jump
                    held = 14;
                    hops++;
                }
                await Ticks(1);
                if (held > 0 && --held == 0) Input.ActionRelease("jump");
                climbTicks++;
            }
            Input.ActionRelease("jump");
            Input.ActionRelease("move_right");
            float climbed = footY - player.GlobalPosition.Y;
            Expect(player.GlobalPosition.X >= slopeTo, $"the fight: the player could not climb the arena's terraces (stopped {M(slopeTo - player.GlobalPosition.X)} m short)");
            Expect(climbed > Units.Px(20f), $"the fight: the terraces lifted the player {M(climbed)} m; the castle stands 24 m above the wood");
            GD.Print($"  boss     the climb      {M(climbed)} m up {M(slopeTo - slopeFrom)} m of terraces in {climbTicks * Tick:0.0} s, {hops} hop(s) up the risers");
        }

        // Get in his face on the balcony: he must leave in Soul Form for his other perch,
        // land on it and go on fighting from there; pressed again, he comes back.
        var home = boss.GlobalPosition;
        float flights = 0f;
        for (int trip = 0; trip < 2 && GodotObject.IsInstanceValid(boss); trip++)
        {
            Vector2 from = boss.GlobalPosition;
            bool flew = false, landed = false;
            int ticks = 0;
            for (; ticks < 60 * 22; ticks++)
            {
                // Stay beside him until he takes off, then stand still and watch.
                if (!flew) player.GlobalPosition = boss.GlobalPosition + new Vector2(40f * Dp, 0f);
                await Ticks(1);
                if (pk.CurrentState == PumpKing.PKState.Soul) flew = true;
                if (flew && pk.CurrentState != PumpKing.PKState.Soul && boss.IsOnFloor())
                {
                    landed = true;
                    break;
                }
            }
            float moved = boss.GlobalPosition.DistanceTo(from);
            float offPerch = float.MaxValue;
            foreach (Vector2 perch in arena.LevelGoalPoints) offPerch = Mathf.Min(offPerch, boss.GlobalPosition.DistanceTo(perch));
            Expect(flew, $"the fight: with the player beside him the boss never took to Soul Form (trip {trip + 1})");
            Expect(landed && moved > Units.Px(10f), $"the fight: his Soul Form flight moved him {M(moved)} m; he must change perch (trip {trip + 1})");
            Expect(landed && offPerch < Units.Px(1.5f), $"the fight: after Soul Form he stood {M(offPerch)} m from the nearest perch (trip {trip + 1})");
            flights = moved;
            if (!flew || !landed) break;
            await Ticks(40);
        }
        Expect(boss.GlobalPosition.DistanceTo(home) < Units.Px(1.5f), "the fight: pressed off his second perch, the boss must come back to the first");
        GD.Print($"  boss     soul form      pressed on his perch he flies {M(flights)} m to the other and lands on it · pressed there, he flies back");
        player.Invincible = false;

        // Beating him resolves the mission and recruits him.
        ICombatTarget target = boss;
        for (int i = 0; i < 400 && GodotObject.IsInstanceValid(boss) && !boss.IsDefeated; i++)
        {
            target.TakeHit(new HitInfo(60f), player.GlobalPosition);
            await Ticks(2);
        }
        Expect(!GodotObject.IsInstanceValid(boss) || boss.IsDefeated, "the fight: the boss could not be beaten");
        await Ticks(30);
        // A debug arena pauses the tree under its win banner; a run does not. Let the
        // boss's own exit play out as it would in a run.
        GetTree().Paused = false;
        var mission = arena.CurrentMission as BossMission;
        Expect(mission != null && mission.Status == MissionStatus.Succeeded, "the fight: beating the boss did not resolve the mission");
        Expect(mission != null && mission.FieldsRealBoss && mission.Reward().ProtagonistGrants.Contains(def.ProtagonistId),
            $"the fight: beating the boss must recruit {def.ProtagonistId}");
        await Ticks(90);
        Expect(!GodotObject.IsInstanceValid(boss), "the fight: a beaten boss must fade and free itself");

        GD.Print($"  boss     the fight      opens {M(above)} m above the player on perch 1 of {arena.LevelGoalPoints.Count} · pumped to {maxStacks} · {throws} head(s) in the time it took to land one · head flew {M(headFarthest)} m out and {M(headLowest - open.Y)} m down · first hit cost the player {hurt:0} HP");

        GetTree().Paused = false;
        arena.QueueFree();
        await Ticks(2);
    }

    // ---------------------------------------------------------------- 6. the Black Prison (PumpKing's ultimate)

    private const string PumpKingScene = "res://Scenes/PumpKing.tscn";
    private const string CrabScene = "res://Scenes/Foes/CrabFoe.tscn";

    /// <summary>PumpKing on the player's side, on a pad this check presses.</summary>
    private (PumpKing King, VirtualPad Pad) PlayerPumpKing(Node2D stage, float x)
    {
        PumpKing king = Spawn<PumpKing>(stage, PumpKingScene, new Vector2(x, FloorY - 32f * Dp));
        var pad = new VirtualPad();
        king.UseControls(pad);
        _pads.Add(pad);
        return (king, pad);
    }

    /// <summary>The player's usual body on a pad this check presses.</summary>
    private CharacterController PadPlayer(Node2D stage, float x, out VirtualPad pad)
    {
        CharacterController player = Spawn<CharacterController>(stage, PlayerScene, new Vector2(x, FloorY - 32f * Dp));
        pad = new VirtualPad();
        player.UseControls(pad);
        _pads.Add(pad);
        return player;
    }

    /// <summary>A crab at rest on the floor whose first step is seeded (its Rng picks it in
    /// _Ready), sturdy enough that no blow of a probe ends it.</summary>
    private static CrabFoe Crab(Node2D stage, float x, int level, ulong seed)
    {
        var crab = ResourceLoader.Load<PackedScene>(CrabScene).Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = seed };
        stage.AddChild(crab);
        crab.GlobalPosition = new Vector2(x, FloorY - 22f * Dp);
        crab.Init(level);
        crab.OverrideMaxHp(5000f);
        return crab;
    }

    /// <summary>Two walls standing on the floor, so a walker stays where it is measured.</summary>
    private static void Pen(Node2D stage, float left, float right)
    {
        AddBox(stage, new Rect2(left - 20f * Dp, FloorY - 120f * Dp, 20f * Dp, 120f * Dp));
        AddBox(stage, new Rect2(right, FloorY - 120f * Dp, 20f * Dp, 120f * Dp));
    }

    /// <summary>The fastest a body went across over the next ticks, px/s. A crab turning at a
    /// wall or held by hit-stop is slower for a tick; the top is its walking speed.</summary>
    /// <summary>The ground below a point (Ground or a platform), first hit straight down, or null.</summary>
    private Vector2? GroundBelow(Vector2 from, float depth)
    {
        PhysicsDirectSpaceState2D space = GetViewport()?.World2D?.DirectSpaceState;
        if (space == null) return null;
        uint mask = (1u << (Units.LayerGround - 1)) | (1u << (Units.LayerPlatform - 1));
        var hit = space.IntersectRay(PhysicsRayQueryParameters2D.Create(from, from + new Vector2(0f, depth), mask));
        return hit.Count == 0 ? null : (Vector2)hit["position"];
    }

    /// <summary>The nearest ground west of <paramref name="perch"/> where his own throw (from where
    /// he stands) bursts within 2 m of a standing body — a metre at a time, 8 to 60 m across.</summary>
    private Vector2? NearestReached(Fableland.Bosses.BossPumpKing aimer, Vector2 perch, float radius)
    {
        for (float across = 8f; across <= 60f; across += 1f)
        {
            if (GroundBelow(perch + new Vector2(-Units.Px(across), Units.Px(1f)), Units.Px(90f)) is not Vector2 ground) continue;
            Vector2 body = ground - new Vector2(0f, Units.Px(1f));
            Vector2 dir = aimer.ThrowDirectionAt(body, radius);
            if (aimer.PredictBurst(body, dir, radius).Miss <= Units.Px(2f)) return body;
        }
        return null;
    }

    /// <summary>From <paramref name="perch"/>, the nearest and the farthest ground west of it (m
    /// across) where his volley's middle head bursts within 2 m of a standing body, and how many of
    /// the metres 4 to 70 m across it reaches.</summary>
    private (float Near, float Far, int Spots) VolleyReach(Fableland.Bosses.BossPumpKing aimer, Vector2 perch, float radius)
    {
        float near = float.MaxValue, far = 0f;
        int spots = 0;
        for (float across = 4f; across <= 70f; across += 1f)
        {
            if (GroundBelow(perch + new Vector2(-Units.Px(across), Units.Px(1f)), Units.Px(90f)) is not Vector2 ground) continue;
            Vector2 body = ground - new Vector2(0f, Units.Px(1f));
            (Vector2 At, float Seconds)[] heads = aimer.PredictVolley(perch, body, radius);
            if (heads.Length == 0 || heads[heads.Length / 2].At.DistanceTo(body) > Units.Px(2f) + radius) continue;
            near = Mathf.Min(near, Units.Px(across));
            far = Mathf.Max(far, Units.Px(across));
            spots++;
        }
        return (near, far, spots);
    }

    private async Task<float> TopSpeedX(CharacterBody2D body, int ticks)
    {
        float top = 0f;
        for (int i = 0; i < ticks && GodotObject.IsInstanceValid(body); i++)
        {
            await Ticks(1);
            top = Mathf.Max(top, Mathf.Abs(body.Velocity.X));
        }
        return top;
    }

    /// <summary>Tap Jump on a fighter standing on the floor: how high it rose (px), measured
    /// once it is down again.</summary>
    private async Task<float> JumpRise(CharacterController body, VirtualPad pad)
    {
        float y0 = body.GlobalPosition.Y, top = y0;
        bool left = false;
        pad.Tap(ControlAction.Jump);
        for (int i = 0; i < 150; i++)
        {
            await Ticks(1);
            top = Mathf.Min(top, body.GlobalPosition.Y);
            if (!body.IsOnFloor()) left = true;
            else if (left) break;
        }
        await Ticks(2);
        return y0 - top;
    }

    /// <summary>Q on a full ring, aimed at <paramref name="aim"/>: the prison, once it exists (a
    /// press is read on the body's process frame — wait for its effect, KNOWLEDGE v0.12.1).</summary>
    private async Task<BlackPrison> CastPrison(PumpKing caster, VirtualPad pad, Vector2 aim)
    {
        caster.GainUltCharge(caster.MaxUltCharge);
        pad.Aim = aim;
        pad.Tap(ControlAction.Ult);
        for (int i = 0; i < 30 && caster.Prison == null; i++) await Ticks(1);
        return caster.Prison;
    }

    private async Task WaitForStage(BlackPrison prison, BlackPrison.Phase stage, int budget)
    {
        for (int i = 0; i < budget && GodotObject.IsInstanceValid(prison) && prison.Stage != stage; i++) await Ticks(1);
    }

    /// <summary>In this prison's horror world (`Realms.gdd` §12): inside its sub-realm.</summary>
    private static bool In(BlackPrison prison, Node2D body) => prison?.Realm != null && Realm.Of(body) == prison.Realm;

    /// <summary>The sub-realm spaces the prison opens into: the real horror patch, built once,
    /// two copies (a player's PumpKing and a boss's), the way the arena does before a fight.</summary>
    private ArenaRealmSpaces _realmSpaces;
    private static readonly Rect2 RealmMain = new(0f, FloorY - 3000f * Dp, 6000f * Dp, 3200f * Dp);

    private void PrepareRealmSpaces()
    {
        _realmSpaces = new ArenaRealmSpaces { Name = "RealmSpaces" };
        AddChild(_realmSpaces);
        _realmSpaces.Prepare(new[] { RealmTable.BlackPrisonId, RealmTable.BlackPrisonId }, RealmMain);

        // Built before the first cast (Realms.gdd §15): two horror patches, each far from the
        // battlefield and from the other, its far layers hidden until someone is inside, its ground
        // going on well past the 16 m exit border (the owner: inside, nothing marks the way out).
        IReadOnlyList<ArenaRealmSpaces.Prepared> spaces = _realmSpaces.Spaces;
        Expect(spaces.Count == 2, $"realm spaces: two Black Prison patches must be built before the fight ({spaces.Count})");
        float border = Units.Px(BlackPrison.RadiusM) * (RealmTable.TryGet(RealmTable.BlackPrisonId, out RealmDef def) ? def.Ratio : 0f);
        for (int i = 0; i < spaces.Count; i++)
        {
            RealmSpace space = spaces[i].Space;
            Rect2 b = space.Bounds, art = space.View;
            Vector2 a = space.Anchor;
            // The art covers the whole exit circle — so the window from outside is all horror
            // world — and runs a little past it across, where a prisoner walks out.
            bool wide = a.X - art.Position.X >= border + Units.Px(4f) && art.End.X - a.X >= border + Units.Px(4f)
                        && a.Y - art.Position.Y >= border && art.End.Y - a.Y >= border;
            Expect(space.Def.Id == RealmTable.BlackPrisonId && !spaces[i].InUse && art.HasPoint(a) && b.Encloses(art) && wide,
                $"realm spaces: patch {i} must be the prison's, free, its art round its anchor past the {M(border)} m border ({M(a.X - art.Position.X)} / {M(art.End.X - a.X)} m across, {M(a.Y - art.Position.Y)} m up, {M(art.End.Y - a.Y)} m down)");
            Expect(!b.Intersects(RealmMain) && (i == 0 || !b.Intersects(spaces[0].Space.Bounds)),
                "realm spaces: a patch must lie apart from the battlefield and from the other patch");
            int far = 0, fixedShown = 0;
            bool hidden = true;
            foreach (MapParallaxLayer layer in spaces[i].Parallax)
            {
                if (layer.FollowsCamera) { far++; hidden &= !layer.Visible; }
                else if (layer.Visible) fixedShown++;
            }
            Expect(far > 0 && hidden && fixedShown > 0,
                $"realm spaces: patch {i} must hide its far layers until someone is inside ({far} far) and keep its ground's art on for the window ({fixedShown} shown)");
        }
    }

    private async Task ProcessFrames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static int WindowsOn(Node2D stage, RealmInstance realm)
    {
        int count = 0;
        foreach (Node child in stage.GetChildren())
            if (child is RealmWindow window && !window.IsQueuedForDeletion() && window.Instance == realm) count++;
        return count;
    }

    /// <summary>
    /// The Black Prison cast by the player's PumpKing as a sub-realm (`Realms.gdd` §12). Q on an
    /// empty ring opens nothing; on a full one it spends the ring and opens where he aims. For a
    /// second it only warns. Then a crab at its centre, one 6 m off and he himself (7 m off: the
    /// caster is pulled in too) are in his horror world — the crabs silenced, he not — while a crab
    /// past the 8 m rim stays on the battlefield. Inside, the ratio replaces the slow: a crab walks
    /// at its full pace. The recast, free and once, blinks him to the mouth at the patch's centre,
    /// and his head's biggest blast hits the crab there — its heart — not the one 12 m from it.
    /// It holds four seconds; then everyone comes out.
    /// </summary>
    private async Task ProbeTheBlackPrison()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var blasts = new List<HitCue>();
        var blinks = new List<Cue>();
        var recasts = new List<Cue>();
        void Landed(HitCue hit) { if (hit.AttackOwner == "pumpking" && hit.AttackAction == "ult.blast") blasts.Add(hit); }
        void Heard(Cue cue)
        {
            if (cue.Owner != "pumpking") return;
            if (cue.Action == "ult.blink") blinks.Add(cue);
            else if (cue.Action == "ult.recast") recasts.Add(cue);
        }
        CueBus.HitLanded += Landed;
        CueBus.Raised += Heard;
        try { await TheBlackPrison(stage, blasts, blinks, recasts); }
        finally
        {
            CueBus.HitLanded -= Landed;
            CueBus.Raised -= Heard;
            _pads.Clear();
        }
        await Strike(stage);
    }

    private async Task TheBlackPrison(Node2D stage, List<HitCue> blasts, List<Cue> blinks, List<Cue> recasts)
    {
        // The owner's numbers (PumpKing.gdd, Realms.gdd §12): changing one is a design decision.
        Expect(Mathf.IsEqualApprox(BlackPrison.WarnSeconds, 1f) && Mathf.IsEqualApprox(BlackPrison.HoldSeconds, 4f)
               && Mathf.IsEqualApprox(BlackPrison.PumpkinEvery, 0.5f) && Mathf.IsEqualApprox(BlackPrison.RadiusM, 8f)
               && RealmTable.TryGet(RealmTable.BlackPrisonId, out RealmDef realmDef) && Mathf.IsEqualApprox(realmDef.Ratio, 2f)
               && realmDef.SilenceCastersEnemies,
            "black prison: the owner's numbers moved (1 s warning, 4 s held, a pumpkin every 0.5 s, 8 m, ratio 2, silence)");

        (PumpKing king, VirtualPad pad) = PlayerPumpKing(stage, 2000f * Dp);
        king.SetStunTakenScale("probe.no_stun", 0f);    // a stunned body reads no button (KNOWLEDGE v0.12.11)
        Vector2 centre = new(2000f * Dp + Units.Px(7f), FloorY - 22f * Dp);   // 7 m off, at a crab's height
        Pen(stage, centre.X - 70f * Dp, centre.X + 70f * Dp);
        CrabFoe walker = Crab(stage, centre.X, 1, 3);
        CrabFoe target = Crab(stage, centre.X, 1, 9);
        target.ApplyTrapped(60f);                          // stays where the mouth will open
        float midX = centre.X + Units.Px(6f);
        Pen(stage, midX - 70f * Dp, midX + 70f * Dp);
        CrabFoe mid = Crab(stage, midX, 1, 7);
        float farX = centre.X + Units.Px(BlackPrison.RadiusM + 6f);
        Pen(stage, farX - 70f * Dp, farX + 70f * Dp);
        CrabFoe far = Crab(stage, farX, 1, 5);
        await Ticks(20);
        float walk = await TopSpeedX(walker, 30);
        Expect(walk > 60f * Dp, $"black prison: the penned crab walks {M(walk)} m/s before the cast; the probe needs it walking");

        pad.Aim = centre;
        pad.Tap(ControlAction.Ult);
        // Pressed on the next frame, let go on the one after: until then the next Q is the same hold (v0.22.14).
        await TicksAndFrames(10, 2);
        Expect(king.Prison == null, "black prison: Q on an empty ring opened a prison");

        BlackPrison prison = await CastPrison(king, pad, centre);
        Expect(prison != null, "black prison: Q on a full ring opened no prison");
        if (prison == null) return;
        Expect(king.UltCharge < 1f, $"black prison: opening it must spend the whole ring ({king.UltCharge:0} of {king.MaxUltCharge:0} left)");
        Expect(prison.Centre.DistanceTo(centre) < 0.5f && Mathf.IsEqualApprox(prison.Radius, Units.Px(BlackPrison.RadiusM))
               && Mathf.IsEqualApprox(prison.Heart, king.ExplosionRadius),
            $"black prison: it must open where he aimed, {BlackPrison.RadiusM} m wide, its heart his head's blast (at {prison.Centre}, {M(prison.Radius)} m, heart {M(prison.Heart)} m)");

        bool early = false;
        for (int i = 0; i < 90 && prison.Stage == BlackPrison.Phase.Warning; i++)
        {
            if (Realm.Of(walker) != null || Realm.Of(king) != null || prison.PumpkinsGrown > 0) early = true;
            if (i == 10) pad.Tap(ControlAction.Ult);
            await Ticks(1);
        }
        Expect(!early, "black prison: in its warning second it already took someone in or grew a pumpkin");
        Expect(!prison.RecastUsed, "black prison: a recast pressed in the warning was taken; it must wait for the prison to form");
        Expect(prison.Standing && Mathf.Abs(prison.FormedAt - BlackPrison.WarnSeconds) <= 1.5f * Tick,
            $"black prison: it began to hold after {prison.FormedAt:0.000} s; the warning is {BlackPrison.WarnSeconds} s");

        RealmInstance realm = prison.Realm;
        Expect(realm != null && Mathf.IsEqualApprox(realm.ExitRadiusPx, Units.Px(16f)), "black prison: it must open its sub-realm, whose exit border is 16 m");
        Expect(In(prison, walker) && In(prison, mid) && In(prison, target), "black prison: the crabs in the circle must be in his horror world");
        Expect(In(prison, king), "black prison: the caster in the circle is pulled in too (the owner: anyone in scope)");
        Expect(Realm.Of(far) == null, "black prison: a crab past the rim must stay on the battlefield");
        Expect(walker.Silenced && mid.Silenced && !king.Silenced, $"black prison: silence falls on his enemies only (crabs {walker.Silenced}/{mid.Silenced}, him {king.Silenced})");
        float inside = await TopSpeedX(walker, 30);
        Expect(Mathf.Abs(inside - walk) <= walk * 0.06f,
            $"black prison: inside, the ratio replaces the slow — a crab walks its full {M(walk)} m/s ({M(inside)})");

        // The recast: free, once — the mouth at the patch's centre, his blink, his head's biggest blast.
        float charge = king.UltCharge;
        pad.Tap(ControlAction.Ult);
        for (int i = 0; i < 60 && !prison.Swallowed; i++) await Ticks(1);
        Expect(prison.RecastUsed && prison.Swallowed, "black prison: Q while it stood did not blink him into its mouth");
        Expect(blinks.Count == 1 && In(prison, king) && king.GlobalPosition.DistanceTo(realm.Space.Anchor) <= Units.Px(1f),
            $"black prison: the recast must land him at the mouth, the patch's centre ({M(king.GlobalPosition.DistanceTo(realm.Space.Anchor))} m from it)");
        Expect(king.UltCharge >= charge - 0.01f, $"black prison: the recast must be free (ring {charge:0} → {king.UltCharge:0})");
        float blastWants = king.ExplosionDamage * PumpKing.UltBlastDamageScale * king.DamageDealtScale;
        // The mouth is at the patch's anchor, a body's height over the floor: a crab standing under
        // it takes the blast from above, which its shell doubles (CrabFoe).
        bool Blast(float d) => Mathf.IsEqualApprox(d, blastWants, 0.01f) || Mathf.IsEqualApprox(d, 2f * blastWants, 0.01f);
        Expect(blasts.Exists(h => ReferenceEquals(h.Victim, target) && Blast(h.Damage) && h.Knockback == Vector2.Zero),
            $"black prison: his head's biggest blast must land on the crab at the mouth for {blastWants:0} (twice that through its shell), shoving nobody ({string.Join(", ", blasts.ConvertAll(h => $"{(h.Victim as Node)?.Name} {h.Damage:0}"))})");
        Expect(!blasts.Exists(h => ReferenceEquals(h.Victim, mid) || ReferenceEquals(h.Victim, far)),
            "black prison: the blast reached a crab 12 m from the mouth, or one on the battlefield — it is his head's, the prison's heart");
        int blastCount = blasts.Count;
        await Ticks(20);
        for (int i = 0; i < 8; i++)
        {
            pad.Tap(ControlAction.Ult);
            await Ticks(6);
        }
        await Ticks(30);
        Expect(recasts.Count == 1 && blinks.Count == 1 && blasts.Count == blastCount,
            $"black prison: Q pressed again after the recast opened {recasts.Count - 1} more mouth(s); the recast is once a prison");

        for (int i = 0; i < 60 * 5 && !prison.Over; i++) await Ticks(1);
        Expect(prison.Over && Mathf.Abs(prison.EndedAt - prison.FormedAt - BlackPrison.HoldSeconds) <= 1.5f * Tick,
            $"black prison: it held {prison.EndedAt - prison.FormedAt:0.000} s; it holds {BlackPrison.HoldSeconds} s");
        await Ticks(2);
        Expect(Realm.Of(walker) == null && Realm.Of(mid) == null && Realm.Of(target) == null && Realm.Of(king) == null,
            "black prison: when it ends, everyone must come back to the battlefield");
        Expect(!walker.Silenced && !mid.Silenced, "black prison: when it ends, no crab keeps its silence");
        GD.Print($"  boss     black prison   {M(prison.Radius)} m, ratio 2 (a 16 m border) · {prison.FormedAt:0.00} s warning, {prison.EndedAt - prison.FormedAt:0.00} s held · " +
                 $"two crabs and him in, the far crab out · a crab walks {M(walk)} → {M(inside)} m/s inside · his blink to the mouth, " +
                 $"{blasts.Find(h => ReferenceEquals(h.Victim, target)).Damage:0} on the crab there ({blastWants:0}, its shell doubling a blow from above)");
    }

    /// <summary>
    /// What the prison does to minds. A level-6 crab caught in it — one that would jump at once —
    /// starts no Jump until it lets go (silence), then jumps. A crab outside that had turned on the
    /// player loses them the moment they are pulled into another world, and finds them again
    /// when they come out.
    /// </summary>
    private async Task ProbeBlackPrisonOnFoes()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        try { await BlackPrisonOnFoes(stage); }
        finally { _pads.Clear(); }
        await Strike(stage);
    }

    private async Task BlackPrisonOnFoes(Node2D stage)
    {
        const float x = 2000f * Dp;
        (PumpKing king, VirtualPad pad) = PlayerPumpKing(stage, x);
        king.SetStunTakenScale("probe.no_stun", 0f);
        // He must stay in his prison for this probe, so nothing shoves him. The crab caught with
        // him strikes him five times in its 4 s and shoves him 2 m outward; the border is 2.9 m
        // from where he is set down and is not a wall. The pumpkins fall at random, and each one
        // that stuns the crab re-times its blows: in 1 run of 120 he was shoved over the border —
        // back in this world, where the watcher finding him is right (KNOWLEDGE v0.12.24).
        king.SetKnockbackTakenScale("probe.no_shove", 0f);
        Pen(stage, x - Units.Px(5.5f) - 35f * Dp, x - Units.Px(5.5f) + 35f * Dp);
        CrabFoe watcher = Crab(stage, x - Units.Px(5.5f), 3, 13);      // 5.5 m to his left: outside a prison 7 m to his right
        for (int i = 0; i < 90 && !watcher.Aggroed; i++) await Ticks(1);
        Expect(watcher.Aggroed, "black prison on foes: the level-3 crab 5.5 m off never saw him — the probe needs it to");

        Vector2 centre = new(x + Units.Px(7f), FloorY - 22f * Dp);
        BlackPrison prison = await CastPrison(king, pad, centre);
        Expect(prison != null, "black prison on foes: no prison opened");
        if (prison == null) return;
        bool keptInTheWarning = true;
        for (int i = 0; i < 90 && prison.Stage == BlackPrison.Phase.Warning; i++)
        {
            if (!watcher.Aggroed) keptInTheWarning = false;
            await Ticks(1);
        }
        Expect(In(prison, king) && Realm.Of(watcher) == null, "black prison on foes: he must be in his prison and the watcher outside it");
        int lostAfter = -1;
        for (int i = 0; i < 30; i++)
        {
            if (!watcher.Aggroed) { lostAfter = i; break; }
            await Ticks(1);
        }
        Expect(keptInTheWarning && lostAfter >= 0 && lostAfter <= 3,
            $"black prison on foes: a crab that had turned on him must keep him through the warning and lose him the moment he is in another world ({(lostAfter < 0 ? "still on him half a second later" : $"lost after {lostAfter} tick(s)")})");

        // The jumper arrives while it stands, 1.2 m from where he stood: taken in 2.4 m from him
        // (the ratio doubles it) — inside its 3 m jump trigger — and silenced at once.
        CrabFoe jumper = Crab(stage, x + Units.Px(1.2f), 6, 11);
        bool jumped = false, turned = false, taken = false, wanted = false, struck = false, struckTurned = false;
        bool leftEarly = false;
        for (int i = 0; i < 60 * 5 && !prison.Over; i++)
        {
            await Ticks(1);
            if (prison.Over) break;
            if (jumper.Velocity.Y < -200f * Dp && jumper.Silenced) jumped = true;
            // "In another world" is asked on the tick itself: out of his prison, he is here.
            bool away = In(prison, king);
            if (!away) leftEarly = true;
            if (watcher.Aggroed && away) turned = true;
            if (In(prison, jumper) && jumper.Silenced) taken = true;
            if (In(prison, jumper) && jumper.Aggroed && jumper.GlobalPosition.DistanceTo(king.GlobalPosition) <= Units.Px(3f)) wanted = true;
            if (i == 60)
            {
                // A blow tells a foe where the player is — not a player in another world.
                watcher.TakeHit(new HitInfo(1f), watcher.GlobalPosition + new Vector2(40f * Dp, 0f));
                struckTurned = watcher.Aggroed && away;
                struck = true;
            }
        }
        Expect(prison.Over, "black prison on foes: it never ended");
        Expect(!leftEarly, "black prison on foes: the probe's PumpKing left his prison before it ended — the probe needs him inside to its end");
        Expect(taken, "black prison on foes: a crab placed in the circle while it stands must be taken in, silenced");
        Expect(wanted, "black prison on foes: inside, the level-6 crab never turned on him within its 3 m jump trigger — the probe needs it to want to jump");
        Expect(!jumped, "black prison on foes: a silenced crab in the prison jumped (its Jump is a skill)");
        Expect(!turned, "black prison on foes: a crab outside turned on a player who was in another world");
        Expect(struck && !struckTurned, "black prison on foes: struck, a crab outside turned on a player who was in another world");

        bool jumpsAfter = false, turnsAfter = false;
        for (int i = 0; i < 150 && !(jumpsAfter && turnsAfter); i++)
        {
            await Ticks(1);
            if (jumper.Velocity.Y < -200f * Dp) jumpsAfter = true;
            if (watcher.Aggroed) turnsAfter = true;
        }
        Expect(jumpsAfter, "black prison on foes: let go, the crab never jumped — the probe's crab must want to");
        Expect(turnsAfter, "black prison on foes: let go, the watcher never found him again");
        GD.Print("  boss     black prison   on foes: a level-6 crab caught in it starts no Jump, jumps when let go · a crab outside loses him the moment he is pulled in, finds him when he is back");
    }

    /// <summary>
    /// The cast range and the pumpkins. The range rule alone, then a real cast aimed 30 m off: it
    /// opens 8 m along the same line. It grows a pumpkin as it forms and every half second after —
    /// eight — each at a random spot of the patch, flying off at random, never on the battlefield;
    /// they hurt the crabs rooted inside. The prison's draws are seeded.
    /// </summary>
    private async Task ProbePrisonPumpkins()
    {
        Vector2 from = new(100f * Dp, 100f * Dp);
        float range = Units.Px(PumpKing.PrisonCastRangeM);
        Vector2 near = from + new Vector2(50f * Dp, -20f * Dp);
        Expect(PumpKing.ClampPrisonCentre(from, near, range) == near, "black prison: an aim inside the cast range must be kept");
        Vector2 diagonal = PumpKing.ClampPrisonCentre(from, from + new Vector2(-900f * Dp, -900f * Dp), range) - from;
        Expect(Mathf.Abs(diagonal.Length() - range) < 0.01f && diagonal.Normalized().Dot(new Vector2(-1f, -1f).Normalized()) > 0.9999f,
            $"black prison: an aim 40 m up and behind must come to {PumpKing.PrisonCastRangeM} m along the same line (got {M(diagonal.Length())} m)");

        Node2D stage = BuildStage(0f, 6000f * Dp);
        var thrown = new List<int>();
        var spots = new List<Vector2>();
        var hits = new List<HitCue>();
        int tick = 0;
        void Heard(Cue cue) { if (cue.Owner == "pumpking" && cue.Action == "ult.pumpkin") { thrown.Add(tick); spots.Add(cue.Position); } }
        void Landed(HitCue hit) { if (hit.AttackOwner == "pumpking" && hit.AttackAction == "ult.pumpkin") hits.Add(hit); }
        CueBus.Raised += Heard;
        CueBus.HitLanded += Landed;
        try
        {
            (PumpKing king, VirtualPad pad) = PlayerPumpKing(stage, 2000f * Dp);
            float cx = 2000f * Dp + range;
            foreach (float dx in new[] { -210f, -150f, -90f, -30f, 30f, 90f, 150f, 210f })
                Crab(stage, cx + dx * Dp, 1, 17).ApplyTrapped(60f);
            await Ticks(10);
            Vector2 at = king.GlobalPosition;
            Vector2 aim = new(at.X + Units.Px(30f), FloorY - 22f * Dp);
            BlackPrison prison = await CastPrison(king, pad, aim);
            Expect(prison != null, "black prison: Q aimed 30 m off opened no prison");
            if (prison != null)
            {
                prison.Rng = new RandomNumberGenerator { Seed = 20261128 };   // before it forms: nothing drawn yet
                Vector2 off = prison.Centre - at;
                Expect(Mathf.Abs(off.Length() - range) < 0.5f * Dp && off.Normalized().Dot((aim - at).Normalized()) > 0.9999f,
                    $"black prison: aimed 30 m off it must open {PumpKing.PrisonCastRangeM} m along the aim (opened {M(off.Length())} m off)");
                await WaitForStage(prison, BlackPrison.Phase.Standing, 90);
                Rect2 patch = prison.Realm?.Space.Bounds ?? new Rect2();
                for (; tick < 60 * 6 && !(prison.Over && tick > 60 * 5); tick++) await Ticks(1);

                Expect(prison.PumpkinsGrown == BlackPrison.PumpkinCount && thrown.Count == BlackPrison.PumpkinCount,
                    $"black prison: it grew {prison.PumpkinsGrown} pumpkin(s) and threw {thrown.Count}; one as it forms and every {BlackPrison.PumpkinEvery} s of its {BlackPrison.HoldSeconds} s is {BlackPrison.PumpkinCount}");
                bool even = thrown.Count > 1;
                for (int i = 1; i < thrown.Count; i++)
                    if (Mathf.Abs(thrown[i] - thrown[i - 1] - BlackPrison.PumpkinEvery * 60f) > 1.01f) even = false;
                Expect(even, $"black prison: pumpkins must come every {BlackPrison.PumpkinEvery} s (at ticks {string.Join(", ", thrown)})");
                Expect(spots.TrueForAll(p => patch.HasPoint(p)), "black prison: every pumpkin must grow in his horror world, never on the battlefield");
                float lo = BlackPrison.PumpkinMinDamage * king.DamageDealtScale - 0.01f, hi = BlackPrison.PumpkinMaxDamage * king.DamageDealtScale + 0.01f;
                bool Sized(float d) => (d >= lo && d <= hi) || (d >= 2f * lo && d <= 2f * hi);   // a crab's shell doubles a blow from above
                Expect(hits.Count > 0, "black prison: not one pumpkin of eight hurt a crab rooted in the prison");
                Expect(hits.TrueForAll(h => Sized(h.Damage) && h.Ranged && h.Knockback == Vector2.Zero),
                    $"black prison: a pumpkin's hit must be ranged, shove nobody and deal {lo:0}–{hi:0} (twice that through a crab's shell): {string.Join("/", hits.ConvertAll(h => h.Damage.ToString("0")))}");
                GD.Print($"  boss     black prison   aimed 30 m off it opens {M(off.Length())} m away · {thrown.Count} pumpkins at random in the horror world, every {BlackPrison.PumpkinEvery} s · {hits.Count} hit a crab, for {string.Join("/", hits.ConvertAll(h => h.Damage.ToString("0")))}");
            }
        }
        finally
        {
            CueBus.Raised -= Heard;
            CueBus.HitLanded -= Landed;
            _pads.Clear();
        }
        await Strike(stage);
    }

    /// <summary>
    /// The prison fights for whoever opens it. A BOSS PumpKing's takes the player — and him, in the
    /// circle too: Skill 1 is refused while the basic attack still swings, the jump and the run are
    /// whole. Running out over the 16 m border frees them; coming back after the grace catches
    /// them; when it ends all is as it was. The player's takes a boss: Pump Up is refused while his
    /// head still flies; a boss whose player is in another world finds no one. A soul already cast
    /// is taken in and flies at its full speed. And the walk out, timed.
    /// </summary>
    private async Task ProbePrisonTakesSides()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var swings = new List<Cue>();
        void Heard(Cue cue) { if (cue.Owner == "pomegraknight" && cue.Action == "ba.swing") swings.Add(cue); }
        CueBus.Raised += Heard;
        try { await PrisonOnThePlayer(stage, swings); }
        finally
        {
            CueBus.Raised -= Heard;
            _pads.Clear();
        }
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        try { await PrisonOnABoss(stage); }
        finally { _pads.Clear(); }
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        try { await PrisonTakesASoul(stage); }
        finally { _pads.Clear(); }
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        try { await PrisonWalkOut(stage); }
        finally { _pads.Clear(); }
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        try { await PrisonRecastFromOutside(stage); }
        finally { _pads.Clear(); }
        await Strike(stage);
    }

    /// <summary>The recast from outside (`Realms.gdd` §12): he walks out of his own prison over its
    /// 16 m border onto the battlefield, then presses Q again. The mouth opens at the patch's
    /// centre and the blink takes him back in, under its rules (not silenced: his own side); his
    /// blast hits the crab at the mouth; and he is a member again, out with everyone at the end.</summary>
    private async Task PrisonRecastFromOutside(Node2D stage)
    {
        (PumpKing king, VirtualPad pad) = PlayerPumpKing(stage, 2000f * Dp);
        king.SetStunTakenScale("probe.no_stun", 0f);
        Vector2 centre = new(2000f * Dp + Units.Px(7f), FloorY - 22f * Dp);
        Pen(stage, centre.X - 70f * Dp, centre.X + 70f * Dp);
        CrabFoe target = Crab(stage, centre.X, 1, 9);
        target.ApplyTrapped(60f);
        var blasts = new List<HitCue>();
        void Landed(HitCue hit) { if (hit.AttackOwner == "pumpking" && hit.AttackAction == "ult.blast") blasts.Add(hit); }
        CueBus.HitLanded += Landed;
        try
        {
            await Ticks(20);
            BlackPrison prison = await CastPrison(king, pad, centre);
            Expect(prison != null, "recast from outside: no prison opened");
            if (prison == null) return;
            await WaitForStage(prison, BlackPrison.Phase.Standing, 90);
            RealmInstance realm = prison.Realm;
            Expect(In(prison, king) && In(prison, target), "recast from outside: he and the crab must be in his prison as it forms");
            if (realm == null) return;
            pad.Hold(ControlAction.MoveLeft);                 // he is left of the patch's centre: away from it
            for (int i = 0; i < 90 && In(prison, king); i++) await Ticks(1);
            pad.Hold(ControlAction.MoveLeft, false);
            await Ticks(5);
            Expect(Realm.Of(king) == null && prison.Standing, "recast from outside: walking over the 16 m border must put him back on the battlefield while it stands");

            pad.Tap(ControlAction.Ult);
            for (int i = 0; i < 60 && !prison.Swallowed; i++) await Ticks(1);
            Expect(prison.Swallowed && In(prison, king) && king.GlobalPosition.DistanceTo(realm.Space.Anchor) <= Units.Px(1f) && !king.Silenced,
                $"recast from outside: the blink must take him back in, to the mouth, unsilenced ({(In(prison, king) ? M(king.GlobalPosition.DistanceTo(realm.Space.Anchor)) + " m from it" : "still outside")})");
            Expect(blasts.Exists(h => ReferenceEquals(h.Victim, target)), "recast from outside: his blast must hit the crab at the mouth");
            for (int i = 0; i < 60 * 5 && !prison.Over; i++) await Ticks(1);
            await Ticks(2);
            Expect(prison.Over && Realm.Of(king) == null && Realm.Of(target) == null, "recast from outside: when it ends he must come out with everyone");
            GD.Print("  boss     black prison   the recast from outside: out over the border, Q blinks him back in to the mouth, the blast lands, out with everyone at the end");
        }
        finally { CueBus.HitLanded -= Landed; }
    }

    /// <summary>How far past the border, in seconds of walking, the walk-out's walker may still be counted inside:
    /// a little over twice the 0.09 s by which the walk's count of ticks has run late (1.02 s against its usual
    /// 0.93 s).</summary>
    private const float WalkOutSeenWithinSec = 0.2f;

    /// <summary>Walked: a 10 m/s fighter caught 4 m from the centre is 8 m from the patch's at
    /// ratio 2, and is free — hit circle clear of the 16 m border — after (16 + 0.9 − 8) m at its
    /// full speed.</summary>
    private async Task PrisonWalkOut(Node2D stage)
    {
        (CharacterController boss, VirtualPad bossPad) = StageAsleep(stage, BossTable.PumpKing, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        Vector2 centre = new(3000f * Dp + Units.Px(PumpKing.PrisonCastRangeM), FloorY - 32f * Dp);
        CharacterController player = PadPlayer(stage, centre.X + Units.Px(4f), out VirtualPad pad);
        await Ticks(20);
        BlackPrison prison = await CastPrison((PumpKing)boss, bossPad, centre);
        Expect(prison != null, "black prison walk-out: a BOSS PumpKing's Q on a full ring opened no prison");
        if (prison == null) return;
        await WaitForStage(prison, BlackPrison.Phase.Standing, 90);
        RealmInstance realm = prison.Realm;
        Expect(In(prison, player), "black prison walk-out: a fighter 4 m from the centre must be in the prison");
        if (realm == null) return;
        float from = player.GlobalPosition.DistanceTo(realm.Space.Anchor);
        pad.Hold(ControlAction.MoveRight);
        // What the probe holds is how far it strides in a tick inside and where the prison lets it go, each read from
        // where the body is: never the count of ticks from the press to the release. That count is 0.93 s in most runs
        // and was 0.98 or 1.02 s in four (two of them known to be beside another Godot run), so a tolerance of four
        // ticks failed a healthy build. Where those ticks went was never seen, so its speed is its middle stride,
        // which holds whether it set off late, stood a few ticks or was let go late; the line printed says which.
        int ticks = 0, lastInTick = 0;
        float lastIn = from;
        Vector2 was = player.GlobalPosition;
        List<float> strides = new();
        for (; ticks < 60 * 5 && In(prison, player) && !prison.Over; ticks++)
        {
            await Ticks(1);
            if (!In(prison, player)) continue;
            strides.Add(player.GlobalPosition.DistanceTo(was));
            was = player.GlobalPosition;
            lastIn = was.DistanceTo(realm.Space.Anchor);
            lastInTick = ticks;
        }
        pad.Hold(ControlAction.MoveRight, false);
        float seconds = ticks * Tick;
        float expected = (realm.ExitRadiusPx + player.HitRadius - from) / player.MoveSpeed;
        float border = realm.ExitRadiusPx + player.HitRadius;      // its hit circle clear of the 16 m border
        float step = player.MoveSpeed * Tick;
        bool Full(float stride) => Mathf.Abs(stride - step) <= step * 0.03f;
        int firstFull = strides.FindIndex(Full), shortAfter = 0;
        for (int i = Mathf.Max(firstFull, 0); i < strides.Count; i++)
            if (!Full(strides[i])) shortAfter++;
        List<float> sorted = new(strides);
        sorted.Sort();
        float speed = sorted.Count > 0 ? sorted[sorted.Count / 2] / Tick : 0f;      // its middle stride
        Expect(!prison.Over && Mathf.Abs(speed - player.MoveSpeed) <= player.MoveSpeed * 0.03f,
            $"black prison walk-out: inside, a {M(player.MoveSpeed)} m/s fighter must walk at its full speed; its middle stride was {M(speed)} m/s (the ratio is no slow)");
        Expect(lastIn >= border - 2f * step,
            $"black prison walk-out: it was let go {M(lastIn)} m from the patch's centre; its hit circle is clear of the border at {M(border)} m, not before");
        Expect(lastIn <= border + player.MoveSpeed * WalkOutSeenWithinSec,
            $"black prison walk-out: it was still inside {M(lastIn)} m from the patch's centre, more than {WalkOutSeenWithinSec} s of walking past the border at {M(border)} m ({seconds:0.00} s in all; at its speed {expected:0.00} s)");
        float fromCentre = (realm.ExitRadiusPx + player.HitRadius) / player.MoveSpeed;
        GD.Print($"  boss     black prison   ratio 2: a {M(player.MoveSpeed)} m/s fighter caught 4 m off its centre walks out in {seconds:0.00} s (strides of {M(speed)} m/s from tick {firstFull}, {shortAfter} short after it, let go {(lastIn - border) / Units.PixelsPerMeter:0.00} m past the border on tick {lastInTick}); from the centre, {fromCentre:0.00} s of its {BlackPrison.HoldSeconds} s");
    }

    /// <summary>A soul flies too: a BOSS PumpKing already in Soul Form when the player's prison
    /// forms on him is taken in, and flies at his soul's full speed — the ratio is the slow.</summary>
    private async Task PrisonTakesASoul(Node2D stage)
    {
        (CharacterController boss, VirtualPad bossPad) = StageAsleep(stage, BossTable.PumpKing, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        var soul = (PumpKing)boss;
        (PumpKing king, VirtualPad pad) = PlayerPumpKing(stage, 3000f * Dp - Units.Px(7f));
        await Ticks(20);
        bossPad.Tap(ControlAction.Skill1);
        for (int i = 0; i < 90 && soul.CurrentState != PumpKing.PKState.Soul; i++) await Ticks(1);
        Expect(soul.CurrentState == PumpKing.PKState.Soul, "prison takes sides: the boss never went into Soul Form");
        bossPad.Hold(ControlAction.MoveLeft);
        float free = await TopSpeedX(boss, 15);
        bossPad.Hold(ControlAction.MoveLeft, false);
        BlackPrison prison = await CastPrison(king, pad, boss.GlobalPosition);
        Expect(prison != null, "prison takes sides: no prison opened on the soul");
        if (prison == null) return;
        await WaitForStage(prison, BlackPrison.Phase.Standing, 90);
        bossPad.Hold(ControlAction.MoveRight);
        float held = await TopSpeedX(boss, 15);
        bossPad.Hold(ControlAction.MoveRight, false);
        Expect(soul.CurrentState == PumpKing.PKState.Soul && In(prison, boss), "prison takes sides: the soul must be taken into the prison");
        Expect(Mathf.Abs(held - free) <= free * 0.05f, $"prison takes sides: a soul flies {M(free)} m/s, and {M(held)} m/s inside — the same");
        GD.Print($"  boss     black prison   a soul already cast is taken in and flies {M(free)} → {M(held)} m/s");
    }

    private async Task PrisonOnThePlayer(Node2D stage, List<Cue> swings)
    {
        (CharacterController boss, VirtualPad bossPad) = StageAsleep(stage, BossTable.PumpKing, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        // He opens it as far to his right as he may (8 m); the player stands 5 m past its centre.
        Vector2 centre = new(3000f * Dp + Units.Px(PumpKing.PrisonCastRangeM), FloorY - 32f * Dp);
        CharacterController player = PadPlayer(stage, centre.X + Units.Px(5f), out VirtualPad pad);
        // What the player sees (T50 §6): the arena's view, on this stage.
        var mainLimits = new Rect2I(0, (int)RealmMain.Position.Y, 6000, (int)RealmMain.Size.Y);
        RealmView view = RealmView.Attach(stage, _realmSpaces, null, mainLimits, stage);
        Camera2D camera = player.GetNodeOrNull<Camera2D>("Camera2D");
        await Ticks(20);
        await ProcessFrames(2);
        Expect(camera != null && view.Shown == null && camera.LimitLeft == mainLimits.Position.X && camera.LimitRight == mainLimits.End.X,
            "realm view: on the battlefield the player's camera keeps the battlefield's limits");
        float rise = await JumpRise(player, pad);
        Expect(Mathf.Abs(rise - Units.Px(8f)) < Units.Px(0.6f), $"prison takes sides: before it, the player's jump rises {M(rise)} m; the standard jump is 8 m");

        BlackPrison prison = await CastPrison((PumpKing)boss, bossPad, centre);
        Expect(prison != null, "prison takes sides: a BOSS PumpKing's Q on a full ring opened no prison");
        if (prison == null) return;
        await WaitForStage(prison, BlackPrison.Phase.Standing, 90);
        Expect(In(prison, player) && player.Silenced, "prison takes sides: a BOSS PumpKing's prison must take the player in, silenced");
        Expect(In(prison, boss) && !boss.Silenced, "prison takes sides: the boss in his own circle is taken in too, not silenced");
        await ProcessFrames(2);
        ArenaRealmSpaces.Prepared shownSpace = _realmSpaces.Find(prison.Realm?.Space);
        bool layersShown = shownSpace != null && shownSpace.Parallax.Count > 0;
        if (shownSpace != null) foreach (MapParallaxLayer layer in shownSpace.Parallax) layersShown &= layer.Visible;   // far and near: all on inside
        Rect2 inner = prison.Realm?.Space.View ?? new Rect2();
        Expect(view.Shown == prison.Realm && camera != null && camera.LimitLeft == Mathf.FloorToInt(inner.Position.X)
               && camera.LimitTop == Mathf.FloorToInt(inner.Position.Y) && layersShown && WindowsOn(stage, prison.Realm) == 0,
            "realm view: inside, the player's camera must show the horror world alone — its limits, its far layers, no window onto it");

        float inside = await JumpRise(player, pad);
        Expect(Mathf.Abs(inside - Units.Px(8f)) < Units.Px(0.6f), $"prison takes sides: inside, the player's jump is whole ({M(inside)} m; the owner: no jump limit)");
        pad.Tap(ControlAction.Skill1);
        await Ticks(10);
        Expect(player.ShiftCooldown.Remaining <= 0f, "prison takes sides: a silenced player's Skill 1 went off");
        int before = swings.Count;
        pad.Tap(ControlAction.Attack);
        // A kit reads its buttons in _Process: under the check's speed-up a handful of physics
        // ticks can pass before the frame that reads the tap (KNOWLEDGE v0.15.2). Wait on frames.
        await ProcessFrames(2);
        for (int i = 0; i < 30 && swings.Count == before; i++) await Ticks(1);
        Expect(swings.Count > before, "prison takes sides: a silenced player's basic attack must still swing");
        pad.Hold(ControlAction.MoveRight);
        float run = await TopSpeedX(player, 30);
        Expect(Mathf.Abs(run - player.MoveSpeed) <= player.MoveSpeed * 0.05f,
            $"prison takes sides: inside, the player runs {M(run)} m/s — the full {M(player.MoveSpeed)} (the ratio is the slow)");
        // Out over the 16 m border while it stands; back in after the grace.
        for (int i = 0; i < 90 && In(prison, player); i++) await Ticks(1);
        bool outWhileItStands = !In(prison, player) && !prison.Over && !player.Silenced;
        pad.Hold(ControlAction.MoveRight, false);
        await ProcessFrames(2);
        bool layersHidden = shownSpace != null;   // its far layers off, its ground's art on (the window draws it)
        if (shownSpace != null) foreach (MapParallaxLayer layer in shownSpace.Parallax) layersHidden &= layer.FollowsCamera ? !layer.Visible : layer.Visible;
        Expect(view.Shown == null && camera != null && camera.LimitLeft == mainLimits.Position.X && layersHidden
               && WindowsOn(stage, prison.Realm) == 1,
            $"realm view: out on the battlefield, the camera must be back on its limits and the prison a window onto the horror world ({WindowsOn(stage, prison.Realm)} window(s))");
        await Ticks(Mathf.CeilToInt(RealmInstance.ReentryGraceSeconds * 60f) + 2);
        pad.Hold(ControlAction.MoveLeft);
        for (int i = 0; i < 90 && !In(prison, player); i++) await Ticks(1);
        pad.Hold(ControlAction.MoveLeft, false);
        Expect(outWhileItStands, "prison takes sides: a player who runs out over the border must be let go at once, unsilenced");
        Expect(In(prison, player) && player.Silenced && !prison.Over, "prison takes sides: a player who comes back into the circle must be caught again");

        for (int i = 0; i < 60 * 5 && !prison.Over; i++) await Ticks(1);
        await Ticks(2);
        Expect(prison.Over && Realm.Of(player) == null && !player.Silenced && Realm.Of(boss) == null,
            "prison takes sides: when it ends the player and the boss must be back, the player unsilenced");
        await ProcessFrames(3);
        int windowsLeft = 0;
        foreach (Node child in stage.GetChildren()) if (child is RealmWindow w && !w.IsQueuedForDeletion()) windowsLeft++;
        Expect(windowsLeft == 0 && view.Shown == null, $"realm view: when it ends no window may stay open ({windowsLeft})");
        await Ticks(30);
        pad.Tap(ControlAction.Skill1);
        for (int i = 0; i < 20 && player.ShiftCooldown.Remaining <= 0f; i++) await Ticks(1);
        Expect(player.ShiftCooldown.Remaining > 0f, "prison takes sides: let go, the player's Skill 1 must work again");
        GD.Print($"  boss     black prison   a BOSS PumpKing's on the player: both in · jump {M(rise)} → {M(inside)} m · run {M(run)} m/s · Skill 1 refused, the swing allowed · out over the border, back in after the grace");
    }

    private async Task PrisonOnABoss(Node2D stage)
    {
        (CharacterController boss, VirtualPad bossPad) = StageAsleep(stage, BossTable.PumpKing, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        var bossKing = (PumpKing)boss;
        (PumpKing king, VirtualPad pad) = PlayerPumpKing(stage, 3000f * Dp - Units.Px(6f));
        await Ticks(20);
        var senses = new BossSenses();
        senses.Sample(boss, 0.1f);
        Expect(senses.HasTarget, "prison takes sides: before it, the boss's senses must find the player 6 m off");

        BlackPrison prison = await CastPrison(king, pad, boss.GlobalPosition);
        Expect(prison != null, "prison takes sides: the player's Q on a full ring opened no prison on the boss");
        if (prison == null) return;
        await WaitForStage(prison, BlackPrison.Phase.Standing, 90);
        Expect(In(prison, boss) && boss.Silenced && In(prison, king) && !king.Silenced,
            "prison takes sides: the player's prison must take the boss in, silenced — and the player, in his own circle");
        senses.Sample(boss, 0.1f);
        Expect(senses.HasTarget, "prison takes sides: in the same world, the boss's senses still find the player");
        bossPad.Tap(ControlAction.Skill2);                 // Pump Up: a skill
        await Ticks(15);
        Expect(bossKing.PumpStacks == 0, "prison takes sides: a silenced boss pumped up (Skill 2)");
        bossPad.Aim = king.GlobalPosition;
        bossPad.Tap(ControlAction.Attack);                 // his head: the basic attack
        for (int i = 0; i < 20 && !bossKing.HasLiveHead; i++) await Ticks(1);
        Expect(bossKing.HasLiveHead, "prison takes sides: a silenced boss's basic attack (his head) must still fly");
        bossPad.Tap(ControlAction.Attack);
        for (int i = 0; i < 30 && bossKing.HasLiveHead; i++) await Ticks(1);

        for (int i = 0; i < 60 * 5 && !prison.Over; i++) await Ticks(1);
        await Ticks(2);
        Expect(prison.Over && Realm.Of(boss) == null && !boss.Silenced, "prison takes sides: when it ends the boss must be back, unsilenced");
        bossPad.Tap(ControlAction.Skill2);
        for (int i = 0; i < 20 && bossKing.PumpStacks == 0; i++) await Ticks(1);
        Expect(bossKing.PumpStacks == 1, "prison takes sides: let go, the boss must pump up again");

        // A boss whose player is in another world finds no one (the realm filter on his senses).
        RealmInstance away = Realm.Open(king, RealmTable.BlackPrisonId, king.GlobalPosition, Units.Px(1f), CombatSide.Player, "probe.away");
        Expect(away != null && Realm.Of(king) == away && Realm.Of(boss) == null, "prison takes sides: the probe's one-man realm must take the player alone");
        senses.Sample(boss, 0.1f);
        Expect(!senses.HasTarget, "prison takes sides: a boss must not find a player who is in another world");
        away?.Close();
        await Ticks(2);
        senses.Sample(boss, 0.1f);
        Expect(senses.HasTarget, "prison takes sides: the player back, the boss finds them again");
        GD.Print("  boss     black prison   the player's on a boss: both in · Pump Up refused while his head still flies · a boss finds no player in another world");
    }

    // ---------------------------------------------------------------- 6. BOSS PumpKing's ultimate (v0.12.19)

    /// <summary>
    /// BOSS PumpKing uses his ultimate (Realms.gdd §13). A boss's ring fills +10 a second and +5
    /// a point of damage he deals or takes; the player's keeps its own slower rates. Full, he
    /// opens the Black Prison 5 m ahead of a player walking at him and recasts the moment it
    /// forms; a player standing out of reach he closes in on, then opens it on them.
    /// </summary>
    private async Task ProbeBossUlt()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        try { await BossRing(stage); }
        finally { _pads.Clear(); }
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        try { await BossCastsAhead(stage); }
        finally { _pads.Clear(); }
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        try { await BossClosesIn(stage); }
        finally { _pads.Clear(); }
        await Strike(stage);
    }

    private async Task BossRing(Node2D stage)
    {
        (CharacterController boss, VirtualPad _) = StageAsleep(stage, BossTable.PumpKing, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        CharacterController player = StillPlayer(stage, 3000f * Dp - Units.Px(20f));
        await Ticks(30);
        Expect(Mathf.IsEqualApprox(boss.UltChargePerSecond, 10f) && Mathf.IsEqualApprox(boss.UltChargeDealtRate, 5f)
               && Mathf.IsEqualApprox(boss.UltChargeReceivedRate, 5f),
            $"boss ult: a boss's ring fills +10 a second and +5 a point (got {boss.UltChargePerSecond}/s, ×{boss.UltChargeDealtRate} dealt, ×{boss.UltChargeReceivedRate} taken)");
        Expect(player.UltChargePerSecond == 0f && Mathf.IsEqualApprox(player.UltChargeDealtRate, 1f) && Mathf.IsEqualApprox(player.UltChargeReceivedRate, 2f),
            $"boss ult: the player's ring keeps its slower rates, +1 dealt and +2 taken, nothing over time (got {player.UltChargePerSecond}/s, ×{player.UltChargeDealtRate}, ×{player.UltChargeReceivedRate})");

        // His ring fills on his process frames, by each frame's time (CharacterController._Process). Timed in ticks, a
        // second held 7 or 8 frames when a frame held eight ticks, and read 9.3 or 10.7; between two frame edges the
        // frames' clock and the ticks agree, whichever loop fills it (v0.22.14).
        await FrameEdge();
        float bossBefore = boss.UltCharge, playerBefore = player.UltCharge;
        double from = _frameSeconds;
        await Ticks(60);
        await FrameEdge();
        float span = (float)(_frameSeconds - from), rose = boss.UltCharge - bossBefore, second = rose / Mathf.Max(span, 0.001f);
        Expect(span >= 0.9f && Mathf.Abs(second - 10f) <= 0.3f,
            $"boss ult: in {span:0.00} s of nothing his ring rose {rose:0.0}, {second:0.0} a second; it fills 10 a second");
        Expect(Mathf.IsEqualApprox(player.UltCharge, playerBefore), $"boss ult: in a second of nothing the player's ring rose {player.UltCharge - playerBefore:0.0}; it fills only from damage");

        // A point he deals to the player: +5 for him. (HP lost is what the hit dealt: the
        // probe's fighter has no shield to absorb it.)
        float hp = player.CurrentHP, before = boss.UltCharge;
        player.TakeHit(new HitInfo(10f).From(boss, "probe.blow"), boss.GlobalPosition);
        float lost = hp - player.CurrentHP, gainedDealt = boss.UltCharge - before;
        Expect(lost > 0f && Mathf.Abs(gainedDealt - 5f * lost) <= 0.5f,
            $"boss ult: dealing {lost:0} to the player must fill his ring by {5f * lost:0} (it rose {gainedDealt:0.0})");

        // A point he takes: +5 for him.
        hp = boss.CurrentHP;
        before = boss.UltCharge;
        boss.TakeHit(new HitInfo(10f), player.GlobalPosition);
        lost = hp - boss.CurrentHP;
        float gainedTaken = boss.UltCharge - before;
        Expect(lost > 0f && Mathf.Abs(gainedTaken - 5f * lost) <= 0.5f,
            $"boss ult: taking {lost:0} must fill his ring by {5f * lost:0} (it rose {gainedTaken:0.0})");
        GD.Print($"  boss     boss ult       his ring: +{second:0.0} a second (over {span:0.00} s of frames), +{gainedDealt:0} for dealing and +{gainedTaken:0} for taking 10 · the player's: +0 a second, ×1 dealt, ×2 taken");
    }

    private async Task BossCastsAhead(Node2D stage)
    {
        var king = (BossPumpKing)StageBoss(stage, BossTable.PumpKing, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        CharacterController player = PadPlayer(stage, 3000f * Dp - Units.Px(14f), out VirtualPad pad);
        await Ticks(30);
        king.GainUltCharge(king.MaxUltCharge);
        pad.Hold(ControlAction.MoveRight);                 // walking at him
        BlackPrison prison = null;
        float playerAt = 0f;
        for (int i = 0; i < 60 * 4 && prison == null; i++)
        {
            await Ticks(1);
            if (king.Prison != null) { prison = king.Prison; playerAt = player.GlobalPosition.X; }
        }
        pad.Hold(ControlAction.MoveRight, false);
        Expect(prison != null, "boss ult: with a full ring and a player walking at him he never opened his Black Prison");
        if (prison == null) return;
        float lead = (prison.Centre.X - playerAt) / Units.PixelsPerMeter;
        Expect(lead > 3f && lead < 6.5f,
            $"boss ult: he must open it about {BossPumpKing.PrisonLeadM} m ahead of a player walking his way (it opened {lead:0.0} m ahead)");
        await WaitForStage(prison, BlackPrison.Phase.Standing, 90);
        int ticks = 0;
        for (; ticks < 60 && !prison.RecastUsed; ticks++) await Ticks(1);
        Expect(prison.Standing && prison.RecastUsed && ticks * Tick <= 0.45f,
            $"boss ult: he must recast the moment it forms (recast {(prison.RecastUsed ? $"{ticks * Tick:0.00} s after" : "never")})");
        for (int i = 0; i < 40 && !prison.Swallowed; i++) await Ticks(1);
        Expect(prison.Swallowed, "boss ult: his recast must blink him into the mouth");
        GD.Print($"  boss     boss ult       full ring: opened {lead:0.0} m ahead of a player walking at him · recast {ticks * Tick:0.00} s after it formed");
    }

    private async Task BossClosesIn(Node2D stage)
    {
        var king = (BossPumpKing)StageBoss(stage, BossTable.PumpKing, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        CharacterController player = StillPlayer(stage, 3000f * Dp - Units.Px(16f));
        await Ticks(30);
        float startGap = king.GlobalPosition.DistanceTo(player.GlobalPosition);
        king.GainUltCharge(king.MaxUltCharge);
        BlackPrison prison = null;
        float gapAtCast = 0f;
        for (int i = 0; i < 60 * 6 && prison == null; i++)
        {
            await Ticks(1);
            if (king.Prison != null) { prison = king.Prison; gapAtCast = king.GlobalPosition.DistanceTo(player.GlobalPosition); }
        }
        Expect(prison != null, $"boss ult: a full ring and a player standing {M(startGap)} m off: he never opened it");
        if (prison == null) return;
        Expect(gapAtCast <= Units.Px(PumpKing.PrisonCastRangeM) + 2f && gapAtCast < startGap - Units.Px(4f),
            $"boss ult: from {M(startGap)} m he must close in to his {PumpKing.PrisonCastRangeM} m first (he cast from {M(gapAtCast)} m)");
        Expect(prison.Centre.DistanceTo(player.GlobalPosition) <= Units.Px(0.6f),
            $"boss ult: on a player standing still he opens it on them ({M(prison.Centre.DistanceTo(player.GlobalPosition))} m off)");
        GD.Print($"  boss     boss ult       a still player {M(startGap)} m off: he walked in to {M(gapAtCast)} m and opened it on them");
    }
}
