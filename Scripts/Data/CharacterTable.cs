using System;
using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>Defines how a protagonist's universal basic-attack magazine behaves.
/// Gameplay.gdd §A.2.1 owns the contract; this table owns its tunable values.</summary>
public enum AmmoRespawnMode { Full, Empty }

public sealed class CharacterAmmoDef
{
    public string CharacterId { get; init; }
    public int Capacity { get; init; }
    public int ReloadSize { get; init; }
    public float ReloadDelaySec { get; init; }
    public bool RepeatReloadWhileMissing { get; init; }
    public float BaseAttackIntervalSec { get; init; }
    public AmmoRespawnMode RespawnMode { get; init; }
}

/// <summary>What Pixolotl's Shift winds back with her (Pixolotl.gdd, Shift; the owner,
/// 2026-12-02: "everything related to her"). The one switch for it is
/// <see cref="PixolotlDef.ShiftScope"/>.</summary>
public enum RewindScope
{
    /// <summary>Her and her own bubbles.</summary>
    Own,
    /// <summary>Her and every shot of her side: her bubbles, and what another protagonist
    /// fired before the Tab that brought her in.</summary>
    Side,
    /// <summary>Everything on the field's tape: foes, bosses and the other side's shots too
    /// (v0.15.6 — now her ultimate's work).</summary>
    Field,
}

/// <summary>Pixolotl's complete balance row (Pixolotl.gdd v1.1). Kept free of Godot
/// types so the temporal kit can be tested without a loaded scene.</summary>
public sealed class PixolotlDef
{
    public float BaseHp { get; init; }
    public float MoveSpeedMps { get; init; }
    public int MaxJumps { get; init; }
    public float FrameInterval { get; init; }
    /// <summary>How much of the field's tape is kept: as far back as her Shift can wind.</summary>
    public float TapeSeconds { get; init; }
    public float BubbleDamage { get; init; }
    public float BubbleSpeedMps { get; init; }
    public float BubbleDirectionalSeconds { get; init; }
    public float BubbleBrakeSeconds { get; init; }
    public float BubbleRiseSpeedMps { get; init; }
    /// <summary>v0.15 — three circles, not one (the owner: "detection range to foes should be big,
    /// but detection for grounds should be smaller; bullets should go through the platforms").</summary>
    public float BubbleVisualDiameterM { get; init; }
    public float BubbleFoeDiameterM { get; init; }
    public float BubbleTerrainDiameterM { get; init; }
    public float BubbleLifetime { get; init; }
    public float ShiftCooldown { get; init; }
    /// <summary>What Shift winds back with her: THE switch (see <see cref="RewindScope"/>).</summary>
    public RewindScope ShiftScope { get; init; }
    /// <summary>The plant before the tape rolls; letting go inside it cancels for free.</summary>
    public float ShiftCatchSeconds { get; init; }
    /// <summary>Shift needs at least this much tape behind her.</summary>
    public float ShiftMinTapeSeconds { get; init; }
    /// <summary>Tape seconds per second: off the catch, at speed, and how long between.</summary>
    public float ShiftRateStart { get; init; }
    public float ShiftRateMax { get; init; }
    public float ShiftRampSeconds { get; init; }
    public float ShiftHealShare { get; init; }
    public float ShiftArrivalHalfM { get; init; }
    public float ShiftDamage { get; init; }
    public float ShiftTrapSeconds { get; init; }
    public float ShiftRecovery { get; init; }
    public float ESkillCooldown { get; init; }
    public float ELocalTimeRate { get; init; }
    public int EFrameLimit { get; init; }
    public float EMaxRealSeconds { get; init; }
    /// <summary>v0.15 — the Tab arrival: a bubble that soaks a share of every blow, from
    /// <see cref="ArrivalSoakStart"/> down to nothing over its seconds, and bursts on the first
    /// crowd control she receives (the owner, 2026-12-02).</summary>
    public float ArrivalBubbleSeconds { get; init; }
    public float ArrivalBubbleDiameterM { get; init; }
    /// <summary>The share of damage it soaks as it forms (0.75 = she takes a quarter).</summary>
    public float ArrivalSoakStart { get; init; }
    /// <summary>A stun this long or longer is crowd control; a shorter one is a hit's flinch
    /// (the line the stun rule draws for her stun clip).</summary>
    public float ArrivalCcStunSeconds { get; init; }
    /// <summary>What its burst deals to every foe it touches: a bubble's damage.</summary>
    public float ArrivalPopDamage { get; init; }
    /// <summary>v0.15 — her floating identity: the share of gravity she feels while she falls,
    /// and the hover her sprite rides above her feet (drawn only).</summary>
    public float FloatFallGravityScale { get; init; }
    public float HoverHeightM { get; init; }
    public float HoverBobM { get; init; }
    public float HoverBobHz { get; init; }
    /// <summary>v0.15 — the ultimate, the owner's design (2026-12-02; Pixolotl.gdd, Ultimate): a
    /// bubble grows from her to <see cref="UltRadiusM"/> over <see cref="UltCastSeconds"/>; what
    /// it catches is hit and stunned, then wound back <see cref="UltRewindSeconds"/>.</summary>
    public float UltRadiusM { get; init; }
    public float UltCastSeconds { get; init; }
    /// <summary>The first wave, from her to the radius: the telegraph.</summary>
    public float UltWaveSeconds { get; init; }
    public float UltCatchDamage { get; init; }
    public float UltCatchStunSeconds { get; init; }
    public float UltRewindSeconds { get; init; }
    /// <summary>The share of the HP she lost over those seconds that she gets back.</summary>
    public float UltHealShare { get; init; }
    /// <summary>Whether the bubble also takes her own side's things — her bubbles, a
    /// team-mate's shots, a loose DD. False: they are "herself", and play on.</summary>
    public bool UltTakesHerSide { get; init; }
    public float[] BubbleAnglesDeg { get; init; }
}

/// <summary>Sifu Pangda's two-stance balance row (Sifu Pangda.gdd v1.1).
/// All meters/seconds remain pure data; gameplay converts through Units.</summary>
public sealed class SifuPangdaDef
{
    public float BaseHp { get; init; }
    public float MoveSpeedMps { get; init; }
    public int MaxJumps { get; init; }
    public float ChiDamageConversion { get; init; }
    public float ChiShieldCap { get; init; }
    public float CombatInactivityGrace { get; init; }
    public float ChiDecayPerSecond { get; init; }
    public int FuhuPalmStacks { get; init; }
    public float FuhuPalmDamage { get; init; }
    public float FuhuPalmWidthM { get; init; }
    public float FuhuPalmHeightM { get; init; }
    public float FuhuPalmStun { get; init; }
    public float FuhuPalmWindup { get; init; }
    public float FuhuPalmRecovery { get; init; }
    public float FuhuPalmLungeDistanceM { get; init; }
    public float FuhuPalmLungeSeconds { get; init; }
    public float HeliDiveSpeedMps { get; init; }
    public float HeliDiveImpactWidthM { get; init; }
    public float HeliDiveImpactHeightM { get; init; }
    public float HeliDiveDamage { get; init; }
    public float HeliDiveKnockupMps { get; init; }
    public float HeliDiveStun { get; init; }
    public float HeliDiveRecovery { get; init; }
    public float FuhuShiftCooldown { get; init; }
    public float FuhuShiftWindup { get; init; }
    public float FuhuKickWidthM { get; init; }
    public float FuhuKickHeightM { get; init; }
    public float FuhuKickDamage { get; init; }
    public float FuhuKickKnockbackMps { get; init; }
    public float FuhuKickStun { get; init; }
    public float HeliShiftCooldown { get; init; }
    public float HeliDashSpeedMps { get; init; }
    public float HeliDashDistanceM { get; init; }
    public float HeliDashCheckBoxM { get; init; }
    public float HeliDashImpactBoxM { get; init; }
    public float HeliDashDamage { get; init; }
    public float HeliDashKnockbackMps { get; init; }
    public float FuhuECooldown { get; init; }
    public float DrinkDuration { get; init; }
    public float DrinkShieldAt { get; init; }
    public float DrinkMoveMultiplier { get; init; }
    public float HeliECooldown { get; init; }
    public float BottleSpeedMps { get; init; }
    public float BottleLifetime { get; init; }
    public float BottleRadiusM { get; init; }
    public float BottleDamage { get; init; }
    public float BottleTrappedSeconds { get; init; }
}

/// <summary>One protagonist's numeric file (T60 §2): the id the game uses, the kit class that
/// plays it, the file under <c>Data/Balance/</c>, and the type it reads through. A kit session
/// that gives its kit its own type changes <see cref="NumbersType"/> here.</summary>
public sealed record ProtagonistNumbersRow(string Id, string KitClass, string NumbersPath, Type NumbersType);

/// <summary>Read-only protagonist balance registry. Keep this pure C# so its values
/// remain headless-testable. Every protagonist's numbers live in its file under
/// <c>Data/Balance/Protagonists/</c> (T60, v0.16); this names the files.</summary>
public static class CharacterTable
{
    /// <summary>Every protagonist's file, in the roster's order.</summary>
    public static readonly IReadOnlyList<ProtagonistNumbersRow> Protagonists = new ProtagonistNumbersRow[]
    {
        new("Pomegraknight", "Pomegraknight", "Protagonists/Pomegraknight", typeof(FighterNumbers)),
        new("PumpKing", "PumpKing", "Protagonists/PumpKing", typeof(FighterNumbers)),
        new("Cleopastar", "Cleopastar", "Protagonists/Cleopastar", typeof(FighterNumbers)),
        new("Pixolotl", "Pixolotl", "Protagonists/Pixolotl", typeof(FighterNumbers)),
        new("Sifu Pangda", "SifuPangda", "Protagonists/SifuPangda", typeof(FighterNumbers)),
    };

    /// <summary>The row of a protagonist id ("Sifu Pangda"), or null.</summary>
    public static ProtagonistNumbersRow RowOf(string id)
    {
        foreach (ProtagonistNumbersRow row in Protagonists) if (row.Id == id) return row;
        return null;
    }

    /// <summary>The row a kit class plays ("SifuPangda"), or null: what a fighter reads by default.</summary>
    public static ProtagonistNumbersRow RowOfKit(string kitClass)
    {
        foreach (ProtagonistNumbersRow row in Protagonists) if (row.KitClass == kitClass) return row;
        return null;
    }

    /// <summary>The row whose file this is, or null.</summary>
    public static ProtagonistNumbersRow RowOfPath(string numbersPath)
    {
        foreach (ProtagonistNumbersRow row in Protagonists) if (row.NumbersPath == numbersPath) return row;
        return null;
    }

    /// <summary>Whether this protagonist's kit winds the field's tape back. A party with one
    /// records the field from the fight's first tick (<c>RewindTimeline</c>; Pixolotl.gdd, Shift).</summary>
    public static bool WindsTheTape(string protagonistId) => protagonistId == "Pixolotl";

    public static readonly PixolotlDef Pixolotl = new()
    {
        BaseHp = 150f,
        MoveSpeedMps = 7f,   // v0.15: was 10 (the owner: "moving too fast")
        MaxJumps = 1,
        FrameInterval = 0.3f,
        TapeSeconds = 3f,
        BubbleDamage = 20f,
        BubbleSpeedMps = 6f,
        BubbleDirectionalSeconds = 1.5f,
        BubbleBrakeSeconds = 0.15f,
        BubbleRiseSpeedMps = 2f,
        BubbleVisualDiameterM = 0.9f,   // drawn
        BubbleFoeDiameterM = 2f,        // touches a foe: the old 2 m, so its reach is unchanged
        BubbleTerrainDiameterM = 0.4f,  // touches Ground (never a Platform): its core
        BubbleLifetime = 10f,
        ShiftCooldown = 15f,
        ShiftScope = RewindScope.Side,   // the owner, 2026-12-02: "everything related to her"
        ShiftCatchSeconds = 0.12f,
        ShiftMinTapeSeconds = 0.25f,
        ShiftRateStart = 0.4f,
        ShiftRateMax = 1.5f,
        ShiftRampSeconds = 0.4f,
        ShiftHealShare = 0.5f,
        ShiftArrivalHalfM = 1.5f,
        ShiftDamage = 25f,
        ShiftTrapSeconds = 1f,
        ShiftRecovery = 0.25f,
        ESkillCooldown = 10f,
        ELocalTimeRate = 1.5f,
        EFrameLimit = 10,
        EMaxRealSeconds = 3f,
        ArrivalBubbleSeconds = 3f,      // the owner: "75% to 0% dmg over 3s"
        ArrivalBubbleDiameterM = 2.6f,
        ArrivalSoakStart = 0.75f,
        ArrivalCcStunSeconds = 0.3f,
        ArrivalPopDamage = 20f,         // the owner: "deal 20 dmg (just like a normal bubble do)"
        FloatFallGravityScale = 0.45f,
        HoverHeightM = 0.2f,
        HoverBobM = 0.06f,
        HoverBobHz = 0.7f,
        UltRadiusM = 8f,                // the owner's numbers: 8 m, 1.5 s, 0.5 s, 20, 3 s, 50 %
        UltCastSeconds = 1.5f,
        UltWaveSeconds = 0.15f,
        UltCatchDamage = 20f,
        UltCatchStunSeconds = 0.5f,
        UltRewindSeconds = 3f,
        UltHealShare = 0.5f,
        UltTakesHerSide = false,
        BubbleAnglesDeg = new[] { 0f, 25f, 65f, 115f, 155f, 180f },
    };

    public static readonly SifuPangdaDef SifuPangda = new()
    {
        BaseHp = 300f, MoveSpeedMps = 6.5f, MaxJumps = 1,
        ChiDamageConversion = 0.30f, ChiShieldCap = 60f,
        CombatInactivityGrace = 3f, ChiDecayPerSecond = 10f, FuhuPalmStacks = 2,
        FuhuPalmDamage = 40f, FuhuPalmWidthM = 4f, FuhuPalmHeightM = 3f,
        FuhuPalmStun = 0.5f, FuhuPalmWindup = 0.2f, FuhuPalmRecovery = 0.4f,
        FuhuPalmLungeDistanceM = 1f, FuhuPalmLungeSeconds = 0.2f,
        HeliDiveSpeedMps = 32f, HeliDiveImpactWidthM = 4f, HeliDiveImpactHeightM = 1f,
        HeliDiveDamage = 50f, HeliDiveKnockupMps = 10f, HeliDiveStun = 0.5f,
        HeliDiveRecovery = 0.5f,
        FuhuShiftCooldown = 8f, FuhuShiftWindup = 1f,
        FuhuKickWidthM = 6f, FuhuKickHeightM = 4f, FuhuKickDamage = 40f,
        FuhuKickKnockbackMps = 18f, FuhuKickStun = 1f,
        HeliShiftCooldown = 8f, HeliDashSpeedMps = 32f, HeliDashDistanceM = 16f,
        HeliDashCheckBoxM = 2f, HeliDashImpactBoxM = 2f, HeliDashDamage = 40f,
        HeliDashKnockbackMps = 16f,
        FuhuECooldown = 14f, DrinkDuration = 1.5f, DrinkShieldAt = 0.8f,
        DrinkMoveMultiplier = 0.4f,
        HeliECooldown = 14f, BottleSpeedMps = 20f, BottleLifetime = 2f, BottleRadiusM = 0.25f,
        BottleDamage = 25f, BottleTrappedSeconds = 1f,
    };

    /// <summary>A protagonist's magazine, from its file's <c>magazine</c>: for code with no body
    /// at hand (a benched protagonist's reload). A body reads its own through its instance.</summary>
    public static bool TryGetAmmo(string characterId, out CharacterAmmoDef def)
    {
        ProtagonistNumbersRow row = RowOf(characterId);
        def = row != null && Balance.HasSection(row.NumbersPath, "magazine")
            ? Balance.Section<MagazineNumbers>(row.NumbersPath, "magazine").ToAmmoDef(characterId)
            : null;
        return def != null;
    }
}
