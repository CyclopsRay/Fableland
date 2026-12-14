using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Fableland.Data;
using Fableland.Run;
using Fableland.UI;

namespace Fableland.Shelter;

/// <summary>
/// The campfire's window (NODES.gdd §5.5). The owner, 2026-12-14: "when you use the campfire you
/// automatically gain 3 fire spirits, and in the open window you need to allocate them to the team. It
/// must be allocated right now or those spirits will be gone" — and, on seeing the first window: "we can
/// further simplify the window, each protagonist is a button and when the cursor move over it and click,
/// the spirit is used up. You wouldn't think that the player needs to overthink in healing which
/// protagonist and even regret, right?"
///
/// So: the spirits stand above; under them <b>each fighter of the active team is one button</b> — its face,
/// its name, its HP and a bar. The cursor over a fighter lights it; a click gives it one spirit, there and
/// then: the spirit is spent, the fighter's HP rises on its card, and that cannot be taken back. There is
/// no Give, no Take back, no Done and nothing to confirm. What the next spirit would do to a fighter is on
/// its card without reading (a pale stretch of its bar: the healing, and past the bar's end the max HP it
/// would add) and in one light line under it. When the last spirit is given the window closes by itself.
/// Leaving sooner is one small button that says its price on its face — "Leave the fire: 2 spirits will be
/// gone" — and asks nothing more. What the window is for is its question mark's to say
/// (<see cref="HelpMark"/>): there is no paragraph.
///
/// A click is final in the window at once; the run's own record is written when the window closes, by
/// whoever opened it (<c>ShelterController</c>: the spirits, the Blessing spent and the day ended in one
/// breath at a hub; at an Eidolon Shelter after the crossing's save, which must hold neither the healing
/// nor a Blessing unspent beside it). Nothing is saved while the window is open: a game closed there wakes
/// before the fire was used. Every number is the story's (<see cref="RunState.BlessingRules"/>), and every
/// amount on a card is <see cref="RunState.FireSpiritOutcome"/>, so the window cannot show what the run
/// does not do. Buttons are named (<c>Fighter{slot}</c>, <c>Leave</c>, and the title's <c>Help</c>) so a
/// check can press them. TODO(art): the spirit, the cards.
/// </summary>
public partial class FireSpiritPanel : PanelContainer
{
    /// <summary>How long the window stays once its last spirit is given: long enough to see it land.</summary>
    private const float CloseAfterSeconds = 0.7f;

    /// <summary>A fighter's button shows a small spirit for each it has taken, up to this many; past it,
    /// one spirit and their number ("×5"): a story may give six, and all six may go to one fighter.</summary>
    private const int MarksOnAButton = 3;

    private ShelterVisit _visit;
    private Action<IReadOnlyDictionary<string, int>> _onDone;
    private string[] _team = Array.Empty<string>();
    private int[] _given = Array.Empty<int>();

    private HBoxContainer _hand, _cards;
    private Button _leave;
    private HelpMark _help;
    private readonly List<Card> _cardViews = new();

    /// <summary>One fighter's button: what must change when a spirit lands on it.</summary>
    private sealed class Card
    {
        public Button Button;
        public TextureRect Face;
        public Label Hp, Next, Count;
        public SpiritHpBar Bar;
        public HBoxContainer Spirits;
    }

    /// <summary>How many spirits the fire gave.</summary>
    public int Spirits { get; private set; }

    /// <summary>How many are still to give.</summary>
    public int InHand
    {
        get
        {
            int given = 0;
            foreach (int n in _given) given += n;
            return Spirits - given;
        }
    }

    /// <summary>The team the spirits may go to, in its order.</summary>
    public IReadOnlyList<string> Team => _team;

    /// <summary>How many spirits a team slot has been given.</summary>
    public int GivenTo(int slot) => slot >= 0 && slot < _given.Length ? _given[slot] : 0;

    /// <summary>True from the last spirit's landing until the window closes by itself.</summary>
    public bool Closing { get; private set; }

    /// <summary>True once the window has handed over how its spirits went: it does nothing more.</summary>
    public bool Finished { get; private set; }

    /// <summary>What the Leave button says: its price (read-only, for checks). "" once there is nothing to leave.</summary>
    public string LeaveText => _leave is { Visible: true } ? _leave.Text : "";

    /// <summary>What a slot's card says of its fighter's HP, and of what the next spirit would do to it.</summary>
    public string HpShown(int slot) => slot >= 0 && slot < _cardViews.Count ? _cardViews[slot].Hp.Text : "";
    public string NextShown(int slot) => slot >= 0 && slot < _cardViews.Count ? _cardViews[slot].Next.Text : "";

    /// <summary>A fighter's button, or null.</summary>
    public Button FighterButton(int slot) => slot >= 0 && slot < _cardViews.Count ? _cardViews[slot].Button : null;

    /// <summary>The row the spirits stand in, and the row of the team's buttons under it.</summary>
    public Control HandRow => _hand;
    public Control TeamRow => _cards;

    /// <summary>The window's question mark: what the fire gives and what a spirit does.</summary>
    public HelpMark Help => _help;

    /// <summary>The window for this visit, ready for <c>ShelterController.ShowPanel</c>.
    /// <paramref name="onDone"/> gets how the spirits went (fighter id → spirits), once, when it closes.</summary>
    public static FireSpiritPanel Create(ShelterVisit visit, Action<IReadOnlyDictionary<string, int>> onDone)
    {
        var panel = new FireSpiritPanel { Name = "FireSpiritPanel", _visit = visit, _onDone = onDone };
        panel.Build();
        return panel;
    }

    private RunState Run => _visit?.Run;

    private void Build()
    {
        RunState run = Run;
        BlessingNumbers rules = _visit.Blessing;
        Spirits = Math.Max(0, rules.FireSpirits);
        _team = run?.Graph != null ? run.CaptureBattleTeam().MemberIds : Array.Empty<string>();
        _given = new int[_team.Length];

        ShelterPanels.Frame(this, 760f);
        // The room's prompt is put away while a station's own screen is up: this one may start where it stood.
        OffsetTop = 104f;
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 10);
        AddChild(layout);

        // The title and its question mark, and nothing else said.
        HBoxContainer title = ShelterPanels.TitleRow("FIRE SPIRITS", Explanation(rules));
        _help = ShelterPanels.HelpOf(title);
        layout.AddChild(title);

        // The spirits still to give, standing in a row: the row is the count.
        _hand = new HBoxContainer { Name = "Hand", Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(0f, 64f), MouseFilter = MouseFilterEnum.Ignore };
        _hand.AddThemeConstantOverride("separation", 6);
        for (int i = 0; i < Spirits; i++)
            _hand.AddChild(new FireSpiritIcon { Name = $"Spirit{i}", CustomMinimumSize = new Vector2(52f, 64f), Phase = i * 1.7f });
        layout.AddChild(_hand);

        // The team, listed below: each fighter is a button.
        _cards = new HBoxContainer { Name = "Team", Alignment = BoxContainer.AlignmentMode.Center };
        _cards.AddThemeConstantOverride("separation", 14);
        for (int slot = 0; slot < _team.Length; slot++) _cards.AddChild(BuildCard(slot));
        layout.AddChild(_cards);
        if (_team.Length == 0) layout.AddChild(ShelterPanels.Line("There is no team to give them to."));

        // The way out before the last spirit is given: small, to one side, its price on its face.
        var foot = new HBoxContainer { Name = "Foot", Alignment = BoxContainer.AlignmentMode.End };
        _leave = ShelterPanels.Outlined(ShelterPanels.Button("Leave", ""));
        _leave.CustomMinimumSize = new Vector2(0f, 30f);
        _leave.AddThemeFontSizeOverride("font_size", 14);
        _leave.AddThemeColorOverride("font_color", new Color(0.72f, 0.74f, 0.84f));
        _leave.Pressed += Leave;
        foot.AddChild(_leave);
        layout.AddChild(foot);
        ShowAll();
    }

    /// <summary>What the window's question mark says, from the story's numbers.</summary>
    public static string Explanation(BlessingNumbers rules)
    {
        bool one = rules.FireSpirits == 1;
        string spirits = one ? "one fire spirit" : $"{Count(rules.FireSpirits)} fire spirits";
        string give = one ? "Click a fighter to give it the spirit: it heals" : "Click a fighter to give it one: a spirit heals";
        string past = rules.FireSpiritExcessPerMaxHp > 0f
            ? $" Healing past full is not lost: {Fraction(rules.FireSpiritExcessPerMaxHp)} of it becomes max HP, for the rest of the run."
            : "";
        return $"The fire gives you {spirits}. {give} {ShelterStations.Percent(rules.FireSpiritHealShare)} of that fighter's own max HP, at once.{past} "
               + "A spirit you do not give is gone when you leave the fire.";
    }

    /// <summary>What the Leave button says with that many spirits still to give: what leaving costs.</summary>
    public static string LeaveLine(int inHand) =>
        inHand <= 0 ? "Leave the fire"
        : inHand == 1 ? "Leave the fire: 1 spirit will be gone"
        : $"Leave the fire: {inHand.ToString(CultureInfo.InvariantCulture)} spirits will be gone";

    private static string Count(int n) => n switch
    {
        1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six",
        _ => n.ToString(CultureInfo.InvariantCulture),
    };

    private static string Fraction(float per) =>
        Mathf.IsEqualApprox(per, 1f) ? "all" : Mathf.IsEqualApprox(per, 2f) ? "half" : Mathf.IsEqualApprox(per, 3f) ? "a third"
        : Mathf.IsEqualApprox(per, 4f) ? "a quarter" : $"one part in {per.ToString("0.##", CultureInfo.InvariantCulture)}";

    private static string Hp(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private Control BuildCard(int slot)
    {
        string id = _team[slot];
        var card = new Card();
        // Three buttons fill the window; a bigger team (a wonder item may field one, NODES §3.1) gets narrower ones.
        float width = _team.Length <= 3 ? 216f : Mathf.Max(150f, (716f - 14f * (_team.Length - 1)) / _team.Length);
        card.Button = new Button
        {
            Name = $"Fighter{slot}",
            CustomMinimumSize = new Vector2(width, 152f),
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        card.Button.AddThemeStyleboxOverride("normal", CardStyle(new Color(0.10f, 0.11f, 0.17f), new Color(0.36f, 0.38f, 0.50f), 2));
        card.Button.AddThemeStyleboxOverride("hover", CardStyle(new Color(0.22f, 0.16f, 0.10f), new Color(1f, 0.80f, 0.42f), 3));
        card.Button.AddThemeStyleboxOverride("pressed", CardStyle(new Color(0.30f, 0.20f, 0.10f), new Color(1f, 0.90f, 0.60f), 3));
        card.Button.AddThemeStyleboxOverride("disabled", CardStyle(new Color(0.10f, 0.11f, 0.17f), new Color(0.30f, 0.31f, 0.40f), 2));
        card.Button.Pressed += () => Give(slot);
        // Under the cursor a fighter's bar shows brighter what the click will do.
        card.Button.MouseEntered += () => card.Bar.Lit = !card.Button.Disabled;
        card.Button.MouseExited += () => card.Bar.Lit = false;

        // What the button shows lies on it and takes no mouse: the button is the one thing to point at.
        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" }) margin.AddThemeConstantOverride(side, 12);
        card.Button.AddChild(margin);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 6);
        margin.AddChild(column);

        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", 10);
        card.Face = new TextureRect
        {
            CustomMinimumSize = new Vector2(56f, 56f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        Mugshots.Smooth(card.Face);     // a face is painted at 256 px
        head.AddChild(card.Face);
        var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        words.AddThemeConstantOverride("separation", 0);
        Label name = ShelterPanels.Line(id, 16);
        name.AutowrapMode = TextServer.AutowrapMode.Off;
        name.ClipText = true;
        words.AddChild(name);
        card.Hp = ShelterPanels.Line("", 14);
        card.Hp.AutowrapMode = TextServer.AutowrapMode.Off;
        words.AddChild(card.Hp);
        head.AddChild(words);
        column.AddChild(head);

        card.Bar = new SpiritHpBar { Name = "Bar", CustomMinimumSize = new Vector2(0f, 14f) };
        column.AddChild(card.Bar);

        // The spirits it has taken, and beside them, lightly, what the next would do.
        var foot = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0f, 34f) };
        foot.AddThemeConstantOverride("separation", 4);
        card.Spirits = new HBoxContainer { Name = "Given", MouseFilter = MouseFilterEnum.Ignore };
        card.Spirits.AddThemeConstantOverride("separation", 0);
        foot.AddChild(card.Spirits);
        card.Count = ShelterPanels.Line("", 14);
        card.Count.Name = "Count";
        card.Count.AutowrapMode = TextServer.AutowrapMode.Off;
        card.Count.VerticalAlignment = VerticalAlignment.Center;
        card.Count.AddThemeColorOverride("font_color", new Color(1f, 0.86f, 0.50f));
        card.Count.Visible = false;
        foot.AddChild(card.Count);
        card.Next = ShelterPanels.Line("", 13);
        card.Next.Name = "Next";
        card.Next.AutowrapMode = TextServer.AutowrapMode.Off;
        card.Next.ClipText = true;      // the line gives way before anything leaves the button
        card.Next.HorizontalAlignment = HorizontalAlignment.Right;
        card.Next.VerticalAlignment = VerticalAlignment.Center;
        card.Next.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        card.Next.AddThemeColorOverride("font_color", new Color(0.66f, 0.69f, 0.80f));
        foot.AddChild(card.Next);
        column.AddChild(foot);

        _cardViews.Add(card);
        return card.Button;
    }

    /// <summary>What the spirits a slot has been given do to its fighter (<paramref name="more"/>: and that
    /// many besides). Changes nothing.</summary>
    public FireSpiritOutcome Outcome(int slot, int more = 0)
    {
        RunState run = Run;
        ProtagonistState fighter = slot >= 0 && slot < _team.Length ? run?.FindProtagonist(_team[slot]) : null;
        return fighter == null ? default : run.FireSpiritOutcome(fighter, _given[slot] + Math.Max(0, more));
    }

    /// <summary>
    /// A click on a fighter: one spirit is its, at once, for good. False (and nothing given) with none left
    /// to give or once the window is done with. The last spirit closes the window by itself.
    /// </summary>
    public bool Give(int slot)
    {
        if (Finished || slot < 0 || slot >= _given.Length || InHand <= 0) return false;
        _given[slot]++;
        ShowAll();
        Card card = _cardViews[slot];
        Pop(card.Spirits.GetChildCount() > 0 ? card.Spirits.GetChild<Control>(card.Spirits.GetChildCount() - 1) : null);
        if (InHand > 0) return true;

        // The last one: nothing is left to choose, so nothing is left to press. A beat to see it land.
        Closing = true;
        if (IsInsideTree()) GetTree().CreateTimer(CloseAfterSeconds).Timeout += Finish;
        else Finish();
        return true;
    }

    /// <summary>The Leave button: the window closes, and the spirits not given are gone. Its face said so.</summary>
    public void Leave()
    {
        if (Finished || Closing) return;
        Finish();
    }

    private void Finish()
    {
        // (The closing beat's timer may outlive a window that was put away with its room.)
        if (Finished || !IsInstanceValid(this)) return;
        Finished = true;
        var gifts = new Dictionary<string, int>();
        for (int slot = 0; slot < _team.Length; slot++)
            if (_given[slot] > 0) gifts[_team[slot]] = _given[slot];
        ShowAll();
        _onDone?.Invoke(gifts);
    }

    /// <summary>What a spirit does to a fighter, in HP, as a card says it: the HP it gains, and the max HP
    /// where it heals past full.</summary>
    private static string Told(FireSpiritOutcome before, FireSpiritOutcome after, float baseHp)
    {
        float healed = FireSpiritOutcome.AsHp(after.HpAfter - before.HpAfter, baseHp);
        float grown = FireSpiritOutcome.AsHp(after.MaxAfter - before.MaxAfter, baseHp);
        return grown > 0.04f ? $"+{Hp(healed)} HP · +{Hp(grown)} max" : $"+{Hp(healed)} HP";
    }

    private void ShowAll()
    {
        int inHand = InHand;
        for (int i = 0; i < _hand.GetChildCount(); i++)
            if (_hand.GetChild(i) is FireSpiritIcon spirit) spirit.Gone = i >= inHand;

        bool open = !Finished && inHand > 0;
        for (int slot = 0; slot < _cardViews.Count; slot++)
        {
            Card card = _cardViews[slot];
            string id = _team[slot];
            float baseHp = CharacterTable.BaseHpOf(id);
            FireSpiritOutcome now = Outcome(slot), next = Outcome(slot, 1);
            card.Hp.Text = $"HP {Hp(FireSpiritOutcome.AsHp(now.HpAfter, baseHp))} / {Hp(FireSpiritOutcome.AsHp(now.MaxAfter, baseHp))}";
            card.Hp.AddThemeColorOverride("font_color", _given[slot] > 0 ? new Color(1f, 0.86f, 0.50f) : new Color(0.86f, 0.87f, 0.92f));
            // What the next spirit would do, lightly: on the bar, and in one short line. Nothing once none is left.
            card.Bar.Now = now;
            card.Bar.Next = open ? next : now;
            card.Next.Text = open ? Told(now, next, baseHp) : "";

            // Its face, for the HP it has now: a hurt fighter's brightens as the spirits come.
            (string path, Color tint) = Mugshots.Portrait(id, MugshotTable.BandOf(now.HpAfter, now.MaxAfter));
            card.Face.Texture = Mugshots.Load(path);
            card.Face.Modulate = tint;

            // The spirits it has taken: a small one each, or one and their number past three.
            int marks = _given[slot] <= MarksOnAButton ? _given[slot] : 1;
            while (card.Spirits.GetChildCount() > marks)
            {
                Node last = card.Spirits.GetChild(card.Spirits.GetChildCount() - 1);
                card.Spirits.RemoveChild(last);
                last.QueueFree();
            }
            while (card.Spirits.GetChildCount() < marks)
                card.Spirits.AddChild(new FireSpiritIcon { CustomMinimumSize = new Vector2(26f, 32f), Phase = slot * 2.3f + card.Spirits.GetChildCount() * 1.1f });
            card.Count.Text = _given[slot] > MarksOnAButton ? $"×{_given[slot].ToString(CultureInfo.InvariantCulture)}" : "";
            card.Count.Visible = _given[slot] > MarksOnAButton;

            card.Button.Disabled = !open;
            if (!open) card.Bar.Lit = false;
            card.Button.MouseDefaultCursorShape = open ? CursorShape.PointingHand : CursorShape.Arrow;
        }
        _leave.Text = LeaveLine(inHand);
        _leave.Visible = open;
    }

    private static StyleBoxFlat CardStyle(Color fill, Color border, int edge) => new()
    {
        BgColor = fill,
        BorderColor = border,
        BorderWidthLeft = edge, BorderWidthRight = edge, BorderWidthTop = edge, BorderWidthBottom = edge,
        CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
    };

    /// <summary>A spirit arriving on a card: it lands a little big and settles.</summary>
    private void Pop(Control spirit)
    {
        if (spirit == null || !IsInsideTree()) return;
        spirit.PivotOffset = spirit.CustomMinimumSize / 2f;
        spirit.Scale = new Vector2(1.7f, 1.7f);
        CreateTween().TweenProperty(spirit, "scale", Vector2.One, 0.22f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }
}

/// <summary>
/// A fire spirit, drawn in code: a small flame with eyes, swaying and blinking. In the hand it stands
/// tall; <see cref="Gone"/> leaves only the place where it stood (it has been given, and its place in the
/// row stays so the others do not shuffle). TODO(art).
/// </summary>
public partial class FireSpiritIcon : Control
{
    /// <summary>Where it is in its sway, so neighbours do not move as one.</summary>
    public float Phase;

    private bool _gone;
    private float _time;

    /// <summary>Given away: only a faint ring is left where it stood.</summary>
    public bool Gone
    {
        get => _gone;
        set
        {
            if (_gone == value) return;
            _gone = value;
            QueueRedraw();
        }
    }

    public FireSpiritIcon() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Process(double delta)
    {
        if (_gone) return;
        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float size = Mathf.Min(Size.X, Size.Y * 0.84f);
        var foot = new Vector2(Size.X / 2f, Size.Y * 0.92f);
        if (_gone)
        {
            DrawArc(foot - new Vector2(0f, size * 0.34f), size * 0.30f, 0f, Mathf.Tau, 20, new Color(1f, 0.74f, 0.36f, 0.22f), 1.5f);
            return;
        }
        float t = _time * 3.1f + Phase;
        float sway = Mathf.Sin(t * 1.3f) * size * 0.07f;
        Vector2 heart = foot + new Vector2(0f, -size * 0.34f + Mathf.Sin(t * 0.8f) * size * 0.035f);

        DrawCircle(heart, size * 0.50f, new Color(1f, 0.55f, 0.15f, 0.15f));                                  // its glow
        DrawFlame(heart, size * 0.33f, size * 0.66f, sway, new Color(0.96f, 0.42f, 0.12f));                     // the flame
        DrawFlame(heart + new Vector2(0f, size * 0.05f), size * 0.24f, size * 0.42f, sway * 0.7f, new Color(1f, 0.74f, 0.22f));
        DrawFlame(heart + new Vector2(0f, size * 0.10f), size * 0.13f, size * 0.20f, sway * 0.4f, new Color(1f, 0.95f, 0.72f));

        // Its eyes: two dark dots that blink now and then.
        bool blink = Mathf.PosMod(_time + Phase * 0.61f, 3.3f) < 0.13f;
        Color eye = new(0.24f, 0.10f, 0.05f);
        foreach (float side in new[] { -1f, 1f })
        {
            Vector2 at = heart + new Vector2(side * size * 0.12f, size * 0.02f);
            if (blink) DrawLine(at - new Vector2(size * 0.05f, 0f), at + new Vector2(size * 0.05f, 0f), eye, Mathf.Max(1.5f, size * 0.03f));
            else DrawCircle(at, Mathf.Max(1.5f, size * 0.048f), eye);
        }
    }

    /// <summary>A flame: a ball drawn up into a tip that leans with the sway.</summary>
    private void DrawFlame(Vector2 heart, float radius, float tip, float sway, Color colour)
    {
        const int steps = 22;
        var points = new Vector2[steps];
        for (int i = 0; i < steps; i++)
        {
            float angle = Mathf.Tau * i / steps;
            float x = Mathf.Cos(angle) * radius, y = Mathf.Sin(angle) * radius;
            if (y < 0f)
            {
                float up = -Mathf.Sin(angle);                  // 0 at its sides, 1 at its top
                y = -up * Mathf.Lerp(radius, tip, up * up);
                x = x * (1f - 0.6f * up * up) + sway * up * up;
            }
            points[i] = heart + new Vector2(x, y);
        }
        DrawColoredPolygon(points, colour);
    }
}

/// <summary>
/// A fighter's HP on its button in the fire's window: what it has (<see cref="Now"/>), and, pale, what
/// the next spirit would add (<see cref="Next"/>): the healing up to the bar's end, and past the end — a
/// tick marks it — the max HP that would grow. Under the cursor (<see cref="Lit"/>) the pale stretch is
/// brighter: it is what the click does.
/// </summary>
public partial class SpiritHpBar : Control
{
    private FireSpiritOutcome _now, _next;
    private bool _lit;

    /// <summary>The fighter as the spirits it has taken leave it.</summary>
    public FireSpiritOutcome Now
    {
        get => _now;
        set
        {
            _now = value;
            QueueRedraw();
        }
    }

    /// <summary>The fighter as one spirit more would leave it; the same as <see cref="Now"/> when none is left.</summary>
    public FireSpiritOutcome Next
    {
        get => _next;
        set
        {
            _next = value;
            QueueRedraw();
        }
    }

    /// <summary>The cursor is over this fighter.</summary>
    public bool Lit
    {
        get => _lit;
        set
        {
            if (_lit == value) return;
            _lit = value;
            QueueRedraw();
        }
    }

    public SpiritHpBar() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        DrawRect(all, new Color(0.05f, 0.05f, 0.08f));
        // The bar's whole length is the max HP the next spirit would leave: the room it grows into is on it.
        float whole = Mathf.Max(_next.MaxAfter, _now.MaxAfter);
        if (whole <= 0f) return;
        float At(float points) => Mathf.Clamp(points / whole, 0f, 1f) * Size.X;

        float has = At(_now.HpAfter), full = At(_now.MaxAfter), would = At(_next.HpAfter);
        float share = _now.MaxAfter > 0f ? _now.HpAfter / _now.MaxAfter : 0f;
        Color own = share <= MugshotTable.LowAbove ? new Color(0.86f, 0.30f, 0.26f)
            : share <= MugshotTable.MidAbove ? new Color(0.90f, 0.68f, 0.26f) : new Color(0.44f, 0.78f, 0.40f);
        DrawRect(new Rect2(0f, 0f, has, Size.Y), own);
        float strength = _lit ? 0.85f : 0.38f;
        if (would > has) DrawRect(new Rect2(has, 0f, Mathf.Min(would, full) - has, Size.Y), new Color(1f, 0.72f, 0.32f, strength));   // the healing
        if (would > full)
        {
            DrawRect(new Rect2(full, 0f, would - full, Size.Y), new Color(1f, 0.92f, 0.56f, strength));                        // the max HP it would add
            DrawLine(new Vector2(full, 0f), new Vector2(full, Size.Y), new Color(0.88f, 0.80f, 0.55f), 2f);
        }
        DrawRect(all, new Color(0.78f, 0.68f, 0.39f), false, 1f);
    }
}
