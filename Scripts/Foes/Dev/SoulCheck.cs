namespace Fableland.Foes.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Missions;
using Fableland.Run;

/// <summary>
/// The soul, headless (KingdomOfHorror.gdd §4, §7.1, §12): through a wall and a floor; untouched by a
/// map hazard and held on the map; its wander; the haunt's damage, stun and used-up with no kill
/// credit; no haunt on a fighter who cannot be hurt; its scope at levels 1, 2 and 3; 9 m/s chasing at
/// levels 2 and 8; Last Breath's and Burst's timings and reach, silence and a touch in the swell; then
/// the real arena: spawning by weight in a Kingdom of Horror fight and none elsewhere, a used-up soul
/// owed to its Slaughter wave and a destroyed one counted.
///
///     Godot --headless --path . res://Scenes/Foes/SoulCheck.tscn      # exit 0 = clean
///
/// In a window, <c>-- --shots=/abs/dir</c> stages the real Arena on a Kingdom of Horror map and saves
/// three pictures instead: a soul wandering through a wall, one chasing, one swelling before a burst.
/// </summary>
public partial class SoulCheck : Node2D
{
    private readonly List<string> _problems = new();
    private readonly List<Cue> _cues = new();
    private readonly List<Cue> _starts = new();
    private readonly List<Cue> _stops = new();
    private int _checks;
    private const int SpeedUp = 8;
    private const float FloorY = 1280f;                       // 20 m
    private const string KhMap = "res://Maps/kh_hanging_wood.json";   // a shipped KH map (v0.18.3: the old ones are in Maps/Retired)
    private const string VkMap = "res://Maps/vk_sunset_beach.json";
    private static readonly float StageWidth = Units.Px(80f);
    private static float M(float metres) => Units.Px(metres);
    private static string Mm(float px) => (px / Units.PixelsPerMeter).ToString("0.00");
    private static SoulNumbers Nums => Balance.Load<SoulNumbers>(SoulNumbers.Path);
    /// <summary>A fighter's centre when it stands on the floor.</summary>
    private static float BodyY => FloorY - M(1f);

    private Node2D _stage;
    private ArenaRealmSpaces _spaces;
    private VirtualPad _pad;
    private string _shots;

    public override void _Process(double delta) => _pad?.StepProcess();
    public override void _PhysicsProcess(double delta) => _pad?.StepPhysics();

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
        if (DisplayServer.GetName() == "headless") _shots = null;
        InputDefaults.Ensure();
        CueBus.Raised += OnCue;
        CueBus.LoopStarted += OnStart;
        CueBus.LoopStopped += OnStop;

        if (_shots != null)
        {
            try { await Captures(); }
            catch (Exception e) { _problems.Add("soul shots threw: " + e); }
            Finish("SoulCheck (shots)");
            return;
        }

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        try
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            BuildWorld();
            await Ticks(2);
            await ProbeThroughTerrain();
            await ProbeMapDoesNotTouch();
            await ProbeHeldOnTheMap();
            await ProbeWander();
            await ProbeHaunt();
            await ProbeNoHauntWhenUnhurtable();
            await ProbeScope();
            await ProbeChaseSpeed();
            await ProbeLastBreath();
            await ProbeBurst();
            _spaces.QueueFree();
            await Ticks(2);
            await ProbeArenaKingdomOfHorror();
            await ProbeArenaElsewhere();
        }
        catch (Exception e)
        {
            _problems.Add("soul check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
        }
        Finish("SoulCheck");
    }

    private void Finish(string name)
    {
        CueBus.Raised -= OnCue;
        CueBus.LoopStarted -= OnStart;
        CueBus.LoopStopped -= OnStop;
        foreach (string problem in _problems) GD.Print("FAIL  " + problem);
        GD.Print(_problems.Count == 0 ? $"{name}: OK ({_checks} checks)" : $"{name}: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void OnCue(Cue cue) => _cues.Add(cue);
    private void OnStart(Cue cue) => _starts.Add(cue);
    private void OnStop(Cue cue) => _stops.Add(cue);

    private void ClearLog() { _cues.Clear(); _starts.Clear(); _stops.Clear(); }
    private static int Count(List<Cue> log, string owner, string action) => log.Count(c => c.Owner == owner && c.Action == action);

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

    // ---------------------------------------------------------------- the world

    /// <summary>The battlefield's rectangle (what holds a soul on the map) and nothing else.</summary>
    private void BuildWorld()
    {
        _spaces = new ArenaRealmSpaces { Name = "RealmSpaces" };
        AddChild(_spaces);
        _spaces.Prepare(Array.Empty<string>(), new Rect2(0f, FloorY - M(30f), StageWidth, M(34f)));
    }

    private Node2D Stage()
    {
        _pad = null;
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        Box(stage, new Rect2(0f, FloorY, StageWidth, M(3f)));
        _stage = stage;
        return stage;
    }

    private async Task Strike(Node2D stage)
    {
        _pad = null;
        stage.QueueFree();
        await Ticks(4);
    }

    private static StaticBody2D Box(Node2D parent, Rect2 rect)
    {
        var body = new StaticBody2D { Position = rect.GetCenter(), CollisionLayer = 0, CollisionMask = 0 };
        body.SetCollisionLayerValue(Units.LayerGround, true);
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = rect.Size } });
        body.AddChild(new ColorRect { Position = -rect.Size * 0.5f, Size = rect.Size, Color = new Color(0.32f, 0.3f, 0.36f), MouseFilter = Control.MouseFilterEnum.Ignore });
        parent.AddChild(body);
        return body;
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

    private SoulFoe Soul(Vector2 at, int level, ulong seed = 7)
    {
        var soul = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/SoulFoe.tscn").Instantiate<SoulFoe>();
        soul.Rng = new RandomNumberGenerator { Seed = seed };
        _stage.AddChild(soul);
        soul.GlobalPosition = at;
        soul.Init(level);
        return soul;
    }

    private static bool Alive(GodotObject node) => node != null && GodotObject.IsInstanceValid(node) && !((Node)node).IsQueuedForDeletion();
    private static bool Stunned(CharacterController body) => (body.FeedbackState & FeedbackState.Stunned) != 0;
    private static List<T> All<T>(Node parent) where T : Node =>
        parent.GetChildren().OfType<T>().Where(n => !n.IsQueuedForDeletion()).ToList();

    // ---------------------------------------------------------------- terrain

    /// <summary>A level-2 soul chases a player on the far side of a wall straight through it, and one
    /// inside the floor rises through it; neither haunts the invincible player it reaches.</summary>
    private async Task ProbeThroughTerrain()
    {
        Node2D stage = Stage();
        var wall = new Rect2(M(20f), FloorY - M(10f), M(1f), M(10f));
        Box(stage, wall);
        CharacterController player = Fighter(M(23f), hurtable: false);
        await Ticks(2);
        SoulFoe soul = Soul(new Vector2(M(16f), BodyY), 2);
        bool inWall = false;
        bool passed = await Until(() =>
        {
            if (Alive(soul) && wall.HasPoint(soul.GlobalPosition)) inWall = true;
            return Alive(soul) && soul.GlobalPosition.X > wall.End.X + M(0.5f);
        }, TicksFor(2f));
        Expect(passed && inWall, $"terrain: a chasing soul passes through a wall (inside it: {inWall}, past it: {passed})");

        player.GlobalPosition = new Vector2(M(40f), BodyY);
        SoulFoe under = Soul(new Vector2(M(40f), FloorY + M(2f)), 2);
        Expect(new Rect2(0f, FloorY, StageWidth, M(3f)).HasPoint(under.GlobalPosition), "terrain: premise — the second soul starts inside the floor");
        bool rose = await Until(() => Alive(under) && under.GlobalPosition.Y < FloorY - M(0.5f), TicksFor(1.5f));
        Expect(rose, $"terrain: a soul inside the floor rises through it to the player (y {Mm(under.GlobalPosition.Y - FloorY)} m from the floor's top)");
        await Ticks(TicksFor(0.5f));
        Expect(Alive(soul) && Alive(under) && !soul.IsUsedUp && !under.IsUsedUp,
            "terrain: an invincible player the souls reach is not haunted, and does not use them up");
        await Strike(stage);
    }

    /// <summary>A fire hazard sets a crab on fire; the soul inside the same hazard feels nothing.</summary>
    private async Task ProbeMapDoesNotTouch()
    {
        Node2D stage = Stage();
        Fighter(M(70f), hurtable: false);
        var at = new Vector2(M(10f), BodyY);
        var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = 3 };
        stage.AddChild(crab);
        crab.GlobalPosition = new Vector2(M(10f), FloorY - M(0.7f));
        crab.Init(1);
        SoulFoe soul = Soul(at, 1);
        var fire = ResourceLoader.Load<PackedScene>("res://Scenes/FireHazard.tscn").Instantiate<Hazard>();
        fire.BoxSize = new Vector2(M(12f), M(6f));
        stage.AddChild(fire);
        fire.GlobalPosition = new Vector2(M(10f), FloorY - M(3f));
        float hp = soul.CurrentHp;
        await Ticks(TicksFor(1.5f));
        bool crabBurns = Alive(crab) && (crab.FeedbackState & (FeedbackState.OnFire | FeedbackState.Burning)) != 0;
        Expect(crabBurns, "map: premise — the fire hazard sets the crab beside the soul on fire");
        Expect(Alive(soul) && Mathf.IsEqualApprox(soul.CurrentHp, hp) && (soul.FeedbackState & FeedbackState.OnFire) == 0,
            $"map: a hazard does not touch the soul (HP {hp} → {(Alive(soul) ? soul.CurrentHp : -1)})");
        await Strike(stage);
    }

    /// <summary>Shoved hard at the map's edge, a soul stops there with its whole body on the map.</summary>
    private async Task ProbeHeldOnTheMap()
    {
        Node2D stage = Stage();
        Fighter(M(70f), hurtable: false);
        SoulFoe soul = Soul(new Vector2(M(3f), BodyY), 1);
        await Ticks(2);
        soul.AddImpulse(new Vector2(-M(60f), -M(60f)));
        Rect2 bounds = _spaces.MainBounds;
        float r = soul.HitRadius;
        bool outside = false;
        for (int i = 0; i < TicksFor(1f); i++)
        {
            await Ticks(1);
            Vector2 p = soul.GlobalPosition;
            if (p.X < bounds.Position.X + r - 0.5f || p.Y < bounds.Position.Y + r - 0.5f) outside = true;
        }
        Expect(!outside && Alive(soul), $"map: a soul shoved at the corner stays on the map, body and all (at {Mm(soul.GlobalPosition.X)}, {Mm(soul.GlobalPosition.Y - FloorY)} m)");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- wander

    /// <summary>Level 2 with nobody in sight: every point within reach of its haunt, a new one every
    /// 2–4 s, flown at its level's speed (4.5 × 1.2).</summary>
    private async Task ProbeWander()
    {
        Node2D stage = Stage();
        Fighter(M(75f), hurtable: false);
        Vector2 home = new(M(20f), BodyY - M(4f));
        SoulFoe soul = Soul(home, 2, seed: 11);
        await Ticks(2);
        Expect(soul.Haunt == home, "wander: its haunt is where it was spawned");
        var changes = new List<float>();
        Vector2 last = soul.WanderTarget;
        float clock = 0f, lastChange = -1f, farthest = 0f, fastest = 0f;
        Vector2 before = soul.GlobalPosition;
        for (int i = 0; i < TicksFor(12f); i++)
        {
            await Ticks(1);
            clock += Tick;
            fastest = Mathf.Max(fastest, soul.GlobalPosition.DistanceTo(before) / Tick);
            before = soul.GlobalPosition;
            farthest = Mathf.Max(farthest, soul.WanderTarget.DistanceTo(home));
            if (soul.WanderTarget != last)
            {
                if (lastChange >= 0f) changes.Add(clock - lastChange);   // between two changes seen
                lastChange = clock;
                last = soul.WanderTarget;
            }
        }
        float reach = M(Nums.Wander.RadiusM);
        Expect(farthest <= reach + 0.5f, $"wander: every point is within {Nums.Wander.RadiusM} m of its haunt (farthest {Mm(farthest)} m)");
        Expect(changes.Count >= 2 && changes.All(s => s >= Nums.Wander.MinSec - Tick * 1.5f && s <= Nums.Wander.MaxSec + Tick * 1.5f),
            $"wander: a new point every {Nums.Wander.MinSec}–{Nums.Wander.MaxSec} s ({string.Join(", ", changes.Select(s => s.ToString("0.00")))})");
        float expected = M(Balance.Section<FoeBodyNumbers>(SoulNumbers.Path, "body").MoveSpeedMps * FoeStats.ForLevel(2).SpdMult);
        Expect(Mathf.Abs(fastest - expected) <= expected * 0.01f, $"wander: it drifts at its level's speed, {Mm(expected)} m/s (fastest {Mm(fastest)} m/s)");
        Expect(!soul.Aggroed && Alive(soul), "wander: nobody in sight, it never chases");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- haunt

    /// <summary>A level-1 soul touching a hurtable player: its ATK, the 1 s stun through her own intake,
    /// used up — a "haunt", no "death", no credit for her ring beyond the hit she took; at level 4, no
    /// Last Breath either.</summary>
    private async Task ProbeHaunt()
    {
        foreach (int level in new[] { 1, 4 })
        {
            Node2D stage = Stage();
            CharacterController player = Fighter(M(10f), hurtable: true);
            await Ticks(4);
            float hp = player.CurrentHP, ult = player.UltCharge;
            ClearLog();
            SoulFoe soul = Soul(new Vector2(M(11f), BodyY), level);
            bool usedUp = await Until(() => soul.IsUsedUp, 6);
            float dealt = hp - player.CurrentHP;
            float expected = Balance.Section<FoeBodyNumbers>(SoulNumbers.Path, "body").Damage * FoeStats.ForLevel(level).AtkMult;
            Expect(usedUp, $"haunt (level {level}): a soul touching a hurtable player is used up");
            Expect(Mathf.Abs(dealt - expected) < 0.01f, $"haunt (level {level}): it deals its ATK, {expected} (dealt {dealt})");
            Expect(Mathf.Abs(player.UltCharge - ult - dealt * player.UltChargeReceivedRate) < 1f,
                $"haunt (level {level}): her ring fills for the hit she took and nothing more (+{player.UltCharge - ult}, the hit's share {dealt * player.UltChargeReceivedRate})");
            Expect(Count(_cues, "soul", "haunt") == 1 && Count(_cues, "soul", "death") == 0,
                $"haunt (level {level}): one 'haunt', no 'death' — it is no kill ({Count(_cues, "soul", "haunt")} / {Count(_cues, "soul", "death")})");
            Expect(Stunned(player), $"haunt (level {level}): the player is stunned");
            // A fighter's stun counts down in _Process (KNOWLEDGE v0.15.16): time it in process frames.
            float stunned = 0f, frame = 0f;
            while (Stunned(player) && stunned < 3f)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                float delta = (float)GetProcessDeltaTime();
                stunned += delta;
                frame = Mathf.Max(frame, delta);
            }
            Expect(Mathf.Abs(stunned - Nums.Haunt.StunSec) <= 2f * frame + Tick, $"haunt (level {level}): the stun lasts {Nums.Haunt.StunSec} s ({stunned:0.000} s, frames up to {frame:0.000} s)");
            Expect(!Alive(soul), $"haunt (level {level}): the soul is gone");
            Expect(All<SoulBlast>(stage).Count == 0, $"haunt (level {level}): a used-up soul leaves no Last Breath");
            await Strike(stage);
        }
    }

    /// <summary>An invincible player is not haunted and the soul is not spent; hurtable again, she is.</summary>
    private async Task ProbeNoHauntWhenUnhurtable()
    {
        Node2D stage = Stage();
        CharacterController player = Fighter(M(10f), hurtable: false);
        await Ticks(4);
        float hp = player.CurrentHP;
        SoulFoe soul = Soul(new Vector2(M(10.6f), BodyY), 1);
        await Ticks(TicksFor(1f));
        Expect(Alive(soul) && !soul.IsUsedUp && Mathf.IsEqualApprox(player.CurrentHP, hp),
            "unhurtable: an invincible player is not haunted, and the soul is not used up");
        player.GlobalPosition = soul.GlobalPosition;
        player.Invincible = false;
        bool usedUp = await Until(() => soul.IsUsedUp, 6);
        Expect(usedUp && player.CurrentHP < hp, "unhurtable: hurtable again, she is haunted at once");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- scope

    /// <summary>Its first look (the tick it appears): level 1 never; level 2 within 8 m, not at 8.5 m;
    /// level 3 within 12 m, not at 12.5 m.</summary>
    private async Task ProbeScope()
    {
        var cases = new (int Level, float Metres, bool Sees)[]
        {
            (2, Nums.Sight.RangeM - 0.5f, true), (2, Nums.Sight.RangeM + 0.5f, false),
            (3, Nums.Sight.Improved.RangeM - 0.5f, true), (3, Nums.Sight.Improved.RangeM + 0.5f, false),
        };
        foreach ((int level, float metres, bool sees) in cases)
        {
            Node2D stage = Stage();
            Fighter(M(10f) + M(metres), hurtable: false);
            await Ticks(2);
            SoulFoe soul = Soul(new Vector2(M(10f), BodyY), level);
            await Ticks(2);
            Expect(soul.Aggroed == sees, $"scope: at level {level} a player {metres} m away is {(sees ? "seen" : "not seen")} (aggro {soul.Aggroed})");
            await Strike(stage);
        }

        // Level 1: no aggro at all, the player 3 m away for 3 s (and hit once).
        {
            Node2D stage = Stage();
            Fighter(M(13f), hurtable: false);
            await Ticks(2);
            SoulFoe soul = Soul(new Vector2(M(10f), BodyY), 1);
            bool ever = false;
            for (int i = 0; i < TicksFor(3f); i++)
            {
                await Ticks(1);
                if (i == 30 && Alive(soul)) soul.TakeHit(new HitInfo(1f), soul.GlobalPosition);
                ever |= Alive(soul) && soul.Aggroed;
            }
            Expect(!ever, "scope: a level-1 soul never chases, the player 3 m away and striking it");
            await Strike(stage);
        }
    }

    /// <summary>Chasing is 9 m/s at level 2 and at level 8 (whose wander alone is doubled).</summary>
    private async Task ProbeChaseSpeed()
    {
        foreach (int level in new[] { 2, 8 })
        {
            Node2D stage = Stage();
            Fighter(M(17f), hurtable: false);
            await Ticks(2);
            SoulFoe soul = Soul(new Vector2(M(10f), BodyY), level);
            await Ticks(6);
            Vector2 a = soul.GlobalPosition;
            int n = 20;
            await Ticks(n);
            float speed = soul.GlobalPosition.DistanceTo(a) / (n * Tick);
            float expected = M(Nums.Chase.SpeedMps);
            Expect(soul.Aggroed && Mathf.Abs(speed - expected) <= expected * 0.005f,
                $"chase: at level {level} it flies at {Nums.Chase.SpeedMps} m/s ({Mm(speed)} m/s, aggro {soul.Aggroed})");
            await Strike(stage);
        }
    }

    // ---------------------------------------------------------------- Last Breath

    /// <summary>Killed at level 4: a swell where it died, the blast after 0.5 s, 30 × ATK and the stun to a
    /// player whose body it reaches, nothing to one just past; a kill ("death"). Silenced, the same.
    /// At level 3, no Last Breath.</summary>
    private async Task ProbeLastBreath()
    {
        float reach = M(Nums.Blast.RadiusM);
        foreach ((int level, float past, bool silenced) in new[] { (4, -0.1f, false), (4, 0.1f, false), (5, -0.1f, true), (3, -0.1f, false) })
        {
            Node2D stage = Stage();
            CharacterController player = Fighter(M(30f), hurtable: true);
            await Ticks(4);
            SoulFoe soul = Soul(new Vector2(M(10f), BodyY), level);
            if (silenced) soul.SetSilenced("check", true);
            await Ticks(1);
            Vector2 died = soul.GlobalPosition;
            player.GlobalPosition = died + new Vector2(reach + player.HitRadius + M(past), 0f);
            float hp = player.CurrentHP;
            ClearLog();
            soul.TakeHit(new HitInfo(99999f), died);
            await Ticks(1);
            List<SoulBlast> blasts = All<SoulBlast>(stage);
            bool has = FoeStats.HasSkill1(level);
            string what = $"last breath (level {level}{(silenced ? ", silenced" : "")}, {(past < 0f ? "inside" : "just past")} its reach)";
            Expect(Count(_cues, "soul", "death") == 1, $"{what}: the kill raises one 'death'");
            Expect(blasts.Count == (has ? 1 : 0), $"{what}: {(has ? "one" : "no")} swelling soul is left ({blasts.Count})");
            if (!has) { await Strike(stage); continue; }
            Expect(blasts[0].GlobalPosition.DistanceTo(died) < 0.5f, $"{what}: it swells where it died");
            int ticks = 1;   // the tick after the kill
            while (Alive(blasts[0]) && ticks < TicksFor(1.5f)) { await Ticks(1); ticks++; }
            bool burst = !Alive(blasts[0]);
            float at = ticks * Tick;
            Expect(burst && Mathf.Abs(at - Nums.Skill1.SwellSec) <= Tick * 2.5f, $"{what}: it bursts {Nums.Skill1.SwellSec} s after it died ({at:0.000} s)");
            float dealt = hp - player.CurrentHP;
            float expected = Nums.Blast.Damage * FoeStats.ForLevel(level).AtkMult;
            if (past < 0f)
            {
                Expect(Mathf.Abs(dealt - expected) < 0.01f && Stunned(player), $"{what}: the blast deals {expected} and stuns (dealt {dealt}, stunned {Stunned(player)})");
                Expect(Count(_cues, "soul", "s1.breath") == 1, $"{what}: one 's1.breath'");
            }
            else Expect(dealt == 0f, $"{what}: a body just past the blast takes nothing (dealt {dealt})");
            await Strike(stage);
        }
    }

    // ---------------------------------------------------------------- Burst

    /// <summary>Level 6 chasing: it stops within 1.5 m of her, swells red 0.5 s, the blast (30 × 2) and it
    /// is used up — no "death". A touch during the swell is a plain haunt; silenced, it only haunts.</summary>
    private async Task ProbeBurst()
    {
        // 1. The burst.
        {
            Node2D stage = Stage();
            CharacterController player = Fighter(M(15f), hurtable: true);
            await Ticks(4);
            ClearLog();
            SoulFoe soul = Soul(new Vector2(M(10f), BodyY), 6);
            bool swelled = await Until(() => soul.Swelling, TicksFor(2f));
            float gap = soul.GlobalPosition.DistanceTo(player.GlobalPosition) - soul.HitRadius - player.HitRadius;
            float trigger = M(Nums.Skill2.TriggerGapM);
            Expect(swelled && gap <= trigger + 0.01f && gap >= trigger - M(Nums.Chase.SpeedMps) * Tick - 0.01f,
                $"burst: chasing, it stops to swell {Nums.Skill2.TriggerGapM} m from her body (gap {Mm(gap)} m)");
            Expect(Count(_starts, "soul", "telegraph") == 1 && Count(_cues, "soul", "swell") == 1,
                "burst: the swell raises the foes' telegraph, and one 'swell' to its blast's reach");
            float hp = player.CurrentHP;
            Vector2 held = soul.GlobalPosition;
            int ticks = 0;   // the tick its swell began
            bool still = true;
            while (!soul.IsUsedUp && ticks < TicksFor(1.5f))
            {
                await Ticks(1);
                ticks++;
                if (Alive(soul) && soul.Swelling && soul.GlobalPosition.DistanceTo(held) > 0.5f) still = false;
            }
            bool gone = soul.IsUsedUp;
            float dealt = hp - player.CurrentHP;
            float expected = Nums.Blast.Damage * FoeStats.ForLevel(6).AtkMult;
            Expect(still, "burst: it holds still while it swells");
            Expect(gone && Mathf.Abs(ticks * Tick - Nums.Skill2.SwellSec) <= Tick * 2.5f,
                $"burst: it bursts {Nums.Skill2.SwellSec} s after it began to swell ({ticks * Tick:0.000} s)");
            Expect(Mathf.Abs(dealt - expected) < 0.01f && Stunned(player), $"burst: the blast deals {expected} and stuns (dealt {dealt})");
            Expect(Count(_cues, "soul", "s2.burst") == 1 && Count(_cues, "soul", "death") == 0 && Count(_stops, "soul", "telegraph") == 1,
                "burst: one 's2.burst', the telegraph stopped once, no 'death' — used up, not a kill");
            await Strike(stage);
        }

        // 2. A touch during the swell is a plain haunt.
        {
            Node2D stage = Stage();
            CharacterController player = Fighter(M(15f), hurtable: true);
            await Ticks(4);
            ClearLog();
            SoulFoe soul = Soul(new Vector2(M(10f), BodyY), 6);
            bool swelled = await Until(() => soul.Swelling, TicksFor(2f));
            float hp = player.CurrentHP;
            player.GlobalPosition = soul.GlobalPosition + new Vector2(M(0.5f), 0f);
            bool usedUp = await Until(() => soul.IsUsedUp, 4);
            float dealt = hp - player.CurrentHP;
            float expected = Balance.Section<FoeBodyNumbers>(SoulNumbers.Path, "body").Damage * FoeStats.ForLevel(6).AtkMult;
            Expect(swelled && usedUp && Mathf.Abs(dealt - expected) < 0.01f && Count(_cues, "soul", "s2.burst") == 0 && Count(_cues, "soul", "haunt") == 1,
                $"burst: touched while it swells, it haunts instead (dealt {dealt}, the haunt's {expected})");
            await Strike(stage);
        }

        // 3. Silenced, it never swells: it reaches her and haunts.
        {
            Node2D stage = Stage();
            CharacterController player = Fighter(M(15f), hurtable: true);
            await Ticks(4);
            ClearLog();
            SoulFoe soul = Soul(new Vector2(M(10f), BodyY), 6);
            soul.SetSilenced("check", true);
            bool swelled = false;
            bool usedUp = await Until(() => { swelled |= Alive(soul) && soul.Swelling; return soul.IsUsedUp; }, TicksFor(2f));
            Expect(usedUp && !swelled && Count(_cues, "soul", "haunt") == 1, "burst: silence stops Burst, not the haunt");
            await Strike(stage);
        }
    }

    // ---------------------------------------------------------------- the arena

    private async Task<GameManager> Arena(string map, MissionType mission)
    {
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = mission;
        arena.DebugNodeLevel = 1;
        arena.DebugFoeLevel = 1;
        arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(map);
        arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(arena);
        await Until(() => arena.Spawner != null && arena.Spawner.SpawnGateOpen, TicksFor(3f));
        await Ticks(2);
        CharacterController.LocalPlayer?.SetInvincible("check", true);
        return arena;
    }

    private static List<BaseFoe> LiveFoes(GameManager arena) =>
        arena.GetTree().GetNodesInGroup("foe").OfType<BaseFoe>().Where(f => !f.IsQueuedForDeletion()).ToList();

    /// <summary>A Kingdom of Horror Slaughter: the mix is crab 50, soul 50, seagull 0, every soul's haunt is
    /// where it appeared; a soul used up on the player is owed to the wave; a wave with a destroyed soul
    /// in it clears.</summary>
    private async Task ProbeArenaKingdomOfHorror()
    {
        GameManager arena = await Arena(KhMap, MissionType.Slaughter);
        FoeSpawner spawner = arena.Spawner;
        Expect(spawner.CrabWeight == 50 && spawner.SeagullWeight == 0 && spawner.SoulWeight == 50,
            $"arena (KH): its maps name no soul weight, so the world's mix applies — crab 50, seagull 0, soul 50 ({spawner.CrabWeight}/{spawner.SeagullWeight}/{spawner.SoulWeight})");

        var made = new List<(BaseFoe Foe, Vector2 At)>();
        for (int i = 0; i < 60; i++)
        {
            BaseFoe foe = spawner.SpawnOne(1);
            if (foe != null) made.Add((foe, foe.GlobalPosition));
        }
        await Ticks(2);
        int souls = made.Count(m => m.Foe is SoulFoe), crabs = made.Count(m => m.Foe is CrabFoe), gulls = made.Count(m => m.Foe is SeagullFoe);
        Expect(made.Count == 60 && gulls == 0 && souls >= 18 && crabs >= 18, $"arena (KH): sixty spawns by weight — {souls} souls, {crabs} crabs, {gulls} gulls");
        Expect(made.Where(m => m.Foe is SoulFoe s && Alive(s)).All(m => ((SoulFoe)m.Foe).Haunt == m.At),
            "arena (KH): a soul's haunt is the marker it appeared at");
        foreach ((BaseFoe foe, _) in made) if (Alive(foe)) foe.QueueFree();
        await Ticks(3);

        string waveOne = arena.CurrentMission?.ProgressText ?? "";
        Expect(waveOne.StartsWith("Wave 1/"), $"arena (KH): premise — the Slaughter's first wave is up ('{waveOne}')");

        // A used-up soul is no kill: the wave is owed one more foe.
        SoulFoe spent = LiveFoes(arena).OfType<SoulFoe>().FirstOrDefault() ?? spawner.SpawnSoul(1);
        await Ticks(1);
        int before = LiveFoes(arena).Count;
        CharacterController player = CharacterController.LocalPlayer;
        player.SetInvincible("check", false);
        player.GlobalPosition = spent.GlobalPosition;
        bool usedUp = await Until(() => spent.IsUsedUp, 10);
        player.SetInvincible("check", true);
        // The mission ticks in _Process: wait in frames for the owed foe, never a count of physics ticks.
        bool owed = await Until(() => !Alive(spent) && LiveFoes(arena).Count >= before, 240);
        int after = LiveFoes(arena).Count;
        Expect(usedUp && owed && (arena.CurrentMission?.ProgressText ?? "") == waveOne,
            $"arena (KH): a soul used up on the player is owed to its wave — {before} foes before, {after} after, '{arena.CurrentMission?.ProgressText}'");

        // A destroyed soul counts: kill the whole wave, a soul among it, and the next wave comes.
        if (!LiveFoes(arena).Any(f => f is SoulFoe)) spawner.SpawnSoul(1);
        await Ticks(1);
        List<BaseFoe> wave = LiveFoes(arena);
        bool withSoul = wave.Any(f => f is SoulFoe);
        foreach (BaseFoe foe in wave) foe.TakeHit(new HitInfo(99999f), foe.GlobalPosition);
        bool next = await Until(() => (arena.CurrentMission?.ProgressText ?? "") is string t && (t.StartsWith("Wave 2/") || t.StartsWith("All waves cleared")), 240);
        Expect(withSoul && next, $"arena (KH): a wave whose souls are destroyed is cleared ('{arena.CurrentMission?.ProgressText}', a soul in it: {withSoul})");

        arena.QueueFree();
        await Ticks(4);
    }

    /// <summary>The Vanilla Kingdom keeps its map's own mix, and no soul is ever spawned there.</summary>
    private async Task ProbeArenaElsewhere()
    {
        GameManager arena = await Arena(VkMap, MissionType.Collection);
        FoeSpawner spawner = arena.Spawner;
        spawner.Enabled = false;
        Expect(spawner.SoulWeight == 0 && spawner.CrabWeight == 60 && spawner.SeagullWeight == 40,
            $"arena (VK): the map's own mix, no souls ({spawner.CrabWeight}/{spawner.SeagullWeight}/{spawner.SoulWeight})");
        int souls = 0;
        for (int i = 0; i < 40; i++)
        {
            BaseFoe foe = spawner.SpawnOne(1);
            if (foe is SoulFoe) souls++;
            foe?.QueueFree();
        }
        Expect(souls == 0, $"arena (VK): forty spawns, no soul ({souls})");
        arena.QueueFree();
        await Ticks(4);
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

    /// <summary>The real arena on a Kingdom of Horror map, nothing spawning: a level-1 soul drifting
    /// through the nearest wall, a level-2 one chasing her, a level-6 one swelling before its burst.</summary>
    private async Task Captures()
    {
        Directory.CreateDirectory(_shots);
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Collection;
        arena.DebugNodeLevel = 1;
        arena.DebugCombatMapPath = ProjectSettings.GlobalizePath("res://Maps/horror_pumpkings_castle.json");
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
        // Twice as close as the game's view, so a 1 m soul reads in a picture.
        if (player.GetNodeOrNull<Camera2D>("Camera2D") is Camera2D eye) eye.Zoom = Units.ViewZoomVector * 2f;
        _stage = arena.Entities;
        Vector2 her = player.GlobalPosition;

        // 1. Through a wall: the nearest solid face level with her (she steps up to it), the soul half inside it.
        Vector2? face = FindWall(her);
        Vector2 wall = face ?? her + new Vector2(M(4f), M(1f));      // none: half sunk in the floor beside her
        if (face is Vector2 found)
        {
            float side = Mathf.Sign(found.X - her.X);
            player.GlobalPosition = new Vector2(found.X - side * M(4f), her.Y);
            await Frames(40);                                            // the camera follows her there
            her = player.GlobalPosition;
        }
        SoulFoe drifting = Soul(wall, 1, seed: 5);
        await Frames(30);
        drifting.GlobalPosition = wall;
        await Frames(2);
        await Shot("soul_through_wall");
        drifting.QueueFree();

        // 2. Chasing: a level-2 soul from 6 m, caught halfway.
        SoulFoe chaser = Soul(her + new Vector2(-M(6f), -M(2f)), 2, seed: 9);
        await Until(() => chaser.Aggroed, 120);
        await Frames(12);
        await Shot("soul_chasing");
        chaser.QueueFree();

        // 3. Swelling: a level-6 soul, caught in the middle of its swell.
        player.SetInvincible("check", false);
        SoulFoe burster = Soul(her + new Vector2(M(5f), -M(1f)), 6, seed: 13);
        await Until(() => burster.Swelling, 240);
        await Until(() => !Alive(burster) || burster.SwellLeft <= Nums.Skill2.SwellSec * 0.55f, 120);   // its ring still closing
        await Shot("soul_swelling");
        await Frames(30);
        arena.QueueFree();
        await Frames(4);
    }

    /// <summary>The nearest point of solid ground level with <paramref name="from"/>, left or right, within 60 m.</summary>
    private Vector2? FindWall(Vector2 from)
    {
        PhysicsDirectSpaceState2D space = GetWorld2D().DirectSpaceState;
        var query = new PhysicsPointQueryParameters2D { CollisionMask = 1u << (Units.LayerGround - 1), CollideWithBodies = true, CollideWithAreas = false };
        for (float m = 2f; m <= 60f; m += 0.25f)
        {
            foreach (float side in new[] { 1f, -1f })
            {
                query.Position = from + new Vector2(side * M(m), 0f);
                if (space.IntersectPoint(query, 1).Count > 0) return query.Position;
            }
        }
        return null;
    }
}
