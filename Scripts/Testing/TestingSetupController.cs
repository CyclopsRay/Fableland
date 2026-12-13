using System;
using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Debug;
using Fableland.Items;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Runtime;
using Fableland.Missions;
using Fableland.Run;

namespace Fableland.Testing;

/// <summary>
/// The practice editor page (Docs/TestingMode.gdd §4): every parameter of a fight on one plain page —
/// the fight, the team (up to five), the run around it — and FIGHT, which hands the setup to
/// <see cref="RunState.BeginTestFight"/>. The practice list opens it on a battle (Edit); back from a
/// fight it shows the setup exactly as it was fought. Where the setup came from
/// (<see cref="TestingSession.Source"/>) decides what Save does: a shipped battle is never written —
/// Save keeps the player's own copy. Back returns to the list. Godot controls only, built in code
/// like the debug pages; nothing here touches a save slot.
/// </summary>
public partial class TestingSetupController : Control
{
    private static readonly Color Ink = new(0.91f, 0.91f, 0.91f);
    private static readonly Color Dim = new(0.62f, 0.65f, 0.70f);
    private static readonly Color Accent = new(0.50f, 0.70f, 1.00f);
    private static readonly Color Amber = new(0.94f, 0.75f, 0.38f);
    private static readonly Color Good = new(0.49f, 0.85f, 0.57f);
    private static readonly Color Bad = new(1.00f, 0.55f, 0.50f);
    private const string MapDealt = "dealt";
    private const string MapLegacy = "legacy";
    private static readonly string[] Mushrooms = TestSetup.Mushrooms;
    private static readonly string[] Bands = { CombatMapTerrain.SeaLevel, CombatMapTerrain.Lowground, CombatMapTerrain.High };

    private TestSetup _setup;
    private bool _loading;
    private bool _leaving;
    private List<CombatMapSelection> _maps = new();
    private string _dealtKey;
    private CombatMapSelection _dealtMap;

    private OptionButton _place, _world, _level, _band, _goal, _boss, _map;
    private OptionButton _foeLevel, _law, _variant, _gate, _addItem;
    private CheckBox _voidDrawn, _enchanted;
    private Label _origin, _dealt, _levelInfo, _dayInfo, _summary, _notes, _result;
    private SpinBox _day, _gravity;
    private LineEdit _seed, _nodeId;
    private ItemList _backpack;
    private Button _fight, _again, _savePreset, _saveAs, _deletePreset, _back;
    private VBoxContainer _zone6Box;
    private readonly List<Control> _outerOnly = new();
    private readonly SpinBox[] _seals = new SpinBox[5];
    private readonly CheckBox[] _mara = new CheckBox[5];
    private readonly FighterRow[] _rows = new FighterRow[TestSetup.MaxTeam];

    private sealed class FighterRow
    {
        public OptionButton Who, Held, Mushroom;
        public CheckBox Opens;
        public CheckButton Advanced;
        public SpinBox Hp, Atk, Def, MaxHp, Ult, ShiftCd, ECd, ItemSecs, ItemDays;
        public Control Body, AdvancedGrid;
    }

    /// <summary>The setup on screen (read-only: tooling and the check).</summary>
    public TestSetup Setup => _setup;
    /// <summary>Where the setup on screen came from, and its name (Shipped and Mine only).</summary>
    public PracticeSource Source => TestingSession.Source;
    public string PresetName => TestingSession.PresetName;
    /// <summary>The line beside the title that says what is being edited.</summary>
    public string OriginText => _origin?.Text ?? "";
    /// <summary>The notes under the fight's line (none for a battle a run could meet as it is).</summary>
    public string NotesText => _notes != null && _notes.Visible ? _notes.Text : "";

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _maps = CombatMapCatalog.AllPlayable(CombatMapCatalog.UserMapsEnabled);
        Build();
        // The list opens this page on a battle (Edit), and a fight comes back to the setup it fought.
        // Opened any other way, it shows the last fight, or a new battle.
        if (TestingSession.Current == null)
        {
            TestSetup last = TestSetupStore.LoadLastFight();
            TestingSession.Open(last ?? TestSetup.Default(), last != null ? PracticeSource.LastFight : PracticeSource.New);
        }
        TestSetup start = TestingSession.Current.Clone();
        start.Clamp();
        _setup = start;
        Fill();
        ShowOrigin();
        ShowLastResult();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Back();
        }
        else if (e is InputEventKey { Pressed: true, Echo: false } key && (key.Keycode == Key.Enter || key.Keycode == Key.KpEnter))
        {
            GetViewport().SetInputAsHandled();
            OnFight();
        }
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

        // Top bar: the name, what is being edited, Save, Back (to the practice list).
        var top = new HBoxContainer();
        // The title page's Practice icon opens the practice list (v0.22), and its Edit this page; TEST
        // under DBG opens the same list.
        top.AddChild(Caption("PRACTICE", 24, Ink));
        _origin = Caption("", 15, Amber);
        _origin.Name = "Origin";
        _origin.ClipText = true;
        _origin.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _origin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(_origin);
        _savePreset = new Button { Name = "Save", Text = "Save" };
        _savePreset.Pressed += SavePreset;
        _saveAs = new Button { Name = "SaveAs", Text = "Save as…" };
        _saveAs.Pressed += AskPresetName;
        _deletePreset = new Button { Name = "Delete", Text = "Delete" };
        _deletePreset.Pressed += AskDeletePreset;
        _back = new Button { Name = "Back", Text = "Back (Esc)", TooltipText = "Back to the practice list" };
        _back.Pressed += Back;
        top.AddChild(_savePreset);
        top.AddChild(_saveAs);
        top.AddChild(_deletePreset);
        top.AddChild(_back);
        main.AddChild(top);

        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 8);
        main.AddChild(columns);
        BuildFightColumn(Column(columns, "1 · THE FIGHT", 1f));
        BuildTeamColumn(Column(columns, "2 · THE TEAM (up to 5, battle order)", 1.15f));
        BuildAroundColumn(Column(columns, "3 · AROUND THE FIGHT", 1f));

        // Bottom bar: what will happen, notes, the last result, FIGHT.
        var bottom = new PanelContainer();
        main.AddChild(bottom);
        var bottomRow = new HBoxContainer();
        bottomRow.AddThemeConstantOverride("separation", 12);
        bottom.AddChild(bottomRow);
        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bottomRow.AddChild(texts);
        _summary = Wrapping(14, Ink);
        _notes = Wrapping(13, Amber);
        _result = Wrapping(13, Good);
        texts.AddChild(_summary);
        texts.AddChild(_notes);
        texts.AddChild(_result);
        var buttons = new VBoxContainer();
        _fight = new Button { Name = "Fight", Text = "FIGHT", CustomMinimumSize = new Vector2(180, 48) };
        _fight.AddThemeFontSizeOverride("font_size", 22);
        _fight.Pressed += OnFight;
        _again = new Button { Text = "Fight again" };
        _again.Pressed += FightAgain;
        buttons.AddChild(_fight);
        buttons.AddChild(_again);
        bottomRow.AddChild(buttons);
    }

    private void BuildFightColumn(VBoxContainer c)
    {
        _place = Options("Outer realm", "Zone 6");
        Field(c, "Place", _place).Item1.ItemSelected += _ => Changed();
        _world = NewOptions();
        foreach (WorldDef world in WorldDef.Pool) AddOption(_world, $"{world.Name} ({world.Abbr})", world.Abbr);
        _outerOnly.Add(Field(c, "World", _world).Item2);
        _world.ItemSelected += _ => Changed();
        _level = NewOptions();
        for (int level = 1; level <= 6; level++) _level.AddItem($"{level} · {MissionTable.DifficultyName(level)}");
        _outerOnly.Add(Field(c, "Level", _level).Item2);
        _level.ItemSelected += _ => Changed();
        _band = Options(Bands);
        _outerOnly.Add(Field(c, "Band", _band).Item2);
        _band.ItemSelected += _ => Changed();
        _goal = Options("Collection", "Protect", "Destroy", "Slaughter", "Boss");
        _outerOnly.Add(Field(c, "Goal", _goal).Item2);
        _goal.ItemSelected += _ => Changed();
        _boss = NewOptions();
        AddOption(_boss, "The place's own", TestSetup.BossAuto);
        AddOption(_boss, "None (the placeholder boss)", TestSetup.BossPlaceholder);
        foreach (BossDef boss in BossTable.All) AddOption(_boss, $"{boss.DisplayName} · {RoleText(boss)}", boss.Id);
        Field(c, "Boss", _boss);
        _boss.ItemSelected += _ => OnBossChosen();
        _map = NewOptions();
        AddOption(_map, "Dealt as a run would deal it", MapDealt);
        AddOption(_map, "The legacy arena (no map)", MapLegacy);
        foreach (CombatMapSelection map in _maps) AddOption(_map, MapLabel(map), map.Document.Id);
        Field(c, "Map", _map);
        _map.ItemSelected += _ => Changed();
        _dealt = Wrapping(13, Good);
        Field(c, "", _dealt);
        _voidDrawn = new CheckBox { Text = "Drawn as the VOID left it" };
        _voidDrawn.Toggled += _ => Changed();
        _outerOnly.Add(Field(c, "", _voidDrawn).Item2);
        c.AddChild(new HSeparator());
        _levelInfo = Wrapping(13, Dim);
        c.AddChild(_levelInfo);
    }

    private void BuildTeamColumn(VBoxContainer c)
    {
        var openers = new ButtonGroup();
        for (int i = 0; i < _rows.Length; i++)
        {
            var row = new FighterRow();
            row.Who = NewOptions();
            AddOption(row.Who, "— empty —", "");
            foreach ((string id, _) in ProtagonistRoster.Entries) AddOption(row.Who, id, id);
            row.Who.ItemSelected += _ => Changed();
            row.Opens = new CheckBox { Text = "opens", ButtonGroup = openers };
            row.Opens.Toggled += _ => Changed();
            c.AddChild(Line(Caption($"#{i + 1}", 16, Accent), row.Who, row.Opens));

            var body = new VBoxContainer();
            row.Body = body;
            c.AddChild(body);
            var grid = new GridContainer { Columns = 4 };
            body.AddChild(grid);
            row.Hp = Spin(1, 100, 1);
            row.Atk = Spin(0, 9999, 1);
            row.Def = Spin(0, 9999, 1);
            row.MaxHp = Spin(-90, 1000, 1);
            row.Ult = Spin(0, 100, 1);
            row.Mushroom = Options("none", "Frail", "Swapped", "Fleet", "Springy");
            row.Mushroom.ItemSelected += _ => Changed();
            AddPairs(grid, ("HP %", row.Hp), ("ATK +", row.Atk), ("DEF +", row.Def), ("Max HP +%", row.MaxHp),
                ("Ult %", row.Ult), ("Mushroom", row.Mushroom));
            row.Held = ItemOptions("— holds nothing —");
            row.Held.ItemSelected += _ => Changed();
            body.AddChild(Line(Caption("Held", 13, Dim), row.Held));
            row.Advanced = new CheckButton { Text = "Advanced: cooldowns left" };
            body.AddChild(row.Advanced);
            var advanced = new GridContainer { Columns = 4, Visible = false };
            row.AdvancedGrid = advanced;
            row.Advanced.Toggled += on => advanced.Visible = on;
            row.ShiftCd = Spin(0, 120, 0.5);
            row.ECd = Spin(0, 120, 0.5);
            row.ItemSecs = Spin(0, 600, 1);
            row.ItemDays = Spin(0, 10, 1);
            AddPairs(advanced, ("Shift s", row.ShiftCd), ("E s", row.ECd), ("Item s", row.ItemSecs), ("Item days", row.ItemDays));
            body.AddChild(advanced);
            foreach (SpinBox spin in new[] { row.Hp, row.Atk, row.Def, row.MaxHp, row.Ult, row.ShiftCd, row.ECd, row.ItemSecs, row.ItemDays })
                spin.ValueChanged += _ => Changed();
            c.AddChild(new HSeparator());
            _rows[i] = row;
        }
    }

    private void BuildAroundColumn(VBoxContainer c)
    {
        _day = Spin(1, TestSetup.MaxDay, 1);
        _day.Name = "Day";
        _day.ValueChanged += _ => Changed();
        _dayInfo = Caption("", 13, Good);
        Field(c, "Day", Line(_day, _dayInfo));
        _foeLevel = NewOptions();
        _foeLevel.AddItem("From the day (zone 6: its node)");
        for (int level = 1; level <= 8; level++) _foeLevel.AddItem($"{level} · {FoeStats.DifficultyName(level)}");
        _foeLevel.ItemSelected += _ => Changed();
        Field(c, "Foe level", _foeLevel);
        _seed = new LineEdit { CustomMinimumSize = new Vector2(110, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _seed.TextChanged += _ => Changed();
        var roll = new Button { Text = "Roll" };
        roll.Pressed += () => { _seed.Text = DetRandom.NewSeed(); Changed(); };
        Field(c, "Seed", Line(_seed, roll));
        _nodeId = new LineEdit { PlaceholderText = "auto", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _nodeId.TextChanged += _ => Changed();
        _outerOnly.Add(Field(c, "Node id", _nodeId).Item2);

        c.AddChild(Caption("Backpack", 13, Dim));
        _backpack = new ItemList { CustomMinimumSize = new Vector2(0, 84), SelectMode = ItemList.SelectModeEnum.Single };
        _backpack.ItemSelected += _ => ShowEnchanted();
        c.AddChild(_backpack);
        _addItem = ItemOptions("+ add an item…");
        _addItem.ItemSelected += AddBackpackItem;
        var remove = new Button { Text = "Remove" };
        remove.Pressed += RemoveBackpackItem;
        _enchanted = new CheckBox { Text = "Enchanted" };
        _enchanted.TooltipText = "Enchanted with Possession by the Blessing of Shieldon: its passive works from the backpack.";
        _enchanted.Toggled += SetEnchanted;
        c.AddChild(Line(_addItem, remove, _enchanted));

        _law = NewOptions();
        AddOption(_law, "From the world", TestSetup.LawFromWorld);
        AddOption(_law, "None", TestSetup.LawNone);
        foreach (RealmLawDef law in RealmLawTable.All) AddOption(_law, $"{law.RealmName} · {law.Name} ({law.NameZh})", law.Id);
        _law.ItemSelected += _ => Changed();
        Field(c, "Realm law", _law);

        c.AddChild(new HSeparator());
        _zone6Box = new VBoxContainer();
        c.AddChild(_zone6Box);
        _zone6Box.AddChild(Line(Caption("Zone 6", 15, Accent), Caption("only for a fight in zone 6", 12, Dim)));
        _variant = NewOptions();
        foreach (Zone6VariantDef variant in Zone6Table.Variants) AddOption(_variant, $"{variant.Name} ({variant.NameZh})", variant.Id);
        _variant.ItemSelected += _ => { FillGates(); Changed(); };
        Field(_zone6Box, "Variant", _variant);
        _gate = NewOptions();
        _gate.ItemSelected += _ => Changed();
        Field(_zone6Box, "Fight", _gate);
        // The ladder's values (×0.8 a win, ×1.1 a loss: 0.64, 0.512, 0.88…) need three decimals;
        // the arrows still move by 0.05.
        _gravity = Spin(Zone6Table.GravityMin, Zone6Table.GravityMax, 0.001);
        _gravity.CustomArrowStep = 0.05;
        _gravity.ValueChanged += _ => Changed();
        Field(_zone6Box, "Gravity", Line(_gravity, Caption("Void Frontier", 12, Dim)));
        _zone6Box.AddChild(Caption("Seals in you (Avīci, 0–3)", 13, Dim));
        var seals = new GridContainer { Columns = 5 };
        _zone6Box.AddChild(seals);
        for (int i = 0; i < Zone6Table.Poisons.Length; i++) seals.AddChild(Caption(Zone6Table.Poisons[i].Name, 12, Dim));
        for (int i = 0; i < Zone6Table.Poisons.Length; i++)
        {
            _seals[i] = Spin(0, Zone6Table.SealStackCap, 1, 58);
            _seals[i].ValueChanged += _ => Changed();
            seals.AddChild(_seals[i]);
        }
        _zone6Box.AddChild(Caption("Powers sealed in Māra", 13, Dim));
        var mara = new GridContainer { Columns = 3 };
        _zone6Box.AddChild(mara);
        for (int i = 0; i < Zone6Table.Poisons.Length; i++)
        {
            _mara[i] = new CheckBox { Text = Zone6Table.Poisons[i].Name };
            _mara[i].Toggled += _ => Changed();
            mara.AddChild(_mara[i]);
        }
    }

    // ── Setup ⇄ controls ──────────────────────────────────────────────────────────────

    /// <summary>Shows <see cref="_setup"/> in every control.</summary>
    private void Fill()
    {
        _loading = true;
        TestSetup s = _setup;
        _place.Select(s.InZone6 ? 1 : 0);
        SelectMeta(_world, s.World);
        _level.Select(s.Level - 1);
        _band.Select(Math.Max(0, Array.IndexOf(Bands, s.Band)));
        _goal.Select((int)s.Goal);
        SelectMeta(_boss, s.BossId);
        SelectMeta(_map, s.MapMode switch
        {
            TestMapMode.Legacy => MapLegacy,
            TestMapMode.Picked => s.MapId,
            _ => MapDealt,
        });
        _voidDrawn.ButtonPressed = s.VoidDrawn;
        _day.Value = s.Day;
        _foeLevel.Select(s.FoeLevel);
        _seed.Text = s.Seed;
        _nodeId.Text = s.NodeId;
        SelectMeta(_law, s.Law);
        SelectMeta(_variant, s.Zone6Variant);
        FillGates();
        _gate.Select(Math.Clamp(s.Zone6Gate, 1, 6) - 1);
        _gravity.Value = s.Gravity;
        for (int i = 0; i < Zone6Table.Poisons.Length; i++)
        {
            string poison = Zone6Table.Poisons[i].Id;
            _seals[i].Value = s.Seals.TryGetValue(poison, out int stacks) ? stacks : 0;
            _mara[i].ButtonPressed = s.MaraSealed.Contains(poison);
        }
        for (int i = 0; i < _rows.Length; i++)
        {
            FighterRow row = _rows[i];
            TestFighter f = i < s.Team.Count ? s.Team[i] : null;
            SelectMeta(row.Who, f?.Id ?? "");
            row.Hp.Value = f?.HpPercent ?? 100f;
            row.Atk.Value = f?.BonusAtk ?? 0;
            row.Def.Value = f?.BonusDef ?? 0;
            row.MaxHp.Value = f?.MaxHpPoints ?? 0;
            row.Ult.Value = f?.UltPercent ?? 0f;
            row.Mushroom.Select(Math.Max(0, Array.IndexOf(Mushrooms, f?.Mushroom ?? "")));
            SelectMeta(row.Held, f?.HeldItemId ?? "");
            row.ShiftCd.Value = f?.ShiftCdLeft ?? 0f;
            row.ECd.Value = f?.ESkillCdLeft ?? 0f;
            row.ItemSecs.Value = f?.HeldItemSecondsLeft ?? 0f;
            row.ItemDays.Value = f?.HeldItemDaysLeft ?? 0;
        }
        _rows[Math.Clamp(s.Opener, 0, _rows.Length - 1)].Opens.ButtonPressed = true;
        FillBackpack();
        _loading = false;
        Refresh();
    }

    /// <summary>The setup as the controls hold it, leaving the one on screen alone — what the check
    /// reads to prove that showing a setup loses nothing.</summary>
    public TestSetup ReadBack()
    {
        TestSetup kept = _setup;
        _setup = kept.Clone();
        ReadControls();
        TestSetup read = _setup;
        _setup = kept;
        return read;
    }

    /// <summary>Reads every control back into <see cref="_setup"/>.</summary>
    private void ReadControls()
    {
        TestSetup s = _setup;
        s.Place = _place.Selected == 1 ? TestPlace.Zone6 : TestPlace.Outer;
        s.World = Meta(_world);
        s.Level = _level.Selected + 1;
        s.Band = Bands[Math.Max(0, _band.Selected)];
        s.Goal = (MissionType)Math.Max(0, _goal.Selected);
        s.BossId = Meta(_boss);
        string map = Meta(_map);
        s.MapMode = map == MapDealt ? TestMapMode.Dealt : map == MapLegacy ? TestMapMode.Legacy : TestMapMode.Picked;
        s.MapId = s.MapMode == TestMapMode.Picked ? map : "";
        s.VoidDrawn = _voidDrawn.ButtonPressed;
        s.Day = (int)_day.Value;
        s.FoeLevel = Math.Max(0, _foeLevel.Selected);
        s.Seed = _seed.Text;
        s.NodeId = _nodeId.Text.Trim();
        s.Law = Meta(_law);
        s.Zone6Variant = Meta(_variant);
        s.Zone6Gate = Math.Max(0, _gate.Selected) + 1;
        s.Gravity = (float)_gravity.Value;
        s.Seals.Clear();
        s.MaraSealed.Clear();
        for (int i = 0; i < Zone6Table.Poisons.Length; i++)
        {
            if (_seals[i].Value > 0) s.Seals[Zone6Table.Poisons[i].Id] = (int)_seals[i].Value;
            if (_mara[i].ButtonPressed) s.MaraSealed.Add(Zone6Table.Poisons[i].Id);
        }
        s.Team.Clear();
        s.Opener = 0;
        for (int i = 0; i < _rows.Length; i++)
        {
            FighterRow row = _rows[i];
            if (row.Opens.ButtonPressed) s.Opener = i;
            s.Team.Add(new TestFighter
            {
                Id = Meta(row.Who),
                HpPercent = (float)row.Hp.Value,
                BonusAtk = (int)row.Atk.Value,
                BonusDef = (int)row.Def.Value,
                MaxHpPoints = (int)row.MaxHp.Value,
                UltPercent = (float)row.Ult.Value,
                Mushroom = Mushrooms[Math.Max(0, row.Mushroom.Selected)],
                HeldItemId = Meta(row.Held),
                ShiftCdLeft = (float)row.ShiftCd.Value,
                ESkillCdLeft = (float)row.ECd.Value,
                HeldItemSecondsLeft = (float)row.ItemSecs.Value,
                HeldItemDaysLeft = (int)row.ItemDays.Value,
            });
        }
        // The backpack is edited in place (its buttons), never read back from the list.
    }

    private void Changed()
    {
        if (_loading) return;
        ReadControls();
        Refresh();
    }

    /// <summary>Choosing a boss sets the goal and the level to its node's, and a zone-6 boss
    /// takes the place to its gate (§4.4). Everything else keeps its value.</summary>
    private void OnBossChosen()
    {
        if (_loading) return;
        ReadControls();
        if (BossTable.TryGet(_setup.BossId, out BossDef boss))
        {
            if (boss.Role == BossRole.Realm)
            {
                _setup.Place = TestPlace.Outer;
                _setup.Goal = MissionType.Boss;
                _setup.Level = 4;
            }
            else if (Zone6Table.Variant(boss.Zone6Variant) is { } variant)
            {
                _setup.Place = TestPlace.Zone6;
                _setup.Zone6Variant = variant.Id;
                int slot = Array.IndexOf(variant.MiniBossIds, boss.Id);
                _setup.Zone6Gate = boss.Role == BossRole.Zone6Final || slot < 0 ? 6 : slot + 1;
            }
        }
        else if (_setup.BossId == TestSetup.BossPlaceholder && !_setup.InZone6) _setup.Goal = MissionType.Boss;
        Fill();
    }

    private void FillGates()
    {
        int keep = Math.Max(0, _gate.Selected);
        _gate.Clear();
        Zone6VariantDef variant = Zone6Table.Variant(Meta(_variant));
        for (int i = 0; i < 5; i++)
            _gate.AddItem($"Gate {i + 1} · {BossName(variant?.MiniBossIds[i])}");
        _gate.AddItem($"The core · {BossName(variant?.FinalBossId)}");
        _gate.Select(Math.Min(keep, _gate.ItemCount - 1));
    }

    // ── Backpack ──────────────────────────────────────────────────────────────────────

    private void FillBackpack()
    {
        int keep = _backpack.GetSelectedItems().Length > 0 ? _backpack.GetSelectedItems()[0] : -1;
        _backpack.Clear();
        foreach (TestBackpackItem item in _setup.Backpack)
            _backpack.AddItem(ItemCatalog.DisplayName(item.Id) + (item.Enchanted ? "  (enchanted)" : ""));
        if (keep >= 0 && keep < _backpack.ItemCount) _backpack.Select(keep);
        ShowEnchanted();
    }

    private void AddBackpackItem(long index)
    {
        string id = Meta(_addItem);
        _addItem.Select(0);
        if (string.IsNullOrEmpty(id)) return;
        _setup.Backpack.Add(new TestBackpackItem { Id = id });
        FillBackpack();
        _backpack.Select(_backpack.ItemCount - 1);
        ShowEnchanted();
        Refresh();
    }

    private void RemoveBackpackItem()
    {
        int[] selected = _backpack.GetSelectedItems();
        if (selected.Length == 0 || selected[0] >= _setup.Backpack.Count) return;
        _setup.Backpack.RemoveAt(selected[0]);
        FillBackpack();
        Refresh();
    }

    private void SetEnchanted(bool on)
    {
        if (_loading) return;
        int[] selected = _backpack.GetSelectedItems();
        if (selected.Length == 0 || selected[0] >= _setup.Backpack.Count) return;
        _setup.Backpack[selected[0]].Enchanted = on;
        _backpack.SetItemText(selected[0], ItemCatalog.DisplayName(_setup.Backpack[selected[0]].Id) + (on ? "  (enchanted)" : ""));
        Refresh();
    }

    private void ShowEnchanted()
    {
        int[] selected = _backpack.GetSelectedItems();
        bool any = selected.Length > 0 && selected[0] < _setup.Backpack.Count;
        bool was = _loading;
        _loading = true;
        _enchanted.Disabled = !any;
        _enchanted.ButtonPressed = any && _setup.Backpack[selected[0]].Enchanted;
        _loading = was;
    }

    // ── What the page says ────────────────────────────────────────────────────────────

    private void Refresh()
    {
        TestSetup s = _setup;
        bool zone6 = s.InZone6;
        foreach (Control control in _outerOnly) SetEnabled(control, !zone6);
        SetEnabled(_zone6Box, zone6);
        _zone6Box.Modulate = new Color(1f, 1f, 1f, zone6 ? 1f : 0.45f);
        foreach (FighterRow row in _rows)
        {
            bool fielded = Meta(row.Who).Length > 0;
            row.Body.Visible = fielded;
            row.Opens.Visible = fielded;
        }

        int foeLevel = FoeLevelOf(s);
        _dayInfo.Text = $"→ foe level {foeLevel} · {FoeStats.DifficultyName(foeLevel)}";
        _levelInfo.Text = LevelBrings(s, foeLevel);
        _dealt.Text = "→ " + MapWord(s);

        string boss = BossWord(s);
        string rules = RulesWord(s);
        _summary.Text = $"This fight:  {FoeStats.DifficultyName(foeLevel)} {MissionTable.DifficultyName(s.EffectiveLevel)} — {s.EffectiveGoal}"
            + (boss.Length > 0 ? $" · {boss}" : "")
            + $" · {MapWord(s)} · day {s.Day} · seed {s.Seed} · node {s.EffectiveNodeId}"
            + (rules.Length > 0 ? $" · {rules}" : "");
        List<string> notes = Notes(s);
        string refusal = s.Refusal();
        if (refusal != null) notes.Insert(0, refusal);
        _notes.Text = notes.Count == 0 ? "" : "Note: " + string.Join("\nNote: ", notes);
        _notes.Visible = notes.Count > 0;
        _fight.Disabled = refusal != null || _leaving;
        _again.Disabled = RunState.Instance?.LastTestResult?.Setup == null;
        // Save always does something: over the player's own battle, or a new one of theirs (never a
        // shipped file). Only the player's own can be deleted.
        _deletePreset.Disabled = TestingSession.Source != PracticeSource.Mine;
    }

    /// <summary>The line beside the title: what is being edited, and what Save will do with it.</summary>
    private void ShowOrigin()
    {
        string name = TestingSession.PresetName;
        _origin.Text = TestingSession.Source switch
        {
            PracticeSource.Shipped => $"· {name} — shipped: Save keeps your own copy",
            PracticeSource.Mine => $"· {name} — your battle",
            PracticeSource.LastFight => "· the last fight",
            _ => "· a new battle",
        };
        _origin.TooltipText = _origin.Text;
        _savePreset.TooltipText = TestingSession.Source == PracticeSource.Mine
            ? $"Save over your battle “{name}”"
            : "Save as a battle of your own (it shows on the practice list)";
        Refresh();
    }

    private void ShowLastResult()
    {
        TestResult result = RunState.Instance?.LastTestResult;
        _result.Visible = result != null;
        if (result == null) return;
        _result.Text = "Last test fight:  " + result.Describe();
        _result.AddThemeColorOverride("font_color", result.Good ? Good : result.Outcome == TestOutcome.Abandoned ? Dim : Bad);
        _again.Disabled = result.Setup == null;
    }

    private static int FoeLevelOf(TestSetup s) =>
        s.FoeLevel > 0 ? s.FoeLevel
        : s.InZone6 ? (s.EffectiveLevel >= 6 ? 8 : 7)
        : FoeStats.LevelForDay(s.Day);

    private static string LevelBrings(TestSetup s, int foeLevel)
    {
        int level = s.EffectiveLevel;
        FoeStats.LevelStats stats = FoeStats.ForLevel(foeLevel);
        string foes = $"Foes at level {foeLevel}: HP ×{stats.HpMult:0.#}, ATK ×{stats.AtkMult:0.#}, speed ×{stats.SpdMult:0.#}.";
        string goal = s.EffectiveGoal switch
        {
            MissionType.Boss => $"Boss timer {MissionTable.BossTimeLimit(level):0} s" + (level >= 6 ? "; a win is the run's victory." : level == 5 ? "; a loss here is survivable." : "."),
            MissionType.Collection => $"Collect {MissionTable.CollectionCores(level)} wonder cores in {MissionTable.TimeLimit(level):0} s.",
            MissionType.Protect => $"Protect the core ({MissionTable.ProtectCoreHp(level):0} HP) for {MissionTable.ProtectDuration(level):0} s.",
            MissionType.Destroy => $"Destroy {MissionTable.DestroyObjectives(level)} objectives of {MissionTable.DestroyObjectiveHp(level):0} HP in {MissionTable.TimeLimit(level):0} s.",
            MissionType.Slaughter => $"Clear {MissionTable.SlaughterWaves(level)} waves in {MissionTable.TimeLimit(level):0} s.",
            _ => "",
        };
        return goal + "\n" + foes;
    }

    private string MapWord(TestSetup s)
    {
        if (s.MapMode == TestMapMode.Legacy) return "the legacy arena";
        if (s.MapMode == TestMapMode.Picked)
            return FindMap(s.MapId) is { } picked ? picked.Document.Name : $"'{s.MapId}' (not found)";
        CombatMapSelection dealt = DealtMap(s);
        return dealt == null ? "nothing matches: the legacy arena" : $"{dealt.Document.Name} (dealt)";
    }

    /// <summary>What a run would deal this place — the run's own rule (<see cref="RunState.DealCombatMap"/>),
    /// asked again only when something it depends on changes.</summary>
    private CombatMapSelection DealtMap(TestSetup s)
    {
        string key = $"{s.Place}|{s.World}|{s.Level}|{s.Band}|{s.Goal}|{s.Seed}|{s.EffectiveNodeId}|{s.Zone6Variant}|{s.Zone6Gate}";
        if (key == _dealtKey) return _dealtMap;
        _dealtKey = key;
        MapNode node = RunState.TestNodeFor(s);
        _dealtMap = RunState.DealCombatMap(s.Seed, node, WorldDef.PoolAbbrs(), Zone6Table.Variant(s.Zone6Variant), node.Mission, node.Terrain);
        return _dealtMap;
    }

    private static string BossWord(TestSetup s)
    {
        if (s.EffectiveGoal != MissionType.Boss) return "";
        if (s.BossId == TestSetup.BossPlaceholder) return "the placeholder boss";
        if (BossTable.TryGet(s.BossId, out BossDef named)) return named.DisplayName;
        if (s.InZone6)
        {
            Zone6VariantDef variant = Zone6Table.Variant(s.Zone6Variant);
            return BossName(s.Zone6Gate >= 6 ? variant?.FinalBossId : variant?.MiniBossIds[Math.Clamp(s.Zone6Gate, 1, 5) - 1]);
        }
        return s.Level == 4 ? BossTable.ForWorld(s.World)?.DisplayName ?? "the placeholder boss" : "the placeholder boss";
    }

    private static string RulesWord(TestSetup s)
    {
        var parts = new List<string>();
        RealmLawDef law = s.Law == TestSetup.LawNone ? null
            : s.Law == TestSetup.LawFromWorld ? (s.InZone6 ? null : RealmLawTable.ForWorld(s.World))
            : FindLaw(s.Law);
        if (law != null) parts.Add($"{law.RealmName}'s {law.Name}");
        if (s.InZone6)
        {
            Zone6VariantDef variant = Zone6Table.Variant(s.Zone6Variant);
            if (variant != null) parts.Add(variant.Name);
            if (variant?.Id == Zone6Table.VoidFrontierId) parts.Add($"gravity ×{s.Gravity:0.00}");
            int seals = 0;
            foreach (int stacks in s.Seals.Values) seals += stacks;
            if (seals > 0) parts.Add($"{seals} seal stack(s) in you");
            if (s.MaraSealed.Count > 0) parts.Add($"{s.MaraSealed.Count} power(s) sealed in Māra");
        }
        return string.Join(", ", parts);
    }

    private List<string> Notes(TestSetup s)
    {
        var notes = new List<string>();
        if (s.MapMode == TestMapMode.Picked)
        {
            CombatMapSelection picked = FindMap(s.MapId);
            if (picked == null) notes.Add($"The map '{s.MapId}' is gone or unfinished: FIGHT will refuse it.");
            // The deal's own rule: a zone-6 gate is dealt an ordinary map, the core its variant's arena.
            else if (!PracticePresets.MapServes(s, picked.Document)) notes.Add(PracticePresets.MapMismatch(s, picked.Document));
        }
        else if (s.MapMode == TestMapMode.Dealt && DealtMap(s) == null)
            notes.Add("No map matches this place: the legacy arena opens, as in a run.");
        if (!s.InZone6 && s.Goal != MissionType.Boss && s.BossId != TestSetup.BossAuto)
            notes.Add("A boss fights only in a Boss goal: set the goal to Boss.");
        if (!s.InZone6 && BossTable.TryGet(s.BossId, out BossDef boss) && boss.Role != BossRole.Realm)
            notes.Add($"{boss.DisplayName} is a zone-6 boss: here it fights without its variant's rules.");
        if (!s.InZone6 && s.Goal != MissionType.Boss && (s.Level == 4 || s.Level == 6))
            notes.Add($"LV{s.Level} is a boss level in a run: this goal takes LV1's numbers.");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (TestFighter f in s.Team)
        {
            if (string.IsNullOrEmpty(f.Id)) continue;
            if (!seen.Add(f.Id)) { notes.Add($"{f.Id} is in two slots: only the first fights."); continue; }
            if (ItemCatalog.TryGet(f.HeldItemId, out ItemDef held) && held.Domain == ItemDomain.Exploration)
                notes.Add($"{held.DisplayName} (held by {f.Id}) is for the overworld: it does nothing in a fight.");
        }
        return notes;
    }

    // ── Save, FIGHT, Back ─────────────────────────────────────────────────────────────

    /// <summary>Save: over the player's own battle; anything else — a shipped battle, the last fight, a
    /// new one — is saved as a battle of the player's own, under a name they give (§6). The store
    /// writes only in its own folder: a shipped battle's file is never written.</summary>
    private void SavePreset()
    {
        string name = TestingSession.PresetName;
        if (TestingSession.Source != PracticeSource.Mine || name.Length == 0) { AskPresetName(); return; }
        ReadControls();
        if (!TestSetupStore.SavePreset(name, _setup, out string error)) ShowError(error);
        else ShowSaid($"Saved your battle “{name}”.");
    }

    private void AskPresetName()
    {
        bool shipped = TestingSession.Source == PracticeSource.Shipped;
        var dialog = new ConfirmationDialog
        {
            Name = "PresetNameDialog",
            Title = shipped ? "Save your own copy" : "Save as your own battle",
            OkButtonText = "Save",
        };
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 6);
        dialog.AddChild(body);
        if (shipped) body.AddChild(Caption("The shipped battle stays as it is: this keeps a battle of your own.", 13, Dim));
        var name = new LineEdit { Name = "PresetName", PlaceholderText = "A name, e.g. PumpKing vs Pome", CustomMinimumSize = new Vector2(380, 0) };
        name.Text = TestingSession.Source is PracticeSource.Mine or PracticeSource.Shipped ? TestingSession.PresetName : "";
        body.AddChild(name);
        dialog.RegisterTextEnter(name);
        dialog.Confirmed += () =>
        {
            ReadControls();
            string chosen = name.Text.Trim();
            if (!TestSetupStore.SavePreset(chosen, _setup, out string error)) ShowError(error);
            else
            {
                // From now on this page edits the player's own battle: Save writes over it.
                TestingSession.Source = PracticeSource.Mine;
                TestingSession.PresetName = chosen;
                ShowOrigin();
                ShowSaid($"Saved your battle “{chosen}”: it waits on the practice list.");
            }
            dialog.QueueFree();
        };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered();
        name.GrabFocus();
    }

    private void AskDeletePreset()
    {
        string name = TestingSession.PresetName;
        if (TestingSession.Source != PracticeSource.Mine || name.Length == 0) return;
        var dialog = new ConfirmationDialog
        {
            Name = "DeleteDialog",
            Title = "Delete your battle",
            DialogText = $"Delete your battle “{name}”? The setup on screen stays.",
            OkButtonText = "Delete",
        };
        dialog.Confirmed += () =>
        {
            TestSetupStore.DeletePreset(name);
            TestingSession.Source = PracticeSource.New;
            TestingSession.PresetName = "";
            ShowOrigin();
            ShowSaid($"Deleted your battle “{name}”.");
            dialog.QueueFree();
        };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered();
    }

    /// <summary>FIGHT: the setup on screen becomes the sandbox run and its fight (§5.2). Back from the
    /// fight this page shows it again, from the same source.</summary>
    public void OnFight()
    {
        if (_fight.Disabled) return;
        ReadControls();
        TestingSession.Current = _setup.Clone();
        if (RunState.Instance == null) { ShowError("The run state is missing: the game was not started normally."); return; }
        if (!RunState.Instance.BeginTestFight(_setup, out string error)) ShowError(error);
        else
        {
            _leaving = true;
            _fight.Disabled = true;   // the arena is on its way; one press is one fight
        }
    }

    private void FightAgain()
    {
        TestSetup last = RunState.Instance?.LastTestResult?.Setup;
        if (last == null) return;
        _setup = last.Clone();
        Fill();
        OnFight();
    }

    /// <summary>Back: to the practice list, leaving no test run behind (§5.5); the list's Back goes on
    /// to the title page.</summary>
    public void Back()
    {
        if (_leaving) return;
        _leaving = true;
        RunState.Instance?.LeaveTesting();
        TestingSession.Clear();
        GetTree().ChangeSceneToFile(RunState.PracticeScenePath);
    }

    private void ShowError(string text)
    {
        _notes.Visible = true;
        _notes.Text = text;
    }

    private void ShowSaid(string text)
    {
        _result.Visible = true;
        _result.Text = text;
        _result.AddThemeColorOverride("font_color", Good);
    }

    // ── Small helpers ─────────────────────────────────────────────────────────────────

    private CombatMapSelection FindMap(string id)
    {
        foreach (CombatMapSelection map in _maps)
            if (map.Document.Id == id) return map;
        return null;
    }

    private static RealmLawDef FindLaw(string id)
    {
        foreach (RealmLawDef law in RealmLawTable.All)
            if (string.Equals(law.Id, id, StringComparison.OrdinalIgnoreCase)) return law;
        return null;
    }

    private static string BossName(string id) => BossTable.TryGet(id ?? "", out BossDef def) ? def.DisplayName : "—";

    private static string RoleText(BossDef boss) => boss.Role switch
    {
        BossRole.Realm => "realm boss",
        BossRole.Zone6Final => (Zone6Table.Variant(boss.Zone6Variant)?.Name ?? "zone 6") + " core",
        _ => (Zone6Table.Variant(boss.Zone6Variant)?.Name ?? "zone 6") + " gate",
    };

    private static string MapLabel(CombatMapSelection map)
    {
        MapDocument doc = map.Document;
        string world = doc.Worlds is { Count: > 0 } ? string.Join("/", doc.Worlds) : doc.World ?? "";
        string goals = doc.Goals is { Count: > 0 } ? string.Join(", ", doc.Goals) : "any goal";
        return $"{doc.Name} · {world} · {goals}" + (CombatMapCatalog.IsShipped(map) ? "" : " · yours");
    }

    private static VBoxContainer Column(HBoxContainer parent, string title, float ratio)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio };
        parent.AddChild(panel);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(scroll);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(column);
        column.AddChild(Caption(title, 15, Accent));
        return column;
    }

    /// <summary>A labelled row; returns the control and the row (to grey it out as one).</summary>
    private static (T, HBoxContainer) Field<T>(VBoxContainer parent, string label, T control) where T : Control
    {
        Label caption = Caption(label, 13, Dim);
        caption.CustomMinimumSize = new Vector2(74, 0);
        control.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        HBoxContainer row = Line(caption, control);
        parent.AddChild(row);
        return (control, row);
    }

    private static HBoxContainer Line(params Control[] children)
    {
        var line = new HBoxContainer();
        foreach (Control child in children) line.AddChild(child);
        return line;
    }

    private static void AddPairs(GridContainer grid, params (string Label, Control Control)[] pairs)
    {
        foreach ((string label, Control control) in pairs)
        {
            grid.AddChild(Caption(label, 13, Dim));
            grid.AddChild(control);
        }
    }

    private static Label Caption(string text, int size = 14, Color? color = null)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Ink);
        return label;
    }

    private static Label Wrapping(int size, Color color)
    {
        Label label = Caption("", size, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return label;
    }

    private static SpinBox Spin(double min, double max, double step, float width = 76)
    {
        return new SpinBox { MinValue = min, MaxValue = max, Step = step, CustomMinimumSize = new Vector2(width, 0) };
    }

    /// <summary>A dropdown that never widens its column to its longest entry (a map's name would
    /// push the page off the screen); long entries end in an ellipsis.</summary>
    private static OptionButton NewOptions(float minWidth = 0f) => new()
    {
        FitToLongestItem = false,
        ClipText = true,
        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        CustomMinimumSize = new Vector2(minWidth, 0),
    };

    private static OptionButton Options(params string[] items)
    {
        OptionButton options = NewOptions();
        foreach (string item in items) options.AddItem(item);
        return options;
    }

    private static OptionButton ItemOptions(string none)
    {
        OptionButton options = NewOptions();
        AddOption(options, none, "");
        var defs = new List<ItemDef>(ItemCatalog.Entries);
        defs.Sort(ItemCatalog.CompareForDisplay);
        foreach (ItemDef def in defs) AddOption(options, $"{def.DisplayName} · {def.Domain}", def.Id);
        return options;
    }

    private static void AddOption(OptionButton options, string text, string meta)
    {
        options.AddItem(text);
        options.SetItemMetadata(options.ItemCount - 1, meta ?? "");
    }

    private static string Meta(OptionButton options) =>
        options.Selected < 0 ? "" : options.GetItemMetadata(options.Selected).AsString();

    private static void SelectMeta(OptionButton options, string meta)
    {
        for (int i = 0; i < options.ItemCount; i++)
            if (options.GetItemMetadata(i).AsString() == (meta ?? "")) { options.Select(i); return; }
        options.Select(0);
    }

    private static void SetEnabled(Node node, bool on)
    {
        switch (node)
        {
            case BaseButton button: button.Disabled = !on; break;
            case SpinBox spin: spin.Editable = on; break;
            case LineEdit line: line.Editable = on; break;
        }
        foreach (Node child in node.GetChildren()) SetEnabled(child, on);
    }
}
