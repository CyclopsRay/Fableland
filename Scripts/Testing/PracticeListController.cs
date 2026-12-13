using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Run;
using Fableland.UI;

namespace Fableland.Testing;

/// <summary>
/// The practice list (Docs/TestingMode.gdd §5.1, §6): what the title page's Practice icon and TEST under
/// DBG open — the owner, 2026-12-13: "instead of directly go to the editor page, now first is a list of
/// preset battles". The shipped battles, the player's own, the last fight and a new battle, each a row
/// with its name, one line on who fights whom where, the team's faces, <b>Fight</b> (the battle at once,
/// through <see cref="RunState.BeginTestFight"/>) and <b>Edit</b> (the editor page with it loaded).
/// Back returns to the title. Plain, in the editor page's own style; built in code; it scrolls.
/// </summary>
public partial class PracticeListController : Control
{
    private static readonly Color Ink = new(0.91f, 0.91f, 0.91f);
    private static readonly Color Dim = new(0.62f, 0.65f, 0.70f);
    private static readonly Color Accent = new(0.50f, 0.70f, 1.00f);
    private static readonly Color Amber = new(0.94f, 0.75f, 0.38f);
    private static readonly Color Good = new(0.49f, 0.85f, 0.57f);
    private static readonly Color Bad = new(1.00f, 0.55f, 0.50f);
    private const float FaceSize = 40f;
    /// <summary>Room for a full team of faces, so every row's name starts at the same place.</summary>
    private const float FaceArea = TestSetup.MaxTeam * FaceSize + (TestSetup.MaxTeam - 1) * 2f;
    private const float VersusArea = 66f;

    /// <summary>One row of the list: its battle and the controls that show it (read-only: the check).</summary>
    public sealed class Row
    {
        public PracticeBattle Battle { get; init; }
        public Control Root { get; init; }
        public Label Title { get; init; }
        public Label Line { get; init; }
        public Button Fight { get; init; }
        public Button Edit { get; init; }
        public List<TextureRect> Faces { get; } = new();
        /// <summary>The realm boss's face (its hero's, turned left, in the boss's shade), or null.</summary>
        public TextureRect BossFace { get; set; }
    }

    private readonly List<Row> _rows = new();
    private readonly List<string> _problems = new();
    private VBoxContainer _list;
    private ScrollContainer _scroll;
    private Label _status;
    private Button _back;
    private bool _leaving;

    /// <summary>The rows, top to bottom.</summary>
    public IReadOnlyList<Row> Rows => _rows;
    public ScrollContainer Scroll => _scroll;
    public Button BackButton => _back;
    /// <summary>Shipped files that did not load (left off the list).</summary>
    public IReadOnlyList<string> Problems => _problems;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Build();
        Fill();
        ShowLastResult();
        CallDeferred(MethodName.FocusFirst);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Back();
    }

    // ── Building the page ─────────────────────────────────────────────────────────────

    private void Build()
    {
        AddChild(new ColorRect { Color = new Color(0.12f, 0.13f, 0.16f), MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1f, AnchorBottom = 1f });
        var margin = new MarginContainer { AnchorRight = 1f, AnchorBottom = 1f };
        foreach (string side in new[] { "left", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 12);
        // The debug overlay's DBG / SKIP / TEST column hugs the right edge: leave it a lane.
        margin.AddThemeConstantOverride("margin_right", 76);
        AddChild(margin);
        var main = new VBoxContainer();
        main.AddThemeConstantOverride("separation", 8);
        margin.AddChild(main);

        var top = new HBoxContainer();
        top.AddChild(Caption("PRACTICE", 24, Ink));
        Label hint = Caption("· pick a battle: Fight plays it now, Edit opens it in the editor first. Nothing is saved to your runs.", 15, Amber);
        hint.ClipText = true;
        hint.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(hint);
        _back = new Button { Name = "Back", Text = "Back (Esc)" };
        _back.Pressed += Back;
        top.AddChild(_back);
        main.AddChild(top);

        _status = Caption("", 13, Good);
        _status.Name = "Status";
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _status.Visible = false;
        main.AddChild(_status);

        _scroll = new ScrollContainer { Name = "Scroll", SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        main.AddChild(_scroll);
        _list = new VBoxContainer { Name = "Battles", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        _scroll.AddChild(_list);
    }

    private void Fill()
    {
        List<PracticeBattle> battles = PracticePresets.Battles(_problems);
        // Names for the picked maps: shipped, and the player's own as the editor would find them.
        var maps = new Dictionary<string, CombatMapSelection>(System.StringComparer.Ordinal);
        foreach (CombatMapSelection map in CombatMapCatalog.AllPlayable(CombatMapCatalog.UserMapsEnabled))
            if (map.Document?.Id != null) maps[map.Document.Id] = map;

        Section("SHIPPED BATTLES", "ready to fight, each with a team and a build a run could have by then; edit one and Save keeps your own copy",
            battles, PracticeSource.Shipped, maps, "None could be read.");
        if (_problems.Count > 0)
            _list.AddChild(Caption($"    {_problems.Count} shipped battle file(s) could not be read and are left out (the log names them).", 13, Bad));
        Section("YOUR BATTLES", "saved from the editor page", battles, PracticeSource.Mine, maps,
            "None yet: Edit any battle and Save it, and it waits here.");
        Section("THE LAST FIGHT", "the fight played last: a practice fight's, or in a debug build a run's", battles, PracticeSource.LastFight, maps,
            "None yet.");
        Section("A NEW BATTLE", "set up any fight yourself", battles, PracticeSource.New, maps, "");
    }

    private void Section(string title, string note, List<PracticeBattle> battles, PracticeSource source,
        IReadOnlyDictionary<string, CombatMapSelection> maps, string empty)
    {
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 10);
        header.AddChild(Caption(title, 15, Accent));
        Label noteLabel = Caption(note, 12, Dim);
        noteLabel.ClipText = true;
        noteLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        noteLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(noteLabel);
        _list.AddChild(header);
        int count = 0;
        foreach (PracticeBattle battle in battles)
        {
            if (battle.Source != source) continue;
            AddRow(battle, maps);
            count++;
        }
        if (count == 0 && empty.Length > 0) _list.AddChild(Caption("    " + empty, 13, Dim));
    }

    private void AddRow(PracticeBattle battle, IReadOnlyDictionary<string, CombatMapSelection> maps)
    {
        var panel = new PanelContainer { Name = $"Row{_rows.Count}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var style = new StyleBoxFlat { BgColor = new Color(0.17f, 0.18f, 0.22f), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 6, ContentMarginBottom = 6 };
        style.SetCornerRadiusAll(6);
        panel.AddThemeStyleboxOverride("panel", style);
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 10);
        panel.AddChild(line);

        var faces = new HBoxContainer { CustomMinimumSize = new Vector2(FaceArea, FaceSize), MouseFilter = MouseFilterEnum.Ignore };
        faces.AddThemeConstantOverride("separation", 2);
        line.AddChild(faces);
        var versus = new HBoxContainer { CustomMinimumSize = new Vector2(VersusArea, FaceSize), MouseFilter = MouseFilterEnum.Ignore };
        versus.AddThemeConstantOverride("separation", 4);
        line.AddChild(versus);

        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(240, 0) };
        texts.AddThemeConstantOverride("separation", 1);
        Label title = Caption(battle.Name, 17, Ink);
        title.Name = "Title";
        string text = PracticePresets.LineOf(battle.Setup, maps);
        if (battle.Source == PracticeSource.New) text = "Everything yours to set. It starts as: " + text;
        Label words = Caption(text, 13, Dim);
        words.Name = "Line";
        words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        texts.AddChild(title);
        texts.AddChild(words);
        line.AddChild(texts);

        var fight = new Button { Name = "Fight", Text = "Fight", CustomMinimumSize = new Vector2(86, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var edit = new Button { Name = "Edit", Text = "Edit", CustomMinimumSize = new Vector2(72, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        fight.Pressed += () => FightBattle(battle);
        edit.Pressed += () => EditBattle(battle);
        line.AddChild(fight);
        line.AddChild(edit);
        _list.AddChild(panel);

        var row = new Row { Battle = battle, Root = panel, Title = title, Line = words, Fight = fight, Edit = edit };
        foreach (TestFighter fighter in battle.Setup.Fielded())
        {
            TextureRect face = Face(Mugshots.IdentityPath(fighter.Id) ?? MugshotTable.GenericPath(MugshotTable.Identity), fighter.Id);
            faces.AddChild(face);
            row.Faces.Add(face);
        }
        // A realm boss's fight shows whom it is against: the hero's face it wears, turned to look left, in
        // the boss's shade (BossLook, as on the boss bar). Zone 6's bosses have no faces yet: the line names them.
        if (PracticePresets.BossOf(battle.Setup) is { Role: BossRole.Realm } boss && Mugshots.IdentityPath(boss.ProtagonistId) is { } bossFace)
        {
            versus.AddChild(Caption("vs", 13, Dim));
            row.BossFace = Face(bossFace, boss.DisplayName);
            row.BossFace.FlipH = BossLook.FaceLooksLeft;
            row.BossFace.Modulate = BossLook.Over(Colors.White);
            versus.AddChild(row.BossFace);
        }
        _rows.Add(row);
    }

    private static TextureRect Face(string path, string tooltip)
    {
        var face = new TextureRect
        {
            Texture = Mugshots.Load(path),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(FaceSize, FaceSize),
            TooltipText = tooltip,
        };
        Mugshots.Smooth(face);
        return face;
    }

    private void FocusFirst()
    {
        if (_rows.Count > 0 && IsInsideTree()) _rows[0].Fight.GrabFocus();
    }

    private void ShowLastResult()
    {
        TestResult result = RunState.Instance?.LastTestResult;
        if (result == null) return;
        Say("Last practice fight:  " + result.Describe(), result.Good ? Good : result.Outcome == TestOutcome.Abandoned ? Dim : Bad);
    }

    private void Say(string text, Color color)
    {
        _status.Text = text;
        _status.AddThemeColorOverride("font_color", color);
        _status.Visible = text.Length > 0;
    }

    // ── Fight, Edit, Back ─────────────────────────────────────────────────────────────

    /// <summary>Fight: the battle at once, as the editor page's FIGHT would fight it. Back from the fight
    /// the editor page shows it (the rule of §5.4: every way out leads to the setup that was fought).</summary>
    public void FightBattle(PracticeBattle battle)
    {
        if (_leaving || battle?.Setup == null) return;
        RunState run = RunState.Instance;
        if (run == null) { Say("The run state is missing: the game was not started normally.", Bad); return; }
        TestingSession.Open(battle.Setup, battle.Source, battle.Name);
        if (!run.BeginTestFight(battle.Setup, out string error))
        {
            Say(error, Bad);
            return;
        }
        _leaving = true;                 // the arena is on its way: one press is one fight
        foreach (Row row in _rows) row.Fight.Disabled = row.Edit.Disabled = true;
    }

    /// <summary>Edit: the editor page with the battle loaded, as it is.</summary>
    public void EditBattle(PracticeBattle battle)
    {
        if (_leaving || battle?.Setup == null) return;
        _leaving = true;
        TestingSession.Open(battle.Setup, battle.Source, battle.Name);
        GetTree().ChangeSceneToFile(RunState.TestingScenePath);
    }

    /// <summary>Back: to the title page, leaving no test run behind (§5.5).</summary>
    public void Back()
    {
        if (_leaving) return;
        _leaving = true;
        RunState.Instance?.LeaveTesting();
        TestingSession.Clear();
        GetTree().ChangeSceneToFile("res://Scenes/Menu.tscn");
    }

    private static Label Caption(string text, int size, Color color)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }
}
