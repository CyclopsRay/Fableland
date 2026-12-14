using System.Collections.Generic;
using Godot;
using Fableland.Items;
using Fableland.Run;

namespace Fableland.Shelter;

/// <summary>
/// The sea chest's screen, aboard the ship a run starts on (NODES.gdd §11; the owner, 2026-12-13: "there
/// is a chest in it, and you can choose 1 of 3 holding items"). It shows what the chest holds — as many
/// items as the run's story allows, dealt by the seed — each with its picture, its passive and its
/// skill, and a Take button on each while the story still allows one to be taken
/// (<see cref="RunState.TryTakeFromShipChest"/>). An item taken goes to the lead's hand when it is empty,
/// else to the backpack. Nothing here names a count: a story that leaves no choice shows its one item
/// with the same button. Buttons are named (<c>Take_{itemId}</c>, <c>Done</c>) so a check can press them.
/// Since 2026-12-14 it is also the screen of a hub's chest (the owner: "The normal transportation hub
/// should also have a chance to have a chest"): the same rules, the chest of the shelter the panel was
/// opened in (<see cref="RunState.ChestAt"/>, <see cref="RunState.TryTakeFromChest"/>).
/// TODO(art): the chest's inside.
/// </summary>
public partial class SeaChestPanel : PanelContainer
{
    private ShelterVisit _visit;
    private VBoxContainer _rows;
    private Label _news;
    private Fableland.UI.HelpMark _help;

    public static SeaChestPanel Create(ShelterVisit visit)
    {
        var panel = new SeaChestPanel { Name = "SeaChestPanel", _visit = visit };
        panel.Build();
        return panel;
    }

    private void Build()
    {
        ShelterPanels.Frame(this, 900f);   // wide: three items with their words must end above the screen's foot
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 10);
        AddChild(layout);
        // What the chest allows is its question mark's to say (2026-12-14): no line under the title.
        HBoxContainer title = ShelterPanels.TitleRow(_visit?.Kind == Fableland.Data.ShelterKind.Ship ? "SEA CHEST" : "CHEST", "");
        _help = ShelterPanels.HelpOf(title);
        layout.AddChild(title);
        _rows = new VBoxContainer();
        _rows.AddThemeConstantOverride("separation", 8);
        layout.AddChild(_rows);
        _news = ShelterPanels.Line("");
        _news.AddThemeColorOverride("font_color", new Color(0.95f, 0.85f, 0.55f));
        layout.AddChild(_news);
        Button done = ShelterPanels.Button("Done", "Done");
        done.Pressed += () => Visible = false;
        layout.AddChild(done);
        Rebuild();
    }

    /// <summary>Redraw the chest from the run (after every item taken).</summary>
    public void Rebuild()
    {
        foreach (Node child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }
        RunState run = _visit?.Run;
        if (run == null)
        {
            _help.Explanation = "No run.";
            return;
        }
        ChestView chest = run.ChestAt(_visit.NodeId);
        IReadOnlyList<string> offer = chest?.Offer ?? System.Array.Empty<string>();
        int left = chest?.PicksLeft ?? 0;
        string story = $"A story about {run.StoryRow.Word}";
        _help.Explanation = offer.Count == 0 ? $"{story} fills no chest."
            : left <= 0 ? "The chest has given what it had."
            : chest.IsAChoice ? $"{story}: take {Count(left)} of these. It goes to your lead's hand if it is empty, else to the backpack."
            : $"{story}: what the chest holds is yours, and not yours to choose.";

        foreach (string id in offer)
        {
            if (!ItemCatalog.TryGet(id, out ItemDef item)) continue;
            bool taken = false;
            foreach (string had in chest.Taken) if (had == id) taken = true;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            var icon = new TextureRect
            {
                CustomMinimumSize = new Vector2(56f, 56f),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture = string.IsNullOrEmpty(item.IconPath) ? null : GD.Load<Texture2D>(item.IconPath),
                TextureFilter = TextureFilterEnum.LinearWithMipmaps,
                Modulate = taken || left > 0 ? Colors.White : new Color(0.55f, 0.55f, 0.6f),
            };
            row.AddChild(icon);
            var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            words.AddThemeConstantOverride("separation", 0);
            words.AddChild(ShelterPanels.Line(item.DisplayName, 17));
            Label passive = ShelterPanels.Line("Passive: " + item.PassiveDescription, 13);
            Label skill = ShelterPanels.Line("Skill: " + item.SkillDescription, 13);
            passive.AddThemeColorOverride("font_color", new Color(0.74f, 0.77f, 0.88f));
            skill.AddThemeColorOverride("font_color", new Color(0.74f, 0.77f, 0.88f));
            words.AddChild(passive);
            words.AddChild(skill);
            row.AddChild(words);
            Button take = ShelterPanels.Button($"Take_{id}", taken ? "Taken" : "Take");
            take.CustomMinimumSize = new Vector2(92f, 40f);
            take.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            take.Disabled = taken || left <= 0;
            string wanted = id;
            take.Pressed += () => Take(wanted);
            row.AddChild(take);
            _rows.AddChild(row);
        }
    }

    private void Take(string defId)
    {
        RunState run = _visit?.Run;
        if (run == null) return;
        string line;
        if (run.TryTakeFromChest(_visit.NodeId, defId, out string reason))
        {
            ProtagonistState holder = null;
            foreach (ProtagonistState fighter in run.Owned)
                if (fighter.HeldItemDefId == defId) holder = fighter;
            line = holder != null
                ? $"{ItemCatalog.DisplayName(defId)} is in {holder.Id}'s hand."
                : $"{ItemCatalog.DisplayName(defId)} is in the backpack: hand it to a fighter at the team board.";
        }
        else line = reason ?? "The chest will not open.";
        _news.Text = line;
        _visit.Shelter?.Say(line);
        Rebuild();
    }

    private static string Count(int n) => n switch { 1 => "one", 2 => "two", 3 => "three", _ => n.ToString() };

    /// <summary>What the chest's question mark explains: what the story lets the player take, and where
    /// it goes (read-only, for checks; it was a line under the title until 2026-12-14).</summary>
    public string LeadText => _help?.Explanation ?? "";
    public string NewsText => _news?.Text ?? "";
}
