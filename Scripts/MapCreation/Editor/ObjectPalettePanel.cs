namespace Fableland.MapCreation.Editor;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// MapObjects.gdd §10a — the object palette (the object library), in the bottom dock while the
/// Objects tool is active; the dock then sits between the tool rail and the right panel and is
/// taller (drag ⇕ to resize). Left: the realm, and the places to browse — the owner's favourites
/// and recent kinds, everything, each area of the realm (shore, harbour, …), the shared markers and
/// greyboxes, and the tile kinds apart. Right: a search across names, ids, tags and families, quick
/// filters by what a kind does, and the kinds grouped by area and category. A family is one tile
/// (its variants behind ▾ or a right-click); a tile shows the art, the name, the size in metres and
/// dots for what it does. Hovering a tile shows it large with its colliders drawn. A click arms the
/// kind for placing (click it again, or Esc, to put it down); placing is the Objects tool's, as before.
/// </summary>
public sealed class ObjectPalettePanel
{
    public const float DefaultDockHeight = 300f;
    public const float MinDockHeight = 150f;
    private const string PrefsFile = "user://object_library.json";
    private const float TileW = 100f, TileH = 100f;

    private readonly EditorState _state;
    private readonly Control _container;
    private readonly Action<ObjectKind> _openStudio;
    private readonly Action _dockResized;
    private readonly string _prefsPath;

    private HBoxContainer _root;
    private OptionButton _realm;
    private readonly List<string> _realmIds = new();
    private ItemList _places;
    private List<LibraryPlace> _placeList = new();
    private OptionButton _tileSet;
    private readonly List<string> _tileSetIds = new();
    private LineEdit _search;
    private Label _count;
    private readonly List<(ObjectFactFilter Filter, Button Button)> _filterButtons = new();
    private Button _clearFilters;
    private Button _snap;
    private Button _play;
    private HSlider _scrub;
    private MotionPreviewClock _clock;
    private VBoxContainer _sections;
    private readonly Dictionary<string, (Button Tile, LibraryEntry Entry)> _tiles = new();
    private bool _resizing;

    private PanelContainer _preview;
    private ObjectKindPicture _previewPicture;
    private Label _previewTitle;
    private Label _previewInfo;
    private RichTextLabel _previewFacts;
    private Label _previewMore;

    private PanelContainer _variants;
    private HBoxContainer _variantRow;
    private string _variantsFamily;

    /// <summary>The owner's palette memory (favourites, recent, chosen variants, dock height).</summary>
    public ObjectLibraryPrefs Prefs { get; }

    /// <summary>What the palette shows now (the checks read it).</summary>
    public IReadOnlyList<LibrarySection> Sections { get; private set; } = Array.Empty<LibrarySection>();

    public float DockHeight => Prefs.DockHeight >= MinDockHeight ? Prefs.DockHeight : DefaultDockHeight;
    public string Realm => _realmIds.Count == 0 ? null : _realmIds[Math.Max(0, _realm.Selected)];
    public LibraryPlace Place => _placeList.Count == 0 ? null : _placeList[Math.Clamp(SelectedPlace(), 0, _placeList.Count - 1)];
    public IReadOnlyList<LibraryPlace> Places => _placeList;

    /// <summary>The kind the large preview shows, or null when it is hidden.</summary>
    public ObjectKind PreviewKind => _preview != null && _preview.Visible ? _previewPicture.Kind : null;

    /// <summary>The family whose variant strip is open, or null.</summary>
    public string OpenVariantsFamily => _variants != null && _variants.Visible ? _variantsFamily : null;

    public ObjectPalettePanel(EditorState state, Control container, Action<ObjectKind> openStudio, Action dockResized = null)
    {
        _state = state;
        _container = container;
        _openStudio = openStudio;
        _dockResized = dockResized;
        _prefsPath = ProjectSettings.GlobalizePath(PrefsFile);
        Prefs = ObjectLibraryPrefs.Load(_prefsPath);
        Build();
        _state.StateChanged += Refresh;
    }

    // ------------------------------------------------------------------ building

    private void Build()
    {
        _root = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, Visible = false };
        _root.AddThemeConstantOverride("separation", 6);
        _container.AddChild(_root);

        // Left: the realm and the places to browse.
        var side = new VBoxContainer { CustomMinimumSize = new Vector2(168f, 0f) };
        _root.AddChild(side);
        var head = new HBoxContainer();
        side.AddChild(head);
        var grip = new Label
        {
            Text = "⇕",
            TooltipText = "Drag up or down to make the object dock taller or shorter",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.Vsize,
            CustomMinimumSize = new Vector2(16f, 0f),
        };
        grip.GuiInput += OnGripInput;
        head.AddChild(grip);
        _realm = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None, ClipText = true };
        head.AddChild(_realm);
        FillRealms();
        _realm.ItemSelected += _ => { Prefs.Realm = Realm; FillPlaces(); SavePrefs(); Rebuild(); };

        _places = new ItemList { SizeFlagsVertical = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None, SameColumnWidth = true };
        _places.AddThemeFontSizeOverride("font_size", 13);
        _places.ItemSelected += _ => { Prefs.Place = Place?.Key; SavePrefs(); SyncTileSetPicker(); Rebuild(); };
        side.AddChild(_places);
        _tileSet = new OptionButton { FocusMode = Control.FocusModeEnum.None, Visible = false, ClipText = true, TooltipText = "The tile set whose tile kinds are shown" };
        foreach (TileSets.Info info in TileSets.All)
        {
            if (!HasTiles(info.Id)) continue;
            _tileSet.AddItem(info.DisplayName);
            _tileSetIds.Add(info.Id);
        }
        _tileSet.ItemSelected += _ => Rebuild();
        side.AddChild(_tileSet);

        _root.AddChild(new VSeparator());

        // Right: search, tools, filters, the tiles.
        var main = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation", 3);
        _root.AddChild(main);
        var top = new HBoxContainer();
        main.AddChild(top);
        _search = new LineEdit
        {
            PlaceholderText = "search names, ids, tags, families…",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true,
            TooltipText = "Every word must match a name, id, tag, family, category or area; a search looks through every area",
        };
        _search.TextChanged += _ => Rebuild();
        top.AddChild(_search);
        _count = new Label { CustomMinimumSize = new Vector2(70f, 0f), HorizontalAlignment = HorizontalAlignment.Right };
        _count.AddThemeFontSizeOverride("font_size", 11);
        top.AddChild(_count);
        _snap = new Button { FocusMode = Control.FocusModeEnum.None, TooltipText = "Snap step (cycles): off · 1 px · ¼ m · ½ m · 1 m" };
        _snap.Pressed += () =>
        {
            _state.ObjectSnapIndex = (_state.ObjectSnapIndex + 1) % ObjectEditing.SnapSteps.Length;
            _state.RaiseStateChanged();
        };
        top.AddChild(_snap);
        var studio = new Button { Text = "⚙", FocusMode = Control.FocusModeEnum.None, TooltipText = "Collider studio: draw the colliders of the armed kind (or of the selected object's kind) — MapObjects.gdd §11" };
        studio.Pressed += () =>
        {
            string id = _state.ObjectBrushKind;
            if (id == null && _state.SelectedObjects() is { Count: 1 } one) id = one[0].Kind;
            if (id != null && ObjectKindRegistry.TryGet(id, out ObjectKind kind)) _openStudio?.Invoke(kind);
        };
        top.AddChild(studio);
        // The motion preview (§10): scrub fight time, or play it, to see every motion on the map.
        _play = new Button { Text = "▶", ToggleMode = true, FocusMode = Control.FocusModeEnum.None, TooltipText = "Play the map's motion (a click on the canvas stops it at rest)" };
        _play.Toggled += on => { _state.MotionPlaying = on; _state.RaiseStateChanged(); };
        top.AddChild(_play);
        _scrub = new HSlider { MinValue = 0, MaxValue = 60, Step = 0.05, CustomMinimumSize = new Vector2(80f, 0f), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, FocusMode = Control.FocusModeEnum.None, TooltipText = "fight time, s" };
        _scrub.ValueChanged += v => { _state.MotionTime = v; _state.RaiseStateChanged(); };
        top.AddChild(_scrub);
        _clock = new MotionPreviewClock { State = _state };
        _root.AddChild(_clock);

        var filters = new HFlowContainer();
        filters.AddThemeConstantOverride("h_separation", 2);
        filters.AddThemeConstantOverride("v_separation", 2);
        main.AddChild(filters);
        foreach (ObjectFactFilter f in ObjectFacts.Filters)
        {
            var b = new Button { Text = f.Label, ToggleMode = true, Icon = Dot(f.Color), TooltipText = f.Tip, FocusMode = Control.FocusModeEnum.None };
            b.AddThemeFontSizeOverride("font_size", 11);
            b.AddThemeConstantOverride("h_separation", 3);
            Compact(b);
            b.Toggled += _ => Rebuild();
            filters.AddChild(b);
            _filterButtons.Add((f, b));
        }
        _clearFilters = new Button { Text = "✕", Flat = true, FocusMode = Control.FocusModeEnum.None, TooltipText = "Clear the filters" };
        _clearFilters.Pressed += ClearFilters;
        filters.AddChild(_clearFilters);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        main.AddChild(scroll);
        _sections = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _sections.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(_sections);

        BuildPreview();
        BuildVariantStrip();
        SelectRealm(Prefs.Realm, rebuild: false);
        FillPlaces();
        Rebuild();
    }

    private void FillRealms()
    {
        _realm.Clear();
        _realmIds.Clear();
        var names = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (CatalogueRealm r in ObjectCatalogue.Realms)
            if (r.Id != ObjectCatalogue.SharedRealm) names[r.Id] = r.Name;
        foreach (TileSets.Info info in TileSets.All)
            if (info.Id != TileSets.Core && !names.ContainsKey(info.Id) && HasTiles(info.Id))
                names[info.Id] = info.DisplayName;
        foreach ((string id, string name) in names) { _realm.AddItem(name); _realmIds.Add(id); }
        if (_realmIds.Count == 0) { _realm.AddItem("Shared"); _realmIds.Add(ObjectCatalogue.SharedRealm); }
    }

    private void FillPlaces()
    {
        string keep = Place?.Key ?? Prefs.Place;
        _placeList = ObjectLibrary.PlacesFor(Realm);
        _places.Clear();
        foreach (LibraryPlace p in _placeList) _places.AddItem(p.Title);
        int at = _placeList.FindIndex(p => p.Key == keep);
        if (at < 0) at = Math.Max(0, _placeList.FindIndex(p => p.Kind == LibraryPlaceKind.All));
        _places.Select(at);
        SyncTileSetPicker();
    }

    private static bool HasTiles(string tileSet)
    {
        foreach (TileDef d in TileRegistry.All) if (d.TileSet == tileSet && d.Category != TileCategory.Rule) return true;
        return false;
    }

    private int SelectedPlace() => _places.GetSelectedItems() is { Length: > 0 } s ? s[0] : 0;

    private void SyncTileSetPicker()
    {
        bool tiles = Place?.Kind == LibraryPlaceKind.Tiles;
        _tileSet.Visible = tiles;
        if (tiles && _tileSetIds.IndexOf(Realm) is int i && i >= 0 && _tileSet.Selected != i) _tileSet.Select(i);
    }

    // ------------------------------------------------------------------ the tiles

    private void Rebuild()
    {
        foreach (Node child in _sections.GetChildren()) { _sections.RemoveChild(child); child.QueueFree(); }
        _tiles.Clear();
        HideVariants();
        var request = new LibraryRequest
        {
            Realm = Realm,
            Place = Place,
            Query = _search.Text ?? "",
            Filters = ActiveFilters(),
            Favourites = Prefs.Favourites,
            Recent = Prefs.Recent,
            TileSet = _tileSet.Visible && _tileSet.Selected >= 0 && _tileSet.Selected < _tileSetIds.Count ? _tileSetIds[_tileSet.Selected] : null,
        };
        Sections = ObjectLibrary.Browse(request);
        int families = 0, kinds = 0;
        foreach (LibrarySection section in Sections)
        {
            var title = new Label { Text = section.Title, MouseFilter = Control.MouseFilterEnum.Ignore };
            title.AddThemeFontSizeOverride("font_size", section.Level == 0 ? 15 : 12);
            title.AddThemeColorOverride("font_color", section.Level == 0 ? new Color("F2D16B") : new Color(0.8f, 0.78f, 0.72f));
            _sections.AddChild(title);
            var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            flow.AddThemeConstantOverride("h_separation", 4);
            flow.AddThemeConstantOverride("v_separation", 4);
            _sections.AddChild(flow);
            foreach (LibraryEntry entry in section.Entries)
            {
                string key = TileKey(section, entry);
                if (_tiles.ContainsKey(key)) continue;
                flow.AddChild(Tile(entry, key));
                families++;
                kinds += entry.Variants.Count;
            }
        }
        if (families == 0) _sections.AddChild(new Label { Text = EmptyHint(), MouseFilter = Control.MouseFilterEnum.Ignore });
        _count.Text = families == 0 ? "" : families == kinds ? $"{families} kinds" : $"{families} · {kinds} kinds";
        _clearFilters.Visible = ActiveFilters().Count > 0;
        Refresh();
    }

    /// <summary>A tile's key: the family, or (in Recent, where variants stand alone) the kind.</summary>
    private string TileKey(LibrarySection section, LibraryEntry entry) =>
        Place?.Kind == LibraryPlaceKind.Recent ? entry.Variants[0].Kind.Id : entry.Family.Id;

    private string EmptyHint()
    {
        if (ActiveFilters().Count > 0 || !string.IsNullOrWhiteSpace(_search.Text)) return "Nothing here matches the search and filters.";
        return Place?.Kind switch
        {
            LibraryPlaceKind.Favourites => "No favourites yet — the ☆ on a tile adds one.",
            LibraryPlaceKind.Recent => "Nothing picked yet — the kinds you place are listed here.",
            _ => "No object kinds here.",
        };
    }

    private Button Tile(LibraryEntry entry, string key)
    {
        ObjectVariant shown = Place?.Kind == LibraryPlaceKind.Recent ? entry.Variants[0] : Prefs.ShownVariant(entry);
        var tile = new Button { ToggleMode = true, CustomMinimumSize = new Vector2(TileW, TileH), FocusMode = Control.FocusModeEnum.None, ClipContents = true };
        tile.TooltipText = TileTip(entry, shown);
        var picture = new ObjectKindPicture { Kind = shown.Kind, ShowFactDots = true, Position = new Vector2(3f, 3f), Size = new Vector2(TileW - 6f, 60f) };
        tile.AddChild(picture);
        tile.AddChild(SmallLabel(Place?.Kind == LibraryPlaceKind.Recent && entry.Family.HasVariants ? $"{entry.Family.Name} {shown.Label}" : entry.Family.Name,
            new Vector2(2f, 63f), new Vector2(TileW - 4f, 18f), 11, new Color(0.95f, 0.93f, 0.88f)));
        tile.AddChild(SmallLabel(SizeText(shown), new Vector2(2f, 80f), new Vector2(TileW - 4f, 16f), 10, new Color(0.75f, 0.72f, 0.66f)));

        var star = new Button { Flat = true, FocusMode = Control.FocusModeEnum.None, Position = new Vector2(1f, 1f), Size = new Vector2(20f, 18f), TooltipText = "Favourite" };
        star.AddThemeFontSizeOverride("font_size", 12);
        star.Pressed += () => ToggleFavourite(entry.Family.Id);
        star.MouseEntered += () => ShowPreview(entry.Family, shown, tile);
        tile.AddChild(star);
        if (entry.Variants.Count > 1 && Place?.Kind != LibraryPlaceKind.Recent)
        {
            var badge = new Button { Text = $"▾{entry.Variants.Count}", Flat = true, FocusMode = Control.FocusModeEnum.None, Position = new Vector2(TileW - 31f, 1f), Size = new Vector2(30f, 18f), TooltipText = $"{entry.Variants.Count} variants — pick one (or right-click the tile)" };
            badge.AddThemeFontSizeOverride("font_size", 11);
            badge.AddThemeColorOverride("font_color", new Color("F2D16B"));
            badge.Pressed += () => ToggleVariants(entry, tile);
            badge.MouseEntered += () => ShowPreview(entry.Family, Prefs.ShownVariant(entry), tile);
            tile.AddChild(badge);
        }
        tile.Pressed += () => Arm(entry.Family, Place?.Kind == LibraryPlaceKind.Recent ? shown : Prefs.ShownVariant(entry));
        tile.MouseEntered += () => ShowPreview(entry.Family, Place?.Kind == LibraryPlaceKind.Recent ? shown : Prefs.ShownVariant(entry), tile);
        tile.MouseExited += () => HidePreviewIfOutside(tile);
        tile.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } && entry.Variants.Count > 1) ToggleVariants(entry, tile);
        };
        _tiles[key] = (tile, entry);
        return tile;
    }

    private static Label SmallLabel(string text, Vector2 at, Vector2 size, int font, Color color)
    {
        var label = new Label
        {
            Text = text,
            Position = at,
            Size = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            ClipText = true,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", font);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static string SizeText(ObjectVariant v)
    {
        if (v.Size is ObjectSize s) return s.Text;
        if (v.Kind.IsMarker) return "point";
        if (v.Kind.Greybox) return "any size";
        return "";
    }

    private static string TileTip(LibraryEntry entry, ObjectVariant shown)
    {
        string tip = $"{entry.Family.Name}{(entry.Family.HasVariants ? " — " + shown.Label : "")}\n{shown.Kind.Id} · {SizeText(shown)}\n{ObjectFacts.Words(ObjectFacts.Of(shown.Kind))}";
        if (entry.Variants.Count > 1) tip += $"\n{entry.Variants.Count} variants: ▾ or right-click to pick";
        return tip;
    }

    // ------------------------------------------------------------------ arming, favourites, variants

    private void Arm(ObjectFamily family, ObjectVariant variant)
    {
        if (variant == null) return;
        HideVariants();
        if (_state.ObjectBrushKind == variant.Kind.Id) _state.ObjectBrushKind = null;
        else
        {
            _state.ObjectBrushKind = variant.Kind.Id;
            Prefs.NoteUsed(variant.Kind);
            SavePrefs();
        }
        _state.ActiveTool = EditorState.EditorTool.Objects;
        _state.RaiseStateChanged();
    }

    /// <summary>Picks a family's variant (the variant strip): the tile shows it from now on and it is armed.</summary>
    public bool ChooseVariant(string familyId, string kindId)
    {
        ObjectFamily family = ObjectCatalogue.Family(familyId);
        ObjectVariant v = family?.VariantOf(kindId);
        if (v == null) return false;
        Prefs.Variants[family.Id] = v.Kind.Id;
        if (_tiles.TryGetValue(family.Id, out var t))
        {
            if (t.Tile.GetChild(0) is ObjectKindPicture picture) picture.Kind = v.Kind;
            if (t.Tile.GetChild(2) is Label size) size.Text = SizeText(v);
            t.Tile.TooltipText = TileTip(t.Entry, v);
        }
        _state.ObjectBrushKind = null;      // Arm toggles: make sure this arms
        Arm(family, v);
        return true;
    }

    /// <summary>Arms the variant a family's tile shows (a click on the tile).</summary>
    public bool ArmFamily(string familyId)
    {
        if (!_tiles.TryGetValue(familyId, out var t)) return false;
        t.Tile.EmitSignal(BaseButton.SignalName.Pressed);
        return true;
    }

    public bool ToggleFavourite(string familyId)
    {
        bool now = Prefs.ToggleFavourite(familyId);
        SavePrefs();
        if (Place?.Kind == LibraryPlaceKind.Favourites) Rebuild();
        else Refresh();
        return now;
    }

    private void ToggleVariants(LibraryEntry entry, Button tile)
    {
        if (OpenVariantsFamily == entry.Family.Id) { HideVariants(); return; }
        ShowVariants(entry, tile);
    }

    /// <summary>Opens the variant strip of a family's tile (the checks call it as ▾ would).</summary>
    public bool OpenVariants(string familyId)
    {
        if (!_tiles.TryGetValue(familyId, out var t) || t.Entry.Variants.Count < 2) return false;
        ShowVariants(t.Entry, t.Tile);
        return true;
    }

    private void BuildVariantStrip()
    {
        _variants = new PanelContainer { TopLevel = true, Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        _variants.AddThemeStyleboxOverride("panel", Opaque());
        _variantRow = new HBoxContainer();
        _variantRow.AddThemeConstantOverride("separation", 4);
        _variants.AddChild(_variantRow);
        _variants.MouseExited += () =>
        {
            if (_variants.Visible && !_variants.GetGlobalRect().HasPoint(_variants.GetGlobalMousePosition())) HideVariants();
        };
        _root.AddChild(_variants);
    }

    private void ShowVariants(LibraryEntry entry, Button tile)
    {
        foreach (Node child in _variantRow.GetChildren()) { _variantRow.RemoveChild(child); child.QueueFree(); }
        _variantsFamily = entry.Family.Id;
        foreach (ObjectVariant v in entry.Variants)
        {
            var b = new Button { ToggleMode = true, CustomMinimumSize = new Vector2(TileW - 6f, TileH + 4f), FocusMode = Control.FocusModeEnum.None, ClipContents = true };
            b.SetPressedNoSignal(v.Kind.Id == _state.ObjectBrushKind);
            b.TooltipText = $"{v.Kind.DisplayName}\n{v.Kind.Id} · {SizeText(v)} · {RoleWord(v.Role)}";
            b.AddChild(new ObjectKindPicture { Kind = v.Kind, ShowFactDots = true, Position = new Vector2(3f, 3f), Size = new Vector2(TileW - 12f, 58f) });
            b.AddChild(SmallLabel(v.Label, new Vector2(2f, 62f), new Vector2(TileW - 10f, 18f), 12, new Color(0.95f, 0.93f, 0.88f)));
            b.AddChild(SmallLabel(SizeText(v), new Vector2(2f, 79f), new Vector2(TileW - 10f, 14f), 10, new Color(0.75f, 0.72f, 0.66f)));
            b.AddChild(SmallLabel(RoleWord(v.Role), new Vector2(2f, 91f), new Vector2(TileW - 10f, 13f), 9, new Color("F2D16B")));
            ObjectVariant chosen = v;
            b.Pressed += () => ChooseVariant(entry.Family.Id, chosen.Kind.Id);
            b.MouseEntered += () => ShowPreview(entry.Family, chosen, tile);
            _variantRow.AddChild(b);
        }
        _variants.Visible = true;
        _variants.ResetSize();
        Vector2 size = _variants.GetCombinedMinimumSize();
        Rect2 view = _root.GetViewportRect();
        Vector2 at = tile.GlobalPosition + new Vector2(0f, -size.Y - 4f);
        at.X = Mathf.Clamp(at.X, 4f, Mathf.Max(4f, view.Size.X - size.X - 4f));
        at.Y = Mathf.Max(4f, at.Y);
        _variants.GlobalPosition = at;
    }

    private static string RoleWord(VariantRole role) => role switch
    {
        VariantRole.Base => "base",
        VariantRole.Size => "size",
        _ => "alternate",
    };

    private void HideVariants()
    {
        if (_variants != null) _variants.Visible = false;
        _variantsFamily = null;
    }

    // ------------------------------------------------------------------ the large preview

    private void BuildPreview()
    {
        _preview = new PanelContainer { TopLevel = true, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _preview.AddThemeStyleboxOverride("panel", Opaque());
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 2);
        _preview.AddChild(box);
        _previewTitle = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(340f, 0f), ClipText = true };
        _previewTitle.AddThemeFontSizeOverride("font_size", 16);
        _previewTitle.AddThemeColorOverride("font_color", new Color("F2D16B"));
        box.AddChild(_previewTitle);
        _previewPicture = new ObjectKindPicture { ShowColliders = true, MaxScale = 3f, CustomMinimumSize = new Vector2(320f, 230f) };
        box.AddChild(_previewPicture);
        _previewInfo = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(340f, 0f), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _previewInfo.AddThemeFontSizeOverride("font_size", 12);
        box.AddChild(_previewInfo);
        _previewFacts = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(340f, 0f) };
        _previewFacts.AddThemeFontSizeOverride("normal_font_size", 12);
        box.AddChild(_previewFacts);
        _previewMore = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(340f, 0f), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _previewMore.AddThemeFontSizeOverride("font_size", 11);
        _previewMore.AddThemeColorOverride("font_color", new Color(0.78f, 0.75f, 0.7f));
        box.AddChild(_previewMore);
        _root.AddChild(_preview);
    }

    /// <summary>Shows a kind large, colliders drawn (hovering a tile; the checks call it directly).</summary>
    public void ShowPreview(ObjectFamily family, ObjectVariant v, Control near = null)
    {
        if (family == null || v == null || !_root.Visible) return;
        ObjectKind k = v.Kind;
        _previewTitle.Text = family.HasVariants ? $"{family.Name} — {v.Label}" : family.Name;
        _previewPicture.Kind = k;
        string areas = family.Areas.Count == 0 ? "" : " · " + string.Join(", ", family.Areas.ConvertAll(a => a.Name));
        string category = family.TileCategory is TileCategory tc ? $"tile · {tc}" : ObjectLibrary.CategoryTitle(k.Category);
        _previewInfo.Text = $"{k.Id} · {SizeText(v)} · {category}{areas}";
        var facts = new List<string>();
        foreach (ObjectFactFilter f in ObjectFacts.BadgesOf(ObjectFacts.Of(k))) facts.Add($"[color=#{f.Color}]●[/color] {f.Tip.Split(" — ")[0]}");
        _previewFacts.Text = facts.Count == 0 ? "" : string.Join("   ", facts);
        var more = new List<string>();
        string doings = ObjectFacts.Doings(k);
        if (doings.Length > 0) more.Add(doings);
        SortedSet<string> tags = ObjectFacts.ColliderTagsOf(k);
        if (tags.Count > 0) more.Add("tags: " + string.Join(", ", tags));
        if (family.HasVariants) more.Add($"{family.Variants.Count} variants: " + string.Join(" · ", family.Variants.ConvertAll(x => x.Label)));
        _previewMore.Text = string.Join("\n", more);
        // Tall — from under the top bar down to the dock's bottom — and on the side of the dock
        // away from the tile under the mouse, so the tile stays in sight.
        Rect2 dock = _root.GetGlobalRect();
        float room = dock.End.Y - PreviewTop;
        _previewPicture.CustomMinimumSize = new Vector2(340f, Mathf.Clamp(room - 140f, 120f, 400f));
        _preview.Visible = true;
        _preview.ResetSize();
        Vector2 size = _preview.GetCombinedMinimumSize();
        bool tileOnRight = near != null && near.GetGlobalRect().GetCenter().X > dock.GetCenter().X;
        float x = tileOnRight ? dock.Position.X + 4f : dock.End.X - size.X - 4f;
        _preview.GlobalPosition = new Vector2(Mathf.Max(4f, x), Mathf.Max(PreviewTop, dock.End.Y - size.Y));
    }

    /// <summary>The preview stays below the editor's top bar.</summary>
    private const float PreviewTop = 48f;

    /// <summary>A dark, nearly opaque panel: the preview and the variant strip float over the map.</summary>
    public static StyleBoxFlat Opaque() => new()
    {
        BgColor = new Color(0.14f, 0.12f, 0.11f, 0.97f),
        BorderColor = new Color(0.95f, 0.82f, 0.42f, 0.55f),
        BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
        CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
        ContentMarginLeft = 8f, ContentMarginRight = 8f, ContentMarginTop = 6f, ContentMarginBottom = 6f,
    };

    /// <summary>Shows a kind's preview by its id (the checks).</summary>
    public bool Hover(string kindId)
    {
        ObjectFamily family = ObjectCatalogue.FamilyOf(kindId);
        ObjectVariant v = family?.VariantOf(kindId);
        if (v == null) return false;
        ShowPreview(family, v, TileOf(family.Id));
        return PreviewKind == v.Kind;
    }

    /// <summary>Where the preview is on screen (the checks: it must leave the hovered tile in sight).</summary>
    public Rect2 PreviewRect => _preview.GetGlobalRect();

    private void HidePreviewIfOutside(Control tile)
    {
        if (_preview == null || !_preview.Visible) return;
        if (tile.GetGlobalRect().HasPoint(tile.GetGlobalMousePosition())) return;   // onto the tile's ☆ or ▾
        _preview.Visible = false;
    }

    public void HidePreview()
    {
        if (_preview != null) _preview.Visible = false;
    }

    // ------------------------------------------------------------------ search and filters (also for the checks)

    public void SetQuery(string text)
    {
        _search.Text = text ?? "";
        Rebuild();
    }

    public void SetFilter(string filterId, bool on)
    {
        foreach ((ObjectFactFilter f, Button b) in _filterButtons)
            if (f.Id == filterId) b.SetPressedNoSignal(on);
        Rebuild();
    }

    public void ClearFilters()
    {
        foreach ((_, Button b) in _filterButtons) b.SetPressedNoSignal(false);
        Rebuild();
    }

    private List<ObjectFact> ActiveFilters()
    {
        var list = new List<ObjectFact>();
        foreach ((ObjectFactFilter f, Button b) in _filterButtons) if (b.ButtonPressed) list.Add(f.Mask);
        return list;
    }

    public bool SelectRealm(string realm, bool rebuild = true)
    {
        int at = realm == null ? -1 : _realmIds.IndexOf(realm);
        if (at < 0) return false;
        _realm.Select(at);
        if (rebuild) { Prefs.Realm = realm; FillPlaces(); Rebuild(); }
        return true;
    }

    public bool SelectPlace(string key)
    {
        int at = _placeList.FindIndex(p => p.Key == key);
        if (at < 0) return false;
        _places.Select(at);
        Prefs.Place = key;
        SyncTileSetPicker();
        Rebuild();
        return true;
    }

    /// <summary>The tile of a family (or, in Recent, of a kind) shown now, or null.</summary>
    public Button TileOf(string key) => _tiles.TryGetValue(key, out var t) ? t.Tile : null;

    /// <summary>Every family (or kind, in Recent) shown now, in screen order.</summary>
    public List<string> ShownKeys()
    {
        var keys = new List<string>();
        foreach (LibrarySection s in Sections)
            foreach (LibraryEntry e in s.Entries)
            {
                string key = Place?.Kind == LibraryPlaceKind.Recent ? e.Variants[0].Kind.Id : e.Family.Id;
                if (!keys.Contains(key)) keys.Add(key);
            }
        return keys;
    }

    // ------------------------------------------------------------------ the dock

    private void OnGripInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            _resizing = b.Pressed;
            if (!b.Pressed) SavePrefs();
        }
        else if (e is InputEventMouseMotion m && _resizing && (m.ButtonMask & MouseButtonMask.Left) != 0)
            ResizeDock(DockHeight - m.Relative.Y);
    }

    /// <summary>Sets the dock's height (kept within the window) and lays the editor out again.</summary>
    public void ResizeDock(float height)
    {
        float max = Mathf.Max(MinDockHeight, _root.GetViewportRect().Size.Y - 220f);
        Prefs.DockHeight = Mathf.Clamp(height, MinDockHeight, max);
        _dockResized?.Invoke();
    }

    /// <summary>Rebuilds the tiles (after the studio saved a kind).</summary>
    public void Reload()
    {
        string realm = Realm;
        FillRealms();
        SelectRealm(realm, rebuild: false);
        FillPlaces();
        Rebuild();
    }

    /// <summary>Shows this palette (hiding the tile palette beside it) or the other way round.</summary>
    public void SetActive(bool active)
    {
        foreach (Node child in _container.GetChildren())
            if (child is Control c) c.Visible = active ? c == _root : c != _root;
        if (!active) { HidePreview(); HideVariants(); }
        if (active && Prefs.Realm == null) SelectRealmOfMap();
    }

    private void SelectRealmOfMap()
    {
        string world = _state.Document?.Worlds is { Count: > 0 } w ? w[0] : _state.Document?.World;
        string set = string.IsNullOrEmpty(world) ? null : TileSets.ForWorldAbbr(world.Trim());
        if (set != null && set != Realm) SelectRealm(set);
    }

    private void SavePrefs() => Prefs.Save(_prefsPath);

    private void Refresh()
    {
        if (_snap != null) _snap.Text = "Snap " + ObjectEditing.SnapNames[_state.ObjectSnapIndex];
        if (_play != null) _play.SetPressedNoSignal(_state.MotionPlaying);
        if (_scrub != null) _scrub.SetValueNoSignal(_state.MotionTime % 60.0);
        string armed = _state.ObjectBrushKind;
        string armedFamily = armed != null && ObjectKindRegistry.TryGet(armed, out ObjectKind k) ? k.FamilyId : null;
        foreach ((string key, (Button tile, LibraryEntry entry)) in _tiles)
        {
            if (!GodotObject.IsInstanceValid(tile)) continue;
            tile.SetPressedNoSignal(key == armed || (key == entry.Family.Id && armedFamily == entry.Family.Id && entry.Family.VariantOf(armed) != null));
            if (tile.GetChildCount() > 3 && tile.GetChild(3) is Button star)
            {
                bool fav = Prefs.IsFavourite(entry.Family.Id);
                star.Text = fav ? "★" : "☆";
                star.Modulate = fav ? new Color("F2D16B") : new Color(1f, 1f, 1f, 0.45f);
            }
        }
    }

    /// <summary>Narrow margins, so the eleven filters fit one row of the dock.</summary>
    private static void Compact(Button b)
    {
        foreach (string style in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
        {
            if (!b.HasThemeStylebox(style) || b.GetThemeStylebox(style)?.Duplicate() is not StyleBox box) continue;
            box.ContentMarginLeft = 4f; box.ContentMarginRight = 5f;
            box.ContentMarginTop = 1f; box.ContentMarginBottom = 1f;
            b.AddThemeStyleboxOverride(style, box);
        }
    }

    /// <summary>A small round swatch for a filter button, in the filter's colour.</summary>
    private static Texture2D Dot(string hex)
    {
        const int n = 10;
        Image image = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        var color = new Color(hex);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).Length();
                image.SetPixel(x, y, d <= n * 0.5f - 0.5f ? color : new Color(0f, 0f, 0f, 0f));
            }
        return ImageTexture.CreateFromImage(image);
    }
}

/// <summary>Advances the motion preview's time while Play is on and redraws the canvas.</summary>
public partial class MotionPreviewClock : Node
{
    public EditorState State;

    public override void _Process(double delta)
    {
        if (State == null || !State.MotionPlaying) return;
        State.MotionTime += delta;
        State.RaiseStateChanged();
    }
}
