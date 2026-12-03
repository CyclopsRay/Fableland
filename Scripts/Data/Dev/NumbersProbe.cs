using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Fableland.Bosses;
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
            BossRows();
            BossKitLines();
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
    }

    /// <summary>Every BossTable row's numbers, through BossDef's API (its names never change).</summary>
    private void BossRows()
    {
        foreach (BossDef row in BossTable.All)
        {
            string who = "boss " + row.Id;
            Add(who, "BaseHp", row.BaseHp);
            Add(who, "DamageScale", row.DamageScale);
            Add(who, "KnockbackTaken", row.KnockbackTaken);
            Add(who, "StunTaken", row.StunTaken);
            Add(who, "CooldownScale", row.CooldownScale);
            Add(who, "UltRingPerSecond", row.UltRingPerSecond);
            Add(who, "UltRingPerDamage", row.UltRingPerDamage);
            Add(who, "DecisionSeconds", row.DecisionSeconds);
            CharacterAmmoDef a = row.Ammo;
            _lines.Add($"{who} Ammo={a?.CharacterId} {a?.Capacity} {a?.ReloadSize} {Show(a?.ReloadDelaySec)} {a?.RepeatReloadWhileMissing} {Show(a?.BaseAttackIntervalSec)} {a?.RespawnMode}");
        }
    }

    /// <summary>The zone-6 kits' and their shots' numbers, by their old constant names, sorted.
    /// A constant still in code is read from its field; one that moved to a file is read from
    /// the file through <see cref="MovedBossNumbers"/> (old name → file and key path).</summary>
    private void BossKitLines()
    {
        var lines = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (Type type in new[]
                 {
                     typeof(Ferryman), typeof(ObolCoin), typeof(AsuraWrath), typeof(Vajra), typeof(WrathFireWave),
                     typeof(Mara), typeof(MaraNoose), typeof(OfferingBowl), typeof(WheelOfBecomingField),
                 })
        {
            foreach (FieldInfo f in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (f.FieldType != typeof(float) && f.FieldType != typeof(int) && f.FieldType != typeof(float[])) continue;
                lines[$"{type.Name}.{f.Name}"] = Show(f.GetValue(null));
            }
            foreach (PropertyInfo p in type.GetProperties(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                if (p.PropertyType == typeof(float) || p.PropertyType == typeof(int) || p.PropertyType == typeof(float[]))
                    lines[$"{type.Name}.{p.Name}"] = Show(p.GetValue(null));
        }
        foreach ((string name, string path, string key, float scale) in MovedBossNumbers)
            if (!lines.ContainsKey(name)) lines[name] = Show(Scaled(RawAt(path, key), scale));
        foreach (KeyValuePair<string, string> line in lines) _lines.Add($"bosskit {line.Key}={line.Value}");
        foreach ((string path, string key) in FormerBossLiterals) _lines.Add($"bossliteral {path} {key}={Show(RawAt(path, key))}");
    }

    /// <summary>Old constant → (file, key path, × to the old unit). Filled as each kit moves.</summary>
    private static readonly (string Name, string Path, string Key, float Scale)[] MovedBossNumbers =
    {
        ("Ferryman.SweepRangeM", "Bosses/Ferryman", "ba.rangeM", 1f), ("Ferryman.SweepHalfAngle", "Bosses/Ferryman", "ba.halfAngleDeg", 1f),
        ("Ferryman.SweepDamage", "Bosses/Ferryman", "ba.damage", 1f), ("Ferryman.SweepShoveMps", "Bosses/Ferryman", "ba.shoveMps", 1f),
        ("Ferryman.ObolCooldown", "Bosses/Ferryman", "skill1.cooldownSec", 1f), ("Ferryman.ObolDamage", "Bosses/Ferryman", "skill1.damage", 1f),
        ("Ferryman.ObolUltToll", "Bosses/Ferryman", "skill1.ultToll", 1f), ("Ferryman.ObolFan", "Bosses/Ferryman", "skill1.fanReachMult", 1f),
        ("Ferryman.UndertowCooldown", "Bosses/Ferryman", "skill2.cooldownSec", 1f), ("Ferryman.UndertowRangeM", "Bosses/Ferryman", "skill2.rangeM", 1f),
        ("Ferryman.UndertowPullMps", "Bosses/Ferryman", "skill2.pullMps", 1f), ("Ferryman.UndertowSeconds", "Bosses/Ferryman", "skill2.durationSec", 1f),
        ("Ferryman.UndertowBeyondM", "Bosses/Ferryman", "brain.undertowBeyondM", 1f),
        ("Ferryman.RamBelowHp", "Bosses/Ferryman", "skill3.belowHpShare", 1f), ("Ferryman.RamEvery", "Bosses/Ferryman", "skill3.everySec", 1f),
        ("Ferryman.RamTelegraph", "Bosses/Ferryman", "skill3.telegraphSec", 1f), ("Ferryman.RamSpeedMps", "Bosses/Ferryman", "skill3.speedMps", 1f),
        ("Ferryman.RamDamage", "Bosses/Ferryman", "skill3.damage", 1f), ("Ferryman.RamKnockUpMps", "Bosses/Ferryman", "skill3.knockUpMps", 1f),
        ("Ferryman.RamMaxSeconds", "Bosses/Ferryman", "skill3.maxSec", 1f),
        ("ObolCoin.Lifetime", "Bosses/Ferryman", "skill1.coin.lifetimeSec", 1f), ("ObolCoin.Radius", "Bosses/Ferryman", "skill1.coin.radiusM", Units.PixelsPerMeter),
        ("AsuraWrath.FlurryRangeM", "Bosses/Asura", "ba.rangeM", 1f), ("AsuraWrath.FlurryHalfAngle", "Bosses/Asura", "ba.halfAngleDeg", 1f),
        ("AsuraWrath.FlurryDamage", "Bosses/Asura", "ba.damage", 1f), ("AsuraWrath.FlurryGap", "Bosses/Asura", "ba.gapSec", 1f),
        ("AsuraWrath.FlurryShoveMps", "Bosses/Asura", "ba.shoveMps", 1f), ("AsuraWrath.FlurryHits", "Bosses/Asura", "ba.hits", 1f),
        ("AsuraWrath.EnragedFlurryHits", "Bosses/Asura", "ba.enragedHits", 1f),
        ("AsuraWrath.WrathFireCooldown", "Bosses/Asura", "skill1.cooldownSec", 1f), ("AsuraWrath.WrathFireReachM", "Bosses/Asura", "skill1.reachM", 1f),
        ("AsuraWrath.WrathFireSpeedMps", "Bosses/Asura", "skill1.speedMps", 1f), ("AsuraWrath.WrathFireDamage", "Bosses/Asura", "skill1.damage", 1f),
        ("AsuraWrath.WrathFireStacks", "Bosses/Asura", "skill1.onFireStacks", 1f),
        ("AsuraWrath.VajraCooldown", "Bosses/Asura", "skill2.cooldownSec", 1f), ("AsuraWrath.VajraReachM", "Bosses/Asura", "skill2.reachM", 1f),
        ("AsuraWrath.VajraSpeedMps", "Bosses/Asura", "skill2.speedMps", 1f), ("AsuraWrath.VajraDamage", "Bosses/Asura", "skill2.damage", 1f),
        ("AsuraWrath.VajraNearM", "Bosses/Asura", "brain.vajraBeyondM", 1f),
        ("AsuraWrath.RisingWrath", "Bosses/Asura", "passive.maxCutShare", 1f), ("AsuraWrath.EnrageBelowHp", "Bosses/Asura", "passive.enrageBelowHpShare", 1f),
        ("Vajra.Radius", "Bosses/Asura", "skill2.vajra.radiusM", Units.PixelsPerMeter), ("Vajra.MaxSeconds", "Bosses/Asura", "skill2.vajra.maxSec", 1f),
        ("WrathFireWave.HeightM", "Bosses/Asura", "skill1.wave.heightM", 1f), ("WrathFireWave.WidthM", "Bosses/Asura", "skill1.wave.widthM", 1f),
        ("Mara.ClawRangeM", "Bosses/Mara", "ba.rangeM", 1f),
        ("Mara.ClawHalfAngle", "Bosses/Mara", "ba.halfAngleDeg", 1f),
        ("Mara.ClawDamage", "Bosses/Mara", "ba.damage", 1f),
        ("Mara.ClawGap", "Bosses/Mara", "ba.gapSec", 1f),
        ("Mara.ClawTell", "Bosses/Mara", "ba.tellSec", 1f),
        ("Mara.ClawShoveMps", "Bosses/Mara", "ba.shoveMps", 1f),
        ("Mara.ClawSwipes", "Bosses/Mara", "ba.swipes", 1f),
        ("Mara.WrathClawSwipes", "Bosses/Mara", "ba.wrathSwipes", 1f),
        ("Mara.NooseCooldown", "Bosses/Mara", "skill1.cooldownSec", 1f),
        ("Mara.NooseReachM", "Bosses/Mara", "skill1.reachM", 1f),
        ("Mara.NooseSpeedMps", "Bosses/Mara", "skill1.speedMps", 1f),
        ("Mara.NooseTell", "Bosses/Mara", "skill1.tellSec", 1f),
        ("Mara.NooseDamage", "Bosses/Mara", "skill1.damage", 1f),
        ("Mara.NooseStun", "Bosses/Mara", "skill1.stunSec", 1f),
        ("Mara.NooseYankSeconds", "Bosses/Mara", "skill1.yankSec", 1f),
        ("Mara.NooseNearM", "Bosses/Mara", "brain.nooseBeyondM", 1f),
        ("Mara.HandCooldown", "Bosses/Mara", "skill2.cooldownSec", 1f),
        ("Mara.HandWidthM", "Bosses/Mara", "skill2.widthM", 1f),
        ("Mara.HandColumnM", "Bosses/Mara", "skill2.columnM", 1f),
        ("Mara.HandTell", "Bosses/Mara", "skill2.tellSec", 1f),
        ("Mara.HandDamage", "Bosses/Mara", "skill2.damage", 1f),
        ("Mara.HandKnockUpMps", "Bosses/Mara", "skill2.knockUpMps", 1f),
        ("Mara.HandStillSeconds", "Bosses/Mara", "brain.handStillSec", 1f),
        ("Mara.HandStillM", "Bosses/Mara", "brain.handStillM", 1f),
        ("Mara.HandHighM", "Bosses/Mara", "brain.handHighM", 1f),
        ("Mara.HandOffLingers", "Bosses/Mara", "skill2.offWheelLingerSec", 1f),
        ("Mara.WalkMps", "Bosses/Mara", "body.moveSpeedMps", 1f),
        ("Mara.ThroneLeapSeconds", "Bosses/Mara", "realms.gods.leapSec", 1f),
        ("Mara.ThroneLeapArcM", "Bosses/Mara", "realms.gods.leapArcM", 1f),
        ("Mara.HaloEvery", "Bosses/Mara", "realms.gods.haloEverySec", 1f),
        ("Mara.HaloFirst", "Bosses/Mara", "realms.gods.haloFirstSec", 1f),
        ("Mara.HaloTell", "Bosses/Mara", "realms.gods.haloTellSec", 1f),
        ("Mara.HaloDamage", "Bosses/Mara", "realms.gods.haloDamage", 1f),
        ("Mara.HaloRadiusM", "Bosses/Mara", "realms.gods.haloRadiusM", 1f),
        ("Mara.HaloColumnM", "Bosses/Mara", "realms.gods.haloColumnM", 1f),
        ("Mara.GarlandAt", "Bosses/Mara", "realms.gods.garlandAtSec", 1f),
        ("Mara.GarlandWidthM", "Bosses/Mara", "realms.gods.garlandWidthM", 1f),
        ("Mara.GarlandFall", "Bosses/Mara", "realms.gods.garlandFallSec", 1f),
        ("Mara.GarlandBurnSeconds", "Bosses/Mara", "realms.gods.garlandBurnSec", 1f),
        ("Mara.GarlandTickDamage", "Bosses/Mara", "realms.gods.garlandTickDamage", 1f),
        ("Mara.WrathFireReachM", "Bosses/Mara", "realms.asuras.reachM", 1f),
        ("Mara.WrathFireSpeedMps", "Bosses/Mara", "realms.asuras.speedMps", 1f),
        ("Mara.WrathFireDamage", "Bosses/Mara", "realms.asuras.damage", 1f),
        ("Mara.WrathFireStacks", "Bosses/Mara", "realms.asuras.onFireStacks", 1f),
        ("Mara.GorgeSeconds", "Bosses/Mara", "realms.hungryGhosts.arrivalSec", 1f),
        ("Mara.GorgePassSeconds", "Bosses/Mara", "realms.hungryGhosts.passSec", 1f),
        ("Mara.GorgeRangeM", "Bosses/Mara", "realms.hungryGhosts.rangeM", 1f),
        ("Mara.GorgePullMps", "Bosses/Mara", "realms.hungryGhosts.pullMps", 1f),
        ("Mara.GorgeBiteDamage", "Bosses/Mara", "realms.hungryGhosts.biteDamage", 1f),
        ("Mara.GorgeBiteRangeM", "Bosses/Mara", "realms.hungryGhosts.biteRangeM", 1f),
        ("Mara.HookDamage", "Bosses/Mara", "realms.hell.hook.damage", 1f),
        ("Mara.HookSpeedMps", "Bosses/Mara", "realms.hell.hook.speedMps", 1f),
        ("Mara.HookFromM", "Bosses/Mara", "realms.hell.hook.fromM", 1f),
        ("Mara.FalseFade", "Bosses/Mara", "realms.hell.falseFadeSec", 1f),
        ("Mara.ChargeDamage", "Bosses/Mara", "realms.animals.charge.damage", 1f),
        ("Mara.ChargeSpeedMps", "Bosses/Mara", "realms.animals.charge.speedMps", 1f),
        ("Mara.ChargeSeconds", "Bosses/Mara", "realms.animals.charge.durationSec", 1f),
        ("Mara.ChargeSpacingM", "Bosses/Mara", "realms.animals.charge.spacingM", 1f),
        ("Mara.ImageCount", "Bosses/Mara", "realms.animals.images.count", 1f),
        ("Mara.ImageDelay", "Bosses/Mara", "realms.animals.images.delaySec", 1f),
        ("Mara.ImageDamageShare", "Bosses/Mara", "realms.animals.images.damageShare", 1f),
        ("Mara.ImageReform", "Bosses/Mara", "realms.animals.images.reformSec", 1f),
        ("Mara.ImageBesideM", "Bosses/Mara", "realms.animals.images.besideM", 1f),
        ("MaraNoose.TopM", "Bosses/Mara", "skill1.noose.topM", 1f), ("MaraNoose.WidthM", "Bosses/Mara", "skill1.noose.widthM", 1f),
    };

    /// <summary>Numbers that were literals inside a zone-6 kit's code (v0.16): printed from its file,
    /// to read against the literals its commit replaced.</summary>
    private static readonly (string Path, string Key)[] FormerBossLiterals =
    {
        ("Bosses/Ferryman", "skill1.aimMinM"), ("Bosses/Ferryman", "skill1.aimMaxM"), ("Bosses/Ferryman", "skill1.aimDefaultM"),
        ("Bosses/Ferryman", "skill1.throwAheadM"), ("Bosses/Ferryman", "skill1.throwUpM"),
        ("Bosses/Ferryman", "skill1.coin.knockAcrossMps"), ("Bosses/Ferryman", "skill1.coin.knockUpMps"),
        ("Bosses/Ferryman", "skill3.knockAcrossMps"), ("Bosses/Ferryman", "skill3.hitHalfWidthM"), ("Bosses/Ferryman", "skill3.hitHalfHeightM"),
        ("Bosses/Ferryman", "skill3.wallGraceSec"), ("Bosses/Ferryman", "brain.homeDeadZoneM"),
        ("Bosses/Ferryman", "brain.sweepRepeatSec"), ("Bosses/Ferryman", "brain.obolRepeatSec"),
        ("Bosses/Asura", "skill1.wave.knockAcrossMps"), ("Bosses/Asura", "skill1.wave.knockUpMps"),
        ("Bosses/Asura", "skill2.throwAheadM"), ("Bosses/Asura", "skill2.throwUpM"), ("Bosses/Asura", "skill2.vajra.catchM"),
        ("Bosses/Asura", "skill2.vajra.knockAcrossMps"), ("Bosses/Asura", "skill2.vajra.knockUpMps"),
        ("Bosses/Asura", "brain.closeInBeyondShare"), ("Bosses/Asura", "brain.closeInDeadZoneShare"),
        ("Bosses/Asura", "brain.flurryRepeatSec"), ("Bosses/Asura", "brain.vajraRepeatSec"), ("Bosses/Asura", "brain.wrathFireRepeatSec"),
        ("Bosses/Mara", "skill1.throwAheadM"),
        ("Bosses/Mara", "skill1.yankStopM"),
        ("Bosses/Mara", "skill1.knockAcrossMps"),
        ("Bosses/Mara", "skill1.knockUpMps"),
        ("Bosses/Mara", "realms.gods.haloKnockUpMps"),
        ("Bosses/Mara", "realms.gods.garlandTickSec"),
        ("Bosses/Mara", "realms.asuras.wave.widthM"),
        ("Bosses/Mara", "realms.asuras.wave.heightM"),
        ("Bosses/Mara", "realms.asuras.wave.knockAcrossMps"),
        ("Bosses/Mara", "realms.asuras.wave.knockUpMps"),
        ("Bosses/Mara", "realms.hungryGhosts.biteKnockMps"),
        ("Bosses/Mara", "realms.hell.hook.hitHalfWidthM"),
        ("Bosses/Mara", "realms.hell.hook.hitHalfHeightM"),
        ("Bosses/Mara", "realms.hell.hook.knockAcrossMps"),
        ("Bosses/Mara", "realms.hell.hook.knockUpMps"),
        ("Bosses/Mara", "realms.animals.charge.wallGraceSec"),
        ("Bosses/Mara", "realms.animals.charge.hitHalfWidthM"),
        ("Bosses/Mara", "realms.animals.charge.hitAboveM"),
        ("Bosses/Mara", "realms.animals.charge.hitBelowM"),
        ("Bosses/Mara", "realms.animals.charge.knockAcrossMps"),
        ("Bosses/Mara", "realms.animals.charge.knockUpMps"),
        ("Bosses/Mara", "brain.closeInBeyondShare"),
        ("Bosses/Mara", "brain.closeInDeadZoneShare"),
        ("Bosses/Mara", "brain.throneClawRepeatSec"),
        ("Bosses/Mara", "brain.nooseRepeatSec"),
        ("Bosses/Mara", "brain.clawRepeatSec"),
        ("Bosses/Mara", "brain.handRepeatSec"),
    };

    private static object RawAt(string path, string key)
    {
        System.Text.Json.Nodes.JsonNode node = Balance.Raw(path);
        foreach (string part in key.Split('.'))
        {
            int bracket = part.IndexOf('[');
            node = bracket < 0 ? node?[part] : node?[part[..bracket]]?[int.Parse(part[(bracket + 1)..^1], CultureInfo.InvariantCulture)];
        }
        return node switch
        {
            System.Text.Json.Nodes.JsonArray array => System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(array, n => n.GetValue<float>())),
            System.Text.Json.Nodes.JsonValue value when value.TryGetValue(out int i) && !value.ToJsonString().Contains('.') => i,
            System.Text.Json.Nodes.JsonValue value => value.GetValue<float>(),
            _ => null,
        };
    }

    private static object Scaled(object value, float scale) => scale == 1f ? value : value switch
    {
        float f => f * scale,
        int i => i * scale,
        _ => value,
    };

    private void Add(string who, string key, object value) => _lines.Add($"{who} {key}={Show(value)}");

    private static string Show(object value) => value switch
    {
        null => "null",
        float f => f.ToString("R", CultureInfo.InvariantCulture),
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        Vector2 v => $"({v.X.ToString("R", CultureInfo.InvariantCulture)}, {v.Y.ToString("R", CultureInfo.InvariantCulture)})",
        float[] a => "[" + string.Join(", ", Array.ConvertAll(a, x => x.ToString("R", CultureInfo.InvariantCulture))) + "]",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };
}
