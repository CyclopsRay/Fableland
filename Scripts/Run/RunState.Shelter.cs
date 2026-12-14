using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Debug;
using Fableland.Items;
using Fableland.Map;

namespace Fableland.Run;

/// <summary>
/// What fire spirits do to one fighter (NODES.gdd §5.5). Every amount is in <b>points of the fighter's
/// ORIGINAL max HP</b>: its kind's own, 100 of them, whatever the run has added since. So Pomegraknight's
/// 30 points are 60 HP on every day of every run, and nothing here needs to know that she has 200.
/// </summary>
/// <param name="Spirits">How many were given.</param>
/// <param name="Heal">What they would heal with nothing in the way: their count times the file's share.</param>
/// <param name="HpBefore">The fighter's HP before them.</param>
/// <param name="MaxBefore">Its max HP before them: 100, and what the run added.</param>
/// <param name="HpAfter">Its HP after them.</param>
/// <param name="MaxAfter">Its max HP after them: more than before only where they healed past full.</param>
public readonly record struct FireSpiritOutcome(int Spirits, float Heal, float HpBefore, float MaxBefore, float HpAfter, float MaxAfter)
{
    /// <summary>The healing that found no room: what was healed past full.</summary>
    public float Excess => Math.Max(0f, HpBefore + Heal - MaxBefore);

    /// <summary>The max HP the excess became, for the rest of the run.</summary>
    public float Grown => MaxAfter - MaxBefore;

    /// <summary>The HP share the fighter is left at (what a <see cref="ProtagonistState"/> keeps).</summary>
    public float RatioAfter => MaxAfter > 0f ? Math.Clamp(HpAfter / MaxAfter, 0f, 1f) : 0f;

    /// <summary>Points of the kind's own max HP, as HP of a kind whose own max is <paramref name="baseHp"/>.</summary>
    public static float AsHp(float points, float baseHp) => points * baseHp / 100f;
}

/// <summary>What a chest shows and has given: the ship's sea chest, or a hub's.</summary>
/// <param name="NodeId">The shelter it stands in.</param>
/// <param name="AboardShip">True for the ship's sea chest.</param>
/// <param name="Offer">The items it shows, in the order the seed dealt them.</param>
/// <param name="Taken">The items taken from it, in order.</param>
/// <param name="PicksLeft">How many may still be taken.</param>
/// <param name="IsAChoice">Whether it shows more than may be taken.</param>
public sealed record ChestView(string NodeId, bool AboardShip, IReadOnlyList<string> Offer, IReadOnlyList<string> Taken, int PicksLeft, bool IsAChoice);

/// <summary>
/// A shelter's rules beyond its ways out (NODES.gdd §5; 2026-12-14, the owner's hub brief): the campfire's
/// fire spirits, the ship's whetstone and anvil, and a hub's chest. Every number is the run's story's
/// (<see cref="BlessingRules"/>, <see cref="HubRules"/>, <see cref="ShipRules"/>): a harder story changes a
/// file, never this.
/// </summary>
public partial class RunState
{
    /// <summary>What a shelter's Blessing asks and gives in this run's story.</summary>
    public BlessingNumbers BlessingRules => StoryRow.Numbers.Blessing;

    /// <summary>A Transportation Hub's own rules in this run's story.</summary>
    public HubNumbers HubRules => StoryRow.Numbers.Hub;

    // ── The day's stamina ────────────────────────────────────────────────────────────────────

    /// <summary>Whether the player has the stamina a station that takes the day's stamina asks for
    /// (<c>blessing.staminaNeeded</c>): a hub's Blessing, a sharpening aboard a ship that charges for it.</summary>
    public bool HasStaminaForABlessing => Stamina >= BlessingRules.StaminaNeeded;

    // ── The campfire's fire spirits ──────────────────────────────────────────────────────────

    /// <summary>
    /// What <paramref name="spirits"/> fire spirits do to a fighter at <paramref name="hpRatio"/> of a max
    /// HP of <paramref name="maxPoints"/> points of its kind's own. A spirit heals the file's share of the
    /// ORIGINAL max HP (100 points), not of what the fighter has grown to. Healing past full is not lost:
    /// one point of max HP for every <c>fireSpiritExcessPerMaxHp</c> of it, kept for the run, and the
    /// fighter is left full at the new max. Pure: the order spirits are given in changes nothing, so a
    /// split can be shown before it is made.
    /// </summary>
    public static FireSpiritOutcome FireSpiritsOn(float hpRatio, float maxPoints, int spirits, BlessingNumbers rules)
    {
        float max = Math.Max(1f, maxPoints);
        float hp = Math.Clamp(hpRatio, 0f, 1f) * max;
        int given = Math.Max(0, spirits);
        float heal = given * rules.FireSpiritHealShare * 100f;
        float excess = Math.Max(0f, hp + heal - max);
        float grown = rules.FireSpiritExcessPerMaxHp > 0f ? excess / rules.FireSpiritExcessPerMaxHp : 0f;
        float maxAfter = max + grown;
        float hpAfter = excess > 0f ? maxAfter : hp + heal;
        return new FireSpiritOutcome(given, heal, hp, max, hpAfter, maxAfter);
    }

    /// <summary>A fighter's max HP today, in points of its kind's own (100 with nothing added).</summary>
    public float MaxHpPoints(ProtagonistState p) => 100f + EffectiveMaxHpPoints(p);

    /// <summary>What that many fire spirits would do to this fighter now. Changes nothing.</summary>
    public FireSpiritOutcome FireSpiritOutcome(ProtagonistState p, int spirits) =>
        FireSpiritsOn(p?.HpRatio ?? 1f, MaxHpPoints(p), spirits, BlessingRules);

    /// <summary>
    /// Give the campfire's fire spirits out: <paramref name="gifts"/> says how many each fighter gets.
    /// Only a member of the active team can be given one, and no more can be given than the fire gives
    /// (<c>blessing.fireSpirits</c>). Fewer may be: a spirit not given is gone, and that is the caller's to
    /// say first (the fire's window does). Nothing is saved here and no Blessing spent: the shelter's
    /// screen does both, as for every Blessing. False, and nothing changed, for a split that breaks a rule.
    /// </summary>
    public bool TryGiveFireSpirits(IReadOnlyDictionary<string, int> gifts, out string reason)
    {
        reason = null;
        if (gifts == null) { reason = "No spirits were given."; return false; }
        var team = new List<string>(CaptureBattleTeam().MemberIds);
        int total = 0;
        foreach (KeyValuePair<string, int> gift in gifts)
        {
            if (gift.Value < 0) { reason = "A spirit cannot be taken from a fighter."; return false; }
            if (gift.Value == 0) continue;
            if (!team.Contains(gift.Key) || FindProtagonist(gift.Key) == null)
            {
                reason = $"{gift.Key} is not in the team: a fire spirit goes to a fighter of the active team.";
                return false;
            }
            total += gift.Value;
        }
        if (total > BlessingRules.FireSpirits)
        {
            reason = $"The fire gives {BlessingRules.FireSpirits} spirit{(BlessingRules.FireSpirits == 1 ? "" : "s")}, not {total}.";
            return false;
        }
        foreach (string id in team)   // the team's order, so the log reads as the window does
        {
            if (!gifts.TryGetValue(id, out int spirits) || spirits <= 0) continue;
            ProtagonistState p = FindProtagonist(id);
            FireSpiritOutcome outcome = FireSpiritOutcome(p, spirits);
            p.SpiritMaxHpPoints += outcome.Grown;
            p.HpRatio = outcome.RatioAfter;
            DebugManager.Instance?.LogHeal(outcome.HpAfter - outcome.HpBefore,
                $"{spirits} fire spirit{(spirits == 1 ? "" : "s")} to {id}: +{outcome.HpAfter - outcome.HpBefore:0.#} points of HP, +{outcome.Grown:0.##} of max HP");
        }
        return true;
    }

    // ── Sharpening ───────────────────────────────────────────────────────────────────────────

    /// <summary>Sharpen Weapon: the story's ATK, to every fighter, for the rest of the run.</summary>
    public void SharpenWeapon() => AddAtk(BlessingRules.SharpenAtk);

    /// <summary>Sharpen Armor: the story's DEF, to every fighter, for the rest of the run.</summary>
    public void SharpenArmor() => AddDef(BlessingRules.SharpenDef);

    /// <summary>How many sharpenings the ship's whetstone and anvil still have between them.</summary>
    public int ShipSharpensLeft =>
        Graph?.Ship == null ? 0 : Math.Max(0, ShipRules.Sharpens - ShipSharpensUsed);

    /// <summary>
    /// Use one of the ship's sharpenings, aboard. False, with the reason, ashore, with none left, or
    /// without the stamina it asks for where the story makes it cost the day. The caller sharpens and,
    /// where it costs the day, ends the day (which saves); a free one is saved here.
    /// </summary>
    public bool TryUseShipSharpening(out string reason)
    {
        reason = null;
        if (Graph?.Ship == null || CurrentNodeId != Graph.Ship.Id) { reason = "The whetstone and the anvil are aboard the ship."; return false; }
        if (ShipSharpensLeft <= 0) { reason = "The ship has no sharpening left to give."; return false; }
        if (ShipRules.SharpenTakesTheDay && !HasStaminaForABlessing) { reason = "No stamina left today."; return false; }
        ShipSharpensUsed++;
        return true;
    }

    // ── A hub's chest ────────────────────────────────────────────────────────────────────────

    // What has been taken from each hub's chest, by the hub's node id. Whether a hub has a chest and
    // what it shows are the seed's: only this is the run's, and saved.
    private readonly Dictionary<string, List<string>> _hubChestTaken = new(StringComparer.Ordinal);

    /// <summary>The stream a hub's chest is decided and dealt on: the hub's own, so no other draw moves and
    /// no hub's chest depends on another's (<c>seed:hub:chest:&lt;node&gt;</c>).</summary>
    private DetRandom HubChestStream(string nodeId) => Rng.Sub("hub:chest:" + nodeId);

    /// <summary>
    /// Whether this Transportation Hub holds a chest: the run's seed decides, hub by hub, at the story's
    /// share (<c>hub.chestShare</c>). The same run always answers the same. Never an Eidolon Shelter, the
    /// Last Shelter or the ship (which has its sea chest).
    /// </summary>
    public bool HubHasChest(string nodeId)
    {
        MapNode node = FindNode(nodeId);
        if (node == null || node.Kind != NodeKind.TransportHub || node.IsShip || Rng == null) return false;
        return HubChestStream(nodeId).Chance(HubRules.ChestShare);
    }

    /// <summary>What a hub's chest shows: as the ship's sea chest, as many of the story's pool as the story
    /// allows (<see cref="ShipRules"/>), dealt for this hub by its own stream. Empty for a hub with none.</summary>
    public List<string> HubChestOffer(string nodeId)
    {
        var pool = new List<string>();
        if (!HubHasChest(nodeId)) return pool;
        ShipNumbers rules = ShipRules;
        foreach (string id in rules.ChestPool)
            if (ItemCatalog.Contains(id) && !pool.Contains(id)) pool.Add(id);
        DetRandom stream = HubChestStream(nodeId);
        stream.Chance(HubRules.ChestShare);   // the draw that decided the chest: the deal comes after it
        stream.Shuffle(pool);
        return pool.GetRange(0, Math.Clamp(rules.ChestChoices, 0, pool.Count));
    }

    /// <summary>What has been taken from a hub's chest, in order.</summary>
    public IReadOnlyList<string> HubChestTaken(string nodeId) =>
        nodeId != null && _hubChestTaken.TryGetValue(nodeId, out List<string> taken) ? taken : Array.Empty<string>();

    /// <summary>The chest that stands in a shelter, the ship's or a hub's, or null where there is none.</summary>
    public ChestView ChestAt(string nodeId)
    {
        if (IsShip(nodeId))
        {
            List<string> shown = ShipChestOffer();
            return new ChestView(nodeId, true, shown, ShipChestTaken, ShipChestPicksLeft, ShipChestIsAChoice);
        }
        if (!HubHasChest(nodeId)) return null;
        List<string> offer = HubChestOffer(nodeId);
        IReadOnlyList<string> taken = HubChestTaken(nodeId);
        int allowed = Math.Min(ShipRules.ChestPicks, offer.Count);
        return new ChestView(nodeId, false, offer, taken, Math.Max(0, allowed - taken.Count), offer.Count > allowed);
    }

    /// <summary>
    /// Take an item from the chest of the shelter the player stands in: the ship's sea chest, or a hub's.
    /// As from the sea chest, it goes to the lead's hand when that is empty, else to the backpack, and the
    /// run is saved at once: a chest opened stays opened.
    /// </summary>
    public bool TryTakeFromChest(string nodeId, string defId, out string reason)
    {
        if (IsShip(nodeId)) return TryTakeFromShipChest(defId, out reason);
        reason = null;
        ChestView chest = ChestAt(nodeId);
        if (chest == null) { reason = "There is no chest here."; return false; }
        if (CurrentNodeId != nodeId) { reason = "The chest is in its hub."; return false; }
        if (chest.PicksLeft <= 0) { reason = "The chest has given what it had."; return false; }
        if (Contains(chest.Taken, defId) || !Contains(chest.Offer, defId)) { reason = "That is not in the chest."; return false; }
        if (!_hubChestTaken.TryGetValue(nodeId, out List<string> taken)) _hubChestTaken[nodeId] = taken = new List<string>();
        taken.Add(defId);
        AddItem(defId);
        BattleTeamSnapshot team = CaptureBattleTeam();
        ProtagonistState lead = team.Count > 0 ? FindProtagonist(team.MemberIds[team.InitialIndex]) : null;
        if (lead != null && string.IsNullOrEmpty(lead.HeldItemDefId)) HoldItem(lead, defId, fromBackpack: true);
        if (!SaveActiveRun(out string saveError))
            GD.PushError($"[RunState] Hub-chest save failed: {saveError}");
        return true;
    }

    private static bool Contains(IReadOnlyList<string> list, string id)
    {
        foreach (string item in list) if (item == id) return true;
        return false;
    }

    private void SaveHubChests(MapSaveData map)
    {
        var chests = new List<HubChestSaveData>();
        var ids = new List<string>(_hubChestTaken.Keys);
        ids.Sort(StringComparer.Ordinal);
        foreach (string id in ids)
            if (_hubChestTaken[id].Count > 0)
                chests.Add(new HubChestSaveData { NodeId = id, Taken = new List<string>(_hubChestTaken[id]) });
        map.HubChests = chests.Count > 0 ? chests : null;
    }

    /// <summary>A save from before the hubs' chests has none taken from: every chest its seed gives it is
    /// still shut.</summary>
    private void RestoreHubChests(MapSaveData map)
    {
        _hubChestTaken.Clear();
        if (map?.HubChests == null) return;
        foreach (HubChestSaveData chest in map.HubChests)
        {
            if (chest == null || string.IsNullOrWhiteSpace(chest.NodeId) || chest.Taken == null) continue;
            var taken = new List<string>();
            foreach (string id in chest.Taken)
                if (!string.IsNullOrWhiteSpace(id)) taken.Add(id);
            if (taken.Count > 0) _hubChestTaken[chest.NodeId] = taken;
        }
    }
}
