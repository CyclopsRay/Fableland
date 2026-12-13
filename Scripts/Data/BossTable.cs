using System;
using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>What a boss row is for. A realm boss holds a world's 4-1 and recruits its
/// protagonist; a zone-6 boss (Docs/Zone6.gdd) is a character of the run's last stage — a
/// mini-boss on an LV5 node or the final boss on the core — and recruits nobody.</summary>
public enum BossRole
{
    Realm,
    Zone6Mini,
    Zone6Final,
}

/// <summary>
/// One BOSS: the protagonist a realm's 4-1 node pits you against, and — once beaten —
/// recruits to your roster (NODES.gdd §4.5, FOES.gdd §8).
///
/// A boss fights with its protagonist's own kit but is NOT that protagonist: it has its own
/// table row, with its own bulk, damage, poise, magazine and cooldowns. The class behind
/// <see cref="ScenePath"/> inherits the protagonist's class and reads everything that
/// differs from here, so "what makes the boss different" is one row, not code.
/// </summary>
public sealed class BossDef
{
    /// <summary>Stable snake_case id (T20 §1) — what an AdventureContext carries.</summary>
    public string Id { get; init; }

    /// <summary>The name on the boss bar.</summary>
    public string DisplayName { get; init; }

    /// <summary>Roster id of the protagonist this boss is, granted on victory.</summary>
    public string ProtagonistId { get; init; }

    /// <summary>The world whose LV4 node this boss holds (`MapGDD.md` §2 abbreviation).</summary>
    public string WorldAbbr { get; init; }

    /// <summary>`res://` scene rooted in the boss's class.</summary>
    public string ScenePath { get; init; }

    /// <summary>This boss's numeric file under <c>Data/Balance/</c> (T60 §2): its <c>boss</c> block and
    /// its <c>magazine</c> — and, for a boss with a kit of its own, the kit's numbers.</summary>
    public string NumbersPath { get; init; }

    /// <summary>The type the file reads through (<c>BalanceCheck</c> holds it to it).</summary>
    public Type NumbersType { get; init; } = typeof(BossNumbers);

    /// <summary>The file's <c>boss</c> block, read through the loader's cache: every number below.</summary>
    public BossBlock Numbers => Balance.Section<BossBlock>(NumbersPath, "boss");

    /// <summary>HP at foe level 1. Multiplied by the day's `FoeStats` HP multiplier, like
    /// every foe, so the day axis keeps its meaning in a boss room (FOES.gdd §1).</summary>
    public float BaseHp => Numbers.BaseHp;

    /// <summary>Share of the protagonist kit's damage this boss deals at foe level 1
    /// (then × the day's ATK multiplier). A kit balanced for hitting crabs hits a
    /// 150–300 HP player much too hard at 1.</summary>
    public float DamageScale => Numbers.DamageScale;

    /// <summary>Share of an incoming hit's knockback / gain-no window the boss takes
    /// (poise). 1 = flinches like a protagonist.</summary>
    public float KnockbackTaken => Numbers.KnockbackTaken;
    public float StunTaken => Numbers.StunTaken;

    /// <summary>Multiplier on the kit's skill cooldowns (below 1 = quicker).</summary>
    public float CooldownScale => Numbers.CooldownScale;

    /// <summary>A boss's ult ring (`Realms.gdd` §13, the owner, 2026-11-28): it fills this much
    /// every second of the fight, and this much per point of damage the boss deals or takes.
    /// Players fill theirs more slowly (their kit's own rates, nothing over time).</summary>
    public float UltRingPerSecond => Numbers.UltRingPerSec;
    public float UltRingPerDamage => Numbers.UltRingPerDamage;

    /// <summary>The boss's own basic-attack magazine: its file's <c>magazine</c>.</summary>
    public CharacterAmmoDef Ammo => Balance.Section<MagazineNumbers>(NumbersPath, "magazine").ToAmmoDef(Id);

    /// <summary>A wonder item the boss holds, or null. Reserved: no boss holds one yet.</summary>
    public string HeldItemDefId { get; init; }

    /// <summary>How often the boss's brain makes a decision — its reaction time.</summary>
    public float DecisionSeconds => Numbers.DecisionSec;

    /// <summary>Its size and its walking speed, as multiples of its kit's (FOES.gdd §8.2).</summary>
    public float SizeScale => Numbers.SizeScale;
    public float GaitScale => Numbers.GaitScale;

    /// <summary>× the setting its story, node and day give its wish to attack (FOES.gdd §8.4b).</summary>
    public float AggressionScale => Numbers.AggressionScale;

    /// <summary>Realm boss, or a zone-6 mini-boss / final boss (Docs/Zone6.gdd).</summary>
    public BossRole Role { get; init; } = BossRole.Realm;

    /// <summary>The <c>Zone6Table</c> variant a zone-6 boss belongs to; empty for a realm boss.</summary>
    public string Zone6Variant { get; init; } = "";

    /// <summary>Whether beating it puts <see cref="ProtagonistId"/> on the roster. Only a realm
    /// boss recruits; a zone-6 boss fields another kit as its stand-in and recruits nobody.</summary>
    public bool Recruits => Role == BossRole.Realm && !string.IsNullOrWhiteSpace(ProtagonistId);

    /// <summary>One line on who it is (zone 6: the look and skills its own kit is built from —
    /// Docs/Zone6.gdd §4–§5 is the authority).</summary>
    public string Concept { get; init; } = "";

    /// <summary>A field mechanic the fight runs whatever kit the boss fields (Docs/Zone6.gdd):
    /// "styx_tide" — the Unwritten's floor-sweeping wave; "wheel" — Māra's Wheel of Becoming
    /// (Docs/Mara.gdd §4). Empty for none.</summary>
    public string Signature { get; init; } = "";
}

/// <summary>
/// Read-only registry of bosses (T20 §1). Pure C#. Each row is a boss's identity and wiring;
/// its numbers are its file under <c>Data/Balance/Bosses/</c> (T60, v0.16), read through the row.
/// A realm boss follows one rule (FOES.gdd §8.2, TBD #2 settled by the owner's "Yes, as proposed",
/// 2026-12-11): three times its hero's HP, 0.6 of its damage, BOSS PumpKing's poise and ring, and one
/// notch on its signature. The zone-6 rows' numbers are still first-pass.
/// </summary>
public static class BossTable
{
    public const string PumpKingId = "boss_pumpking";

    /// <summary>BOSS PumpKing — lord of the Kingdom of Horror, met on his castle's balcony
    /// (FOES.gdd §8.3). Same head, same shell, same Soul Form as the protagonist. His numbers:
    /// <c>Bosses/PumpKing.json</c> (600 HP at foe level 1, damage ×0.6, poise 0.4 / 0.25, one head
    /// on a 1.5 s reload).</summary>
    public static readonly BossDef PumpKing = new()
    {
        Id = PumpKingId,
        DisplayName = "BOSS PumpKing",
        ProtagonistId = "PumpKing",
        WorldAbbr = "KH",
        ScenePath = "res://Scenes/Bosses/BossPumpKing.tscn",
        NumbersPath = "Bosses/PumpKing",
        NumbersType = typeof(BossPumpKingNumbers),
        HeldItemDefId = null,    // "extra holding item" knob — none yet
    };

    public const string PomegraknightId = "boss_pomegraknight";

    /// <summary>BOSS Pomegraknight — the Vanilla Kingdom's own, met in the castle's Royal Garden or on its
    /// sea wall (FOES.gdd §8.3b). Same combo, Blush, Fire Tornado, seeds and Grenade as the protagonist.
    /// Her numbers: <c>Bosses/Pomegraknight.json</c> (600 HP at foe level 1, damage ×0.6, poise 0.4 / 0.25,
    /// Blush every 7 s; the hero's magazine).</summary>
    public static readonly BossDef Pomegraknight = new()
    {
        Id = PomegraknightId,
        DisplayName = "BOSS Pomegraknight",
        ProtagonistId = "Pomegraknight",
        WorldAbbr = "VK",
        ScenePath = "res://Scenes/Bosses/BossPomegraknight.tscn",
        NumbersPath = "Bosses/Pomegraknight",
        NumbersType = typeof(BossPomegraknightNumbers),
        HeldItemDefId = null,    // no boss holds an item yet (FOES.gdd §8.2)
    };

    public const string PixolotlId = "boss_pixolotl";

    /// <summary>BOSS Pixolotl — the Forgotten's own, met in the Forgotten City's boss arena (FOES.gdd §8.3c).
    /// Same bubbles, garland, RANIBOBER, Sobrecarga and Camino de Cempasúchil as the protagonist. Her numbers:
    /// <c>Bosses/Pixolotl.json</c> (450 HP at foe level 1, damage ×0.6, poise 0.4 / 0.25, RANIBOBER every
    /// 10 s; the hero's magazine and bubbles).</summary>
    public static readonly BossDef Pixolotl = new()
    {
        Id = PixolotlId,
        DisplayName = "BOSS Pixolotl",
        ProtagonistId = "Pixolotl",
        WorldAbbr = "TF",
        ScenePath = "res://Scenes/Bosses/BossPixolotl.tscn",
        NumbersPath = "Bosses/Pixolotl",
        NumbersType = typeof(BossPixolotlNumbers),
        HeldItemDefId = null,    // no boss holds an item yet (FOES.gdd §8.2)
    };

    public const string CleopastarId = "boss_cleopastar";

    /// <summary>BOSS Cleopastar — Starland's own, met in the Starfield's boss arena (FOES.gdd §8.3d). Same
    /// Glows, stars, Nut's Decree, Eye of Ra and Duat Gate as the protagonist. Her numbers:
    /// <c>Bosses/Cleopastar.json</c> (540 HP at foe level 1, damage ×0.6, poise 0.4 / 0.25, the Eye of Ra every
    /// 8 s; the hero's Glows and stars).</summary>
    public static readonly BossDef Cleopastar = new()
    {
        Id = CleopastarId,
        DisplayName = "BOSS Cleopastar",
        ProtagonistId = "Cleopastar",
        WorldAbbr = "SL",
        ScenePath = "res://Scenes/Bosses/BossCleopastar.tscn",
        NumbersPath = "Bosses/Cleopastar",
        NumbersType = typeof(BossCleopastarNumbers),
        HeldItemDefId = null,    // no boss holds an item yet (FOES.gdd §8.2)
    };

    // ── Zone 6 (Docs/Zone6.gdd) ───────────────────────────────────────────────────────────
    // Every zone-6 boss fields the stand-in kit — BOSS PumpKing's scene — until its own kit is
    // built, the same interim rule every realm's boss follows (v0.11.0). The concept line is
    // what its kit is to be. Numbers (each boss's file) are first-pass: a mini-boss is a realm
    // boss's bulk at its zone-6 foe level (7), the final bosses a half again at level 8.

    private static BossDef Zone6Boss(string id, string name, BossRole role, string variant, string concept,
        string file, string signature = "") => new()
    {
        Id = id,
        DisplayName = name,
        ProtagonistId = "",
        WorldAbbr = "XX",
        ScenePath = PumpKing.ScenePath,
        NumbersPath = "Bosses/" + file,
        Role = role,
        Zone6Variant = variant,
        Concept = concept,
        Signature = signature,
    };

    /// <summary>The same row on a kit of its own: its scene, and its file read as a fighter's
    /// (body, magazine, boss block, the kit's sections). Its damage share and bulk stay the boss
    /// block's, so a kit's numbers (Zone6.gdd) scale like every boss's: × the share × the node's
    /// foe level.</summary>
    private static BossDef WithKit(BossDef row, string scenePath, Type numbersType) => new()
    {
        Id = row.Id, DisplayName = row.DisplayName, ProtagonistId = row.ProtagonistId, WorldAbbr = row.WorldAbbr,
        ScenePath = scenePath, NumbersPath = row.NumbersPath, NumbersType = numbersType,
        Role = row.Role, Zone6Variant = row.Zone6Variant, Concept = row.Concept, Signature = row.Signature,
    };

    private const string VF = "void_frontier";
    private const string AV = "avici";

    // The first two with kits of their own (v0.12.1): their own scene, their own magazine.
    public static readonly BossDef Ferryman = WithKit(Zone6Boss("z6_ferryman", "The Ferryman (渡魂人)", BossRole.Zone6Mini, VF,
        "A hooded giant in a skiff: amber lantern, oar, obols. Oar Sweep, Obol Toss (the toll drains ult charge), Undertow, Skiff Ram.",
        "Ferryman"),
        "res://Scenes/Bosses/Ferryman.tscn", typeof(FerrymanNumbers));
    public static readonly BossDef Weigher = Zone6Boss("z6_weigher", "The Weigher of Hearts (称心官)", BossRole.Zone6Mini, VF,
        "A jackal-headed judge, gold collar, a balance. Feather Fan, Judgement (tilting pan platforms; the low pan sinks into a hazard), Devourer's Jaws.",
        "Weigher");
    public static readonly BossDef MengPo = Zone6Boss("z6_meng_po", "Meng Po of the Naihe Bridge (孟婆)", BossRole.Zone6Mini, VF,
        "A small old woman: iron ladle, cauldron, red lantern, bowls. Soup Lob (Forget: your next skill press within 4 s fails), Ladle Sweep, Bridge Mist; one long bridge.",
        "MengPo");
    public static readonly BossDef Xolotl = Zone6Boss("z6_xolotl", "Xolotl, the Soul-Dog of Mictlan (冥犬修洛特)", BossRole.Zone6Mini, VF,
        "A skeletal dog-god on backward feet, jade collar, lightning. Pounce, Carry (a 1.5 s drag), Lightning Howl.",
        "Xolotl");
    public static readonly BossDef StingyJack = Zone6Boss("z6_stingy_jack", "Stingy Jack, the Lantern Wanderer (守灯杰克)", BossRole.Zone6Mini, VF,
        "A lanky wanderer with an ember in a carved turnip. Ember Toss (sets OnFire), Lantern Step, Lights Out (3 s of dark).",
        "StingyJack");
    public static readonly BossDef Unwritten = Zone6Boss("z6_unwritten", "The Unwritten (无名者)", BossRole.Zone6Final, VF,
        "A faceless figure of torn pages and erased ink, a hole for a face. Styx Tide (jump the wave or be carried), Rising Tide, Borrowed Shapes, Blank Page.",
        "Unwritten", signature: "styx_tide");

    public static readonly BossDef Preta = Zone6Boss("z6_preta", "Preta, the Hungry Ghost (饿鬼)", BossRole.Zone6Mini, AV,
        "贪 Greed. A grey-green ghost, a huge belly, a needle throat. Gorge (inhales; swallowed projectiles heal it), Spew, Hungry Grasp.",
        "Preta");
    public static readonly BossDef Asura = WithKit(Zone6Boss("z6_asura", "Asura of Wrath (修罗)", BossRole.Zone6Mini, AV,
        "嗔 Anger. Three faces, six arms, tiger skin, a flame aureole. Six-Arm Flurry, Wrath Fire, Vajra Throw, Rising Wrath.",
        "Asura"),
        "res://Scenes/Bosses/AsuraWrath.tscn", typeof(AsuraNumbers));
    public static readonly BossDef Boar = Zone6Boss("z6_boar", "The Boar of Delusion (痴猪)", BossRole.Zone6Mini, AV,
        "痴 Delusion. A black boar with closed eyes. Blind Charge (stuns itself on a wall), Mirror Herd, Mire (left and right swap).",
        "Boar");
    public static readonly BossDef FallenDeva = Zone6Boss("z6_fallen_deva", "The Fallen Deva (衰天)", BossRole.Zone6Mini, AV,
        "慢 Pride. A god in the five decays. Heavy Halo, Wilting Garland, Pride's Armour (poise, and a phase that takes 70% less damage).",
        "FallenDeva");
    public static readonly BossDef OxHorse = Zone6Boss("z6_ox_horse", "Ox-Head and Horse-Face (牛头马面)", BossRole.Zone6Mini, AV,
        "疑 Doubt. Two wardens. Two Minds (only the real one takes damage; they swap), Chain Hook, Trident Feint.",
        "OxHorse");
    // Avīci's dark leader on his own kit (v0.12.3): the Wheel of Becoming is his signature — it
    // turns whatever kit stands in — and each warden you beat seals one realm of it (Mara.gdd).
    public static readonly BossDef Mara = WithKit(Zone6Boss("z6_mara", "Māra Pāpīyas (天魔波旬)", BossRole.Zone6Final, AV,
        "Lord of the Wheel of Life: black-blue, three eyes, a crown of five skulls; a colossus behind the arena holds the wheel. The realm under his fangs lends him its poison's power — Iron Throne, Wrath, Devour, Doubt, Delusion; only the human realm opens him. Claw Rake, Noose of Craving, Hand of the Wheel.",
        "Mara", signature: WheelTable.Signature),
        "res://Scenes/Bosses/Mara.tscn", typeof(MaraNumbers));

    private static readonly BossDef[] Rows =
    {
        PumpKing, Pomegraknight, Pixolotl, Cleopastar,
        Ferryman, Weigher, MengPo, Xolotl, StingyJack, Unwritten,
        Preta, Asura, Boar, FallenDeva, OxHorse, Mara,
    };

    public static IReadOnlyList<BossDef> All => Rows;

    public static bool TryGet(string id, out BossDef def)
    {
        def = null;
        if (string.IsNullOrWhiteSpace(id)) return false;
        foreach (BossDef row in Rows)
        {
            if (string.Equals(row.Id, id, StringComparison.Ordinal))
            {
                def = row;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The boss a realm fields while its own protagonist has no boss kit — the owner's interim
    /// rule (v0.11.0): "use PumpKing Boss as the BOSS for every realm for now". It is what
    /// makes every realm's 4-1 a real boss fight to test against; each world gets its own row
    /// as its boss is built, and this then covers only the worlds still without one.
    /// </summary>
    public static BossDef StandIn => PumpKing;

    /// <summary>The boss whose home this world is, or null while that world's protagonist
    /// has no boss kit yet. Realm bosses only: zone 6's characters hold no world.</summary>
    public static BossDef HomeBossOf(string worldAbbr)
    {
        if (string.IsNullOrWhiteSpace(worldAbbr)) return null;
        string wanted = worldAbbr.Trim();
        foreach (BossDef row in Rows)
            if (row.Role == BossRole.Realm && string.Equals(row.WorldAbbr, wanted, StringComparison.OrdinalIgnoreCase)) return row;
        return null;
    }

    /// <summary>The realm bosses — the rows that hold a world's 4-1.</summary>
    public static List<BossDef> RealmBosses() => new List<BossDef>(Rows).FindAll(row => row.Role == BossRole.Realm);

    /// <summary>The zone-6 bosses, mini-bosses before final bosses, in table order.</summary>
    public static List<BossDef> Zone6Bosses() => new List<BossDef>(Rows).FindAll(row => row.Role != BossRole.Realm);

    /// <summary>The boss that holds a world's LV4 node: the world's own, else
    /// <see cref="StandIn"/>. Null only for no world at all.</summary>
    public static BossDef ForWorld(string worldAbbr) =>
        string.IsNullOrWhiteSpace(worldAbbr) ? null : HomeBossOf(worldAbbr) ?? StandIn;

    /// <summary>Boot validation (T10 §5): every violation, not just the first.</summary>
    public static List<string> Validate()
    {
        var problems = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var worlds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (BossDef row in Rows)
        {
            string name = string.IsNullOrWhiteSpace(row.Id) ? "(no id)" : row.Id;
            if (string.IsNullOrWhiteSpace(row.Id)) problems.Add("BossTable: a row has no id");
            else if (!ids.Add(row.Id)) problems.Add($"BossTable: id '{row.Id}' is used twice");
            if (row.Role == BossRole.Realm)
            {
                if (string.IsNullOrWhiteSpace(row.WorldAbbr)) problems.Add($"BossTable {name}: no world");
                else if (!worlds.Add(row.WorldAbbr)) problems.Add($"BossTable {name}: world '{row.WorldAbbr}' already has a boss");
                if (string.IsNullOrWhiteSpace(row.ProtagonistId)) problems.Add($"BossTable {name}: no protagonist to recruit");
            }
            else
            {
                // A zone-6 boss holds no world and recruits nobody: its kit is a stand-in.
                if (!string.Equals(row.WorldAbbr, "XX", StringComparison.Ordinal)) problems.Add($"BossTable {name}: a zone-6 boss belongs to zone 6 (XX), not '{row.WorldAbbr}'");
                if (!string.IsNullOrWhiteSpace(row.ProtagonistId)) problems.Add($"BossTable {name}: a zone-6 boss recruits nobody");
                if (string.IsNullOrWhiteSpace(row.Zone6Variant)) problems.Add($"BossTable {name}: names no zone-6 variant");
            }
            if (string.IsNullOrWhiteSpace(row.ScenePath)) problems.Add($"BossTable {name}: no scene");
            if (string.IsNullOrWhiteSpace(row.DisplayName)) problems.Add($"BossTable {name}: no display name");
            if (string.IsNullOrWhiteSpace(row.NumbersPath)) { problems.Add($"BossTable {name}: names no numeric file"); continue; }
            try
            {
                ValidateNumbers(row, name, problems);
            }
            catch (BalanceException e)
            {
                problems.Add($"BossTable {name}: {e.Message}");
            }
        }
        return problems;
    }

    /// <summary>The row's numbers, from its file.</summary>
    private static void ValidateNumbers(BossDef row, string name, List<string> problems)
    {
        {
            if (!(row.BaseHp > 0f)) problems.Add($"BossTable {name}: BaseHp must be positive");
            if (!(row.DamageScale > 0f)) problems.Add($"BossTable {name}: DamageScale must be positive");
            if (row.KnockbackTaken < 0f || row.StunTaken < 0f) problems.Add($"BossTable {name}: poise shares cannot be negative");
            if (!(row.CooldownScale > 0f)) problems.Add($"BossTable {name}: CooldownScale must be positive");
            if (!(row.DecisionSeconds > 0f)) problems.Add($"BossTable {name}: DecisionSeconds must be positive");
            if (row.Ammo == null) problems.Add($"BossTable {name}: no magazine");
            else if (row.Ammo.Capacity < 1 || row.Ammo.ReloadSize < 1) problems.Add($"BossTable {name}: magazine capacity and reload size must be at least 1");
        }
    }

    /// <summary>The row whose numeric file this is, or null.</summary>
    public static BossDef RowOfPath(string numbersPath)
    {
        foreach (BossDef row in Rows) if (row.NumbersPath == numbersPath) return row;
        return null;
    }
}
