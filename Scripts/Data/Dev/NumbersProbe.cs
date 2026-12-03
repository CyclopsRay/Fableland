using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Fableland.Data;

namespace Fableland.DataDev;

/// <summary>
/// The refactor's witness (T60 §6.1): builds every fighter and foe scene, lets each run its own
/// <c>_Ready</c>, and prints the numbers it ended up with — one <c>who key=value</c> line each,
/// in a fixed order — plus the shared tables (<see cref="FoeStats"/>, the magazines) and every
/// kit whose numbers have moved, under its old names. Run it before a move and after: the two
/// outputs must be identical, line for line. It writes nothing, never <c>user://</c>.
///
/// <code>Godot --headless --path . res://Scenes/Dev/NumbersProbe.tscn > before.txt</code>
///
/// A kit session adds its kit's lines to <see cref="KitLines"/> before its move (from the old
/// table, under the old names) and keeps them printing the same names after (from the file).
/// </summary>
public partial class NumbersProbe : Node
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private readonly List<string> _lines = new();

    private static readonly string[] FighterScenes =
    {
        "res://Scenes/Pomegraknight.tscn", "res://Scenes/PumpKing.tscn", "res://Scenes/Cleopastar.tscn",
        "res://Scenes/Pixolotl.tscn", "res://Scenes/SifuPangda.tscn",
    };

    private static readonly string[] FoeScenes =
    {
        "res://Scenes/Foes/CrabFoe.tscn", "res://Scenes/Foes/SeagullFoe.tscn", "res://Scenes/Missions/BossCrab.tscn",
    };

    public override async void _Ready()
    {
        try
        {
            var stage = new Node2D { Name = "Stage" };
            AddChild(stage);
            var seen = new HashSet<string>();
            foreach (string path in FighterScenes) Fighter(stage, path, seen);
            foreach (BossDef row in BossTable.All) Fighter(stage, row.ScenePath, seen);
            foreach (string path in FoeScenes) Foe(stage, path);
            Poop();
            Tables();
            KitLines();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        catch (Exception e)
        {
            _lines.Add("ERROR probe threw: " + e.Message);
        }
        foreach (string line in _lines) GD.Print(line);
        GD.Print($"NumbersProbe: {_lines.Count} lines");
        GetTree().Quit(0);
    }

    private void Fighter(Node stage, string scenePath, HashSet<string> seen)
    {
        if (string.IsNullOrEmpty(scenePath) || !seen.Add(scenePath)) return;
        if (!ResourceLoader.Exists(scenePath)) { _lines.Add($"ERROR {scenePath}: no such scene"); return; }
        Node node = ResourceLoader.Load<PackedScene>(scenePath).Instantiate();
        if (node is not CharacterController body) { node.Free(); return; }
        stage.AddChild(body);   // _Ready, InitCharacter
        string who = "fighter " + System.IO.Path.GetFileNameWithoutExtension(scenePath);
        Add(who, "body.hp", body.MaxHP);
        Add(who, "body.lives", body.MaxLives);
        Add(who, "body.moveSpeedMps", body.MoveSpeed / Units.PixelsPerMeter);
        Add(who, "body.maxJumps", body.MaxJumps);
        Add(who, "body.jumpCooldownSec", body.JumpCooldown);
        Add(who, "body.coyoteTimeSec", body.CoyoteTime);
        Add(who, "body.groundAccelMps2", body.GroundAccel / Units.PixelsPerMeter);
        Add(who, "body.airAccelMps2", body.AirAccel / Units.PixelsPerMeter);
        Add(who, "body.groundFrictionMps2", body.GroundFriction / Units.PixelsPerMeter);
        Add(who, "body.airFrictionMps2", body.AirFriction / Units.PixelsPerMeter);
        Add(who, "body.externalDampingMps2", body.ExternalDamping / Units.PixelsPerMeter);
        Add(who, "body.ultChargeMax", body.MaxUltCharge);
        Add(who, "body.ultChargePerDamageDealt", body.UltChargeDealtRate);
        Add(who, "body.ultChargePerDamageTaken", body.UltChargeReceivedRate);
        Add(who, "code.jumpVelocity", body.JumpVelocity);
        Add(who, "code.gravity", body.Gravity);
        Add(who, "code.hitRadius", body.HitRadius);
        CharacterAmmoDef ammo = (typeof(CharacterController).GetProperty("Ammo", Any)?.GetValue(body) as AmmoController)?.Definition;
        if (ammo == null) _lines.Add($"{who} magazine=none");
        else
        {
            Add(who, "magazine.capacity", ammo.Capacity);
            Add(who, "magazine.reloadSize", ammo.ReloadSize);
            Add(who, "magazine.reloadDelaySec", ammo.ReloadDelaySec);
            Add(who, "magazine.repeatReloadWhileMissing", ammo.RepeatReloadWhileMissing);
            Add(who, "magazine.baseAttackIntervalSec", ammo.BaseAttackIntervalSec);
            Add(who, "magazine.respawnMode", ammo.RespawnMode);
        }
        body.QueueFree();
    }

    private void Foe(Node stage, string scenePath)
    {
        if (!ResourceLoader.Exists(scenePath)) { _lines.Add($"ERROR {scenePath}: no such scene"); return; }
        var foe = ResourceLoader.Load<PackedScene>(scenePath).Instantiate<BaseFoe>();
        stage.AddChild(foe);   // _Ready, InitFoe, Init(1)
        string who = "foe " + System.IO.Path.GetFileNameWithoutExtension(scenePath);
        foreach (string field in new[]
                 {
                     "BaseHP", "BaseDamage", "BaseMoveSpeed", "Gravity", "UseGravity", "ContactRange", "ContactCooldown",
                     "ContactKnockback", "ContactStun", "HasContactDamage", "FootOffset", "BurnDamagePerSecond",
                     "HitRadius", "ExternalDamping", "SightInterval", "MoveSpeed",
                 })
        {
            object value = typeof(BaseFoe).GetField(field, Any)?.GetValue(foe);
            _lines.Add($"{who} {field}={Show(value)}");
        }
        Add(who, "MaxHP", foe.MaxHP);
        if (foe is SeagullFoe) SeagullOldNames(who);
        foe.QueueFree();
    }

    /// <summary>The gull's old constants (until v0.16), under their old names, from its file.</summary>
    private void SeagullOldNames(string who)
    {
        SeagullNumbers gull = Balance.Load<SeagullNumbers>(SeagullNumbers.Path);
        _lines.Add($"{who} static.DashSpeed={Show(Units.Px(gull.Skill2.SpeedMps))}");
        _lines.Add($"{who} static.PlayerGroundAccelDefault={Show(Units.Px(Balance.Section<BodyNumbers>(SharedFighterNumbers.Path, "body").GroundAccelMps2))}");
        _lines.Add($"{who} static.PoopCooldown={Show(gull.Skill1.CooldownSec)}");
        _lines.Add($"{who} static.PoopBaseDamage={Show(gull.Skill1.Damage)}");
        _lines.Add($"{who} static.DashCooldown={Show(gull.Skill2.CooldownSec)}");
        _lines.Add($"{who} static.DashTelegraph={Show(gull.Skill2.TelegraphSec)}");
        _lines.Add($"{who} static.DashDuration={Show(gull.Skill2.DurationSec)}");
        _lines.Add($"{who} static.DashBaseDamage={Show(gull.Skill2.Damage)}");
    }

    /// <summary>A poop placed with no gull (it reads the gull's file in _Ready), under its old export names.</summary>
    private void Poop()
    {
        var poop = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/Poop.tscn").Instantiate<PoopProjectile>();
        AddChild(poop);
        SeagullPoop n = poop.Numbers;
        _lines.Add($"poop FallGravity={Show(poop.FallGravity)}");
        _lines.Add($"poop LingerTime={Show(n.LingerSec)}");
        _lines.Add($"poop Lifetime={Show(typeof(PoopProjectile).GetField("_life", Any)?.GetValue(poop))}");
        _lines.Add($"poop LingerBox={Show(new Vector2(Units.Px(n.PuddleWidthM), Units.Px(n.PuddleHeightM)))}");
        _lines.Add($"poop _damage={Show(typeof(PoopProjectile).GetField("_damage", Any)?.GetValue(poop))}");
        poop.Free();
    }

    private void Tables()
    {
        for (int level = 0; level <= 9; level++)
        {
            FoeStats.LevelStats s = FoeStats.ForLevel(level);
            _lines.Add($"foeLevels ForLevel({level})={s.Level} hp×{Show(s.HpMult)} atk×{Show(s.AtkMult)} spd×{Show(s.SpdMult)}"
                + $" aggro={FoeStats.HasAggro(level)} sight+={FoeStats.HasImprovedSight(level)}"
                + $" s1={FoeStats.HasSkill1(level)} s2={FoeStats.HasSkill2(level)} name={FoeStats.DifficultyName(level)}");
        }
        var days = new List<string>();
        for (int day = -1; day <= 50; day++) days.Add($"{day}:{FoeStats.LevelForDay(day)}");
        _lines.Add("foeLevels LevelForDay " + string.Join(" ", days));
        _lines.Add($"foeLevels EvolveHp(30,70,1,1.2)={Show(BaseFoe.EvolveHp(30f, 70f, 1f, 1.2f))} EvolveHp(70,70,1,1.2)={Show(BaseFoe.EvolveHp(70f, 70f, 1f, 1.2f))}");
        foreach (string id in new[] { "Pomegraknight", "PumpKing", "Cleopastar", "Pixolotl", "Sifu Pangda" })
        {
            if (!CharacterTable.TryGetAmmo(id, out CharacterAmmoDef def)) { _lines.Add($"table {id} ammo=none"); continue; }
            _lines.Add($"table {id} ammo {def.CharacterId} {def.Capacity} {def.ReloadSize} {Show(def.ReloadDelaySec)} "
                + $"{def.RepeatReloadWhileMissing} {Show(def.BaseAttackIntervalSec)} {def.RespawnMode}");
        }
    }

    /// <summary>Every kit whose numbers moved, under its old names: the before half reads the
    /// old table, the after half maps the file back onto the same names.</summary>
    private void KitLines()
    {
        // Numbers that were literals inside the crab's code (v0.16): printed from its file, to
        // read against the literals its commit replaced.
        CrabNumbers crab = Balance.Load<CrabNumbers>(CrabNumbers.Path);
        _lines.Add($"kit Crab sight {Show(crab.Sight.IntervalSec)}s {Show(crab.Sight.WidthM)}×{Show(crab.Sight.HeightM)} m, improved {Show(crab.Sight.Improved.WidthM)}×{Show(crab.Sight.Improved.HeightM)} m");
        _lines.Add($"kit Crab softShell {Show(crab.Passive.SoftShell.ConeDeg)}° ×{Show(crab.Passive.SoftShell.DamageMult)}");
        _lines.Add($"kit Crab spawn {crab.Skill1.Babies} babies, level −{crab.Skill1.LevelDrop} (≥ {crab.Skill1.MinLevel}), ±{Show(crab.Skill1.SpreadM)} m, up {Show(crab.Skill1.LiftM)} m");
        SeagullNumbers gull = Balance.Load<SeagullNumbers>(SeagullNumbers.Path);
        _lines.Add($"kit Seagull sight {Show(gull.Sight.IntervalSec)}s {Show(gull.Sight.RangeM)} m {Show(gull.Sight.ConeDeg)}°, improved {Show(gull.Sight.Improved.RangeM)} m {Show(gull.Sight.Improved.ConeDeg)}°");
        _lines.Add($"kit Seagull flight accel ÷{Show(gull.Flight.TurnAccelDivisor)}, turns at {Show(gull.Flight.PatrolReachM)} m, height ×{Show(gull.Flight.HeightReturnPerSec)}/s");
        _lines.Add($"kit Seagull poop drops {Show(gull.Skill1.DropBelowM)} m below, knockback {Show(gull.Skill1.KnockbackMps)} m/s, stun {Show(gull.Skill1.StunSec)}s");
        _lines.Add($"kit Seagull dash reach +{Show(gull.Skill2.ReachM)} m, knockback {Show(gull.Skill2.KnockbackMps)} m/s, stun {Show(gull.Skill2.StunSec)}s");
        _lines.Add($"kit Crab jump cd {Show(crab.Skill2.CooldownSec)}s, within {Show(crab.Skill2.TriggerRangeM)} m or rise > {Show(crab.Skill2.TriggerRiseShare)} of a jump, apex ≥ {Show(crab.Skill2.MinApexM)} m");
        // Sifu Pangda's old SifuPangdaDef (until v0.16), name by name, from his file.
        SifuPangdaNumbers sifu = Balance.Load<SifuPangdaNumbers>(SifuPangdaNumbers.Path);
        foreach ((string name, object value) in new (string, object)[]
                 {
                     ("BaseHp", sifu.Body.Hp), ("MoveSpeedMps", sifu.Body.MoveSpeedMps), ("MaxJumps", sifu.Body.MaxJumps),
                     ("ChiDamageConversion", sifu.Passive.Chi.ShieldPerDamageDealt), ("ChiShieldCap", sifu.Passive.Chi.ShieldCap),
                     ("CombatInactivityGrace", sifu.Passive.Chi.DecayAfterSec), ("ChiDecayPerSecond", sifu.Passive.Chi.DecayPerSec),
                     ("FuhuPalmStacks", sifu.Ba.Fuhu.Stacks), ("FuhuPalmDamage", sifu.Ba.Fuhu.Damage),
                     ("FuhuPalmWidthM", sifu.Ba.Fuhu.WidthM), ("FuhuPalmHeightM", sifu.Ba.Fuhu.HeightM),
                     ("FuhuPalmStun", sifu.Ba.Fuhu.StunSec), ("FuhuPalmWindup", sifu.Ba.Fuhu.WindupSec),
                     ("FuhuPalmRecovery", sifu.Ba.Fuhu.RecoverySec), ("FuhuPalmLungeDistanceM", sifu.Ba.Fuhu.LungeM),
                     ("FuhuPalmLungeSeconds", sifu.Ba.Fuhu.LungeSec), ("HeliDiveSpeedMps", sifu.Ba.Heli.SpeedMps),
                     ("HeliDiveImpactWidthM", sifu.Ba.Heli.ImpactWidthM), ("HeliDiveImpactHeightM", sifu.Ba.Heli.ImpactHeightM),
                     ("HeliDiveDamage", sifu.Ba.Heli.Damage), ("HeliDiveKnockupMps", sifu.Ba.Heli.KnockupMps),
                     ("HeliDiveStun", sifu.Ba.Heli.StunSec), ("HeliDiveRecovery", sifu.Ba.Heli.RecoverySec),
                     ("FuhuShiftCooldown", sifu.Skill1.Fuhu.CooldownSec), ("FuhuShiftWindup", sifu.Skill1.Fuhu.WindupSec),
                     ("FuhuKickWidthM", sifu.Skill1.Fuhu.WidthM), ("FuhuKickHeightM", sifu.Skill1.Fuhu.HeightM),
                     ("FuhuKickDamage", sifu.Skill1.Fuhu.Damage), ("FuhuKickKnockbackMps", sifu.Skill1.Fuhu.KnockbackMps),
                     ("FuhuKickStun", sifu.Skill1.Fuhu.StunSec), ("HeliShiftCooldown", sifu.Skill1.Heli.CooldownSec),
                     ("HeliDashSpeedMps", sifu.Skill1.Heli.SpeedMps), ("HeliDashDistanceM", sifu.Skill1.Heli.DistanceM),
                     ("HeliDashCheckBoxM", sifu.Skill1.Heli.CheckBoxM), ("HeliDashImpactBoxM", sifu.Skill1.Heli.ImpactBoxM),
                     ("HeliDashDamage", sifu.Skill1.Heli.Damage), ("HeliDashKnockbackMps", sifu.Skill1.Heli.KnockbackMps),
                     ("FuhuECooldown", sifu.Skill2.Fuhu.CooldownSec), ("DrinkDuration", sifu.Skill2.Fuhu.DurationSec),
                     ("DrinkShieldAt", sifu.Skill2.Fuhu.ShieldAtSec), ("DrinkMoveMultiplier", sifu.Skill2.Fuhu.MoveMult),
                     ("HeliECooldown", sifu.Skill2.Heli.CooldownSec), ("BottleSpeedMps", sifu.Skill2.Heli.SpeedMps),
                     ("BottleLifetime", sifu.Skill2.Heli.LifetimeSec), ("BottleRadiusM", sifu.Skill2.Heli.RadiusM),
                     ("BottleDamage", sifu.Skill2.Heli.Damage), ("BottleTrappedSeconds", sifu.Skill2.Heli.TrappedSec),
                 })
            _lines.Add($"kit SifuPangda {name}={Show(value)}");

        // Pixolotl's old PixolotlDef (until v0.16), name by name, from her file — and the one
        // rule of her kit that was a literal (three volleys of bubbles alive at most).
        PixolotlNumbers pixo = PixolotlNumbers.File;
        foreach ((string name, object value) in new (string, object)[]
                 {
                     ("BaseHp", pixo.Body.Hp), ("MoveSpeedMps", pixo.Body.MoveSpeedMps), ("MaxJumps", pixo.Body.MaxJumps),
                     ("FrameInterval", pixo.Passive.Tape.FrameIntervalSec), ("TapeSeconds", pixo.Passive.Tape.LengthSec),
                     ("BubbleDamage", pixo.Shots.Bubble.Damage), ("BubbleSpeedMps", pixo.Shots.Bubble.SpeedMps),
                     ("BubbleDirectionalSeconds", pixo.Shots.Bubble.DirectionalSec), ("BubbleBrakeSeconds", pixo.Shots.Bubble.BrakeSec),
                     ("BubbleRiseSpeedMps", pixo.Shots.Bubble.RiseSpeedMps), ("BubbleVisualDiameterM", pixo.Shots.Bubble.VisualDiameterM),
                     ("BubbleFoeDiameterM", pixo.Shots.Bubble.FoeDiameterM), ("BubbleTerrainDiameterM", pixo.Shots.Bubble.TerrainDiameterM),
                     ("BubbleLifetime", pixo.Shots.Bubble.LifetimeSec), ("BubbleAnglesDeg", pixo.Ba.AnglesDeg),
                     ("BubblePoolVolleys", pixo.Ba.LiveVolleys),
                     ("ShiftCooldown", pixo.Skill1.CooldownSec), ("ShiftScope", pixo.Skill1.ShiftScope),
                     ("ShiftCatchSeconds", pixo.Skill1.CatchSec), ("ShiftMinTapeSeconds", pixo.Skill1.MinTapeSec),
                     ("ShiftRateStart", pixo.Skill1.RateStartMult), ("ShiftRateMax", pixo.Skill1.RateMaxMult),
                     ("ShiftRampSeconds", pixo.Skill1.RampSec), ("ShiftHealShare", pixo.Skill1.HealShare),
                     ("ShiftDamageReduction", pixo.Skill1.DamageReductionShare), ("ShiftArrivalHalfM", pixo.Skill1.Arrive.HalfSideM),
                     ("ShiftDamage", pixo.Skill1.Arrive.Damage), ("ShiftTrapSeconds", pixo.Statuses.Trap.DurationSec),
                     ("ShiftRecovery", pixo.Skill1.RecoverySec),
                     ("ESkillCooldown", pixo.Skill2.CooldownSec), ("ELocalTimeRate", pixo.Skill2.LocalTimeMult),
                     ("EFrameLimit", pixo.Skill2.FrameLimit), ("EMaxRealSeconds", pixo.Skill2.MaxRealSec),
                     ("ArrivalBubbleSeconds", pixo.Arrival.BubbleSec), ("ArrivalBubbleDiameterM", pixo.Arrival.BubbleDiameterM),
                     ("ArrivalSoakStart", pixo.Arrival.SoakStartShare), ("ArrivalCcStunSeconds", pixo.Arrival.CcStunSec),
                     ("ArrivalPopDamage", pixo.Arrival.PopDamage),
                     ("FloatFallGravityScale", pixo.Passive.Float.FallGravityMult), ("HoverHeightM", pixo.Passive.Float.HoverHeightM),
                     ("HoverBobM", pixo.Passive.Float.HoverBobM), ("HoverBobHz", pixo.Passive.Float.HoverBobsPerSec),
                     ("UltRadiusM", pixo.Ult.RadiusM), ("UltCastSeconds", pixo.Ult.CastSec),
                     ("UltWaveSeconds", pixo.Ult.WaveSec), ("UltCatchDamage", pixo.Ult.CatchDamage),
                     ("UltCatchStunSeconds", pixo.Ult.CatchStunSec), ("UltRewindSeconds", pixo.Ult.RewindSec),
                     ("UltHealShare", pixo.Ult.HealShare), ("UltTakesHerSide", pixo.Ult.TakesHerSide),
                 })
            _lines.Add($"kit Pixolotl {name}={Show(value)}");
        _lines.Add($"kit Pixolotl WindsTheTape Pixolotl={CharacterTable.WindsTheTape("Pixolotl")} Pomegraknight={CharacterTable.WindsTheTape("Pomegraknight")}");
        PomegraknightOldNames();
        CleopastarOldNames();
        PumpKingLines();
    }

    private const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

    /// <summary>Pomegraknight's numbers (v0.16), under the old names of her exports and consts:
    /// from her file since her move, in the old units (pixels for a px export), with the consts
    /// that stayed (presentation) read off the code, and the fire patch's drawn scale off a lit one.
    /// The literals her move replaced print last, as added lines.</summary>
    private void PomegraknightOldNames()
    {
        PomegraknightNumbers n = Balance.Load<PomegraknightNumbers>(PomegraknightNumbers.Path);
        PomeTornado tornado = n.Skill1.Tornado;
        foreach ((string name, object value) in new (string, object)[]
                 {
                     ("SlashRange", Units.Px(n.Ba.RangeM)), ("SlashHalfAngle", n.Ba.HalfAngleDeg),
                     ("SlashKnockback", Units.Px(n.Ba.KnockbackMps)), ("SwingPenaltyMult", n.Ba.SwingSlowMult),
                     ("SwingPenaltyDur", n.Ba.SwingSlowSec),
                     ("BlushDuration", n.Skill1.BurnSec), ("BlushCooldown", n.Skill1.CooldownSec),
                     ("TornadoChargeWindow", tornado.WindowSec), ("TornadoDuration", tornado.DurationSec),
                     ("TornadoTick", tornado.TickSec), ("TornadoDamage", tornado.Damage),
                     ("TornadoHalfW", Units.Px(tornado.HalfWidthM)), ("TornadoHalfH", Units.Px(tornado.HalfHeightM)),
                     ("TornadoPush", Units.Px(tornado.PushMps)), ("TornadoDefense", tornado.Defense),
                     ("ESeedSpeed", Units.Px(n.Skill2.SpeedMps)), ("ECooldown", n.Skill2.CooldownSec),
                     ("EConeMinDeg", n.Skill2.ConeMinDeg), ("EConeMaxDeg", n.Skill2.ConeMaxDeg),
                     ("EDrawRange", Units.Px((float)typeof(Pomegraknight).GetField("EDrawRangeM", Static).GetValue(null))),
                     ("LandingRadius", Units.Px(n.Arrival.RadiusM)), ("LandingDamage", n.Arrival.Damage),
                     ("LandingPush", Units.Px(n.Arrival.PushMps)), ("LandingBurn", n.Arrival.BurnSec),
                     ("LandingSelfBurn", n.Arrival.SelfBurnSec),
                     ("UltRadius", Units.Px(n.Ult.RadiusM)), ("UltDamage", n.Ult.Damage), ("UltPush", Units.Px(n.Ult.PushMps)),
                     ("UltBurn", n.Ult.BurnSec), ("UltSelfBurn", n.Ult.SelfBurnSec), ("UltSeeds", n.Ult.Seeds),
                     ("UltConeMinDeg", n.Ult.ConeMinDeg), ("UltConeMaxDeg", n.Ult.ConeMaxDeg),
                     ("_seedsPerWave", n.Skill2.SeedsPerWave),
                     ("ComboDamage", n.Ba.StageDamage), ("BurnComboMult", n.Statuses.Burning.ComboMult),
                 })
            _lines.Add($"kit Pomegraknight {name}={Show(value)}");
        foreach (string name in new[] { "WalkSpeedThresholdMps", "SpinOverEffectsZ" })
            _lines.Add($"kit Pomegraknight {name}={Show(typeof(Pomegraknight).GetField(name, Static)?.GetValue(null))}");
        var pome = ResourceLoader.Load<PackedScene>("res://Scenes/Pomegraknight.tscn").Instantiate<Pomegraknight>();
        AddChild(pome);
        _lines.Add($"kit Pomegraknight BurnImmune={Show(typeof(CharacterController).GetField("BurnImmune", Any)?.GetValue(pome))}");
        pome.Free();

        PomeSeedNumbers s = n.Shots.Seed;
        foreach ((string name, object value) in new (string, object)[]
                 {
                     ("FallGravity", Units.Px(s.GravityMps2)), ("Lifetime", s.LifetimeSec), ("DamageFirst", s.FirstHitDamage),
                     ("DamageSubsequent", s.LaterHitDamage), ("BurnDuration", s.BurnSec),
                 })
            _lines.Add($"kit PomeSeed {name}={Show(value)}");
        var seed = ResourceLoader.Load<PackedScene>("res://Scenes/PomeSeed.tscn").Instantiate<PomeSeed>();
        AddChild(seed);
        _lines.Add($"kit PomeSeed _life={Show(typeof(PomeSeed).GetField("_life", Any)?.GetValue(seed))}");
        seed.Free();

        PomeFirePatchNumbers f = n.Statuses.FirePatch;
        foreach ((string name, object value) in new (string, object)[]
                 {
                     ("HalfWidth", Units.Px(f.HalfWidthM)), ("Height", Units.Px(f.HeightM)), ("Lifetime", f.LifetimeSec),
                     ("TickInterval", f.TickSec), ("BurnSeconds", f.BurnSec), ("MergeDistance", Units.Px(f.MergeM)),
                     ("MaxLive", f.MaxLive),
                 })
            _lines.Add($"kit PomeFirePatch {name}={Show(value)}");
        foreach (string name in new[] { "FadeIn", "FadeOut", "FrameSeconds" })
            _lines.Add($"kit PomeFirePatch {name}={Show(typeof(PomeFirePatch).GetField(name, Static)?.GetValue(null))}");
        PomeFirePatch lit = PomeFirePatch.Ignite(ResourceLoader.Load<PackedScene>("res://Scenes/PomeFirePatch.tscn"),
            this, new Vector2(0f, -100000f), CombatSide.Player, "numbers_probe");
        _lines.Add($"kit PomeFirePatch sprite.scale={Show(typeof(PomeFirePatch).GetField("_baseScale", Any)?.GetValue(lit))}");
        lit?.Free();

        // Literals in her code until v0.16, now keys: read them against the code they replaced.
        _lines.Add($"kit Pomegraknight + skill2.waveGapsSec={Show(n.Skill2.WaveGapsSec)} (were WaitAlive(1.0f), WaitAlive(1.5f))");
        _lines.Add($"kit Pomegraknight + arrival.liftShare={Show(n.Arrival.LiftShare)} ult.liftShare={Show(n.Ult.LiftShare)} (were -0.35f in FireBurst)");
        _lines.Add($"kit PomeSeed + knockback={Show(Units.Px(s.KnockbackMps))} stun={Show(s.StunSec)} (were Units.Px(2.5f), 0.1f)");
    }

    /// <summary>Cleopastar's consts and exports until v0.16, name by name (exports in px, as they
    /// were), from her file: her kit, her star, her sun, her blackhole and its white hole, her
    /// laser. Then the literals that moved with them, to read against the literals replaced.</summary>
    private void CleopastarOldNames()
    {
        CleopastarNumbers n = Balance.Load<CleopastarNumbers>(CleopastarNumbers.Path);
        CleoStarNumbers star = n.Shots.Star;
        CleoSunNumbers sun = n.Shots.Sun;
        foreach ((string name, object value) in new (string, object)[]
                 {
                     ("MoveSpeedMps", n.Body.MoveSpeedMps), ("MaxStars", n.Ba.MaxStars),
                     ("StarSpeed", Units.Px(n.Ba.SpeedMps)), ("StarMinDistance", Units.Px(n.Ba.MinDistanceM)), ("StarMaxDistance", Units.Px(n.Ba.MaxDistanceM)),
                     ("ShiftCooldownSeconds", n.Skill1.CooldownSec), ("SunCooldownSeconds", n.Skill2.CooldownSec),
                     ("RisingShoveRadiusM", n.Arrival.ShoveRadiusM), ("RisingShoveMps", n.Arrival.ShoveMps),
                     ("Star.Lifetime", star.LifeSec), ("Star.HoverDuration", star.HoverSec), ("Star.FallSpeed", Units.Px(star.FallMps)),
                     ("Star.VisualRadius", Units.Px(star.CoreRadiusM)), ("Star.VolumeRadius", Units.Px(star.JumpVolume.RadiusM)),
                     ("Star.TerrainProbeRadius", Units.Px(star.TerrainProbeRadiusM)), ("Star.NormalRadius", Units.Px(star.BlastRadiusM)),
                     ("Star.TerrainCollisionWaiverSeconds", star.TerrainWaiverSec),
                     ("Star.StationaryDamage", star.Damage), ("Star.GlidingMaxDamage", star.Glide.MaxDamage),
                     ("Star.GlideStartSpeed", Units.Px(star.Glide.StartSpeedMps)), ("Star.GlidingMaxSpeed", Units.Px(star.Glide.MaxSpeedMps)),
                     ("Star.GlideRampDuration", star.Glide.RampSec), ("Star.GlideLifetime", star.Glide.LifeSec),
                     ("Star.GlideMaxKnockback", Units.Px(star.Glide.MaxKnockbackMps)), ("Star.CaughtTouchDamage", star.GrazeDamage),
                     ("Sun.StarRangeM", sun.Stars.RangeM), ("Sun.StarPullMps", sun.Stars.PullMps), ("Sun.FoeRangeM", sun.Foes.RangeM),
                     ("Sun.MaxLevel", sun.MaxLevel), ("Sun.StarRangeGrowM", sun.Stars.RangeGrowM),
                     ("Sun.FoeRangeGrowM", sun.Foes.RangeGrowM), ("Sun.FoePullMps", sun.Foes.PullMps),
                     ("Sun.FoePullGrowMps", sun.Foes.PullGrowMps), ("Sun.CoreM", sun.CoreRadiusM), ("Sun.CoreGrowM", sun.CoreGrowM),
                     ("Sun.TickDamage", sun.Flare.Damage), ("Sun.TickDamageGrow", sun.Flare.DamageGrow),
                     ("Sun.TickCount", sun.Flare.Ticks), ("Sun.TickInterval", sun.Flare.TickSec), ("Sun.TickStun", sun.Flare.StunSec),
                     ("Sun.ExecuteBelow", sun.Flare.ExecuteBelowShare), ("Sun.BurstKnockbackMps", sun.Flare.LastTickKnockbackMps),
                     ("Sun.LifeSeconds", sun.LifeSec), ("Sun.RecastAfterSeconds", sun.RecastAfterSec),
                     ("Sun.GlideStartMps", sun.Shot.StartSpeedMps), ("Sun.GlideMaxMps", sun.Shot.MaxSpeedMps),
                     ("Sun.GlideRampSeconds", sun.Shot.RampSec), ("Sun.GlideLifeSeconds", sun.Shot.LifeSec),
                     ("Sun.TriggerMinM", sun.Shot.TriggerMinM), ("Sun.TriggerOverCoreM", sun.Shot.TriggerOverCoreM),
                     ("Sun.TerrainProbeM", sun.Shot.TerrainProbeRadiusM), ("Sun.TerrainWaiverSeconds", sun.Shot.TerrainWaiverSec),
                     ("Sun.FeedAimShare", sun.Shot.FeedAimCoreMult),
                     ("Blackhole.LifeSeconds", n.Ult.LifeSec), ("Blackhole.RadiusM", n.Ult.RadiusM),
                     ("Blackhole.DriftMps", n.Ult.DriftMps), ("Blackhole.SpawnGapM", n.Ult.SpawnGapM),
                     ("Blackhole.WhiteHoleRadiusM", n.Ult.WhiteHole.RadiusM), ("Blackhole.WhiteHoleDamage", n.Ult.WhiteHole.Damage),
                     ("Blackhole.WhiteHoleKnockbackMps", n.Ult.WhiteHole.KnockbackMps),
                     ("Blackhole.BurstStarCount", n.Ult.WhiteHole.BurstStars),
                     ("Laser.WarnSeconds", n.Ult.Laser.WarnSec), ("Laser.HalfWidthM", n.Ult.Laser.HalfWidthM),
                     ("Laser.Damage", n.Ult.Laser.Damage), ("Laser.KnockbackMps", n.Ult.Laser.KnockbackMps),
                 })
            _lines.Add($"kit Cleopastar {name}={Show(value)}");
        // Literals that moved with them (v0.16), each with the literal it replaced.
        _lines.Add($"kit Cleopastar +literal arrival.stars={Show(n.Arrival.Stars)} (was BurstStarCount, 5, shared with the white hole)");
        _lines.Add($"kit Cleopastar +literal star.glide.repeatHitMult={Show(star.Glide.RepeatHitMult)} (was 1, 0.65, 0.30)");
        _lines.Add($"kit Cleopastar +literal star.jumpVolume stagnationIndex={Show(star.JumpVolume.StagnationIndex)} gravityIndex={Show(star.JumpVolume.GravityIndex)} (was 0.1, 0.1)");
        _lines.Add($"kit Cleopastar +literal sun.foes.pullEaseM={Show(sun.Foes.PullEaseM)} (was Units.Px(0.5f))");
        _lines.Add($"kit Cleopastar +literal sun.flare.lingerSec={Show(sun.Flare.LingerSec)} (was + 0.1f)");
        _lines.Add($"kit Cleopastar +literal ult.void stagnationIndex={Show(n.Ult.Void.StagnationIndex)} drag={Show(n.Ult.Void.Drag)} (was 0.95, 30)");
    }

    /// <summary>PumpKing's old consts and exports (until v0.16), name by name, from his file: px for
    /// the old px exports (Units.Px at the use site), metres and seconds as the old consts had them.</summary>
    private void PumpKingLines()
    {
        PumpKingNumbers pk = Balance.Load<PumpKingNumbers>(PumpKingNumbers.Path);
        PumpKingPrison ult = pk.Ult;
        PumpKingHeadNumbers head = pk.Shots.Head;
        foreach ((string name, object value) in new (string, object)[]
                 {
                     ("MaxPumpStacks", pk.Skill2.MaxStacks), ("ShieldPerPump", pk.Skill2.ShieldPerStack), ("PumpInnerCD", pk.Skill2.CooldownSec),
                     ("MaxMoveSpeedPenalty", pk.Skill2.MoveSpeedPenaltyShare), ("SoulFormDuration", pk.Skill1.DurationSec),
                     ("SoulCooldown", pk.Skill1.CooldownSec), ("SoulMoveSpeed", Units.Px(pk.Skill1.SpeedMps)), ("HeadLaunchSpeed", Units.Px(pk.Ba.LaunchSpeedMps)),
                     ("ExplosionRadius", Units.Px(head.Blast.RadiusM)), ("ExplosionDamage", head.Blast.Damage),
                     ("ExplosionKnockback", Units.Px(head.Blast.KnockbackMps)), ("PrisonCastRangeM", ult.CastRangeM),
                     ("UltBlastDamageScale", ult.Recast.BlastDamageMult), ("LandingPumps", pk.Arrival.Pumps),
                     ("Head.MaxFallMps", head.MaxFallMps), ("Head.MaxVerticalSpeed", Units.Px(head.MaxFallMps)),
                     ("Head.Lifetime", head.LifetimeSec), ("Head.ContactDamage", head.ContactDamage),
                     ("Head.VolleyWindowSeconds", head.Volley.WindowSec), ("Head.VolleyShare", head.Volley.DamageShare),
                     ("Prison.WarnSeconds", ult.WarnSec), ("Prison.HoldSeconds", ult.HoldSec),
                     ("Prison.RadiusM", ult.RadiusM), ("Prison.PumpkinEvery", ult.Pumpkins.EverySec),
                     ("Prison.PumpkinCount", (int)(ult.HoldSec / ult.Pumpkins.EverySec)), ("Prison.PumpkinGrowSeconds", ult.Pumpkins.GrowSec),
                     ("Prison.PumpkinMinRadiusM", ult.Pumpkins.MinRadiusM), ("Prison.PumpkinMaxRadiusM", ult.Pumpkins.MaxRadiusM),
                     ("Prison.PumpkinMinDamage", ult.Pumpkins.MinDamage), ("Prison.PumpkinMaxDamage", ult.Pumpkins.MaxDamage),
                     ("Prison.PumpkinMinSpeedMps", ult.Pumpkins.MinSpeedMps), ("Prison.PumpkinMaxSpeedMps", ult.Pumpkins.MaxSpeedMps),
                     ("Prison.PumpkinSpawnShare", ult.Pumpkins.SpawnShare), ("Prison.MouthSeconds", ult.Recast.MouthSec),
                     ("Pumpkin.LifetimeSeconds", ult.Pumpkins.LifetimeSec),
                 })
            _lines.Add($"kit PumpKing {name}={Show(value)}");
    }

    private void Add(string who, string key, object value) => _lines.Add($"{who} {key}={Show(value)}");

    private static string Show(object value) => value switch
    {
        null => "null",
        float f => f.ToString("R", CultureInfo.InvariantCulture),
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        Vector2 v => $"({v.X.ToString("R", CultureInfo.InvariantCulture)}, {v.Y.ToString("R", CultureInfo.InvariantCulture)})",
        float[] a => "[" + string.Join(", ", Array.ConvertAll(a, x => x.ToString("R", CultureInfo.InvariantCulture))) + "]",
        int[] ia => "[" + string.Join(", ", ia) + "]",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };
}
