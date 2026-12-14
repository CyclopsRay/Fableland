using Godot;
using System;
using Fableland.Data;
using Fableland.Debug;
using Fableland.Items;
using Fableland.Missions;
using Fableland.UI;

/// <summary>
/// The HUD (Docs/HUD.gdd; the owner's sketch, 2026-12-12). Top left: the version, then the lives as
/// hearts. Top middle: the mission panel (title/progress/timer/secondary bar) and, in a boss fight, the
/// boss bar — its face in the middle, its HP out to both ends (<see cref="BossBar"/>). Bottom left: the
/// status cluster — the portrait, the ult ring round it and the HP ring round that
/// (<see cref="HpGauge"/>), with Shift, E and the held item (F) hugging the ring's right side and the
/// Switch slot past F. HP numbers show only in debug mode. Also a reward-choice pair of buttons, the
/// Finish-the-Day button, a short-lived toast and a centred banner. Built mostly in the scene (Hud.tscn)
/// with the gauges, hearts and boss bar made here. Every picture comes from the fight's realm's skin,
/// falling back to the default (<see cref="UiSkin"/>). The Shift and E slots show the fighter's own
/// skill labels (the owner, 2026-12-04: black, greys and transparency only — `SkillLabels`), on a
/// light badge, with the key beside them and the cooldown's seconds large and outlined.
///
/// GameManager POLLS the active Mission's read-props every frame and pushes them here — missions
/// never touch the HUD directly (see Mission.cs).
/// </summary>
public partial class Hud : CanvasLayer
{
    // Layout (Docs/HUD.gdd §1): the boss bar under the mission panel's clock (whose label reaches y 84); the
    // toast under the boss bar while it shows; the hearts under the version.
    public const float BossBarTop = 76f;
    private const float ToastTop = 110f;
    private static readonly Vector2 HeartsAt = new(10f, 22f);
    /// <summary>The HP ring's outer radius (its pictures are 152 px): round the ult ring (r 56) and its backing (r 60).</summary>
    public const float HpRingRadius = 76f;

    private HpGauge _hpRing;
    private Label _hpText;                   // the HP in numbers: debug mode only
    private LivesHearts _lives;
    private BossBar _bossBar;
    private GoalPointers _pointers;
    private Control _statusCluster;
    private readonly System.Collections.Generic.List<Rect2> _pointerKeepOut = new();
    private UiSkin _skin = UiSkin.Default;
    private TextureRect _ringBacking;
    private TextureRect _itemIcon, _itemRing;
    private Label _itemKey;
    private string _itemPath;                // the picture the item circle shows (checks)
    private string _itemDefId;
    private TextureProgressBar[] _overlays = Array.Empty<TextureProgressBar>();
    private TextureRect[] _badges = Array.Empty<TextureRect>();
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
        // The sketch's keys: Shift over its slot, E and F beside theirs.
        (_shiftKey, TextureRect shiftBadge) = DressSkillSlot(GetNode<Control>("StatusCluster/ShiftSlot"), _shiftIcon, _shiftCdLabel, "skill1", beside: false);
        (_eKey, TextureRect eBadge) = DressSkillSlot(GetNode<Control>("StatusCluster/ESlot"), _eIcon, _eCdLabel, "skill2", beside: true);
        _badges = new[] { shiftBadge, eBadge };
        DressItemSlot();
        _ringBacking = GetNode<TextureRect>("StatusCluster/RingBacking");
        _overlays = new[] { _shiftCd, _eCd, _itemCd, _switchCdOverlay };
        // A fill picture is drawn at its own size unless stretched: a slot's sweep must fill its slot,
        // whatever size a realm draws it at (the default overlay is 36 px; the Shift and E slots 44).
        foreach (TextureProgressBar overlay in _overlays) overlay.NinePatchStretch = true;
        _ultRing.NinePatchStretch = true;

        // The HP ring round the portrait (the owner's sketch: "Player's HP move to the outer round of her
        // mugshot"), behind everything else of the cluster.
        Control cluster = GetNode<Control>("StatusCluster");
        _statusCluster = cluster;
        Vector2 centre = new((_mugshot.OffsetLeft + _mugshot.OffsetRight) / 2f, (_mugshot.OffsetTop + _mugshot.OffsetBottom) / 2f);
        _hpRing = new HpGauge
        {
            Name = "HpRing",
            Position = centre - Vector2.One * HpRingRadius,
            Size = Vector2.One * 2f * HpRingRadius,
        };
        cluster.AddChild(_hpRing);
        cluster.MoveChild(_hpRing, 0);
        _hpRing.Configure(HpGauge.GaugeShape.Ring, "hp_ring");
        _hpText = new Label
        {
            Name = "HpText",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(centre.X - HpRingRadius, centre.Y - HpRingRadius - 22f),
            Size = new Vector2(100f, 18f),
            Visible = false,
        };
        _hpText.AddThemeFontSizeOverride("font_size", 13);
        _hpText.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hpText.AddThemeConstantOverride("outline_size", 4);
        cluster.AddChild(_hpText);

        // The pointers to what is off the screen (§7): under every other part of the HUD.
        _pointers = new GoalPointers { Name = "GoalPointers" };
        AddChild(_pointers);
        MoveChild(_pointers, 0);

        _lives = new LivesHearts { Name = "Lives", Position = HeartsAt };
        AddChild(_lives);
        _bossBar = new BossBar { Name = "BossBar" };
        AddChild(_bossBar);
        _bossBar.AnchorLeft = 0.5f;
        _bossBar.AnchorRight = 0.5f;
        _bossBar.OffsetLeft = -BossBar.Width / 2f;
        _bossBar.OffsetRight = BossBar.Width / 2f;
        _bossBar.OffsetTop = BossBarTop;
        _bossBar.OffsetBottom = BossBarTop + BossBar.Height;

        // Faces are painted at 256 px and drawn far smaller: both slots filter with mipmaps.
        Mugshots.Smooth(_mugshot);
        Mugshots.Smooth(_switchIcon);

        _magazineLabel = new Label
        {
            Name = "MagazineLabel",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            // Over the foot of the portrait, inside the ult ring: the HP ring round it stays clear.
            Position = new Vector2(_mugshot.OffsetLeft - 8f, _mugshot.OffsetBottom - 6f),
            Size = new Vector2(_mugshot.OffsetRight - _mugshot.OffsetLeft + 16f, 20f),
        };
        _magazineLabel.AddThemeFontSizeOverride("font_size", 14);
        GetNode<Control>("StatusCluster").AddChild(_magazineLabel);

        // Sane defaults until GameManager pushes real mission state.
        _secondaryBar.Visible = false;
        _rewardChoice.Visible = false;
        _finishDayButton.Visible = false;
        _timerLabel.Visible = false;
        SetSkin(_skin);
        SetHeldItem(null, 0f, 0f);
    }

    /// <summary>The fight's realm's pictures (<see cref="UiSkin"/>): every picture of the HUD is looked for
    /// in its folder first, the default set after.</summary>
    public void SetSkin(UiSkin skin)
    {
        _skin = skin ?? UiSkin.Default;
        _hpRing?.ApplySkin(_skin);
        _bossBar?.ApplySkin(_skin);
        _lives?.ApplySkin(_skin);
        _ringBacking.Texture = _skin.Texture("ui_ring_backing");
        _ultRing.TextureUnder = _skin.Texture("ui_ult_empty");
        _ultRing.TextureProgress = _skin.Texture("ui_ult_fill");
        Texture2D sweep = _skin.Texture("ui_cd_overlay");
        foreach (TextureProgressBar overlay in _overlays) overlay.TextureProgress = sweep;
        foreach (TextureRect badge in _badges) badge.Texture = _skin.Texture("skill_badge");
        _itemRing.Texture = _skin.Texture("item_ring");
        _genericShift = _skin.Texture("icon_shift");
        _genericE = _skin.Texture("icon_skill_e");
        if (_labelsOf != null) ShowSkillLabels(_labelsOf);
        _itemPath = null;
        SetHeldItem(_itemDefId, 0f, 0f);
    }

    /// <summary>The skin the HUD draws from now (checks).</summary>
    public UiSkin Skin => _skin;

    public override void _Process(double delta)
    {
        if (_player == null)
        {
            _hpText.Visible = false;
            return;
        }

        UpdateCooldownSlot(_shiftCd, _shiftCdLabel, _player.ShiftCooldown);
        _hpText.Visible = DebugManager.Instance is { Enabled: true };
        UpdateCooldownSlot(_eCd, _eCdLabel, _player.ESkillCooldown);
        (int shots, int size) = _player.Magazine;
        _magazineLabel.Text = size > 0 ? new string('●', Mathf.Clamp(shots, 0, size)) + new string('○', Mathf.Max(0, size - shots)) : "";
    }

    /// <summary>A skill slot made readable (v0.16.11): a light badge behind the label (the labels are
    /// black and grey, so they need a light ground on a dark HUD; the badge is the skin's
    /// <c>skill_badge</c>), the label inset in it, the cooldown's seconds large, white and outlined over
    /// the dark sweep, and the slot's key over it or <paramref name="beside"/> it — asked of the
    /// InputMap, so a rebinding shows.</summary>
    private static (Label Key, TextureRect Badge) DressSkillSlot(Control slot, TextureRect icon, Label cd, string action, bool beside)
    {
        var badge = new TextureRect
        {
            Name = "Badge",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        badge.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        slot.AddChild(badge);
        slot.MoveChild(badge, 0);
        icon.OffsetLeft = 4f; icon.OffsetTop = 4f; icon.OffsetRight = -4f; icon.OffsetBottom = -4f;
        Mugshots.Smooth(icon);
        StyleCooldown(cd);
        return (KeyLabel(slot, action, beside), badge);
    }

    /// <summary>The held item's circle (F): always there (the owner, 2026-12-12: "player should always have a
    /// circle about the holding item (if it doesn't have one, that remains empty, use a default pale
    /// picture, but that circle still exists)"): the skin's <c>item_ring</c>, the item's own icon in it, or
    /// the pale <c>item_empty</c>; its key beside it.</summary>
    private void DressItemSlot()
    {
        _itemIcon = GetNode<TextureRect>("StatusCluster/ItemSlot/Icon");
        _itemIcon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        _itemIcon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        _itemIcon.OffsetLeft = 5f; _itemIcon.OffsetTop = 5f; _itemIcon.OffsetRight = -5f; _itemIcon.OffsetBottom = -5f;
        Mugshots.Smooth(_itemIcon);
        _itemRing = new TextureRect
        {
            Name = "Ring",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        _itemRing.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _itemSlot.AddChild(_itemRing);
        _itemSlot.MoveChild(_itemRing, 0);
        StyleCooldown(_itemCdLabel);
        _itemKey = KeyLabel(_itemSlot, "use_item", beside: true);
    }

    private static void StyleCooldown(Label cd)
    {
        cd.AddThemeFontSizeOverride("font_size", 20);
        cd.AddThemeColorOverride("font_color", Colors.White);
        cd.AddThemeColorOverride("font_outline_color", Colors.Black);
        cd.AddThemeConstantOverride("outline_size", 6);
    }

    private static Label KeyLabel(Control slot, string action, bool beside)
    {
        float side = slot.OffsetRight - slot.OffsetLeft;
        var key = new Label
        {
            Name = "KeyLabel",
            Text = KeyName(action),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = beside ? HorizontalAlignment.Left : HorizontalAlignment.Center,
            Position = beside ? new Vector2(side + 2f, side / 2f - 8f) : new Vector2(-12f, -15f),
            Size = beside ? new Vector2(40f, 16f) : new Vector2(side + 24f, 14f),
        };
        key.AddThemeFontSizeOverride("font_size", beside ? 13 : 11);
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

    /// <summary>The held item's circle (F) and its cooldown sweep. The circle is always there: the item's
    /// icon when one is held, the skin's pale picture when none is (the owner, 2026-12-12). Map-only or
    /// passive-only held items show with no sweep, making the equipped state legible in combat.</summary>
    public void SetHeldItem(string defId, float remaining, float max)
    {
        bool held = !string.IsNullOrWhiteSpace(defId);
        string icon = held && ItemCatalog.TryGet(defId, out ItemDef def) ? def.IconPath : null;
        string path = icon ?? _skin.PathOf("item_empty");
        _itemSlot.Visible = true;
        _itemDefId = defId;
        if (path != _itemPath)
        {
            _itemPath = path;
            _itemIcon.Texture = icon != null ? Mugshots.Load(icon) : _skin.Texture("item_empty");
            _itemSlot.TooltipText = held ? $"{ItemCatalog.DisplayName(defId)} — F" : "No item held — F";
        }
        UpdateCooldownSlot(_itemCd, _itemCdLabel, held ? (remaining, max) : (0f, 0f));
    }

    /// <summary>Read-only, for checks: the item circle shows, and the picture it shows.</summary>
    public bool ItemSlotShown => _itemSlot.IsVisibleInTree();
    public string ItemIconPath => _itemPath;
    public string ItemKeyText => _itemKey?.Text ?? "";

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

    /// <summary>The portrait for the fighter and band in hand (<see cref="Mugshots.Portrait"/>).</summary>
    private void ShowPortrait()
    {
        (string path, Color tint) = Mugshots.Portrait(_portraitId, _portraitBand);
        _portraitPath = path;
        _mugshot.Texture = Mugshots.Load(_portraitPath);
        _mugshot.SelfModulate = tint;
    }

    /// <summary>The fighter's HP, shield and temporary HP: on the ring round the portrait, and in numbers
    /// over it in debug mode only.</summary>
    public void SetHp(float cur, float max, float shield = 0f, float tempHP = 0f)
    {
        _hpRing.SetValues(cur, max, shield, tempHP);

        float total = cur + shield + tempHP;
        _hpText.Text = $"{Mathf.CeilToInt(total)} / {Mathf.CeilToInt(max)}";

        // The portrait's mood follows normal HP — shield and tempHP are temporary buffers
        // that do not change the fighter's face.
        HpBand band = MugshotTable.BandOf(cur, max);
        if (band == _portraitBand && _portraitPath != null) return;
        _portraitBand = band;
        ShowPortrait();
    }

    /// <summary>The lives left as hearts, top left: a full heart a life, an empty one a life lost.</summary>
    public void SetLives(int remaining, int max) => _lives.SetLives(remaining, max);
    public void SetLivesVisible(bool visible) => _lives.Visible = visible;

    /// <summary>The boss bar, top middle (<see cref="BossBar"/>); null hides it. The toast moves under it
    /// while it shows.</summary>
    public void SetBossBar(BossBarState? state)
    {
        _bossBar.Show(state);
        float top = _bossBar.Shown ? BossBarTop + BossBar.Height + 4f : ToastTop;
        if (!Mathf.IsEqualApprox(_toastLabel.OffsetTop, top))
        {
            float height = _toastLabel.OffsetBottom - _toastLabel.OffsetTop;
            _toastLabel.OffsetTop = top;
            _toastLabel.OffsetBottom = top + height;
        }
    }

    /// <summary>The fight's goal marks as places on the screen (Docs/HUD.gdd §7): each one off the screen
    /// gets a pointer at the edge, clear of the HUD's own parts. GameManager pushes them every frame; an
    /// empty list clears them.</summary>
    public void SetGoalPointers(System.Collections.Generic.IReadOnlyList<GoalPointers.Target> targets)
    {
        if (_pointers == null) return;
        _pointerKeepOut.Clear();
        if (targets != null && targets.Count > 0)
        {
            float width = _pointers.Size.X;
            // Top left: the version and the hearts, and the rules when a fight has any.
            _pointerKeepOut.Add(new Rect2(0f, 0f, 280f, _rulesLabel is { Visible: true } ? _rulesLabel.OffsetBottom + 4f : 48f));
            // Top middle: the mission panel, and the boss bar under it in a boss fight.
            float depth = _bossBar.Shown ? BossBarTop + 124f : _secondaryBar.Visible ? 106f : 84f;
            _pointerKeepOut.Add(new Rect2(width / 2f - 300f, 0f, 600f, depth));
            // Bottom left: the status cluster (the rings, the skill slots, the item, the Switch slot).
            Control cluster = _statusCluster;
            _pointerKeepOut.Add(new Rect2(0f, cluster.Position.Y - 8f, cluster.Position.X + cluster.Size.X + 8f, cluster.Size.Y + 28f));
        }
        _pointers.Show(targets, _pointerKeepOut);
    }

    // ── Read-only, for checks ─────────────────────────────────────────────────────────────

    public GoalPointers Pointers => _pointers;
    public HpGauge HpRing => _hpRing;
    public bool HpTextShown => _hpText.Visible;
    public string HpText => _hpText.Text;
    public LivesHearts Lives => _lives;
    public BossBar Boss => _bossBar;
    public float ToastTopNow => _toastLabel.OffsetTop;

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

    /// <summary>What the banner says while it shows ("" otherwise): read-only, for checks — a fall's beat says
    /// whether a heart paid for it and how many are left (NODES.gdd §2.2).</summary>
    public string BannerText => _banner != null && _banner.Visible ? _banner.Text : "";
}
