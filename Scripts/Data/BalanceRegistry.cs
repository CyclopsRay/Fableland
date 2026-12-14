using System;
using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>One numeric file the game reads: its path under <c>Data/Balance/</c>, the type it
/// reads through, its kind and the id the game knows it by.</summary>
public sealed record BalanceEntry(string Path, Type Type, string Kind, string Id);

/// <summary>A foe's numeric file: the foe roster's row (its id, class, scene, file and type). Its
/// class names the same path in its <c>NumbersPath</c> (the check holds them to it).</summary>
public sealed record FoeNumbersRow(string Id, string FoeClass, string ScenePath, string NumbersPath, Type NumbersType);

/// <summary>
/// Every numeric file, from the registries that name them (T60 §2, §7): the shared files, each
/// protagonist's (<see cref="CharacterTable.Protagonists"/>), each foe's (<see cref="Foes"/>), each
/// boss's (<see cref="BossTable"/>), each obstacle's (<see cref="Obstacles"/>), each liquid's (<see cref="Liquids"/>), each hazard's (<see cref="Hazards"/>) and each story's (<see cref="StoryTable"/>). <c>BalanceCheck</c> loads every one through its type and
/// fails on a file no entry names; the dictionary reads their trees through <c>Balance.Raw</c>.
/// </summary>
public static class BalanceRegistry
{
    /// <summary>The foes with a numeric file, in the order the arena knows them.</summary>
    public static readonly IReadOnlyList<FoeNumbersRow> Foes = new FoeNumbersRow[]
    {
        new("Crab", "CrabFoe", "res://Scenes/Foes/CrabFoe.tscn", CrabNumbers.Path, typeof(CrabNumbers)),
        new("Seagull", "SeagullFoe", "res://Scenes/Foes/SeagullFoe.tscn", SeagullNumbers.Path, typeof(SeagullNumbers)),
        new("Soul", "SoulFoe", "res://Scenes/Foes/SoulFoe.tscn", SoulNumbers.Path, typeof(SoulNumbers)),
    };

    /// <summary>Bosses outside <see cref="BossTable"/> that are foe-shaped bodies: the placeholder
    /// boss crab (a boss node with no boss row), on the crab's file.</summary>
    public static readonly IReadOnlyList<FoeNumbersRow> FoeBosses = new FoeNumbersRow[]
    {
        new("boss_crab", "BossCrab", "res://Scenes/Missions/BossCrab.tscn", BossCrabNumbers.Path, typeof(BossCrabNumbers)),
    };

    /// <summary>The map's obstacles (KingdomOfHorror.gdd §5): targets on the Foe side that are not foes — no
    /// kill count, no drops, outside the foe cap. Each class names its file in its <c>NumbersPath</c>.</summary>
    public static readonly IReadOnlyList<BalanceEntry> Obstacles = new BalanceEntry[]
    {
        new(HauntedVineNumbers.Path, typeof(HauntedVineNumbers), "obstacle", "HauntedVine"),
        // The vine's family by height (§5.2a): a file each, based on the vine's and read through its type.
        new(HauntedVineFamily.Bush.NumbersPath, typeof(HauntedVineNumbers), "obstacle", HauntedVineFamily.Bush.Id),
        new(HauntedVineFamily.Briar.NumbersPath, typeof(HauntedVineNumbers), "obstacle", HauntedVineFamily.Briar.Id),
        new(HauntedVineFamily.GreatVine.NumbersPath, typeof(HauntedVineNumbers), "obstacle", HauntedVineFamily.GreatVine.Id),
        new(HauntedTreeNumbers.Path, typeof(HauntedTreeNumbers), "obstacle", "HauntedTree"),
        // The Hollow Yard's mechanism (§5.7): no health and no level, a map behaviour's numbers (`lavaDragon`).
        new(LavaDragonNumbers.Path, typeof(LavaDragonNumbers), "obstacle", "LavaDragon"),
        // The lava machines (§5.8): one behaviour (`lavaTrap`), one file each, named by its kind's `numbers`.
        new(LavaTrapNumbers.PathOf("WitchCauldron"), typeof(LavaTrapNumbers), "obstacle", "WitchCauldron"),
        new(LavaTrapNumbers.PathOf("PumpkinFurnace"), typeof(LavaTrapNumbers), "obstacle", "PumpkinFurnace"),
        new(LavaTrapNumbers.PathOf("LavaWheel"), typeof(LavaTrapNumbers), "obstacle", "LavaWheel"),
        new(LavaTrapNumbers.PathOf("LavaGargoyle"), typeof(LavaTrapNumbers), "obstacle", "LavaGargoyle"),
    };

    /// <summary>The liquids (Liquids.gdd): every one reads through <see cref="LiquidNumbers"/>, so a second
    /// liquid is a second file and a row here, no code.</summary>
    public static readonly IReadOnlyList<BalanceEntry> Liquids = new BalanceEntry[]
    {
        new(LiquidNumbers.PathOf(LiquidNumbers.LavaId), typeof(LiquidNumbers), "liquid", LiquidNumbers.LavaId),
        new(LiquidNumbers.PathOf(LiquidNumbers.WaterId), typeof(LiquidNumbers), "liquid", LiquidNumbers.WaterId),
        new(LiquidNumbers.PathOf(LiquidNumbers.SwampId), typeof(LiquidNumbers), "liquid", LiquidNumbers.SwampId),
        new(LiquidNumbers.PathOf(LiquidNumbers.AcidId), typeof(LiquidNumbers), "liquid", LiquidNumbers.AcidId),
    };

    /// <summary>The world's hazards with a numeric file: the tsunami (Gameplay.gdd §A.6.1) — its wave, its event's
    /// defaults and the storm around it.</summary>
    public static readonly IReadOnlyList<BalanceEntry> Hazards = new BalanceEntry[]
    {
        new(TsunamiNumbers.Path, typeof(TsunamiNumbers), "hazard", "Tsunami"),
    };

    public static IReadOnlyList<BalanceEntry> All
    {
        get
        {
            var all = new List<BalanceEntry>
            {
                new(SharedFighterNumbers.Path, typeof(SharedFighterNumbers), "shared", "Fighter"),
                new(FoeLevelsNumbers.Path, typeof(FoeLevelsNumbers), "shared", "FoeLevels"),
                new(FoeMixNumbers.Path, typeof(FoeMixNumbers), "shared", "FoeMix"),
                // The hazard statuses' own numbers, the same on every body (Toxic's cap and its weaker blow).
                new(StatusesNumbers.Path, typeof(StatusesNumbers), "shared", "Statuses"),
                // What every story starts from (NODES.gdd §11): the ship's chest and its free enchantment.
                new(StoryNumbers.SharedPath, typeof(StoryNumbers), "shared", "Story"),
                // How much a boss wants to attack, by the story, the node and the day (FOES.gdd §8.4b).
                new(BossAggressionNumbers.Path, typeof(BossAggressionNumbers), "shared", "BossAggression"),
                // The overlap rule (MapObjects.gdd §7a): how long a covered block stays left out.
                new(OverlapNumbers.Path, typeof(OverlapNumbers), "shared", "Overlap"),
                // The ground point rule (2026-12-14): where a body's ground point is, what puts it in a soft volume.
                new(SoftVolumeNumbers.Path, typeof(SoftVolumeNumbers), "shared", "SoftVolume"),
            };
            foreach (ProtagonistNumbersRow row in CharacterTable.Protagonists)
                all.Add(new BalanceEntry(row.NumbersPath, row.NumbersType, "protagonist", row.Id));
            foreach (FoeNumbersRow row in Foes)
                all.Add(new BalanceEntry(row.NumbersPath, row.NumbersType, "foe", row.Id));
            foreach (BossDef row in BossTable.All)
                all.Add(new BalanceEntry(row.NumbersPath, row.NumbersType, "boss", row.Id));
            foreach (FoeNumbersRow row in FoeBosses)
                all.Add(new BalanceEntry(row.NumbersPath, row.NumbersType, "boss", row.Id));
            all.AddRange(Obstacles);
            all.AddRange(Liquids);
            all.AddRange(Hazards);
            // The stories (a run's difficulty): one class reads them all, so a new story is a file and a row.
            foreach (StoryDef row in StoryTable.All)
                all.Add(new BalanceEntry(row.NumbersPath, typeof(StoryNumbers), "story", row.Id));
            return all;
        }
    }

    /// <summary>Reads an entry's file through its type (what <c>Balance.Load&lt;T&gt;</c> does for a type
    /// known only at run time).</summary>
    public static object Load(BalanceEntry entry)
    {
        try
        {
            return typeof(Balance).GetMethod(nameof(Balance.Load))!.MakeGenericMethod(entry.Type).Invoke(null, new object[] { entry.Path });
        }
        catch (System.Reflection.TargetInvocationException e) when (e.InnerException != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }
}
