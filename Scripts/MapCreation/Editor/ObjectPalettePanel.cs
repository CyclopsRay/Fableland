namespace Fableland.MapCreation.Editor;

using System;
using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// MapObjects.gdd §10a — the library, the Library tab of the editor's right column in every mode
/// (owner, 2026-12-01: condensed, Photoshop-like; 2026-12-04: the Tiles palette and the library
/// "are the same. Make them the same"). Top: the realm and the place to browse (favourites, recent,
/// all, each area, the shared markers and greyboxes, the tiles), a search across names, ids, tags
/// and families, the snap step, the studio and the motion preview, and a row of coloured dots —
/// the quick filters by what a kind does. Below: the kinds by area and category, four small tiles
/// a row. A family is one tile (▾ or a right-click opens its variants); a tile shows the art, the
/// name, the size and dots for what it does; ☆ keeps it; ⚙ edits its collision — an object kind's
/// in the collider studio, a tile kind's effect area — for every copy of it. Hovering a tile shows
/// the kind large, colliders drawn, to the left over the map. A click on an object kind arms it
/// (again, or Esc, puts it down); a click on a tile kind (the tiles place, with its rule zones)
/// gives it to the brush, as the old palette did; a drag onto the map places either where it is
/// let go. With a terrain tool in hand the library turns to the tiles, with Objects back.
/// </summary>
public sealed class ObjectPalettePanel
{
    private const string PrefsFile = "user://object_library.json";
    private const float TileW = 66f, TileH = 78f;

    private readonly EditorState _state;
    private readonly Control _container;
    private readonly Action<ObjectKind> _openStudio;
    private readonly Action<string> _configureTile;
    private readonly Action<ObjectKind> _openSettings;
    private readonly string _prefsPath;
    private string _objectPlace;      // the place to go back to when Objects is picked again
    private readonly Dictionary<string, Button> _ruleTiles = new();

    private VBoxContainer _root;
    private OptionButton _realm;
    private readonly List<string> _realmIds = new();
    private OptionButton _place;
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

    private PanelContainer _preview;
    private ObjectKindPicture _previewPicture;
    private Label _previewTitle;
    private Label _previewInfo;
    private RichTextLabel _previewFacts;
    private Label _previewMore;

    private PanelContainer _variants;
    private HBoxContainer _variantRow;
    private string _variantsFamily;

    /// <summary>The owner's palette memory (favourites, recent, chosen variants, the last place).</summary>
    public ObjectLibraryPrefs Prefs { get; }

    /// <summary>What the palette shows now (the checks read it).</summary>
    public IReadOnlyList<LibrarySection> Sections { get; private set; } = Array.Empty<LibrarySection>();

    public string Realm => _realmIds.Count == 0 ? null : _realmIds[Math.Max(0, _realm.Selected)];
    public LibraryPlace Place => _placeList.Count == 0 ? null : _placeList[Math.Clamp(_place.Selected, 0, _placeList.Count - 1)];
    public IReadOnlyList<LibraryPlace> Places => _placeList;

    /// <summary>The kind the large preview shows, or null when it is hidden.</summary>
    public ObjectKind PreviewKind => _preview != null && _preview.Visible ? _previewPicture.Kind : null;

    /// <summary>The family whose variant strip is open, or null.</summary>
    public string OpenVariantsFamily => _variants != null && _variants.Visible ? _variantsFamily : null;

    /// <summary>The library's own area on screen (the checks).</summary>
    public Rect2 Rect => _root.GetGlobalRect();

    /// <summary>Whether the library's tiles are on screen (the checks).</summary>
    public bool Shown => _root != null && _root.IsVisibleInTree();

    public ObjectPalettePanel(EditorState state, Control container, Action<ObjectKind> openStudio, Action<string> configureTile = null,
        Action<ObjectKind> openSettings = null)
    {
        _state = state;
        _container = container;
        _openStudio = openStudio;
        _configureTile = configureTile;
        _openSettings = openSettings;
        _prefsPath = ProjectSettings.GlobalizePath(PrefsFile);
        Prefs = ObjectLibraryPrefs.Load(_prefsPath);
        Build();
        _state.StateChanged += Refresh;
    }

    // ------------------------------------------------------------------ building

    private void Build()
    {
        _root = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, Visible = false };
        _root.AddThemeConstantOverride("separation", 3);
        _container.AddChild(_root);

        // The realm and the place to browse.
        var where = new HBoxContainer();
        where.AddThemeConstantOverride("separation", 2);
        _root.AddChild(where);
        _realm = Picker("The realm whose objects are shown");
        where.AddChild(_realm);
        FillRealms();
        _realm.ItemSelected += _ => { Prefs.Realm = Realm; FillPlaces(); SavePrefs(); Rebuild(); };
        _place = Picker("What to browse: your favourites and recent kinds, everything, an area, the shared markers and greyboxes, or tile kinds");
        where.AddChild(_place);
        _place.ItemSelected += _ => { Prefs.Place = Place?.Key; SavePrefs(); SyncTileSetPicker(); Rebuild(); };
        _tileSet = Picker("The tile set whose tile kinds are shown");
        _tileSet.Visible = false;
        foreach (TileSets.Info info in TileSets.All)
        {
            if (!HasTiles(info.Id)) continue;
            _tileSet.AddItem(info.DisplayName);
            _tileSetIds.Add(info.Id);
        }
        _tileSet.ItemSelected += _ => Rebuild();
        _root.AddChild(_tileSet);

        // Search, the snap step, the studio.
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 2);
        _root.AddChild(top);
        _search = new LineEdit
        {
            PlaceholderText = "search…",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true,
            TooltipText = "Names, ids, tags, families, categories, areas — every word must match; a search looks through every area",
        };
        _search.AddThemeFontSizeOverride("font_size", 13);
        _search.TextChanged += _ => Rebuild();
        top.AddChild(_search);
        _snap = new Button { FocusMode = Control.FocusModeEnum.None, TooltipText = "Snap step (cycles): off · 1 px · ¼ m · ½ m · 1 m" };
        _snap.AddThemeFontSizeOverride("font_size", 12);
        _snap.Pressed += () =>
        {
            _state.ObjectSnapIndex = (_state.ObjectSnapIndex + 1) % ObjectEditing.SnapSteps.Length;
            _state.RaiseStateChanged();
        };
        top.AddChild(_snap);
        Button studio = EditorIcons.Button("studio", "Collider studio — the armed kind's, or the selected object's", side: 28f);
        studio.Pressed += () =>
        {
            string id = _state.ObjectBrushKind;
            if (id == null && _state.SelectedObjects() is { Count: 1 } one) id = one[0].Kind;
            if (id != null && ObjectKindRegistry.TryGet(id, out ObjectKind kind)) _openStudio?.Invoke(kind);
        };
        top.AddChild(studio);

        // The motion preview (§10): play or scrub fight time; the count of what is shown.
        var motion = new HBoxContainer();
        motion.AddThemeConstantOverride("separation", 2);
        _root.AddChild(motion);
        _play = EditorIcons.Button("play", "Play the map's motion (a click on the map stops it at rest)", toggle: true, side: 24f);
        _play.Toggled += on => { _state.MotionPlaying = on; _state.RaiseStateChanged(); };
        motion.AddChild(_play);
        _scrub = new HSlider { MinValue = 0, MaxValue = 60, Step = 0.05, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, FocusMode = Control.FocusModeEnum.None, TooltipText = "fight time, s" };
        _scrub.ValueChanged += v => { _state.MotionTime = v; _state.RaiseStateChanged(); };
        motion.AddChild(_scrub);
        _count = new Label { HorizontalAlignment = HorizontalAlignment.Right, CustomMinimumSize = new Vector2(58f, 0f), MouseFilter = Control.MouseFilterEnum.Pass };
        _count.AddThemeFontSizeOverride("font_size", 10);
        motion.AddChild(_count);
        _clock = new MotionPreviewClock { State = _state };
        _root.AddChild(_clock);

        // What it does: a row of coloured dots, their names after a 1 s hover.
        var filters = new HBoxContainer();
        filters.AddThemeConstantOverride("separation", 1);
        _root.AddChild(filters);
        foreach (ObjectFactFilter f in ObjectFacts.Filters)
        {
            var b = new Button { ToggleMode = true, Icon = Dot(f.Color), FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(22f, 22f), IconAlignment = HorizontalAlignment.Center, ExpandIcon = true };
            b.AddThemeConstantOverride("icon_max_width", 12);
            HoverName.Attach(b, f.Tip);
            b.Toggled += _ => Rebuild();
            filters.AddChild(b);
            _filterButtons.Add((f, b));
        }
        _clearFilters = EditorIcons.Button("close", "Clear the filters", side: 22f);
        _clearFilters.Pressed += ClearFilters;
        filters.AddChild(_clearFilters);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _root.AddChild(scroll);
        _sections = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _sections.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(_sections);

        BuildPreview();
        BuildVariantStrip();
        SelectRealm(Prefs.Realm, rebuild: false);
        FillPlaces();
        Rebuild();
    }

    private static OptionButton Picker(string tip)
    {
        var o = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None, ClipText = true, TooltipText = tip, FitToLongestItem = false };
        o.AddThemeFontSizeOverride("font_size", 13);
        return o;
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
        _place.Clear();
        foreach (LibraryPlace p in _placeList) _place.AddItem(p.Title);
        int at = _placeList.FindIndex(p => p.Key == keep);
        if (at < 0) at = Math.Max(0, _placeList.FindIndex(p => p.Kind == LibraryPlaceKind.All));
        _place.Select(at);
        SyncTileSetPicker();
    }

    private static bool HasTiles(string tileSet)
    {
        foreach (TileDef d in TileRegistry.All) if (d.TileSet == tileSet && d.Category != TileCategory.Rule) return true;
        return false;
    }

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
        _ruleTiles.Clear();
        if (Place?.Kind == LibraryPlaceKind.Tiles) AddRuleZones(request.TileSet ?? Realm);
        int families = 0, kinds = 0;
        foreach (LibrarySection section in Sections)
        {
            var title = new Label { Text = section.Title, MouseFilter = Control.MouseFilterEnum.Ignore };
            title.AddThemeFontSizeOverride("font_size", section.Level == 0 ? 13 : 10);
            title.AddThemeColorOverride("font_color", section.Level == 0 ? new Color("F2D16B") : new Color(0.78f, 0.75f, 0.7f));
            _sections.AddChild(title);
            var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            flow.AddThemeConstantOverride("h_separation", 3);
            flow.AddThemeConstantOverride("v_separation", 3);
            _sections.AddChild(flow);
            foreach (LibraryEntry entry in section.Entries)
            {
                string key = TileKey(entry);
                if (_tiles.ContainsKey(key)) continue;
                flow.AddChild(Tile(entry, key));
                families++;
                kinds += entry.Variants.Count;
            }
        }
        if (families == 0)
            _sections.AddChild(new Label { Text = EmptyHint(), MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(200f, 0f) });
        _count.Text = families == 0 ? "" : families == kinds ? $"{families}" : $"{families} · {kinds}";
        _count.TooltipText = families == kinds ? $"{families} kinds" : $"{families} tiles, {kinds} kinds with their variants";
        _clearFilters.Visible = ActiveFilters().Count > 0;
        Refresh();
    }

    /// <summary>A tile's key: the family, or (in Recent, where variants stand alone) the kind.</summary>
    private string TileKey(LibraryEntry entry) =>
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

    private ObjectVariant ShownOf(LibraryEntry entry) =>
        Place?.Kind == LibraryPlaceKind.Recent ? entry.Variants[0] : Prefs.ShownVariant(entry);

    private Button Tile(LibraryEntry entry, string key)
    {
        ObjectVariant shown = ShownOf(entry);
        var tile = new Button { ToggleMode = true, CustomMinimumSize = new Vector2(TileW, TileH), FocusMode = Control.FocusModeEnum.None, ClipContents = true };
        var picture = new ObjectKindPicture { Kind = shown.Kind, ShowFactDots = true, Position = new Vector2(2f, 2f), Size = new Vector2(TileW - 4f, 48f) };
        tile.AddChild(picture);
        tile.AddChild(SmallLabel(Place?.Kind == LibraryPlaceKind.Recent && entry.Family.HasVariants ? $"{entry.Family.Name} {shown.Label}" : entry.Family.Name,
            new Vector2(1f, 50f), new Vector2(TileW - 2f, 14f), 10, new Color(0.95f, 0.93f, 0.88f)));
        tile.AddChild(SmallLabel(SizeText(shown), new Vector2(1f, 63f), new Vector2(TileW - 2f, 12f), 9, new Color(0.72f, 0.69f, 0.63f)));

        var star = new Button { Flat = true, FocusMode = Control.FocusModeEnum.None, Position = new Vector2(0f, 0f), Size = new Vector2(16f, 15f) };
        star.AddThemeFontSizeOverride("font_size", 10);
        HoverName.Attach(star, "Favourite");
        star.Pressed += () => ToggleFavourite(entry.Family.Id);
        star.MouseEntered += () => ShowPreview(entry.Family, ShownOf(entry), tile);
        tile.AddChild(star);
        if (entry.Variants.Count > 1 && Place?.Kind != LibraryPlaceKind.Recent)
        {
            var badge = new Button { Text = $"▾{entry.Variants.Count}", Flat = true, FocusMode = Control.FocusModeEnum.None, Position = new Vector2(TileW - 24f, 0f), Size = new Vector2(24f, 15f) };
            badge.AddThemeFontSizeOverride("font_size", 9);
            badge.AddThemeColorOverride("font_color", new Color("F2D16B"));
            HoverName.Attach(badge, $"{entry.Variants.Count} variants — pick one (or right-click the tile)");
            badge.Pressed += () => ToggleVariants(entry, tile);
            badge.MouseEntered += () => ShowPreview(entry.Family, ShownOf(entry), tile);
            tile.AddChild(badge);
        }
        // ⚙ (owner, 2026-12-04: "tiles has a setting button, so you can also put a same button to
        // the library, so we can config the collision directly"): the kind's collision, for every
        // copy of it on every map — an object kind in the collider studio, a tile kind's effect area.
        if (CanConfigure(shown.Kind))
        {
            bool badge = entry.Variants.Count > 1 && Place?.Kind != LibraryPlaceKind.Recent;
            var gear = new Button { Text = "⚙", Flat = true, FocusMode = Control.FocusModeEnum.None, Position = new Vector2(TileW - 19f, badge ? 15f : 0f), Size = new Vector2(19f, 18f) };
            gear.AddThemeFontSizeOverride("font_size", 14);
            gear.AddThemeColorOverride("font_color", new Color(0.97f, 0.94f, 0.86f));
            gear.AddThemeColorOverride("font_hover_color", new Color("F2D16B"));
            HoverName.Attach(gear, shown.Kind.IsAdapter
                ? "Collision — this tile kind's effect area, for every tile of it"
                : ObstacleSettings.Has(shown.Kind)
                    ? "Settings — direction, length, thickness, speed, grown: the selected copies, else the next you place"
                    : "Collision — this kind in the collider studio, for every copy of it");
            gear.Pressed += () => Configure(ShownOf(entry)?.Kind);
            gear.MouseEntered += () => ShowPreview(entry.Family, ShownOf(entry), tile);
            tile.AddChild(gear);
        }
        tile.Pressed += () => Arm(entry.Family, ShownOf(entry));
        Draggable(tile, () => ShownOf(entry)?.Kind);
        tile.MouseEntered += () => ShowPreview(entry.Family, ShownOf(entry), tile);
        tile.MouseExited += () => HidePreviewIfOutside(tile);
        tile.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } && entry.Variants.Count > 1) ToggleVariants(entry, tile);
        };
        _tiles[key] = (tile, entry);
        return tile;
    }

    /// <summary>A tile can be dragged onto the map (owner, 2026-12-01): the map shows the object
    /// at its real size under the cursor while it is dragged and places it where it is let go
    /// (`GridView._DropData`); the small picture beside the cursor says what is carried.</summary>
    private void Draggable(Button tile, Func<ObjectKind> kind)
    {
        tile.SetDragForwarding(Callable.From<Vector2, Variant>(_ =>
        {
            ObjectKind k = kind();
            if (k == null) return default;
            HidePreview();
            HideVariants();
            var holder = new Control { Modulate = new Color(1f, 1f, 1f, 0.75f) };
            holder.AddChild(new ObjectKindPicture { Kind = k, Position = new Vector2(14f, 14f), Size = new Vector2(56f, 44f) });
            tile.SetDragPreview(holder);
            return new Godot.Collections.Dictionary { [GridView.DragKey] = k.Id };
        }), new Callable(), new Callable());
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

    // ------------------------------------------------------------------ arming, favourites, variants

    private void Arm(ObjectFamily family, ObjectVariant variant)
    {
        if (variant == null) return;
        HideVariants();
        if (variant.Kind.IsAdapter)
        {
            ArmTile(variant.Kind.AdapterTile);
            Prefs.NoteUsed(variant.Kind);
            SavePrefs();
            return;
        }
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

    /// <summary>A tile kind (or a rule zone) given to the brush, as a chip of the old Tiles palette
    /// did: the terrain tool in hand keeps working (Rectangle, Bucket), any other tool becomes the
    /// Brush. A kind the current layer's role does not allow is not taken (it is greyed).</summary>
    public bool ArmTile(TileDef def)
    {
        if (def == null || !AllowedOnLayer(def)) return false;
        _state.BrushDefId = def.Id;
        _state.ObjectBrushKind = null;
        if (!IsTerrainTool(_state.ActiveTool)) _state.ActiveTool = EditorState.EditorTool.Paint;
        _state.RaiseStateChanged();
        return true;
    }

    private static bool IsTerrainTool(EditorState.EditorTool t) =>
        t is EditorState.EditorTool.Paint or EditorState.EditorTool.Rect or EditorState.EditorTool.Bucket;

    private bool AllowedOnLayer(TileDef def)
    {
        MapLayerData layer = _state.CurrentLayer;
        return layer != null && (def.AllowedRoles & Tools.ToolBase.RoleMaskOf(layer.Role)) != 0;
    }

    /// <summary>Whether a kind has a collision to edit from its tile: an object kind with art (not
    /// a marker, not a greybox, whose shape is each copy's own), a tile kind other than a rule.</summary>
    public static bool CanConfigure(ObjectKind kind)
    {
        if (kind == null || kind.IsMarker) return false;
        if (ObstacleSettings.Has(kind)) return true;   // its settings (KingdomOfHorror.gdd §7.2), not a collision
        if (kind.IsAdapter) return kind.AdapterTile != null && kind.AdapterTile.Category != TileCategory.Rule;
        return !kind.Greybox && kind.Art != null;
    }

    /// <summary>Opens a kind's collision (its tile's ⚙; the checks call it as a click would).</summary>
    public bool Configure(ObjectKind kind)
    {
        if (!CanConfigure(kind)) return false;
        HidePreview();
        HideVariants();
        if (kind.IsAdapter) _configureTile?.Invoke(kind.AdapterTile.Id);
        else if (ObstacleSettings.Has(kind)) _openSettings?.Invoke(kind);
        else _openStudio?.Invoke(kind);
        return true;
    }

    /// <summary>The ⚙ of a shown tile, by its key (the checks).</summary>
    public Button GearOf(string key)
    {
        if (!_tiles.TryGetValue(key, out var t)) return null;
        foreach (Node child in t.Tile.GetChildren())
            if (child is Button b && b.Text == "⚙") return b;
        return null;
    }

    /// <summary>The rule zones of a tile set, first in its tiles place (GDD §6: painted where every
    /// fight deals its clouds anew); a click gives one to the brush.</summary>
    private void AddRuleZones(string tileSet)
    {
        var rules = new List<TileDef>();
        foreach (TileDef d in TileRegistry.All)
            if (d.Category == TileCategory.Rule && (tileSet == null || d.TileSet == tileSet)) rules.Add(d);
        if (rules.Count == 0) return;
        var title = new Label { Text = "Rule zones", MouseFilter = Control.MouseFilterEnum.Ignore };
        title.AddThemeFontSizeOverride("font_size", 10);
        title.AddThemeColorOverride("font_color", new Color(0.78f, 0.75f, 0.7f));
        _sections.AddChild(title);
        var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", 3);
        _sections.AddChild(flow);
        foreach (TileDef def in rules)
        {
            var b = new Button { ToggleMode = true, CustomMinimumSize = new Vector2(TileW, TileH), FocusMode = Control.FocusModeEnum.None, ClipContents = true };
            b.AddChild(new TextureRect { Texture = Hatch(def.EditorColor), Position = new Vector2(8f, 6f), Size = new Vector2(TileW - 16f, 40f), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore });
            b.AddChild(SmallLabel(def.DisplayName.Replace(" (rule)", ""), new Vector2(1f, 50f), new Vector2(TileW - 2f, 14f), 10, new Color(0.95f, 0.93f, 0.88f)));
            b.AddChild(SmallLabel("rule zone", new Vector2(1f, 63f), new Vector2(TileW - 2f, 12f), 9, new Color(0.72f, 0.69f, 0.63f)));
            int dealt = def.RuleProps?.SpawnTable?.Count ?? 0;
            HoverName.Attach(b, $"{def.DisplayName} — paint the sky where every fight deals {def.RuleProps?.CountMin}–{def.RuleProps?.CountMax} of its {dealt} clouds anew");
            TileDef chosen = def;
            b.Pressed += () => ArmTile(chosen);
            flow.AddChild(b);
            _ruleTiles[def.Id] = b;
        }
    }

    /// <summary>A rule zone's swatch: diagonal hatching in its colour (the canvas draws zones so).</summary>
    private static Texture2D Hatch(string hex)
    {
        const int n = 32;
        Color c;
        try { c = new Color(hex ?? "#DDA0DD"); } catch { c = new Color("DDA0DD"); }
        Image image = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                image.SetPixel(x, y, (x + y) % 8 < 3 ? c : c with { A = 0.25f });
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>The library follows the tool in hand: a terrain tool turns it to the tiles of the
    /// realm in view, Objects back to the place it was on.</summary>
    public void FollowTool(EditorState.EditorTool tool)
    {
        if (_placeList.Count == 0) return;
        if (IsTerrainTool(tool) && Place?.Kind != LibraryPlaceKind.Tiles)
        {
            _objectPlace = Place?.Key;
            SelectPlace(ObjectLibrary.TilesKey);
        }
        else if (tool == EditorState.EditorTool.Objects && Place?.Kind == LibraryPlaceKind.Tiles)
        {
            SelectPlace(_objectPlace ?? ObjectLibrary.AllKey);
            _objectPlace = null;
        }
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
        const float w = 86f;
        foreach (ObjectVariant v in entry.Variants)
        {
            var b = new Button { ToggleMode = true, CustomMinimumSize = new Vector2(w, 98f), FocusMode = Control.FocusModeEnum.None, ClipContents = true };
            b.SetPressedNoSignal(v.Kind.Id == _state.ObjectBrushKind);
            b.AddChild(new ObjectKindPicture { Kind = v.Kind, ShowFactDots = true, Position = new Vector2(3f, 3f), Size = new Vector2(w - 6f, 56f) });
            b.AddChild(SmallLabel(v.Label, new Vector2(2f, 60f), new Vector2(w - 4f, 16f), 12, new Color(0.95f, 0.93f, 0.88f)));
            b.AddChild(SmallLabel(SizeText(v), new Vector2(2f, 75f), new Vector2(w - 4f, 12f), 9, new Color(0.75f, 0.72f, 0.66f)));
            b.AddChild(SmallLabel(RoleWord(v.Role), new Vector2(2f, 86f), new Vector2(w - 4f, 11f), 9, new Color("F2D16B")));
            ObjectVariant chosen = v;
            b.Pressed += () => ChooseVariant(entry.Family.Id, chosen.Kind.Id);
            Draggable(b, () => chosen.Kind);
            _variantRow.AddChild(b);
        }
        _variants.Visible = true;
        _variants.ResetSize();
        Vector2 size = _variants.GetCombinedMinimumSize();
        Rect2 column = _root.GetGlobalRect();
        Rect2 t = tile.GetGlobalRect();
        // To the left of the column, level with the tile: the library stays in sight.
        float x = Mathf.Max(4f, column.Position.X - size.X - 6f);
        float y = Mathf.Clamp(t.Position.Y, 4f, Mathf.Max(4f, _root.GetViewportRect().Size.Y - size.Y - 4f));
        _variants.GlobalPosition = new Vector2(x, y);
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
        _previewPicture = new ObjectKindPicture { ShowColliders = true, MaxScale = 3f, CustomMinimumSize = new Vector2(340f, 230f) };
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

    /// <summary>Shows a kind large, colliders drawn, to the left of the library over the map,
    /// level with the tile under the mouse (hovering it; the checks call it directly).</summary>
    public void ShowPreview(ObjectFamily family, ObjectVariant v, Control near = null)
    {
        if (family == null || v == null || !_root.IsVisibleInTree()) return;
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
        more.Add(k.IsAdapter
            ? "click: give it to the brush (paint it on the grid) · drag it onto the map to place it freely · ⚙: its collision"
            : CanConfigure(k) ? "click: pick it to place · or drag it onto the map · ⚙: its collision (every copy)" : "click: pick it to place · or drag it onto the map");
        _previewMore.Text = string.Join("\n", more);

        Rect2 column = _root.GetGlobalRect();
        float viewH = _root.GetViewportRect().Size.Y;
        float room = viewH - PreviewTop - 34f;
        _previewPicture.CustomMinimumSize = new Vector2(340f, Mathf.Clamp(room - 170f, 120f, 360f));
        _preview.Visible = true;
        _preview.ResetSize();
        Vector2 size = _preview.GetCombinedMinimumSize();
        float y = near == null ? PreviewTop : near.GetGlobalRect().GetCenter().Y - size.Y * 0.5f;
        y = Mathf.Clamp(y, PreviewTop, Mathf.Max(PreviewTop, viewH - 30f - size.Y));
        _preview.GlobalPosition = new Vector2(Mathf.Max(4f, column.Position.X - size.X - 8f), y);
    }

    /// <summary>Shows a kind's preview by its id (the checks).</summary>
    public bool Hover(string kindId)
    {
        ObjectFamily family = ObjectCatalogue.FamilyOf(kindId);
        ObjectVariant v = family?.VariantOf(kindId);
        if (v == null) return false;
        ShowPreview(family, v, TileOf(family.Id));
        return PreviewKind == v.Kind;
    }

    /// <summary>Where the preview is on screen (the checks: it must leave the library in sight).</summary>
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
        _place.Select(at);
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
                string key = TileKey(e);
                if (!keys.Contains(key)) keys.Add(key);
            }
        return keys;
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

    /// <summary>Shows the library (the Objects mode) or hides it.</summary>
    public void SetActive(bool active)
    {
        _root.Visible = active;
        if (!active) { HidePreview(); HideVariants(); }
        if (active && Prefs.Realm == null) SelectRealmOfMap();
    }

    private void SelectRealmOfMap()
    {
        string world = _state.Document?.Worlds is { Count: > 0 } w ? w[0] : _state.Document?.World;
        // A world may have two realms (the Palace's Cloud Court, the Kingdom of Horror's castle):
        // what the map is built from says which (MapRealm.Of), never the world alone.
        string set = string.IsNullOrEmpty(world) ? null : MapRealm.Of(_state.Document, world.Trim());
        if (set != null && set != Realm) SelectRealm(set);
    }

    private void SavePrefs() => Prefs.Save(_prefsPath);

    private void Refresh()
    {
        if (_snap != null) _snap.Text = ObjectEditing.SnapNames[_state.ObjectSnapIndex];
        if (_play != null) _play.SetPressedNoSignal(_state.MotionPlaying);
        if (_scrub != null) _scrub.SetValueNoSignal(_state.MotionTime % 60.0);
        string armed = _state.ObjectBrushKind;
        string armedFamily = armed != null && ObjectKindRegistry.TryGet(armed, out ObjectKind k) ? k.FamilyId : null;
        string brush = IsTerrainTool(_state.ActiveTool) ? _state.BrushDefId : null;
        foreach ((string id, Button rule) in _ruleTiles)
            if (GodotObject.IsInstanceValid(rule)) rule.SetPressedNoSignal(id == brush);
        foreach ((string key, (Button tile, LibraryEntry entry)) in _tiles)
        {
            if (!GodotObject.IsInstanceValid(tile)) continue;
            TileDef tileKind = entry.Variants.Count > 0 && entry.Variants[0].Kind.IsAdapter ? entry.Variants[0].Kind.AdapterTile : null;
            if (tileKind != null)
            {
                tile.SetPressedNoSignal(tileKind.Id == brush);
                tile.Modulate = AllowedOnLayer(tileKind) ? Colors.White : new Color(1f, 1f, 1f, 0.35f);
            }
            else
                tile.SetPressedNoSignal(key == armed || (key == entry.Family.Id && armedFamily == entry.Family.Id && entry.Family.VariantOf(armed) != null));
            if (tile.GetChildCount() > 3 && tile.GetChild(3) is Button star)
            {
                bool fav = Prefs.IsFavourite(entry.Family.Id);
                star.Text = fav ? "★" : "☆";
                star.Modulate = fav ? new Color("F2D16B") : new Color(1f, 1f, 1f, 0.45f);
            }
        }
    }

    /// <summary>A small round swatch for a filter, in the filter's colour.</summary>
    private static Texture2D Dot(string hex)
    {
        const int n = 24;
        Image image = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        var color = new Color(hex);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).Length();
                float a = Mathf.Clamp(n * 0.5f - 1f - d, 0f, 1f);   // a soft edge
                image.SetPixel(x, y, color with { A = a });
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
