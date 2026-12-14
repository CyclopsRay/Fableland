namespace Fableland.Bosses.Dev;

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Missions;
using Fableland.Run;
using Fableland.Map;

/// <summary>
/// BOSS Pomegraknight (FOES.gdd §8.3b): the rule every realm boss follows, read through her file; each
/// of her rules given the one situation it is for, on a stage of plain colliders (she closes on a player
/// and cuts only after her tell; Blush and the Fire Tornado, which she keeps on the player; her seeds at a
/// player out of reach; up onto a ledge and down through one; the Grenade); and the fight through the
/// real Arena on each map the Vanilla Kingdom's 4-1 is dealt, to the recruit.
/// </summary>
public partial class BossFightCheck
{
    private async Task ProbeBossPomegraknight()
    {
        await HerNumbers();
        await HerChaseAndTell();
        await HerBlushAndTornado();
        await HerSeeds();
        await HerSeedsWaitForReach();
        await HerLedges();
        await HerGrenade();
        await HerFights();
    }

    /// <summary>BOSS Pomegraknight at foe level 1. Every skill a probe does not name waits — Blush and E
    /// are put a minute away — and her ring neither fills nor is full, so one rule is seen at a time.</summary>
    private static BossPomegraknight StagePome(Node2D stage, Vector2 at, bool blush = false, bool seeds = false)
    {
        var boss = (BossPomegraknight)StageBoss(stage, BossTable.Pomegraknight, at);
        boss.LoadCooldownsFromState(new ProtagonistState("probe")
        {
            ShiftCdRemaining = blush ? 0f : 60f,
            ESkillCdRemaining = seeds ? 0f : 60f,
        });
        boss.UltChargePerSecond = 0f;
        boss.UltChargeDealtRate = 0f;
        boss.UltChargeReceivedRate = 0f;
        return boss;
    }

    // ---------------------------------------------------------------- her numbers

    private async Task HerNumbers()
    {
        BossDef def = BossTable.Pomegraknight;
        Expect(BossTable.HomeBossOf("VK") == def && BossTable.ForWorld("VK") == def,
            $"her numbers: the Vanilla Kingdom's 4-1 must field BOSS Pomegraknight (it fields '{BossTable.ForWorld("VK")?.Id}')");
        WorldDef bossless = WorldDef.Pool.Find(world => BossTable.HomeBossOf(world.Abbr) == null);
        Expect(bossless == null || BossTable.ForWorld(bossless.Abbr) == BossTable.StandIn,
            $"her numbers: a realm whose hero has no boss yet keeps the stand-in ({bossless?.Abbr} fields '{(bossless == null ? "" : BossTable.ForWorld(bossless.Abbr)?.Id)}')");

        Node2D stage = BuildStage(0f, 6000f * Dp);
        BossPomegraknight boss = StagePome(stage, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        await Ticks(5);
        var hero = Balance.Load<PomegraknightNumbers>(PomegraknightNumbers.Path);
        FoeStats.LevelStats level = FoeStats.ForLevel(1);
        Expect(Mathf.IsEqualApprox(def.BaseHp, hero.Body.Hp * 3f),
            $"her numbers: a realm boss has three times its hero's HP ({def.BaseHp:0} for her {hero.Body.Hp:0})");
        Expect(Mathf.IsEqualApprox(boss.MaxHP, def.BaseHp * level.HpMult) && Mathf.IsEqualApprox(boss.CurrentHP, boss.MaxHP),
            $"her numbers: at foe level 1 she has {boss.CurrentHP:0}/{boss.MaxHP:0} HP; her row gives {def.BaseHp * level.HpMult:0}");
        Expect(Mathf.IsEqualApprox(boss.DamageDealtScale, def.DamageScale * level.AtkMult),
            $"her numbers: she deals ×{boss.DamageDealtScale:0.00}; her row gives ×{def.DamageScale * level.AtkMult:0.00}");
        Expect(Mathf.IsEqualApprox(BossPomegraknight.BossBlushCooldownSeconds, 7f) && Mathf.IsEqualApprox(boss.ShiftCooldown.Max, 7f),
            $"her notch: Blush comes back every 7 s (her file says {BossPomegraknight.BossBlushCooldownSeconds}, her body {boss.ShiftCooldown.Max})");
        Expect(Mathf.IsEqualApprox(boss.ESkillCooldown.Max, hero.Skill2.CooldownSec),
            $"her numbers: everything but her notch is the hero's — E every {boss.ESkillCooldown.Max} s, the hero's {hero.Skill2.CooldownSec} s");
        Expect(def.Ammo.Capacity == hero.Magazine.Capacity && Mathf.IsEqualApprox(def.Ammo.ReloadDelaySec, hero.Magazine.ReloadDelaySec),
            $"her numbers: her magazine is the hero's ({def.Ammo.Capacity} on {def.Ammo.ReloadDelaySec} s, the hero's {hero.Magazine.Capacity} on {hero.Magazine.ReloadDelaySec} s)");
        Expect(Mathf.IsEqualApprox(boss.MoveSpeed, Units.Px(hero.Body.MoveSpeedMps)),
            $"her numbers: her speed is the hero's ({M(boss.MoveSpeed)} m/s, the hero's {hero.Body.MoveSpeedMps} m/s)");
        Expect(Rule(boss, "slash") != null && Rule(boss, "chase") != null && Rule(boss, "tornado") != null,
            "her numbers: her brain must carry the rules her GDD names (slash, chase, tornado …)");
        GD.Print($"  boss     pomegraknight  {boss.MaxHP:0} HP at foe level 1 (three times her {hero.Body.Hp:0}) · ×{boss.DamageDealtScale:0.00} damage · Blush every {boss.ShiftCooldown.Max:0} s (the hero's {hero.Skill1.CooldownSec:0}) · the hero's magazine and {hero.Body.MoveSpeedMps:0} m/s");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- chase, tell, slash

    /// <summary>A player 12 m off on the flat: she runs them down, stops, faces them and waits her tell
    /// before the first cut — never on the decision she first sees them in her cone — and the combo
    /// hurts them.</summary>
    private async Task HerChaseAndTell()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(12f));
        BossPomegraknight boss = StagePome(stage, at);
        float hp = player.CurrentHP;
        var swings = new List<int>();
        int tick = 0, reached = -1;
        float speedAtCut = -1f, clockAtCut = -1f;
        double framesAtCut = -1;
        var watch = new TellWatch();
        void Heard(Cue cue)
        {
            if (!ReferenceEquals(cue.Source, boss) || cue.Action != "ba.swing") return;
            if (swings.Count == 0)
            {
                speedAtCut = Mathf.Abs(boss.Velocity.X);
                clockAtCut = boss.TellProgress;
                framesAtCut = _frameSeconds;
            }
            swings.Add(tick);
        }
        CueBus.Raised += Heard;
        try
        {
            for (; tick < 60 * 8 && (swings.Count < 3 || tick < swings[0] + 120); tick++)
            {
                await Ticks(1);
                if (reached < 0 && boss.GlobalPosition.DistanceTo(player.GlobalPosition) - player.HitRadius <= boss.SlashRange) reached = tick;
                if (swings.Count == 0) watch.Sample(boss.TellProgress, tick, _frameSeconds);
            }
        }
        finally
        {
            CueBus.Raised -= Heard;
        }
        int seen = watch.Seen;
        Expect(reached >= 0 && reached < 60 * 3, $"her rules: a player 12 m off on the flat was not in her reach within 3 s (reached at {reached * Tick:0.0} s)");
        Expect(swings.Count >= 1, "her rules: with a player in her reach she never cut");
        if (swings.Count >= 1 && seen >= 0)
        {
            ExpectTell("her rules", "cut", BossPomegraknight.TellSeconds, watch, clockAtCut, framesAtCut);
            Expect(speedAtCut >= 0f && speedAtCut < Units.Px(2f),
                $"her rules: she must stand to cut (moving {M(speedAtCut)} m/s at her first swing)");
        }
        Expect(swings.Count >= 3, $"her rules: one combo is three swings; she swung {swings.Count} time(s)");
        Expect(player.CurrentHP < hp, "her rules: her combo did not hurt a player standing in it");
        var gaps = new List<string>();
        for (int i = 1; i < swings.Count; i++) gaps.Add(((swings[i] - swings[i - 1]) * Tick).ToString("0.00"));
        GD.Print($"  boss     her tell       reaches a player 12 m off in {reached * Tick:0.0} s · first cut {(swings.Count > 0 && seen >= 0 ? (swings[0] - seen) * Tick : -1f):0.00} s after she sees them in her cone (her tell clock {clockAtCut:0.00} s, the decision before {watch.BeforeStrike(clockAtCut):0.00} s), standing · swings {swings.Count}, gaps {string.Join(" / ", gaps)} s · cost the player {hp - player.CurrentHP:0} HP");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- Blush and the Fire Tornado

    /// <summary>A player 5 m off with Blush ready: she bursts into flame and spins at once; the spin's
    /// ticks hurt the player; set down 5 m away mid-spin, she walks back onto them; Blush is 7 s away.</summary>
    private async Task HerBlushAndTornado()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(5f));
        BossPomegraknight boss = StagePome(stage, at, blush: true);
        int tick = 0, blushed = -1, spun = -1;
        float cooldown = -1f;
        var hits = new List<HitCue>();
        void Heard(Cue cue)
        {
            if (!ReferenceEquals(cue.Source, boss) || cue.Action != "s1.cast" || blushed >= 0) return;
            blushed = tick;
            // Read as she casts: her timers run down later in the same frame (Pomegraknight._Process), so a read on
            // the next tick is a frame short, and a cooldown added to a count of ticks read 6.88 s when a frame held
            // eight ticks (v0.22.14).
            cooldown = boss.ShiftCooldown.Remaining;
        }
        void Landed(HitCue hit)
        {
            if (ReferenceEquals(hit.Attacker, boss) && ReferenceEquals(hit.Victim, player) && hit.AttackAction == "s1.tornado") hits.Add(hit);
        }
        CueBus.Raised += Heard;
        CueBus.HitLanded += Landed;
        float across = float.MaxValue;
        bool spinningWhenBack = false;
        try
        {
            for (; tick < 60 * 3 && spun < 0; tick++)
            {
                await Ticks(1);
                if (boss.TornadoSpinning) spun = tick;
            }
            if (spun >= 0)
            {
                // Set the player down 5 m from her, on her other side: out of the box (4 m either side).
                float side = player.GlobalPosition.X < boss.GlobalPosition.X ? 1f : -1f;
                player.GlobalPosition = new Vector2(boss.GlobalPosition.X + side * Units.Px(5f), player.GlobalPosition.Y);
                player.Velocity = Vector2.Zero;
                for (int i = 0; i < 60 && boss.TornadoSpinning; i++)
                {
                    await Ticks(1);
                    float dx = Mathf.Abs(player.GlobalPosition.X - boss.GlobalPosition.X);
                    if (dx < across)
                    {
                        across = dx;
                        spinningWhenBack = boss.TornadoSpinning;
                    }
                }
                for (int i = 0; i < 60 * 3 && boss.TornadoSpinning; i++) await Ticks(1);
            }
        }
        finally
        {
            CueBus.Raised -= Heard;
            CueBus.HitLanded -= Landed;
        }
        Expect(blushed >= 0 && blushed < 60, $"her rules: Blush ready and the player 5 m off, she did not blush within a second (at {blushed * Tick:0.00} s)");
        Expect(spun >= 0 && spun - blushed < 60, $"her rules: after Blush she did not spin the Fire Tornado within a second ({(spun - blushed) * Tick:0.00} s)");
        Expect(Mathf.Abs(cooldown - 7f) < 0.1f, $"her notch: as she blushed its cooldown read {cooldown:0.00} s; hers is 7");
        Expect(across < Units.Px(1.5f) && spinningWhenBack,
            $"her rules: set down 5 m off mid-spin, she came back to {M(across)} m across (spinning: {spinningWhenBack}); she must walk onto the player");
        Expect(hits.Count >= 2, $"her rules: the Fire Tornado's ticks hurt the player {hits.Count} time(s); a spin on them lands at least two");
        float dealt = 0f;
        foreach (HitCue hit in hits) dealt += hit.Damage;
        GD.Print($"  boss     her tornado    blushes {blushed * Tick:0.00} s in and spins {(spun - blushed) * Tick:0.00} s later · Blush back in {cooldown:0.0} s · set 5 m off mid-spin she closes to {M(across)} m · {hits.Count} tick(s) on the player for {dealt:0}");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- seeds

    /// <summary>A player 6 m off — near, out of her reach — with E ready: she throws her seeds.</summary>
    private async Task HerSeeds()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(6f));
        BossPomegraknight boss = StagePome(stage, at, seeds: true);
        int tick = 0, thrown = -1;
        void Heard(Cue cue)
        {
            if (ReferenceEquals(cue.Source, boss) && cue.Action == "s2.cast" && thrown < 0) thrown = tick;
        }
        CueBus.Raised += Heard;
        try
        {
            for (; tick < 60 && thrown < 0; tick++) await Ticks(1);
        }
        finally
        {
            CueBus.Raised -= Heard;
        }
        Expect(thrown >= 0, "her rules: E ready and the player 6 m off (out of her reach), she never threw her seeds within a second");
        GD.Print($"  boss     her seeds      at a player 6 m off she erupts {thrown * Tick:0.00} s in");
        player.Invincible = true;           // the seeds still falling are not this probe's subject
        await Strike(stage);
    }

    /// <summary>A player on a ledge 6 m up and 20 m across — where her arenas put the spawn, on a
    /// terrace — with E ready: her seeds fall around her, so she holds them until she is within
    /// `brain.seedsWithinM` across, and throws them then.</summary>
    private async Task HerSeedsWaitForReach()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        float ledgeX = at.X - Units.Px(20f), ledgeTop = FloorY - Units.Px(6f);
        AddLedge(stage, new Rect2(ledgeX - Units.Px(3f), ledgeTop, Units.Px(6f), 12f * Dp));
        CharacterController player = StillPlayer(stage, ledgeX);
        player.GlobalPosition = new Vector2(ledgeX, ledgeTop - 32f * Dp);
        player.SetSpawnPoint(player.GlobalPosition);
        player.Invincible = true;           // her blows on the ledge are not this probe's subject
        BossPomegraknight boss = StagePome(stage, at, seeds: true);
        float reach = Units.Px(boss.SeedsReachAcrossMetres);
        int tick = 0, thrown = -1;
        float thrownAcross = -1f;
        void Heard(Cue cue)
        {
            if (!ReferenceEquals(cue.Source, boss) || cue.Action != "s2.cast" || thrown >= 0) return;
            thrown = tick;
            thrownAcross = Mathf.Abs(player.GlobalPosition.X - boss.GlobalPosition.X);
        }
        CueBus.Raised += Heard;
        try
        {
            for (; tick < 60 * 4 && thrown < 0; tick++) await Ticks(1);
        }
        finally
        {
            CueBus.Raised -= Heard;
        }
        Expect(thrown >= 0, "her rules: a player on a ledge 6 m above her, she came within reach across and never threw her seeds");
        Expect(thrown < 0 || thrownAcross <= reach + Units.Px(0.5f),
            $"her rules: she threw her seeds at a player {M(thrownAcross)} m across, on a ledge above her; they fall around her, within {M(reach)} m");
        GD.Print($"  boss     her seeds      at a player on a ledge 6 m up and 20 m across she holds them, and throws {thrown * Tick:0.0} s in, {M(thrownAcross)} m across");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- up and down

    /// <summary>A player on a one-way ledge 5 m up: she jumps onto it. Then she stands on it and the
    /// player is below: she drops through it.</summary>
    private async Task HerLedges()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        float ledgeX = 3000f * Dp, ledgeTop = FloorY - Units.Px(5f);
        AddLedge(stage, new Rect2(ledgeX - Units.Px(3f), ledgeTop, Units.Px(6f), 12f * Dp));
        CharacterController player = StillPlayer(stage, ledgeX);
        player.GlobalPosition = new Vector2(ledgeX, ledgeTop - 32f * Dp);
        player.SetSpawnPoint(player.GlobalPosition);
        BossPomegraknight boss = StagePome(stage, new Vector2(ledgeX + Units.Px(7f), FloorY - 32f * Dp));
        player.Invincible = true;           // her cuts on the ledge are not this probe's subject
        int up = -1;
        for (int i = 0; i < 60 * 5 && up < 0; i++)
        {
            await Ticks(1);
            if (boss.IsOnFloor() && Mathf.Abs(boss.Feet.Y - ledgeTop) < Units.Px(0.5f)) up = i + 1;
        }
        Expect(up >= 0, $"her rules: a player on a ledge 5 m up, she never got onto it (her feet are {M(boss.Feet.Y - ledgeTop)} m below it)");

        // Down: the player on the floor just beside the ledge's middle, she on the ledge.
        player.GlobalPosition = new Vector2(ledgeX - Units.Px(1f), FloorY - 32f * Dp);
        player.Velocity = Vector2.Zero;
        StandAt(boss, new Vector2(ledgeX, ledgeTop));   // her feet on its top: set lower, she would fall through on her own
        await Ticks(10);
        int down = -1;
        for (int i = 0; i < 60 * 4 && down < 0; i++)
        {
            await Ticks(1);
            if (boss.IsOnFloor() && boss.Feet.Y > FloorY - Units.Px(0.5f)) down = i + 1;
        }
        Expect(down >= 0, $"her rules: standing on a one-way ledge with the player below her, she never dropped through it (her feet are {M(FloorY - boss.Feet.Y)} m over the floor)");
        GD.Print($"  boss     her ledges     onto a ledge 5 m up in {up * Tick:0.0} s · down through it to a player below in {down * Tick:0.0} s");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- the Grenade

    /// <summary>Her ring full and the player 3 m off: she casts the Pome Grenade at once; it hurts them
    /// and spends the ring.</summary>
    private async Task HerGrenade()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(3f));
        BossPomegraknight boss = StagePome(stage, at);
        boss.GainUltCharge(boss.MaxUltCharge);
        int tick = 0, cast = -1;
        float burst = 0f;
        void Heard(Cue cue)
        {
            if (ReferenceEquals(cue.Source, boss) && cue.Action == "ult.cast" && cast < 0) cast = tick;
        }
        void Landed(HitCue hit)
        {
            if (ReferenceEquals(hit.Attacker, boss) && ReferenceEquals(hit.Victim, player) && hit.AttackAction == "ult.burst") burst += hit.Damage;
        }
        CueBus.Raised += Heard;
        CueBus.HitLanded += Landed;
        try
        {
            for (; tick < 60 && cast < 0; tick++) await Ticks(1);
            await Ticks(5);
        }
        finally
        {
            CueBus.Raised -= Heard;
            CueBus.HitLanded -= Landed;
        }
        Expect(cast >= 0, "her rules: her ring full and the player 3 m off, she never cast the Pome Grenade within a second");
        Expect(burst > 0f, "her rules: her Pome Grenade did not hurt a player 3 m off");
        Expect(boss.UltCharge < boss.MaxUltCharge * 0.5f, $"her rules: casting the Grenade must spend her ring (it holds {boss.UltCharge:0} of {boss.MaxUltCharge:0})");
        GD.Print($"  boss     her grenade    ring full, a player 3 m off: she bursts {cast * Tick:0.00} s in, for {burst:0} at foe level 1");
        player.Invincible = true;           // the burning seeds still falling are not this probe's subject
        await Strike(stage);
    }

    // ---------------------------------------------------------------- the fight

    /// <summary>The Vanilla Kingdom's 4-1 through the real Arena, on each boss map the run's selection
    /// deals it: the arena fields her, she opens on the perch farthest from the player, comes down and
    /// hurts a player who stands still, uses her kit, and beating her resolves the mission and recruits
    /// Pomegraknight.</summary>
    private async Task HerFights()
    {
        BossDef def = BossTable.Pomegraknight;
        var maps = new List<MapCreation.Runtime.CombatMapSelection>();
        foreach (MapCreation.Runtime.CombatMapSelection map in MapCreation.Runtime.CombatMapCatalog.CandidatesFor(
                     def.WorldAbbr, 4, MissionType.Boss, MapCreation.Data.CombatMapTerrain.SeaLevel, includeUserMaps: false))
            if (map.Document.Goals.Contains(MapCreation.Data.CombatMapGoals.Boss)) maps.Add(map);
        Expect(maps.Count >= 2, $"her fight: the Vanilla Kingdom's 4-1 is dealt {maps.Count} boss arena(s); it has two (the Castle Sea Wall, the Royal Garden)");
        foreach (MapCreation.Runtime.CombatMapSelection map in maps) await HerFight(def, map);
    }

    /// <summary>How long her fight's probe waits, after her first blow, for a slash, a Blush and a Fire Tornado:
    /// a bound on a wait for a state, set well over the slowest order measured (19.3 s, on the Royal Garden).</summary>
    private const int KitWithinSec = 60;

    private async Task HerFight(BossDef def, MapCreation.Runtime.CombatMapSelection map)
    {
        string where = $"her fight on {map.Document.Name}";
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Boss;
        arena.DebugNodeLevel = 4;
        arena.DebugBossId = def.Id;
        arena.DebugCombatMapPath = map.AbsolutePath;
        arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(arena);

        // She is read on the first tick she stands in the arena: where BOSS PumpKing holds his perch,
        // she leaves hers at once, and a second later she is already 6 m nearer the player.
        BossPomegraknight boss = null;
        for (int i = 0; i < 60 * 3 && boss == null; i++)
        {
            await Ticks(1);
            foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.EnemyGroup))
                if (node is BossPomegraknight found) boss = found;
        }
        CharacterController player = CharacterController.LocalPlayer;
        Expect(arena.BossId == def.Id, $"{where}: the arena fields '{arena.BossId}', not BOSS Pomegraknight");
        Expect(boss != null, $"{where}: no BOSS Pomegraknight was staged");
        Expect(player != null, $"{where}: the arena has no player");
        if (boss == null || player == null)
        {
            GetTree().Paused = false;
            arena.QueueFree();
            await Ticks(2);
            return;
        }

        float farthest = 0f;
        foreach (Vector2 perch in arena.LevelGoalPoints) farthest = Mathf.Max(farthest, perch.DistanceTo(player.GlobalPosition));
        float opened = boss.GlobalPosition.DistanceTo(player.GlobalPosition);
        Expect(Mathf.Abs(opened - farthest) < Units.Px(1.5f), $"{where}: she must open on the perch farthest from the player ({M(opened)} m off, the farthest is {M(farthest)} m)");

        // The player stands where they spawned: she has to come to them, and hurt them.
        float hp = player.CurrentHP;
        string first = "";
        int tick = 0, hurt = -1;
        void Landed(HitCue hit)
        {
            if (hurt >= 0 || !ReferenceEquals(hit.Attacker, boss) || !ReferenceEquals(hit.Victim, player)) return;
            hurt = tick;
            first = hit.AttackAction;
        }
        CueBus.HitLanded += Landed;
        try
        {
            for (; tick < 60 * 25 && hurt < 0; tick++)
            {
                await Ticks(1);
                if (!GodotObject.IsInstanceValid(boss) || !GodotObject.IsInstanceValid(player)) break;
            }
        }
        finally
        {
            CueBus.HitLanded -= Landed;
        }
        Expect(hurt >= 0, $"{where}: in 25 s she never hurt a player standing at the spawn, {M(opened)} m from her perch");
        if (!GodotObject.IsInstanceValid(boss) || !GodotObject.IsInstanceValid(player))
        {
            GetTree().Paused = false;
            arena.QueueFree();
            await Ticks(2);
            return;
        }

        // Her kit on a player who cannot fall: she must slash, blush and spin. Which comes first is not this
        // probe's to say: since the dial (FOES.gdd §8.4b) a rest follows each attack, her hands' rules take their
        // turns by priority (Blush and her seeds before a slash), and a brain decides in process frames, whose
        // count per tick is the machine's. So the probe waits for the three, bounded, and never for a number of
        // seconds: a fixed ten failed in the runs where a seed was her first blow on the Royal Garden, when her
        // slash comes 19.3 s after it ("slash 0").
        player.Invincible = true;
        int Starts(string rule) => Rule(boss, rule)?.Starts ?? 0;
        int kit = 0;
        for (; kit < 60 * KitWithinSec && GodotObject.IsInstanceValid(boss) && !boss.IsDefeated
               && !(Starts("slash") >= 1 && Starts("blush") >= 1 && Starts("tornado") >= 1); kit++)
            await Ticks(1);
        int slashes = Starts("slash"), blushes = Starts("blush"), spins = Starts("tornado"), seeds = Starts("seeds"), grenades = Starts("grenade");
        Expect(slashes >= 1 && blushes >= 1 && spins >= 1,
            $"{where}: within {KitWithinSec} s of her first blow she must slash, blush and spin (slash {slashes}, blush {blushes}, tornado {spins})");
        player.Invincible = false;

        // Beating her resolves the mission and recruits Pomegraknight.
        ICombatTarget target = boss;
        for (int i = 0; i < 400 && GodotObject.IsInstanceValid(boss) && !boss.IsDefeated; i++)
        {
            target.TakeHit(new HitInfo(60f), player.GlobalPosition);
            await Ticks(2);
        }
        Expect(!GodotObject.IsInstanceValid(boss) || boss.IsDefeated, $"{where}: she could not be beaten");
        await Ticks(30);
        GetTree().Paused = false;
        var mission = arena.CurrentMission as BossMission;
        Expect(mission != null && mission.Status == MissionStatus.Succeeded, $"{where}: beating her did not resolve the mission");
        Expect(mission != null && mission.FieldsRealBoss && mission.Reward().ProtagonistGrants.Contains(def.ProtagonistId),
            $"{where}: beating her must recruit {def.ProtagonistId}");
        await Ticks(90);
        Expect(!GodotObject.IsInstanceValid(boss), $"{where}: a beaten boss must fade and free itself");

        GD.Print($"  boss     her fight      {map.Document.Name}: opens {M(opened)} m from the player on the farthest perch · first hurts them after {hurt * Tick:0.0} s ({first}) · then all three of her moves within {kit * Tick:0.0} s: slash {slashes}, blush {blushes}, tornado {spins}, seeds {seeds}, grenade {grenades}");

        GetTree().Paused = false;
        arena.QueueFree();
        await Ticks(2);
    }
}
