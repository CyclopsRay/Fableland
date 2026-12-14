namespace Fableland.Bosses.Dev;

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Missions;
using Fableland.Realms;
using Fableland.Run;

/// <summary>
/// BOSS Cleopastar (FOES.gdd §8.3d): the rule every realm boss follows, read through her file; each of her rules
/// given the one situation it is for, on a stage of plain colliders (she closes to her reach and throws after her
/// tell, her stars on the Foe side and never adopted by the player's Cleopastar; she backs away from a player in
/// her face and vaults one who corners her; Nut's Decree sends her stars at rest back at the player; the Eye of
/// Ra makes a sun of a star by them and flares it; the Duat Gate: she dives in and lays lasers through her way
/// out); and the fight through the real Arena on Starland's boss arena, to the recruit.
/// </summary>
public partial class BossFightCheck
{
    private const string CleopastarScene = "res://Scenes/Cleopastar.tscn";
    /// <summary>Her file, as her kit reads it (the hero's numbers where it lists none).</summary>
    private static BossCleopastarNumbers CleoFile => Balance.Load<BossCleopastarNumbers>(BossTable.Cleopastar.NumbersPath);

    private async Task ProbeBossCleopastar()
    {
        await CleoNumbers();
        await CleoStarsAndTell();
        await CleoKeepAway();
        await CleoCornered();
        await CleoDecree();
        await CleoSun();
        await CleoUlt();
        await CleoFights();
    }

    /// <summary>BOSS Cleopastar at foe level 1. Every skill a probe does not name waits — Shift and E are put a
    /// minute away — and her ring neither fills nor is full, so one rule is seen at a time.</summary>
    private static BossCleopastar StageCleo(Node2D stage, Vector2 at, bool shift = false, bool sun = false)
    {
        var boss = (BossCleopastar)StageBoss(stage, BossTable.Cleopastar, at);
        ReadyCleo(boss, shift, sun);
        boss.UltChargePerSecond = 0f;
        boss.UltChargeDealtRate = 0f;
        boss.UltChargeReceivedRate = 0f;
        return boss;
    }

    private static void ReadyCleo(BossCleopastar boss, bool shift, bool sun) =>
        boss.LoadCooldownsFromState(new ProtagonistState("probe")
        {
            ShiftCdRemaining = shift ? 0f : 60f,
            ESkillCdRemaining = sun ? 0f : 60f,
        });

    /// <summary>Her stars at rest (hovering, falling or held by her sun).</summary>
    private static int CleoResting(BossCleopastar boss)
    {
        int count = 0;
        foreach (CleoStar star in boss.Stars)
            if (GodotObject.IsInstanceValid(star) && !star.IsInFlight && !star.IsGliding && !star.Absorbed) count++;
        return count;
    }

    /// <summary>A player her stars fly through: off the Player layer her stars' triggers see, so the stars she
    /// throws at them come to rest by them. Her brain still sees them (it reads groups, not layers).</summary>
    private static void Untouchable(CharacterController player, bool untouchable) =>
        player.SetCollisionLayerValue(Units.LayerPlayer, !untouchable);

    // ---------------------------------------------------------------- her numbers

    private async Task CleoNumbers()
    {
        BossDef def = BossTable.Cleopastar;
        Expect(BossTable.HomeBossOf("SL") == def && BossTable.ForWorld("SL") == def,
            $"her numbers: Starland's 4-1 must field BOSS Cleopastar (it fields '{BossTable.ForWorld("SL")?.Id}')");
        // Every hero's boss opens the realms its hero opens, so the arena builds their spaces before the fight
        // (T50 §8). Without her own row BOSS Cleopastar's arena built the Duat at her first gate: a hitch (v0.21.4).
        foreach (BossDef row in BossTable.RealmBosses())
        {
            if (string.IsNullOrWhiteSpace(row.ProtagonistId)) continue;
            IReadOnlyList<string> own = RealmTable.SourcesOf(row.Id);
            foreach (string realm in RealmTable.SourcesOf(row.ProtagonistId))
            {
                bool opens = false;
                foreach (string id in own) opens |= id == realm;
                Expect(opens, $"her numbers: {row.Id} must open {realm} as its hero {row.ProtagonistId} does, or the arena "
                              + "builds it the first time it opens (RealmTable.Sources)");
            }
        }

        Node2D stage = BuildStage(0f, 6000f * Dp);
        BossCleopastar boss = StageCleo(stage, new Vector2(3000f * Dp, FloorY - 32f * Dp));
        await Ticks(5);
        var hero = Balance.Load<CleopastarNumbers>(CleopastarNumbers.Path);
        FoeStats.LevelStats level = FoeStats.ForLevel(1);
        Expect(Mathf.IsEqualApprox(def.BaseHp, hero.Body.Hp * 3f),
            $"cleopastar's numbers: a realm boss has three times its hero's HP ({def.BaseHp:0} for her {hero.Body.Hp:0})");
        Expect(Mathf.IsEqualApprox(boss.MaxHP, def.BaseHp * level.HpMult) && Mathf.IsEqualApprox(boss.CurrentHP, boss.MaxHP),
            $"cleopastar's numbers: at foe level 1 she has {boss.CurrentHP:0}/{boss.MaxHP:0} HP; her row gives {def.BaseHp * level.HpMult:0}");
        Expect(Mathf.IsEqualApprox(boss.DamageDealtScale, def.DamageScale * level.AtkMult),
            $"cleopastar's numbers: she deals ×{boss.DamageDealtScale:0.00}; her row gives ×{def.DamageScale * level.AtkMult:0.00}");
        Expect(Mathf.IsEqualApprox(BossCleopastar.BossSunCooldownSeconds, 8f) && Mathf.IsEqualApprox(boss.ESkillCooldown.Max, 8f)
               && hero.Skill2.CooldownSec > boss.ESkillCooldown.Max,
            $"cleopastar's notch: the Eye of Ra comes back every 8 s (her file says {BossCleopastar.BossSunCooldownSeconds}, her body {boss.ESkillCooldown.Max}; the hero's {hero.Skill2.CooldownSec})");
        Expect(Mathf.IsEqualApprox(boss.ShiftCooldown.Max, hero.Skill1.CooldownSec),
            $"cleopastar's numbers: everything but her notch is the hero's — Nut's Decree every {boss.ShiftCooldown.Max} s, the hero's {hero.Skill1.CooldownSec} s");
        Expect(def.Ammo.Capacity == hero.Magazine.Capacity && Mathf.IsEqualApprox(def.Ammo.ReloadDelaySec, hero.Magazine.ReloadDelaySec),
            $"cleopastar's numbers: her Glows are the hero's ({def.Ammo.Capacity} on {def.Ammo.ReloadDelaySec} s, the hero's {hero.Magazine.Capacity} on {hero.Magazine.ReloadDelaySec} s)");
        Expect(Mathf.IsEqualApprox(boss.MoveSpeed, Units.Px(hero.Body.MoveSpeedMps)),
            $"cleopastar's numbers: her speed is the hero's ({M(boss.MoveSpeed)} m/s, the hero's {hero.Body.MoveSpeedMps} m/s; her row slows her pace, not her kit)");
        Expect(boss.MaxStars == hero.Ba.MaxStars && Mathf.IsEqualApprox(CleoFile.Ult.Laser.Damage, hero.Ult.Laser.Damage)
               && Mathf.IsEqualApprox(CleoFile.Shots.Sun.Flare.Damage, hero.Shots.Sun.Flare.Damage),
            $"cleopastar's numbers: her stars' cap, her laser and her sun's flare are the hero's ({boss.MaxStars} stars)");
        foreach (string rule in new[] { "star", "decree", "sun", "flare", "ult", "laser", "dive", "ride", "flee", "approach", "vault" })
            Expect(Rule(boss, rule) != null, $"cleopastar's numbers: her brain must carry the rule '{rule}'");
        GD.Print($"  boss     cleopastar     {boss.MaxHP:0} HP at foe level 1 (three times her {hero.Body.Hp:0}) · ×{boss.DamageDealtScale:0.00} damage · the Eye of Ra every {boss.ESkillCooldown.Max:0} s (the hero's {hero.Skill2.CooldownSec:0}) · the hero's {hero.Magazine.Capacity} Glows, stars and {hero.Body.MoveSpeedMps:0} m/s");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- her reach, her tell, her stars

    /// <summary>A player 26 m off on the flat: she closes to her reach, waits her tell and throws a star at them;
    /// her stars are on the Foe side and hurt the player. A player's Cleopastar set down by them then adopts none
    /// of them (a Tab-in body takes only her own side's stars).</summary>
    private async Task CleoStarsAndTell()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(26f));
        BossCleopastar boss = StageCleo(stage, at);
        float hp = player.CurrentHP;
        int tick = 0, reached = -1, thrown = -1, hurt = -1;
        float acrossAtThrow = -1f, damage = 0f, clockAtThrow = -1f;
        double framesAtThrow = -1;
        var watch = new TellWatch();
        void Heard(Cue cue)
        {
            if (thrown >= 0 || !ReferenceEquals(cue.Source, boss) || cue.Action != "ba.shot") return;
            thrown = tick;
            acrossAtThrow = Mathf.Abs(boss.GlobalPosition.X - player.GlobalPosition.X);
            clockAtThrow = boss.TellProgress;
            framesAtThrow = _frameSeconds;
        }
        void Landed(HitCue hit)
        {
            if (hurt >= 0 || !ReferenceEquals(hit.Victim, player) || hit.AttackAction != "ba.star") return;
            hurt = tick;
            damage = hit.Damage;
        }
        CueBus.Raised += Heard;
        CueBus.HitLanded += Landed;
        int foeSide = 0, mine = 0;
        try
        {
            for (; tick < 60 * 8 && hurt < 0; tick++)
            {
                await Ticks(1);
                if (reached < 0 && Mathf.Abs(boss.GlobalPosition.X - player.GlobalPosition.X) <= Units.Px(BossCleopastar.ReachAcrossMetres)) reached = tick;
                if (thrown < 0) watch.Sample(boss.TellProgress, tick, _frameSeconds);
                if (boss.StarInFlight is { } star)
                {
                    mine++;
                    if (star.Side == CombatSide.Foe && star.RewindSide == CombatSide.Foe) foeSide++;
                }
            }
        }
        finally
        {
            CueBus.Raised -= Heard;
            CueBus.HitLanded -= Landed;
        }
        int seen = watch.Seen;
        Expect(reached >= 0 && reached < 60 * 3, $"cleopastar's rules: a player 26 m off on the flat was not in her reach within 3 s (at {reached * Tick:0.0} s)");
        Expect(thrown >= 0, "cleopastar's rules: with a player in her reach she never threw a star");
        if (thrown >= 0 && seen >= 0)
        {
            ExpectTell("cleopastar's rules", "threw", BossCleopastar.TellSeconds, watch, clockAtThrow, framesAtThrow);
            Expect(acrossAtThrow >= Units.Px(BossCleopastar.KeepAwayMetres),
                $"cleopastar's rules: she threw from {M(acrossAtThrow)} m; she keeps a player at least {BossCleopastar.KeepAwayMetres} m off");
        }
        Expect(mine > 0 && foeSide == mine, $"cleopastar's rules: her stars must fight on the Foe side ({foeSide} of {mine} ticks seen in flight did)");
        float blast = CleoFile.Shots.Star.Damage * boss.DamageDealtScale;
        Expect(hurt >= 0 && player.CurrentHP < hp, "cleopastar's rules: her stars never hurt a player standing in her reach");
        Expect(hurt < 0 || Mathf.Abs(damage - blast) < 0.6f,
            $"cleopastar's rules: her star's blast dealt {damage:0.0}; her kit's {CleoFile.Shots.Star.Damage:0} × her damage scale {boss.DamageDealtScale:0.00} is {blast:0.0}");

        // The player's Cleopastar, set down while her stars are out, takes none of them for hers.
        for (int i = 0; i < 60 * 3 && boss.Stars.Count == 0; i++) await Ticks(1);
        int hersOut = boss.Stars.Count;
        var mirror = Spawn<Cleopastar>(stage, CleopastarScene, new Vector2(at.X - Units.Px(30f), FloorY - 32f * Dp));
        mirror.UseControls(new VirtualPad());
        await Ticks(2);
        Expect(hersOut >= 1 && mirror.Side == CombatSide.Player && mirror.Stars.Count == 0,
            $"cleopastar's sides: a player's Cleopastar set down with {hersOut} of the boss's stars out adopted {mirror.Stars.Count} of them");
        GD.Print($"  boss     cleo reach     a player 26 m off: in her reach at {reached * Tick:0.0} s · her first star {(thrown >= 0 && seen >= 0 ? (thrown - seen) * Tick : -1f):0.00} s after (her tell clock {clockAtThrow:0.00} s, the decision before {watch.BeforeStrike(clockAtThrow):0.00} s), from {M(acrossAtThrow)} m · Foe-side in flight · first star hit at {hurt * Tick:0.0} s for {damage:0.0} · a player's Cleopastar adopted {mirror.Stars.Count} of her {hersOut}");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- keeping away

    /// <summary>A player set down 3 m from her, Shift and E away: she backs off past her keep-away line.</summary>
    private async Task CleoKeepAway()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        BossCleopastar boss = StageCleo(stage, at);
        await Ticks(10);
        CharacterController player = StillPlayer(stage, boss.GlobalPosition.X - Units.Px(3f));
        player.Invincible = true;
        float fromX = boss.Feet.X;
        int clear = -1;
        for (int i = 0; i < 60 * 5 && clear < 0; i++)
        {
            await Ticks(1);
            if (boss.GlobalPosition.DistanceTo(player.GlobalPosition) - player.HitRadius >= Units.Px(BossCleopastar.KeepAwayMetres)) clear = i + 1;
        }
        Expect(clear >= 0 && clear < 60 * 4, $"cleopastar's rules: a player 3 m off, she did not back away past {BossCleopastar.KeepAwayMetres} m within 4 s ({(clear >= 0 ? clear * Tick : -1f):0.0} s)");
        Expect(boss.Feet.X > fromX, "cleopastar's rules: backing away from a player on her left, she must go right");
        GD.Print($"  boss     cleo away      a player 3 m off: past {BossCleopastar.KeepAwayMetres} m in {clear * Tick:0.0} s ({Rule(boss, "flee")?.Starts ?? 0} flee)");
        await Strike(stage);
    }

    /// <summary>Backed against the stage's wall with a player 4 m off: she jumps, and then vaults over the player
    /// to the open side.</summary>
    private async Task CleoCornered()
    {
        float wall = 6000f * Dp;
        Node2D stage = BuildStage(0f, wall);
        BossCleopastar boss = StageCleo(stage, new Vector2(wall - Units.Px(3f), FloorY - 32f * Dp));
        await Ticks(5);
        StandAt(boss, new Vector2(wall - Units.Px(1.5f), FloorY));
        CharacterController player = StillPlayer(stage, wall - Units.Px(5f));
        player.Invincible = true;
        int over = -1;
        var legs = new VaultWatch();
        for (int i = 0; i < 60 * 6 && (over < 0 || !boss.IsOnFloor()); i++)
        {
            await Ticks(1);
            legs.Sample(boss);
            if (over < 0 && boss.Feet.X < player.GlobalPosition.X - Units.Px(1f)) over = i + 1;
        }
        Expect(over >= 0, $"cleopastar's rules: cornered against a wall by a player 4 m off, she never got past them (her feet {M(wall - boss.Feet.X)} m from the wall)");
        Expect((Rule(boss, "vault")?.Starts ?? 0) >= 1, "cleopastar's rules: cornered, she must vault (the vault rule never started)");
        Expect(legs.Flew && legs.LetGoTo == null,
            $"cleopastar's rules: her vault must hold her legs until she lands (it held them in the air: {legs.Flew}; it let them go in the air to: {legs.LetGoTo ?? "none"})");
        GD.Print($"  boss     cleo corner    a wall at her back, a player 4 m off: over them in {over * Tick:0.0} s ({Rule(boss, "vault")?.Starts ?? 0} vault)");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- Nut's Decree

    /// <summary>A player on a ledge 6 m up and 13 m off, whom her stars fly through: a star of hers comes to rest
    /// by them (falling slowly through the ledge). They step 8 m along it and Shift is made ready: she sends the
    /// star gliding at them, and the glide hurts them.</summary>
    private async Task CleoDecree()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        float ledgeTop = FloorY - Units.Px(6f);
        AddLedge(stage, new Rect2(at.X - Units.Px(24f), ledgeTop, Units.Px(14f), 12f * Dp));
        CharacterController player = StillPlayer(stage, at.X - Units.Px(13f));
        player.GlobalPosition = new Vector2(at.X - Units.Px(13f), ledgeTop - 32f * Dp);
        player.SetSpawnPoint(player.GlobalPosition);
        player.Invincible = true;
        Untouchable(player, true);
        BossCleopastar boss = StageCleo(stage, at);
        int resting = 0;
        for (int i = 0; i < 60 * 8 && resting < 1; i++)
        {
            await Ticks(1);
            resting = CleoResting(boss);
        }
        Expect(resting >= 1, $"cleopastar's decree: thrown at a player her stars fly through, {resting} of her stars came to rest in 8 s");

        // Set down 8 m along the ledge first, and only then seen by her stars again: the physics server still
        // has a body that was just moved where it was, and a star's trigger would go off on that.
        StandAt(player, new Vector2(at.X - Units.Px(21f), ledgeTop));
        await Ticks(2);
        Untouchable(player, false);
        player.Invincible = false;
        float hp = player.CurrentHP;
        int tick = 0, decreed = -1, glided = -1;
        float damage = 0f;
        void Landed(HitCue hit)
        {
            if (glided >= 0 || !ReferenceEquals(hit.Victim, player) || hit.AttackAction != "s1.glide") return;
            glided = tick;
            damage = hit.Damage;
        }
        CueBus.HitLanded += Landed;
        ReadyCleo(boss, shift: true, sun: false);
        int before = boss.DecreesCast;
        try
        {
            for (; tick < 60 * 4 && glided < 0; tick++)
            {
                await Ticks(1);
                if (decreed < 0 && boss.DecreesCast > before) decreed = tick;
            }
        }
        finally
        {
            CueBus.HitLanded -= Landed;
        }
        float most = CleoFile.Shots.Star.Glide.MaxDamage * boss.DamageDealtScale;
        Expect(decreed >= 0 && decreed < 60, $"cleopastar's decree: with {resting} star(s) at rest and Shift ready, she did not cast Nut's Decree within 1 s ({decreed * Tick:0.00} s)");
        Expect(glided >= 0 && player.CurrentHP < hp, "cleopastar's decree: her gliding stars never hurt the player they were sent at");
        Expect(glided < 0 || (damage > 0f && damage <= most + 0.6f),
            $"cleopastar's decree: a glide dealt {damage:0.0}; her kit's most is {CleoFile.Shots.Star.Glide.MaxDamage:0} × {boss.DamageDealtScale:0.00} = {most:0.0}");
        Expect(ShiftCdOf(boss) > 0f, "cleopastar's decree: casting it must put Nut's Decree on its cooldown");
        GD.Print($"  boss     cleo decree    {resting} star(s) at rest, the player stepped 8 m along their ledge: Decree {decreed * Tick:0.00} s after Shift was ready · first glide hit {glided * Tick:0.00} s, {damage:0.0}");
        await Strike(stage);
    }

    private static float ShiftCdOf(BossCleopastar boss) => boss.ShiftCooldown.Remaining;

    // ---------------------------------------------------------------- the Eye of Ra

    /// <summary>A player 13 m off her stars fly through, E ready: a star of hers comes to rest by them and she
    /// makes it a sun; it holds them, and she flares it — every tick hurts them.</summary>
    private async Task CleoSun()
    {
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(13f));
        Untouchable(player, true);
        BossCleopastar boss = StageCleo(stage, at, shift: false, sun: true);
        float hp = player.CurrentHP;
        int tick = 0, made = -1, flared = -1, ticks = 0;
        float tickDamage = 0f, sunToPlayer = -1f, perTick = 0f;
        CombatSide sunSide = CombatSide.Player;
        void Landed(HitCue hit)
        {
            if (!ReferenceEquals(hit.Victim, player) || hit.AttackAction != "s2.flare") return;
            if (ticks++ > 0) return;
            tickDamage = hit.Damage;
            perTick = (boss.Sun?.DamagePerTick ?? 0f) * boss.DamageDealtScale;
        }
        CueBus.HitLanded += Landed;
        try
        {
            for (; tick < 60 * 10 && (flared < 0 || ticks < 4); tick++)
            {
                await Ticks(1);
                if (made < 0 && boss.Sun is { } sun)
                {
                    made = tick;
                    sunSide = sun.Side;
                    sunToPlayer = sun.GlobalPosition.DistanceTo(player.GlobalPosition);
                }
                if (flared < 0 && boss.FlaresCast > 0) flared = tick;
            }
        }
        finally
        {
            CueBus.HitLanded -= Landed;
        }
        Expect(made >= 0, "cleopastar's sun: with E ready and her star at rest by the player, she never made a sun");
        Expect(made < 0 || sunSide == CombatSide.Foe, "cleopastar's sun: her sun must fight on the Foe side");
        Expect(made < 0 || sunToPlayer <= Units.Px(4f), $"cleopastar's sun: she made it {M(sunToPlayer)} m from the player; it must be the star by them");
        Expect(flared >= 0, "cleopastar's sun: holding the player in its grip, she never flared it");
        Expect(ticks >= 4 && player.CurrentHP < hp, $"cleopastar's sun: its flare hit the player {ticks} times; it ticks four");
        Expect(ticks == 0 || Mathf.Abs(tickDamage - perTick) < 0.6f,
            $"cleopastar's sun: a flare tick dealt {tickDamage:0.0}; her sun's tick at its level × her damage scale is {perTick:0.0}");
        Expect(ESkillCdOf(boss) > 0f, "cleopastar's sun: making it must put the Eye of Ra on its cooldown");
        GD.Print($"  boss     cleo sun       her star by the player became a sun at {made * Tick:0.0} s, {M(sunToPlayer)} m from them · flared at {flared * Tick:0.0} s · {ticks} ticks, the first {tickDamage:0.0}");
        await Strike(stage);
    }

    private static float ESkillCdOf(BossCleopastar boss) => boss.ESkillCooldown.Remaining;

    // ---------------------------------------------------------------- the Duat Gate

    /// <summary>Her ring full and a player 12 m off: she opens the gate across at them and dives in; riding her
    /// Duat she lays lasers through her way out at the player, who takes them; she comes out through a white hole
    /// and her five stars burst from it.</summary>
    private async Task CleoUlt()
    {
        // Her arena builds her realms before the fight from her own row (RealmTable.Sources, T50 §8), and so does this
        // stage; her gate must then open the Duat in that space. One built at the gate is a hitch (v0.21.4).
        _realmSpaces.Prepare(RealmTable.SourcesOf(BossTable.CleopastarId), RealmMain);
        int spacesBefore = _realmSpaces.Spaces.Count;
        Node2D stage = BuildStage(0f, 6000f * Dp);
        var at = new Vector2(3000f * Dp, FloorY - 32f * Dp);
        CharacterController player = StillPlayer(stage, at.X - Units.Px(12f));
        BossCleopastar boss = StageCleo(stage, at);
        boss.GainUltCharge(boss.MaxUltCharge);
        float hp = player.CurrentHP;
        int tick = 0, opened = -1, inside = -1, outside = -1, lasered = -1, burst = -1;
        float laserDamage = 0f;
        CombatSide holeSide = CombatSide.Player;
        void Heard(Cue cue)
        {
            if (burst < 0 && ReferenceEquals(cue.Source, boss) && cue.Action == "ult.burst") burst = tick;
        }
        void Landed(HitCue hit)
        {
            if (lasered >= 0 || !ReferenceEquals(hit.Victim, player) || hit.AttackAction != "ult.laser") return;
            lasered = tick;
            laserDamage = hit.Damage;
        }
        CueBus.Raised += Heard;
        CueBus.HitLanded += Landed;
        try
        {
            for (; tick < 60 * 8 && (outside < 0 || lasered < 0 || burst < 0); tick++)
            {
                await Ticks(1);
                if (opened < 0 && boss.Blackhole is { } hole)
                {
                    opened = tick;
                    holeSide = hole.Side;
                }
                if (inside < 0 && boss.Duat != null) inside = tick;
                if (inside >= 0 && outside < 0 && boss.Duat == null) outside = tick;
            }
        }
        finally
        {
            CueBus.Raised -= Heard;
            CueBus.HitLanded -= Landed;
        }
        float laser = CleoFile.Ult.Laser.Damage * boss.DamageDealtScale;
        Expect(opened >= 0 && opened < 60, $"cleopastar's gate: with her ring full and the player 12 m off she did not open the Duat Gate within 1 s ({opened * Tick:0.00} s)");
        Expect(opened < 0 || holeSide == CombatSide.Foe, "cleopastar's gate: her blackhole must be on the Foe side");
        Expect(inside >= 0 && inside - opened < 60 * 2, $"cleopastar's gate: she did not dive into her hole within 2 s of opening it ({(inside - opened) * Tick:0.00} s)");
        Expect(boss.LasersPressed >= 1 && lasered >= 0 && player.CurrentHP < hp, $"cleopastar's gate: riding her Duat she pressed {boss.LasersPressed} laser(s), and none hurt the player standing still");
        Expect(lasered < 0 || Mathf.Abs(laserDamage - laser) < 0.6f,
            $"cleopastar's gate: her laser dealt {laserDamage:0.0}; her kit's {CleoFile.Ult.Laser.Damage:0} × {boss.DamageDealtScale:0.00} is {laser:0.0}");
        Expect(outside >= 0, "cleopastar's gate: she never came out of her Duat");
        Expect(burst >= 0, "cleopastar's gate: coming out, her stars never burst from the white hole");
        Expect(_realmSpaces.Spaces.Count == spacesBefore,
            $"cleopastar's gate: her Duat must open in the space her arena built from her row before the fight, not be built at the gate ({_realmSpaces.Spaces.Count - spacesBefore} built then; RealmTable.Sources)");
        GD.Print($"  boss     cleo gate      ring full, a player 12 m off: gate at {opened * Tick:0.00} s, inside at {inside * Tick:0.00} s · {boss.LasersPressed} laser press(es), the first hit at {lasered * Tick:0.00} s for {laserDamage:0.0} · out at {outside * Tick:0.00} s, her stars burst at {burst * Tick:0.00} s");
        await Strike(stage);
    }

    // ---------------------------------------------------------------- the fight

    private async Task CleoFights()
    {
        BossDef def = BossTable.Cleopastar;
        var maps = new List<MapCreation.Runtime.CombatMapSelection>();
        foreach (MapCreation.Runtime.CombatMapSelection map in MapCreation.Runtime.CombatMapCatalog.CandidatesFor(
                     def.WorldAbbr, 4, MissionType.Boss, MapCreation.Data.CombatMapTerrain.SeaLevel, includeUserMaps: false))
            if (map.Document.Goals.Contains(MapCreation.Data.CombatMapGoals.Boss)) maps.Add(map);
        Expect(maps.Count >= 1, $"cleopastar's fight: Starland's 4-1 is dealt {maps.Count} boss arena(s); it has one (the Starfield)");
        foreach (MapCreation.Runtime.CombatMapSelection map in maps) await CleoFight(def, map);
    }

    private async Task CleoFight(BossDef def, MapCreation.Runtime.CombatMapSelection map)
    {
        string where = $"cleopastar's fight on {map.Document.Name}";
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Boss;
        arena.DebugNodeLevel = 4;
        arena.DebugBossId = def.Id;
        arena.DebugCombatMapPath = map.AbsolutePath;
        arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(arena);

        BossCleopastar boss = null;
        for (int i = 0; i < 60 * 3 && boss == null; i++)
        {
            await Ticks(1);
            foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.EnemyGroup))
                if (node is BossCleopastar found) boss = found;
        }
        CharacterController player = CharacterController.LocalPlayer;
        Expect(arena.BossId == def.Id, $"{where}: the arena fields '{arena.BossId}', not BOSS Cleopastar");
        Expect(boss != null, $"{where}: no BOSS Cleopastar was staged");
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
            // Hers: she swung it, or one of her shots did after she was gone from it.
            if (!ReferenceEquals(hit.Attacker, boss) && hit.AttackOwner != CleoStar.CueOwner) return;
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
        int stars = boss.StarsThrown;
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
        int flees = Rule(boss, "flee")?.Starts ?? 0, vaults = Rule(boss, "vault")?.Starts ?? 0;
        Expect(stars >= 1, $"{where}: standing in her reach, the player must see her throw (stars {stars})");
        Expect(flees >= 1, $"{where}: a player running at her must be kept off — she backs away (flee {flees})");
        player.Invincible = false;

        // Beating her resolves the mission and recruits Cleopastar.
        ICombatTarget target = boss;
        for (int i = 0; i < 400 && GodotObject.IsInstanceValid(boss) && !boss.IsDefeated; i++)
        {
            if (boss.Duat == null) target.TakeHit(new HitInfo(60f), player.GlobalPosition);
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

        GD.Print($"  boss     cleo fight     {map.Document.Name}: opens {M(opened)} m from the player on the farthest perch · first hurts them after {hurt * Tick:0.0} s ({first}) · stars by then and 5 s more {stars} · decrees {boss.DecreesCast}, suns {boss.SunsMade}, flares {boss.FlaresCast}, gates {boss.GatesOpened} · a player running at her 8 s: flee {flees}, vault {vaults}");

        GetTree().Paused = false;
        arena.QueueFree();
        await Ticks(2);
    }
}
