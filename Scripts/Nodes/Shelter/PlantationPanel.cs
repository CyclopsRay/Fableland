using System.Collections.Generic;
using Godot;
using Fableland.Items;
using Fableland.Run;
using Fableland.UI;

namespace Fableland.Shelter;

/// <summary>
/// The plantation's screen (ITEMS.gdd §4.3, §5.4; NODES.gdd §5.0c): the hub's plots as <b>slots, side by
/// side</b> (the owner, 2026-12-14: "Plantation visual needs to change to real slots, horizontally
/// aligned"), and under each slot <b>its expected harvest and nothing else</b> (the owner, the same day:
/// "below the slot is the 'expected harvest' and if the outcome is random just place 'random' below").
///
/// A slot is a framed box of earth (<see cref="PlotSlotView"/>, the painter the station in the room uses
/// too). How far along a crop is stays in the slot's own picture: the plant as tall as it has come, a pip
/// for each day. Under the slot stands what it will give — "4× A Weird Mushroom" — or the one word
/// "random" where the harvest is drawn at harvest (<see cref="ItemLedger.ExpectedHarvest"/>); an empty
/// slot shows its hollow and the outline of a seed, and under it the one word "empty". A ripe slot glows,
/// wears "Harvest" across its top and is a button: a click gathers it. Seeds are planted from one row
/// under the slots: a button for each plantable kind in the backpack, and under each what it would give;
/// a click puts one in the first empty slot (the slots are alike, so which one is nothing to decide).
/// What the plantation is for is its question mark's to say (<see cref="HelpMark"/>): no paragraph.
///
/// Every action is a RunState verb (<see cref="RunState.TryPlant"/>, <see cref="RunState.TryHarvest"/>);
/// the panel only shows and asks, and what an action did is told on the room's status line. Built in code
/// like the rest of the shelter: TODO(art) — the slot's frame and the crops. Buttons are named
/// (<c>Plant_{defId}</c>, <c>Harvest{plot}</c>, <c>Done</c> — no ":", which Godot strips from node names)
/// so a check can press them.
/// </summary>
public partial class PlantationPanel : PanelContainer
{
    /// <summary>A slot's side, and the width of its column (the slot, and the one line under it).</summary>
    private const float SlotPx = 132f, ColumnPx = 220f;

    /// <summary>What stands under a slot that holds nothing.</summary>
    public const string EmptyWord = "empty";

    private ShelterVisit _visit;
    private BoxContainer _slots;     // a row: an HBoxContainer (the check holds the slots to stand side by side)
    private BoxContainer _seeds;     // the row of seeds to plant, under the slots
    private HelpMark _help;
    private string _news = "";

    /// <summary>The row the slots stand in (read-only, for checks): one column for each plot, left to
    /// right, each with its <see cref="PlotSlotView"/> named <c>Slot{plot}</c> and, under it, one line.</summary>
    public BoxContainer SlotRow => _slots;

    /// <summary>The row of seeds that can be planted now; empty when no slot is free or no seed is held.</summary>
    public BoxContainer SeedRow => _seeds;

    /// <summary>The slot of a plot, or null.</summary>
    public PlotSlotView Slot(int plot) => _slots?.FindChild($"Slot{plot}", true, false) as PlotSlotView;

    /// <summary>What stands under a plot's slot: its expected harvest, "random" or "empty".</summary>
    public string UnderSlot(int plot) => (_slots?.FindChild($"Yield{plot}", true, false) as Label)?.Text ?? "";

    /// <summary>What stands under a seed's button: what planting it would give.</summary>
    public string UnderSeed(string defId) => (_seeds?.FindChild($"Gives_{defId}", true, false) as Label)?.Text ?? "";

    /// <summary>The panel's question mark: what a plantation is for.</summary>
    public HelpMark Help => _help;

    /// <summary>The panel for this visit, ready for <c>ShelterController.ShowPanel</c>.</summary>
    public static PlantationPanel Create(ShelterVisit visit)
    {
        var panel = new PlantationPanel { Name = "PlantationPanel", _visit = visit };
        panel.Build();
        return panel;
    }

    /// <summary>What the panel's question mark says.</summary>
    public static string Explanation()
    {
        var names = new List<string>();
        foreach (string defId in ItemLedger.Harvests.Keys) names.Add(ItemCatalog.DisplayName(defId));
        string grows = names.Count == 0 ? ""
            : names.Count == 1 ? $" {names[0]} grows here."
            : $" {string.Join(", ", names.GetRange(0, names.Count - 1))} or {names[^1]} grows here.";
        return "Put a seed from the backpack into an empty slot; each day's end grows it. Under a slot stands what it will give. "
               + "Click a ripe slot to harvest it." + grows + " If the VOID eats this hub, its slots go with it.";
    }

    private void Build()
    {
        ShelterPanels.Frame(this, 620f);
        // The room's prompt is put away while a station's own screen is up: the slots get its room.
        OffsetTop = 104f;
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 12);
        AddChild(layout);
        HBoxContainer title = ShelterPanels.TitleRow("PLANTATION", Explanation());
        _help = ShelterPanels.HelpOf(title);
        layout.AddChild(title);
        _slots = new HBoxContainer { Name = "Slots", Alignment = BoxContainer.AlignmentMode.Center };
        _slots.AddThemeConstantOverride("separation", 24);
        layout.AddChild(_slots);
        _seeds = new HBoxContainer { Name = "Seeds", Alignment = BoxContainer.AlignmentMode.Center };
        _seeds.AddThemeConstantOverride("separation", 16);
        layout.AddChild(_seeds);
        Button done = ShelterPanels.Button("Done", "Done");
        done.Pressed += () => Visible = false;
        layout.AddChild(done);
        Rebuild();
    }

    /// <summary>Redraw the slots and the seeds from the run (after every action).</summary>
    public void Rebuild()
    {
        foreach (BoxContainer row in new[] { _slots, _seeds })
            foreach (Node child in row.GetChildren())
            {
                row.RemoveChild(child);
                child.QueueFree();
            }
        RunState run = _visit?.Run;
        if (run?.Graph == null)
        {
            _slots.AddChild(ShelterPanels.Line("No run — nothing grows here."));
            _seeds.Visible = false;
            return;
        }
        PlotState[] plots = run.Ledger.PlotsAt(_visit.NodeId);
        int free = -1;
        for (int i = 0; i < plots.Length; i++)
        {
            _slots.AddChild(SlotColumn(i, plots[i]));
            if (free < 0 && plots[i].Empty) free = i;
        }

        // The seeds: one button for each plantable kind in the backpack, while a slot is free to take one.
        if (free >= 0)
        {
            var kinds = new List<string>();
            foreach (ItemInstance item in run.Items)
                if (ItemLedger.IsPlantable(item.DefId) && !kinds.Contains(item.DefId)) kinds.Add(item.DefId);
            foreach (string defId in kinds) _seeds.AddChild(SeedColumn(run, defId, free));
        }
        _seeds.Visible = _seeds.GetChildCount() > 0;
    }

    /// <summary>One plot: its slot, and under it the one line that says what it will give.</summary>
    private Control SlotColumn(int index, PlotState plot)
    {
        var column = new VBoxContainer { Name = $"Plot{index}", CustomMinimumSize = new Vector2(ColumnPx, 0f) };
        column.AddThemeConstantOverride("separation", 6);

        // The slot is the thing to click when it is ripe: no button under it.
        var gather = new Button
        {
            Name = $"Harvest{index}",
            CustomMinimumSize = new Vector2(SlotPx, SlotPx),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            FocusMode = FocusModeEnum.None,
            Disabled = !plot.Ripe,
            MouseDefaultCursorShape = plot.Ripe ? CursorShape.PointingHand : CursorShape.Arrow,
        };
        var none = new StyleBoxEmpty();
        gather.AddThemeStyleboxOverride("normal", none);
        gather.AddThemeStyleboxOverride("disabled", none);
        gather.AddThemeStyleboxOverride("pressed", none);
        gather.AddThemeStyleboxOverride("hover", none);
        gather.Pressed += () => Harvest(index);
        var slot = new PlotSlotView { Name = $"Slot{index}", Plot = PlotView.Of(plot) };
        slot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        gather.AddChild(slot);
        if (plot.Ripe)
        {
            // Said in the slot's own picture: what a click on it does. Brighter under the cursor.
            var ribbon = new Label { Name = "Ribbon", Text = "Harvest", HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            ribbon.AddThemeFontSizeOverride("font_size", 14);
            ribbon.AddThemeColorOverride("font_color", new Color(0.16f, 0.10f, 0.04f));
            StyleBoxFlat rest = Band(new Color(1f, 0.86f, 0.45f, 0.92f)), lit = Band(new Color(1f, 0.95f, 0.70f));
            ribbon.AddThemeStyleboxOverride("normal", rest);
            ribbon.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
            ribbon.OffsetLeft = 9f;
            ribbon.OffsetRight = -9f;
            ribbon.OffsetTop = 9f;
            ribbon.OffsetBottom = 31f;
            gather.AddChild(ribbon);
            gather.MouseEntered += () => ribbon.AddThemeStyleboxOverride("normal", lit);
            gather.MouseExited += () => ribbon.AddThemeStyleboxOverride("normal", rest);
        }
        column.AddChild(gather);

        // Under the slot: what it will give, "random" where that is drawn at harvest, "empty" where nothing grows.
        Label yield = ShelterPanels.Line(plot.Empty ? EmptyWord : ItemLedger.ExpectedHarvest(plot.DefId), 15);
        yield.Name = $"Yield{index}";
        yield.AutowrapMode = TextServer.AutowrapMode.Off;
        yield.HorizontalAlignment = HorizontalAlignment.Center;
        if (plot.Empty) yield.AddThemeColorOverride("font_color", new Color(0.55f, 0.58f, 0.68f));
        else if (plot.Ripe) yield.AddThemeColorOverride("font_color", new Color(1f, 0.86f, 0.50f));
        column.AddChild(yield);
        return column;
    }

    private static StyleBoxFlat Band(Color fill) => new()
    {
        BgColor = fill,
        CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
    };

    /// <summary>One kind of seed in the backpack: the button that plants it in the free slot, and under it
    /// what it would give.</summary>
    private Control SeedColumn(RunState run, string defId, int freePlot)
    {
        var column = new VBoxContainer { Name = $"Seed_{defId}" };
        column.AddThemeConstantOverride("separation", 4);
        int held = run.Items.FindAll(item => item.DefId == defId).Count;
        Button sow = ShelterPanels.Outlined(ShelterPanels.Button($"Plant_{defId}", $"Plant {ItemCatalog.DisplayName(defId)} (×{held})"));
        if (ItemCatalog.TryGet(defId, out ItemDef def) && !string.IsNullOrEmpty(def.IconPath) && ResourceLoader.Exists(def.IconPath))
        {
            sow.Icon = GD.Load<Texture2D>(def.IconPath);
            sow.ExpandIcon = true;
        }
        sow.CustomMinimumSize = new Vector2(0f, 32f);
        sow.Pressed += () => Plant(freePlot, defId);
        column.AddChild(sow);
        Label gives = ShelterPanels.Line(ItemLedger.ExpectedHarvest(defId), 13);
        gives.Name = $"Gives_{defId}";
        gives.AutowrapMode = TextServer.AutowrapMode.Off;
        gives.HorizontalAlignment = HorizontalAlignment.Center;
        gives.AddThemeColorOverride("font_color", new Color(0.66f, 0.69f, 0.80f));
        column.AddChild(gives);
        return column;
    }

    private void Plant(int plot, string defId)
    {
        RunState run = _visit?.Run;
        if (run == null) return;
        ItemInstance first = run.Items.Find(item => item.DefId == defId);
        string reason = "There is none left in the backpack.";
        if (first != null && run.TryPlant(plot, first.InstanceId, out reason))
            Say($"{ItemCatalog.DisplayName(defId)} is planted in slot {plot + 1}.");
        else Say(reason ?? "It will not take root.");
        Rebuild();
        _visit.Shelter?.ShowPlots();     // the planter boxes in the room behind follow at once
    }

    private void Harvest(int plot)
    {
        RunState run = _visit?.Run;
        if (run == null) return;
        PlotState state = run.Ledger.PlotsAt(_visit.NodeId)[plot];
        string crop = state.DefId;
        if (run.TryHarvest(plot, out string reason))
        {
            (int _, string fruit, int count) = ItemLedger.Harvests[crop];
            Say($"Harvested {count}× {ItemCatalog.DisplayName(fruit)} — in the backpack now.");
        }
        else Say(reason ?? "Nothing is ripe there.");
        Rebuild();
        _visit.Shelter?.ShowPlots();
    }

    /// <summary>What an action did: told on the room's status line, over the panel (the panel keeps no
    /// line of its own for it since 2026-12-14).</summary>
    private void Say(string text)
    {
        _news = text ?? "";
        _visit?.Shelter?.Say(text);
    }

    /// <summary>What the last action said (read-only, for checks).</summary>
    public string NewsText => _news;
}
