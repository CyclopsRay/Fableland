using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace Fableland.UI;

/// <summary>
/// The statistics window of the editor Playtest (<c>Docs/MapCreation.gdd</c> §7.1a; the owner, 2026-12-13: "There
/// will be a statistic window at the left bottom corner (and you can drag it or minimize it), 2 columns, left is
/// player dealing damage, receiving damage (in 5s, in 10s (and will be clear if not receiving damage in 10s), dps),
/// the right is you can place a puppet at the current position ... In the state window we can see how much damage
/// we deal to it (in 5s, in 10s, dps)").
///
/// A node of its own: put it in a <c>CanvasLayer</c>, answer its two buttons' events and hand it the puppet. It
/// hears every hit and every hazard or status tick on the cue bus — the one place gameplay tells what happened
/// (<see cref="CueBus.HitLanded"/>, <see cref="CueBus.TickLanded"/>) — and keeps three <see cref="DamageMeter"/>s:
///   • YOU DEAL — every hit landed on the other side (a foe, a boss, an obstacle, the puppet: the game's own
///     single-player rule, <c>BaseFoe.TakeHit</c>) and every burn tick there (a burn is only ever a kit's);
///   • YOU TAKE — every hit, hazard tick and status tick on the player's side;
///   • THE PUPPET — every hit and burn tick on the puppet it is handed.
/// Damage is what the number over the body shows: after defence. Its clock is game time (physics ticks).
///
/// It is dragged by its title bar and stays on the screen (dragged, folded, unfolded or the window resized);
/// the – button folds it to its title bar. A left press on it is its own: <see cref="OwnsPointer"/> lets the
/// host's <see cref="PointerGuardedControls"/> keep that press from also being the fighter's swing. Its buttons
/// never take the keyboard's focus (Space is both Jump and a focused button's press).
/// </summary>
public partial class DamageStatsWindow : Control
{
    /// <summary>The window's size, in the HUD's design pixels.</summary>
    public const float Width = 384f, TitleHeight = 26f, BodyHeight = 182f;
    /// <summary>Its distance from the screen's left edge, and from the bottom where nothing else is there.</summary>
    public const float EdgeMargin = 16f;
    /// <summary>How far above the screen's bottom its lower edge rests where the HUD is shown: clear of the
    /// HUD's status cluster (<c>Scenes/Hud.tscn</c> <c>StatusCluster</c>: 16–286 px from the left, 12–208 px
    /// above the bottom), and 8 px more.</summary>
    public const float ClearOfHudStatusCluster = 216f;

    public const string DpsTooltip =
        "DPS: the damage of the current burst over its length, from its first damage to its latest (at least 1 s).\n" +
        "A burst ends once 10 s pass without damage; every number of the column then clears.";

    /// <summary>How far above the screen's bottom its lower edge rests at first. Set it before the window
    /// enters the tree: <see cref="ClearOfHudStatusCluster"/> (the default) where the HUD is shown,
    /// <see cref="EdgeMargin"/> where nothing else is in the corner.</summary>
    public float BottomClearance = ClearOfHudStatusCluster;

    /// <summary>"Place puppet here" was pressed: the host puts the puppet at the fighter's place (or moves it
    /// there) and hands it over (<see cref="Puppet"/>).</summary>
    public event Action PlacePuppetPressed;
    /// <summary>"Remove puppet" was pressed: the host takes the puppet away and sets <see cref="Puppet"/> null.</summary>
    public event Action RemovePuppetPressed;

    public DamageMeter Dealt { get; } = new();
    public DamageMeter Taken { get; } = new();
    public DamageMeter PuppetTaken { get; } = new();

    /// <summary>The window's clock: game seconds since it entered the tree.</summary>
    public double Now { get; private set; }
    public bool Minimized { get; private set; }
    /// <summary>True from a left press on the window until that button is let go.</summary>
    public bool OwnsPointer { get; private set; }

    private TrainingPuppet _puppet;
    /// <summary>The puppet whose column it shows (null: none). A different puppet starts the column afresh;
    /// the same one moved keeps it.</summary>
    public TrainingPuppet Puppet
    {
        get => _puppet != null && IsInstanceValid(_puppet) && !_puppet.IsQueuedForDeletion() ? _puppet : null;
        set
        {
            TrainingPuppet next = value != null && IsInstanceValid(value) ? value : null;
            if (!ReferenceEquals(next, Puppet)) PuppetTaken.Clear();
            _puppet = next;
            if (_remove != null) _remove.Disabled = Puppet == null;
            _dirty = true;
        }
    }

    public Control TitleBar => _title;
    public Button MinimizeButton => _min;
    public Button PlaceButton => _place;
    public Button RemoveButton => _remove;

    private Panel _frame;
    private Panel _title;
    private Button _min, _place, _remove;
    private Control _body;
    private bool _dragging, _dirty = true;
    private Vector2 _grab;

    // the numbers, by key ("deal.5", "take.dps", "puppet.hp" …): their labels and what each shows now
    private static readonly string[] Keys =
    {
        "deal.5", "deal.10", "deal.dps", "take.5", "take.10", "take.dps", "puppet.5", "puppet.10", "puppet.dps", "puppet.hp",
    };
    private readonly Dictionary<string, Label> _values = new();
    private readonly double[] _shown = new double[Keys.Length];

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly Color DealColor = new("FFB45C"), TakeColor = new("FF7272"), PuppetColor = new("E8CD7A"),
        NameColor = new(0.78f, 0.80f, 0.86f), ValueColor = new(0.97f, 0.97f, 0.99f);

    public override void _EnterTree()
    {
        CueBus.HitLanded += OnHit;
        CueBus.TickLanded += OnTick;
    }

    public override void _ExitTree()
    {
        CueBus.HitLanded -= OnHit;
        CueBus.TickLanded -= OnTick;
        Viewport viewport = GetViewport();
        if (viewport != null) viewport.SizeChanged -= OnViewportResized;
    }

    public override void _Ready()
    {
        if (string.IsNullOrEmpty(Name)) Name = "DamageStats";
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(Width, TitleHeight + BodyHeight);
        Build();
        Position = new Vector2(EdgeMargin, GetViewportRect().Size.Y - BottomClearance - Size.Y);
        MoveTo(Position);
        GetViewport().SizeChanged += OnViewportResized;
        UiCues.Attach(this);
        Refresh();
    }

    public override void _PhysicsProcess(double delta) => Now += delta;

    public override void _Process(double delta) => Refresh();

    // ── what it hears ───────────────────────────────────────────────────────────────

    private void OnHit(HitCue hit)
    {
        if (!(hit.Damage > 0f)) return;
        if (hit.VictimIsPlayer) Taken.Add(Now, hit.Damage);
        else Dealt.Add(Now, hit.Damage);
        if (Puppet != null && ReferenceEquals(hit.Victim, _puppet)) PuppetTaken.Add(Now, hit.Damage);
    }

    private void OnTick(TickCue tick)
    {
        if (!(tick.Damage > 0f)) return;
        if (tick.Side == CombatSide.Player) Taken.Add(Now, tick.Damage);
        else if (tick.Source == HurtSource.Burn) Dealt.Add(Now, tick.Damage);   // the map's ticks on a foe are not yours
        if (Puppet != null && ReferenceEquals(tick.Victim, _puppet)) PuppetTaken.Add(Now, tick.Damage);
    }

    // ── what it shows ───────────────────────────────────────────────────────────────

    /// <summary>The text a number shows now, by key: <c>deal.5</c>, <c>deal.10</c>, <c>deal.dps</c>, the same for
    /// <c>take</c> and <c>puppet</c>, and <c>puppet.hp</c>.</summary>
    public string ValueText(string key) => _values.TryGetValue(key, out Label label) ? label.Text : null;

    /// <summary>Bring every number up to date now (a process frame does it too).</summary>
    public void Refresh()
    {
        if (_values.Count == 0) return;
        ShowNumber(0, Dealt.Last5(Now), false);
        ShowNumber(1, Dealt.Last10(Now), false);
        ShowNumber(2, Dealt.Dps(Now), true);
        ShowNumber(3, Taken.Last5(Now), false);
        ShowNumber(4, Taken.Last10(Now), false);
        ShowNumber(5, Taken.Dps(Now), true);
        TrainingPuppet puppet = Puppet;
        if (puppet == null)
        {
            for (int i = 6; i < Keys.Length; i++) ShowNumber(i, double.NaN, false);
        }
        else
        {
            ShowNumber(6, PuppetTaken.Last5(Now), false);
            ShowNumber(7, PuppetTaken.Last10(Now), false);
            ShowNumber(8, PuppetTaken.Dps(Now), true);
            ShowNumber(9, Math.Ceiling(puppet.CurrentHp), false);
        }
        _dirty = false;
    }

    /// <summary>Write a number's text only when what it shows changes (no string a frame).</summary>
    private void ShowNumber(int index, double value, bool dps)
    {
        double rounded = double.IsNaN(value) ? double.NaN : dps ? Math.Round(value, 1) : Math.Round(value);
        if (!_dirty && (rounded.Equals(_shown[index]))) return;
        _shown[index] = rounded;
        Label label = _values[Keys[index]];
        if (double.IsNaN(rounded)) label.Text = "—";
        else if (index == 9) label.Text = rounded.ToString("#,0", Inv) + " / " + TrainingPuppet.FullHp.ToString("#,0", Inv);
        else label.Text = rounded.ToString(dps ? "#,0.0" : "#,0", Inv);
    }

    // ── moving, folding ─────────────────────────────────────────────────────────────

    /// <summary>Put the window's top-left corner at <paramref name="position"/>, kept on the screen.</summary>
    public void MoveTo(Vector2 position)
    {
        Vector2 view = GetViewportRect().Size;
        float x = Mathf.Clamp(position.X, 0f, Mathf.Max(0f, view.X - Size.X));
        float y = Mathf.Clamp(position.Y, 0f, Mathf.Max(0f, view.Y - Size.Y));
        Position = new Vector2(x, y);
    }

    /// <summary>Fold the window to its title bar, or open it again. The title bar stays where it is (the button
    /// under the pointer), unless the opened window would leave the screen.</summary>
    public void SetMinimized(bool on)
    {
        Minimized = on;
        if (_body != null) _body.Visible = !on;
        Size = new Vector2(Width, on ? TitleHeight : TitleHeight + BodyHeight);
        if (_min != null)
        {
            _min.Text = on ? "+" : "–";
            _min.TooltipText = on ? "Open the window" : "Fold the window to its title bar";
        }
        MoveTo(Position);
    }

    public void ToggleMinimized() => SetMinimized(!Minimized);

    private void OnViewportResized() => MoveTo(Position);

    private void OnTitleInput(InputEvent e)
    {
        // Local to the title bar, which sits at the window's top-left: the pointer in the window's parent is
        // Position + e.Position, whatever transform is above. While the button is down the bar keeps the
        // pointer's events (Godot's mouse focus), off the bar too.
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            _dragging = mb.Pressed;
            _grab = mb.Position;
            _title.AcceptEvent();
        }
        else if (e is InputEventMouseMotion mm && _dragging)
        {
            MoveTo(Position + mm.Position - _grab);
            _title.AcceptEvent();
        }
    }

    public override void _Input(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
        if (!mb.Pressed)
        {
            OwnsPointer = false;
            return;
        }
        Vector2 at = GetCanvasTransform().AffineInverse() * mb.Position;
        OwnsPointer = IsVisibleInTree() && GetGlobalRect().HasPoint(at);
    }

    // ── building ────────────────────────────────────────────────────────────────────

    private void Build()
    {
        _frame = new Panel { Name = "Frame", MouseFilter = MouseFilterEnum.Ignore };
        _frame.SetAnchorsPreset(LayoutPreset.FullRect);
        _frame.AddThemeStyleboxOverride("panel", Box(new Color(0.07f, 0.08f, 0.11f, 0.88f), 6, new Color(1f, 1f, 1f, 0.16f)));
        AddChild(_frame);

        _title = new Panel
        {
            Name = "TitleBar", Position = Vector2.Zero, Size = new Vector2(Width, TitleHeight),
            MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.Move,
            TooltipText = "Statistics of this Playtest. Drag the bar to move the window; – folds it to the bar.",
        };
        StyleBoxFlat titleStyle = Box(new Color(0.15f, 0.17f, 0.23f, 0.96f), 6, new Color(0f, 0f, 0f, 0f));
        titleStyle.CornerRadiusBottomLeft = 0;
        titleStyle.CornerRadiusBottomRight = 0;
        _title.AddThemeStyleboxOverride("panel", titleStyle);
        _title.GuiInput += OnTitleInput;
        AddChild(_title);
        var titleText = new Label { Text = "Statistics", Position = new Vector2(10f, 3f), MouseFilter = MouseFilterEnum.Ignore };
        titleText.AddThemeFontSizeOverride("font_size", 14);
        titleText.AddThemeColorOverride("font_color", ValueColor);
        _title.AddChild(titleText);

        _min = new Button
        {
            Name = "Minimize", Text = "–", Position = new Vector2(Width - 26f, 3f), Size = new Vector2(22f, 20f),
            FocusMode = FocusModeEnum.None, TooltipText = "Fold the window to its title bar",
        };
        _min.AddThemeFontSizeOverride("font_size", 13);
        StyleButton(_min);
        _min.Pressed += ToggleMinimized;
        _title.AddChild(_min);

        _body = new Control
        {
            Name = "Body", Position = new Vector2(0f, TitleHeight), Size = new Vector2(Width, BodyHeight),
            ClipContents = true, MouseFilter = MouseFilterEnum.Pass,
        };
        AddChild(_body);
        _body.AddChild(new ColorRect
        {
            Name = "Divider", Color = new Color(1f, 1f, 1f, 0.12f), MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(Width * 0.5f, 8f), Size = new Vector2(1f, BodyHeight - 16f),
        });

        float columnW = Width * 0.5f - 20f;
        VBoxContainer left = Column("You", new Vector2(10f, 6f), columnW);
        Header(left, "You deal", DealColor,
            "Every hit you land on the other side (a foe, a boss, an obstacle, the puppet), and the burns you lay on it.");
        Row(left, "in 5 s", "deal.5", "The damage you dealt in the last 5 seconds.");
        Row(left, "in 10 s", "deal.10", "The damage you dealt in the last 10 seconds.");
        Row(left, "DPS", "deal.dps", DpsTooltip);
        left.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 6f), MouseFilter = MouseFilterEnum.Ignore });
        Header(left, "You take", TakeColor,
            "Every hit, hazard tick and status tick your fighter takes. It clears once 10 s pass without damage.\n" +
            "In the Playtest your HP never falls below 1, and a fall out of the map puts you back at the spawn.");
        Row(left, "in 5 s", "take.5", "The damage you took in the last 5 seconds.");
        Row(left, "in 10 s", "take.10", "The damage you took in the last 10 seconds.");
        Row(left, "DPS", "take.dps", DpsTooltip);

        VBoxContainer right = Column("Puppet", new Vector2(Width * 0.5f + 10f, 6f), columnW);
        _place = ActionButton(right, "Place puppet here",
            "Put the training puppet where your fighter stands. Press again to move it there.");
        _place.Pressed += () => PlacePuppetPressed?.Invoke();
        _remove = ActionButton(right, "Remove puppet", "Take the puppet away.");
        _remove.Pressed += () => RemovePuppetPressed?.Invoke();
        _remove.Disabled = Puppet == null;
        right.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 2f), MouseFilter = MouseFilterEnum.Ignore });
        Header(right, "Puppet takes", PuppetColor,
            "What the puppet took: your hits and your burns on it. It never dies, and it is back to full HP once 10 s pass without damage.");
        Row(right, "in 5 s", "puppet.5", "The damage the puppet took in the last 5 seconds.");
        Row(right, "in 10 s", "puppet.10", "The damage the puppet took in the last 10 seconds.");
        Row(right, "DPS", "puppet.dps", DpsTooltip);
        Row(right, "HP", "puppet.hp", "The puppet's HP. It never falls below 1.");
    }

    private VBoxContainer Column(string name, Vector2 at, float width)
    {
        var column = new VBoxContainer
        {
            Name = name, Position = at, Size = new Vector2(width, BodyHeight - 12f), MouseFilter = MouseFilterEnum.Ignore,
        };
        column.AddThemeConstantOverride("separation", 1);
        _body.AddChild(column);
        return column;
    }

    private static void Header(VBoxContainer column, string text, Color color, string tooltip)
    {
        var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Pass, TooltipText = tooltip };
        label.AddThemeFontSizeOverride("font_size", 14);
        label.AddThemeColorOverride("font_color", color);
        column.AddChild(label);
    }

    private void Row(VBoxContainer column, string name, string key, string tooltip)
    {
        var row = new HBoxContainer { Name = key, MouseFilter = MouseFilterEnum.Pass, TooltipText = tooltip };
        var title = new Label { Text = name, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 13);
        title.AddThemeColorOverride("font_color", NameColor);
        var value = new Label
        {
            Text = "0", MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        value.AddThemeFontSizeOverride("font_size", 13);
        value.AddThemeColorOverride("font_color", ValueColor);
        row.AddChild(title);
        row.AddChild(value);
        column.AddChild(row);
        _values[key] = value;
    }

    private static Button ActionButton(VBoxContainer column, string text, string tooltip)
    {
        var button = new Button
        {
            Text = text, TooltipText = tooltip, FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(0f, 24f), SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        button.AddThemeFontSizeOverride("font_size", 13);
        StyleButton(button);
        column.AddChild(button);
        return button;
    }

    /// <summary>A button that reads as one on the dark panel: a lighter plate, brighter under the pointer,
    /// darker pressed, dim when it cannot be pressed.</summary>
    private static void StyleButton(Button button)
    {
        var border = new Color(1f, 1f, 1f, 0.22f);
        button.AddThemeStyleboxOverride("normal", Box(new Color(0.24f, 0.27f, 0.35f, 0.95f), 4, border));
        button.AddThemeStyleboxOverride("hover", Box(new Color(0.32f, 0.36f, 0.47f, 0.95f), 4, border));
        button.AddThemeStyleboxOverride("pressed", Box(new Color(0.17f, 0.19f, 0.25f, 0.95f), 4, border));
        button.AddThemeStyleboxOverride("disabled", Box(new Color(0.15f, 0.16f, 0.20f, 0.80f), 4, new Color(1f, 1f, 1f, 0.08f)));
        button.AddThemeColorOverride("font_color", ValueColor);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_pressed_color", NameColor);
        button.AddThemeColorOverride("font_disabled_color", new Color(0.55f, 0.57f, 0.62f));
    }

    private static StyleBoxFlat Box(Color fill, int corner, Color border)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border };
        box.SetCornerRadiusAll(corner);
        box.SetBorderWidthAll(border.A > 0f ? 1 : 0);
        return box;
    }
}
