using Godot;
using System;
using Fableland.Data;
using Fableland.Items;
using Fableland.UI;

/// <summary>
/// Minimal HUD — HP bar, lives (debug only), the mission panel (title/progress/timer/secondary
/// bar), a reward-choice pair of buttons, the Finish-the-Day button, a short-lived reward toast,
/// a centered banner for the debug win/lose flow, and the bottom-left character status cluster
/// (mugshot, ult charge ring, and Shift/E/item cooldown icons). Built mostly in the scene
/// (Hud.tscn) with dynamic bits driven from here. The Shift and E slots show the fighter's own
/// skill labels (the owner, 2026-12-04: black, greys and transparency only — `SkillLabels`), on a
/// light badge, with the key above and the cooldown's seconds large and outlined.
///
/// GameManager POLLS the active Mission's read-props every frame and pushes them here — missions
/// never touch the HUD directly (see Mission.cs).
/// </summary>
public partial class Hud : CanvasLayer
{
    private HpBlockBar _hpBar;
    private Label _hpLabel;
    private Label _livesLabel;
    private Label _banner;

    private Label _missionTitleLabel;
    private Label _progressLabel;
    private Label _timerLabel;
    private ProgressBar _secondaryBar;
    private ColorRect _secondaryGold, _secondaryNotch;   // Māra's lock, made on first use
    private Label _secondaryBarLabel;

    private Control _rewardChoice;
    private Button _atkChoiceButton;
    private Button _defChoiceButton;

    private Button _finishDayButton;
    private Label _rulesLabel;
    private Label _toastLabel;
    private string _toastToken;

    private TextureRect _mugshot;
    private TextureProgressBar _ultRing;
    private TextureProgressBar _shiftCd;
    private Label _shiftCdLabel;
    private TextureProgressBar _eCd;
    private Label _eCdLabel;
    private TextureRect _shiftIcon, _eIcon;
    private Texture2D _genericShift, _genericE;   // a fighter without labels (a debug boss body)
    private Label _shiftKey, _eKey;
    private string _labelsOf;                     // whose labels the slots show
    private Control _itemSlot;
    private TextureProgressBar _itemCd;
    private Label _itemCdLabel;

    // Switch-protagonist slot — same pattern as Shift/E/Item slots: icon + radial CD overlay + label.
    private Control _switchSlot;
    private TextureRect _switchIcon;
    private TextureProgressBar _switchCdOverlay;
    private Label _switchCdLabel;
    private string _switchNextId;           // which protagonist the icon shows; null = hidden

    private CharacterController _player;

    /// <summary>Fired when the player presses Finish the Day.</summary>
    public event Action FinishDayPressed;

    /// <summary>Fired on a reward-choice press: true = ATK, false = DEF.</summary>
    public event Action<bool> RewardChoicePressed;

    // The portrait of the fighter in play: its own face for the HP band it is in
    // (MugshotTable: six bands, six files), and the magazine shown as pips under it
    // (audit v0.11.1 #6: one face for all five; no magazine).
    private string _portraitId;
    private HpBand _portraitBand = HpBand.Full;
    private string _portraitPath;           // the file the portrait shows; for checks
    private string _switchFacePath;         // the same for the Switch slot
    private Label _magazineLabel;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;

        _hpBar = GetNode<HpBlockBar>("HpBar");
        _hpLabel = GetNode<Label>("HpBar/HpLabel");
        _livesLabel = GetNode<Label>("LivesLabel");
        _banner = GetNode<Label>("Banner");
        GetNode<Label>("VersionLabel").Text = "v" + GameVersion.Current;

        _missionTitleLabel = GetNode<Label>("MissionTitleLabel");
        _progressLabel = GetNode<Label>("ProgressLabel");
        _timerLabel = GetNode<Label>("TimerLabel");
        _secondaryBar = GetNode<ProgressBar>("SecondaryBar");
        _secondaryBarLabel = GetNode<Label>("SecondaryBar/SecondaryBarLabel");

        _rewardChoice = GetNode<Control>("RewardChoice");
        _atkChoiceButton = GetNode<Button>("RewardChoice/AtkButton");
        _defChoiceButton = GetNode<Button>("RewardChoice/DefButton");
        _atkChoiceButton.Pressed += () => RewardChoicePressed?.Invoke(true);
        _defChoiceButton.Pressed += () => RewardChoicePressed?.Invoke(false);

        _finishDayButton = GetNode<Button>("FinishDayButton");
        _finishDayButton.Pressed += () => FinishDayPressed?.Invoke();

        _rulesLabel = GetNodeOrNull<Label>("RulesLabel");
        if (_rulesLabel != null) _rulesLabel.Visible = false;
        _toastLabel = GetNode<Label>("ToastLabel");
        _toastLabel.Visible = false;

        _mugshot = GetNode<TextureRect>("StatusCluster/Mugshot");
        _ultRing = GetNode<TextureProgressBar>("StatusCluster/UltRing");
        _shiftCd = GetNode<TextureProgressBar>("StatusCluster/ShiftSlot/CooldownOverlay");
        _shiftCdLabel = GetNode<Label>("StatusCluster/ShiftSlot/CdLabel");
        _eCd = GetNode<TextureProgressBar>("StatusCluster/ESlot/CooldownOverlay");
        _eCdLabel = GetNode<Label>("StatusCluster/ESlot/CdLabel");
        _itemSlot = GetNode<Control>("StatusCluster/ItemSlot");
        _itemCd = GetNode<TextureProgressBar>("StatusCluster/ItemSlot/CooldownOverlay");
        _itemCdLabel = GetNode<Label>("StatusCluster/ItemSlot/CdLabel");
        _switchSlot = GetNode<Control>("StatusCluster/SwitchSlot");
        _switchIcon = GetNode<TextureRect>("StatusCluster/SwitchSlot/Icon");
        _switchCdOverlay = GetNode<TextureProgressBar>("StatusCluster/SwitchSlot/CooldownOverlay");
        _switchCdLabel = GetNode<Label>("StatusCluster/SwitchSlot/CdLabel");
        _shiftIcon = GetNode<TextureRect>("StatusCluster/ShiftSlot/Icon");
        _eIcon = GetNode<TextureRect>("StatusCluster/ESlot/Icon");
        _genericShift = _shiftIcon.Texture;
        _genericE = _eIcon.Texture;
        _shiftKey = DressSkillSlot(GetNode<Control>("StatusCluster/ShiftSlot"), _shiftIcon, _shiftCdLabel, "skill1");
        _eKey = DressSkillSlot(GetNode<Control>("StatusCluster/ESlot"), _eIcon, _eCdLabel, "skill2");

        // Faces are painted at 256 px and drawn far smaller: both slots filter with mipmaps.
        Mugshots.Smooth(_mugshot);
        Mugshots.Smooth(_switchIcon);

        _magazineLabel = new Label
        {
            Name = "MagazineLabel",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(_mugshot.OffsetLeft - 8f, _mugshot.OffsetBottom + 2f),
            Size = new Vector2(_mugshot.OffsetRight - _mugshot.OffsetLeft + 16f, 20f),
        };
        _magazineLabel.AddThemeFontSizeOverride("font_size", 14);
        GetNode<Control>("StatusCluster").AddChild(_magazineLabel);

        // Sane defaults until GameManager pushes real mission state.
        _secondaryBar.Visible = false;
        _rewardChoice.Visible = false;
        _finishDayButton.Visible = false;
        _timerLabel.Visible = false;
    }

    public override void _Process(double delta)
    {
        if (_player == null) return;

        UpdateCooldownSlot(_shiftCd, _shiftCdLabel, _player.ShiftCooldown);
        UpdateCooldownSlot(_eCd, _eCdLabel, _player.ESkillCooldown);
        (int shots, int size) = _player.Magazine;
        _magazineLabel.Text = size > 0 ? new string('●', Mathf.Clamp(shots, 0, size)) + new string('○', Mathf.Max(0, size - shots)) : "";
    }

    /// <summary>A skill slot made readable (v0.16.11): a light badge behind the label (the labels are
    /// black and grey, so they need a light ground on a dark HUD), the label inset in it, the
    /// cooldown's seconds large, white and outlined over the dark sweep, and the slot's key above it —
    /// asked of the InputMap, so a rebinding shows.</summary>
    private static Label DressSkillSlot(Control slot, TextureRect icon, Label cd, string action)
    {
        float side = slot.OffsetRight - slot.OffsetLeft;
        var badge = new Panel { Name = "Badge", MouseFilter = Control.MouseFilterEnum.Ignore };
        badge.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        int radius = Mathf.RoundToInt(side * 0.5f);
        badge.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.85f, 0.85f, 0.85f),
            BorderColor = new Color(0.05f, 0.08f, 0.12f),
            BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2,
            CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
            AntiAliasing = true,
        });
        slot.AddChild(badge);
        slot.MoveChild(badge, 0);
        icon.OffsetLeft = 4f; icon.OffsetTop = 4f; icon.OffsetRight = -4f; icon.OffsetBottom = -4f;
        Mugshots.Smooth(icon);

        cd.AddThemeFontSizeOverride("font_size", 20);
        cd.AddThemeColorOverride("font_color", Colors.White);
        cd.AddThemeColorOverride("font_outline_color", Colors.Black);
        cd.AddThemeConstantOverride("outline_size", 6);

        var key = new Label
        {
            Name = "KeyLabel",
            Text = KeyName(action),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(-12f, -15f),
            Size = new Vector2(side + 24f, 14f),
        };
        key.AddThemeFontSizeOverride("font_size", 11);
        key.AddThemeColorOverride("font_color", Colors.White);
        key.AddThemeColorOverride("font_outline_color", Colors.Black);
        key.AddThemeConstantOverride("outline_size", 4);
        slot.AddChild(key);
        return key;
    }

    /// <summary>The key an action is bound to, as the keyboard names it ("Shift", "E"); "" if none.</summary>
    private static string KeyName(string action)
    {
        if (!InputMap.HasAction(action)) return "";
        foreach (InputEvent e in InputMap.ActionGetEvents(action))
            if (e is InputEventKey k)
            {
                Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                if (code != Key.None) return OS.GetKeycodeString(code);
            }
        return "";
    }

    /// <summary>The Shift and E slots show this protagonist's skill labels (a fighter without any —
    /// a debug body — keeps the generic icons).</summary>
    private void ShowSkillLabels(string protagonistId)
    {
        _labelsOf = protagonistId;
        _shiftIcon.Texture = SkillLabels.Load(protagonistId, "skill1") ?? _genericShift;
        _eIcon.Texture = SkillLabels.Load(protagonistId, "skill2") ?? _genericE;
    }

    /// <summary>Read-only, for checks: the label file a skill slot shows (null for the generic icon),
    /// the seconds its cooldown shows, and the key above it. <paramref name="slot"/> is 1 or 2.</summary>
    public string SkillLabelPath(int slot) => SkillLabels.Existing(_labelsOf, slot == 1 ? "skill1" : "skill2");
    public string CooldownText(int slot) => (slot == 1 ? _shiftCdLabel : _eCdLabel).Text;
    public string KeyText(int slot) => (slot == 1 ? _shiftKey : _eKey)?.Text ?? "";
    public bool SkillSlotShown(int slot) => (slot == 1 ? _shiftIcon : _eIcon).IsVisibleInTree() &&
                                            (slot == 1 ? _shiftIcon : _eIcon).Texture != null;

    private static void UpdateCooldownSlot(TextureProgressBar overlay, Label label, (float Remaining, float Max) cd)
    {
        overlay.Value = cd.Max > 0f ? Mathf.Clamp(cd.Remaining / cd.Max, 0f, 1f) : 0f;
        label.Text = cd.Remaining > 0.05f ? Mathf.CeilToInt(cd.Remaining).ToString() : "";
    }

    /// <summary>Hook up the player for the parts of the cluster this HUD polls
    /// itself (ult charge via event, cooldowns via per-frame read). HP still
    /// flows through the existing GameManager -> SetHp wiring. Unsubscribes
    /// any previous player first — C# events don't auto-disconnect freed Godot
    /// objects (same class as the KNOWLEDGE.md v0.5.4 autoload-event leak).</summary>
    public void SetPlayer(CharacterController player)
    {
        if (_player != null)
            _player.UltChargeChanged -= SetUltCharge;
        _player = player;
        if (player != null)
        {
            player.UltChargeChanged += SetUltCharge;
            SetUltCharge(player.UltCharge, player.MaxUltCharge);
        }
    }

    /// <summary>Show the next protagonist's face in the Switch slot (the one Tab will
    /// switch to). Pass null or an unrecognized Id to hide the slot. The slot has no HP to
    /// read, so it shows the fighter's identity face.</summary>
    public void SetNextProtagonist(string id)
    {
        _switchNextId = id;
        _switchFacePath = Mugshots.IdentityPath(id);
        Texture2D face = Mugshots.Load(_switchFacePath);
        if (face != null)
        {
            _switchIcon.Texture = face;
            _switchSlot.Visible = true;
        }
        else
        {
            _switchSlot.Visible = false;
        }
    }

    /// <summary>Update the Switch slot's cooldown overlay and label (called each frame by
    /// GameManager). When the CD is active the icon dims and the label shows remaining
    /// seconds; when ready the icon is full-bright and the label is cleared.</summary>
    public void SetSwitchCooldown(float remaining, float max)
    {
        bool onCd = remaining > 0.05f && max > 0f;
        _switchCdOverlay.Value = max > 0f ? Mathf.Clamp(remaining / max, 0f, 1f) : 0f;
        _switchCdLabel.Text = onCd ? Mathf.CeilToInt(remaining).ToString() : "";
        // Dim the icon while the switch is on cooldown — same visual language as the
        // skill slots' radial fill, but on the mugshot itself.
        _switchIcon.SelfModulate = onCd ? new Color(0.35f, 0.35f, 0.35f, 1f) : Colors.White;
    }

    /// <summary>Drive the existing F/item cooldown radial. Map-only or passive-only held items
    /// remain visible but have no radial fill, making the equipped state legible in combat.</summary>
    public void SetHeldItem(string defId, float remaining, float max)
    {
        bool held = !string.IsNullOrWhiteSpace(defId);
        _itemSlot.Visible = held;
        if (!held) return;
        _itemSlot.TooltipText = $"{ItemCatalog.DisplayName(defId)} — F";
        UpdateCooldownSlot(_itemCd, _itemCdLabel, (remaining, max));
    }

    public void SetUltCharge(float cur, float max)
    {
        _ultRing.MaxValue = max;
        _ultRing.Value = cur;
    }

    /// <summary>Read-only, for checks: whether the Switch slot shows, and the files the two
    /// faces are drawn from (a face is loaded with mipmaps, so its texture has no path).</summary>
    public bool SwitchSlotShown => _switchSlot.Visible;
    public string SwitchFacePath => _switchSlot.Visible ? _switchFacePath : null;
    public string PortraitPath => _portraitPath;
    public HpBand PortraitBand => _portraitBand;
    public Color PortraitTint => _mugshot.SelfModulate;
    public string MagazineText => _magazineLabel?.Text ?? "";

    /// <summary>Whose face the portrait shows: the fighter in play, in the band its HP was
    /// last reported in.</summary>
    public void SetPortrait(string protagonistId)
    {
        _portraitId = protagonistId;
        ShowPortrait();
        ShowSkillLabels(protagonistId);
    }

    /// <summary>The portrait for the fighter and band in hand. Its own face for the band when
    /// it has a set; else its one old face, flushing red as HP falls and grey when it is down;
    /// else the generic mood face.</summary>
    private void ShowPortrait()
    {
        string own = Mugshots.FacePath(_portraitId, _portraitBand);
        string single = own == null ? Mugshots.SingleFacePath(_portraitId) : null;
        _portraitPath = own ?? single ?? MugshotTable.GenericPath(_portraitBand);
        _mugshot.Texture = Mugshots.Load(_portraitPath);
        _mugshot.SelfModulate = single == null ? Colors.White : _portraitBand switch
        {
            HpBand.Dead => new Color(0.35f, 0.35f, 0.38f),
            HpBand.Critical => new Color(1f, 0.45f, 0.45f),
            HpBand.Low => new Color(1f, 0.72f, 0.72f),
            _ => Colors.White,
        };
    }

    public void SetHp(float cur, float max, float shield = 0f, float tempHP = 0f)
    {
        _hpBar.SetValues(cur, max, shield, tempHP);

        float total = cur + shield + tempHP;
        _hpLabel.Text = $"{Mathf.CeilToInt(total)} / {Mathf.CeilToInt(max)}";

        // The portrait's mood follows normal HP — shield and tempHP are temporary buffers
        // that do not change the fighter's face.
        HpBand band = MugshotTable.BandOf(cur, max);
        if (band == _portraitBand && _portraitPath != null) return;
        _portraitBand = band;
        ShowPortrait();
    }

    public void SetLives(int lives) => _livesLabel.Text = $"Lives: {lives}";
    public void SetLivesVisible(bool visible) => _livesLabel.Visible = visible;

    // ── Mission panel (G4) ────────────────────────────────────────────────────────────────

    public void SetMissionTitle(string text) => _missionTitleLabel.Text = text;

    /// <summary>The rules of this place, one per line, under the HP bar for the whole fight: a
    /// realm's law, zone 6's state, the seals on you (Docs/Zone6.gdd §6). None hides it.</summary>
    public void SetRulesLines(System.Collections.Generic.IReadOnlyList<string> lines)
    {
        if (_rulesLabel == null) return;
        bool any = lines != null && lines.Count > 0;
        _rulesLabel.Text = any ? string.Join("\n", lines) : "";
        _rulesLabel.Visible = any;
    }

    /// <summary>What the rules label shows right now (checks read it).</summary>
    public string RulesText => _rulesLabel != null && _rulesLabel.Visible ? _rulesLabel.Text : "";
    public void SetProgress(string text) => _progressLabel.Text = text;

    public void SetTimer(bool hasTimer, float remaining)
    {
        _timerLabel.Visible = hasTimer;
        if (!hasTimer) return;
        int secs = Mathf.Max(0, Mathf.CeilToInt(remaining));
        _timerLabel.Text = $"{secs / 60:00}:{secs % 60:00}";
    }

    public void SetSecondaryBar(bool has, float value, float max, string label)
    {
        _secondaryBar.Visible = has;
        if (!has) return;
        _secondaryBar.MaxValue = max;
        _secondaryBar.Value = value;
        _secondaryBarLabel.Text = $"{label} {Mathf.CeilToInt(value)} / {Mathf.CeilToInt(max)}";
    }

    /// <summary>Gold over the first <paramref name="share"/> of the secondary bar, with a notch
    /// where it ends — Māra's lock (Docs/Mara.gdd §7.2). 0 hides it.</summary>
    public void SetSecondaryNotch(float share)
    {
        bool show = share > 0f && share < 1f && _secondaryBar.Visible;
        if (_secondaryGold == null)
        {
            if (!show) return;
            _secondaryGold = new ColorRect { Name = "Lock", Color = new Color(0.96f, 0.78f, 0.28f, 0.55f), MouseFilter = Control.MouseFilterEnum.Ignore };
            _secondaryNotch = new ColorRect { Name = "LockNotch", Color = new Color(1f, 0.86f, 0.36f), MouseFilter = Control.MouseFilterEnum.Ignore };
            _secondaryBar.AddChild(_secondaryGold);
            _secondaryBar.AddChild(_secondaryNotch);
        }
        _secondaryGold.Visible = _secondaryNotch.Visible = show;
        if (!show) return;
        Vector2 size = _secondaryBar.Size;
        _secondaryGold.Position = Vector2.Zero;
        _secondaryGold.Size = new Vector2(size.X * share, size.Y);
        _secondaryNotch.Position = new Vector2(size.X * share - 1.5f, -3f);
        _secondaryNotch.Size = new Vector2(3f, size.Y + 6f);
    }

    public void ShowRewardChoice(bool show) => _rewardChoice.Visible = show;

    public void ConfigureFinishDay(bool visible) => _finishDayButton.Visible = visible;
    public void SetFinishDayEnabled(bool enabled) => _finishDayButton.Disabled = !enabled;

    /// <summary>Show a short-lived toast (reward delivery notice, Q3). Guarded so an older toast's
    /// auto-hide can't clobber a newer one shown in the meantime.</summary>
    public async void ShowToast(string text, float duration = 2.5f)
    {
        _toastToken = text + ":" + Time.GetTicksMsec();
        string token = _toastToken;
        _toastLabel.Text = text;
        _toastLabel.Visible = true;
        await ToSignal(GetTree().CreateTimer(duration), SceneTreeTimer.SignalName.Timeout);
        if (_toastToken == token) _toastLabel.Visible = false;
    }

    // ── Debug win/lose banner ─────────────────────────────────────────────────────────────

    public void ShowBanner(string message)
    {
        _banner.Text = message;
        _banner.Visible = true;
    }

    public void HideBanner() => _banner.Visible = false;
}
