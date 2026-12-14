using System.Collections.Generic;
using Godot;
using Fableland.Items;
using Fableland.Run;

namespace Fableland.Shelter;

/// <summary>
/// The plantation's screen (ITEMS.gdd §4.3, §5.4; NODES.gdd §5.0): the hub's plots as <b>slots, side by
/// side</b> (the owner, 2026-12-14: "Plantation visual needs to change to real slots, horizontally
/// aligned"). Each slot is a framed box of earth (<see cref="PlotSlotView"/>, the painter the station in
/// the room uses too): an empty one shows a hollow and the outline of a seed, a place to put one, and
/// under it a button for each plantable kind in the backpack; a planted one shows what grows, as far as
/// it has come, with a pip for each day and the days left under it; a ripe one glows and offers Harvest.
/// Every action is a RunState verb (<see cref="RunState.TryPlant"/>, <see cref="RunState.TryHarvest"/>);
/// the panel only shows and asks. Built in code like the rest of the shelter: TODO(art) — the slot's
/// frame and the crops. Buttons are named (<c>Plant{plot}_{defId}</c>, <c>Harvest{plot}</c>, <c>Done</c>
/// — no ":", which Godot strips from node names) so a check can press them.
/// </summary>
public partial class PlantationPanel : PanelContainer
{
    /// <summary>A slot's side, and the width of the column of words and buttons under it.</summary>
    private const float SlotPx = 132f, ColumnPx = 250f;

    private ShelterVisit _visit;
    private BoxContainer _slots;     // a row: an HBoxContainer (the check holds the slots to stand side by side)
    private Label _news;

    /// <summary>The row the slots stand in (read-only, for checks): one column for each plot, left to
    /// right, each with its <see cref="PlotSlotView"/> named <c>Slot{plot}</c>.</summary>
    public BoxContainer SlotRow => _slots;

    /// <summary>The slot of a plot, or null.</summary>
    public PlotSlotView Slot(int plot) => _slots?.FindChild($"Slot{plot}", true, false) as PlotSlotView;

    /// <summary>The panel for this visit, ready for <c>ShelterController.ShowPanel</c>.</summary>
    public static PlantationPanel Create(ShelterVisit visit)
    {
        var panel = new PlantationPanel { Name = "PlantationPanel", _visit = visit };
        panel.Build();
        return panel;
    }

    private void Build()
    {
        ShelterPanels.Frame(this, 620f);
        // The room's prompt is put away while a station's own screen is up: the slots get its room.
        OffsetTop = 104f;
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 10);
        AddChild(layout);
        layout.AddChild(ShelterPanels.Title("PLANTATION"));
        layout.AddChild(ShelterPanels.Line(
            "Put a seed from the backpack into an empty slot; each day's end grows it. Harvest what is ripe. " +
            "If the VOID eats this hub, its slots go with it."));
        _slots = new HBoxContainer { Name = "Slots", Alignment = BoxContainer.AlignmentMode.Center };
        _slots.AddThemeConstantOverride("separation", 24);
        layout.AddChild(_slots);
        _news = ShelterPanels.Line("");
        _news.AddThemeColorOverride("font_color", new Color(0.95f, 0.85f, 0.55f));
        layout.AddChild(_news);
        Button done = ShelterPanels.Button("Done", "Done");
        done.Pressed += () => Visible = false;
        layout.AddChild(done);
        Rebuild();
    }

    /// <summary>Redraw the slots from the run (after every action).</summary>
    public void Rebuild()
    {
        foreach (Node child in _slots.GetChildren())
        {
            _slots.RemoveChild(child);
            child.QueueFree();
        }
        RunState run = _visit?.Run;
        if (run?.Graph == null)
        {
            _slots.AddChild(ShelterPanels.Line("No run — nothing grows here."));
            return;
        }
        PlotState[] plots = run.Ledger.PlotsAt(_visit.NodeId);
        for (int i = 0; i < plots.Length; i++)
            _slots.AddChild(SlotColumn(run, i, plots[i]));
    }

    /// <summary>One plot: its slot, and under it what it holds and what can be done with it.</summary>
    private Control SlotColumn(RunState run, int index, PlotState plot)
    {
        var column = new VBoxContainer { Name = $"Plot{index}", CustomMinimumSize = new Vector2(ColumnPx, 0f) };
        column.AddThemeConstantOverride("separation", 5);

        var slot = new PlotSlotView
        {
            Name = $"Slot{index}",
            CustomMinimumSize = new Vector2(SlotPx, SlotPx),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            Plot = PlotView.Of(plot),
        };
        column.AddChild(slot);

        // The column hands these lines its width (a wrapping Label in a flow container has none: v0.12.10).
        Label head = ShelterPanels.Line($"Slot {index + 1}", 16);
        head.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(head);
        string state;
        if (plot.Empty) state = "Empty: a place for a seed";
        else
        {
            (int _, string fruit, int count) = ItemLedger.Harvests[plot.DefId];
            string crop = ItemCatalog.DisplayName(plot.DefId);
            state = plot.Ripe
                ? $"{crop} is ripe: {count}× {ItemCatalog.DisplayName(fruit)}"
                : $"{crop}: ripe in {plot.DaysLeft} day{(plot.DaysLeft == 1 ? "" : "s")} ({count}× {ItemCatalog.DisplayName(fruit)})";
        }
        Label told = ShelterPanels.Line(state, 14);
        told.HorizontalAlignment = HorizontalAlignment.Center;
        told.CustomMinimumSize = new Vector2(0f, 40f);    // two lines, so the buttons of both columns stand level
        column.AddChild(told);

        if (plot.Empty)
        {
            // One button per plantable kind in the backpack; sowing takes the first of that kind.
            var kinds = new List<string>();
            foreach (ItemInstance item in run.Items)
                if (ItemLedger.IsPlantable(item.DefId) && !kinds.Contains(item.DefId)) kinds.Add(item.DefId);
            if (kinds.Count == 0)
            {
                Label none = ShelterPanels.Line("No seed in the backpack: a Rotten Mushroom, Pixolotl's Wish or Pome's Seed grows here.", 13);
                none.HorizontalAlignment = HorizontalAlignment.Center;
                none.AddThemeColorOverride("font_color", new Color(0.62f, 0.65f, 0.76f));
                column.AddChild(none);
            }
            foreach (string defId in kinds)
            {
                (int days, string fruit, int count) = ItemLedger.Harvests[defId];
                int held = run.Items.FindAll(item => item.DefId == defId).Count;
                Button sow = ShelterPanels.Button($"Plant{index}_{defId}", $"Plant {ItemCatalog.DisplayName(defId)} (×{held})");
                sow.TooltipText = $"{days} days → {count}× {ItemCatalog.DisplayName(fruit)}";
                sow.ClipText = true;
                if (ItemCatalog.TryGet(defId, out ItemDef def) && !string.IsNullOrEmpty(def.IconPath) && ResourceLoader.Exists(def.IconPath))
                {
                    sow.Icon = GD.Load<Texture2D>(def.IconPath);
                    sow.ExpandIcon = true;
                }
                sow.CustomMinimumSize = new Vector2(0f, 32f);
                string kind = defId;
                sow.Pressed += () => Plant(index, kind);
                column.AddChild(sow);
            }
        }
        else if (plot.Ripe)
        {
            Button harvest = ShelterPanels.Button($"Harvest{index}", "Harvest");
            harvest.CustomMinimumSize = new Vector2(0f, 32f);
            harvest.Pressed += () => Harvest(index);
            column.AddChild(harvest);
        }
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
    }

    private void Say(string text)
    {
        if (_news != null) _news.Text = text ?? "";
        _visit?.Shelter?.Say(text);
    }

    /// <summary>The panel's own news line (read-only, for checks).</summary>
    public string NewsText => _news?.Text ?? "";
}
