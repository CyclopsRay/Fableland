using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Fableland.Data;
using Fableland.Run;
using Fableland.UI;

namespace Fableland.Shelter;

/// <summary>
/// The campfire's window (NODES.gdd §5.5; the owner, 2026-12-14: "when you use the campfire you
/// automatically gain 3 fire spirits, and in the open window you need to allocate them to the team. It
/// must be allocated right now or those spirits will be gone"). The spirits are above, in the player's
/// hand; the active team is listed below, each fighter with its face, its HP and a bar. <b>Give a
/// spirit</b> on a fighter's card hands it one; <b>Take back</b> returns one to the hand, until the
/// window is done with. Each card shows what its spirits will do before they do it: the HP healed and,
/// where they heal past full, the max HP that becomes of it.
///
/// Nothing is given until <b>Done</b>: the window then hands the split to whoever opened it (the
/// shelter's screen gives the spirits, spends the Blessing and ends the day). With spirits still in
/// hand, Done first says that they will be gone, and asks; only "Let them go" closes the window then.
/// There is no other way out of it: the fire has been used.
///
/// Every number is the story's (<see cref="RunState.BlessingRules"/>), and every amount on a card is
/// <see cref="RunState.FireSpiritOutcome"/>, so the window cannot promise what the run does not do.
/// Buttons are named (<c>Give{slot}</c>, <c>TakeBack{slot}</c>, <c>Done</c>, <c>Stay</c>, <c>LetGo</c>)
/// so a check can press them. TODO(art): the spirit, the cards.
/// </summary>
public partial class FireSpiritPanel : PanelContainer
{
    private ShelterVisit _visit;
    private Action<IReadOnlyDictionary<string, int>> _onDone;
    private string[] _team = Array.Empty<string>();
    private int[] _given = Array.Empty<int>();

    private HBoxContainer _hand;
    private Label _handLine, _lead, _news, _warning;
    private HBoxContainer _cards, _askRow;
    private Button _done;
    private readonly List<Card> _cardViews = new();

    /// <summary>One fighter's card: what must change when a spirit comes or goes.</summary>
    private sealed class Card
    {
        public PanelContainer Frame;
        public TextureRect Face;
        public Label Hp, Result;
        public SpiritHpBar Bar;
        public HBoxContainer Spirits;
        public Button Give, TakeBack;
    }

    /// <summary>How many spirits the fire gave.</summary>
    public int Spirits { get; private set; }

    /// <summary>How many are still in the player's hand.</summary>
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

    /// <summary>How many spirits a team slot has been given so far.</summary>
    public int GivenTo(int slot) => slot >= 0 && slot < _given.Length ? _given[slot] : 0;

    /// <summary>True while the window is saying that the spirits in hand will be gone, and asking.</summary>
    public bool AskingToLeave => _askRow?.Visible ?? false;

    /// <summary>True once the window has handed its split over: it does nothing more.</summary>
    public bool Finished { get; private set; }

    public string LeadText => _lead?.Text ?? "";
    public string NewsText => _news?.Text ?? "";
    public string WarningText => _warning?.Text ?? "";
    public string HandText => _handLine?.Text ?? "";

    /// <summary>What a slot's card says its spirits will do (read-only, for checks).</summary>
    public string ResultShown(int slot) => slot >= 0 && slot < _cardViews.Count ? _cardViews[slot].Result.Text : "";
    public string HpShown(int slot) => slot >= 0 && slot < _cardViews.Count ? _cardViews[slot].Hp.Text : "";

    /// <summary>The row the spirits in hand stand in, and the row of the team's cards under it.</summary>
    public Control HandRow => _hand;
    public Control TeamRow => _cards;

    /// <summary>The window for this visit, ready for <c>ShelterController.ShowPanel</c>.
    /// <paramref name="onDone"/> gets the split (fighter id → spirits), once.</summary>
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
        // The room's prompt is put away while a station's own screen is up, so this one may start where
        // the prompt stood: it is the tallest of them.
        OffsetTop = 92f;
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 9);
        AddChild(layout);
        layout.AddChild(ShelterPanels.Title("FIRE SPIRITS"));
        _lead = ShelterPanels.Line(LeadLine(rules));
        layout.AddChild(_lead);

        // The spirits in hand.
        var handRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        handRow.AddThemeConstantOverride("separation", 14);
        _hand = new HBoxContainer { Name = "Hand", Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(0f, 64f) };
        _hand.AddThemeConstantOverride("separation", 6);
        for (int i = 0; i < Spirits; i++)
            _hand.AddChild(new FireSpiritIcon { Name = $"Spirit{i}", CustomMinimumSize = new Vector2(52f, 64f), Phase = i * 1.7f });
        handRow.AddChild(_hand);
        _handLine = ShelterPanels.Line("", 16);
        _handLine.AutowrapMode = TextServer.AutowrapMode.Off;
        _handLine.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _handLine.AddThemeColorOverride("font_color", new Color(1f, 0.84f, 0.50f));
        handRow.AddChild(_handLine);
        layout.AddChild(handRow);

        // The team, listed below.
        _cards = new HBoxContainer { Name = "Team", Alignment = BoxContainer.AlignmentMode.Center };
        _cards.AddThemeConstantOverride("separation", 14);
        for (int slot = 0; slot < _team.Length; slot++) _cards.AddChild(BuildCard(slot));
        layout.AddChild(_cards);
        if (_team.Length == 0) layout.AddChild(ShelterPanels.Line("There is no team to give them to."));

        _news = ShelterPanels.Line("");
        _news.AddThemeColorOverride("font_color", new Color(0.95f, 0.85f, 0.55f));
        layout.AddChild(_news);

        // Leaving with spirits in hand: the window says so first.
        _warning = ShelterPanels.Line("", 16);
        _warning.AddThemeColorOverride("font_color", new Color(1f, 0.62f, 0.42f));
        _warning.Visible = false;
        layout.AddChild(_warning);
        _askRow = new HBoxContainer { Name = "Ask", Alignment = BoxContainer.AlignmentMode.Center, Visible = false };
        _askRow.AddThemeConstantOverride("separation", 12);
        Button stay = ShelterPanels.Button("Stay", "Stay by the fire");
        stay.CustomMinimumSize = new Vector2(200f, 34f);
        stay.Pressed += Stay;
        Button letGo = ShelterPanels.Button("LetGo", "Let them go");
        letGo.CustomMinimumSize = new Vector2(200f, 34f);
        letGo.Pressed += LetGo;
        _askRow.AddChild(stay);
        _askRow.AddChild(letGo);
        layout.AddChild(_askRow);

        _done = ShelterPanels.Button("Done", "Done");
        _done.CustomMinimumSize = new Vector2(0f, 34f);
        _done.Pressed += PressDone;
        layout.AddChild(_done);
        ShowAll();
    }

    /// <summary>What the fire gives, in a player's words, from the story's numbers.</summary>
    public static string LeadLine(BlessingNumbers rules)
    {
        string spirits = rules.FireSpirits == 1 ? "one fire spirit" : $"{Count(rules.FireSpirits)} fire spirits";
        string past = rules.FireSpiritExcessPerMaxHp > 0f
            ? $" Healing past full is not lost: {Fraction(rules.FireSpiritExcessPerMaxHp)} of it becomes max HP, for the rest of the run."
            : "";
        string give = rules.FireSpirits == 1 ? "Give it to a fighter of your team: it heals" : "Give each to a fighter of your team: a spirit heals";
        return $"The fire gives you {spirits}. {give} {ShelterStations.Percent(rules.FireSpiritHealShare)} of that fighter's own max HP.{past} "
               + "A spirit you do not give now is gone when you leave the fire.";
    }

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
        // Three cards fill the window; a bigger team (a wonder item may field one, NODES §3.1) gets narrower ones.
        float width = _team.Length <= 3 ? 216f : Mathf.Max(150f, (716f - 14f * (_team.Length - 1)) / _team.Length);
        card.Frame = new PanelContainer { Name = $"Card{slot}", CustomMinimumSize = new Vector2(width, 0f) };
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        card.Frame.AddChild(column);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 10);
        card.Face = new TextureRect
        {
            CustomMinimumSize = new Vector2(56f, 56f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        Mugshots.Smooth(card.Face);     // a face is painted at 256 px
        head.AddChild(card.Face);
        var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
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

        card.Spirits = new HBoxContainer { Name = "Given", Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(0f, 34f) };
        card.Spirits.AddThemeConstantOverride("separation", 2);
        column.AddChild(card.Spirits);

        card.Result = ShelterPanels.Line("", 13);
        card.Result.HorizontalAlignment = HorizontalAlignment.Center;
        card.Result.CustomMinimumSize = new Vector2(0f, 20f);
        column.AddChild(card.Result);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 6);
        card.TakeBack = ShelterPanels.Button($"TakeBack{slot}", "Take back");
        card.TakeBack.CustomMinimumSize = new Vector2(84f, 32f);
        card.TakeBack.Pressed += () => TakeBack(slot);
        card.Give = ShelterPanels.Button($"Give{slot}", "Give a spirit");
        card.Give.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        card.Give.CustomMinimumSize = new Vector2(0f, 32f);
        card.Give.AddThemeStyleboxOverride("normal", ButtonStyle(new Color(0.30f, 0.19f, 0.09f), new Color(1f, 0.74f, 0.36f)));
        card.Give.AddThemeStyleboxOverride("hover", ButtonStyle(new Color(0.42f, 0.26f, 0.11f), new Color(1f, 0.86f, 0.50f)));
        card.Give.AddThemeStyleboxOverride("pressed", ButtonStyle(new Color(0.22f, 0.14f, 0.07f), new Color(1f, 0.74f, 0.36f)));
        card.Give.AddThemeStyleboxOverride("disabled", ButtonStyle(new Color(0.12f, 0.12f, 0.16f), new Color(0.30f, 0.31f, 0.40f)));
        card.Give.Pressed += () => Give(slot);
        buttons.AddChild(card.TakeBack);
        buttons.AddChild(card.Give);
        column.AddChild(buttons);
        _cardViews.Add(card);
        return card.Frame;
    }

    /// <summary>What the spirits a slot has been given will do to its fighter. Changes nothing.</summary>
    public FireSpiritOutcome Preview(int slot)
    {
        RunState run = Run;
        ProtagonistState fighter = slot >= 0 && slot < _team.Length ? run?.FindProtagonist(_team[slot]) : null;
        return fighter == null ? default : run.FireSpiritOutcome(fighter, _given[slot]);
    }

    /// <summary>Hand a spirit to a team slot. False with none in hand, or once the window is done with.</summary>
    public bool Give(int slot)
    {
        if (Finished || slot < 0 || slot >= _given.Length || InHand <= 0) return false;
        _given[slot]++;
        FireSpiritOutcome outcome = Preview(slot);
        float baseHp = CharacterTable.BaseHpOf(_team[slot]);
        _news.Text = _given[slot] == 1
            ? $"{_team[slot]} takes a spirit: {Told(outcome, baseHp)}."
            : $"{_team[slot]} holds {Count(_given[slot])} spirits: {Told(outcome, baseHp)} in all.";
        HideAsk();
        ShowAll();
        Pop(_cardViews[slot].Spirits.GetChildCount() > 0 ? _cardViews[slot].Spirits.GetChild<Control>(_cardViews[slot].Spirits.GetChildCount() - 1) : null);
        return true;
    }

    /// <summary>Take a spirit back from a team slot into the hand. False when it has none.</summary>
    public bool TakeBack(int slot)
    {
        if (Finished || slot < 0 || slot >= _given.Length || _given[slot] <= 0) return false;
        _given[slot]--;
        _news.Text = $"A spirit comes back from {_team[slot]} to your hand.";
        HideAsk();
        ShowAll();
        return true;
    }

    /// <summary>The Done button. With spirits still in hand it first says that they will be gone, and
    /// asks (<see cref="AskingToLeave"/>); with none, the window is done with.</summary>
    public void PressDone()
    {
        if (Finished) return;
        if (InHand > 0)
        {
            int left = InHand;
            _warning.Text = left == 1
                ? "One fire spirit is still in your hand. Leave the fire now and it is gone."
                : $"{Capital(Count(left))} fire spirits are still in your hand. Leave the fire now and they are gone.";
            _warning.Visible = true;
            _news.Visible = false;      // the warning takes its place: the window does not grow
            _askRow.Visible = true;
            _askRow.GetNode<Button>("LetGo").Text = left == 1 ? "Let it go" : "Let them go";
            _done.Visible = false;
            return;
        }
        Finish();
    }

    /// <summary>"Stay by the fire": back to giving, the spirits still in hand.</summary>
    public void Stay()
    {
        if (Finished) return;
        HideAsk();
    }

    /// <summary>"Let them go": the window is done with, and the spirits in hand are gone.</summary>
    public void LetGo()
    {
        if (Finished || !AskingToLeave) return;
        Finish();
    }

    private void HideAsk()
    {
        _warning.Visible = false;
        _news.Visible = true;
        _askRow.Visible = false;
        _done.Visible = true;
    }

    private void Finish()
    {
        Finished = true;
        var gifts = new Dictionary<string, int>();
        for (int slot = 0; slot < _team.Length; slot++)
            if (_given[slot] > 0) gifts[_team[slot]] = _given[slot];
        foreach (Card card in _cardViews) card.Give.Disabled = card.TakeBack.Disabled = true;
        _done.Disabled = true;
        _onDone?.Invoke(gifts);
    }

    private static string Capital(string word) => string.IsNullOrEmpty(word) ? word : char.ToUpperInvariant(word[0]) + word[1..];

    /// <summary>What an outcome does, in HP, as a card and the news line say it.</summary>
    private static string Told(FireSpiritOutcome outcome, float baseHp)
    {
        float healed = FireSpiritOutcome.AsHp(outcome.HpAfter - outcome.HpBefore, baseHp);
        float grown = FireSpiritOutcome.AsHp(outcome.Grown, baseHp);
        return grown > 0.04f ? $"+{Hp(healed)} HP, +{Hp(grown)} max HP" : $"+{Hp(healed)} HP";
    }

    private void ShowAll()
    {
        int inHand = InHand;
        for (int i = 0; i < _hand.GetChildCount(); i++)
            if (_hand.GetChild(i) is FireSpiritIcon spirit) spirit.Gone = i >= inHand;
        _handLine.Text = inHand == 0 ? "All given." : inHand == 1 ? "1 in your hand" : $"{inHand} in your hand";

        RunState run = Run;
        for (int slot = 0; slot < _cardViews.Count; slot++)
        {
            Card card = _cardViews[slot];
            string id = _team[slot];
            float baseHp = CharacterTable.BaseHpOf(id);
            FireSpiritOutcome outcome = Preview(slot);
            float hp = FireSpiritOutcome.AsHp(outcome.HpAfter, baseHp), max = FireSpiritOutcome.AsHp(outcome.MaxAfter, baseHp);
            card.Hp.Text = $"HP {Hp(hp)} / {Hp(max)}";
            card.Hp.AddThemeColorOverride("font_color", _given[slot] > 0 ? new Color(1f, 0.86f, 0.50f) : new Color(0.86f, 0.87f, 0.92f));
            card.Bar.Outcome = outcome;
            card.Result.Text = _given[slot] == 0
                ? $"A spirit heals {Hp(FireSpiritOutcome.AsHp(_visit.Blessing.FireSpiritHealShare * 100f, baseHp))} HP"
                : Told(outcome, baseHp);
            card.Result.AddThemeColorOverride("font_color", _given[slot] > 0 ? new Color(1f, 0.86f, 0.50f) : new Color(0.62f, 0.65f, 0.76f));

            // Its face, for the HP it will have: a hurt fighter's brightens as the spirits come.
            (string path, Color tint) = Mugshots.Portrait(id, MugshotTable.BandOf(outcome.HpAfter, outcome.MaxAfter));
            card.Face.Texture = Mugshots.Load(path);
            card.Face.Modulate = tint;

            // The spirits it holds, as many as it was given.
            while (card.Spirits.GetChildCount() > _given[slot])
            {
                Node last = card.Spirits.GetChild(card.Spirits.GetChildCount() - 1);
                card.Spirits.RemoveChild(last);
                last.QueueFree();
            }
            while (card.Spirits.GetChildCount() < _given[slot])
                card.Spirits.AddChild(new FireSpiritIcon { CustomMinimumSize = new Vector2(28f, 34f), Phase = slot * 2.3f + card.Spirits.GetChildCount() * 1.1f });

            card.Give.Disabled = Finished || inHand <= 0;
            card.TakeBack.Disabled = Finished || _given[slot] <= 0;
            card.Frame.AddThemeStyleboxOverride("panel", CardStyle(_given[slot] > 0));
        }
        _done.Text = inHand == 0 ? "Done — the spirits are given" : inHand == Spirits ? "Leave the fire" : $"Leave the fire ({inHand} still in hand)";
    }

    private static StyleBoxFlat ButtonStyle(Color fill, Color border) => new()
    {
        BgColor = fill,
        BorderColor = border,
        BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
        CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5,
        ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4,
    };

    private static StyleBoxFlat CardStyle(bool holding) => new()
    {
        BgColor = holding ? new Color(0.16f, 0.12f, 0.10f) : new Color(0.10f, 0.11f, 0.17f),
        BorderColor = holding ? new Color(1f, 0.74f, 0.36f) : new Color(0.36f, 0.38f, 0.50f),
        BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
        CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
        ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 10, ContentMarginBottom = 10,
    };

    /// <summary>A spirit arriving on a card: it lands a little big and settles.</summary>
    private void Pop(Control spirit)
    {
        if (spirit == null || !IsInsideTree()) return;
        spirit.PivotOffset = spirit.CustomMinimumSize / 2f;
        spirit.Scale = new Vector2(1.6f, 1.6f);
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
/// A fighter's HP in the fire's window: what it has, what its spirits heal on top (bright), and — where
/// they heal past full — the max HP that grows out of the bar's old end (gold, past a tick).
/// </summary>
public partial class SpiritHpBar : Control
{
    private FireSpiritOutcome _outcome;

    public FireSpiritOutcome Outcome
    {
        get => _outcome;
        set
        {
            _outcome = value;
            QueueRedraw();
        }
    }

    public SpiritHpBar() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        DrawRect(all, new Color(0.05f, 0.05f, 0.08f));
        float whole = Mathf.Max(_outcome.MaxAfter, _outcome.MaxBefore);
        if (whole <= 0f) return;
        float At(float points) => Mathf.Clamp(points / whole, 0f, 1f) * Size.X;

        float had = At(_outcome.HpBefore), full = At(_outcome.MaxBefore), has = At(_outcome.HpAfter);
        float share = _outcome.MaxBefore > 0f ? _outcome.HpBefore / _outcome.MaxBefore : 0f;
        Color own = share <= MugshotTable.LowAbove ? new Color(0.86f, 0.30f, 0.26f)
            : share <= MugshotTable.MidAbove ? new Color(0.90f, 0.68f, 0.26f) : new Color(0.44f, 0.78f, 0.40f);
        DrawRect(new Rect2(0f, 0f, had, Size.Y), own);
        if (has > had) DrawRect(new Rect2(had, 0f, Mathf.Min(has, full) - had, Size.Y), new Color(1f, 0.70f, 0.30f));     // healed
        if (has > full)
        {
            DrawRect(new Rect2(full, 0f, has - full, Size.Y), new Color(1f, 0.90f, 0.52f));                          // max HP grown
            DrawLine(new Vector2(full, 0f), new Vector2(full, Size.Y), new Color(0.20f, 0.12f, 0.06f), 2f);
        }
        DrawRect(all, new Color(0.78f, 0.68f, 0.39f), false, 1f);
    }
}
