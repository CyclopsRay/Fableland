using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Fableland.Items;
using Fableland.Map;

namespace Fableland.Data.DictionaryData;

/// <summary>One identity the game has: what a dictionary entry must exist for (T60 §7).</summary>
/// <param name="Kind">The dictionary kind.</param>
/// <param name="Id">The id the game uses.</param>
/// <param name="DisplayName">The registry's own name for it, or null where the registry has none.</param>
/// <param name="RealmKind">For a realm: <c>world</c>, <c>zone6</c> or <c>subRealm</c>.</param>
public sealed record DictionaryIdentity(string Kind, string Id, string DisplayName, string RealmKind = null);

/// <summary>
/// What the registries say exists, in their own order, and the <c>item:</c> and <c>realm:</c> numbers
/// sources: a registry row read as a tree (T60 §5). The check holds the dictionary to this; the viewer
/// sorts by it. Reading a row never changes it.
/// </summary>
public static class DictionaryRegistry
{
    /// <summary>The foe roster. The game has no registry of foe kinds yet (each foe is its scene), so the
    /// dictionary keeps this one; the check builds each scene and asks its <c>FeedbackId</c>, which is the
    /// foe's id everywhere else (cues, VFX, sound).</summary>
    public static readonly IReadOnlyList<(string Id, string Name, string ScenePath)> Foes = new[]
    {
        ("crab", "Crab", "res://Scenes/Foes/CrabFoe.tscn"),
        ("seagull", "Seagull", "res://Scenes/Foes/SeagullFoe.tscn"),
        ("soul", "Soul", "res://Scenes/Foes/SoulFoe.tscn"),   // the Kingdom of Horror's (KingdomOfHorror.gdd §4)
        // The placeholder boss of a boss fight that names no boss (v0.17, the owner's v16-bosscrab: "You make the
        // decision"): listed among the foes, its numbers Bosses/BossCrab (BalanceRegistry.FoeBosses).
        ("boss_crab", "Boss Crab", "res://Scenes/Missions/BossCrab.tscn"),
    };

    /// <summary>The map's obstacles (KingdomOfHorror.gdd §5), entered among the foes (kind foe) though they
    /// are none: built by code, not a scene, so the check asks each class for its <c>FeedbackId</c>.</summary>
    public static readonly IReadOnlyList<(string Id, string Name, System.Type Class)> Obstacles = new[]
    {
        // The haunted vine's family by height (§5.2a), smallest first: each its own plant, numbers and pictures.
        ("haunted_bush", "Haunted Bush", typeof(Fableland.Obstacles.HauntedBush)),
        ("haunted_briar", "Haunted Briar", typeof(Fableland.Obstacles.HauntedBriar)),
        ("haunted_vine", "Haunted Vine", typeof(Fableland.Obstacles.HauntedVine)),
        ("haunted_great_vine", "Great Haunted Vine", typeof(Fableland.Obstacles.HauntedGreatVine)),
        ("haunted_tree", "Haunted Tree", typeof(Fableland.Obstacles.HauntedTree)),
    };

    /// <summary>The map's mechanisms (KingdomOfHorror.gdd §5.7), entered among the foes too though they are
    /// none: each is an object kind of the map with a behaviour of its own, so the check asks the object
    /// registry for the kind and its behaviour.</summary>
    public static readonly IReadOnlyList<(string Id, string Name, string ObjectKind, string Behaviour)> Mechanisms = new[]
    {
        ("lava_dragon", "Lava Dragon", "kh.lava_dragon", "lavaDragon"),
        // The lava machines (KingdomOfHorror.gdd §5.8): one behaviour, a kind and a numeric file each.
        ("witch_cauldron", "Witch's Cauldron", "kh.witch_cauldron", "lavaTrap"),
        ("pumpkin_furnace", "Pumpkin Furnace", "kh.pumpkin_furnace", "lavaTrap"),
        ("lava_wheel", "Lava Wheel", "kh.lava_wheel", "lavaTrap"),
        ("lava_gargoyle", "Lava Gargoyle", "kh.lava_gargoyle", "lavaTrap"),
    };

    /// <summary>Every identity of a kind, in the registry's order.</summary>
    public static List<DictionaryIdentity> Identities(string kind)
    {
        var list = new List<DictionaryIdentity>();
        switch (kind)
        {
            case "protagonist":
                foreach (var (id, _) in Fableland.Debug.ProtagonistRoster.Entries)
                    list.Add(new DictionaryIdentity(kind, id, id));
                break;
            case "boss":
                foreach (BossDef row in BossTable.All) list.Add(new DictionaryIdentity(kind, row.Id, row.DisplayName));
                break;
            case "foe":
                foreach (var (id, name, _) in Foes) list.Add(new DictionaryIdentity(kind, id, name));
                foreach (var (id, name, _) in Obstacles) list.Add(new DictionaryIdentity(kind, id, name));
                foreach (var (id, name, _, _) in Mechanisms) list.Add(new DictionaryIdentity(kind, id, name));
                break;
            case "item":
                foreach (ItemDef def in ItemCatalog.Entries.OrderBy(d => d, Comparer<ItemDef>.Create(ItemCatalog.CompareForDisplay)))
                    list.Add(new DictionaryIdentity(kind, def.Id, def.DisplayName));
                break;
            case "realm":
                foreach (WorldDef world in WorldDef.Pool) list.Add(new DictionaryIdentity(kind, world.Abbr, world.Name, "world"));
                foreach (Zone6VariantDef variant in Zone6Table.Variants) list.Add(new DictionaryIdentity(kind, variant.Id, variant.Name, "zone6"));
                foreach (RealmDef realm in RealmTable.All) list.Add(new DictionaryIdentity(kind, realm.Id, null, "subRealm"));
                break;
        }
        return list;
    }

    public static List<string> Order(string kind) => Identities(kind).Select(i => i.Id).ToList();

    // ── item:<id> ──────────────────────────────────────────────────────────────────────────

    /// <summary>An item's catalog row as a tree, or null when the catalog has no such item. Its numbers
    /// (the cooldowns) carry T60's unit suffixes, plus <c>Days</c> for a day cooldown; its passive and skill
    /// lines are the catalog's own words, the tooltip a player reads today, numbers and all.</summary>
    public static JsonObject ItemTree(string id)
    {
        if (!ItemCatalog.TryGet(id, out ItemDef def)) return null;
        var tags = new JsonArray();
        foreach (ItemTags tag in Enum.GetValues<ItemTags>())
            if (tag != ItemTags.None && def.Tags.HasFlag(tag)) tags.Add(Camel(tag.ToString()));
        var tree = new JsonObject
        {
            ["domain"] = Camel(def.Domain.ToString()),
            ["tags"] = tags,
        };
        if (def.DayCooldownDays > 0) tree["cooldownDays"] = def.DayCooldownDays;
        if (def.SecondCooldownSeconds > 0f) tree["cooldownSec"] = def.SecondCooldownSeconds;
        if (!string.IsNullOrEmpty(def.ConversionTargetDefId)) tree["convertsTo"] = def.ConversionTargetDefId;
        tree["passiveText"] = def.PassiveDescription;
        tree["skillText"] = def.SkillDescription;
        return tree;
    }

    // ── realm:<id> ─────────────────────────────────────────────────────────────────────────

    /// <summary>A realm's rows as a tree: a world by its abbreviation (<c>WorldDef</c>, its law, the boss
    /// that holds its capital), a zone-6 variant by its id (<c>Zone6Table</c>), a sub-realm by its id
    /// (<c>RealmTable</c>). Null when no registry knows the id.</summary>
    public static JsonObject RealmTree(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        WorldDef world = WorldDef.Pool.FirstOrDefault(w => string.Equals(w.Abbr, id, StringComparison.Ordinal));
        if (world != null) return WorldTree(world);
        Zone6VariantDef variant = Zone6Table.Variants.FirstOrDefault(v => string.Equals(v.Id, id, StringComparison.Ordinal));
        if (variant != null) return Zone6Tree(variant);
        return RealmTable.TryGet(id, out RealmDef realm) ? SubRealmTree(realm) : null;
    }

    /// <summary>A world's colour as <c>#RRGGBB</c>, the hex its entry writes.</summary>
    public static string Hex(Godot.Color c) => "#" + c.ToHtml(false).ToUpperInvariant();

    private static JsonObject WorldTree(WorldDef world)
    {
        var tree = new JsonObject
        {
            ["name"] = world.Name,
            ["abbr"] = world.Abbr,
            ["colour"] = Hex(world.Color),
            ["homeProtagonist"] = world.HomeProtagonistId,
            ["capitalBoss"] = BossTable.ForWorld(world.Abbr)?.Id,
        };
        RealmLawDef law = RealmLawTable.ForWorld(world.Abbr);
        if (law != null)
        {
            tree["law"] = new JsonObject
            {
                ["id"] = law.Id,
                ["name"] = law.Name,
                ["nameZh"] = law.NameZh,
                ["realmName"] = law.RealmName,
                ["line"] = law.Summary,
                ["extraJumps"] = law.ExtraJumps,
                ["jumpHeightMult"] = law.JumpHeightScale,
                ["gravityMult"] = law.GravityScale,
                ["moveSpeedMult"] = law.MoveSpeedScale,
                ["appliesToFoes"] = law.AppliesToFoes,
            };
        }
        return tree;
    }

    private static JsonObject Zone6Tree(Zone6VariantDef variant)
    {
        var minis = new JsonArray();
        foreach (string boss in variant.MiniBossIds) minis.Add(boss);
        var tree = new JsonObject
        {
            ["name"] = variant.Name,
            ["nameZh"] = variant.NameZh,
            ["premise"] = variant.Premise,
            ["miniBosses"] = minis,
            ["finalBoss"] = variant.FinalBossId,
            ["finalArenaMap"] = variant.FinalArenaMapId,
            ["defeatHpFloorShare"] = Zone6Table.DefeatHpFloor,
        };
        if (variant.Id == Zone6Table.VoidFrontierId)
        {
            tree["gravity"] = new JsonObject
            {
                ["onArrivalMult"] = Zone6Table.GravityOnArrival,
                ["perWinMult"] = Zone6Table.GravityWinFactor,
                ["perLossMult"] = Zone6Table.GravityLossFactor,
                ["minMult"] = Zone6Table.GravityMin,
                ["maxMult"] = Zone6Table.GravityMax,
            };
        }
        if (variant.Id == Zone6Table.AviciId)
        {
            tree["sealStackCap"] = Zone6Table.SealStackCap;
            var poisons = new JsonObject();
            foreach (Zone6PoisonDef p in Zone6Table.Poisons)
            {
                var row = new JsonObject
                {
                    ["glyph"] = p.Glyph,
                    ["warden"] = p.MiniBossId,
                    ["seal"] = p.SealName,
                    ["sealLine"] = p.SealSummary,
                };
                if (p.ReloadTimePerStack != 0f) row["reloadTimeSharePerStack"] = p.ReloadTimePerStack;
                if (p.DamageTakenPerStack != 0f) row["damageTakenSharePerStack"] = p.DamageTakenPerStack;
                if (p.CooldownPerStack != 0f) row["cooldownSharePerStack"] = p.CooldownPerStack;
                if (p.MoveSpeedLossPerStack != 0f) row["moveSpeedLossSharePerStack"] = p.MoveSpeedLossPerStack;
                if (p.AttackIntervalPerStack != 0f) row["attackIntervalSharePerStack"] = p.AttackIntervalPerStack;
                row["maraLoses"] = p.MaraAbility;
                row["maraLine"] = p.MaraAbilitySummary;
                poisons[p.Id] = row;
            }
            tree["poisons"] = poisons;
        }
        return tree;
    }

    private static JsonObject SubRealmTree(RealmDef realm)
    {
        var openedBy = new JsonArray();
        foreach (string owner in new[] { "PumpKing", "Cleopastar", BossTable.PumpKingId, BossTable.CleopastarId })
            if (RealmTable.SourcesOf(owner).Contains(realm.Id)) openedBy.Add(owner);
        var tree = new JsonObject
        {
            ["kind"] = Camel(realm.Kind.ToString()),
            ["map"] = realm.MapPath,
            ["ratio"] = realm.Ratio,
            ["artExtentM"] = realm.ArtExtentM,
            ["pull"] = Camel(realm.Pull.ToString()),
            ["rideSec"] = realm.RideSeconds,
            ["silencesCastersEnemies"] = realm.SilenceCastersEnemies,
            ["lawsWorld"] = realm.LawsWorld,
            ["borderExit"] = realm.BorderExit,
            ["oneRideEach"] = realm.OneRideEach,
            ["window"] = realm.Window,
            ["openedBy"] = openedBy,
        };
        return tree;
    }

    public static string Camel(string pascal) =>
        string.IsNullOrEmpty(pascal) ? pascal : char.ToLowerInvariant(pascal[0]) + pascal[1..];
}
