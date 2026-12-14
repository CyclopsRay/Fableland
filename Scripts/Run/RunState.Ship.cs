using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Debug;
using Fableland.Items;
using Fableland.Map;

namespace Fableland.Run;

/// <summary>
/// The story and the ship (NODES.gdd §11; v0.22). A run tells one <b>story</b> — its difficulty, chosen
/// before the starting realm — and starts aboard a <b>ship</b> at sea off its home realm. The player
/// chooses a town of the realm's lowest level to land at; the ship moors beside it and stays on the map
/// as a shelter with a sea chest, a team board and an enchanting altar. What the chest and the altar give
/// is the story's (<see cref="ShipRules"/>, a numeric file): nothing here names a count.
///
/// The ship is the run's own addition to its map, like a bridge of Eidolon: the generator makes none, so
/// no seed's map moves, and a run saved before the ship has none (<see cref="Ship"/> is null) and plays
/// on as it did.
/// </summary>
public partial class RunState
{
    // ── The story ────────────────────────────────────────────────────────────────────────────

    /// <summary>The story this run tells, by id (<see cref="StoryTable"/>). An id this build does not know
    /// is kept as it is — a newer build's save survives a rewrite — and reads as the gentlest.</summary>
    public string Story { get; private set; } = StoryTable.Default;

    /// <summary>The story's row: its word, and where its numbers are.</summary>
    public StoryDef StoryRow => StoryTable.OrDefault(Story);

    /// <summary>What this run's story lets its ship give.</summary>
    public ShipNumbers ShipRules => StoryRow.Numbers.Ship;

    private static string StoryIdOf(string story) =>
        string.IsNullOrWhiteSpace(story) ? StoryTable.Default : story.Trim().ToLowerInvariant();

    // ── The ship ─────────────────────────────────────────────────────────────────────────────

    /// <summary>The ship this run started on; null for a run from before the ship.</summary>
    public MapNode Ship => Graph?.Ship;

    /// <summary>Aboard and not landed yet: the map asks where to land, and nothing else can be done.</summary>
    public bool AtSea => Graph?.Ship != null && Graph.ShipLanding == null;

    /// <summary>The town the ship is moored beside, or "" (at sea, or no ship).</summary>
    public string ShipLandingId => Graph?.ShipLanding?.Id ?? "";

    public bool IsShip(string nodeId) => Graph?.Ship != null && Graph.Ship.Id == nodeId;

    private readonly List<string> _shipChestTaken = new();

    /// <summary>What has been taken from the sea chest, by item id, in order.</summary>
    public IReadOnlyList<string> ShipChestTaken => _shipChestTaken;

    /// <summary>How many of the altar's free enchantments have been used.</summary>
    public int ShipEnchantsUsed { get; private set; }

    /// <summary>How many of the ship's sharpenings (its whetstone's and its anvil's) have been used.</summary>
    public int ShipSharpensUsed { get; private set; }

    /// <summary>The towns the ship may land at: the home realm's lowest level.</summary>
    public List<MapNode> LandingChoices() => Graph?.LandingChoices() ?? new List<MapNode>();

    /// <summary>
    /// Land the ship at a town (the map's click). The ship moves to its mooring and a lane joins it to the
    /// town, one step away. The landing is saved at once: it is a choice made, and a run quit right after
    /// wakes moored. False, with the reason, for a place it may not land at or a ship already in.
    /// </summary>
    public bool TryLandAt(string nodeId, out string reason)
    {
        reason = null;
        if (Graph?.Ship == null) { reason = "This run has no ship."; return false; }
        if (Graph.ShipLanding != null) { reason = "The ship has already landed."; return false; }
        if (!Graph.MoorShip(FindNode(nodeId)))
        {
            reason = "The ship lands only at a town of its home realm's lowest level.";
            return false;
        }
        CurrentNodeId = Graph.Ship.Id;
        PreviousNodeId = Graph.Ship.Id;
        // The landing is made before the first day begins: "this morning" (the Feather's, TwistedReality's)
        // is the ship moored, never the ship still at sea.
        CaptureLastDayCheckpoint();
        DebugManager.Instance?.LogSystem($"The ship lands by {nodeId}.");
        if (!SaveActiveRun(out string saveError))
            GD.PushError($"[RunState] Landing save failed: {saveError}");
        return true;
    }

    // ── The sea chest ────────────────────────────────────────────────────────────────────────

    /// <summary>What the sea chest shows: as many of the story's pool as it allows, dealt by the run's
    /// seed on a stream of its own (so no other draw moves, and the same run always shows the same).</summary>
    public List<string> ShipChestOffer()
    {
        var pool = new List<string>();
        if (Graph?.Ship == null || Rng == null) return pool;
        ShipNumbers rules = ShipRules;
        foreach (string id in rules.ChestPool)
            if (ItemCatalog.Contains(id) && !pool.Contains(id)) pool.Add(id);
        Rng.Sub("ship:chest").Shuffle(pool);
        int shown = Math.Clamp(rules.ChestChoices, 0, pool.Count);
        return pool.GetRange(0, shown);
    }

    /// <summary>How many items may still be taken from the chest.</summary>
    public int ShipChestPicksLeft
    {
        get
        {
            if (Graph?.Ship == null) return 0;
            int allowed = Math.Min(ShipRules.ChestPicks, ShipChestOffer().Count);
            return Math.Max(0, allowed - _shipChestTaken.Count);
        }
    }

    /// <summary>Whether the chest leaves the player a choice: it shows more than may be taken.</summary>
    public bool ShipChestIsAChoice => ShipChestOffer().Count > Math.Min(ShipRules.ChestPicks, ShipChestOffer().Count);

    /// <summary>
    /// Take an item from the sea chest, aboard the ship. It goes to the lead's hand when that is empty
    /// (the fighter who opens the next battle), else to the backpack. Saved at once.
    /// </summary>
    public bool TryTakeFromShipChest(string defId, out string reason)
    {
        reason = null;
        if (Graph?.Ship == null || CurrentNodeId != Graph.Ship.Id) { reason = "The sea chest is aboard the ship."; return false; }
        if (ShipChestPicksLeft <= 0) { reason = "The chest has given what it had."; return false; }
        if (_shipChestTaken.Contains(defId) || !ShipChestOffer().Contains(defId)) { reason = "That is not in the chest."; return false; }
        _shipChestTaken.Add(defId);
        AddItem(defId);
        BattleTeamSnapshot team = CaptureBattleTeam();
        ProtagonistState lead = team.Count > 0 ? FindProtagonist(team.MemberIds[team.InitialIndex]) : null;
        if (lead != null && string.IsNullOrEmpty(lead.HeldItemDefId)) HoldItem(lead, defId, fromBackpack: true);
        if (!SaveActiveRun(out string saveError))
            GD.PushError($"[RunState] Sea-chest save failed: {saveError}");
        return true;
    }

    // ── The ship's altar ─────────────────────────────────────────────────────────────────────

    /// <summary>How many free enchantments the ship's altar still has.</summary>
    public int ShipFreeEnchantsLeft =>
        Graph?.Ship == null ? 0 : Math.Max(0, ShipRules.FreeEnchants - ShipEnchantsUsed);

    /// <summary>Whether an enchantment made now would be one of the ship's free ones: aboard the ship,
    /// with one left. Then no Blessing of Shieldon is asked for or spent.</summary>
    public bool EnchantIsFree => ShipFreeEnchantsLeft > 0 && CurrentNodeId == Graph.Ship.Id;

    // ── Saving ───────────────────────────────────────────────────────────────────────────────

    /// <summary>A new run's ship: out at sea, the player aboard, nothing taken.</summary>
    private MapNode LaunchShip(string story)
    {
        ResetStoryAndShip();
        Story = StoryIdOf(story);
        return Graph.AddShip();
    }

    /// <summary>The gentlest story and nothing taken: what a run state with no ship of its own starts
    /// from (a Testing fight).</summary>
    private void ResetStoryAndShip()
    {
        Story = StoryTable.Default;
        _shipChestTaken.Clear();
        ShipEnchantsUsed = 0;
        ShipSharpensUsed = 0;
        _hubChestTaken.Clear();   // the hubs' chests are the same run's (RunState.Shelter.cs)
    }

    private void SaveShip(RunSaveData save)
    {
        save.Story = Story;
        save.Map ??= new MapSaveData();
        SaveHubChests(save.Map);   // with or without a ship: a run from before the ship has hubs too
        if (Graph?.Ship == null)
        {
            save.Map.Ship = null;
            return;
        }
        save.Map.Ship ??= new ShipSaveData();
        save.Map.Ship.LandingNodeId = Graph.ShipLanding?.Id ?? "";
        save.Map.Ship.ChestTaken = new List<string>(_shipChestTaken);
        save.Map.Ship.EnchantsUsed = ShipEnchantsUsed;
        save.Map.Ship.SharpensUsed = ShipSharpensUsed;
    }

    /// <summary>Puts a save's ship back on the map just regrown from its seed — before the node index is
    /// built, so the ship is found like any node. A save from before the ship has none and gets none.</summary>
    private void RestoreShip(RunSaveData save)
    {
        ResetStoryAndShip();
        Story = StoryIdOf(save.Story);
        RestoreHubChests(save.Map);
        ShipSaveData ship = save.Map?.Ship;
        if (ship == null || Graph.AddShip() == null) return;
        if (!string.IsNullOrWhiteSpace(ship.LandingNodeId))
        {
            MapNode city = Graph.Nodes.Find(node => node.Id == ship.LandingNodeId);
            if (!Graph.MoorShip(city, restoring: true))
                GD.PushWarning($"[RunState] the save's ship landed at '{ship.LandingNodeId}', which this map does not have; it waits at sea.");
        }
        if (ship.ChestTaken != null)
            foreach (string id in ship.ChestTaken)
                if (!string.IsNullOrWhiteSpace(id)) _shipChestTaken.Add(id);
        ShipEnchantsUsed = Math.Max(0, ship.EnchantsUsed);
        ShipSharpensUsed = Math.Max(0, ship.SharpensUsed);
    }
}
