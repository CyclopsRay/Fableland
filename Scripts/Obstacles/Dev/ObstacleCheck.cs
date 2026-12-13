namespace Fableland.Obstacles.Dev;

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;

/// <summary>
/// Headless check of the Kingdom of Horror's obstacles (KingdomOfHorror.gdd §5, §6, §12), on a stage
/// of its own with real fighters, crabs and pumpkins:
/// <code>Godot --headless --path . res://Scenes/Obstacles/ObstacleCheck.tscn</code>
/// Growth (its speeds, rock, grown, the level's SPD) · a walker blocked · the touch (damage × ATK, the
/// shove, the stun, once per its cooldown) · one attack counts once, and charges the ring · cut down →
/// stump → rest → grows again at the fight's level · evolution · Fruit (10 s, 3 s ripening, 6 s;
/// cut while ripening, it never fires) · Aim at a standing player · shots of both sides stopped, the
/// player's hurting it · a body the ground does not hold passes through, and never stops its growth ·
/// the aim assist's rule · the tree · growing, a plant is a platform (it strikes nobody and carries a
/// fighter up; at its full size it strikes the fighter still on it) · the mechanism dragon (its tail's
/// clock, a blow from either side, its rest at its leftmost, its pour at its rightmost) · the vine's
/// family (<c>ObstacleCheck.Family.cs</c>: four plants by height, each its own numbers and pictures;
/// the length decides; none another's picture; a Vine Zone deals what fits). Exits 0 when
/// everything holds.
/// </summary>
public partial class ObstacleCheck : Node
{
    private const int SpeedUp = 8;
    private const float Tick = 1f / 60f;
    private static readonly float FloorY = Units.Px(20f);
    private const string PlayerScene = "res://Scenes/Pomegraknight.tscn";
    private const string CrabScene = "res://Scenes/Foes/CrabFoe.tscn";

    private readonly List<string> _problems = new();
    private int _checks;
    private bool _open;
    private readonly List<(HitCue Hit, ulong Frame)> _hits = new();
    private static readonly FieldInfo StunField = typeof(CharacterController).GetField("_stunTimer", BindingFlags.NonPublic | BindingFlags.Instance);

    private HauntedVineNumbers V => Balance.Load<HauntedVineNumbers>(HauntedVineNumbers.Path);
    private HauntedTreeNumbers T => Balance.Load<HauntedTreeNumbers>(HauntedTreeNumbers.Path);

    public override async void _Ready()
    {
        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        CueBus.HitLanded += OnHit;
        try
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(1);
            await ProbeGrowth();
            await ProbeBlockAndTouch();
            await ProbeOneAttackAndRegrow();
            await ProbeEvolution();
            await ProbeFruit();
            await ProbeAim();
            await ProbeShotsAndGhosts();
            ProbeArcs();
            await ProbeAimAssist();
            await ProbeTree();
            ProbeVineZone();
            await ProbeMapBuild();
            await ProbePlatform();
            await ProbeDragon();
            ProbeFamilyData();
            await ProbeFamilyBodies();
            ProbeFamilyZone();
            await ProbeFamilyMap();
        }
        catch (Exception e)
        {
            _problems.Add("obstacle check threw: " + e);
        }
        finally
        {
            CueBus.HitLanded -= OnHit;
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            foreach (string action in new[] { "move_left", "move_right", "jump", "attack" })
                if (InputMap.HasAction(action)) Input.ActionRelease(action);
        }
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0
            ? $"ObstacleCheck: OK ({_checks} checks)"
            : $"ObstacleCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private readonly Dictionary<HitCue, float> _stunAtHit = new();

    /// <summary>Every hit, with the frame it landed in — and a fighter's stun as it was set, since a
    /// sped-up frame takes a big bite of it before a probe can look.</summary>
    private void OnHit(HitCue hit)
    {
        _hits.Add((hit, Engine.GetPhysicsFrames()));
        if (hit.Victim is CharacterController body) _stunAtHit[hit] = StunOf(body);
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

    private Task Seconds(float s) => Ticks(Mathf.RoundToInt(s / Tick));

    private static string M(float px) => (px / Units.PixelsPerMeter).ToString("0.00");

    // ── The stage ────────────────────────────────────────────────────────────────────────

    private Node2D Stage()
    {
        _open = false;
        _hits.Clear();
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        Box(stage, new Rect2(Units.Px(-60f), FloorY, Units.Px(160f), Units.Px(4f)));
        Box(stage, new Rect2(Units.Px(-61f), FloorY - Units.Px(40f), Units.Px(1f), Units.Px(44f)));
        Box(stage, new Rect2(Units.Px(100f), FloorY - Units.Px(40f), Units.Px(1f), Units.Px(44f)));
        return stage;
    }

    private async Task Strike(Node2D stage)
    {
        stage.QueueFree();
        await Ticks(3);
    }

    private static void Box(Node2D stage, Rect2 rect)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
        stage.AddChild(body);
    }

    private T Lay<T>(Node2D stage, float xM, ObstacleSpec spec, int level, string name) where T : HauntedObstacle, new() =>
        Place(stage, new T(), xM, spec, level, name);

    private T Place<T>(Node2D stage, T o, float xM, ObstacleSpec spec, int level, string name) where T : HauntedObstacle
    {
        o.Name = name;
        o.Position = new Vector2(Units.Px(xM), FloorY);
        o.Configure(spec, level, new DetRandom("check:" + name));
        o.FightOpen = () => _open;
        stage.AddChild(o);
        return o;
    }

    /// <summary>A vine as a map lays one: the plant of the family that its length makes (§5.2a,
    /// <see cref="HauntedVines.For"/>). Over 4 and up to 7 m it is the haunted vine itself, whose
    /// file <see cref="V"/> is: the probes that hold a vine to V's numbers lay it 5 or 6 m long.</summary>
    private HauntedVine Vine(Node2D stage, float xM, float lengthM, GrowthSpeed speed, bool grown, int level = 1, string name = "vine",
        float thicknessM = 1f)
    {
        var spec = new ObstacleSpec { Direction = GrowDirection.Up, LengthM = lengthM, ThicknessM = thicknessM, Speed = speed, Grown = grown };
        return Place(stage, HauntedVines.For(spec), xM, spec, level, name);
    }

    private static CharacterController Player(Node2D stage, float xM, bool invincible = false)
    {
        var body = ResourceLoader.Load<PackedScene>(PlayerScene).Instantiate<CharacterController>();
        stage.AddChild(body);
        var at = new Vector2(Units.Px(xM), FloorY - Units.Px(1.1f));
        body.GlobalPosition = at;
        body.SetSpawnPoint(at);
        body.Invincible = invincible;
        return body;
    }

    private static float StunOf(CharacterController body) => StunField != null ? (float)StunField.GetValue(body) : -1f;

    private List<HitCue> HitsBy(Node2D attacker, Node2D victim = null)
    {
        var list = new List<HitCue>();
        foreach ((HitCue hit, _) in _hits)
            if (hit.Attacker == attacker && (victim == null || hit.Victim == victim)) list.Add(hit);
        return list;
    }

    // ── 1. Growth ────────────────────────────────────────────────────────────────────────

    private async Task ProbeGrowth()
    {
        Node2D stage = Stage();
        HauntedVine medium = Vine(stage, 0f, 6f, GrowthSpeed.Medium, false, name: "medium");
        HauntedVine fast = Vine(stage, 8f, 6f, GrowthSpeed.Fast, false, name: "fast");
        HauntedVine slow = Vine(stage, 16f, 6f, GrowthSpeed.Slow, false, name: "slow");
        Box(stage, new Rect2(Units.Px(22f), FloorY - Units.Px(4f), Units.Px(3f), Units.Px(1f)));    // a ceiling 3 m up
        HauntedVine roofed = Vine(stage, 23.5f, 8f, GrowthSpeed.Fast, false, name: "roofed");
        HauntedVine grown = Vine(stage, 30f, 5f, GrowthSpeed.Medium, true, name: "grown");
        HauntedVine quick = Vine(stage, 38f, 6f, GrowthSpeed.Medium, false, level: 3, name: "level3");
        HauntedVine clamped = Vine(stage, 46f, 30f, GrowthSpeed.Fast, true, name: "clamped", thicknessM: 9f);
        await Ticks(5);
        Expect(medium.GrownPx == 0f && medium.Stage == HauntedObstacle.Phase.Growing, $"growth: a sprout must wait for the fight (grew {M(medium.GrownPx)} m)");
        Expect(Mathf.Abs(grown.GrownPx - Units.Px(5f)) < 1f && grown.Stage == HauntedObstacle.Phase.Standing,
            $"growth: a vine the map marks grown stands at its length before the fight opens ({M(grown.GrownPx)} m)");
        Expect(Mathf.Abs(clamped.FullPx - Units.Px(HauntedVineFamily.MaxLengthM)) < 1f && Mathf.Abs(clamped.ThicknessPx - Units.Px(HauntedVineFamily.MaxThicknessM)) < 1f,
            $"growth: a map's length and thickness are held to the family's limits ({M(clamped.FullPx)} m by {M(clamped.ThicknessPx)} m)");

        _open = true;
        int t = 0, fastDone = -1, mediumDone = -1, slowDone = -1;
        float mediumAt2 = 0f, quickAt2 = 0f;
        for (; t < 60 * 9; t++)
        {
            await Ticks(1);
            if (t == 119) { mediumAt2 = medium.GrownPx; quickAt2 = quick.GrownPx; }
            if (fastDone < 0 && fast.Stage == HauntedObstacle.Phase.Standing) fastDone = t + 1;
            if (mediumDone < 0 && medium.Stage == HauntedObstacle.Phase.Standing) mediumDone = t + 1;
            if (slowDone < 0 && slow.Stage == HauntedObstacle.Phase.Standing) slowDone = t + 1;
        }
        Expect(Mathf.Abs(mediumAt2 - Units.Px(2f * V.Growth.MediumMps)) < Units.Px(0.1f),
            $"growth: a medium vine is {M(mediumAt2)} m after 2 s; {V.Growth.MediumMps} m/s makes {2f * V.Growth.MediumMps} m");
        Expect(Mathf.Abs(quickAt2 - Units.Px(2f * V.Growth.MediumMps * FoeStats.ForLevel(3).SpdMult)) < Units.Px(0.1f),
            $"growth: at level 3 the level's SPD speeds it ({M(quickAt2)} m after 2 s)");
        Expect(Mathf.Abs(fastDone * Tick - 6f / V.Growth.FastMps) < 0.1f, $"growth: a fast vine grows 6 m in {fastDone * Tick:0.00} s; {V.Growth.FastMps} m/s takes {6f / V.Growth.FastMps:0.00}");
        Expect(Mathf.Abs(mediumDone * Tick - 6f / V.Growth.MediumMps) < 0.1f, $"growth: a medium vine grows 6 m in {mediumDone * Tick:0.00} s");
        Expect(slowDone < 0 && Mathf.Abs(slow.GrownPx - Units.Px(9f * V.Growth.SlowMps)) < Units.Px(0.1f),
            $"growth: a slow vine is {M(slow.GrownPx)} m after 9 s; {V.Growth.SlowMps} m/s makes {9f * V.Growth.SlowMps} m");
        Expect(roofed.MetRock && Mathf.Abs(roofed.GrownPx - Units.Px(3f)) < Units.Px(0.15f) && roofed.Stage == HauntedObstacle.Phase.Standing,
            $"growth: a vine under a ceiling 3 m up stops on it ({M(roofed.GrownPx)} m, rock {roofed.MetRock})");
        GD.Print($"  obstacle growth        medium 6 m in {mediumDone * Tick:0.00} s · fast 6 m in {fastDone * Tick:0.00} s · slow {M(slow.GrownPx)} m after 9 s · level 3 {M(quickAt2)} m after 2 s · under a 3 m ceiling it stops at {M(roofed.GrownPx)} m");
        await Strike(stage);
    }

    // ── 2. A walker blocked; the touch ───────────────────────────────────────────────────

    private async Task ProbeBlockAndTouch()
    {
        Node2D stage = Stage();
        HauntedVine vine = Vine(stage, 6f, 5f, GrowthSpeed.Medium, true, name: "wall");
        CharacterController walker = Player(stage, 2f, invincible: true);
        await Ticks(30);
        _open = true;
        Input.ActionPress("move_right");
        float face = vine.WorldBox.Position.X;
        float farthest = 0f;
        for (int i = 0; i < 120; i++)
        {
            await Ticks(1);
            farthest = Mathf.Max(farthest, walker.GlobalPosition.X);
        }
        Input.ActionRelease("move_right");
        Expect(farthest < face && face - farthest < Units.Px(1f), $"blocked: a walker reaches the vine and stops at it ({M(face - farthest)} m short of its face)");
        GD.Print($"  obstacle blocked       a walker pressing on for 2 s stops {M(face - farthest)} m (centre) short of its face");
        walker.QueueFree();
        await Ticks(2);

        // The touch: a player of the player's side walking into it is struck, shoved and stunned, at most
        // once per the cooldown.
        CharacterController player = Player(stage, 3f);
        await Ticks(30);
        _hits.Clear();
        float hp = player.CurrentHP;
        Input.ActionPress("move_right");
        await Ticks(60 * 3);
        Input.ActionRelease("move_right");
        List<HitCue> touches = HitsBy(vine, player);
        float firstStun = touches.Count > 0 && _stunAtHit.TryGetValue(touches[0], out float stun) ? stun : -1f;
        var frames = new List<ulong>();
        foreach ((HitCue hit, ulong frame) in _hits) if (hit.Attacker == vine && hit.Victim == player) frames.Add(frame);
        float minGap = float.MaxValue;
        for (int i = 1; i < frames.Count; i++) minGap = Mathf.Min(minGap, (frames[i] - frames[i - 1]) * Tick);
        Expect(touches.Count >= 2 && touches.Count <= Mathf.CeilToInt(3f / V.Touch.CooldownSec) + 1,
            $"touch: walking into it for 3 s, struck {touches.Count} time(s); once per {V.Touch.CooldownSec} s allows {Mathf.CeilToInt(3f / V.Touch.CooldownSec)}");
        Expect(touches.Count < 2 || minGap >= V.Touch.CooldownSec - Tick * 1.5f, $"touch: two strikes {minGap:0.00} s apart; the window is {V.Touch.CooldownSec} s");
        if (touches.Count > 0)
        {
            HitCue first = touches[0];
            Expect(Mathf.Abs(first.Damage - V.Touch.Damage) < 0.01f, $"touch: at level 1 it deals {first.Damage}, the file says {V.Touch.Damage}");
            Expect(Mathf.Abs(first.Knockback.Length() - Units.Px(V.Touch.KnockbackMps)) < 1f && first.Knockback.X < 0f,
                $"touch: the shove is {M(first.Knockback.Length())} m/s toward x {Mathf.Sign(first.Knockback.X)}; {V.Touch.KnockbackMps} m/s away from it");
            Expect(Mathf.Abs(firstStun - V.Touch.StunSec) < 0.05f, $"touch: it stuns {firstStun:0.00} s; the file says {V.Touch.StunSec}");
            Expect(Mathf.Abs(hp - player.CurrentHP - touches.Count * V.Touch.Damage) < 0.5f, $"touch: the player lost {hp - player.CurrentHP}, {touches.Count} strikes of {V.Touch.Damage}");
        }
        GD.Print($"  obstacle touch         {touches.Count} strike(s) in 3 s, {(touches.Count > 1 ? minGap.ToString("0.00") : "-")} s apart at least · {(touches.Count > 0 ? touches[0].Damage : 0f)} damage · shove {(touches.Count > 0 ? M(touches[0].Knockback.Length()) : "-")} m/s · stun {firstStun:0.00} s");
        player.QueueFree();
        await Ticks(2);

        // At level 3, its ATK; a foe touching it is never struck.
        HauntedVine strong = Vine(stage, 20f, 5f, GrowthSpeed.Medium, true, level: 3, name: "strong");
        CharacterController near = Player(stage, 19.2f);
        CrabFoe crab = ResourceLoader.Load<PackedScene>(CrabScene).Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = 7 };
        stage.AddChild(crab);
        crab.GlobalPosition = new Vector2(Units.Px(21f), FloorY - Units.Px(0.4f));
        crab.Init(1);
        _hits.Clear();
        await Ticks(40);
        List<HitCue> strong1 = HitsBy(strong, near);
        Expect(strong1.Count >= 1 && Mathf.Abs(strong1[0].Damage - V.Touch.Damage * FoeStats.ForLevel(3).AtkMult) < 0.01f,
            $"touch: at level 3 it deals {(strong1.Count > 0 ? strong1[0].Damage : 0f)}, 15 × ATK {FoeStats.ForLevel(3).AtkMult}");
        Expect(HitsBy(strong, crab).Count == 0, "touch: it strikes only the player's side, never a foe");
        await Strike(stage);
    }

    // ── 3. One attack counts once; the ring; cut down, rest, grow again ──────────────────

    private async Task ProbeOneAttackAndRegrow()
    {
        Node2D stage = Stage();
        HauntedVine vine = Vine(stage, 0f, 6f, GrowthSpeed.Medium, true, level: 2, name: "pool");
        CharacterController player = Player(stage, -10f);
        await Ticks(20);
        _open = true;
        await Ticks(2);
        float max = V.Body.Hp * FoeStats.ForLevel(2).HpMult;
        Expect(Mathf.Abs(vine.MaxHp - max) < 0.01f && Mathf.Abs(vine.Hp - max) < 0.01f, $"health: at level 2 it has {vine.Hp}/{vine.MaxHp}; 60 × HP {FoeStats.ForLevel(2).HpMult}");
        int listed = 0;
        foreach (ObstacleCell cell in vine.Cells) if (cell.Listed) listed++;
        Expect(listed >= 6, $"health: a 6 m vine is laid with {listed} cells");
        int found = 0;
        foreach (ICombatTarget t in CombatTargets.HostileTo(GetTree(), CombatSide.Player))
            if (t is ObstacleCell) found++;
        Expect(found == listed, $"health: the player's attacks find its {listed} cells ({found})");

        float ring = player.UltCharge;
        HitInfo blow = new HitInfo(10f, Vector2.Zero).From(player, "ba", 1);
        float dealt = 0f;
        foreach (ObstacleCell cell in vine.Cells) if (cell.Listed) dealt += cell.TakeHit(blow, player.GlobalPosition);
        dealt += vine.Solid.TakeHit(blow, player.GlobalPosition);
        Expect(Mathf.Abs(dealt - 10f) < 0.01f && Mathf.Abs(vine.Hp - (max - 10f)) < 0.01f,
            $"one attack: a blow over all {listed} cells and its body dealt {dealt}, left {vine.Hp}; it must count once (10)");
        Expect(player.UltCharge > ring && Mathf.Abs(player.UltCharge - ring - 10f * player.UltChargeDealtRate) < 0.01f,
            $"one attack: it charged the ring {player.UltCharge - ring}, as 10 dealt to any foe ({10f * player.UltChargeDealtRate})");
        await Ticks(1);
        float again = vine.Cells[0].TakeHit(blow, player.GlobalPosition);
        Expect(Mathf.Abs(again - 10f) < 0.01f, $"one attack: the same blow a frame later is another attack ({again})");
        await Ticks(1);
        float before = vine.Hp;
        vine.Cells[0].TakeHit(new HitInfo(before + 1f, Vector2.Zero).From(player, "s1"), player.GlobalPosition);
        Expect(vine.Stage == HauntedObstacle.Phase.Stump && vine.Cuts == 1, "cut: at health 0 it falls to a stump");
        await Ticks(2);
        int still = 0;
        foreach (ICombatTarget t in CombatTargets.HostileTo(GetTree(), CombatSide.Player)) if (t is ObstacleCell) still++;
        Expect(still == 0 && vine.Solid.BoxShape.Disabled, $"cut: a stump is harmless — no target ({still}) and no body ({!vine.Solid.BoxShape.Disabled})");

        int restTicks = 0;
        while (vine.Stage == HauntedObstacle.Phase.Stump && restTicks < 60 * 30) { await Ticks(1); restTicks++; }
        Expect(Mathf.Abs(restTicks * Tick - V.Body.RestSec) < 0.1f, $"cut: it rested {restTicks * Tick:0.00} s; the file says {V.Body.RestSec}");
        Expect(vine.Stage == HauntedObstacle.Phase.Growing && vine.GrownPx < Units.Px(0.2f) && vine.Growths == 2,
            $"regrow: it grows again from nothing ({M(vine.GrownPx)} m, growth {vine.Growths})");
        Expect(vine.Level == 2 && !vine.Evolved && Mathf.Abs(vine.Hp - max) < 0.01f && vine.Age < 0.1f,
            $"regrow: its level ({vine.Level}), health ({vine.Hp}) and evolution start over");
        await Seconds(6f / V.Growth.MediumMps / FoeStats.ForLevel(2).SpdMult + 0.2f);
        Expect(vine.Stage == HauntedObstacle.Phase.Standing && Mathf.Abs(vine.GrownPx - Units.Px(6f)) < 1f, $"regrow: it grows back to its length at its own speed ({M(vine.GrownPx)} m)");
        GD.Print($"  obstacle health        one blow over {listed} cells and its body counts once · cut at 0, rests {restTicks * Tick:0.00} s, grows again at level {vine.Level} with {vine.Hp} HP");
        await Strike(stage);
    }

    // ── 4. Evolution ─────────────────────────────────────────────────────────────────────

    private async Task ProbeEvolution()
    {
        Node2D stage = Stage();
        HauntedVine vine = Vine(stage, 0f, 5f, GrowthSpeed.Medium, true, level: 3, name: "evolver");
        await Ticks(5);
        _open = true;
        await Seconds(1f);
        vine.Cells[0].TakeHit(new HitInfo(30f, Vector2.Zero), vine.GlobalPosition);
        float hp = vine.Hp;
        await Seconds(FoeStats.Evolution.AfterSec - 1f - 0.2f);
        Expect(vine.Level == 3 && !vine.Evolved && vine.Ripening == null, $"evolution: before {FoeStats.Evolution.AfterSec} s it is level {vine.Level} with no pumpkin (level 3 has no Fruit)");
        await Seconds(0.4f);
        float expect = BaseFoe.EvolveHp(hp, V.Body.Hp, FoeStats.ForLevel(3).HpMult, FoeStats.ForLevel(4).HpMult);
        Expect(vine.Level == 4 && vine.Evolved, $"evolution: {FoeStats.Evolution.AfterSec} s after it starts to grow it is level {vine.Level}");
        Expect(Mathf.Abs(vine.Hp - expect) < 0.01f && Mathf.Abs(vine.MaxHp - V.Body.Hp * FoeStats.ForLevel(4).HpMult) < 0.01f,
            $"evolution: health {vine.Hp}/{vine.MaxHp}; the foes' rule gives {expect}/{V.Body.Hp * FoeStats.ForLevel(4).HpMult}");
        Expect(vine.Ripening != null, "evolution: a level-3 vine left alone grows a pumpkin as it reaches level 4 (it stood 10 s long ago)");
        GD.Print($"  obstacle evolution     level 3 → {vine.Level} at {FoeStats.Evolution.AfterSec} s, health {hp} → {vine.Hp}/{vine.MaxHp}, and its first pumpkin at once");
        await Strike(stage);
    }

    // ── 5. Fruit ─────────────────────────────────────────────────────────────────────────

    private async Task ProbeFruit()
    {
        Node2D stage = Stage();
        HauntedVine vine = Vine(stage, 0f, 5f, GrowthSpeed.Medium, true, level: 4, name: "fruit");
        await Ticks(5);
        _open = true;
        await Seconds(V.Skill1.UncutSec - 0.1f);
        Expect(vine.Ripening == null && vine.PumpkinsGrown == 0, $"fruit: before {V.Skill1.UncutSec} s uncut there is no pumpkin");
        await Seconds(0.2f);
        PrisonPumpkin first = vine.Ripening;
        Expect(first != null && first.Growing && vine.PumpkinsGrown == 1, $"fruit: at {V.Skill1.UncutSec} s a pumpkin grows on it");
        float atk = FoeStats.ForLevel(4).AtkMult;
        PumpKingPumpkins p = PumpKingNumbers.Protagonist.Ult.Pumpkins;
        if (first != null)
            Expect(first.Damage >= p.MinDamage * atk - 0.01f && first.Damage <= p.MaxDamage * atk + 0.01f && first.Radius >= Units.Px(p.MinRadiusM) - 0.5f
                   && first.Radius <= Units.Px(p.MaxRadiusM) + 0.5f,
                $"fruit: its pumpkin is PumpKing's ({first.Damage} damage, {M(first.Radius)} m), × the vine's ATK {atk}");
        await Seconds(V.Skill1.RipenSec - 0.2f);
        Expect(first != null && IsInstanceValid(first) && first.Growing, $"fruit: it ripens for {V.Skill1.RipenSec} s in plain sight");
        await Seconds(0.3f);
        Expect(first != null && (!IsInstanceValid(first) || first.Flying || first.Done), "fruit: ripe, it is shot");
        Expect(vine.PumpkinsAimed == 0, "fruit: below level 6 it is never aimed");
        await Seconds(V.Skill1.EverySec - V.Skill1.RipenSec - 0.3f);
        Expect(vine.PumpkinsGrown == 1, $"fruit: the next waits {V.Skill1.EverySec} s");
        await Seconds(0.3f);
        PrisonPumpkin second = vine.Ripening;
        Expect(vine.PumpkinsGrown == 2 && second != null && second.Growing, $"fruit: one more every {V.Skill1.EverySec} s ({vine.PumpkinsGrown})");
        await Seconds(1f);
        vine.CutDown();
        await Ticks(3);
        Expect(second == null || !IsInstanceValid(second) || second.IsQueuedForDeletion(), "fruit: cut down while it ripens, its pumpkin never fires");
        GD.Print($"  obstacle fruit         a level-4 vine grows a pumpkin at {V.Skill1.UncutSec} s, ripe after {V.Skill1.RipenSec} s, the next {V.Skill1.EverySec} s later · cut while one ripens, it never fires");
        await Strike(stage);
    }

    // ── 6. Aim ───────────────────────────────────────────────────────────────────────────

    private async Task ProbeAim()
    {
        Node2D stage = Stage();
        HauntedVine aimer = Vine(stage, 0f, 5f, GrowthSpeed.Medium, true, level: 6, name: "aimer");
        HauntedVine far = Vine(stage, -40f, 5f, GrowthSpeed.Medium, true, level: 6, name: "far");
        CharacterController player = Player(stage, 12f);
        await Ticks(30);
        _hits.Clear();
        float hp = player.CurrentHP;
        _open = true;
        await Seconds(V.Skill1.UncutSec + V.Skill1.RipenSec + 1.5f);
        Expect(aimer.PumpkinsAimed == 1, $"aim: at level 6 a ripe pumpkin is thrown at a player 12 m off ({aimer.PumpkinsAimed} aimed)");
        Expect(far.PumpkinsAimed == 0 && far.PumpkinsGrown == 1, $"aim: with nobody within {V.Skill2.RangeM} m it flies at random ({far.PumpkinsAimed} aimed)");
        List<HitCue> pumpkins = HitsBy(aimer, player);
        bool landed = pumpkins.Exists(h => h.AttackAction == "ult.pumpkin");
        Expect(landed && player.CurrentHP < hp, $"aim: the pumpkin hits the standing player ({hp} → {player.CurrentHP})");
        GD.Print($"  obstacle aim           a level-6 vine throws its ripe pumpkin at a player 12 m off: {(landed ? "hit, " + pumpkins.Find(h => h.AttackAction == "ult.pumpkin").Damage.ToString("0.0") + " damage" : "missed")} · nobody within {V.Skill2.RangeM} m: at random");
        await Strike(stage);
    }

    // ── 7. Shots stopped; a body the ground does not hold ────────────────────────────────

    private async Task ProbeShotsAndGhosts()
    {
        Node2D stage = Stage();
        HauntedVine vine = Vine(stage, 0f, 5f, GrowthSpeed.Medium, true, name: "shield");
        CharacterController player = Player(stage, 4f);
        await Ticks(30);
        _open = true;
        float hp = player.CurrentHP, vineHp = vine.Hp;

        // A foe's shot at the player behind the vine bursts on it.
        PrisonPumpkin foeShot = Shot(stage, new Vector2(Units.Px(-4f), FloorY - Units.Px(2.5f)), CombatSide.Foe);
        // The player's shot at the vine hurts it.
        PrisonPumpkin playerShot = Shot(stage, new Vector2(Units.Px(-6f), FloorY - Units.Px(4f)), CombatSide.Player);
        float foeAt = float.NaN;
        bool playerDone = false;
        for (int i = 0; i < 60; i++)
        {
            await Ticks(1);
            if (float.IsNaN(foeAt) && IsInstanceValid(foeShot) && foeShot.Done) foeAt = foeShot.GlobalPosition.X;
            if (!playerDone && IsInstanceValid(playerShot) && playerShot.Done) playerDone = true;
        }
        Expect(!float.IsNaN(foeAt) && foeAt <= vine.WorldBox.End.X && Mathf.Abs(player.CurrentHP - hp) < 0.01f,
            $"shots: a foe's shot is stopped by the vine (at x {M(foeAt)} m) and the player behind it is untouched");
        Expect(playerDone && vine.Hp < vineHp, $"shots: the player's shot hits the vine ({vineHp} → {vine.Hp})");
        player.QueueFree();

        // A body on the Foes layer that does not collide with the ground (as the soul) flies through it.
        var ghost = new CharacterBody2D { Name = "Ghost", CollisionLayer = 0, CollisionMask = 0, MotionMode = CharacterBody2D.MotionModeEnum.Floating };
        ghost.SetCollisionLayerValue(Units.LayerFoes, true);
        ghost.SetCollisionMaskValue(Units.LayerPlatform, true);
        ghost.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Units.Px(0.5f) } });
        stage.AddChild(ghost);
        ghost.GlobalPosition = new Vector2(Units.Px(-3f), FloorY - Units.Px(2f));
        for (int i = 0; i < 90; i++)
        {
            ghost.Velocity = new Vector2(Units.Px(6f), 0f);
            ghost.MoveAndSlide();
            await Ticks(1);
        }
        Expect(ghost.GlobalPosition.X > vine.WorldBox.End.X + Units.Px(1f), $"pass: a body the ground does not hold passes through it (x {M(ghost.GlobalPosition.X)} m)");

        // …and never stops its growth.
        HauntedVine growing = Vine(stage, 20f, 6f, GrowthSpeed.Fast, false, name: "growing");
        ghost.GlobalPosition = new Vector2(Units.Px(20f), FloorY - Units.Px(2f));
        await Seconds(2f);
        Expect(growing.Stage == HauntedObstacle.Phase.Standing && Mathf.Abs(growing.GrownPx - Units.Px(6f)) < 1f,
            $"pass: such a body in its way never stops its growth ({M(growing.GrownPx)} m)");

        // A crab standing on its root does: the vine waits for it, and never strikes it.
        CrabFoe crab = ResourceLoader.Load<PackedScene>(CrabScene).Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = 3 };
        stage.AddChild(crab);
        crab.GlobalPosition = new Vector2(Units.Px(30f), FloorY - Units.Px(0.4f));
        crab.Init(1);
        crab.OverrideMaxHp(5000f);
        crab.SetMoveSpeedScale("check", 0f);
        await Ticks(20);
        _hits.Clear();
        HauntedVine waiting = Vine(stage, 30f, 6f, GrowthSpeed.Fast, false, name: "waiting");
        await Seconds(1f);
        Expect(waiting.Blocked && waiting.GrownPx < Units.Px(0.2f) && HitsBy(waiting, crab).Count == 0,
            $"pass: a crab on its root holds its growth ({M(waiting.GrownPx)} m, waiting {waiting.Blocked}) and is never struck");
        crab.QueueFree();
        await Seconds(2f);
        Expect(Mathf.Abs(waiting.GrownPx - Units.Px(6f)) < 1f, $"pass: once the crab is gone it grows ({M(waiting.GrownPx)} m)");
        GD.Print($"  obstacle shots         a foe's shot bursts on it at x {M(foeAt)} m · the player's hurts it {vineHp - vine.Hp} · a body the ground does not hold passes through, and never stops its growth");
        await Strike(stage);
    }

    private static PrisonPumpkin Shot(Node2D stage, Vector2 at, CombatSide side)
    {
        var shot = new PrisonPumpkin { Name = "Shot" };
        stage.AddChild(shot);
        shot.GlobalPosition = at;
        shot.Init(new Vector2(Units.Px(12f), 0f), Units.Px(0.3f), 20f, 0f, side, "check", CueOwners.Projectile, null, 0f, 0.5f, 3f);
        return shot;
    }

    private void ProbeArcs()
    {
        foreach (Vector2 to in new[] { new Vector2(Units.Px(12f), 0f), new Vector2(Units.Px(-8f), Units.Px(-4f)), new Vector2(Units.Px(5f), Units.Px(6f)) })
        {
            Vector2 v = HauntedObstacle.ArcTo(to, Units.Gravity);
            // Where it is when it has crossed to the target's x.
            float t = Mathf.Abs(to.X / v.X);
            float y = v.Y * t + 0.5f * Units.Gravity * t * t;
            Expect(Mathf.Abs(y - to.Y) < 1f, $"aim: the arc to ({M(to.X)}, {M(to.Y)}) m passes {M(Mathf.Abs(y - to.Y))} m off it");
        }
    }

    // ── 8. The aim assist's rule ─────────────────────────────────────────────────────────

    private async Task ProbeAimAssist()
    {
        Node2D stage = Stage();
        Vine(stage, 0f, 3f, GrowthSpeed.Medium, true, name: "near");
        CrabFoe crab = ResourceLoader.Load<PackedScene>(CrabScene).Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = 5 };
        stage.AddChild(crab);
        crab.GlobalPosition = new Vector2(Units.Px(7f), FloorY - Units.Px(0.4f));
        crab.Init(1);
        await Ticks(10);
        var from = new Vector2(Units.Px(1.5f), FloorY - Units.Px(1f));
        ICombatTarget pick = CombatTargets.AimAssist(GetTree(), CombatSide.Player, from, Units.Px(10f));
        Expect(pick == crab, $"aim assist: with a foe in range it picks the foe, not the nearer vine ({pick?.GetType().Name ?? "nothing"})");
        crab.QueueFree();
        await Ticks(2);
        pick = CombatTargets.AimAssist(GetTree(), CombatSide.Player, from, Units.Px(10f));
        Expect(pick != null && CombatTargets.IsObstacle(pick), $"aim assist: with no foe in range it may pick the vine ({pick?.GetType().Name ?? "nothing"})");
        Expect(!GetTree().GetNodesInGroup("foe").Contains(stage.GetNode("near")), "not a foe: an obstacle is never in the foes' group (the cap, the kill counts)");
        await Strike(stage);
    }

    // ── 10. The Vine Zone ───────────────────────────────────────────────────────────────

    /// <summary>A map of its own: a floor, a wall and a ledge under a Vine Zone. Every fight deals
    /// 1 to 3 (one more from node level 3), each rooted on whole ground with its body free and in the
    /// zone; the same seed deals the same.</summary>
    private void ProbeVineZone()
    {
        MapDocument doc = MapDocument.CreateNew("Vine Zone check");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        field.GridW = 40;
        field.GridH = 24;
        for (int x = 0; x < 40; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.kh_earth", X = x, Y = 20 });
        for (int y = 8; y < 20; y++) field.Tiles.Add(new PlacedTile { DefId = "ground.kh_earth", X = 30, Y = y });
        for (int x = 4; x < 12; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.kh_earth", X = x, Y = 9 });
        for (int x = 2; x < 30; x++)
            for (int y = 6; y < 20; y++)
                if (!(y == 9 && x >= 4 && x < 12)) field.Tiles.Add(new PlacedTile { DefId = "rule.kh_vineZone", X = x, Y = y });
        var solid = new HashSet<(int, int)>();
        foreach (PlacedTile t in field.Tiles) if (t.DefId == "ground.kh_earth") solid.Add((t.X, t.Y));

        int dealtTotal = 0, trees = 0, fast = 0, slow = 0;
        var directions = new HashSet<GrowDirection>();
        for (int seed = 0; seed < 24; seed++)
        {
            int level = seed % 2 == 0 ? 1 : 4;
            RuleResolver.ForPlay(doc, new DetRandom("zone:" + seed), out List<ResolvedSpawn> dealt, level);
            RuleResolver.ForPlay(doc, new DetRandom("zone:" + seed), out List<ResolvedSpawn> again, level);
            Expect(dealt.Count == again.Count && dealt.TrueForAll(d => again.Exists(a => a.X == d.X && a.Y == d.Y && a.DefId == d.DefId && SameSettings(a, d))),
                $"vine zone: seed {seed} deals the same twice (the same kinds on the same roots with the same settings)");
            Expect(dealt.Count >= (level >= 3 ? 2 : 1) && dealt.Count <= 3, $"vine zone: seed {seed} at node level {level} dealt {dealt.Count}");
            foreach (ResolvedSpawn spawn in dealt)
            {
                PlacedObject o = RuleResolver.ObjectFor(spawn, "rz");
                Expect(o != null && o.Props != null && o.Geometry != null, $"vine zone: a dealt {spawn.DefId} carries its settings and its shape");
                if (o?.Props == null) continue;
                ObstacleSpec spec = ObstacleSpec.FromProps(o.Props, new ObstacleSpec());
                directions.Add(spec.Direction);
                if (spawn.DefId == "kh.haunted_tree") trees++;
                if (spec.Speed == GrowthSpeed.Fast) fast++;
                if (spec.Speed == GrowthSpeed.Slow) slow++;
                // Its root is on whole ground and its body (whole cells from the root) is free.
                (float sx, float sy) = ObstacleSpec.Step(spec.Direction);
                float cell = MapGrid.PixelsPerCell;
                var behind = new Vector2(o.X / cell - sx * 0.5f, o.Y / cell - sy * 0.5f);
                Expect(solid.Contains((Mathf.FloorToInt(behind.X + (sx == 0f ? 0.01f : 0f)), Mathf.FloorToInt(behind.Y + (sy == 0f ? 0.01f : 0f)))),
                    $"vine zone: a {spawn.DefId} at ({o.X / cell:0.0}, {o.Y / cell:0.0}) has no ground behind its root");
                bool free = true;
                for (float a = 0.5f; a < spec.LengthM; a += 1f)
                    if (solid.Contains((Mathf.FloorToInt(o.X / cell + sx * a + (sx == 0f ? 0.01f : 0f)), Mathf.FloorToInt(o.Y / cell + sy * a + (sy == 0f ? 0.01f : 0f))))) free = false;
                Expect(free, $"vine zone: a {spawn.DefId} grows into ground");
                dealtTotal++;
            }
        }
        Expect(directions.Count >= 3, $"vine zone: vines grow up, down and sideways ({string.Join(", ", directions)})");
        Expect(slow > fast, $"vine zone: slow is common and fast rare ({slow} slow, {fast} fast)");
        GD.Print($"  obstacle vine zone     24 fights: {dealtTotal} dealt ({trees} trees), directions {string.Join("/", directions)}, {slow} slow · {fast} fast · the same seed deals the same");
    }

    // ── 11. The map builds them ──────────────────────────────────────────────────────────

    /// <summary>A placed vine with its props becomes a vine of the fight's level, which waits for the
    /// map's clock.</summary>
    private async Task ProbeMapBuild()
    {
        MapDocument doc = MapDocument.CreateNew("Obstacle build check");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        field.GridW = 30;
        field.GridH = 20;
        for (int x = 0; x < 30; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.kh_earth", X = x, Y = 15 });
        var vine = new PlacedObject { Id = "gate", Kind = "kh.haunted_vine", X = 10f * MapGrid.PixelsPerCell, Y = 15f * MapGrid.PixelsPerCell };
        ObstacleSettings.Apply(vine, new ObstacleSpec { Direction = GrowDirection.Up, LengthM = 5f, ThicknessM = 3f, Speed = GrowthSpeed.Fast, Grown = true });
        var tree = new PlacedObject { Id = "tree", Kind = "kh.haunted_tree", X = 20f * MapGrid.PixelsPerCell, Y = 15f * MapGrid.PixelsPerCell };
        field.Objects = new List<PlacedObject> { vine, tree };
        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards, new MapFight(5, new DetRandom("build")));
        await Ticks(3);
        var found = new List<HauntedObstacle>();
        foreach (Node n in GetTree().GetNodesInGroup(HauntedObstacle.Group)) if (n is HauntedObstacle o && world.IsAncestorOf(o)) found.Add(o);
        HauntedVine gate = found.Find(o => o is HauntedVine) as HauntedVine;
        HauntedTree oak = found.Find(o => o is HauntedTree) as HauntedTree;
        Expect(gate != null && oak != null, $"map: the vine and the tree are built ({found.Count})");
        if (gate != null)
        {
            Expect(gate.FightLevel == 5 && gate.Level == 5, $"map: it has the fight's foe level ({gate.Level})");
            Expect(Mathf.Abs(gate.GrownPx - Units.Px(5f)) < 1f && Mathf.Abs(gate.ThicknessPx - Units.Px(3f)) < 1f && gate.Spec.Speed == GrowthSpeed.Fast,
                $"map: it has its copy's settings ({M(gate.GrownPx)} m by {M(gate.ThicknessPx)} m, {gate.Spec.Speed})");
            Expect(Mathf.Abs(gate.GlobalPosition.X - world.GlobalPosition.X - 10f * MapGrid.PixelsPerCell) < 1f, "map: its root is its pivot");
            float age = gate.Age;
            await Ticks(30);
            Expect(gate.Age == age, "map: it waits for the map's clock (the arena's countdown)");
            build.Motion.Start();
            await Ticks(30);
            Expect(gate.Age > age, "map: it lives on once the clock runs");
        }
        world.QueueFree();
        hazards.QueueFree();
        await Ticks(2);
    }

    // ── 12. Growing, it is a platform (v0.17.27) ────────────────────────────────────────

    /// <summary>Not yet at its full size a plant strikes nobody, and a fighter standing where it grows
    /// upward rides its tip; come to rest, it strikes the fighter still on it. The tree the same, rising
    /// again after it was cut.</summary>
    private async Task ProbePlatform()
    {
        Node2D stage = Stage();
        CharacterController rider = Player(stage, 0f);
        await Ticks(30);
        float rest = rider.GlobalPosition.Y;
        HauntedVine lift = Vine(stage, 0f, 6f, GrowthSpeed.Medium, false, name: "lift");
        await Ticks(5);
        _open = true;
        _hits.Clear();
        float hp = rider.CurrentHP;
        await Seconds(2f);
        float rose = rest - rider.GlobalPosition.Y;
        Expect(lift.Stage == HauntedObstacle.Phase.Growing && lift.IsPlatform && !lift.Blocked && lift.Carries > 0,
            $"platform: growing under a fighter it is a platform, and is not held ({lift.Stage}, held {lift.Blocked}, {lift.Carries} ticks carried)");
        Expect(lift.GrownPx > Units.Px(2.5f) && Mathf.Abs(rose - lift.GrownPx) < Units.Px(0.25f),
            $"platform: the fighter rides its tip ({M(rose)} m up on a vine {M(lift.GrownPx)} m tall)");
        Expect(HitsBy(lift, rider).Count == 0 && Mathf.Abs(rider.CurrentHP - hp) < 0.01f,
            $"platform: growing, it strikes nobody ({HitsBy(lift, rider).Count} blows, {hp - rider.CurrentHP} health lost)");
        await Seconds(2.6f);
        Expect(lift.Stage == HauntedObstacle.Phase.Standing && !lift.IsPlatform && HitsBy(lift, rider).Count >= 1,
            $"platform: at its full size it is the obstacle again, and strikes the fighter still on it ({lift.Stage}, {HitsBy(lift, rider).Count} blows)");
        rider.QueueFree();
        await Ticks(2);

        // Pressing on the side of a vine that is still growing: no blow either.
        CharacterController walker = Player(stage, 18.4f);
        HauntedVine slow = Vine(stage, 20f, 6f, GrowthSpeed.Slow, false, name: "slow");
        await Ticks(30);
        _hits.Clear();
        Input.ActionPress("move_right");
        await Seconds(3f);
        Input.ActionRelease("move_right");
        Expect(slow.Stage == HauntedObstacle.Phase.Growing && slow.GrownPx > Units.Px(1f) && HitsBy(slow, walker).Count == 0,
            $"platform: a fighter pressing on a growing vine's side is not struck ({slow.Stage}, {M(slow.GrownPx)} m, {HitsBy(slow, walker).Count} blows)");
        walker.QueueFree();
        await Ticks(2);

        // The tree: cut down it rests; rising again it carries a fighter from its root up its trunk.
        HauntedTree tree = Lay<HauntedTree>(stage, 40f, new ObstacleSpec(), 1, "lift_tree");
        await Ticks(5);
        tree.CutDown();
        await Seconds(0.5f);                                   // its trunk is gone a frame after the cut: a body laid in it sooner is pushed aside
        CharacterController climber = Player(stage, 40f);
        await Seconds(0.5f);
        float ground = climber.GlobalPosition.Y;
        _hits.Clear();
        await Seconds(T.Body.RestSec + T.Trunk.RiseSec * 0.8f - 1f);
        float climbed = ground - climber.GlobalPosition.Y;
        Expect(tree.Stage == HauntedObstacle.Phase.Growing && climbed > Units.Px(T.Trunk.HeightM * 0.7f) && Mathf.Abs(climbed - tree.GrownPx) < Units.Px(0.25f)
               && HitsBy(tree, climber).Count == 0,
            $"platform: the tree, rising again, carries a fighter up its trunk ({M(climbed)} m up, the trunk {M(tree.GrownPx)} m, {HitsBy(tree, climber).Count} blows)");
        await Seconds(T.Trunk.RiseSec * 0.2f + 0.6f);
        Expect(tree.Stage == HauntedObstacle.Phase.Standing && HitsBy(tree, climber).Count >= 1,
            $"platform: the tree at its full height strikes the fighter still on it ({tree.Stage}, {HitsBy(tree, climber).Count} blows)");
        GD.Print($"  obstacle platform      a growing vine carries a fighter {M(rose)} m in 2 s and strikes nobody · at its full size it strikes · the tree carries {M(climbed)} m");
        await Strike(stage);
    }

    // ── 13. The mechanism dragon (v0.17.27) ─────────────────────────────────────────────

    private static TNode FindIn<TNode>(Node root) where TNode : Node
    {
        if (root is TNode hit) return hit;
        foreach (Node child in root.GetChildren())
            if (FindIn<TNode>(child) is TNode found) return found;
        return null;
    }

    /// <summary>The Hollow Yard's dragon (KingdomOfHorror.gdd §5.7): built by the map from its kind, its
    /// tail turns a step on the map's clock, a blow turns it a step away from the striker, struck to its
    /// leftmost it rests, and at its rightmost it pours.</summary>
    private async Task ProbeDragon()
    {
        MapDocument doc = MapDocument.CreateNew("Dragon check");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        field.GridW = 40;
        field.GridH = 30;
        for (int x = 0; x < 40; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.kh_stone", X = x, Y = 25 });
        field.Objects = new List<PlacedObject> { new() { Id = "dragon", Kind = "kh.lava_dragon", X = 20f * MapGrid.PixelsPerCell, Y = 25f * MapGrid.PixelsPerCell } };
        var world = new Node2D { Name = "World" };
        var hazards = new Node2D { Name = "Hazards" };
        AddChild(world);
        AddChild(hazards);
        CombatMapBuild build = CombatMapRuntime.Build(doc, world, hazards, new MapFight(1, new DetRandom("dragon")));
        await Ticks(5);
        LavaDragonBehaviour dragon = FindIn<LavaDragonBehaviour>(world);
        Expect(dragon != null, "dragon: the map builds the mechanism from the kind kh.lava_dragon");
        if (dragon == null)
        {
            world.QueueFree();
            hazards.QueueFree();
            return;
        }
        int pours = 0, stops = 0;
        dragon.PourChanged += on => { if (on) pours++; else stops++; };
        Expect(dragon.Steps >= 2 && dragon.StepSec > 0f && dragon.RestSec > 0f && dragon.StepDeg > 0f,
            $"dragon: its numbers are its kind's ({dragon.Steps} steps of {dragon.StepDeg}°, one every {dragon.StepSec} s, {dragon.RestSec} s of rest)");
        Expect(dragon.Step == 0 && !dragon.Pouring && Mathf.Abs(dragon.ShownDeg + dragon.Steps * dragon.StepDeg) < 0.01f,
            $"dragon: it starts at its leftmost, pouring nothing (step {dragon.Step}, {dragon.ShownDeg}°)");
        bool obstacles = dragon.Targets.Count >= 2;
        foreach (DragonTailTarget target in dragon.Targets)
            obstacles &= CombatTargets.IsObstacle(target) && target.IsInGroup(CombatTargets.EnemyGroup) && target.TargetId == dragon.GetInstanceId();
        Expect(obstacles, $"dragon: its hub and its tail are targets of the map, all answering as one ({dragon.Targets.Count})");
        await Seconds(1.5f);
        Expect(dragon.Step == 0 && dragon.OwnSteps == 0, "dragon: it waits for the map's clock (the arena's countdown)");

        // Its clock: a step clockwise every stepSec.
        build.Motion.Start();
        Vector2 low = dragon.Targets[dragon.Targets.Count - 1].GlobalPosition;
        await Seconds(dragon.StepSec * 3f + 0.3f);
        Expect(dragon.Step == 3 && dragon.OwnSteps == 3, $"dragon: three steps in {dragon.StepSec * 3f} s of the fight (step {dragon.Step})");
        Vector2 turned = dragon.Targets[dragon.Targets.Count - 1].GlobalPosition;
        Expect(turned.Y < low.Y - Units.Px(0.5f) && Mathf.Abs(dragon.ShownDeg + (dragon.Steps - 3) * dragon.StepDeg) < 0.01f,
            $"dragon: its tail has turned clockwise, and what is struck turns with it (its tip {M(low.Y - turned.Y)} m higher, {dragon.ShownDeg}°)");
        Node2D host = null;
        foreach (Node n in GetTree().GetNodesInGroup(MapObjectArt.ObjectArtGroup))
            if (n is Node2D candidate && world.IsAncestorOf(candidate) && candidate.Name == "dragon") host = candidate;
        Node2D tail = host?.GetNodeOrNull<Node2D>("Part_tail");
        Expect(tail != null && Mathf.Abs(tail.RotationDegrees - dragon.ShownDeg) < 0.01f,
            $"dragon: the tail the map drew is turned by it ({(tail != null ? tail.RotationDegrees : float.NaN)}° of {dragon.ShownDeg}°)");

        // A blow: one step away from the striker. From the right of its hub, to the left; from the left, to the right.
        var blow = new HitInfo(10f);
        Vector2 east = dragon.Hub + new Vector2(Units.Px(2f), 0f), west = dragon.Hub - new Vector2(Units.Px(2f), 0f);
        int at = dragon.Step;
        dragon.Targets[0].TakeHit(blow, east);
        Expect(dragon.Step == at - 1 && dragon.HitSteps == 1, $"dragon: a blow from its right turns it one step left (step {at} → {dragon.Step})");
        dragon.Targets[1].TakeHit(blow, east);
        Expect(dragon.Step == at - 1 && dragon.HitsTurnedAway == 1, $"dragon: the same attack on another part of it in the same frame counts once (step {dragon.Step})");
        await Ticks(2);
        dragon.Targets[0].TakeHit(blow, east);
        Expect(dragon.Step == at - 1, $"dragon: a second blow within {dragon.HitGapSec} s does not turn it (step {dragon.Step})");
        await Seconds(dragon.HitGapSec + 0.05f);
        at = dragon.Step;
        dragon.Targets[0].TakeHit(blow, west);
        Expect(dragon.Step == at + 1, $"dragon: a blow from its left turns it one step right (step {at} → {dragon.Step})");

        // Struck all the way to its leftmost, it stops there for restSec.
        for (int i = 0; i < dragon.Steps * 3 && dragon.Step > 0; i++)
        {
            await Seconds(dragon.HitGapSec + 0.02f);
            dragon.Targets[0].TakeHit(blow, east);
        }
        Expect(dragon.Step == 0 && Mathf.Abs(dragon.RestLeft - dragon.RestSec) < 0.05f,
            $"dragon: struck to its leftmost it rests {dragon.RestLeft:0.0} s; its kind says {dragon.RestSec}");
        int own = dragon.OwnSteps;

        // Struck again while it is stopped, from either side, it does not turn and its rest starts again
        // (the owner, 2026-12-13: "Hits restart the 10 s"): it stays held for as long as it is struck.
        int restarts = dragon.RestRestarts;
        await Seconds(dragon.RestSec * 0.6f);
        dragon.Targets[0].TakeHit(blow, west);
        Expect(dragon.Step == 0 && Mathf.Abs(dragon.RestLeft - dragon.RestSec) < 0.05f && dragon.RestRestarts == restarts + 1,
            $"dragon: a blow from its left while it is stopped must not turn it, and must start its rest again (step {dragon.Step}, {dragon.RestLeft:0.0} s of rest left)");
        await Seconds(dragon.RestSec * 0.6f);
        dragon.Targets[dragon.Targets.Count - 1].TakeHit(blow, east);
        Expect(dragon.Step == 0 && Mathf.Abs(dragon.RestLeft - dragon.RestSec) < 0.05f && dragon.RestRestarts == restarts + 2 && dragon.OwnSteps == own,
            $"dragon: a blow from its right while it is stopped starts its rest again too; 1.2 rests on, it has not moved (step {dragon.Step}, {dragon.RestLeft:0.0} s left, {dragon.OwnSteps - own} own steps)");

        await Seconds(dragon.RestSec - 0.5f);
        Expect(dragon.Step == 0 && dragon.OwnSteps == own, $"dragon: it does not move in its rest (step {dragon.Step} after {dragon.RestSec - 0.5f} s)");
        // Its rest over and its clock not yet round: a blow that would push it past its leftmost stops it again.
        await Seconds(0.5f + dragon.StepSec * 0.5f);
        Expect(dragon.Step == 0 && dragon.RestLeft <= 0f, $"dragon: premise — half a step after its rest it still lies at its leftmost, at rest no longer (step {dragon.Step}, {dragon.RestLeft:0.0} s)");
        dragon.Targets[0].TakeHit(blow, east);
        Expect(dragon.Step == 0 && Mathf.Abs(dragon.RestLeft - dragon.RestSec) < 0.05f, $"dragon: struck from its right at its leftmost it stops again ({dragon.RestLeft:0.0} s of rest)");
        await Seconds(dragon.RestSec + dragon.StepSec + 0.2f);
        Expect(dragon.Step == 1, $"dragon: its rest over, its clock moves it again (step {dragon.Step})");

        // At its rightmost it stays, and pours: its jaws are a source of the map's liquids (Liquids.gdd §7).
        Expect(dragon.Liquids != null && dragon.Source >= 0 && !dragon.Liquids.SourceOn(dragon.Source),
            $"dragon: its jaws are a source of the map's liquids, off while it does not pour ({(dragon.Liquids != null ? "liquids built" : "no liquids")}, source {dragon.Source})");
        await Seconds(dragon.StepSec * (dragon.Steps - 1) + 0.3f);
        Expect(dragon.Step == dragon.Steps && dragon.Pouring && pours == 1 && dragon.Liquids != null && dragon.Liquids.SourceOn(dragon.Source),
            $"dragon: at its rightmost it pours (step {dragon.Step} of {dragon.Steps}, {pours} pour)");
        // What can be struck is the tail that is drawn (the owner, 2026-12-13: "The dragon's tail's hitbox is
        // too small"): here, in the pose it is painted in, its circles lie over its picture.
        await Seconds(dragon.TurnSec + 0.1f);
        float covered = TailCoveredShare(dragon);
        Expect(covered >= 0.97f, $"dragon: its hit circles cover {covered:P1} of its tail's picture; a blow on any part of the tail that is drawn must land (97 % or more; a row down its middle covered 82 %)");
        own = dragon.OwnSteps;
        await Seconds(dragon.StepSec * 2f);
        Expect(dragon.Step == dragon.Steps && dragon.OwnSteps == own && dragon.Pouring, "dragon: it stays at its rightmost, pouring");
        Expect(dragon.Liquids != null && dragon.Liquids.DropCount > 0, $"dragon: its lava falls from its jaws as a stream ({dragon.Liquids?.DropCount ?? 0} particles)");

        // Struck back off its rightmost, it stops pouring, and a step later it pours again.
        dragon.Targets[0].TakeHit(blow, east);
        await Ticks(3);
        Expect(dragon.Step == dragon.Steps - 1 && !dragon.Pouring && stops == 1 && !dragon.Liquids.SourceOn(dragon.Source),
            $"dragon: struck off its rightmost it stops pouring (step {dragon.Step}, {stops} stop)");
        await Seconds(dragon.StepSec + 0.2f);
        Expect(dragon.Pouring && pours == 2, $"dragon: one step later it pours again ({pours} pours)");
        GD.Print($"  obstacle dragon        {dragon.Steps} steps of {dragon.StepDeg}°, one every {dragon.StepSec} s · a blow turns it a step away from the striker · " +
                 $"{dragon.RestSec} s of rest at its leftmost, started again by every blow while it lasts · its circles cover {covered:P1} of its tail's picture · it pours at its rightmost ({pours} pours, {stops} stop)");
        world.QueueFree();
        hazards.QueueFree();
        await Ticks(2);
    }

    // ── 9. The tree ──────────────────────────────────────────────────────────────────────

    /// <summary>How much of the tail's picture its hit circles cover, in the pose it is painted in (the tail's
    /// part is drawn with its pivot on the hub, a picture's pixel a world pixel). Read from the picture's own
    /// file: a headless run has no renderer to ask.</summary>
    private static float TailCoveredShare(LavaDragonBehaviour dragon)
    {
        string sprite = null;
        Vector2 pivot = default;
        using (var kind = System.Text.Json.JsonDocument.Parse(FileAccess.GetFileAsString("res://Assets/Objects/KingdomOfHorror/lava_dragon.object.json")))
        {
            foreach (System.Text.Json.JsonElement part in kind.RootElement.GetProperty("parts").EnumerateArray())
            {
                if (part.GetProperty("name").GetString() != "tail") continue;
                System.Text.Json.JsonElement art = part.GetProperty("art");
                sprite = art.GetProperty("sprite").GetString();
                pivot = new Vector2(art.GetProperty("pivot")[0].GetSingle(), art.GetProperty("pivot")[1].GetSingle());
            }
        }
        if (sprite == null) return 0f;
        Image picture = Image.LoadFromFile(ProjectSettings.GlobalizePath(sprite));
        if (picture == null || picture.IsEmpty()) return 0f;
        int seen = 0, inside = 0;
        for (int y = 0; y < picture.GetHeight(); y += 2)
        {
            for (int x = 0; x < picture.GetWidth(); x += 2)
            {
                if (picture.GetPixel(x, y).A < 0.16f) continue;
                seen++;
                Vector2 at = dragon.Hub + new Vector2(x, y) - pivot;
                foreach (DragonTailTarget target in dragon.Targets)
                {
                    if (target.GlobalPosition.DistanceTo(at) > target.HitRadius) continue;
                    inside++;
                    break;
                }
            }
        }
        return seen == 0 ? 0f : (float)inside / seen;
    }

    private async Task ProbeTree()
    {
        Node2D stage = Stage();
        HauntedTree tree = Lay<HauntedTree>(stage, 0f, new ObstacleSpec { Direction = GrowDirection.Left, LengthM = 2f, Speed = GrowthSpeed.Fast }, 1, "tree");
        await Ticks(5);
        Expect(Mathf.Abs(tree.GrownPx - Units.Px(T.Trunk.HeightM)) < 1f && tree.Direction == GrowDirection.Up && Mathf.Abs(tree.ThicknessPx - Units.Px(T.Trunk.WidthM)) < 1f,
            $"tree: tall from the start, {M(tree.GrownPx)} m by {M(tree.ThicknessPx)} m, standing up whatever the map says");
        _open = true;
        await Ticks(2);
        Expect(Mathf.Abs(tree.Hp - T.Body.Hp) < 0.01f, $"tree: {tree.Hp} health; the file says {T.Body.Hp}");
        tree.CutDown();
        int rest = 0;
        while (tree.Stage == HauntedObstacle.Phase.Stump && rest < 60 * 40) { await Ticks(1); rest++; }
        Expect(Mathf.Abs(rest * Tick - T.Body.RestSec) < 0.1f, $"tree: it rests {rest * Tick:0.00} s; the file says {T.Body.RestSec}");
        await Seconds(T.Trunk.RiseSec * 0.5f);
        float half = tree.GrownPx;
        await Seconds(T.Trunk.RiseSec * 0.5f + 0.1f);
        Expect(Mathf.Abs(half - Units.Px(T.Trunk.HeightM * 0.5f)) < Units.Px(0.15f) && tree.Stage == HauntedObstacle.Phase.Standing,
            $"tree: it rises over {T.Trunk.RiseSec} s ({M(half)} m half-way, {tree.Stage} after)");
        GD.Print($"  obstacle tree          {T.Trunk.WidthM} × {T.Trunk.HeightM} m from the start, {T.Body.Hp} HP, rests {rest * Tick:0.00} s, rises over {T.Trunk.RiseSec} s ({M(half)} m half-way)");
        await Strike(stage);
    }
}
