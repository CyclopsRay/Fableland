namespace Fableland.Run.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Items;
using Fableland.Map;
using Fableland.Shelter;

/// <summary>
/// The hub's rules of 2026-12-14 (NODES.gdd §5.0, §5.5; the owner's hub brief), held by the recruit and
/// shelter check — each was broken once to prove a line here catches it (<c>Docs/_handoff/fix-hub.md</c>):
///
/// <list type="bullet">
/// <item><b>A station says what it costs.</b> The campfire, the whetstone and the anvil take the day's
/// stamina: while the Blessing and the stamina are there they wear the sign (stars and dust circling);
/// with no stamina, or once used, the sign is gone and they are drawn pale. No other station wears it;
/// an Eidolon Shelter's three take no stamina and wear none. The dust thins with the particles setting,
/// the stars do not; off screen the sign does not run.</item>
/// <item><b>The campfire gives fire spirits.</b> As many as the story says; each heals the story's share
/// of a fighter's ORIGINAL max HP, whatever it has grown to; healing past full becomes max HP at the
/// story's rate, is this fighter's alone, and is saved; a save from before loads. In the room: the
/// window lists the team under the spirits, shows what a split will do before it is made, gives nothing
/// until Done, says so before it lets the player leave with spirits in hand, and a spirit left there is
/// gone. An Eidolon Shelter's fire crosses first and heals after, so the save before a far fight holds
/// neither the healing nor a Blessing unspent.</item>
/// <item><b>A hub may hold a chest.</b> The seed decides, hub by hub, on the hub's own stream, at the
/// story's share (measured over many hubs; the same for the same seed); it shows what the ship's sea
/// chest's rules say; one taken from stays opened through a save.</item>
/// <item><b>The plantation's plots are slots in a row</b>, in the room and in its panel: one size, one
/// floor, left to right; an empty one is empty, a planted one shows its crop and how far along.</item>
/// </list>
/// </summary>
public partial class RecruitShelterCheck
{
    private static readonly string[] BlessingStations = { ShelterTable.Campfire, ShelterTable.Whetstone, ShelterTable.Anvil };

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static string SlotFile(int slot) => Path.Combine(SaveGameService.DirectoryOverride, $"slot_{slot + 1}.json");

    /// <summary>A click of the mouse on a control, as a player's: moved there, pressed, let go. It lands on
    /// whatever is on top at that place, so it proves the control can be reached (a pressed signal does not).</summary>
    private async Task ClickOn(Control control)
    {
        if (control == null || !IsInstanceValid(control)) return;
        Vector2 at = control.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        await Frames(1);
        foreach (bool pressed in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton
            {
                Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left,
                ButtonMask = pressed ? MouseButtonMask.Left : 0, Pressed = pressed,
            }, true);
        await Frames(2);
    }

    /// <summary>Out of a shelter's room to the map: the next <see cref="EnterShelter"/> then waits for a
    /// room that is not this one (a scene swap is deferred, and the old room would answer for the new).</summary>
    private async Task BackToTheMap()
    {
        RunState.Instance.ReturnToMap();
        await SceneIs<MapController>(600);
    }

    private static bool Near(float a, float b, float within = 0.01f) => Mathf.Abs(a - b) <= within;

    /// <summary>What a hub is built with: its own stations, and the chest where the seed gave it one.</summary>
    private static HashSet<string> HubStations(RunState run, MapNode hub)
    {
        HashSet<string> all = HubStations();
        if (run.HubHasChest(hub.Id)) all.Add(ShelterTable.HubChest);
        return all;
    }

    // ================================================================ the fire spirits: the rule

    /// <summary>The numbers are the owner's, and the rule is the one they wrote: a spirit heals 30 % of the
    /// ORIGINAL max HP (Pomegraknight: 60, always), a third of the excess becomes max HP, and it is kept.</summary>
    private void CheckFireSpiritRules()
    {
        BlessingNumbers rules = StoryTable.OrDefault(StoryTable.Friendship).Numbers.Blessing;
        Expect(rules.FireSpirits == 3 && Near(rules.FireSpiritHealShare, 0.3f, 0.0001f) && Near(rules.FireSpiritExcessPerMaxHp, 3f, 0.0001f),
            $"spirits: the file gives {rules.FireSpirits} spirits healing {rules.FireSpiritHealShare:0.###} with 1 max HP per {rules.FireSpiritExcessPerMaxHp:0.###} of excess; the owner said 3, 30 % and one third");
        Expect(Near(CharacterTable.BaseHpOf("Pomegraknight"), 200f) && Near(CharacterTable.BaseHpOf("Pixolotl"), 150f) && Near(CharacterTable.BaseHpOf("Nobody"), CharacterTable.BaseHpOf(null)),
            $"spirits: premise — Pomegraknight's own max HP is {CharacterTable.BaseHpOf("Pomegraknight")}, Pixolotl's {CharacterTable.BaseHpOf("Pixolotl")}");
        float pome = CharacterTable.BaseHpOf("Pomegraknight");
        float share = rules.FireSpiritHealShare * 100f;     // a spirit's heal, in points of the kind's own max

        // Wounded, with room: the whole heal lands, and max HP stays.
        FireSpiritOutcome hurt = RunState.FireSpiritsOn(0.5f, 100f, 1, rules);
        Expect(Near(FireSpiritOutcome.AsHp(hurt.HpAfter - hurt.HpBefore, pome), pome * rules.FireSpiritHealShare) && Near(hurt.Grown, 0f) && Near(hurt.MaxAfter, 100f),
            $"spirits: a spirit on Pomegraknight at half heals {FireSpiritOutcome.AsHp(hurt.HpAfter - hurt.HpBefore, pome):0.##} HP and grows {hurt.Grown:0.##}; it is {pome * rules.FireSpiritHealShare:0.##} HP (the file's share of her own {pome:0}) and nothing");
        // Full: all of it is excess; the file's part of it becomes max HP, and she is left full.
        FireSpiritOutcome full = RunState.FireSpiritsOn(1f, 100f, 1, rules);
        Expect(Near(full.Excess, share) && Near(full.Grown, share / rules.FireSpiritExcessPerMaxHp) && Near(full.HpAfter, full.MaxAfter) && Near(full.RatioAfter, 1f),
            $"spirits: a spirit on a full fighter is {full.Excess:0.##} of excess and grows max HP by {full.Grown:0.##} points; the file says {share / rules.FireSpiritExcessPerMaxHp:0.##} (one for every {rules.FireSpiritExcessPerMaxHp:0.#})");
        // Part of it heals, the rest is excess.
        FireSpiritOutcome nearly = RunState.FireSpiritsOn(0.9f, 100f, 1, rules);
        Expect(Near(nearly.Excess, share - 10f) && Near(nearly.Grown, (share - 10f) / rules.FireSpiritExcessPerMaxHp) && Near(nearly.HpAfter, nearly.MaxAfter),
            $"spirits: a spirit on a fighter missing 10 points leaves {nearly.Excess:0.##} of excess and grows {nearly.Grown:0.###}; it is {share - 10f:0.##} and {(share - 10f) / rules.FireSpiritExcessPerMaxHp:0.###}");
        // The ORIGINAL max HP: a fighter grown to 150 points is healed 30 points by a spirit, not 45.
        FireSpiritOutcome grown = RunState.FireSpiritsOn(0.5f, 150f, 1, rules);
        Expect(Near(grown.HpAfter - grown.HpBefore, share) && Near(grown.Heal, share),
            $"spirits: on a fighter grown to 150 points a spirit heals {grown.HpAfter - grown.HpBefore:0.##} points; it heals the share of the ORIGINAL max HP, {share:0.##} (\"so for pomo it will be 200*30% = 60, always\")");
        // The order spirits are given in changes nothing: three at once, or one after another.
        foreach ((float ratio, float max) in new[] { (0.2f, 100f), (0.75f, 100f), (1f, 120f), (0.95f, 133.3f) })
        {
            FireSpiritOutcome atOnce = RunState.FireSpiritsOn(ratio, max, 3, rules);
            float r = ratio, m = max;
            for (int i = 0; i < 3; i++)
            {
                FireSpiritOutcome one = RunState.FireSpiritsOn(r, m, 1, rules);
                r = one.RatioAfter;
                m = one.MaxAfter;
            }
            Expect(Near(m, atOnce.MaxAfter, 0.02f) && Near(r * m, atOnce.HpAfter, 0.02f),
                $"spirits: three spirits one by one leave {r * m:0.###} of {m:0.###}; three at once {atOnce.HpAfter:0.###} of {atOnce.MaxAfter:0.###} (from {ratio:P0} of {max:0.#})");
        }
        Expect(Near(RunState.FireSpiritsOn(0.4f, 100f, 0, rules).HpAfter, 40f) && Near(RunState.FireSpiritsOn(0.4f, 100f, -2, rules).HpAfter, 40f),
            "spirits: no spirit, or fewer than none, must change nothing");

        // In a run: given to fighters of the team, each its own share; kept by the save.
        RunState run = RunState.Instance;
        Expect(run.StartNewRunInSlot(0, "SPIRITRULES", out string error), "spirits: a run could not start: " + error);
        run.GrantProtagonist("Pixolotl");
        run.GrantProtagonist("Cleopastar");
        run.GrantProtagonist("PumpKing");       // the team is full: he waits on the bench
        Expect(string.Join(",", run.CaptureBattleTeam().MemberIds) == "Pomegraknight,Pixolotl,Cleopastar" && run.BlessingRules == rules,
            $"spirits: premise — the team is [{string.Join(", ", run.CaptureBattleTeam().MemberIds)}]");
        ProtagonistState lead = run.FindProtagonist("Pomegraknight"), pixo = run.FindProtagonist("Pixolotl"), cleo = run.FindProtagonist("Cleopastar"), king = run.FindProtagonist("PumpKing");
        lead.HpRatio = 0.5f;
        pixo.HpRatio = 1f;
        cleo.HpRatio = 0.95f;
        king.HpRatio = 0.3f;
        // Refused, and nothing changed: more than the fire gives; a fighter on the bench; one that is nobody's.
        Expect(!run.TryGiveFireSpirits(new Dictionary<string, int> { ["Pomegraknight"] = rules.FireSpirits + 1 }, out string why) && why.Contains("fire gives"),
            $"spirits: {rules.FireSpirits + 1} spirits were given; the fire gives {rules.FireSpirits} ('{why}')");
        Expect(!run.TryGiveFireSpirits(new Dictionary<string, int> { ["Pomegraknight"] = 2, ["Pixolotl"] = 2 }, out why), "spirits: two and two were given; the fire gives three in all");
        Expect(!run.TryGiveFireSpirits(new Dictionary<string, int> { ["PumpKing"] = 1 }, out why) && why.Contains("team"),
            $"spirits: a spirit went to PumpKing on the bench; it goes to a fighter of the active team ('{why}')");
        Expect(!run.TryGiveFireSpirits(new Dictionary<string, int> { ["Sifu Pangda"] = 1 }, out _) && !run.TryGiveFireSpirits(new Dictionary<string, int> { ["Pixolotl"] = -1 }, out _),
            "spirits: a spirit went to a fighter the run does not have, or was taken from one");
        Expect(Near(lead.HpRatio, 0.5f) && Near(pixo.HpRatio, 1f) && Near(king.HpRatio, 0.3f) && lead.SpiritMaxHpPoints == 0f && pixo.SpiritMaxHpPoints == 0f,
            "spirits: a refused split changed a fighter");

        // One to the wounded lead, two to the full Pixolotl: 60 HP to her, and a third of his 90 to his max HP.
        Expect(run.TryGiveFireSpirits(new Dictionary<string, int> { ["Pomegraknight"] = 1, ["Pixolotl"] = 2 }, out why), "spirits: one and two could not be given: " + why);
        float pixoBase = CharacterTable.BaseHpOf("Pixolotl");
        Expect(Near(lead.HpRatio * run.MaxHpPoints(lead) * pome / 100f, pome * 0.5f + pome * rules.FireSpiritHealShare, 0.05f) && lead.SpiritMaxHpPoints == 0f,
            $"spirits: Pomegraknight at half, given one, has {lead.HpRatio * run.MaxHpPoints(lead) * pome / 100f:0.#} HP; it is {pome * 0.5f + pome * rules.FireSpiritHealShare:0.#}");
        float pixoGrown = 2f * share / rules.FireSpiritExcessPerMaxHp;
        Expect(Near(pixo.SpiritMaxHpPoints, pixoGrown) && Near(pixo.HpRatio, 1f) && Near(run.MaxHpPoints(pixo) * pixoBase / 100f, pixoBase * (1f + pixoGrown / 100f), 0.05f),
            $"spirits: a full Pixolotl given two has max HP {run.MaxHpPoints(pixo) * pixoBase / 100f:0.#}; a third of the {2f * pixoBase * rules.FireSpiritHealShare:0.#} HP healed past full makes it {pixoBase * (1f + pixoGrown / 100f):0.#}");
        Expect(Near(cleo.HpRatio, 0.95f) && cleo.SpiritMaxHpPoints == 0f && Near(king.HpRatio, 0.3f), "spirits: a fighter given none was changed");
        Expect(Near(run.EffectiveMaxHpPoints(pixo), pixo.MaxHpPercentPoints + pixoGrown), $"spirits: the arena is handed {run.EffectiveMaxHpPoints(pixo):0.##} points for Pixolotl; they are the whole points and the spirits' ({pixo.MaxHpPercentPoints} + {pixoGrown:0.##})");
        // The third, later, to Cleopastar missing 5 %: part heals, the rest's third is max HP, not a whole number.
        Expect(run.TryGiveFireSpirits(new Dictionary<string, int> { ["Cleopastar"] = 1 }, out why), "spirits: one could not be given to Cleopastar: " + why);
        float cleoGrown = (share - 5f) / rules.FireSpiritExcessPerMaxHp;
        Expect(Near(cleo.SpiritMaxHpPoints, cleoGrown, 0.001f) && Near(cleo.HpRatio, 1f) && cleoGrown != Mathf.Round(cleoGrown),
            $"spirits: Cleopastar missing 5 points, given one, grew {cleo.SpiritMaxHpPoints:0.####} points; it is {cleoGrown:0.####}");

        // A recruit shares the roster's Blessings; a fire spirit's growth is its fighter's alone.
        run.GrantProtagonist("Sifu Pangda");
        Expect(run.FindProtagonist("Sifu Pangda")?.SpiritMaxHpPoints == 0f, "spirits: a recruit joined with max HP a fire spirit gave somebody else");

        // Saved, and loaded.
        Expect(run.SaveActiveRun(out error), "spirits: the run did not save: " + error);
        run.NewRun("SOMETHINGELSE");
        Expect(run.TryLoadRunFromSlot(0, out error), "spirits: the run did not load: " + error);
        pixo = run.FindProtagonist("Pixolotl");
        cleo = run.FindProtagonist("Cleopastar");
        Expect(pixo != null && cleo != null && Near(pixo.SpiritMaxHpPoints, pixoGrown, 0.0001f) && Near(cleo.SpiritMaxHpPoints, cleoGrown, 0.0001f) && Near(pixo.HpRatio, 1f),
            $"spirits: loaded, Pixolotl's and Cleopastar's grown max HP is {pixo?.SpiritMaxHpPoints:0.####} and {cleo?.SpiritMaxHpPoints:0.####}; the run's save keeps it ({pixoGrown:0.####}, {cleoGrown:0.####})");

        // A save from before the spirits: the field is not there. It loads, with nothing grown.
        JsonNode old = JsonNode.Parse(File.ReadAllText(SlotFile(0)));
        int stripped = 0;
        foreach (JsonNode fighter in old["owned"].AsArray())
            if (fighter.AsObject().Remove("spiritMaxHpPoints")) stripped++;
        if (old["lastDayCheckpoint"] is JsonObject checkpoint && checkpoint["owned"] is JsonArray before)
            foreach (JsonNode fighter in before) fighter.AsObject().Remove("spiritMaxHpPoints");
        old["map"].AsObject().Remove("hubChests");
        (old["map"]["ship"] as JsonObject)?.Remove("sharpensUsed");
        File.WriteAllText(SlotFile(1), old.ToJsonString());
        Expect(stripped == run.Owned.Count, $"spirits: premise — the save file names spiritMaxHpPoints for {stripped} of {run.Owned.Count} fighters");
        Expect(run.TryLoadRunFromSlot(1, out error) && run.Owned.TrueForAll(p => p.SpiritMaxHpPoints == 0f) && run.Owned.Count == 5 && run.ShipSharpensUsed == 0,
            $"spirits: a save from before the fire spirits must load, with no max HP grown by them ({error})");
        foreach (int slot in new[] { 0, 1 }) SaveGameService.DeleteSlot(slot, out _);
        GD.Print($"  spirits  rule           {rules.FireSpirits} spirits, each {share:0.#} points of the fighter's own max HP ({pome * rules.FireSpiritHealShare:0} HP for Pomegraknight, grown or not); past full, 1 max HP for every {rules.FireSpiritExcessPerMaxHp:0.#}; any order; only the team; kept by the save, and a save from before them loads");
    }

    // ================================================================ a hub's chest: the rule

    /// <summary>The seed decides which hubs hold a chest, at the story's share, hub by hub on the hub's own
    /// stream; what a chest shows is the ship's sea chest's rule; taken from, it stays opened.</summary>
    private void CheckHubChests()
    {
        RunState run = RunState.Instance;
        float share = StoryTable.OrDefault(StoryTable.Friendship).Numbers.Hub.ChestShare;
        Expect(Near(share, 0.5f, 0.0001f), $"chests: the file's share of hubs with a chest is {share:0.###}; the owner said 50 % for now");

        // Over many hubs: the share the file says; the same answer for the same seed; a stream of the hub's own.
        int hubs = 0, chests = 0, seeds = 0, runsWithBoth = 0;
        var offers = new HashSet<string>();
        string firstSeed = null;
        string firstAnswers = null;
        for (int n = 0; n < 60; n++)
        {
            string seed = "HUBCHEST" + n;
            run.NewRun(seed);
            seeds++;
            var answers = new List<string>();
            int with = 0, without = 0;
            foreach (MapNode node in run.Graph.Nodes)
            {
                if (node.Kind != NodeKind.TransportHub || node.IsShip) continue;
                bool has = run.HubHasChest(node.Id);
                hubs++;
                if (has) { chests++; with++; } else without++;
                answers.Add(node.Id + (has ? "+" : "-"));
                // Its own stream, named by the hub: nothing else's draw is in it, and its name is pinned here
                // (renaming it would move every run's chests).
                bool own = new DetRandom(seed).Sub("hub:chest:" + node.Id).Chance(share);
                Expect(has == own, $"chests: {seed} {node.Id} holds a chest: {has}; its own stream (seed:hub:chest:{node.Id}) says {own}");
                Expect(run.HubHasChest(node.Id) == has, $"chests: {seed} {node.Id} answered differently when asked again");
                List<string> offer = run.HubChestOffer(node.Id);
                if (!has) Expect(offer.Count == 0 && run.ChestAt(node.Id) == null, $"chests: {seed} {node.Id} has no chest, yet shows [{string.Join(", ", offer)}]");
                else
                {
                    ShipNumbers rules = run.ShipRules;
                    Expect(offer.Count == rules.ChestChoices && new HashSet<string>(offer).Count == offer.Count && offer.TrueForAll(id => Array.IndexOf(rules.ChestPool, id) >= 0),
                        $"chests: {seed} {node.Id} shows [{string.Join(", ", offer)}]; it is {rules.ChestChoices} different items of the story's pool, as the sea chest");
                    Expect(string.Join(",", run.HubChestOffer(node.Id)) == string.Join(",", offer), $"chests: {seed} {node.Id} showed something else when asked again");
                    offers.Add(string.Join(",", offer));
                }
            }
            if (with > 0 && without > 0) runsWithBoth++;
            // Never a shelter that is no hub: the ship has its sea chest; a city has none.
            Expect(!run.HubHasChest(run.Ship.Id) && !run.HubHasChest(run.Graph.StartNode.Id) && !run.HubHasChest("NOWHERE") && !run.HubHasChest(null),
                $"chests: {seed}: the ship, a city or a place that does not exist holds a hub's chest");
            if (n == 0)
            {
                firstSeed = seed;
                firstAnswers = string.Join(" ", answers);
            }
        }
        float measured = hubs == 0 ? 0f : (float)chests / hubs;
        // 60 maps hold some hundreds of hubs: the share of a fair draw is within a few points of the file's.
        float slack = hubs == 0 ? 0f : 4f * Mathf.Sqrt(share * (1f - share) / hubs);
        Expect(hubs >= 300, $"chests: premise — {seeds} maps hold {hubs} hubs; the share is measured over 300 or more");
        Expect(Mathf.Abs(measured - share) <= slack, $"chests: {chests} of {hubs} hubs hold a chest ({measured:P1}); the file says {share:P0} (within {slack:P1} over that many)");
        Expect(runsWithBoth >= seeds / 2, $"chests: in {runsWithBoth} of {seeds} runs some hubs hold a chest and some do not; the draw is each hub's, not the run's");
        Expect(offers.Count > 10, $"chests: {chests} chests show {offers.Count} different deals; each hub is dealt its own");
        run.NewRun(firstSeed);
        var again = new List<string>();
        foreach (MapNode node in run.Graph.Nodes)
            if (node.Kind == NodeKind.TransportHub && !node.IsShip) again.Add(node.Id + (run.HubHasChest(node.Id) ? "+" : "-"));
        Expect(string.Join(" ", again) == firstAnswers, $"chests: {firstSeed} gave [{string.Join(" ", again)}] the second time and [{firstAnswers}] the first; the same seed, the same chests");

        // Taking: in its hub only; to the lead's hand, else the backpack; as many as the story allows; saved at once.
        Expect(run.StartNewRunInSlot(0, "HUBCHESTTAKE", out string error), "chests: a run could not start: " + error);
        var withChest = new List<MapNode>();
        foreach (MapNode node in run.Graph.Nodes)
            if (node.Kind == NodeKind.TransportHub && run.HubHasChest(node.Id)) withChest.Add(node);
        Expect(withChest.Count >= 2, $"chests: premise — HUBCHESTTAKE has {withChest.Count} hubs with a chest; the walk needs two");
        if (withChest.Count >= 2)
        {
            MapNode hub = withChest[0], other = withChest[1];
            List<string> offer = run.HubChestOffer(hub.Id);
            ProtagonistState lead = run.FindProtagonist(run.ActiveBuild[0]);
            ChestView chest = run.ChestAt(hub.Id);
            Expect(chest != null && !chest.AboardShip && chest.PicksLeft == Math.Min(run.ShipRules.ChestPicks, offer.Count) && chest.IsAChoice == (offer.Count > run.ShipRules.ChestPicks) && chest.Taken.Count == 0,
                $"chests: {hub.Id}'s chest lets {chest?.PicksLeft} be taken of {offer.Count} (a choice: {chest?.IsAChoice}); the sea chest's rule is {run.ShipRules.ChestPicks} of {run.ShipRules.ChestChoices}");
            Expect(!run.TryTakeFromChest(hub.Id, offer[0], out string why) && why.Contains("hub") && run.Items.Count == 0 && lead.HeldItemDefId == null,
                $"chests: from the ship, {hub.Id}'s chest gave an item ('{why}'); a chest is opened in its hub");
            run.CurrentNodeId = hub.Id;
            string notOffered = Array.Find(run.ShipRules.ChestPool, id => !offer.Contains(id));
            Expect(notOffered == null || !run.TryTakeFromChest(hub.Id, notOffered, out _), $"chests: {hub.Id}'s chest gave {notOffered}, which it does not show");
            Expect(run.TryTakeFromChest(hub.Id, offer[^1], out why) && lead.HeldItemDefId == offer[^1] && lead.HeldItemFromBackpack && run.Items.Count == 0,
                $"chests: {offer[^1]} must be taken into the lead's empty hand ({lead.HeldItemDefId}; {why})");
            Expect(!run.TryTakeFromChest(hub.Id, offer[0], out why) && why.Contains("given") && run.ChestAt(hub.Id).PicksLeft == 0 && run.HubChestTaken(hub.Id).Count == 1,
                $"chests: a second item came out of {hub.Id}'s chest ('{why}'); the story allows {run.ShipRules.ChestPicks}");
            Expect(SaveGameService.TryRead(0, out RunSaveData save, out _) && save.Map.HubChests is { Count: 1 } && save.Map.HubChests[0].NodeId == hub.Id
                   && save.Map.HubChests[0].Taken.Count == 1 && save.Map.HubChests[0].Taken[0] == offer[^1] && save.Owned[0].HeldItemDefId == offer[^1],
                $"chests: the item taken from {hub.Id}'s chest was not saved at once");
            // The other chest is its own: still shut. Its item goes to the backpack: the lead's hand is full.
            run.CurrentNodeId = other.Id;
            string second = run.HubChestOffer(other.Id)[0];
            Expect(run.ChestAt(other.Id).PicksLeft > 0 && run.TryTakeFromChest(other.Id, second, out why) && lead.HeldItemDefId == offer[^1] && run.Items.Exists(item => item.DefId == second),
                $"chests: {other.Id}'s chest is another chest; its {second} goes to the backpack when the lead's hand is full ({why})");
            // Loaded: both stay opened; a third hub's is untouched.
            run.NewRun("SOMETHINGELSE");
            Expect(run.TryLoadRunFromSlot(0, out error) && run.HubChestTaken(hub.Id).Count == 1 && run.HubChestTaken(hub.Id)[0] == offer[^1]
                   && run.ChestAt(hub.Id).PicksLeft == 0 && run.ChestAt(other.Id).PicksLeft == 0,
                $"chests: loaded, the chests of {hub.Id} and {other.Id} must stay opened ({run.HubChestTaken(hub.Id).Count} and {run.HubChestTaken(other.Id).Count} taken; {error})");
            if (withChest.Count >= 3) Expect(run.ChestAt(withChest[2].Id).PicksLeft > 0, $"chests: loaded, {withChest[2].Id}'s chest, never opened, is no longer full");
            // A new run forgets them.
            run.NewRun("HUBCHESTTAKE");
            Expect(run.HubChestTaken(hub.Id).Count == 0 && run.ChestAt(hub.Id).PicksLeft > 0, "chests: a new run began with a chest already opened");
        }

        // By story: what a harder story takes from the sea chest it takes from a hub's too.
        run.NewRun("HUBCHESTTAKE", "VK", StoryTable.Adventure);
        MapNode poor = run.Graph.Nodes.Find(node => node.Kind == NodeKind.TransportHub && run.HubHasChest(node.Id));
        Expect(poor != null && run.HubChestOffer(poor.Id).Count == run.ShipRules.ChestChoices && run.ShipRules.ChestChoices == 1 && !run.ChestAt(poor.Id).IsAChoice,
            $"chests: in a story about adventure a hub's chest shows {(poor == null ? 0 : run.HubChestOffer(poor.Id).Count)}; it is the sea chest's one item, not chosen");
        SaveGameService.DeleteSlot(0, out _);
        GD.Print($"  chests   rule           {chests} of {hubs} hubs over {seeds} maps hold a chest ({measured:P1}; the file says {share:P0}); the same seed, the same chests; each on its hub's own stream, dealt its own {offers.Count} deals; taken in its hub, to the lead's hand, once, saved at once and still opened after a load");
    }

    // ================================================================ the cost sign, in the room

    /// <summary>What every station of a shelter's room wears, for a day with or without stamina and a
    /// Blessing spent or not: the sign on the three while they can be paid, pale when they cannot, and
    /// nothing of either on any other station.</summary>
    private void ExpectCostSigns(string where, ShelterController shelter, bool blessed, bool stamina)
    {
        foreach (ShelterStationNode station in shelter.Stations)
        {
            if (!station.Usable) continue;
            bool three = Array.IndexOf(BlessingStations, station.Def.Id) >= 0;
            bool sign = three && blessed && stamina, pale = three && !(blessed && stamina);
            Expect(station.CostSignShown == sign && station.Pale == pale && station.Offer.TakesStamina == three,
                $"{where}: the {station.Def.Id} wears the sign: {station.CostSignShown}, is pale: {station.Pale}, takes stamina: {station.Offer.TakesStamina}; "
                + $"with the Blessing {(blessed ? "unspent" : "spent")} and {(stamina ? "stamina in hand" : "no stamina")} it is sign {sign}, pale {pale}");
            Expect(station.Material == (pale ? StationPale.Material : null), $"{where}: the {station.Def.Id} {(pale ? "is not drawn" : "is drawn")} with the pale material");
            if (sign) Expect(station.Offer.Enabled && station.CostSign.Far.Visible, $"{where}: the {station.Def.Id} wears the sign but cannot be used, or half its ring is missing");
            if (pale) Expect(!station.Offer.Enabled && !string.IsNullOrWhiteSpace(station.Offer.Reason), $"{where}: the pale {station.Def.Id} can be used, or does not say why not");
        }
    }

    /// <summary>The sign follows the stamina and the Blessing: a blessed hub with stamina, the same hub with
    /// none, and (by the caller) the hub once its Blessing is spent.</summary>
    private async Task TheCostSign()
    {
        RunState run = RunState.Instance;
        run.NewRun("HUBSIGNS");
        MapNode hub = FirstOf(run, MapGenerator.PomegraknightHome, node => node.Kind == NodeKind.TransportHub);
        string where = $"signs {hub?.Id}";
        Expect(StationPale.ShaderCompiles(), "signs: the pale material's shader does not compile: a pale station would be drawn as if nothing were asked");
        Expect(StationCostSign.DustFor(1f) == StationCostSign.FullDust && StationCostSign.DustFor(0.25f) < StationCostSign.FullDust / 2
               && StationCostSign.DustFor(0.25f) >= StationCostSign.Stars && StationCostSign.DustFor(0f) == StationCostSign.DustFor(0.25f),
            $"signs: the dust is {StationCostSign.DustFor(1f)} motes at full particles and {StationCostSign.DustFor(0.25f)} at the lowest setting; it thins with the setting, and each of the {StationCostSign.Stars} stars keeps one");

        // Stamina in hand, the Blessing unspent: the three wear the sign.
        Expect(run.Stamina >= run.BlessingRules.StaminaNeeded && run.IsShelterBlessed(hub.Id), "signs: premise — a new run has its stamina and the hub its Blessing");
        ShelterController shelter = await EnterShelter(where, hub);
        if (shelter == null) return;
        ExpectCostSigns(where + " (stamina in hand)", shelter, blessed: true, stamina: true);
        ShelterStationNode campfire = shelter.Station(ShelterTable.Campfire);
        StationCostSign sign = campfire.CostSign;
        Expect(sign != null && Near(sign.Ring.GetCenter().X, 0f, 0.5f) && sign.Ring.Size.X > campfire.WidthPx && sign.Ring.End.Y <= 0f && sign.Ring.Position.Y > -Units.Px(4f),
            $"{where}: the campfire's ring is {sign?.Ring}; it turns round the station: centred on it, wider than it ({campfire.WidthPx:0} px), over the floor and under its name");
        // The particles setting: the dust thins, the stars stay.
        float particles = FeedbackSettings.Particles;
        try
        {
            FeedbackSettings.Particles = 0.25f;
            Expect(sign.Dust == StationCostSign.DustFor(0.25f), $"{where}: at the lowest particles setting the sign draws {sign.Dust} motes; it is {StationCostSign.DustFor(0.25f)}");
            FeedbackSettings.Particles = 1f;
            Expect(sign.Dust == StationCostSign.FullDust, $"{where}: at full particles the sign draws {sign.Dust} motes; it is {StationCostSign.FullDust}");
        }
        finally
        {
            FeedbackSettings.Particles = particles;
        }
        VirtualPad pad = Pad(shelter);
        Expect(await WalkTo(shelter, pad, ShelterTable.Campfire) && shelter.PromptText.Contains("fire spirit") && shelter.PromptText.Contains("ends the day"),
            $"{where}: at the campfire the prompt says '{shelter.PromptText}'");
        if (_shots != null)
        {
            // In a window the sign runs while it is on screen, and stops when the room has scrolled it off.
            await Frames(20);
            float before = sign.Clock;
            await Frames(20);
            Expect(sign.CanProcess() && sign.Clock > before, $"{where}: on screen the campfire's sign must turn (its clock {before:0.00} → {sign.Clock:0.00})");
            Expect(await WalkTo(shelter, pad, ShelterTable.Lantern), $"{where}: could not walk to the lantern");
            await Frames(30);
            await Shot("hub-signed");
            // (The room is not two screens wide, so no walk takes the fire off the screen: it is lifted off.)
            Vector2 stood = campfire.Position;
            campfire.Position = stood + new Vector2(0f, -Units.Px(200f));
            await Frames(20);
            before = sign.Clock;
            await Frames(20);
            Expect(!sign.CanProcess() && sign.Clock == before, $"{where}: with the campfire off the screen its sign must not run (its clock {before:0.00} → {sign.Clock:0.00})");
            campfire.Position = stood;
            await Frames(20);
            Expect(sign.CanProcess(), $"{where}: back on the screen the campfire's sign must run again");
        }
        else
        {
            // Headless nothing is ever on screen: the sign does not run at all.
            await Frames(6);
            Expect(!sign.CanProcess() && sign.Clock == 0f, $"{where}: with nothing on screen the sign runs (its clock is at {sign.Clock:0.00})");
        }

        // No stamina left: the same hub, its Blessing unspent, and the three are pale, with no sign.
        await BackToTheMap();
        run.Stamina = 0;
        shelter = await EnterShelter(where + ", no stamina", hub);
        if (shelter == null) return;
        ExpectCostSigns(where + " (no stamina)", shelter, blessed: true, stamina: false);
        pad = Pad(shelter);
        Expect(await WalkTo(shelter, pad, ShelterTable.Campfire), $"{where}: could not walk to the campfire");
        StationOffer tired = shelter.CurrentStation.Offer;
        Expect(!tired.Enabled && tired.Reason.Contains("stamina") && !shelter.TryUseStation() && shelter.OpenDialog() == null && run.IsShelterBlessed(hub.Id),
            $"{where}: with no stamina the campfire must be closed, say why, and spend nothing ('{tired.Reason}')");
        Expect(shelter.StatusText.Contains("no stamina"), $"{where}: with no stamina the status line says '{shelter.StatusText}'");
        Expect(shelter.Station(ShelterTable.Lantern).Offer.Enabled, $"{where}: with no stamina the lantern must stay open: the day can always be finished");
        if (_shots != null)
        {
            await WalkTo(shelter, pad, ShelterTable.Lantern);   // from beside them: the three pale, in full view
            await Shot("hub-pale");
        }
        // Stamina again (the next morning): the sign is back, from the least a Blessing asks for.
        await BackToTheMap();
        run.Stamina = run.BlessingRules.StaminaNeeded;
        shelter = await EnterShelter(where + ", stamina again", hub);
        if (shelter == null) return;
        ExpectCostSigns(where + " (stamina again)", shelter, blessed: true, stamina: true);
        run.Stamina = RunState.MaxStamina;
        await BackToTheMap();
        GD.Print($"  shelter  cost sign      {hub.Id}: with stamina and the Blessing the campfire, whetstone and anvil wear stars and dust, no other station does; with no stamina they are pale, closed and say why, and the lantern stays; the dust thins with the particles setting ({StationCostSign.DustFor(1f)} → {StationCostSign.DustFor(0.25f)}), the {StationCostSign.Stars} stars stay; {(_shots != null ? "on screen the ring turns, scrolled off it stops" : "headless, with nothing on screen, it does not run")}");
    }

    // ================================================================ the fire spirits, in the room

    /// <summary>Walks to the campfire, uses it and answers its question: the fire's window, or null.</summary>
    private async Task<FireSpiritPanel> LightTheFire(string where, ShelterController shelter, VirtualPad pad)
    {
        Expect(await WalkTo(shelter, pad, ShelterTable.Campfire) && shelter.TryUseStation(), $"{where}: the campfire could not be used");
        ConfirmationDialog dialog = shelter.OpenDialog();
        Expect(dialog != null && dialog.DialogText.Contains("fire spirit"), $"{where}: the campfire asked '{dialog?.DialogText}'");
        dialog?.EmitSignal(AcceptDialog.SignalName.Confirmed);
        await Ticks(4);
        await Frames(3);
        FireSpiritPanel fire = PanelOf<FireSpiritPanel>(shelter);
        Expect(fire != null && shelter.WalkerFrozen, $"{where}: confirmed, the campfire must open the fire spirits' window and hold the walker still");
        return fire;
    }

    /// <summary>A team of three at a hub's campfire: the window, a split shown before it is made, a spirit
    /// taken back, the warning, Done; the day ends, the Blessing is spent, the max HP grown is in the save
    /// and in the next fight's body. Then a second fire left with spirits in hand: they are gone.</summary>
    private async Task TheFireSpirits()
    {
        RunState run = RunState.Instance;
        Expect(run.StartNewRunInSlot(0, "HUBSPIRITS", out string error), "fire: a run could not start: " + error);
        run.GrantProtagonist("Pixolotl");
        run.GrantProtagonist("Cleopastar");
        BlessingNumbers rules = run.BlessingRules;
        string[] team = run.CaptureBattleTeam().MemberIds;
        Expect(team.Length == 3 && rules.FireSpirits == 3, $"fire: premise — a team of three ([{string.Join(", ", team)}]) and three spirits ({rules.FireSpirits})");
        ProtagonistState pome = run.FindProtagonist("Pomegraknight"), pixo = run.FindProtagonist("Pixolotl"), cleo = run.FindProtagonist("Cleopastar");
        pome.HpRatio = 1f;      // full: her spirit is all excess
        pixo.HpRatio = 0.5f;    // wounded: his heals
        cleo.HpRatio = 0.95f;   // nearly full: part heals, part grows
        var hubs = run.Graph.Nodes.FindAll(node => node.Kind == NodeKind.TransportHub && node.Zone == MapGenerator.PomegraknightHome);
        hubs.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        Expect(hubs.Count >= 2, $"fire: premise — the home realm of HUBSPIRITS has {hubs.Count} hubs; the walk lights two fires");
        if (hubs.Count < 2 || team.Length != 3) return;
        MapNode hub = hubs[0];
        string where = $"fire {hub.Id}";
        ShelterController shelter = await EnterShelter(where, hub);
        if (shelter == null) return;
        VirtualPad pad = Pad(shelter);
        int day = run.Day;
        Expect(run.SaveActiveRun(out _), "fire: the run did not save");
        string saved = File.ReadAllText(SlotFile(0));

        // Asked first, as every Blessing; No spends nothing.
        Expect(await WalkTo(shelter, pad, ShelterTable.Campfire) && shelter.TryUseStation(), $"{where}: the campfire could not be used");
        ConfirmationDialog asked = shelter.OpenDialog();
        Expect(asked != null && asked.DialogText.Contains("three fire spirits") && asked.DialogText.Contains("all your stamina") && asked.DialogText.Contains("Blessing"),
            $"{where}: the campfire asked '{asked?.DialogText}'");
        asked?.EmitSignal(AcceptDialog.SignalName.Canceled);
        await Ticks(4);
        Expect(PanelOf<FireSpiritPanel>(shelter) == null && run.IsShelterBlessed(hub.Id) && run.Day == day && !shelter.WalkerFrozen, $"{where}: No must open nothing and spend nothing");

        FireSpiritPanel fire = await LightTheFire(where, shelter, pad);
        if (fire == null) return;
        Expect(fire.Spirits == rules.FireSpirits && fire.InHand == rules.FireSpirits && string.Join(",", fire.Team) == string.Join(",", team),
            $"{where}: the window holds {fire.InHand} of {fire.Spirits} spirits for [{string.Join(", ", fire.Team)}]; it is the story's {rules.FireSpirits}, all in hand, for the active team in its order");
        Expect(fire.LeadText.Contains("three fire spirits") && fire.LeadText.Contains("30%") && fire.LeadText.Contains("a third") && fire.LeadText.Contains("gone"),
            $"{where}: the window says '{fire.LeadText}'");
        // The spirits above, the team listed below, side by side.
        var cards = new List<Control>();
        foreach (Node child in fire.TeamRow.GetChildren()) if (child is Control card) cards.Add(card);
        Expect(fire.HandRow.GetChildCount() == rules.FireSpirits && cards.Count == 3 && fire.HandRow.GetGlobalRect().End.Y <= fire.TeamRow.GetGlobalRect().Position.Y + 1f,
            $"{where}: the spirits ({fire.HandRow.GetChildCount()}, at y {fire.HandRow.GetGlobalRect().Position.Y:0}–{fire.HandRow.GetGlobalRect().End.Y:0}) must stand above the team's {cards.Count} cards (from y {fire.TeamRow.GetGlobalRect().Position.Y:0})");
        if (cards.Count == 3)
            Expect(cards[0].GetGlobalRect().End.X <= cards[1].GetGlobalRect().Position.X && cards[1].GetGlobalRect().End.X <= cards[2].GetGlobalRect().Position.X
                   && Near(cards[0].GetGlobalRect().Position.Y, cards[2].GetGlobalRect().Position.Y, 1f),
                $"{where}: the team's cards must stand side by side ({cards[0].GetGlobalRect()}, {cards[1].GetGlobalRect()}, {cards[2].GetGlobalRect()})");
        Rect2 screen = GetViewport().GetVisibleRect();
        Expect(fire.GetGlobalRect().Position.Y >= 0f && fire.GetGlobalRect().End.Y <= screen.Size.Y && fire.GetGlobalRect().Size.X <= screen.Size.X,
            $"{where}: the window ({fire.GetGlobalRect()}) does not fit the screen ({screen.Size})");
        Expect(shelter.PromptText == "", $"{where}: with the fire's window open the room's prompt must be put away ('{shelter.PromptText}')");
        await Shot("fire-before");

        // Nothing is given, spent or saved while the window is open.
        Expect(run.IsShelterBlessed(hub.Id) && run.Day == day && File.ReadAllText(SlotFile(0)) == saved, $"{where}: opening the window spent the Blessing, ended the day or wrote the save");
        float pomeBase = CharacterTable.BaseHpOf("Pomegraknight"), pixoBase = CharacterTable.BaseHpOf("Pixolotl"), cleoBase = CharacterTable.BaseHpOf("Cleopastar");
        Expect(fire.HpShown(0) == $"HP {pomeBase:0.#} / {pomeBase:0.#}" && fire.HpShown(1) == $"HP {pixoBase / 2f:0.#} / {pixoBase:0.#}",
            $"{where}: the cards show '{fire.HpShown(0)}' and '{fire.HpShown(1)}'");

        // A spirit to the wounded Pixolotl, with the mouse, as a player gives it (the button must be within
        // reach of a click, with nothing lying over it): the card says what it will do; the run is not touched yet.
        await ClickOn(fire.FindChild("Give1", true, false) as Control);
        float spiritHp = pixoBase * rules.FireSpiritHealShare;
        Expect(fire.InHand == 2 && fire.GivenTo(1) == 1 && fire.ResultShown(1) == $"+{spiritHp:0.#} HP" && fire.HpShown(1) == $"HP {pixoBase / 2f + spiritHp:0.#} / {pixoBase:0.#}"
               && fire.NewsText.Contains("Pixolotl"),
            $"{where}: given one, Pixolotl's card says '{fire.ResultShown(1)}' and '{fire.HpShown(1)}' ({fire.InHand} in hand); a spirit heals him {spiritHp:0.#} HP");
        Expect(Near(pixo.HpRatio, 0.5f) && run.IsShelterBlessed(hub.Id), $"{where}: a spirit handed over in the window healed before Done ({pixo.HpRatio:P0})");
        // A second to him by mistake, and back to the hand.
        Press(fire, "Give1");
        Expect(fire.GivenTo(1) == 2 && fire.InHand == 1, $"{where}: a second spirit to Pixolotl: {fire.GivenTo(1)} with him, {fire.InHand} in hand");
        Press(fire, "TakeBack1");
        Expect(fire.GivenTo(1) == 1 && fire.InHand == 2 && fire.ResultShown(1) == $"+{spiritHp:0.#} HP", $"{where}: taken back, Pixolotl holds {fire.GivenTo(1)} and the hand {fire.InHand}");
        Expect(fire.FindChild("TakeBack0", true, false) is Button { Disabled: true }, $"{where}: Take back is offered on a fighter who holds no spirit");

        // Done with two in hand: the window says so first, and Stay goes back.
        Press(fire, "Done");
        await Frames(2);
        // (A window that let the player go would be freed with its room by now: ask that first, so that the
        // failure is this line and not a throw.)
        bool stillThere = IsInstanceValid(fire) && IsInstanceValid(shelter) && !fire.Finished && GetTree().CurrentScene == shelter;
        Expect(stillThere && fire.AskingToLeave && fire.WarningText.Contains("Two fire spirits are still in your hand") && fire.WarningText.Contains("gone")
               && run.Day == day && run.IsShelterBlessed(hub.Id),
            $"{where}: Done with two spirits in hand must say they will be gone, and ask, before anything else "
            + (stillThere ? $"('{fire.WarningText}', asking {fire.AskingToLeave})" : $"(the fire let the player leave without a word: day {day} → {run.Day}, the Blessing {(run.IsShelterBlessed(hub.Id) ? "unspent" : "spent")})"));
        if (!stillThere)
        {
            await SceneIs<MapController>(600);
            return;
        }
        await Shot("fire-warning");
        Press(fire, "Stay");
        Expect(!fire.AskingToLeave && !fire.Finished && fire.InHand == 2, $"{where}: Stay must go back to the fire with the spirits still in hand");

        // The other two: the full Pomegraknight (all excess) and the nearly full Cleopastar (part of each).
        Press(fire, "Give0");
        Press(fire, "Give2");
        float pomeGrown = pomeBase * rules.FireSpiritHealShare / rules.FireSpiritExcessPerMaxHp;
        float cleoGrown = (cleoBase * rules.FireSpiritHealShare - cleoBase * 0.05f) / rules.FireSpiritExcessPerMaxHp;
        Expect(fire.InHand == 0 && fire.ResultShown(0) == $"+{pomeGrown:0.#} HP, +{pomeGrown:0.#} max HP" && fire.HpShown(0) == $"HP {pomeBase + pomeGrown:0.#} / {pomeBase + pomeGrown:0.#}",
            $"{where}: a full Pomegraknight given one shows '{fire.ResultShown(0)}' and '{fire.HpShown(0)}'; a third of {pomeBase * rules.FireSpiritHealShare:0.#} is {pomeGrown:0.#} max HP");
        Expect(fire.ResultShown(2) == $"+{cleoBase * 0.05f + cleoGrown:0.#} HP, +{cleoGrown:0.#} max HP", $"{where}: Cleopastar's card says '{fire.ResultShown(2)}'; it is +{cleoBase * 0.05f + cleoGrown:0.#} HP, +{cleoGrown:0.#} max HP");
        Expect(fire.FindChild("Give0", true, false) is Button { Disabled: true } && !Give(fire, 1), $"{where}: with none in hand a spirit could still be given");
        await Frames(20);
        await Shot("fire-after");

        // Done, with the mouse: given, the Blessing spent, the day over, the save holds it.
        await ClickOn(fire.FindChild("Done", true, false) as Control);
        Expect(!IsInstanceValid(fire) || (fire.Finished && !fire.AskingToLeave), $"{where}: a click on Done with every spirit given must close the fire");
        Expect(await SceneIs<MapController>(600) != null && run.Day == day + 1 && !run.IsShelterBlessed(hub.Id), $"{where}: the fire done with must end the day and spend the Blessing (day {day} → {run.Day}, blessed {run.IsShelterBlessed(hub.Id)})");
        float pomePoints = rules.FireSpiritHealShare * 100f / rules.FireSpiritExcessPerMaxHp;
        Expect(Near(pome.SpiritMaxHpPoints, pomePoints, 0.001f) && Near(pome.HpRatio, 1f) && Near(pixo.HpRatio, 0.5f + rules.FireSpiritHealShare, 0.001f) && pixo.SpiritMaxHpPoints == 0f
               && Near(cleo.SpiritMaxHpPoints, (rules.FireSpiritHealShare * 100f - 5f) / rules.FireSpiritExcessPerMaxHp, 0.001f) && Near(cleo.HpRatio, 1f),
            $"{where}: after the fire: Pomegraknight +{pome.SpiritMaxHpPoints:0.###} points at {pome.HpRatio:P0}, Pixolotl at {pixo.HpRatio:P0}, Cleopastar +{cleo.SpiritMaxHpPoints:0.###} at {cleo.HpRatio:P0}");
        Expect(SaveGameService.TryRead(0, out RunSaveData save, out _) && save.MundaneShelterIds.Contains(hub.Id) && save.Day == day + 1
               && Near(save.Owned.Find(p => p.Id == "Pomegraknight").SpiritMaxHpPoints, pomePoints, 0.001f) && Near(save.Owned.Find(p => p.Id == "Pixolotl").HpRatio, 0.5f + rules.FireSpiritHealShare, 0.001f),
            $"{where}: the save must hold the max HP the spirits grew, the healing and the spent Blessing");

        // The next fight's body has the max HP that grew.
        MapNode city = FirstOf(run, MapGenerator.PomegraknightHome, node => node.IsCombat && node.Level == 1);
        GameManager arena = city == null ? null : await Enter(where, city);
        if (arena != null)
        {
            await Ticks(10);
            CharacterController body = Player(GetTree());
            Expect(body != null && body.Name == "Pomegraknight" && Near(body.MaxHP, pomeBase + pomeGrown, 0.05f) && Near(body.CurrentHP, pomeBase + pomeGrown, 0.05f),
                $"{where}: in the next fight Pomegraknight has {body?.CurrentHP:0.#} of {body?.MaxHP:0.#} HP; the max HP a spirit grew stays for the run ({pomeBase + pomeGrown:0.#})");
            Expect(await Win(arena), $"{where}: the fight did not resolve");
            await EndTheDay(where);
        }

        // A second fire, left with spirits in hand: one given, two let go. They are gone.
        hub = hubs[1];
        where = $"fire {hub.Id} (left with spirits in hand)";
        pixo.HpRatio = 0.2f;
        float pomeBefore = pome.SpiritMaxHpPoints, cleoBefore = cleo.SpiritMaxHpPoints, pomeRatio = pome.HpRatio, cleoRatio = cleo.HpRatio;
        day = run.Day;
        shelter = await EnterShelter(where, hub);
        if (shelter == null) return;
        pad = Pad(shelter);
        fire = await LightTheFire(where, shelter, pad);
        if (fire == null) return;
        Press(fire, "Give1");
        Press(fire, "LetGo");       // not offered yet: the window has not said it
        Expect(!fire.Finished && GetTree().CurrentScene == shelter, $"{where}: the spirits were let go before the window said they would be gone");
        Press(fire, "Done");
        bool saidSo = IsInstanceValid(fire) && fire.AskingToLeave && !fire.Finished;
        Expect(saidSo && fire.WarningText.Contains("Two fire spirits"), $"{where}: Done with two in hand must say so and ask (asking {saidSo})");
        if (saidSo) Press(fire, "LetGo");
        Expect(IsInstanceValid(fire) && fire.Finished, $"{where}: Let them go must close the fire");
        Expect(await SceneIs<MapController>(600) != null && run.Day == day + 1 && !run.IsShelterBlessed(hub.Id), $"{where}: the fire left must end the day and spend the Blessing all the same");
        Expect(Near(pixo.HpRatio, 0.2f + rules.FireSpiritHealShare, 0.001f) && pome.SpiritMaxHpPoints == pomeBefore && cleo.SpiritMaxHpPoints == cleoBefore && Near(pome.HpRatio, pomeRatio) && Near(cleo.HpRatio, cleoRatio),
            $"{where}: one spirit was given to Pixolotl ({pixo.HpRatio:P0}) and two let go; the two must be gone, to nobody (Pomegraknight +{pome.SpiritMaxHpPoints - pomeBefore:0.##}, Cleopastar +{cleo.SpiritMaxHpPoints - cleoBefore:0.##})");
        // The hub is spent: its fire is closed and pale, and gives no second three.
        run.Stamina = RunState.MaxStamina;
        shelter = await EnterShelter(where, hub);
        if (shelter == null) return;
        ExpectCostSigns(where + " (spent)", shelter, blessed: false, stamina: true);
        pad = Pad(shelter);
        Expect(await WalkTo(shelter, pad, ShelterTable.Campfire) && !shelter.TryUseStation() && shelter.CurrentStation.Offer.Reason.Contains("spent") && PanelOf<FireSpiritPanel>(shelter) == null,
            $"{where}: a spent hub's fire must be closed and say why ('{shelter.CurrentStation?.Offer.Reason}')");
        run.ReturnToMap();
        await SceneIs<MapController>(600);
        SaveGameService.DeleteSlot(0, out _);
        GD.Print($"  shelter  fire spirits   asked first; the window lists the team of three under three spirits and gives nothing until Done; a split is shown before it is made (+{spiritHp:0.#} HP; +{pomeGrown:0.#} HP, +{pomeGrown:0.#} max HP); with spirits in hand it says they will be gone and asks; done, the day ends, the Blessing is spent, the save and the next fight's body hold the max HP grown; two spirits let go went to nobody");
    }

    /// <summary>Presses a slot's Give through the window's own method: true if a spirit changed hands.</summary>
    private static bool Give(FireSpiritPanel fire, int slot) => fire.Give(slot);

    /// <summary>An Eidolon Shelter's fire in front of an unconquered far shore: the crossing writes the run
    /// before that fight, and the save it writes must hold neither the spirits' healing nor a Blessing
    /// unspent beside it (a fight quit there would wake healed, with the fire still to use).</summary>
    private async Task TheFireAtTheBridge()
    {
        RunState run = RunState.Instance;
        Expect(run.StartNewRunInSlot(0, "HUBBRIDGEFIRE", out string error), "bridge fire: a run could not start: " + error);
        List<WorldDef> worlds = run.Graph.Worlds;
        MapNode a = FirstOf(run, worlds[0].Abbr, node => node.IsCombat && node.Level == 1);
        MapNode b = FirstOf(run, worlds[1].Abbr, node => node.IsCombat && node.Level == 1);
        Expect(a != null && b != null && run.Graph.AddRealityBridge(a, b, out _), "bridge fire: no bridge could be built");
        MapNode bridge = run.Graph.Nodes.Find(node => !string.IsNullOrEmpty(node.RealityBridgeId) && node.Kind == NodeKind.Shelter);
        if (bridge == null) return;
        run.RebuildNodeIndex();
        run.CompletedNodeIds.Add(a.Id);      // the near shore is conquered; the far one is a fight
        run.CurrentNodeId = run.PreviousNodeId = a.Id;
        ProtagonistState lead = run.FindProtagonist(run.ActiveBuild[0]);
        lead.HpRatio = 0.5f;
        string where = $"bridge fire {bridge.Id}";
        ShelterController shelter = await EnterShelter(where, bridge);
        if (shelter == null) return;
        // An Eidolon Shelter's three take no stamina: they wear no sign, with or without stamina.
        foreach (string id in BlessingStations)
        {
            ShelterStationNode station = shelter.Station(id);
            Expect(station != null && station.Offer.Enabled && !station.Offer.TakesStamina && !station.CostSignShown && !station.Pale,
                $"{where}: the {id} takes stamina: {station?.Offer.TakesStamina}, wears the sign: {station?.CostSignShown}; an Eidolon Shelter's Blessing carries you across and takes none");
        }
        VirtualPad pad = Pad(shelter);
        int day = run.Day;
        FireSpiritPanel fire = await LightTheFire(where, shelter, pad);
        if (fire == null) return;
        for (int i = 0; i < fire.Spirits; i++) Press(fire, "Give0");
        Press(fire, "Done");
        GameManager arena = null;
        for (int i = 0; i < 600 && arena == null; i++)
        {
            await Ticks(1);
            if (GetTree().CurrentScene is GameManager found && found.IsNodeReady() && run.CurrentAdventure?.NodeId == b.Id && found.CurrentMission != null && found != _lastArena) arena = found;
        }
        Expect(arena != null && run.CurrentNodeId == b.Id && run.Day == day && !run.IsShelterBlessed(bridge.Id), $"{where}: the fire done with must cross into the fight at {b.Id} (on {run.CurrentNodeId}, day {day} → {run.Day})");
        if (arena == null) return;
        _lastArena = arena;
        Expect(Near(lead.HpRatio, 1f) && lead.SpiritMaxHpPoints > 0f, $"{where}: across, the lead must have the spirits' healing ({lead.HpRatio:P0}, +{lead.SpiritMaxHpPoints:0.##})");
        // What the crossing wrote, before the fight: the run as it stood before the fire.
        Expect(SaveGameService.TryRead(0, out RunSaveData save, out _) && save.CurrentNodeId == bridge.Id && !save.MundaneShelterIds.Contains(bridge.Id)
               && Near(save.Owned[0].HpRatio, 0.5f) && save.Owned[0].SpiritMaxHpPoints == 0f,
            $"{where}: the save written before the far fight holds HP {save?.Owned[0].HpRatio:P0} and +{save?.Owned[0].SpiritMaxHpPoints:0.##} with the Blessing {(save != null && save.MundaneShelterIds.Contains(bridge.Id) ? "spent" : "unspent")}; "
            + "it must be the run from before the fire (half HP, nothing grown, the Blessing unspent), or a fight quit there wakes healed with the fire still to use");
        Expect(await Win(arena), $"{where}: the fight did not resolve");
        await EndTheDay(where);
        SaveGameService.DeleteSlot(0, out _);
        GD.Print("  shelter  bridge fire    an Eidolon Shelter's three wear no sign (the crossing takes no stamina); its fire opens the window, crosses first and heals after: the save written before the far fight holds neither the healing nor a Blessing unspent beside it");
    }

    // ================================================================ a hub's chest, in the room

    /// <summary>A hub the seed gave a chest: the station at its spot, its screen, an item taken and saved,
    /// the chest standing open on the next visit. A hub it gave none: no station there.</summary>
    private async Task AHubsChest()
    {
        RunState run = RunState.Instance;
        Expect(run.StartNewRunInSlot(0, "HUBCHESTROOM", out string error), "chest room: a run could not start: " + error);
        MapNode with = null, without = null;
        foreach (MapNode node in run.Graph.Nodes)
        {
            if (node.Kind != NodeKind.TransportHub || node.IsShip) continue;
            if (run.HubHasChest(node.Id)) with ??= node; else without ??= node;
        }
        Expect(with != null && without != null, "chest room: premise — HUBCHESTROOM has a hub with a chest and one without");
        if (with == null || without == null) return;

        string where = $"chest {with.Id}";
        ShelterController shelter = await EnterShelter(where, with);
        if (shelter == null) return;
        ShelterStationNode station = shelter.Station(ShelterTable.HubChest);
        float spot = float.NaN;
        foreach (ShelterSpot s in shelter.Layout.Spots)
            if (s.StationId == ShelterTable.HubChest) spot = Units.Px(s.XM);
        Expect(station != null && Near(station.Position.X, spot, 0.5f) && Built(shelter).SetEquals(HubStations(run, with)),
            $"{where}: a hub the seed gave a chest must have it at its spot (built [{string.Join(", ", Built(shelter))}])");
        if (station == null) return;
        Expect(!station.Offer.TakesStamina && !station.CostSignShown && !station.Pale, $"{where}: the chest costs nothing, and wears the stamina's sign");
        VirtualPad pad = Pad(shelter);
        List<string> offer = run.HubChestOffer(with.Id);
        if (_shots != null)
        {
            await WalkTo(shelter, pad, ShelterTable.Anvil);     // from beside it: the lead would stand in front of the chest
            await Frames(30);
            await Shot("hub-chest-room");
        }
        Expect(await WalkTo(shelter, pad, ShelterTable.HubChest) && shelter.PromptText.Contains("Open the chest") && shelter.PromptText.Contains($"choose 1 of the {offer.Count}"),
            $"{where}: at the chest the prompt says '{shelter.PromptText}'");
        await Shot("hub-chest");
        Expect(shelter.TryUseStation(), $"{where}: the chest could not be used");
        SeaChestPanel chest = PanelOf<SeaChestPanel>(shelter);
        Expect(chest != null && shelter.WalkerFrozen && chest.LeadText.Contains("take one"), $"{where}: using the chest must open its screen and hold the walker still ('{chest?.LeadText}')");
        foreach (string id in offer)
            Expect(chest?.FindChild("Take_" + id, true, false) is Button { Disabled: false }, $"{where}: the chest shows no Take for {id}");
        await Ticks(4);
        await Shot("hub-chest-open");
        string wanted = offer[0];
        Press(chest, "Take_" + wanted);
        await Ticks(2);
        ProtagonistState lead = run.FindProtagonist(run.ActiveBuild[0]);
        Expect(lead.HeldItemDefId == wanted && chest.NewsText.Contains("hand") && chest.FindChild("Take_" + offer[^1], true, false) is Button { Disabled: true },
            $"{where}: taken, {wanted} must be in the lead's hand and the other Takes shut ('{chest?.NewsText}')");
        Expect(SaveGameService.TryRead(0, out RunSaveData save, out _) && save.Map.HubChests is { Count: 1 } && save.Map.HubChests[0].NodeId == with.Id,
            $"{where}: the item taken was not saved at once");
        Press(chest, "Done");
        await Ticks(3);
        StationOffer emptied = station.Offer;
        Expect(!emptied.Enabled && emptied.Line.Contains("stands open") && emptied.Reason.Contains(ItemCatalog.DisplayName(wanted)) && !shelter.TryUseStation(),
            $"{where}: emptied, the chest must stand open and say what it gave ('{emptied.Line}': '{emptied.Reason}')");

        // The run loaded, the hub visited again: the chest still stands open.
        run.ReturnToMap();
        await SceneIs<MapController>(600);
        run.NewRun("SOMETHINGELSE");
        Expect(run.TryLoadRunFromSlot(0, out error), "chest room: the run did not load: " + error);
        with = run.FindNode(with.Id);
        without = run.FindNode(without.Id);
        shelter = await EnterShelter(where + ", loaded", with);
        if (shelter == null) return;
        Expect(shelter.Station(ShelterTable.HubChest) is { } reopened && !reopened.Offer.Enabled && reopened.Offer.Line.Contains("stands open"),
            $"{where}: after a load the chest must still stand open");

        // A hub the seed gave none: nothing at that spot.
        await BackToTheMap();
        where = $"no chest {without.Id}";
        shelter = await EnterShelter(where, without);
        if (shelter == null) return;
        Expect(shelter.Station(ShelterTable.HubChest) == null && Built(shelter).SetEquals(HubStations()) && shelter.StationAt(spot) == null,
            $"{where}: a hub the seed gave no chest has one (built [{string.Join(", ", Built(shelter))}])");
        run.ReturnToMap();
        await SceneIs<MapController>(600);
        SaveGameService.DeleteSlot(0, out _);
        GD.Print($"  shelter  hub chest      {with.Id} has a chest at its spot: {offer.Count} items shown, {wanted} taken to the lead's hand and saved, then it stands open, and still does after a load; {without.Id} has none, and nothing stands at that spot");
    }

    // ================================================================ the plantation's slots

    /// <summary>The plantation station's slots: boxes of one size on one floor, in a row, inside the
    /// station's stretch of floor; and what each shows.</summary>
    private void ExpectSlotsInARow(string where, ShelterStationNode plantation, int plots)
    {
        IReadOnlyList<Rect2> slots = plantation.SlotRects;
        Expect(slots.Count == plots && plantation.Plots.Count == plots, $"{where}: the plantation shows {slots.Count} slots for {plots} plots");
        for (int i = 0; i < slots.Count; i++)
        {
            Expect(Near(slots[i].End.Y, 0f, 0.5f) && Near(slots[i].Size.X, slots[0].Size.X, 0.5f) && Near(slots[i].Size.Y, slots[0].Size.Y, 0.5f) && slots[i].Size.X >= Units.Px(1f),
                $"{where}: slot {i + 1} is {slots[i]}; every slot stands on the floor, the size of the first, a metre wide or more");
            Expect(slots[i].Position.X >= -plantation.WidthPx / 2f - 0.5f && slots[i].End.X <= plantation.WidthPx / 2f + 0.5f, $"{where}: slot {i + 1} ({slots[i]}) is not inside the plantation's {plantation.WidthPx:0} px of floor");
            if (i > 0) Expect(slots[i].Position.X >= slots[i - 1].End.X, $"{where}: slot {i + 1} ({slots[i]}) is not to the right of slot {i} ({slots[i - 1]}): the slots stand in a row");
        }
    }

    /// <summary>The panel's slots: side by side in one row, the same size, on one line.</summary>
    private void ExpectPanelSlotsInARow(string where, PlantationPanel panel, int plots)
    {
        var slots = new List<PlotSlotView>();
        for (int i = 0; i < plots; i++) slots.Add(panel.Slot(i));
        Expect(slots.TrueForAll(slot => slot != null) && panel.Slot(plots) == null && panel.SlotRow.GetChildCount() == plots,
            $"{where}: the panel shows {panel.SlotRow.GetChildCount()} columns for {plots} plots");
        if (slots.Contains(null)) return;
        for (int i = 0; i < slots.Count; i++)
        {
            Rect2 rect = slots[i].GetGlobalRect();
            Expect(rect.Size.X >= 96f && Near(rect.Size.X, rect.Size.Y, 1f) && Near(rect.Position.Y, slots[0].GetGlobalRect().Position.Y, 1f),
                $"{where}: the panel's slot {i + 1} is {rect}; every slot is a square of 96 px or more, on one line");
            if (i > 0) Expect(rect.Position.X >= slots[i - 1].GetGlobalRect().End.X, $"{where}: the panel's slot {i + 1} ({rect}) is not to the right of slot {i} ({slots[i - 1].GetGlobalRect()}): the slots stand in a row");
        }
    }
}
