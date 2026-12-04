namespace Fableland.MapCreation.Editor;

using System.Collections.Generic;
using Godot;
using Fableland.Map;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Editor.Tools;
using Fableland.MapCreation.Playtest;

/// <summary>
/// GDD §7.1 — the map editor shell. Root script of `Scenes/MapCreation/MapEditor.tscn`
/// (a thin root Control); every widget is built in code in <see cref="_Ready"/>.
///
/// STRUCTURAL RULE (GDD §7.6/§11.3): this class's own `_Draw` MUST stay empty/absent.
/// A Godot node's own `_Draw` renders BEHIND its children — the v0.5.x editor drew its
/// canvas in the root's `_Draw` and the opaque background child occluded the whole
/// thing. All world content lives in the dedicated <see cref="GridView"/> child instead
/// (built as child #2, above the canvas backdrop and below every UI panel).
/// </summary>
public partial class MapEditor : Control
{
	private EditorState _state;
	private GridView _gridView;
	private ColorRect _canvasBg;

	// MC4: the 8 editing tools + the routing/paste-mode bookkeeping that drives them.
	private ToolRegistry _tools;
	private EditorState.EditorTool _lastActiveTool;

	/// <summary>MC4 lightweight pseudo-tool state (GDD §7.3 "paste ghost follows
	/// cursor, click to stamp"): true while a paste is pending. While true, GridView's
	/// CellPressed is intercepted here (stamp + exit) instead of reaching the active
	/// tool, and <see cref="GetActiveGhost"/> shows the paste preview instead of the
	/// active tool's ghost. Not implemented as a real <see cref="ToolBase"/> because it
	/// isn't one of GDD §7.2's 8 rail tools and doesn't have a rail button/ActiveTool
	/// value of its own — it's an overlay on top of whichever tool was active.</summary>
	private bool _pasteModeActive;

	// MC5 palette/layer panel scaffolds — kept as fields per this phase's contract.
	internal VBoxContainer LayersBox;
	// Item 1: the palette now lives in a bottom dock (its own foldable strip), not the right panel.
	internal Button PreviewButton;

	// MC5: the panels themselves (built after the scaffolds exist, in _Ready).
	private LayerPanel _layerPanel;
	private ObjectPalettePanel _objectPalette;   // MapObjects.gdd §10
	private ObjectInspector _objectInspector;
	private VBoxContainer _rightPanelBox;

	/// <summary>GDD §6 — scratch seed of the most recent "Preview generation" roll, shown
	/// appended to the button text; null/empty while no preview is showing.</summary>
	private string _previewScratchSeed;

	private Label _mapNameLabel;
	private Label _mapRealmLabel;

	/// <summary>The map's realm beside its name — "Vanilla Kingdom", never a bare code.</summary>
	private void SyncMapRealm()
	{
		if (_mapRealmLabel == null) return;
		var names = new List<string>();
		foreach (string w in _state.Document?.Worlds ?? new List<string>())
		{
			string set = TileSets.ForWorldAbbr((w ?? "").Trim());
			string name = set != null && TileSets.TryGet(set, out TileSets.Info info) ? info.RealmName : w;
			if (!string.IsNullOrWhiteSpace(name) && !names.Contains(name)) names.Add(name);
		}
		_mapRealmLabel.Text = names.Count == 0 ? "" : "  · " + string.Join(", ", names);
	}
	private Button _gridToggleBtn;
	private Button _effectAreasToggleBtn;
	private Label _zoomLabel;
	private Label _cursorCellLabel;
	private Label _selectionCountLabel;
	private Label _nudgeLabel;
	private Label _unsavedDotLabel;

	/// <summary>GDD §2.3 — why the last Alt+arrow did nothing (or what it left behind), shown
	/// in the status bar in place of the nudge readout until the next state change.</summary>
	private string _nudgeNotice;
	private bool _nudgeNoticeFresh;

	private ConfirmationDialog _discardConfirmDialog;
	// Combat-map selection metadata (world / hardship / goal / terrain + immediate spawn tuning).
	// Kept as a single dialog because it belongs to the whole document, not to any visual layer.
	private AcceptDialog _mapAttributesDialog;
	private LineEdit _mapWorldsEdit;
	private LineEdit _mapHardshipEdit;
	private LineEdit _mapGoalsEdit;
	private OptionButton _mapTerrainSelect;
	private SpinBox _mapCrabWeight;
	private SpinBox _mapSeagullWeight;
	private SpinBox _mapSoulWeight;
	private SpinBox _mapCrabMaxY;
	private SpinBox _mapSeagullMinY;


	// Bug-fix (user report): every bar/panel can be folded to a header-only strip so it
	// stops covering the canvas. Panel refs kept so each fold closure (built where the bar
	// is constructed) can resize the right dimension.
	private PanelContainer _topBarPanel;
	private PanelContainer _leftRailPanel;
	private PanelContainer _rightPanel;
	private PanelContainer _statusBarPanel;

	// Item 6: per-tile-kind effect-area painter (global store, TileEffectStore).
	private AcceptDialog _effectDialog;
	private Label _effectDialogTitle;
	private Panel[] _effectCells;      // sub-cell toggles, row-major across full footprint
	private bool[] _effectMaskBits;    // same length as _effectCells
	private bool _effectDragging;
	private bool _effectPaintValue;    // the value being painted during a drag (true=on, false=off)
	private Color _effectPaintColor = Colors.White;
	private string _effectDialogDefId;
	private string _effectStorePath;
	private TextureRect _effectSpriteBg; // tile sprite shown behind the sub-cell grid
	private Control _effectGridHost;     // container that stacks sprite + grid + cell lines
	private GridContainer _effectGrid;   // single flat grid, 0 separation
	private Control _effectCellLines;    // transparent overlay that draws footprint-cell boundaries
	private int _effectGridCols;         // FootprintW × SubcellsPerAxis, for CellIndexAt
	private float _effectSubCellSize;    // computed px per sub-cell, for CellIndexAt
	private int _effectFootprintW;       // tile footprint cells wide, for cell-line drawing
	private int _effectFootprintH;       // tile footprint cells tall

	// Playtest session. It owns a disposable runtime map and Pomegraknight while the
	// editor document remains untouched beneath it.
	private bool _previewActive;
	private Label _previewHint;
	private MapPlaytestController _playtest;

	private const float TopBarHeight = 44f;
	private const float StatusBarHeight = 28f;
	private const float RailWidth = 48f;
	private const float SidePanelWidth = 300f;

	private const float FoldedBarThickness = 22f;
	private const float FoldedPanelWidth = 140f;

	/// <summary>Bottom offset (from the control's bottom edge) where the left rail and right
	/// panel stop — above both the status bar and the palette dock.</summary>
	private float SidePanelBottomOffset => -StatusBarHeight;

	/// <summary>The object palette (the editor check drives it).</summary>
	public ObjectPalettePanel ObjectPalette => _objectPalette;

	/// <summary>The rail (the editor check reads its width).</summary>
	public Control Rail => _leftRailPanel;

	/// <summary>The layer list (the editor check folds a layer's settings open and shut).</summary>
	public LayerPanel Layers => _layerPanel;

	/// <summary>The selected object's bar (the editor check reads whether it shows).</summary>
	public ObjectInspector ObjectBar => _objectInspector;

	/// <summary>MapObjects.gdd §10a: the Objects mode browses the object library, every other tool the
	/// tile palette — both in the right column's first tab; there is no bottom dock.</summary>
	private bool ObjectsDock => _state?.ActiveTool == EditorState.EditorTool.Objects;

	/// <summary>Lays the side panels out (they run down to the status bar) and shows the right tab.</summary>
	private void LayoutPaletteDock()
	{
		if (_leftRailPanel == null || _rightPanel == null) return;
		_leftRailPanel.OffsetBottom = SidePanelBottomOffset;
		_rightPanel.OffsetBottom = SidePanelBottomOffset;
		SyncRightTabs();
	}

	public override void _Ready()
	{
		ResolveDocument(out var doc, out var savePath);

		_state = new EditorState { Document = doc, SavePath = savePath };
		_state.CurrentLayerIndex = DefaultLayerIndex(doc);

		// Item 6: load the global per-tile-kind effect overrides before the first draw so the
		// "Show effect areas" overlay already reflects saved masks.
		_effectStorePath = TileEffectStore.LoadFromFolder(ProjectSettings.GlobalizePath("user://"), out var effectWarnings);
		foreach (var w in effectWarnings) GD.PushWarning("[MapEditor] " + w);

		BuildUi();

		// LayersBox / the palette dock exist now (built inside BuildUi); each panel
		// self-manages via its own EditorState subscriptions from here on.
		_layerPanel = new LayerPanel(_state, LayersBox);
		// One library for everything placed (the owner, 2026-12-04: "the previous tiles and library
		// function are the same. Make them the same"): object kinds and tile kinds alike, each tile
		// with its ⚙ — an object kind's collider studio, a tile kind's effect area.
		_objectPalette = new ObjectPalettePanel(_state, _libraryHost, kind => OpenColliderStudio(kind), OnConfigureEffect,
			kind => OpenObstacleSettings(kind));
		_objectInspector = new ObjectInspector(_state, _objectBarHost, kind => OpenColliderStudio(kind));
		// The library shows from the first frame, on the place the tool in hand wants (tiles for a
		// terrain tool): until now it appeared only once the tool changed.
		_objectPalette.FollowTool(_state.ActiveTool);
		SyncRightTabs();

		_gridView.State = _state;
		_gridView.CursorCellChanged += OnCursorCellChanged;
		_gridView.ViewChanged += OnViewChanged;

		_state.StateChanged += OnStateChanged;
		_state.Commands.Changed += OnCommandsChanged;

		// MC4: tools constructed once, after GridView/State are wired above so their
		// (state, view) references are already valid.
		_tools = new ToolRegistry(_state, _gridView);
		_lastActiveTool = _state.ActiveTool;
		_gridView.GhostProvider = GetActiveGhost;
		_gridView.CellPressed += OnCellPressed;
		_gridView.CellDragged += OnCellDragged;
		_gridView.CellReleased += OnCellReleased;

		RefreshAll();
	}

	/// <summary>GDD §10/T10 §3 — one-shot handoff from the browser (or a fresh document
	/// on a direct F5 launch, per the debug rule). Consumes `EditorLaunch.MapId` and
	/// clears it immediately after reading, whether or not the load succeeded.</summary>
	private void ResolveDocument(out MapDocument doc, out string savePath)
	{
		doc = null;
		savePath = null;

		// A map is opened from this build's folder, or from the older build's if this build
		// has no copy yet (it is upgraded to the 1 m grid as it loads); it is always saved to
		// this build's folder (UserMapStore).
		string userRoot = ProjectSettings.GlobalizePath("user://");
		if (EditorLaunch.MapId != null)
		{
			string openPath = UserMapStore.Find(userRoot, EditorLaunch.MapId);
			if (openPath != null)
			{
				doc = MapJson.Load(openPath, out var warnings);
				foreach (var w in warnings) GD.PushWarning("[MapEditor] " + w);
			}
			savePath = UserMapStore.SavePath(userRoot, EditorLaunch.MapId);
		}
		EditorLaunch.MapId = null;

		if (doc == null)
		{
			doc = MapDocument.CreateNew("Untitled");
			doc.Bounds = MapBounds.Sealed;   // MapObjects.gdd §9: a new map is sealed
			savePath = UserMapStore.SavePath(userRoot, doc.Id);
		}
	}

	/// <summary>Open decision (GDD silent): default the current layer to the
	/// battlefield if one exists, since that's the layer gameplay content is painted
	/// on; fall back to index 0 (e.g. `CreateNew` always seeds exactly one battlefield
	/// at index 0 anyway).</summary>
	private static int DefaultLayerIndex(MapDocument doc)
	{
		if (doc?.Layers == null) return 0;
		for (int i = 0; i < doc.Layers.Count; i++)
			if (doc.Layers[i]?.Role == MapLayerData.RoleBattlefield) return i;
		return 0;
	}

	// ---------------------------------------------------------------- UI build

	private void BuildUi()
	{
		// 1) Canvas backdrop (GDD §5): decorative, MUST ignore mouse (KNOWLEDGE v0.2.4)
		// so it never eats clicks meant for GridView/panels. MC5 updates .Color when
		// the map's canvas color changes.
		_canvasBg = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
		_canvasBg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_canvasBg.Color = ColorFromHex(_state.Document.Canvas?.Color, new Color(0.53f, 0.81f, 0.92f));
		AddChild(_canvasBg);

		// 2) World-draw child, full-rect; the UI panels below overlap it visually
		// (GDD §7.6/§11.3 — see the class-header comment for why this ordering matters).
		_gridView = new GridView();
		_gridView.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		AddChild(_gridView);

		// 3) UI chrome.
		BuildTopBar();
		BuildLeftRail();
		BuildRightPanel();
		BuildStatusBar();
		BuildPreviewHint();
		BuildDialogs();
		BuildEffectDialog();
	}

	private void BuildTopBar()
	{
		_topBarPanel = new PanelContainer();
		_topBarPanel.AnchorLeft = 0f; _topBarPanel.AnchorRight = 1f; _topBarPanel.AnchorTop = 0f; _topBarPanel.AnchorBottom = 0f;
		_topBarPanel.OffsetBottom = TopBarHeight;
		AddChild(_topBarPanel);

		var outer = new HBoxContainer();
		outer.AddThemeConstantOverride("separation", 4);
		_topBarPanel.AddChild(outer);

		var foldBtn = BuildFoldButton("Fold top bar");
		outer.AddChild(foldBtn);

		// The top bar (2026-12-01, a tidy paint-program screen): the map's name and realm, then icons
		// whose names show after a 1 s hover — map info, play, save · grid, effect areas · preview and
		// stamp generation · flip the tile selection · zoom and the cell size · back to the browser.
		var hbox = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		hbox.AddThemeConstantOverride("separation", 3);
		outer.AddChild(hbox);

		_mapNameLabel = new Label { Text = _state.Document.Name, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
		hbox.AddChild(_mapNameLabel);
		_mapRealmLabel = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
		_mapRealmLabel.AddThemeFontSizeOverride("font_size", 12);
		_mapRealmLabel.AddThemeColorOverride("font_color", new Color("F2D16B"));
		hbox.AddChild(_mapRealmLabel);
		SyncMapRealm();

		Button Icon(string icon, string name, System.Action run, bool toggle = false)
		{
			Button b = EditorIcons.Button(icon, name, toggle, side: 34f);
			b.Pressed += run;
			hbox.AddChild(b);
			return b;
		}
		void Gap() => hbox.AddChild(new Control { CustomMinimumSize = new Vector2(8f, 0f) });

		Icon("info", "Map info — world, hardship, goals, terrain, foe-spawn rules", OpenMapAttributes);
		Icon("play", "Play — playtest this map as Pomegraknight (Esc returns)", EnterPreview);
		Icon("save", "Save (Ctrl+S)", DoSave);
		Gap();
		_gridToggleBtn = Icon("grid", "Grid", () =>
		{
			_state.ShowGrid = _gridToggleBtn.ButtonPressed;
			_state.RaiseStateChanged();
		}, toggle: true);
		_gridToggleBtn.SetPressedNoSignal(_state.ShowGrid);
		_effectAreasToggleBtn = Icon("overlay", "Effect areas — every collider in its colour", () =>
		{
			_state.ShowEffectAreas = _effectAreasToggleBtn.ButtonPressed;
			_state.RaiseStateChanged();
		}, toggle: true);
		_effectAreasToggleBtn.SetPressedNoSignal(_state.ShowEffectAreas);
		Gap();
		// GDD §6 — rolls a scratch seed and previews rule-tile generation (Esc clears); Generate
		// stamps the rule zones into real, undoable tiles (item 4).
		PreviewButton = Icon("dice", "Preview generation — a scratch seed for the rule zones (Esc clears)", OnPreviewGenPressed);
		Icon("stamp", "Generate — stamp real tiles from the rule zones (undoable)", OnGeneratePressed);
		Icon("flip", "Flip the selected tiles (H)", FlipSelectionHorizontal);
		Gap();

		_zoomLabel = new Label { Text = "100%", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
		_zoomLabel.AddThemeFontSizeOverride("font_size", 12);
		hbox.AddChild(_zoomLabel);
		// Computed, never a literal — GDD §7.5 permanent cell-size indicator.
		var cellLabel = new Label { Text = $"· {MapGrid.MetersPerCell:0} m = {(int)MapGrid.PixelsPerCell} px", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
		cellLabel.AddThemeFontSizeOverride("font_size", 12);
		hbox.AddChild(cellLabel);
		Gap();
		Icon("back", "Back to the map browser", OnBackPressed);

		bool folded = false;
		foldBtn.Pressed += () =>
		{
			folded = !folded;
			foldBtn.Text = folded ? "▸" : "▾";
			hbox.Visible = !folded;
			_topBarPanel.OffsetBottom = folded ? FoldedBarThickness : TopBarHeight;
		};
	}

	/// <summary>One icon of the tool rail: a tool, or a group of tools that shows the one in use
	/// (Photoshop's tool groups — a right-click lists the others).</summary>
	private sealed class RailGroup
	{
		public Button Btn;
		public EditorState.EditorTool[] Tools;
		public EditorState.EditorTool Current;
	}

	private readonly System.Collections.Generic.List<RailGroup> _railGroups = new();

	/// <summary>The rail's icons, top to bottom (the editor check reads them).</summary>
	public System.Collections.Generic.IReadOnlyList<Button> RailButtons => _railGroups.ConvertAll(g => g.Btn);

	private static (string Icon, string Name) ToolLook(EditorState.EditorTool tool) => tool switch
	{
		EditorState.EditorTool.Objects => ("objects", "Objects (O, V) — select, move and place map objects"),
		EditorState.EditorTool.Move => ("move", "Move (V) — move the selected tiles"),
		EditorState.EditorTool.Marquee => ("marquee", "Marquee select (M) — drag inside the selection to move it"),
		EditorState.EditorTool.Lasso => ("lasso", "Lasso select (L) — drag inside the selection to move it"),
		EditorState.EditorTool.Paint => ("brush", "Brush (B) — paint terrain tiles"),
		EditorState.EditorTool.Rect => ("rect", "Rectangle (R) — fill a box of tiles"),
		EditorState.EditorTool.Bucket => ("bucket", "Bucket (F) — fill an area"),
		EditorState.EditorTool.Erase => ("eraser", "Eraser (E)"),
		_ => ("eyedrop", "Eyedropper (I) — pick what is under the cursor"),
	};

	/// <summary>The tool rail (owner, 2026-12-01: "use icons … just like Photoshop"): five icons,
	/// their names after a 1 s hover; the selection and paint icons are groups — a click uses the
	/// tool shown, a right-click (or the corner mark) lists the group. Every shortcut still works.
	/// No Move icon (2026-12-04: "the objects can also move. So we don't need a separate move
	/// tool"): Objects selects and moves objects, and V picks it; a drag that starts on the tile
	/// selection moves it with the select tools.</summary>
	private void BuildLeftRail()
	{
		_leftRailPanel = new PanelContainer();
		_leftRailPanel.AnchorLeft = 0f; _leftRailPanel.AnchorRight = 0f; _leftRailPanel.AnchorTop = 0f; _leftRailPanel.AnchorBottom = 1f;
		_leftRailPanel.OffsetRight = RailWidth;
		_leftRailPanel.OffsetTop = TopBarHeight; _leftRailPanel.OffsetBottom = SidePanelBottomOffset;
		AddChild(_leftRailPanel);

		var rail = new VBoxContainer();
		rail.AddThemeConstantOverride("separation", 4);
		_leftRailPanel.AddChild(rail);

		void AddGroup(params EditorState.EditorTool[] tools)
		{
			var g = new RailGroup { Tools = tools, Current = tools[0] };
			(string icon, string name) = ToolLook(g.Current);
			g.Btn = EditorIcons.Button(icon, name, toggle: true, side: 40f);
			g.Btn.Pressed += () => SetTool(g.Current);
			if (tools.Length > 1)
			{
				var mark = new Label { Text = "◢", MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(30f, 27f), Size = new Vector2(10f, 12f) };
				mark.AddThemeFontSizeOverride("font_size", 8);
				mark.AddThemeColorOverride("font_color", new Color(0.93f, 0.9f, 0.84f, 0.8f));
				g.Btn.AddChild(mark);
				g.Btn.GuiInput += e =>
				{
					if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) ShowRailGroup(g);
				};
			}
			rail.AddChild(g.Btn);
			_railGroups.Add(g);
		}

		AddGroup(EditorState.EditorTool.Objects);   // MapObjects.gdd §10; moves objects, V too
		AddGroup(EditorState.EditorTool.Marquee, EditorState.EditorTool.Lasso);
		AddGroup(EditorState.EditorTool.Paint, EditorState.EditorTool.Rect, EditorState.EditorTool.Bucket);
		AddGroup(EditorState.EditorTool.Erase);
		AddGroup(EditorState.EditorTool.Eyedropper);

		SyncRailHighlight();
	}

	/// <summary>Lists a group's tools beside its icon; picking one makes it the group's tool.</summary>
	private void ShowRailGroup(RailGroup g)
	{
		var menu = new PopupMenu();
		for (int i = 0; i < g.Tools.Length; i++)
		{
			(string icon, string name) = ToolLook(g.Tools[i]);
			menu.AddIconItem(EditorIcons.Get(icon), name, i);
		}
		menu.IdPressed += id => ChooseRailTool(g, g.Tools[(int)id]);
		menu.PopupHide += () => menu.QueueFree();
		AddChild(menu);
		menu.Position = (Vector2I)(g.Btn.GetScreenTransform() * new Vector2(g.Btn.Size.X + 4f, 0f));
		menu.Popup();
	}

	/// <summary>Makes <paramref name="tool"/> its group's tool and uses it (the group menu; the checks).</summary>
	public void ChooseRailTool(EditorState.EditorTool tool)
	{
		RailGroup g = _railGroups.Find(x => System.Array.IndexOf(x.Tools, tool) >= 0);
		if (g != null) ChooseRailTool(g, tool);
	}

	private void ChooseRailTool(RailGroup g, EditorState.EditorTool tool)
	{
		g.Current = tool;
		(string icon, string name) = ToolLook(tool);
		g.Btn.Icon = EditorIcons.Get(icon);
		HoverName.Rename(g.Btn, name);
		SetTool(tool);
	}

	/// <summary>Item 1 — the right panel is now Layers-only (the palette moved to the bottom
	/// dock, <see cref="BuildPaletteDock"/>), so the Layers scroll expands to the full panel
	/// height instead of splitting space with the palette.</summary>
	private Control _libraryHost;
	private Control _objectBarHost;
	private ScrollContainer _layersScroll;
	private Button _assetsTab, _layersTab;
	private bool _rightFolded;
	private bool _layersChosenInObjects, _layersChosenInTiles;

	/// <summary>The right column (owner, 2026-12-01: "simplify the right part", Photoshop-like):
	/// a header with the fold and two tabs — Library (the object library, in the Objects mode)
	/// and Layers — and above them the selected object's compact bar (<see cref="ObjectInspector"/>).
	/// The library lives here, not in the bottom dock, so the map keeps its full height.</summary>
	private void BuildRightPanel()
	{
		_rightPanel = new PanelContainer();
		_rightPanel.AnchorLeft = 1f; _rightPanel.AnchorRight = 1f; _rightPanel.AnchorTop = 0f; _rightPanel.AnchorBottom = 1f;
		_rightPanel.OffsetLeft = -SidePanelWidth;
		_rightPanel.OffsetTop = TopBarHeight; _rightPanel.OffsetBottom = SidePanelBottomOffset;
		_rightPanel.ClipContents = true;
		AddChild(_rightPanel);

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride("separation", 4);
		_rightPanel.AddChild(vbox);
		_rightPanelBox = vbox;

		var header = new HBoxContainer();
		header.AddThemeConstantOverride("separation", 2);
		var foldBtn = BuildFoldButton("Fold the right panel");
		header.AddChild(foldBtn);
		var tabs = new ButtonGroup();
		Button Tab(string text)
		{
			var b = new Button { Text = text, ToggleMode = true, ButtonGroup = tabs, FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
			b.AddThemeFontSizeOverride("font_size", 13);
			header.AddChild(b);
			return b;
		}
		_assetsTab = Tab("Library");
		_layersTab = Tab("Layers");
		_assetsTab.Pressed += () => { ChooseLayers(false); SyncRightTabs(); };
		_layersTab.Pressed += () => { ChooseLayers(true); SyncRightTabs(); };
		vbox.AddChild(header);

		_objectBarHost = new VBoxContainer();
		vbox.AddChild(_objectBarHost);

		_libraryHost = new MarginContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, Visible = false };
		vbox.AddChild(_libraryHost);
		_layersScroll = new ScrollContainer
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(0, 100),
		};
		LayersBox = new VBoxContainer();
		_layersScroll.AddChild(LayersBox);
		vbox.AddChild(_layersScroll);

		foldBtn.Pressed += () =>
		{
			_rightFolded = !_rightFolded;
			foldBtn.Text = _rightFolded ? "▸" : "▾";
			_rightPanel.OffsetLeft = _rightFolded ? -FoldedPanelWidth : -SidePanelWidth;
			SyncRightTabs();
			LayoutPaletteDock();
		};
		SyncRightTabs();
	}

	private void ChooseLayers(bool layers)
	{
		if (ObjectsDock) _layersChosenInObjects = layers;
		else _layersChosenInTiles = layers;
	}

	/// <summary>Shows the chosen tab. The first tab is the Library in every mode — object kinds and
	/// tile kinds in one place (2026-12-04; until then the terrain tools had a Tiles palette of their
	/// own); with a terrain tool in hand it opens on the tiles. The second is the Layers. The Objects
	/// mode and the terrain tools each remember which of the two was last open.</summary>
	private void SyncRightTabs()
	{
		if (_assetsTab == null) return;
		bool objects = ObjectsDock;
		bool layers = objects ? _layersChosenInObjects : _layersChosenInTiles;
		_assetsTab.Text = "Library";
		_assetsTab.SetPressedNoSignal(!layers);
		_layersTab.SetPressedNoSignal(layers);
		_libraryHost.Visible = !layers && !_rightFolded;
		_objectPalette?.SetActive(_libraryHost.Visible);
		_layersScroll.Visible = layers && !_rightFolded;
		_objectBarHost.Visible = objects && !_rightFolded;
	}

	/// <summary>The library shows the tile kinds (a terrain tool's place; the editor check).</summary>
	public bool TilesShown => LibraryShown && _objectPalette?.Place?.Kind == LibraryPlaceKind.Tiles;

	/// <summary>Which tab of the right column shows (the editor check reads it).</summary>
	public bool LibraryShown => _libraryHost != null && _libraryHost.IsVisibleInTree();

	/// <summary>Shows the library or the layers tab, as a click on it would (the checks).</summary>
	public void ShowRightTab(bool library)
	{
		ChooseLayers(!library);
		SyncRightTabs();
	}

	private void BuildStatusBar()
	{
		_statusBarPanel = new PanelContainer();
		_statusBarPanel.AnchorLeft = 0f; _statusBarPanel.AnchorRight = 1f; _statusBarPanel.AnchorTop = 1f; _statusBarPanel.AnchorBottom = 1f;
		_statusBarPanel.OffsetTop = -StatusBarHeight;
		AddChild(_statusBarPanel);

		var outer = new HBoxContainer();
		outer.AddThemeConstantOverride("separation", 4);
		_statusBarPanel.AddChild(outer);

		var foldBtn = BuildFoldButton("Fold status bar");
		outer.AddChild(foldBtn);

		var hbox = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		hbox.AddThemeConstantOverride("separation", 16);
		outer.AddChild(hbox);

		_cursorCellLabel = new Label { Text = "Cell: —" };
		hbox.AddChild(_cursorCellLabel);

		_selectionCountLabel = new Label { Text = "Sel: 0" };
		hbox.AddChild(_selectionCountLabel);

		// GDD §2.3 — the selection's sub-cell nudge, or why the last nudge was refused.
		_nudgeLabel = new Label
		{
			Text = "",
			TooltipText = "Alt + arrow keys slide the selected tiles a quarter cell (0.25 m).\n" +
				"Ground and other terrain stay on the grid.",
			MouseFilter = Control.MouseFilterEnum.Pass,
		};
		hbox.AddChild(_nudgeLabel);

		_unsavedDotLabel = new Label { Text = "●", TooltipText = "Unsaved changes", Visible = false };
		hbox.AddChild(_unsavedDotLabel);

		bool folded = false;
		foldBtn.Pressed += () =>
		{
			folded = !folded;
			foldBtn.Text = folded ? "▸" : "▾";
			hbox.Visible = !folded;
			_statusBarPanel.OffsetTop = folded ? -FoldedBarThickness : -StatusBarHeight;
		};
	}

	/// <summary>Small always-visible toggle button shared by every foldable bar/section
	/// (top bar, tool rail, layers/palette sections, status bar) — flat so it doesn't look
	/// like a tool button, fixed tiny size so it stays a minimal header even when folded.</summary>
	private static Button BuildFoldButton(string tooltip) => new()
	{
		Text = "▾",
		Flat = true,
		FocusMode = Control.FocusModeEnum.None,
		CustomMinimumSize = new Vector2(20, 20),
		TooltipText = tooltip,
	};

	private void BuildDialogs()
	{
		_discardConfirmDialog = new ConfirmationDialog
		{
			Title = "Discard changes?",
			DialogText = "Discard unsaved changes?",
		};
		AddChild(_discardConfirmDialog);
		_discardConfirmDialog.Confirmed += () =>
			GetTree().ChangeSceneToFile("res://Scenes/MapCreation/MapBrowser.tscn");
		BuildMapAttributesDialog();
	}

	private void BuildMapAttributesDialog()
	{
		_mapAttributesDialog = new AcceptDialog { Title = "Combat Map Attributes", MinSize = new Vector2I(430, 410) };
		AddChild(_mapAttributesDialog);
		var body = new VBoxContainer();
		body.AddThemeConstantOverride("separation", 6);
		_mapAttributesDialog.AddChild(body);
		body.AddChild(new Label { Text = "Empty world/level fields mean all. Goals are comma-separated: claim, protect, destroy, slaughter." });

		_mapWorldsEdit = AddMetadataTextField(body, "Worlds (names or abbreviations)");
		_mapHardshipEdit = AddMetadataTextField(body, "Hardship levels (1–6, comma-separated)");
		_mapGoalsEdit = AddMetadataTextField(body, "Goals (comma-separated)");

		body.AddChild(new Label { Text = "Terrain" });
		_mapTerrainSelect = new OptionButton();
		_mapTerrainSelect.AddItem("Sea-level", 0);
		_mapTerrainSelect.AddItem("High-ground", 1);
		_mapTerrainSelect.AddItem("Low-ground", 2);
		// "*" serves every altitude band (§9). It must be offered here: a map saved with it
		// would otherwise open as Sea-level and be silently narrowed by the next Apply.
		_mapTerrainSelect.AddItem("Any terrain", 3);
		body.AddChild(_mapTerrainSelect);

		body.AddChild(new Label { Text = "Foe composition (map default; weights)" });
		var weights = new HBoxContainer();
		weights.AddChild(new Label { Text = "Crab", CustomMinimumSize = new Vector2(56f, 0f) });
		_mapCrabWeight = MakeMetadataSpin(0, 1000, 60); weights.AddChild(_mapCrabWeight);
		weights.AddChild(new Label { Text = "Seagull", CustomMinimumSize = new Vector2(64f, 0f) });
		_mapSeagullWeight = MakeMetadataSpin(0, 1000, 40); weights.AddChild(_mapSeagullWeight);
		// −1: the map names no soul weight, and its world's mix applies (KingdomOfHorror.gdd §7.1).
		weights.AddChild(new Label { Text = "Soul (−1 world's)", CustomMinimumSize = new Vector2(120f, 0f) });
		_mapSoulWeight = MakeMetadataSpin(-1, 1000, -1); weights.AddChild(_mapSoulWeight);
		body.AddChild(weights);

		body.AddChild(new Label { Text = "Foe-spawn marker row rules (−1 means no limit)" });
		var rows = new HBoxContainer();
		rows.AddChild(new Label { Text = "Crab max Y", CustomMinimumSize = new Vector2(92f, 0f) });
		_mapCrabMaxY = MakeMetadataSpin(-1, MapLayerData.MaxGridHeight - 1, -1); rows.AddChild(_mapCrabMaxY);
		rows.AddChild(new Label { Text = "Seagull min Y", CustomMinimumSize = new Vector2(98f, 0f) });
		_mapSeagullMinY = MakeMetadataSpin(-1, MapLayerData.MaxGridHeight - 1, -1); rows.AddChild(_mapSeagullMinY);
		body.AddChild(rows);

		_mapAttributesDialog.GetOkButton().Text = "Apply";
		_mapAttributesDialog.Confirmed += ApplyMapAttributes;
	}

	private static LineEdit AddMetadataTextField(Container parent, string label)
	{
		parent.AddChild(new Label { Text = label });
		var field = new LineEdit();
		parent.AddChild(field);
		return field;
	}

	private static SpinBox MakeMetadataSpin(int min, int max, int value) => new()
	{
		MinValue = min,
		MaxValue = max,
		Step = 1,
		Value = value,
		CustomMinimumSize = new Vector2(64f, 0f),
	};

	private void OpenMapAttributes()
	{
		if (_mapAttributesDialog == null || _state?.Document == null) return;
		MapDocument doc = _state.Document;
		_mapWorldsEdit.Text = string.Join(", ", doc.Worlds ?? new List<string>());
		_mapHardshipEdit.Text = string.Join(", ", doc.HardshipLevels ?? new List<int>());
		_mapGoalsEdit.Text = string.Join(", ", doc.Goals ?? new List<string> { CombatMapGoals.Claim });
		_mapTerrainSelect.Select(doc.Terrain == "*" ? 3
			: doc.Terrain == CombatMapTerrain.High ? 1 : doc.Terrain == CombatMapTerrain.Lowground ? 2 : 0);

		FoeComposition composition = FindDefaultComposition(doc);
		_mapCrabWeight.Value = composition?.CrabWeight ?? 60;
		_mapSeagullWeight.Value = composition?.SeagullWeight ?? 40;
		_mapSoulWeight.Value = composition?.SoulWeight ?? -1;
		_mapCrabMaxY.Value = doc.FoeSpawnRules?.CrabMaxCellY ?? -1;
		_mapSeagullMinY.Value = doc.FoeSpawnRules?.SeagullMinCellY ?? -1;
		_mapAttributesDialog.PopupCentered();
	}

	private void ApplyMapAttributes()
	{
		MapDocument doc = _state?.Document;
		if (doc == null) return;
		var beforeWorlds = new List<string>(doc.Worlds ?? new List<string>());
		var beforeLevels = new List<int>(doc.HardshipLevels ?? new List<int>());
		var beforeGoals = new List<string>(doc.Goals ?? new List<string>());
		string beforeTerrain = doc.Terrain;
		var beforeCompositions = CopyCompositions(doc.FoeCompositions);
		var beforeRules = CopyRules(doc.FoeSpawnRules);

		var afterWorlds = ParseWords(_mapWorldsEdit.Text, false);
		var afterLevels = ParseLevels(_mapHardshipEdit.Text);
		var afterGoals = ParseWords(_mapGoalsEdit.Text, true);
		string afterTerrain = _mapTerrainSelect.Selected == 3 ? "*"
			: _mapTerrainSelect.Selected == 1 ? CombatMapTerrain.High
			: _mapTerrainSelect.Selected == 2 ? CombatMapTerrain.Lowground : CombatMapTerrain.SeaLevel;
		var afterCompositions = new List<FoeComposition>
		{
			new()
			{
				Level = 0, CrabWeight = (int)_mapCrabWeight.Value, SeagullWeight = (int)_mapSeagullWeight.Value,
				SoulWeight = _mapSoulWeight.Value < 0 ? null : (int)_mapSoulWeight.Value,
			},
		};
		var afterRules = new FoeSpawnRules
		{
			CrabMaxCellY = _mapCrabMaxY.Value < 0 ? null : (int)_mapCrabMaxY.Value,
			SeagullMinCellY = _mapSeagullMinY.Value < 0 ? null : (int)_mapSeagullMinY.Value,
		};

		void Apply(List<string> worlds, List<int> levels, List<string> goals, string terrain,
			List<FoeComposition> comps, FoeSpawnRules rules)
		{
			doc.Worlds = new List<string>(worlds);
			doc.World = doc.Worlds.Count == 1 ? doc.Worlds[0] : ""; // v1 card compatibility
			doc.HardshipLevels = new List<int>(levels);
			doc.Goals = new List<string>(goals);
			doc.Terrain = terrain;
			doc.FoeCompositions = CopyCompositions(comps);
			doc.FoeSpawnRules = CopyRules(rules);
		}

		_state.Commands.Push(new PropertyEditCommand("Edit Combat Map Attributes",
			() => Apply(afterWorlds, afterLevels, afterGoals, afterTerrain, afterCompositions, afterRules),
			() => Apply(beforeWorlds, beforeLevels, beforeGoals, beforeTerrain, beforeCompositions, beforeRules)));
		_state.RaiseStateChanged();
	}

	private static FoeComposition FindDefaultComposition(MapDocument doc)
	{
		if (doc?.FoeCompositions == null) return null;
		for (int i = 0; i < doc.FoeCompositions.Count; i++)
			if (doc.FoeCompositions[i]?.Level == 0) return doc.FoeCompositions[i];
		return null;
	}

	private static List<string> ParseWords(string text, bool goals)
	{
		var values = new List<string>();
		foreach (string part in (text ?? "").Split(',', System.StringSplitOptions.RemoveEmptyEntries))
		{
			string value = part.Trim();
			if (value.Length == 0) continue;
			value = goals ? value.ToLowerInvariant() : value;
			if (goals && value == "collection") value = CombatMapGoals.Claim;
			if (!values.Contains(value)) values.Add(value);
		}
		if (goals && values.Count == 0) values.Add(CombatMapGoals.Claim);
		return values;
	}

	private static List<int> ParseLevels(string text)
	{
		var values = new List<int>();
		foreach (string part in (text ?? "").Split(',', System.StringSplitOptions.RemoveEmptyEntries))
		{
			if (!int.TryParse(part.Trim(), out int level) || level < 1 || level > 6 || values.Contains(level)) continue;
			values.Add(level);
		}
		return values;
	}

	private static List<FoeComposition> CopyCompositions(List<FoeComposition> source)
	{
		var copy = new List<FoeComposition>();
		if (source == null) return copy;
		foreach (FoeComposition entry in source)
			if (entry != null) copy.Add(new FoeComposition { Level = entry.Level, CrabWeight = entry.CrabWeight, SeagullWeight = entry.SeagullWeight, SoulWeight = entry.SoulWeight });
		return copy;
	}

	private static FoeSpawnRules CopyRules(FoeSpawnRules source) => new()
	{
		CrabMaxCellY = source?.CrabMaxCellY,
		SeagullMinCellY = source?.SeagullMinCellY,
	};

	/// <summary>Legacy editor hint retained for layout compatibility; the runtime playtest
	/// provides its own fixed-screen hint so a Camera2D cannot move it.</summary>
	private void BuildPreviewHint()
	{
		_previewHint = new Label
		{
			Text = "▶ Playtest — Esc to exit",
			Visible = false,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			HorizontalAlignment = HorizontalAlignment.Center,
		};
		_previewHint.AnchorLeft = 0f; _previewHint.AnchorRight = 1f;
		_previewHint.AnchorTop = 0f; _previewHint.AnchorBottom = 0f;
		_previewHint.OffsetTop = 10f; _previewHint.OffsetBottom = 34f;
		AddChild(_previewHint);
	}

	/// <summary>Item 6 — the per-tile-kind effect-area painter. Shows every sub-cell across
	/// the tile's ENTIRE footprint (e.g. a 3×1 sun lounger shows a 12×4 sub-cell grid), with
	/// the tile's sprite rendered behind the grid as a visual reference. Drag to paint.
	/// OK saves the masks into the global <see cref="TileEffectStore"/> (applies to every
	/// instance of the kind, in every map); "Clear" reverts to the def's code default.
	/// The dialog shell is built once; <see cref="OnConfigureEffect"/> rebuilds the grid
	/// and sprite background each time a different tile's gear is clicked.</summary>
	private void BuildEffectDialog()
	{
		_effectDialog = new AcceptDialog
		{
			Title = "Effect Area",
			MinSize = new Vector2I(280, 300),
		};
		AddChild(_effectDialog);

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride("separation", 6);
		_effectDialog.AddChild(vbox);

		_effectDialogTitle = new Label { Text = "" };
		vbox.AddChild(_effectDialogTitle);
		vbox.AddChild(new Label
		{
			Text = "Click or drag to toggle sub-cells across the full footprint.\nApplies to every placed instance, in every map.",
		});

		// Host stacks three overlapping layers: sprite (back), sub-cell grid, cell-boundary lines (front).
		// The host handles all drag input; children use MouseFilter.Ignore so events bubble up.
		_effectGridHost = new Control
		{
			// Keep the host at the calculated grid dimensions even when the dialog is wider.
			// Otherwise a VBox stretches a 1x1 grid to the dialog width while hit-testing
			// still divides by the calculated sub-cell size.
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
			SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
			MouseFilter = Control.MouseFilterEnum.Stop,
		};
		_effectGridHost.GuiInput += OnEffectGridInput;
		vbox.AddChild(_effectGridHost);

		// Layer 1 — sprite background, scaled to exactly fill the host.
		_effectSpriteBg = new TextureRect
		{
			StretchMode = TextureRect.StretchModeEnum.Scale,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_effectSpriteBg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_effectGridHost.AddChild(_effectSpriteBg);

		// Layer 2 — sub-cell grid, zero gaps (boundaries are drawn by layer 3).
		_effectGrid = new GridContainer();
		_effectGrid.AddThemeConstantOverride("h_separation", 0);
		_effectGrid.AddThemeConstantOverride("v_separation", 0);
		_effectGrid.MouseFilter = Control.MouseFilterEnum.Ignore;
		_effectGrid.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_effectGridHost.AddChild(_effectGrid);

		// Layer 3 — transparent overlay that draws thick lines at footprint-cell boundaries.
		_effectCellLines = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		_effectCellLines.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_effectCellLines.Draw += OnEffectCellLinesDraw;
		_effectGridHost.AddChild(_effectCellLines);

		_effectDialog.GetOkButton().Text = "Save";
		_effectDialog.Confirmed += OnEffectDialogSave;
		_effectDialog.Canceled += () => _effectDragging = false;
		_effectDialog.AddButton("Clear (use default)", right: false, action: "clear");
		_effectDialog.CustomAction += OnEffectDialogCustomAction;
	}

	/// <summary>Drag-to-paint input handler attached to the grid (not individual cells, so
	/// mouse-move across cell boundaries works).</summary>
	private void OnEffectGridInput(InputEvent ev)
	{
		if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
		{
			if (mb.Pressed)
			{
				int idx = CellIndexAt(mb.Position);
				if (idx >= 0 && idx < _effectMaskBits.Length)
				{
					_effectDragging = true;
					_effectPaintValue = !_effectMaskBits[idx];
					_effectMaskBits[idx] = _effectPaintValue;
					UpdateEffectCell(idx);
				}
			}
			else
			{
				_effectDragging = false;
			}
		}
		else if (ev is InputEventMouseMotion mm && _effectDragging)
		{
			int idx = CellIndexAt(mm.Position);
			if (idx >= 0 && idx < _effectMaskBits.Length && _effectMaskBits[idx] != _effectPaintValue)
			{
				_effectMaskBits[idx] = _effectPaintValue;
				UpdateEffectCell(idx);
			}
		}
	}

	/// <summary>Map host-local coordinates to a flat sub-cell index by simple division
	/// (zero gaps between all cells). Returns -1 when outside the grid.</summary>
	private int CellIndexAt(Vector2 pos)
	{
		if (_effectSubCellSize <= 0 || _effectGridCols <= 0 || _effectCells == null) return -1;
		int col = (int)(pos.X / _effectSubCellSize);
		int row = (int)(pos.Y / _effectSubCellSize);
		int gridRows = _effectCells.Length / _effectGridCols;
		if (col < 0 || col >= _effectGridCols || row < 0 || row >= gridRows) return -1;
		return row * _effectGridCols + col;
	}

	private void OnConfigureEffect(string defId)
	{
		if (_effectDialog == null || !TileRegistry.TryGet(defId, out var def)) return;

		_effectDialogDefId = defId;
		_effectPaintColor = ColorFromHex(def.EditorColor, Colors.White);
		_effectDialogTitle.Text = $"{def.DisplayName}  ({def.Category})  —  {def.FootprintW}×{def.FootprintH} cells";

		// Rebuild the sub-cell grid for this tile's full footprint.
		RebuildEffectGrid(def);

		// Load the tile's sprite as a dimmed background reference behind the grid.
		var spriteTex = (!string.IsNullOrEmpty(def.SpriteSlot) && ResourceLoader.Exists(def.SpriteSlot))
			? ResourceLoader.Load<Texture2D>(def.SpriteSlot) : null;
		_effectSpriteBg.Texture = spriteTex;
		_effectSpriteBg.Visible = spriteTex != null;
		// Dim the sprite so the overlay cells read clearly.
		_effectSpriteBg.Modulate = new Color(1f, 1f, 1f, 0.35f);

		_effectDialog.PopupCentered();
	}

	/// <summary>Clear and rebuild a single flat sub-cell grid (zero gaps) for the tile's
	/// full footprint. Sub-cell size is clamped to keep the dialog within reasonable bounds.
	/// Footprint-cell boundaries are drawn by <see cref="OnEffectCellLinesDraw"/>.</summary>
	private void RebuildEffectGrid(TileDef def)
	{
		// Remove and free old grid children.
		while (_effectGrid.GetChildCount() > 0)
		{
			var child = _effectGrid.GetChild(0);
			_effectGrid.RemoveChild(child);
			child.QueueFree();
		}

		_effectFootprintW = def.FootprintW;
		_effectFootprintH = def.FootprintH;
		_effectGridCols = def.FootprintW * ShapeDef.SubcellsPerAxis;
		int rows = def.FootprintH * ShapeDef.SubcellsPerAxis;

		// Scale sub-cells so the grid fits within ~420×400 px: a footprint counts 1 m cells now,
		// so the tallest kind (the lifeguard tower, 8 × 16) is 32 × 64 sub-cells.
		const float maxGridW = 420f;
		const float maxGridH = 400f;
		const float maxSubCell = 42f;
		const float minSubCell = 6f;
		_effectSubCellSize = Mathf.Clamp(
			Mathf.Min(maxGridW / _effectGridCols, maxGridH / rows),
			minSubCell, maxSubCell);

		_effectGrid.Columns = _effectGridCols;

		float totalW = _effectGridCols * _effectSubCellSize;
		float totalH = rows * _effectSubCellSize;
		var gridSize = new Vector2(totalW, totalH);
		_effectGridHost.CustomMinimumSize = gridSize;
		_effectGridHost.Size = gridSize;

		int cellCount = _effectGridCols * rows;
		_effectCells = new Panel[cellCount];
		_effectMaskBits = new bool[cellCount];

		// Load the saved masks for this def (or the code-default approximation).
		int[] savedMasks = TileEffectStore.OpeningMasksFor(def);

		for (int i = 0; i < cellCount; i++)
		{
			// Map flat sub-cell index → (footprint cell index, sub-cell bit within that cell).
			int subCol = i % _effectGridCols;
			int subRow = i / _effectGridCols;
			int cellX = subCol / ShapeDef.SubcellsPerAxis;
			int cellY = subRow / ShapeDef.SubcellsPerAxis;
			int subX = subCol % ShapeDef.SubcellsPerAxis;
			int subY = subRow % ShapeDef.SubcellsPerAxis;
			int cellIdx = cellY * def.FootprintW + cellX;
			int bit = subY * ShapeDef.SubcellsPerAxis + subX;

			int mask = (cellIdx < savedMasks.Length) ? savedMasks[cellIdx] : 0;
			_effectMaskBits[i] = (mask & (1 << bit)) != 0;

			var p = new Panel
			{
				CustomMinimumSize = new Vector2(_effectSubCellSize, _effectSubCellSize),
				MouseFilter = Control.MouseFilterEnum.Ignore,
			};
			_effectGrid.AddChild(p);
			_effectCells[i] = p;
			UpdateEffectCell(i);
		}

		// Redraw the footprint-cell boundary lines (layer 3).
		_effectCellLines.QueueRedraw();
	}

	private void UpdateEffectCell(int i)
	{
		// Sub-cell border: subtle dark line so individual sub-cells are visible
		// but footprint-cell boundary lines (drawn by OnEffectCellLinesDraw) read clearly.
		var style = new StyleBoxFlat
		{
			// Keep both states translucent: the SpriteSlot texture is the alignment reference
			// and must remain visible through the painted overlay.
			BgColor = _effectMaskBits[i]
				? new Color(_effectPaintColor.R, _effectPaintColor.G, _effectPaintColor.B, 0.62f)
				: new Color(0.04f, 0.04f, 0.06f, 0.12f),
			BorderColor = new Color(0f, 0f, 0f, 0.35f),
		};
		style.SetBorderWidthAll(1);
		_effectCells[i].AddThemeStyleboxOverride("panel", style);
	}

	/// <summary>Draw thick highlight lines at footprint-cell boundaries (every 4th sub-cell)
	/// so the user can see which sub-cells belong to which tile cell.</summary>
	private void OnEffectCellLinesDraw()
	{
		if (_effectSubCellSize <= 0 || _effectCellLines == null) return;

		float w = _effectFootprintW * ShapeDef.SubcellsPerAxis * _effectSubCellSize;
		float h = _effectFootprintH * ShapeDef.SubcellsPerAxis * _effectSubCellSize;
		Color lineColor = new(1f, 1f, 1f, 0.55f);
		const float thickness = 2f;

		// Include the outer frame plus every internal footprint-cell boundary.
		for (int cx = 0; cx <= _effectFootprintW; cx++)
		{
			float x = cx * ShapeDef.SubcellsPerAxis * _effectSubCellSize;
			_effectCellLines.DrawLine(new Vector2(x, 0), new Vector2(x, h), lineColor, thickness);
		}

		for (int cy = 0; cy <= _effectFootprintH; cy++)
		{
			float y = cy * ShapeDef.SubcellsPerAxis * _effectSubCellSize;
			_effectCellLines.DrawLine(new Vector2(0, y), new Vector2(w, y), lineColor, thickness);
		}
	}

	private void OnEffectDialogSave()
	{
		_effectDragging = false;
		if (_effectDialogDefId == null || !TileRegistry.TryGet(_effectDialogDefId, out var def)) return;

		// Pack the flat sub-cell bit array into per-footprint-cell 16-bit masks.
		int cellCount = def.FootprintW * def.FootprintH;
		var masks = new int[cellCount];
		for (int i = 0; i < _effectMaskBits.Length; i++)
		{
			if (!_effectMaskBits[i]) continue;
			int subCol = i % _effectGridCols;
			int subRow = i / _effectGridCols;
			int cellX = subCol / ShapeDef.SubcellsPerAxis;
			int cellY = subRow / ShapeDef.SubcellsPerAxis;
			int subX = subCol % ShapeDef.SubcellsPerAxis;
			int subY = subRow % ShapeDef.SubcellsPerAxis;
			int cellIdx = cellY * def.FootprintW + cellX;
			int bit = subY * ShapeDef.SubcellsPerAxis + subX;
			masks[cellIdx] |= 1 << bit;
		}

		TileEffectStore.SetMasks(_effectDialogDefId, masks);
		PersistEffectStore();
		AfterTileCollisionChanged();
	}

	/// <summary>The tile kind the effect-area painter is open on, or null (the checks).</summary>
	public string EffectPainterFor => _effectDialog != null && _effectDialog.Visible ? _effectDialogDefId : null;

	/// <summary>Closes the effect-area painter without saving (the checks: an open dialog takes the keys).</summary>
	/// <summary>A haunted vine's ⚙ (KingdomOfHorror.gdd §7.2): its settings, for the selected copies or
	/// the next placed. Built on first use.</summary>
	public ObstacleSettingsDialog ObstacleSettingsPanel { get; private set; }

	public void OpenObstacleSettings(ObjectKind kind)
	{
		if (kind == null) return;
		if (ObstacleSettingsPanel == null)
		{
			ObstacleSettingsPanel = new ObstacleSettingsDialog { Name = "ObstacleSettings" };
			AddChild(ObstacleSettingsPanel);
			ObstacleSettingsPanel.Build(_state);
		}
		ObstacleSettingsPanel.OpenFor(kind);
	}

	public void CloseObstacleSettings() => ObstacleSettingsPanel?.Hide();

	public void CloseEffectPainter()
	{
		_effectDragging = false;
		_effectDialog?.Hide();
	}

	/// <summary>Saves a tile kind's effect area as the painter's Save does, or clears it with null
	/// (the checks): every tile of the kind, and every copy of it placed as an object, reads it.</summary>
	public void SaveTileCollision(string defId, int[] masks)
	{
		if (masks == null) TileEffectStore.ClearOverride(defId);
		else TileEffectStore.SetMasks(defId, masks);
		PersistEffectStore();
		AfterTileCollisionChanged();
	}

	/// <summary>A tile kind's collision changed (its ⚙): every tile of the kind reads the store when
	/// it is built, and so — once their cached adapters are dropped — does every copy of it placed
	/// as an object (2026-12-04: "the collision configuration should be reflected to all the same
	/// blocks"; until then those copies kept the old shape until the editor was restarted).</summary>
	private void AfterTileCollisionChanged()
	{
		ObjectKindRegistry.InvalidateAdapters();
		_gridView.ForgetObjectLooks();
		_objectPalette?.Reload();
		_state.RaiseStateChanged(); // GridView redraws the effect-area overlay
	}

	private void OnEffectDialogCustomAction(StringName action)
	{
		_effectDragging = false;
		if (action.ToString() == "clear" && _effectDialogDefId != null)
		{
			TileEffectStore.ClearOverride(_effectDialogDefId);
			PersistEffectStore();
			AfterTileCollisionChanged();
		}
		_effectDialog.Hide();
	}

	private void PersistEffectStore()
	{
		try { TileEffectStore.Save(_effectStorePath); }
		catch (System.Exception e) { GD.PushError($"[MapEditor] could not save tile effects: {e.Message}"); }
	}

	// ---------------------------------------------------------------- playtest

	private void EnterPreview()
	{
		if (_previewActive) return;
		_previewActive = true;

		_topBarPanel.Visible = false;
		_leftRailPanel.Visible = false;
		_rightPanel.Visible = false;
		_statusBarPanel.Visible = false;
		_previewHint.Visible = false;
		_canvasBg.Visible = false;
		_gridView.Visible = false;

		_playtest = new MapPlaytestController();
		// MapCreation.gdd §6: the rule zones deal their clouds for this play — the preview's
		// roll when one is showing ("what you saw is what you play"), else a fresh one each time.
		string rulesSeed = _state.Preview != null && !string.IsNullOrEmpty(_previewScratchSeed) ? _previewScratchSeed : DetRandom.NewSeed();
		_playtest.Initialize(RuleResolver.ForPlay(_state.Document, new DetRandom(rulesSeed), out _));
		_playtest.ExitRequested += ExitPreview;
		AddChild(_playtest);
	}

	private void ExitPreview()
	{
		if (!_previewActive) return;
		_previewActive = false;

		if (_playtest != null)
		{
			_playtest.ExitRequested -= ExitPreview;
			_playtest.QueueFree();
			_playtest = null;
		}

		_topBarPanel.Visible = true;
		_leftRailPanel.Visible = true;
		_rightPanel.Visible = true;
		_statusBarPanel.Visible = true;
		LayoutPaletteDock();
		_previewHint.Visible = false;
		_canvasBg.Visible = true;
		_gridView.Visible = true;
	}

	// ---------------------------------------------------------------- actions

	private void DoSave()
	{
		// Orchestrator fix (F-MC4, review MINOR): MapJson.Save is pure Data-layer code and
		// lets IO exceptions propagate; the Editor layer catches and degrades (T10 §5 —
		// an IO failure must not crash the editor). MarkSaved only on success, so the
		// unsaved dot keeps telling the truth after a failed save.
		try
		{
			MapJson.Save(_state.Document, _state.SavePath);
			_state.Commands.MarkSaved();
		}
		catch (System.Exception e)
		{
			GD.PushError($"[MapEditor] save failed for '{_state.SavePath}': {e.Message}");
		}
	}

	private void OnBackPressed()
	{
		if (_state.Commands.IsDirty) _discardConfirmDialog.PopupCentered();
		else GetTree().ChangeSceneToFile("res://Scenes/MapCreation/MapBrowser.tscn");
	}

	private void SetTool(EditorState.EditorTool tool)
	{
		// The Move tool left the rail (2026-12-04): its key picks Objects, which moves objects;
		// tiles move by a drag that starts on the selection (OnCellPressed).
		_state.ActiveTool = tool == EditorState.EditorTool.Move ? EditorState.EditorTool.Objects : tool;
		_state.RaiseStateChanged();
	}

	/// <summary>GDD §6 — mints a fresh scratch seed via the one sanctioned non-deterministic
	/// mint (<see cref="DetRandom.NewSeed"/>, an editor-only affordance), resolves rule zones
	/// deterministically from THAT seed, and stores the result as view-only preview state
	/// (never a command, never dirties the save). Pressing again re-rolls; debug warnings
	/// only (GDD §6 "degrade gracefully ... GD.PushWarning in debug").</summary>
	private void OnPreviewGenPressed()
	{
		_previewScratchSeed = DetRandom.NewSeed();
		var rng = new DetRandom(_previewScratchSeed);
		var results = RuleResolver.Resolve(_state.Document, rng, out var warnings);

		if (OS.IsDebugBuild())
			foreach (var w in warnings) GD.PushWarning("[PreviewGen] " + w);

		_state.Preview = results;
		_state.RaiseStateChanged();
	}

	/// <summary>Item 4 — commits rule-tile generation as REAL, undoable tiles (Preview gen
	/// only shows a throwaway overlay). Reuses the visible preview's seed when one is showing
	/// so "what you saw is what you commit", else rolls a fresh one. Resolved spawns are
	/// grouped by layer and pushed as one <see cref="TileBatchCommand"/> per layer; any spawn
	/// overlapping tiles already on that layer is skipped defensively.</summary>
	private void OnGeneratePressed()
	{
		string seed = _state.Preview != null && !string.IsNullOrEmpty(_previewScratchSeed)
			? _previewScratchSeed
			: DetRandom.NewSeed();

		var rng = new DetRandom(seed);
		var results = RuleResolver.Resolve(_state.Document, rng, out var warnings);
		if (OS.IsDebugBuild())
			foreach (var w in warnings) GD.PushWarning("[Generate] " + w);

		var byLayer = new System.Collections.Generic.Dictionary<int, List<PlacedTile>>();
		var objectsByLayer = new System.Collections.Generic.Dictionary<int, List<ResolvedSpawn>>();
		foreach (var spawn in results)
		{
			if (spawn.LayerIndex < 0 || spawn.LayerIndex >= _state.Document.Layers.Count) continue;
			if (RuleResolver.IsObjectSpawn(spawn.DefId))
			{
				// v0.16.11: a zone may deal objects (the realm's clouds): they become objects.
				if (!objectsByLayer.TryGetValue(spawn.LayerIndex, out var spawns))
					objectsByLayer[spawn.LayerIndex] = spawns = new List<ResolvedSpawn>();
				spawns.Add(spawn);
				continue;
			}
			if (!TileRegistry.TryGet(spawn.DefId, out var def)) continue;

			var occ = _state.OccupancyOf(spawn.LayerIndex);
			bool blocked = false;
			for (int dy = 0; dy < def.FootprintH && !blocked; dy++)
				for (int dx = 0; dx < def.FootprintW && !blocked; dx++)
					if (occ.TileAt(spawn.X + dx, spawn.Y + dy) != null) blocked = true;
			if (blocked) continue;

			if (!byLayer.TryGetValue(spawn.LayerIndex, out var list))
				byLayer[spawn.LayerIndex] = list = new List<PlacedTile>();
			list.Add(new PlacedTile { DefId = spawn.DefId, X = spawn.X, Y = spawn.Y });
		}

		int total = 0;
		foreach (var kv in byLayer)
		{
			if (kv.Value.Count == 0) continue;
			_state.Commands.Push(new TileBatchCommand(_state, _state.Document.Layers[kv.Key], "Generate", kv.Value, null));
			total += kv.Value.Count;
		}
		foreach (var kv in objectsByLayer)
		{
			MapLayerData layer = _state.Document.Layers[kv.Key];
			var before = ObjectEditing.CloneAll(layer.Objects);
			var selection = new HashSet<string>(_state.ObjectSelection);
			var ids = new HashSet<string>();
			foreach (MapLayerData l in _state.Document.Layers)
				if (l?.Objects != null) foreach (PlacedObject o in l.Objects) if (o?.Id != null) ids.Add(o.Id);
			int added = 0;
			foreach (ResolvedSpawn spawn in kv.Value)
			{
				int n = 1;
				while (ids.Contains("c" + n)) n++;
				PlacedObject cloud = RuleResolver.ObjectFor(spawn, "c" + n);
				if (cloud == null) continue;
				ids.Add(cloud.Id);
				(layer.Objects ??= new List<PlacedObject>()).Add(cloud);
				added++;
			}
			if (added == 0) continue;
			_state.Commands.Push(new ObjectsCommand(_state, kv.Key, before, selection, "Generate"));
			total += added;
		}

		// The scratch preview is now committed (or nothing generated) — clear it either way.
		_state.Preview = null;
		_previewScratchSeed = null;
		if (total == 0) GD.PushWarning("[Generate] no rule zones produced any tiles (paint a rule tile first)");
		_state.RaiseStateChanged();
	}

	// ---------------------------------------------------------------- refresh

	private void RefreshAll()
	{
		OnViewChanged();
		OnCursorCellChanged(null);
		OnStateChanged();
		OnCommandsChanged();
	}

	private void OnCursorCellChanged(Vector2I? cell)
	{
		if (_state?.ActiveTool == EditorState.EditorTool.Objects && cell.HasValue)
		{
			// Objects are placed anywhere: the read-out is the cursor in metres.
			Vector2 m = _gridView.MouseWorld / MapGrid.PixelsPerCell;
			_cursorCellLabel.Text = $"x {m.X:0.00} m, y {m.Y:0.00} m";
			return;
		}
		_cursorCellLabel.Text = cell.HasValue ? $"Cell: {cell.Value.X}, {cell.Value.Y}" : "Cell: —";
	}

	private void OnViewChanged()
	{
		_zoomLabel.Text = $"{_gridView.Zoom * 100f:0}%";
	}

	private void OnStateChanged()
	{
		// MC4: a tool switch (rail click or keyboard shortcut) deactivates the
		// PREVIOUS tool so it clears its in-progress stroke/drag/lasso state.
		if (_state.ActiveTool != _lastActiveTool)
		{
			_tools?.Get(_lastActiveTool)?.OnDeactivated();
			_lastActiveTool = _state.ActiveTool;
			_movingSelection = false;
			// One library: it turns to the tile kinds for a terrain tool and back for Objects.
			_objectPalette?.FollowTool(_state.ActiveTool);
			LayoutPaletteDock();
			if (_state.ActiveTool != EditorState.EditorTool.Objects) _state.ObjectBrushKind = null;
		}

		_gridView.QueueRedraw();
		SyncRailHighlight();
		_gridToggleBtn.SetPressedNoSignal(_state.ShowGrid);
		_effectAreasToggleBtn.SetPressedNoSignal(_state.ShowEffectAreas);
		SyncMapRealm();
		_selectionCountLabel.Text = _state.ActiveTool == EditorState.EditorTool.Objects
			? $"Objects: {_state.ObjectSelection.Count} · snap {ObjectEditing.SnapNames[_state.ObjectSnapIndex]}"
			: $"Sel: {_state.Selection.Count}";

		// A nudge notice is shown by the state change that carries it, then gives way to
		// the plain readout on the next one (any click or key).
		if (_nudgeNoticeFresh) _nudgeNoticeFresh = false;
		else _nudgeNotice = null;
		_nudgeLabel.Text = _nudgeNotice ?? DescribeSelectionNudge();

		// GDD §5 — canvas color is editable in map properties (MC5's LayerPanel Canvas
		// row); re-read it every StateChanged rather than special-casing the one command
		// that can change it (cheap: one hex-parse + ColorRect write).
		_canvasBg.Color = ColorFromHex(_state.Document.Canvas?.Color, new Color(0.53f, 0.81f, 0.92f));

		// GDD §6 — the button carries the active scratch seed (beside the dice, and in its name);
		// it resets when Esc clears State.Preview (mapedit_deselect branch below) or before the first roll.
		bool previewing = _state.Preview != null && !string.IsNullOrEmpty(_previewScratchSeed);
		PreviewButton.Text = previewing ? _previewScratchSeed : "";
		HoverName.Rename(PreviewButton, previewing
			? $"Preview generation [{_previewScratchSeed}] — Esc clears"
			: "Preview generation — a scratch seed for the rule zones (Esc clears)");
	}

	private void OnCommandsChanged()
	{
		_unsavedDotLabel.Visible = _state.Commands.IsDirty;
	}

	// ---------------------------------------------------------------- tool routing (MC4)

	/// <summary>Routes a GridView press to either the paste-stamp (if paste mode is
	/// pending) or the currently active tool, looked up fresh by
	/// <see cref="EditorState.ActiveTool"/> so a tool switch mid-frame can't leave a
	/// stale reference. Raises <see cref="EditorState.StateChanged"/> exactly once
	/// afterward (tools themselves never raise it — see `ToolBase`'s class doc).</summary>
	private void OnCellPressed(Vector2I cell, InputEventMouseButton ev)
	{
		if (_pasteModeActive)
		{
			StampPaste(cell);
		}
		else if (SelectsTiles && !ev.ShiftPressed && !ev.AltPressed &&
				 _tools.Get(EditorState.EditorTool.Move) is MoveTool move && move.HitsSelection(cell))
		{
			// The old Move tool's gesture, from the select tools (2026-12-04): a press on the
			// selection drags it; anywhere else selects. One drag is one undo step.
			_movingSelection = true;
			move.OnPressed(cell, ev);
		}
		else
		{
			_tools.Get(_state.ActiveTool)?.OnPressed(cell, ev);
		}
		_state.RaiseStateChanged();
	}

	/// <summary>True while a drag that started on the tile selection is moving it.</summary>
	private bool _movingSelection;

	private bool SelectsTiles => _state.ActiveTool is EditorState.EditorTool.Marquee or EditorState.EditorTool.Lasso;

	/// <summary>The tool a canvas gesture goes to: the select tool, or the move of its selection.</summary>
	private ToolBase GestureTool => _movingSelection ? _tools.Get(EditorState.EditorTool.Move) : _tools.Get(_state.ActiveTool);

	private void OnCellDragged(Vector2I cell)
	{
		if (_pasteModeActive) return; // paste stamps on press only; nothing to drag
		GestureTool?.OnDragged(cell);
		_state.RaiseStateChanged();
	}

	private void OnCellReleased(Vector2I cell)
	{
		if (_pasteModeActive) return;
		GestureTool?.OnReleased(cell);
		_movingSelection = false;
		_state.RaiseStateChanged();
	}

	/// <summary>GridView's ghost hook: paste mode's stamp preview takes over from
	/// whatever the active tool would otherwise show (GDD §7.3 "paste ghost follows
	/// cursor").</summary>
	private GhostInfo GetActiveGhost()
	{
		if (_pasteModeActive) return BuildPasteGhost();
		return GestureTool?.GetGhost();
	}

	/// <summary>Q-MC3 overwrite semantics, same rule as Move: any existing tile whose
	/// footprint overlaps a dropped tile's footprint is removed as part of the SAME
	/// command. Per-entry skips (not a whole-paste abort, unlike Move): a clipboard
	/// entry that would land partly outside the grid, or whose def isn't legal on the
	/// current layer's role, is simply dropped from the stamp.</summary>
	private void StampPaste(Vector2I anchorCell)
	{
		_pasteModeActive = false; // exits paste mode regardless of outcome (GDD §7.3)

		var layer = _state.CurrentLayer;
		if (layer == null || _state.Clipboard.Count == 0) return;

		var occ = _state.OccupancyOf(_state.CurrentLayerIndex);
		var toAdd = new List<PlacedTile>();
		var toRemoveSet = new HashSet<PlacedTile>();

		foreach (var (template, dx, dy) in _state.Clipboard)
		{
			if (!TileRegistry.TryGet(template.DefId, out var def)) continue;
			if ((def.AllowedRoles & ToolBase.RoleMaskOf(layer.Role)) == 0) continue;

			int x = anchorCell.X + dx, y = anchorCell.Y + dy;
			int fw = def.FootprintW, fh = def.FootprintH;
			// "Inside the grid" counts the tile's sub-cell nudge (GDD §2.3), like a Move.
			if (!TilePlacement.FitsGrid(x, y, TilePlacement.NudgeX(template, def), TilePlacement.NudgeY(template, def),
					fw, fh, layer.GridW, layer.GridH)) continue;

			for (int cy = 0; cy < fh; cy++)
				for (int cx = 0; cx < fw; cx++)
				{
					var existing = occ.TileAt(x + cx, y + cy);
					if (existing != null) toRemoveSet.Add(existing);
				}

			toAdd.Add(TilePlacement.CopyAt(template, x, y));
		}

		if (toAdd.Count > 0)
			_state.Commands.Push(new TileBatchCommand(_state, layer, "Paste", toAdd, new List<PlacedTile>(toRemoveSet)));
	}

	private GhostInfo BuildPasteGhost()
	{
		var layer = _state.CurrentLayer;
		var cursor = _gridView.HoverCell;
		if (layer == null || !cursor.HasValue || _state.Clipboard.Count == 0) return null;

		var cells = new List<(Vector2I, int, int, string, int, int)>();
		bool valid = true;

		foreach (var (template, dx, dy) in _state.Clipboard)
		{
			int fw = 1, fh = 1;
			bool legal = TileRegistry.TryGet(template.DefId, out var def);
			if (legal)
			{
				fw = def.FootprintW;
				fh = def.FootprintH;
				legal = (def.AllowedRoles & ToolBase.RoleMaskOf(layer.Role)) != 0;
			}

			int x = cursor.Value.X + dx, y = cursor.Value.Y + dy;
			int subX = TilePlacement.NudgeX(template, def), subY = TilePlacement.NudgeY(template, def);
			if (!legal || !TilePlacement.FitsGrid(x, y, subX, subY, fw, fh, layer.GridW, layer.GridH)) valid = false;

			cells.Add((new Vector2I(x, y), fw, fh, template.DefId, subX, subY));
		}

		return new GhostInfo { Valid = valid, Cells = cells };
	}

	// ---------------------------------------------------------------- selection shortcuts (MC4)

	/// <summary>Clipboard = a detached copy of each selected tile plus its (Dx, Dy) cell
	/// offset from the selection's min-(y,x) anchor tile (GDD §7.3; same sort order as the
	/// §6 zone-resolution "sorted by anchor y, then x" convention). The copy carries the
	/// tile's flip and sub-cell nudge, so a pasted arrangement looks like its source.</summary>
	private void CopySelectionInternal()
	{
		_state.Clipboard.Clear();
		if (_state.Selection.Count == 0) return;

		PlacedTile anchor = null;
		foreach (var t in _state.Selection)
			if (anchor == null || t.Y < anchor.Y || (t.Y == anchor.Y && t.X < anchor.X)) anchor = t;

		foreach (var t in _state.Selection)
			_state.Clipboard.Add((TilePlacement.CopyAt(t, t.X, t.Y), t.X - anchor.X, t.Y - anchor.Y));
	}

	// ---------------------------------------------------------------- sub-cell nudge (GDD §2.3)

	/// <summary>One Alt+arrow press: slide every nudgeable selected tile a quarter cell.
	/// <see cref="TileNudge"/> decides whether the step is possible; a good one becomes a
	/// single undoable <see cref="NudgeCommand"/>, a refused one changes nothing and says why
	/// in the status bar. Ignored while a mouse stroke is in progress — a Move drag holds
	/// each tile's starting cell, and a carry underneath it would move that cell.</summary>
	private void NudgeSelection(int stepX, int stepY)
	{
		var layer = _state.CurrentLayer;
		if (layer == null || Input.IsMouseButtonPressed(MouseButton.Left)) return;

		NudgePlan plan = TileNudge.Plan(layer, _state.Selection, stepX, stepY,
			id => TileRegistry.TryGet(id, out var def) ? def : null);

		if (plan.Ok)
		{
			_state.Commands.Push(new NudgeCommand(_state, plan.Moves));
			_nudgeNotice = plan.Held > 0
				? $"{DescribeSelectionNudge()}  ·  {plan.Held} terrain tile{(plan.Held == 1 ? "" : "s")} stayed on the grid"
				: null;
		}
		else
		{
			_nudgeNotice = "Nudge: " + plan.Blocker;
		}

		_nudgeNoticeFresh = _nudgeNotice != null;
		_state.RaiseStateChanged();
	}

	/// <summary>The status-bar readout for the current selection's nudge: the offset when
	/// every nudgeable selected tile shares one, "mixed" when they differ, and a hint when
	/// nothing in the selection can be nudged.</summary>
	private string DescribeSelectionNudge()
	{
		if (_state.Selection.Count == 0) return "";

		bool any = false, mixed = false;
		int subX = 0, subY = 0;
		foreach (var tile in _state.Selection)
		{
			TileRegistry.TryGet(tile.DefId, out var def);
			if (TilePlacement.IsGridLocked(def)) continue;

			int x = TilePlacement.NudgeX(tile, def), y = TilePlacement.NudgeY(tile, def);
			if (!any) { subX = x; subY = y; any = true; }
			else if (x != subX || y != subY) mixed = true;
		}

		if (!any) return "Nudge: terrain stays on the grid";
		if (mixed) return "Nudge: mixed  (Alt+arrows)";
		if (subX == 0 && subY == 0) return "Nudge: none  (Alt+arrows = ¼ cell)";

		float metersPerStep = MapGrid.MetersPerCell / TilePlacement.SubcellsPerCell;
		return $"Nudge: x {QuarterCells(subX)}, y {QuarterCells(subY)} cell  " +
			$"({Signed(subX * metersPerStep)} m, {Signed(subY * metersPerStep)} m)";
	}

	/// <summary>−3..3 quarter cells as a signed fraction: "+¼", "−½", "0".</summary>
	private static string QuarterCells(int quarters)
	{
		if (quarters == 0) return "0";
		string fraction = System.Math.Abs(quarters) switch { 1 => "¼", 2 => "½", 3 => "¾", _ => $"{System.Math.Abs(quarters)}/4" };
		return (quarters > 0 ? "+" : "−") + fraction;
	}

	private static string Signed(float value) =>
		value == 0f ? "0" : (value > 0f ? "+" : "−") + System.Math.Abs(value).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

	private void FlipSelectionHorizontal()
	{
		if (_state.Selection.Count == 0) return;
		_state.Commands.Push(new FlipTilesCommand(_state.Selection));
		_state.RaiseStateChanged();
	}

	/// <summary>Deletes every selected tile as one command; Selection is cleared
	/// (an Undo restores the tiles to the layer but does not re-select them — the
	/// simplest default; see final report).</summary>
	private void DeleteSelectionInternal()
	{
		var layer = _state.CurrentLayer;
		if (layer == null || _state.Selection.Count == 0) return;
		var toRemove = new List<PlacedTile>(_state.Selection);
		_state.Commands.Push(new TileBatchCommand(_state, layer, "Delete", null, toRemove));
		_state.Selection.Clear();
	}

	private void SyncRailHighlight()
	{
		foreach (RailGroup g in _railGroups)
		{
			bool mine = System.Array.IndexOf(g.Tools, _state.ActiveTool) >= 0;
			// A shortcut can pick a group's other tool: the icon follows.
			if (mine && g.Current != _state.ActiveTool)
			{
				g.Current = _state.ActiveTool;
				(string icon, string name) = ToolLook(g.Current);
				g.Btn.Icon = EditorIcons.Get(icon);
				HoverName.Rename(g.Btn, name);
			}
			g.Btn.SetPressedNoSignal(mine);
		}
	}

	// ---------------------------------------------------------------- shortcuts

	/// <summary>GDD §7.3. Runs from `_UnhandledKeyInput` so a focused LineEdit/dialog
	/// eats keys first. No `_Process` loop anywhere in this class — everything here is
	/// event-driven. `mapedit_redo` is checked BEFORE `mapedit_undo`: Ctrl+Shift+Z also
	/// satisfies the Ctrl+Z action match (Godot's default non-exact modifier match), so
	/// redo must win the tie or Shift+Ctrl+Z would silently undo instead.</summary>
	public override void _UnhandledKeyInput(InputEvent @event)
	{
		// While the isolated playtest owns the screen, suppress every editor shortcut so
		// nothing paints/undoes behind Pomegraknight's runtime session.
		if (_previewActive) return;
		// The collider studio, while open, owns the keys (it handles its own first).
		foreach (Node child in GetChildren()) if (child is ColliderStudio) return;

		if (@event.IsActionPressed("mapedit_save")) { DoSave(); Accept(); return; }
		if (HandleObjectKeys(@event)) { Accept(); return; }

		if (@event.IsActionPressed("mapedit_grid"))
		{
			_state.ShowGrid = !_state.ShowGrid;
			_state.RaiseStateChanged();
			Accept();
			return;
		}

		if (@event.IsActionPressed("mapedit_redo"))
		{
			_state.Commands.Redo();
			_state.InvalidateOccupancy();
			_state.RaiseStateChanged();
			Accept();
			return;
		}
		if (@event.IsActionPressed("mapedit_undo"))
		{
			_state.Commands.Undo();
			_state.InvalidateOccupancy();
			_state.RaiseStateChanged();
			Accept();
			return;
		}

		if (@event.IsActionPressed("mapedit_layer_up"))
		{
			_state.CurrentLayerIndex -= 1;
			_state.RaiseStateChanged();
			Accept();
			return;
		}
		if (@event.IsActionPressed("mapedit_layer_down"))
		{
			_state.CurrentLayerIndex += 1;
			_state.RaiseStateChanged();
			Accept();
			return;
		}

		if (@event.IsActionPressed("mapedit_zoom_in")) { _gridView.ZoomStep(1); Accept(); return; }
		if (@event.IsActionPressed("mapedit_zoom_out")) { _gridView.ZoomStep(-1); Accept(); return; }
		if (@event.IsActionPressed("mapedit_zoom_reset")) { _gridView.ZoomReset(); Accept(); return; }

		if (@event.IsActionPressed("mapedit_select_all"))
		{
			_state.Selection.Clear();
			var layer = _state.CurrentLayer;
			if (layer?.Tiles != null) foreach (var t in layer.Tiles) _state.Selection.Add(t);
			_state.RaiseStateChanged();
			Accept();
			return;
		}

		// GDD §6: Esc clears the generation preview FIRST if one is showing; MC4 adds
		// paste-mode cancel (highest priority — it's the most "modal" of the three)
		// and, failing both, clears Selection + cancels any in-progress tool drag.
		if (@event.IsActionPressed("mapedit_deselect"))
		{
			if (_pasteModeActive)
			{
				_pasteModeActive = false;
			}
			else if (_state.Preview != null)
			{
				_state.Preview = null;
			}
			else
			{
				_state.Selection.Clear();
				_tools.Get(_state.ActiveTool)?.OnDeactivated();
			}
			_state.RaiseStateChanged();
			Accept();
			return;
		}

		if (@event.IsActionPressed("mapedit_delete"))
		{
			DeleteSelectionInternal();
			_state.RaiseStateChanged();
			Accept();
			return;
		}

		if (@event.IsActionPressed("mapedit_cut"))
		{
			CopySelectionInternal();
			DeleteSelectionInternal();
			_state.RaiseStateChanged();
			Accept();
			return;
		}

		if (@event.IsActionPressed("mapedit_copy"))
		{
			CopySelectionInternal();
			_state.RaiseStateChanged();
			Accept();
			return;
		}

		if (@event.IsActionPressed("mapedit_paste"))
		{
			// Empty clipboard: no-op (paste mode never engages).
			_pasteModeActive = _state.Clipboard.Count > 0;
			_state.RaiseStateChanged();
			Accept();
			return;
		}

		if (@event.IsActionPressed("mapedit_flip_horizontal"))
		{
			FlipSelectionHorizontal();
			Accept();
			return;
		}

		// GDD §2.3/§7.3 — Alt+arrows nudge the selection a quarter cell. Kept in the
		// modifier-combo block, ahead of the bare-key tool shortcuts (KNOWLEDGE v0.6.7), and
		// matched EXACTLY: no bare-arrow editor action exists today, but an exact match means
		// a future one (or Shift+Alt+arrow) cannot be shadowed by these, whatever the order.
		// No echo: one press is one quarter cell and one undo step.
		if (@event.IsActionPressed("mapedit_nudge_left", false, true)) { NudgeSelection(-1, 0); Accept(); return; }
		if (@event.IsActionPressed("mapedit_nudge_right", false, true)) { NudgeSelection(1, 0); Accept(); return; }
		if (@event.IsActionPressed("mapedit_nudge_up", false, true)) { NudgeSelection(0, -1); Accept(); return; }
		if (@event.IsActionPressed("mapedit_nudge_down", false, true)) { NudgeSelection(0, 1); Accept(); return; }

		// Orchestrator fix (F-MC2, review BLOCKER): the bare-key tool shortcuts MUST be
		// checked AFTER every modifier-combo action above. IsActionPressed defaults to
		// non-exact modifier matching, so Ctrl+V also satisfies the bare-V
		// `mapedit_tool_move` action — checked first, it swallowed the event and
		// `mapedit_paste` could never fire. Same tie-break family as the
		// redo-before-undo ordering documented at the top of this method.
		if (@event.IsActionPressed("mapedit_tool_paint")) { SetTool(EditorState.EditorTool.Paint); Accept(); return; }
		if (@event.IsActionPressed("mapedit_tool_erase")) { SetTool(EditorState.EditorTool.Erase); Accept(); return; }
		if (@event.IsActionPressed("mapedit_tool_rect")) { SetTool(EditorState.EditorTool.Rect); Accept(); return; }
		if (@event.IsActionPressed("mapedit_tool_marquee")) { SetTool(EditorState.EditorTool.Marquee); Accept(); return; }
		if (@event.IsActionPressed("mapedit_tool_lasso")) { SetTool(EditorState.EditorTool.Lasso); Accept(); return; }
		if (@event.IsActionPressed("mapedit_tool_move")) { SetTool(EditorState.EditorTool.Move); Accept(); return; }
		if (@event.IsActionPressed("mapedit_tool_eyedropper")) { SetTool(EditorState.EditorTool.Eyedropper); Accept(); return; }
		if (@event.IsActionPressed("mapedit_tool_bucket")) { SetTool(EditorState.EditorTool.Bucket); Accept(); return; }
	}

	private void Accept() => GetViewport().SetInputAsHandled();

	/// <summary>MapObjects.gdd §11 — the collider studio over the editor for one kind. When it
	/// saved, the canvas and the palette read the kind again.</summary>
	public ColliderStudio OpenColliderStudio(ObjectKind kind)
	{
		ColliderStudio studio = ColliderStudio.Open(this, kind);
		studio.Closed += saved =>
		{
			if (!saved) return;
			_gridView.ForgetObjectLooks();
			_objectPalette?.Reload();
			_state.RaiseStateChanged();
		};
		return studio;
	}

	/// <summary>MapObjects.gdd §10 — the Objects mode's keys, checked before the tile shortcuts
	/// (F is Bucket elsewhere, arrows nudge 1 px here). O enters the mode from any tool.</summary>
	private bool HandleObjectKeys(InputEvent @event)
	{
		if (@event is not InputEventKey { Pressed: true } key) return false;
		bool command = key.CtrlPressed || key.MetaPressed;
		if (key.Keycode == Key.O && !command && !key.AltPressed)
		{
			SetTool(EditorState.EditorTool.Objects);
			return true;
		}
		if (_state.ActiveTool != EditorState.EditorTool.Objects) return false;

		float step = key.ShiftPressed ? MapGrid.PixelsPerCell / 4f : 1f;
		switch (key.Keycode)
		{
			case Key.Left when !command: ObjectActions.Nudge(_state, -step, 0f); return true;
			case Key.Right when !command: ObjectActions.Nudge(_state, step, 0f); return true;
			case Key.Up when !command: ObjectActions.Nudge(_state, 0f, -step); return true;
			case Key.Down when !command: ObjectActions.Nudge(_state, 0f, step); return true;
			case Key.F when !command: ObjectActions.Flip(_state); return true;
			case Key.D when command: ObjectActions.Duplicate(_state); return true;
			case Key.A when command: ObjectActions.SelectAll(_state); return true;
			case Key.Delete:
			case Key.Backspace: ObjectActions.Delete(_state); return true;
			case Key.Bracketright:
			case Key.Pageup: ObjectActions.Reorder(_state, 1); return true;
			case Key.Bracketleft:
			case Key.Pagedown: ObjectActions.Reorder(_state, -1); return true;
			case Key.Tab:
			{
				var tool = (ObjectTool)_tools.Get(EditorState.EditorTool.Objects);
				List<PlacedObject> sel = _state.SelectedObjects();
				PlacedObject next = tool.PickTopmost(_state.CurrentLayer, _gridView.MouseWorld, sel.Count == 1 ? sel[0] : null);
				if (next != null) { _state.ObjectSelection.Clear(); _state.ObjectSelection.Add(next.Id); }
				_state.RaiseStateChanged();
				return true;
			}
			case Key.Escape:
				if (_state.ObjectBrushKind != null) _state.ObjectBrushKind = null;
				else _state.ObjectSelection.Clear();
				_state.RaiseStateChanged();
				return true;
		}
		return false;
	}

	/// <summary>Hex string to Color, with a caller-supplied fallback for bad/missing
	/// strings (GDD §5 canvas default is skyblue, not magenta, unlike tile colors).</summary>
	private static Color ColorFromHex(string hex, Color fallback)
	{
		if (string.IsNullOrEmpty(hex)) return fallback;
		try { return new Color(hex); }
		catch { return fallback; }
	}
}
