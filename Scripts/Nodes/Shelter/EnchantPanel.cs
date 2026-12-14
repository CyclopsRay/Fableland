using System.Collections.Generic;
using Godot;
using Fableland.Items;
using Fableland.Run;
using Fableland.UI;

namespace Fableland.Shelter;

/// <summary>
/// The enchanting altar's screen (ITEMS.gdd §4.4, §7.1; NODES.gdd §5.0): every wonder item the
/// run owns — in the backpack or held — with Enchant on each one the Blessing of Shieldon may
/// take to (not itself, not Eternal, not already Possession: those say why instead). Enchanting
/// asks once, then spends the Blessing through <see cref="RunState.TryEnchantPossession"/>. Aboard the
/// ship a run starts on, while its story's free enchantments last (NODES.gdd §11), the altar enchants by
/// itself: no Blessing is needed or spent, and the panel says so.
/// TODO(art): the altar's glyph and an enchanted item's mark. Buttons are named
/// (<c>Enchant_{instanceId}</c>, <c>Done</c>; Godot strips ":" from node names) so a check can press them.
/// </summary>
public partial class EnchantPanel : PanelContainer
{
    private ShelterVisit _visit;
    private HelpMark _help;
    private ScrollContainer _scroll;
    private VBoxContainer _rows;
    private Label _news;

    /// <summary>Rows shown before the list scrolls, and the height each takes.</summary>
    private const int VisibleRows = 7;
    private const float RowPx = 36f;

    /// <summary>The dialog asking to spend the Blessing, while it is up (read-only, for checks).</summary>
    public ConfirmationDialog Asking { get; private set; }

    public static EnchantPanel Create(ShelterVisit visit)
    {
        var panel = new EnchantPanel { Name = "EnchantPanel", _visit = visit };
        panel.Build();
        return panel;
    }

    private void Build()
    {
        ShelterPanels.Frame(this, 660f);
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 10);
        AddChild(layout);
        // What the altar does is its question mark's to say (2026-12-14): no paragraph under the title.
        HBoxContainer title = ShelterPanels.TitleRow("ENCHANTING ALTAR", "");
        _help = ShelterPanels.HelpOf(title);
        layout.AddChild(title);
        // A long backpack scrolls inside the panel instead of running off the screen.
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", 6);
        _scroll.AddChild(_rows);
        layout.AddChild(_scroll);
        _news = ShelterPanels.Line("");
        _news.AddThemeColorOverride("font_color", new Color(0.95f, 0.85f, 0.55f));
        layout.AddChild(_news);
        Button done = ShelterPanels.Button("Done", "Done");
        done.Pressed += () => Visible = false;
        layout.AddChild(done);
        Rebuild();
    }

    /// <summary>Every owned item: (instance, definition, where it lies).</summary>
    private static List<(string InstanceId, string DefId, string Where)> Owned(RunState run)
    {
        var owned = new List<(string, string, string)>();
        foreach (ProtagonistState p in run.Owned)
            if (!string.IsNullOrEmpty(p.HeldItemDefId)) owned.Add((p.HeldItemInstanceId, p.HeldItemDefId, $"held by {p.Id}"));
        foreach (ItemInstance item in run.Items) owned.Add((item.InstanceId, item.DefId, "in the backpack"));
        return owned;
    }

    public void Rebuild()
    {
        foreach (Node child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }
        RunState run = _visit?.Run;
        // The ship's own enchantment asks for no Blessing; any other is the Blessing of Shieldon's.
        bool free = run?.EnchantIsFree == true;
        ProtagonistState holder = free ? null : run?.TeamHolderOf(RunState.BlessingOfShieldonId);
        const string what = "its passive then works for the whole team, even from the backpack. The enchantment stays with that item.";
        _help.Explanation = free
            ? $"The ship's own enchantment ({run.ShipFreeEnchantsLeft} left): enchant Possession onto one wonder item, with no Blessing of Shieldon spent — {what}"
            : $"Spend the Blessing of Shieldon to enchant Possession onto one wonder item: {what}";
        if (!free && holder == null)
        {
            _rows.AddChild(ShelterPanels.Line(run == null ? "No run." : "No one in the team holds the Blessing of Shieldon — equip it at the team board."));
            _scroll.CustomMinimumSize = new Vector2(0f, 2f * RowPx);
            return;
        }
        string blessing = holder?.HeldItemInstanceId;   // the Blessing itself is never its own target
        int shown = 0;
        foreach ((string instanceId, string defId, string where) in Owned(run))
        {
            if (instanceId == blessing) continue;
            shown++;
        }
        _scroll.CustomMinimumSize = new Vector2(0f, Mathf.Clamp(shown, 1, VisibleRows) * RowPx);
        if (shown == 0)
            _rows.AddChild(ShelterPanels.Line(free ? "There is no wonder item to enchant yet: open the sea chest first." : "There is no other wonder item to enchant."));
        foreach ((string instanceId, string defId, string where) in Owned(run))
        {
            if (instanceId == blessing) continue;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            var name = ShelterPanels.Line($"{ItemCatalog.DisplayName(defId)} — {where}", 16);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(name);
            string why = WhyNot(run, defId, instanceId);
            Button enchant = ShelterPanels.Button($"Enchant_{instanceId}", why == null ? "Enchant" : why);
            enchant.Disabled = why != null;
            string target = instanceId;
            enchant.Pressed += () => Ask(target, defId);
            row.AddChild(enchant);
            _rows.AddChild(row);
        }
    }

    /// <summary>Why the Blessing will not take to an item (null: it will).</summary>
    private static string WhyNot(RunState run, string defId, string instanceId)
    {
        if (run.Ledger.CanEnchant(defId, instanceId)) return null;
        if (ItemCatalog.TryGet(defId, out ItemDef def) && (def.Tags & ItemTags.Eternal) != 0) return "Eternal — it resists";
        return "Already works for the team";
    }

    private void Ask(string instanceId, string defId)
    {
        Asking?.QueueFree();
        bool free = _visit?.Run?.EnchantIsFree == true;
        Asking = new ConfirmationDialog
        {
            Title = "Enchanting altar",
            DialogText = (free
                    ? $"Use the ship's own enchantment on {ItemCatalog.DisplayName(defId)}: enchant it with Possession?\n\n"
                    : $"Spend the Blessing of Shieldon to enchant {ItemCatalog.DisplayName(defId)} with Possession?\n\n")
                + "Its passive will work for the whole team, even from the backpack. "
                + (free ? "No Blessing of Shieldon is spent." : "The Blessing is gone."),
        };
        AddChild(Asking);
        ConfirmationDialog asking = Asking;
        asking.Confirmed += () =>
        {
            asking.QueueFree();
            Asking = null;
            Enchant(instanceId, defId);
        };
        asking.Canceled += () => { asking.QueueFree(); Asking = null; };
        asking.PopupCentered();
    }

    private void Enchant(string instanceId, string defId)
    {
        RunState run = _visit?.Run;
        if (run == null) return;
        bool free = run.EnchantIsFree;
        string line = run.TryEnchantPossession(instanceId, out string reason)
            ? $"{ItemCatalog.DisplayName(defId)} now works for the whole team. "
              + (free ? "The ship's own enchantment is used." : "The Blessing of Shieldon is spent.")
            : reason ?? "The altar is cold.";
        if (_news != null) _news.Text = line;
        _visit.Shelter?.Say(line);
        Rebuild();
    }

    public string NewsText => _news?.Text ?? "";

    /// <summary>What the altar's question mark explains (read-only, for checks).</summary>
    public string HelpText => _help?.Explanation ?? "";
}

/// <summary>The look the shelter's own panels share (Team Build's frame): a dark card with a
/// gold edge, centred over the room. Code-built, like the rest of the shelter (TODO(art)).</summary>
internal static class ShelterPanels
{
    public static void Frame(PanelContainer panel, float width)
    {
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.06f, 0.11f, 0.97f),
            BorderColor = new Color(0.78f, 0.68f, 0.39f),
            BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
            CornerRadiusTopLeft = 12, CornerRadiusTopRight = 12, CornerRadiusBottomLeft = 12, CornerRadiusBottomRight = 12,
            ContentMarginLeft = 22, ContentMarginRight = 22, ContentMarginTop = 18, ContentMarginBottom = 18,
        });
        panel.CustomMinimumSize = new Vector2(width, 0f);
        // Under the station prompt (which ends at 160 px), growing down — centred, it covered
        // the prompt's lower edge (the first capture).
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.KeepSize);
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.GrowVertical = Control.GrowDirection.End;
        panel.OffsetTop = TopPx;
    }

    /// <summary>Where a station's panel starts: below the prompt box.</summary>
    public const float TopPx = 172f;

    public static Label Title(string text)
    {
        var label = new Label { Name = "Title", Text = text, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", 24);
        return label;
    }

    /// <summary>
    /// A window's title with its question mark beside it (the owner, 2026-12-14): the window says what it
    /// is and no more; what it would have explained in a paragraph pops out of the mark while the cursor is
    /// over it (<see cref="HelpMark"/>). Every window of a shelter's room opens with this row, so a new one
    /// gets the pattern by building its title here. The mark is the row's child named <c>Help</c>.
    /// </summary>
    public static HBoxContainer TitleRow(string title, string explanation)
    {
        var row = new HBoxContainer { Name = "TitleRow" };
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(Title(title));
        row.AddChild(HelpMark.Create(explanation));
        return row;
    }

    /// <summary>The question mark of a window built with <see cref="TitleRow"/>, or null.</summary>
    public static HelpMark HelpOf(Node window) => window?.FindChild("Help", true, false) as HelpMark;

    public static Label Line(string text, int size = 15)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color(0.86f, 0.87f, 0.92f));
        return label;
    }

    public static Button Button(string name, string text) => new() { Name = name, Text = text, FocusMode = Control.FocusModeEnum.None };

    /// <summary>A light edge for a button that stands by itself on a panel: the engine's own button is
    /// the panel's colour, and a small one there reads as a line of words, not as something to press.</summary>
    public static Button Outlined(Button button)
    {
        button.AddThemeStyleboxOverride("normal", Edge(new Color(0.12f, 0.13f, 0.19f), new Color(0.40f, 0.42f, 0.54f)));
        button.AddThemeStyleboxOverride("hover", Edge(new Color(0.21f, 0.19f, 0.20f), new Color(0.86f, 0.76f, 0.48f)));
        button.AddThemeStyleboxOverride("pressed", Edge(new Color(0.27f, 0.22f, 0.15f), new Color(1f, 0.88f, 0.58f)));
        return button;
    }

    private static StyleBoxFlat Edge(Color fill, Color border) => new()
    {
        BgColor = fill,
        BorderColor = border,
        BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
        CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
        ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 5, ContentMarginBottom = 5,
    };
}
