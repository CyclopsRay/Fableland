namespace Fableland.Bosses.Dev;

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Missions;
using Fableland.Run;

/// <summary>
/// BOSS Pixolotl (FOES.gdd §8.3c): the rule every realm boss follows, read through her file; each of her
/// rules given the one situation it is for, on a stage of plain colliders (she closes to her reach and fires
/// after her tell, her bubbles on the Foe side; she backs away from a player in her face and vaults one who
/// corners her; RANIBOBER traps a player on her garland, pops one beside her, and carries her off from one in
/// her face who is on none of it; Sobrecarga; up a ledge and down through one; Camino de Cempasúchil); and the
/// fight through the real Arena on the Forgotten's boss arena, to the recruit.
/// </summary>
public partial class BossFightCheck
{
    private async Task ProbeBossPixolotl()
    {
        await PixoNumbers();
        await PixoRangeAndTell();
        await PixoKeepAway();
        await PixoCornered();
        await PixoTrap();
        await PixoPop();
        await PixoEscape();
        await PixoOvercharge();
        await PixoLedges();
        await PixoUlt();
        await PixoFights();
    }

    /// <summary>BOSS Pixolotl at foe level 1. Every skill a probe does not name waits — Shift and E are put a
    /// minute away — and her ring neither fills nor is full, so one rule is seen at a time.</summary>
    private static BossPixolotl StagePixo(Node2D stage, Vector2 at, bool shift = false, bool overcharge = false)
    {
        var boss = (BossPixolotl)StageBoss(stage, BossTable.Pixolotl, at);
        ReadyPixo(boss, shift, overcharge);
        boss.UltChargePerSecond = 0f;
        boss.UltChargeDealtRate = 0f;
        boss.UltChargeReceivedRate = 0f;
        return boss;
    }

    private static void ReadyPixo(BossPixolotl boss, bool shift, bool overcharge) =>
        boss.LoadCooldownsFromState(new ProtagonistState("probe")
        {
            ShiftCdRemaining = shift ? 0f : 60f,
            ESkillCdRemaining = overcharge ? 0f : 60f,
        });

    /// <summary>Hits of hers on the player, by action — for a probe that waits for one of them.</summary>
    private sealed class PixoHits
    {
        public readonly Dictionary<string, int> First = new();
        public readonly Dictionary<string, float> Damage = new();
        public bool TrappedAfterArrive;
    }

    // ---------------------------------------------------------------- her numbers

    private async Task PixoNumbers()
    {
        BossDef def = BossTable.Pixolotl;
        Expect(BossTable.HomeBossOf("TF") == def && BossTable.ForWorld("TF") == def,
            $"her numbers: the Forgotten's 4-1 must field BOSS Pixolotl (it fields '{BossTable.ForWorld("TF")?.Id}')");

        Node2D stage = BuildStage(0f, 6000f * Dp);
        BossPixolotl boss = StagePixo(stage, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        await Ticks(5);
        var hero = Balance.Load<PixolotlNumbers>(PixolotlNumbers.Path);
        FoeStats.LevelStats level = FoeStats.ForLevel(1);
        Expect(Mathf.IsEqualApprox(def.BaseHp, hero.Body.Hp * 3f),
            $"pixolotl's numbers: a realm boss has three times its hero's HP ({def.BaseHp:0} for her {hero.Body.Hp:0})");
        Expect(Mathf.IsEqualApprox(boss.MaxHP, def.BaseHp * level.HpMult) && Mathf.IsEqualApprox(boss.CurrentHP, boss.MaxHP),
            $"pixolotl's numbers: at foe level 1 she has {boss.CurrentHP:0}/{boss.MaxHP:0} HP; her row gives {def.BaseHp * level.HpMult:0}");
        Expect(Mathf.IsEqualApprox(boss.DamageDealtScale, def.DamageScale * level.AtkMult),
            $"pixolotl's numbers: she deals ×{boss.DamageDealtScale:0.00}; her row gives ×{def.DamageScale * level.AtkMult:0.00}");
        Expect(Mathf.IsEqualApprox(BossPixolotl.BossShiftCooldownSeconds, 10f) && Mathf.IsEqualApprox(boss.ShiftCooldown.Max, 10f)
               && hero.Skill1.CooldownSec > boss.ShiftCooldown.Max,
            $"pixolotl's notch: RANIBOBER comes back every 10 s (her file says {BossPixolotl.BossShiftCooldownSeconds}, her body {boss.ShiftCooldown.Max}; the hero's {hero.Skill1.CooldownSec})");
        Expect(Mathf.IsEqualApprox(boss.ESkillCooldown.Max, hero.Skill2.CooldownSec),
            $"pixolotl's numbers: everything but her notch is the hero's — E every {boss.ESkillCooldown.Max} s, the hero's {hero.Skill2.CooldownSec} s");
        Expect(def.Ammo.Capacity == hero.Magazine.Capacity && Mathf.IsEqualApprox(def.Ammo.ReloadDelaySec, hero.Magazine.ReloadDelaySec),
            $"pixolotl's numbers: her magazine is the hero's ({def.Ammo.Capacity} on {def.Ammo.ReloadDelaySec} s, the hero's {hero.Magazine.Capacity} on {hero.Magazine.ReloadDelaySec} s)");
        Expect(Mathf.IsEqualApprox(boss.MoveSpeed, Units.Px(hero.Body.MoveSpeedMps)),
            $"pixolotl's numbers: her speed is the hero's ({M(boss.MoveSpeed)} m/s, the hero's {hero.Body.MoveSpeedMps} m/s; her row slows her pace, not her kit)");
        Expect(Mathf.IsEqualApprox(boss.Numbers.Shots.Bubble.Damage, hero.Shots.Bubble.Damage)
               && Mathf.IsEqualApprox(boss.Numbers.Skill1.Arrive.HalfSideM, hero.Skill1.Arrive.HalfSideM)
               && Mathf.IsEqualApprox(boss.Numbers.Ult.RadiusM, hero.Ult.RadiusM),
            "pixolotl's numbers: her bubbles, her arrival's square and her ultimate's bubble are the hero's");
        Expect(Rule(boss, "volley") != null && Rule(boss, "rewind") != null && Rule(boss, "flee") != null && Rule(boss, "approach") != null,
            "pixolotl's numbers: her brain must carry the rules her GDD names (volley, rewind, flee, approach …)");
        GD.Print($"  boss     pixolotl       {boss.MaxHP:0} HP at foe level 1 (three times her {hero.Body.Hp:0}) · ×{boss.DamageDealtScale:0.00} damage · RANIBOBER every {boss.ShiftCooldown.Max:0} s (the hero's {hero.Skill1.CooldownSec:0}) · the hero's magazine, bubbles and {hero.Body.MoveSpeedMps:0} m/s");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- her reach, her tell, her volley

    /// <summary>A player 16 m off on the flat: she closes to her reach, stops short of their face, waits her
    /// tell and fires a whole fan; her bubbles are on the Foe side and hurt the player.</summary>
    private async Task PixoRangeAndTell()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(16f));
        BossPixolotl boss = StagePixo(stage, at);
        float hp = player.CurrentHP;
        int tick = 0, reached = -1, volley = -1, hurt = -1;
        float speedAtVolley = -1f, acrossAtVolley = -1f, clockAtVolley = -1f;
        double framesAtVolley = -1;
        var watch = new TellWatch();
        void Heard(Cue cue)
        {
            if (volley >= 0 || !ReferenceEquals(cue.Source, boss) || cue.Action != "ba.volley") return;
            volley = tick;
            speedAtVolley = Mathf.Abs(boss.Velocity.X);
            acrossAtVolley = Mathf.Abs(boss.GlobalPosition.X - player.GlobalPosition.X);
            clockAtVolley = boss.TellProgress;
            framesAtVolley = _frameSeconds;
        }
        void Landed(HitCue hit)
        {
            if (hurt < 0 && ReferenceEquals(hit.Victim, player) && hit.AttackAction == "ba.bubble") hurt = tick;
        }
        CueBus.Raised += Heard;
        CueBus.HitLanded += Landed;
        try
        {
            for (; tick < 60 * 7 && hurt < 0; tick++)
            {
                await Ticks(1);
                if (reached < 0 && Mathf.Abs(boss.GlobalPosition.X - player.GlobalPosition.X) <= Units.Px(BossPixolotl.ReachAcrossMetres)) reached = tick;
                if (volley < 0) watch.Sample(boss.TellProgress, tick, _frameSeconds);
            }
        }
        finally
        {
            CueBus.Raised -= Heard;
            CueBus.HitLanded -= Landed;
        }
        int seen = watch.Seen;
        int foeSide = 0, mine = 0;
        foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble"))
        {
            if (node is not PixolotlBubble { Active: true } bubble || !ReferenceEquals(bubble.TemporalOwner, boss)) continue;
            mine++;
            if (bubble.Side == CombatSide.Foe && bubble.RewindSide == CombatSide.Foe) foeSide++;
        }
        Expect(reached >= 0 && reached < 60 * 3, $"pixolotl's rules: a player 16 m off on the flat was not in her reach within 3 s (at {reached * Tick:0.0} s)");
        Expect(volley >= 0, "pixolotl's rules: with a player in her reach she never fired");
        if (volley >= 0 && seen >= 0)
        {
            ExpectTell("pixolotl's rules", "fired", BossPixolotl.TellSeconds, watch, clockAtVolley, framesAtVolley);
            Expect(acrossAtVolley >= Units.Px(BossPixolotl.KeepAwayMetres),
                $"pixolotl's rules: she fired from {M(acrossAtVolley)} m; she keeps a player at least {BossPixolotl.KeepAwayMetres} m off");
        }
        Expect(mine > 0 && foeSide == mine, $"pixolotl's rules: her bubbles must fight on the Foe side ({foeSide} of {mine} in the air do)");
        Expect(hurt >= 0 && player.CurrentHP < hp, "pixolotl's rules: her bubbles never hurt a player standing in her reach");
        GD.Print($"  boss     pixo reach     a player 16 m off: in her reach at {reached * Tick:0.0} s · her first fan {(volley >= 0 && seen >= 0 ? (volley - seen) * Tick : -1f):0.00} s after (her tell clock {clockAtVolley:0.00} s, the decision before {watch.BeforeStrike(clockAtVolley):0.00} s), from {M(acrossAtVolley)} m, moving {M(speedAtVolley)} m/s · {mine} bubbles in the air, all Foe-side · first bubble hit at {hurt * Tick:0.0} s");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- keeping away

    /// <summary>A player set down 2.5 m from her, Shift and E away: she backs off past her keep-away line.</summary>
    private async Task PixoKeepAway()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        BossPixolotl boss = StagePixo(stage, at);
        await Ticks(10);
        CharacterController player = StillPlayer(stage, boss.GlobalPosition.X - Units.Px(2.5f));
        player.Invincible = true;
        float fromX = boss.Feet.X;
        int clear = -1;
        for (int i = 0; i < 60 * 4 && clear < 0; i++)
        {
            await Ticks(1);
            if (boss.GlobalPosition.DistanceTo(player.GlobalPosition) - player.HitRadius >= Units.Px(BossPixolotl.KeepAwayMetres)) clear = i + 1;
        }
        Expect(clear >= 0 && clear < 60 * 3, $"pixolotl's rules: a player 2.5 m off, she did not back away past {BossPixolotl.KeepAwayMetres} m within 3 s ({(clear >= 0 ? clear * Tick : -1f):0.0} s)");
        Expect(boss.Feet.X > fromX, "pixolotl's rules: backing away from a player on her left, she must go right");
        GD.Print($"  boss     pixo away      a player 2.5 m off: past {BossPixolotl.KeepAwayMetres} m in {clear * Tick:0.0} s ({Rule(boss, "flee")?.Starts ?? 0} flee)");
        await Strike(stage);
    }

    /// <summary>Backed against the stage's wall with a player 3 m off and Shift away: she jumps, and then
    /// vaults over the player to the open side.</summary>
    private async Task PixoCornered()
    {
        float wall = 6000f * Dp;
        Node2D stage = BuildStage(0f, wall);
        BossPixolotl boss = StagePixo(stage, new Vector2(wall - Units.Px(3f), FloorY - 32f * Dp));
        await Ticks(5);
        StandAt(boss, new Vector2(wall - Units.Px(1f), FloorY));
        CharacterController player = StillPlayer(stage, wall - Units.Px(4f));
        player.Invincible = true;
        int over = -1;
        var legs = new VaultWatch();
        for (int i = 0; i < 60 * 6 && (over < 0 || !boss.IsOnFloor()); i++)
        {
            await Ticks(1);
            legs.Sample(boss);
            if (over < 0 && boss.Feet.X < player.GlobalPosition.X - Units.Px(1f)) over = i + 1;
        }
        Expect(over >= 0, $"pixolotl's rules: cornered against a wall by a player 3 m off, she never got past them (her feet {M(wall - boss.Feet.X)} m from the wall)");
        Expect((Rule(boss, "vault")?.Starts ?? 0) >= 1, "pixolotl's rules: cornered, she must vault (the vault rule never started)");
        Expect(legs.Flew && legs.LetGoTo == null,
            $"pixolotl's rules: her vault must hold her legs until she lands (it held them in the air: {legs.Flew}; it let them go in the air to: {legs.LetGoTo ?? "none"})");
        GD.Print($"  boss     pixo corner    a wall at her back, a player 3 m off: over them in {over * Tick:0.0} s ({Rule(boss, "vault")?.Starts ?? 0} vault)");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- RANIBOBER

    /// <summary>She walks at a player 20 m off; after 1.6 s the player is set down on a point of her path a
    /// second behind her, and Shift is ready: she presses it for a trap, winds back to them and lets go — the
    /// player takes her arrival and is trapped, and RANIBOBER is 10 s away.</summary>
    private async Task PixoTrap()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(2000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X + Units.Px(20f));
        BossPixolotl boss = StagePixo(stage, at);
        await Ticks(96);
        RewindTimeline tape = RewindTimeline.Current;
        Expect(tape != null, "pixolotl's trap: the fight has no tape");
        if (tape == null) { await Strike(stage); return; }
        tape.PeekBack(boss, 1f, out Vector2 then, out _);
        player.GlobalPosition = new Vector2(then.X, FloorY - 32f * Dp);
        player.Velocity = Vector2.Zero;
        ReadyPixo(boss, shift: true, overcharge: false);

        (int tick, float across, float wound, PixoHits hits) = await WatchPixoRewind(boss, player, 60 * 4);
        Expect(boss.TrapsStarted == 1 && boss.EscapesStarted == 0,
            $"pixolotl's trap: a player on her garland must be trapped (traps {boss.TrapsStarted}, escapes {boss.EscapesStarted})");
        Expect(hits.First.ContainsKey("shift.arrive"), $"pixolotl's trap: her arrival never hit a player standing on her garland (she arrived {M(across)} m across from them)");
        Expect(hits.TrappedAfterArrive, "pixolotl's trap: her arrival must trap the player");
        Expect(!hits.Damage.TryGetValue("shift.arrive", out float arrive)
               || Mathf.IsEqualApprox(arrive, boss.Numbers.Skill1.Arrive.Damage * boss.DamageDealtScale),
            $"pixolotl's trap: her arrival dealt {arrive:0.#}; the kit's {boss.Numbers.Skill1.Arrive.Damage} × her ×{boss.DamageDealtScale:0.00} is {boss.Numbers.Skill1.Arrive.Damage * boss.DamageDealtScale:0.#}");
        Expect(Mathf.IsEqualApprox(boss.ShiftCooldown.Max, 10f) && boss.ShiftCooldown.Remaining > 8f,
            $"pixolotl's trap: RANIBOBER is then {boss.ShiftCooldown.Remaining:0.0} of {boss.ShiftCooldown.Max:0} s away");
        GD.Print($"  boss     pixo trap      a player on her path 1 s behind her: pressed and let go {tick * Tick:0.00} s later, {wound:0.00} s of tape back, {M(across)} m across from them · arrival {(hits.Damage.TryGetValue("shift.arrive", out float d) ? d : 0f):0}, trapped {hits.TrappedAfterArrive}");
        await Strike(stage);
    }

    /// <summary>She has stood still with the player 7 m off; set down 1.5 m beside her with Shift ready, the
    /// player is on her garland where she stands: she pops it in place — her arrival hits and traps them.</summary>
    private async Task PixoPop()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(7f));
        BossPixolotl boss = StagePixo(stage, at, shift: true);
        await Ticks(60 * 3);
        int before = boss.TrapsStarted + boss.EscapesStarted;
        player.GlobalPosition = new Vector2(boss.GlobalPosition.X - Units.Px(1.5f), FloorY - 32f * Dp);
        player.Velocity = Vector2.Zero;
        (int tick, float across, float wound, PixoHits hits) = await WatchPixoRewind(boss, player, 60 * 2);
        Expect(before == 0, $"pixolotl's pop: with the player 7 m off on none of her path, she pressed Shift {before} time(s)");
        Expect(boss.TrapsStarted == 1, $"pixolotl's pop: a player beside her must be trapped where she stands (traps {boss.TrapsStarted}, escapes {boss.EscapesStarted})");
        Expect(hits.First.ContainsKey("shift.arrive") && hits.TrappedAfterArrive,
            $"pixolotl's pop: her arrival must hit and trap a player beside her (hit {hits.First.ContainsKey("shift.arrive")}, trapped {hits.TrappedAfterArrive})");
        GD.Print($"  boss     pixo pop       a player 1.5 m beside her: let go {tick * Tick:0.00} s after the press, {wound:0.00} s of tape back · trapped {hits.TrappedAfterArrive}");
        await Strike(stage);
    }

    /// <summary>She walks at a player 20 m off and stops in her reach, her garland behind her. The player is
    /// set down 2.6 m from her — in her face, on no point of it — with Shift ready: she winds back along it,
    /// away from them, and lets go at its point farthest from them.</summary>
    private async Task PixoEscape()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(2000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X + Units.Px(20f));
        player.Invincible = true;
        BossPixolotl boss = StagePixo(stage, at);
        int stood = -1;
        for (int i = 0; i < 60 * 5 && stood < 0; i++)
        {
            await Ticks(1);
            if (Rule(boss, "hold")?.Starts > 0 && boss.IsOnFloor() && Mathf.Abs(boss.Velocity.X) < 1f) stood = i + 1;
        }
        Expect(stood >= 0, "pixolotl's escape: walking at a player 20 m off, she never stopped in her reach");
        await Ticks(12);
        float walked = boss.Feet.X - at.X;
        player.GlobalPosition = new Vector2(boss.GlobalPosition.X + Units.Px(2.6f), FloorY - 32f * Dp);
        player.Velocity = Vector2.Zero;
        float startGap = Mathf.Abs(boss.GlobalPosition.X - player.GlobalPosition.X);
        ReadyPixo(boss, shift: true, overcharge: false);
        (int tick, float across, float wound, _) = await WatchPixoRewind(boss, player, 60 * 4);
        Expect(boss.EscapesStarted == 1 && boss.TrapsStarted == 0,
            $"pixolotl's escape: a player in her face on none of her path must be escaped (escapes {boss.EscapesStarted}, traps {boss.TrapsStarted})");
        Expect(across >= startGap + Units.Px(BossPixolotl.EscapeGainMetres),
            $"pixolotl's escape: she ended {M(across)} m from the player, who stood {M(startGap)} m off; an escape gains at least {BossPixolotl.EscapeGainMetres} m");
        GD.Print($"  boss     pixo escape    stopped {M(walked)} m along her walk, a player set down {M(startGap)} m ahead: {wound:0.00} s of tape back in {tick * Tick:0.00} s, {M(across)} m from them");
        await Strike(stage);
    }

    /// <summary>Waits for one press of her Shift to be let go. Returns the ticks from the press to the let-go,
    /// how far across from the player she arrived, the tape seconds she wound and her hits meanwhile.</summary>
    private async Task<(int Tick, float Across, float Wound, PixoHits Hits)> WatchPixoRewind(BossPixolotl boss, CharacterController player, int limit)
    {
        var hits = new PixoHits();
        int tick = 0, pressed = -1, let = -1;
        float wound = 0f, across = -1f;
        void Landed(HitCue hit)
        {
            if (!ReferenceEquals(hit.Victim, player) || hits.First.ContainsKey(hit.AttackAction)) return;
            hits.First[hit.AttackAction] = tick;
            hits.Damage[hit.AttackAction] = hit.Damage;
        }
        CueBus.HitLanded += Landed;
        try
        {
            for (; tick < limit && let < 0; tick++)
            {
                await Ticks(1);
                if (pressed < 0 && boss.ShiftHeld) pressed = tick;
                if (boss.ShiftHeld) wound = Mathf.Max(wound, boss.ShiftRewound);
                if (pressed >= 0 && !boss.ShiftHeld)
                {
                    let = tick;
                    across = Mathf.Abs(boss.GlobalPosition.X - player.GlobalPosition.X);
                    hits.TrappedAfterArrive = player.Trapped;
                }
            }
        }
        finally
        {
            CueBus.HitLanded -= Landed;
        }
        Expect(pressed >= 0, "pixolotl's rewind: she never pressed Shift");
        Expect(pressed < 0 || let >= 0, "pixolotl's rewind: she pressed Shift and never let go");
        return (pressed >= 0 && let >= 0 ? let - pressed : -1, across, wound, hits);
    }

    // ---------------------------------------------------------------- Sobrecarga

    /// <summary>Shift away, E ready, a player 5 m off: she presses E and her clock runs fast.</summary>
    private async Task PixoOvercharge()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(5f));
        player.Invincible = true;
        BossPixolotl boss = StagePixo(stage, at, overcharge: true);
        int on = -1;
        float rate = 1f;
        for (int i = 0; i < 60 && on < 0; i++)
        {
            await Ticks(1);
            if (boss.Overcharged)
            {
                on = i + 1;
                rate = boss.LocalTimeRate;
            }
        }
        Expect(on >= 0, "pixolotl's rules: Shift away, E ready and a player 5 m off, she never pressed E within a second");
        Expect(on < 0 || Mathf.IsEqualApprox(rate, boss.Numbers.Skill2.LocalTimeMult), $"pixolotl's rules: under Sobrecarga her clock runs ×{rate}, her file says ×{boss.Numbers.Skill2.LocalTimeMult}");
        GD.Print($"  boss     pixo E         Shift away, a player 5 m off: Sobrecarga {on * Tick:0.00} s in, her clock ×{rate}");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- ledges

    /// <summary>A player on a one-way ledge 7 m up — above her reach — she gets onto it; on a ledge 5 m up with
    /// the player on the floor beside it — below her reach — she drops through.</summary>
    private async Task PixoLedges()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        float ledgeX = 3000f * Dp, ledgeTop = FloorY - Units.Px(7f);
        AddLedge(stage, new Rect2(ledgeX - Units.Px(3f), ledgeTop, Units.Px(6f), 12f * Dp));
        CharacterController player = StillPlayer(stage, ledgeX);
        player.GlobalPosition = new Vector2(ledgeX, ledgeTop - 32f * Dp);
        player.SetSpawnPoint(player.GlobalPosition);
        player.Invincible = true;
        BossPixolotl boss = StagePixo(stage, new Vector2(ledgeX + Units.Px(7f), FloorY - 32f * Dp));
        int up = -1;
        for (int i = 0; i < 60 * 6 && up < 0; i++)
        {
            await Ticks(1);
            if (boss.IsOnFloor() && Mathf.Abs(boss.Feet.Y - ledgeTop) < Units.Px(0.5f)) up = i + 1;
        }
        Expect(up >= 0, $"pixolotl's rules: a player on a ledge 7 m up, she never got onto it (her feet are {M(boss.Feet.Y - ledgeTop)} m below it)");
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        ledgeTop = FloorY - Units.Px(5f);
        AddLedge(stage, new Rect2(ledgeX - Units.Px(3f), ledgeTop, Units.Px(6f), 12f * Dp));
        player = StillPlayer(stage, ledgeX - Units.Px(1f));
        player.Invincible = true;
        boss = StagePixo(stage, new Vector2(ledgeX, ledgeTop - Units.Px(4f)));
        await Ticks(5);
        StandAt(boss, new Vector2(ledgeX, ledgeTop));
        int down = -1;
        for (int i = 0; i < 60 * 4 && down < 0; i++)
        {
            await Ticks(1);
            if (boss.IsOnFloor() && boss.Feet.Y > FloorY - Units.Px(0.5f)) down = i + 1;
        }
        Expect(down >= 0, $"pixolotl's rules: on a one-way ledge with the player below her, she never dropped through it (her feet are {M(FloorY - boss.Feet.Y)} m over the floor)");
        GD.Print($"  boss     pixo ledges    onto a ledge 7 m up in {up * Tick:0.0} s · down through one 5 m up in {down * Tick:0.0} s");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- Camino de Cempasúchil

    /// <summary>Her ring full and a player 4.8 m off: she calls her ultimate and stands through its cast; the
    /// bubble catches the player, who is hit and wound back; the ring is spent.</summary>
    private async Task PixoUlt()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(4.8f));
        BossPixolotl boss = StagePixo(stage, at);
        boss.GainUltCharge(boss.MaxUltCharge);
        int tick = 0, cast = -1, caught = -1;
        bool wound = false;
        float catchDamage = 0f, drift = 0f, castX = 0f;
        void Heard(Cue cue)
        {
            if (cast < 0 && ReferenceEquals(cue.Source, boss) && cue.Action == "ult.cast")
            {
                cast = tick;
                castX = boss.Feet.X;
            }
        }
        void Landed(HitCue hit)
        {
            if (caught >= 0 || !ReferenceEquals(hit.Victim, player) || hit.AttackAction != "ult.catch") return;
            caught = tick;
            catchDamage = hit.Damage;
        }
        CueBus.Raised += Heard;
        CueBus.HitLanded += Landed;
        try
        {
            for (; tick < 60 * 5 && (caught < 0 || tick < caught + 60); tick++)
            {
                await Ticks(1);
                if (cast >= 0 && caught < 0) drift = Mathf.Max(drift, Mathf.Abs(boss.Feet.X - castX));
                if (caught >= 0 && RewindTimeline.Current?.IsWinding(player) == true) wound = true;
            }
        }
        finally
        {
            CueBus.Raised -= Heard;
            CueBus.HitLanded -= Landed;
        }
        Expect(cast >= 0 && cast < 30, $"pixolotl's ult: her ring full and the player 4.8 m off, she did not call Camino de Cempasúchil within half a second ({(cast >= 0 ? cast * Tick : -1f):0.00} s)");
        Expect(caught >= 0, "pixolotl's ult: her bubble never caught a player standing 4.8 m off");
        Expect(wound, "pixolotl's ult: the player it caught was never wound back");
        Expect(drift < Units.Px(0.5f), $"pixolotl's ult: she must stand through the cast (she drifted {M(drift)} m)");
        Expect(boss.UltCharge < boss.MaxUltCharge * 0.5f, $"pixolotl's ult: casting it must spend her ring (it holds {boss.UltCharge:0} of {boss.MaxUltCharge:0})");
        GD.Print($"  boss     pixo ult       ring full, a player 4.8 m off: called {cast * Tick:0.00} s in, stood ({M(drift)} m) · caught them {((caught - cast) * Tick):0.00} s later for {catchDamage:0}, wound back {wound}");
        player.Invincible = true;
        await Strike(stage);
    }

    // ---------------------------------------------------------------- the fight

    /// <summary>The Forgotten's 4-1 through the real Arena, on each boss map the run's selection deals it: the
    /// arena fields her, she opens on the perch farthest from the player, comes to them and hurts a player who
    /// stands still; a player who then runs at her is kept off (she backs away, and RANIBOBER answers them);
    /// beating her resolves the mission and recruits Pixolotl.</summary>
    private async Task PixoFights()
    {
        BossDef def = BossTable.Pixolotl;
        var maps = new List<MapCreation.Runtime.CombatMapSelection>();
        foreach (MapCreation.Runtime.CombatMapSelection map in MapCreation.Runtime.CombatMapCatalog.CandidatesFor(
                     def.WorldAbbr, 4, MissionType.Boss, MapCreation.Data.CombatMapTerrain.SeaLevel, includeUserMaps: false))
            if (map.Document.Goals.Contains(MapCreation.Data.CombatMapGoals.Boss)) maps.Add(map);
        Expect(maps.Count >= 1, $"pixolotl's fight: the Forgotten's 4-1 is dealt {maps.Count} boss arena(s); it has one (the Forgotten City)");
        foreach (MapCreation.Runtime.CombatMapSelection map in maps) await PixoFight(def, map);
    }

    private async Task PixoFight(BossDef def, MapCreation.Runtime.CombatMapSelection map)
    {
        string where = $"pixolotl's fight on {map.Document.Name}";
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Boss;
        arena.DebugNodeLevel = 4;
        arena.DebugBossId = def.Id;
        arena.DebugCombatMapPath = map.AbsolutePath;
        arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(arena);

        BossPixolotl boss = null;
        for (int i = 0; i < 60 * 3 && boss == null; i++)
        {
            await Ticks(1);
            foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.EnemyGroup))
                if (node is BossPixolotl found) boss = found;
        }
        CharacterController player = CharacterController.LocalPlayer;
        Expect(arena.BossId == def.Id, $"{where}: the arena fields '{arena.BossId}', not BOSS Pixolotl");
        Expect(boss != null, $"{where}: no BOSS Pixolotl was staged");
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
        string first = "";
        int tick = 0, hurt = -1;
        void Landed(HitCue hit)
        {
            if (hurt >= 0 || !ReferenceEquals(hit.Victim, player)) return;
            if (!ReferenceEquals(hit.Attacker, boss) && hit.AttackAction != "ba.bubble") return;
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

        // Five seconds more on a player who cannot fall and stands still, then eight running at her.
        player.Invincible = true;
        await Ticks(60 * 5);
        int volleys = Rule(boss, "volley")?.Starts ?? 0;
        var pad = new VirtualPad();
        player.UseControls(pad);
        _pads.Add(pad);
        for (int i = 0; i < 60 * 8 && GodotObject.IsInstanceValid(boss); i++)
        {
            if (i % 6 == 0)
            {
                pad.ReleaseHolds();
                float dx = boss.GlobalPosition.X - player.GlobalPosition.X;
                if (Mathf.Abs(dx) > Units.Px(0.5f)) pad.Hold(dx > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
                if (player.IsOnFloor() && (player.IsOnWall() || boss.Feet.Y < player.Feet.Y - Units.Px(2f))) pad.Tap(ControlAction.Jump);
            }
            await Ticks(1);
        }
        pad.ReleaseAll();
        _pads.Remove(pad);
        int traps = GodotObject.IsInstanceValid(boss) ? boss.TrapsStarted : -1;
        int flees = Rule(boss, "flee")?.Starts ?? 0, rewinds = Rule(boss, "rewind")?.Starts ?? 0, vaults = Rule(boss, "vault")?.Starts ?? 0,
            overcharges = Rule(boss, "overcharge")?.Starts ?? 0, ults = Rule(boss, "ult")?.Starts ?? 0;
        Expect(volleys >= 1, $"{where}: standing in her reach, the player must see her fire (volley {volleys})");
        Expect(flees >= 1 && rewinds >= 1, $"{where}: a player running at her must be kept off — she backs away and RANIBOBER answers (flee {flees}, rewind {rewinds})");
        player.Invincible = false;

        // Beating her resolves the mission and recruits Pixolotl.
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

        GD.Print($"  boss     pixo fight     {map.Document.Name}: opens {M(opened)} m from the player on the farthest perch · first hurts them after {hurt * Tick:0.0} s ({first}) · volleys by then and 5 s more {volleys} · a player running at her 8 s: flee {flees}, rewind {rewinds} (trap {traps}), vault {vaults}, overcharge {overcharges}, ult {ults}");

        GetTree().Paused = false;
        arena.QueueFree();
        await Ticks(2);
    }
}
