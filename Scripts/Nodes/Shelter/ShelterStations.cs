using System;
using System.Collections.Generic;
using Fableland.Data;
using Fableland.Run;

namespace Fableland.Shelter;

/// <summary>
/// Everything a station's behaviour may ask about the shelter it stands in, computed once per
/// refresh by the shelter screen. <see cref="Exits"/> is <c>ShelterController.Exits</c> — the
/// one rule for which ways out are open — so a station never re-derives it.
/// </summary>
public sealed class ShelterVisit
{
    /// <summary>The screen: its dialogs, Team Build, the status line, a panel of your own.</summary>
    public global::ShelterController Shelter { get; init; }

    /// <summary>The run; null in a shelter launched by itself (F5), where actions do nothing.</summary>
    public RunState Run { get; init; }

    public string NodeId { get; init; } = "";
    public ShelterKind Kind { get; init; }
    public bool Blessed { get; init; }

    /// <summary>An Eidolon Shelter whose Blessing can still carry you across (always false
    /// elsewhere), and why not when it cannot.</summary>
    public bool CanCross { get; init; }
    public string CrossBlocked { get; init; }

    public int Stamina { get; init; }
    public (bool Back, bool Finish, bool Blessings) Exits { get; init; }

    /// <summary>What a Blessing asks and gives here: the run's story's, or the gentlest story's in a
    /// shelter with no run (F5, and a check's bare visit).</summary>
    public BlessingNumbers Blessing => Run?.BlessingRules ?? StoryTable.OrDefault(StoryTable.Default).Numbers.Blessing;

    /// <summary>Whether the player has the stamina a station that takes the day's stamina asks for.</summary>
    public bool HasStaminaForABlessing => Stamina >= Blessing.StaminaNeeded;
}

/// <summary>What a station offers now: whether it can be used, the line that says what
/// using it does, and — when it cannot — why not. <see cref="TakesStamina"/> says that using it
/// here takes the day's stamina, open or closed: an open one wears the sign of that cost (stars
/// and dust circling it), a closed one — no stamina left, or already used — is drawn pale
/// (NODES §5.0; the owner, 2026-12-14).</summary>
public readonly record struct StationOffer(bool Enabled, string Line, string Reason = "", bool TakesStamina = false)
{
    public static StationOffer Open(string line) => new(true, line);
    public static StationOffer Closed(string line, string reason) => new(false, line, reason);

    /// <summary>The same offer, of a station whose use takes the day's stamina here.</summary>
    public StationOffer TakingStamina(bool takes = true) => this with { TakesStamina = takes };

    /// <summary>It can be used and will cost the day's stamina: it wears the sign.</summary>
    public bool ShowsCost => Enabled && TakesStamina;

    /// <summary>It would cost the day's stamina and cannot be used: drawn pale, with no sign.</summary>
    public bool Pale => !Enabled && TakesStamina;
}

/// <summary>What a station does: what it offers in this visit, and what using it does.
/// <see cref="LeavesScreen"/> marks the way out (its use sounds like a Back button).
/// <see cref="Stands"/>, when given, says whether the station stands in this shelter at all (the
/// run, the shelter's node): a hub's chest stands only where the run's seed put one.</summary>
public sealed class ShelterStationBehaviour
{
    public Func<ShelterVisit, StationOffer> Offer { get; init; }
    public Action<ShelterVisit> Use { get; init; }
    public bool LeavesScreen { get; init; }
    public Func<RunState, string, bool> Stands { get; init; }
}

/// <summary>
/// The behaviours behind the stations of <see cref="ShelterTable"/> (NODES §5.0), by station
/// id. A station is built in a shelter only when its row stands in that kind of shelter, its
/// layout gives it a spot, and a behaviour is registered here — so the reserved spots (the
/// plantation, the enchanting altar, the wanderer) wait empty until their systems register
/// one: a line in <see cref="Builtins"/>, or <see cref="Register"/> from their own code.
/// </summary>
public static class ShelterStations
{
    public const string BlessingEndsTheDay = "uses the Blessing and ends the day";
    public const string BlessingCrosses = "uses the Blessing and crosses the bridge";
    public const string ShipSharpeningEndsTheDay = "uses the ship's sharpening and ends the day";
    public const string ShipSharpeningIsFree = "the ship's own sharpening, free";
    public const string NoStaminaForABlessing = "No stamina left today: this takes the day's stamina. Finish the day at the lantern and come back in the morning.";

    private static readonly Dictionary<string, ShelterStationBehaviour> Builtins = new(StringComparer.Ordinal)
    {
        [ShelterTable.Road] = new() { Offer = OfferRoad, Use = visit => visit.Shelter?.RequestLeave(), LeavesScreen = true },
        [ShelterTable.TeamBoard] = new()
        {
            Offer = _ => StationOffer.Open("Team Build — who fights next, and what they hold"),
            Use = visit => visit.Shelter?.OpenTeamBuild(),
        },
        [ShelterTable.Lantern] = new()
        {
            Offer = visit => visit.Exits.Finish ? StationOffer.Open("Put out the lantern — Finish the Day")
                : StationOffer.Closed("Finish the Day", "The day cannot end here."),
            Use = visit => visit.Shelter?.RequestFinishDay(),
        },
        // The Blessing's three (NODES §5.5). The campfire gives fire spirits, handed out in a window of
        // their own (2026-12-14; it was Rest); the whetstone and the anvil sharpen, at a shelter with
        // its Blessing and aboard the ship with the ship's own.
        [ShelterTable.Campfire] = new()
        {
            Offer = visit => OfferBlessing(visit, CampfireLine(visit.Blessing)),
            Use = visit => visit.Shelter?.RequestCampfire(CampfireLine(visit.Blessing)),
        },
        [ShelterTable.Whetstone] = Sharpening(rules => $"Sharpen Weapon — permanently +{rules.SharpenAtk} ATK", run => run.SharpenWeapon()),
        [ShelterTable.Anvil] = Sharpening(rules => $"Sharpen Armor — permanently +{rules.SharpenDef} DEF", run => run.SharpenArmor()),
        // The wonder items' stations (ITEMS.gdd §4.3, §7.1; v0.12.9): each opens a screen of its
        // own over the room; neither spends the Blessing or ends the day.
        [ShelterTable.Plantation] = new()
        {
            Offer = OfferPlantation,
            Use = visit => visit.Shelter?.ShowPanel(PlantationPanel.Create(visit)),
        },
        [ShelterTable.EnchantingAltar] = new()
        {
            Offer = OfferAltar,
            Use = visit => visit.Shelter?.ShowPanel(EnchantPanel.Create(visit)),
        },
        // Reserved spot (ShelterTable): the Wanderer — its behaviour arrives with the joust
        // (NODES §5.4).
        // The ship a run starts on (NODES §11): its way ashore, and the sea chest its story fills.
        [ShelterTable.Gangway] = new() { Offer = OfferRoad, Use = visit => visit.Shelter?.RequestLeave(), LeavesScreen = true },
        [ShelterTable.SeaChest] = new()
        {
            Offer = OfferChest,
            Use = visit => visit.Shelter?.ShowPanel(SeaChestPanel.Create(visit)),
        },
        // A hub's chest (2026-12-14): the sea chest's rules, in the hubs the run's seed gave one.
        [ShelterTable.HubChest] = new()
        {
            Offer = OfferChest,
            Use = visit => visit.Shelter?.ShowPanel(SeaChestPanel.Create(visit)),
            Stands = (run, nodeId) => run != null && run.HubHasChest(nodeId),
        },
    };

    /// <summary>What the campfire does, in a player's words, from the story's numbers.</summary>
    public static string CampfireLine(BlessingNumbers rules) =>
        $"Call {Count(rules.FireSpirits)} fire spirit{(rules.FireSpirits == 1 ? "" : "s")} for your team — {(rules.FireSpirits == 1 ? "it" : "each")} heals {Percent(rules.FireSpiritHealShare)} of a fighter's own max HP";

    /// <summary>A share as a player reads it: 0.3 → "30%".</summary>
    public static string Percent(float share) => (share * 100f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%";

    private static string Count(int n) => n switch
    {
        1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six",
        _ => n.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>A chest: the ship's sea chest or a hub's, open while it still has something to give. What it
    /// shows and how many may be taken are the run's story's (<c>RunState.ShipRules</c>, for both); its
    /// line says which.</summary>
    private static StationOffer OfferChest(ShelterVisit visit)
    {
        bool aboard = visit.Kind == ShelterKind.Ship;
        string chestName = aboard ? "sea chest" : "chest";
        string line = $"Open the {chestName}";
        RunState run = visit.Run;
        if (run == null) return StationOffer.Closed(line, "There is no run.");
        ChestView chest = run.ChestAt(visit.NodeId);
        if (chest == null || chest.Offer.Count == 0) return StationOffer.Closed(line, $"A story about {run.StoryRow.Word} fills no chest.");
        if (chest.PicksLeft <= 0)
        {
            var taken = new List<string>();
            foreach (string id in chest.Taken) taken.Add(Fableland.Items.ItemCatalog.DisplayName(id));
            return StationOffer.Closed($"The {chestName} stands open", $"It gave you {string.Join(", ", taken)}.");
        }
        return StationOffer.Open(chest.IsAChoice
            ? $"{line} — choose {chest.PicksLeft} of the {chest.Offer.Count - chest.Taken.Count} items in it"
            : $"{line} — what it holds is yours");
    }

    /// <summary>The plantation: always open at a hub; its line says how the plots stand.</summary>
    private static StationOffer OfferPlantation(ShelterVisit visit)
    {
        if (visit.Run == null) return StationOffer.Closed("Tend the plots", "There is no run to plant for.");
        int ripe = 0, growing = 0, empty = 0;
        foreach (PlotState plot in visit.Run.Ledger.PlotsAt(visit.NodeId))
        {
            if (plot.Empty) empty++;
            else if (plot.Ripe) ripe++;
            else growing++;
        }
        var parts = new List<string>();
        if (ripe > 0) parts.Add($"{ripe} ripe");
        if (growing > 0) parts.Add($"{growing} growing");
        if (empty > 0) parts.Add($"{empty} empty");
        return StationOffer.Open($"Tend the plots — {string.Join(", ", parts)}");
    }

    /// <summary>The enchanting altar: open while a team member holds the Blessing of Shieldon — and, on
    /// the ship, while its story's free enchantments last (NODES §11), which spend no Blessing.</summary>
    private static StationOffer OfferAltar(ShelterVisit visit)
    {
        const string line = "Enchant Possession onto a wonder item — spends the Blessing of Shieldon";
        if (visit.Run == null) return StationOffer.Closed(line, "There is no run.");
        if (visit.Run.EnchantIsFree)
        {
            int left = visit.Run.ShipFreeEnchantsLeft;
            return StationOffer.Open($"Enchant Possession onto a wonder item — the ship's own enchantment, free ({left} left)");
        }
        if (visit.Run.TeamHolderOf(RunState.BlessingOfShieldonId) != null) return StationOffer.Open(line);
        string why = visit.Kind != ShelterKind.Ship ? ""
            : visit.Run.ShipRules.FreeEnchants <= 0 ? $"A story about {visit.Run.StoryRow.Word} gives no enchantment to start with. "
            : "The ship's own enchantment is spent. ";
        return StationOffer.Closed(line, why + "Equip the Blessing of Shieldon on a fighter in the team (at the team board) to use the altar.");
    }

    private static readonly Dictionary<string, ShelterStationBehaviour> Registered = new(StringComparer.Ordinal);

    /// <summary>The behaviour of a station, or null — and a station with none is not built.</summary>
    public static ShelterStationBehaviour Get(string stationId)
    {
        if (string.IsNullOrWhiteSpace(stationId)) return null;
        if (Registered.TryGetValue(stationId, out ShelterStationBehaviour behaviour)) return behaviour;
        return Builtins.TryGetValue(stationId, out behaviour) ? behaviour : null;
    }

    /// <summary>Gives a station its behaviour (a system that brings its own: the plantation, the
    /// enchanting altar). Wins over a built-in of the same id.</summary>
    public static void Register(string stationId, ShelterStationBehaviour behaviour)
    {
        if (string.IsNullOrWhiteSpace(stationId) || behaviour?.Offer == null || behaviour.Use == null)
            throw new ArgumentException($"A shelter station needs an id, an offer and a use ('{stationId}').");
        Registered[stationId] = behaviour;
    }

    /// <summary>Takes back what <see cref="Register"/> gave (a check cleans up through here).</summary>
    public static void Unregister(string stationId)
    {
        if (!string.IsNullOrWhiteSpace(stationId)) Registered.Remove(stationId);
    }

    /// <summary>Every built-in behaviour must have a station row — validation for checks.</summary>
    public static IEnumerable<string> BuiltinIds => Builtins.Keys;

    /// <summary>The way out: back to the map (a hub), into the VOID (the Last Shelter), or back
    /// over the near shore (an Eidolon Shelter, once its crossing is spent or blocked).</summary>
    private static StationOffer OfferRoad(ShelterVisit visit)
    {
        string line = visit.Kind == ShelterKind.Last ? "Continue into the VOID"
            : visit.Kind == ShelterKind.Ship ? "Go ashore — back to the map" : "Back to the map";
        if (visit.Exits.Back) return StationOffer.Open(line);
        return StationOffer.Closed(line, visit.Kind == ShelterKind.Eidolon
            ? "This bridge's Blessing is the way across — light the fire or sharpen."
            : "No stamina left — finish the day at the lantern.");
    }

    /// <summary>
    /// What a station of the shelter's Blessing offers (the campfire and both sharpenings; NODES §5.5).
    /// At a hub or the Last Shelter it takes the day's stamina and ends the day, so it needs the stamina
    /// the story asks for and says so on its face (<see cref="StationOffer.TakesStamina"/>); at an Eidolon
    /// Shelter it carries you across and takes no stamina (the screen decides which).
    /// </summary>
    private static StationOffer OfferBlessing(ShelterVisit visit, string effect)
    {
        bool crossing = visit.Kind == ShelterKind.Eidolon;
        string line = $"{effect} · {(crossing ? BlessingCrosses : BlessingEndsTheDay)}";
        StationOffer offer;
        if (visit.Exits.Blessings) offer = StationOffer.Open(line);
        else
        {
            string reason = crossing
                ? (visit.Blessed ? visit.CrossBlocked ?? "The bridge cannot be crossed." : "The bridge has been crossed.")
                : !visit.Blessed ? "This shelter's Blessing is spent."
                : NoStaminaForABlessing;
            offer = StationOffer.Closed(line, reason);
        }
        return offer.TakingStamina(!crossing);
    }

    /// <summary>
    /// The ship's whetstone and anvil (NODES §11.3). The ship has no Blessing: it has sharpenings of its
    /// own, as many as its story gives between the two stations (<c>ship.sharpens</c>), at the cost its
    /// story sets (<c>ship.sharpenTakesTheDay</c>: the day and its stamina, as a hub's Blessing, or nothing).
    /// </summary>
    private static StationOffer OfferShipSharpening(ShelterVisit visit, string effect)
    {
        RunState run = visit.Run;
        if (run == null) return StationOffer.Closed(effect, "There is no run.");
        ShipNumbers ship = run.ShipRules;
        int left = run.ShipSharpensLeft;
        string line = $"{effect} · {(ship.SharpenTakesTheDay ? ShipSharpeningEndsTheDay : ShipSharpeningIsFree)}"
                      + (ship.Sharpens > 1 && left > 0 ? $" ({left} left)" : "");
        StationOffer offer =
            ship.Sharpens <= 0 ? StationOffer.Closed(line, $"A story about {run.StoryRow.Word} leaves the ship's whetstone and anvil cold.")
            : left <= 0 ? StationOffer.Closed(line, ship.Sharpens == 1 ? "The ship's one sharpening is used." : "The ship's sharpenings are used.")
            : ship.SharpenTakesTheDay && !visit.HasStaminaForABlessing ? StationOffer.Closed(line, NoStaminaForABlessing)
            : StationOffer.Open(line);
        return offer.TakingStamina(ship.SharpenTakesTheDay);
    }

    /// <summary>The whetstone or the anvil: the shelter's Blessing on land, the ship's own sharpening aboard.</summary>
    private static ShelterStationBehaviour Sharpening(Func<BlessingNumbers, string> effect, Action<RunState> apply) => new()
    {
        Offer = visit => visit.Kind == ShelterKind.Ship
            ? OfferShipSharpening(visit, effect(visit.Blessing))
            : OfferBlessing(visit, effect(visit.Blessing)),
        Use = visit =>
        {
            Action sharpen = () => { if (visit.Run != null) apply(visit.Run); };
            if (visit.Kind == ShelterKind.Ship) visit.Shelter?.RequestShipSharpening(effect(visit.Blessing), sharpen);
            else visit.Shelter?.RequestBlessing(effect(visit.Blessing), sharpen);
        },
    };
}
