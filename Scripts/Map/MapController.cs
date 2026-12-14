using System.Collections.Generic;
using Godot;
using Fableland.Map;
using Fableland.Run;
using Fableland.Debug;
using Fableland.UI;

/// <summary>
/// Root of the Map scene — the <b>Exploration-mode view + input layer</b> (v0.5.0). All run
/// state (day, stamina, visited/completed nodes, VOID latch, the graph) is OWNED BY
/// <see cref="RunState"/>; this class reads it, draws it, and turns clicks into moves. It keeps
/// thin local caches (_graph/_current/_visited/_revealed), rebuilt from RunState on scene load.
///
/// Movement (NODES §1.3/§7.1): moving between visited nodes costs 1 stamina/edge; entering an
/// unvisited node — or re-entering an unconquered combat node, a shelter, or an unresolved "?" —
/// hands off to <see cref="RunState.BeginAdventure"/> (which swaps to the Adventure scene). The
/// day ends only via the "Finish the Day" button → <see cref="RunState.EndDay"/> (no longer on
/// node arrival). Paths cannot pass through unvisited nodes or unconquered combat nodes.
///
/// Mist (fog of war): when on, you only see worlds you've entered — plus the bridge edges out of
/// them and any function node sitting on a bridge. Unentered worlds and the VOID stay dark.
///
/// Prototype/debug harness — see Docs/MapGDD.md / Docs/NODES.gdd.
/// </summary>
public partial class MapController : Node2D
{
    private const int MaxStamina = RunState.MaxStamina;
    private const float NodeRadius = 11f;
    private const float ClickRadius = 18f;
    private static readonly Color Gold = new(0.91f, 0.76f, 0.42f);
    private static readonly Color VisitedGrey = new(0.42f, 0.42f, 0.47f);

    private MapGraph _graph;
    private MapNode _current;

    // Day / stamina / void latch are OWNED BY RunState now (one-owner rule). These read-only
    // aliases keep the view code (and the atlas partial) reading them unchanged, and stay
    // null-tolerant so the map is still launchable straight from F5 before the run inits.
    private int _day => RunState.Instance?.Day ?? 1;
    private int _stamina => RunState.Instance?.Stamina ?? MaxStamina;
    private bool _inVoid => RunState.Instance?.InVoid ?? false;

    // Local view caches, rebuilt from RunState on scene load (SyncFromRunState). MapController is
    // the only writer of visited/current DURING exploration, always writing through to RunState.
    private readonly HashSet<MapNode> _visited = new();
    private readonly HashSet<string> _revealed = new();  // regions entered: world abbrs and "XX"
    private bool _mist = true;   // MapGDD §8a: always on in the real game (audit v0.11.1 Part 4 #15)

    private Vector2 _tokenPos;   // smoothed visual position of the player token
    private float _time;         // for flicker + token lerp
    private Font _font;

    // Rendered atlas view (v0.3.2) + view modes (v0.3.3). Instead of a Camera2D we project
    // world→screen ourselves (see Project): this lets the map rotate + tilt like a board on a
    // table while node markers/labels stay upright. Three modes:
    //   Flat       — top-down, free pan/zoom (the "current vision", a).
    //   BossUp     — tilted; the map spins so the VOID (final boss) is always UP, player at
    //                the bottom, so you're always heading toward the finale (b).
    //   HeadingUp  — tilted; after each move the map spins so the step you just took points UP (c).
    private bool _rendered = true;                 // with the pages off: the atlas, or the schematic
    private MapRenderModel.RenderedMap _render;

    public enum ViewMode { Flat, BossUp, HeadingUp }
    private ViewMode _mode = ViewMode.Flat;
    private float _zoom = 1f;
    private Vector2 _pan;              // screen-space map offset from left-drag panning
    private bool _leftPointerDown;
    private bool _leftPanning;
    private bool _rightRotating;
    private bool _playerRotationPivot;
    private Vector2 _leftPressPos;
    private float _manualRotation;
    private float _rot, _rotTarget;    // view rotation (radians), smoothed toward the target
    private float _tilt = 1f;          // vertical foreshorten — the "tilted book on a table" look
    private Vector2 _lastMoveDir = new(0, -1);
    private Vector2 _anchor;           // screen point the focus is pinned to (recomputed each _Draw)
    private const float TiltFactor = 0.62f;   // how far the map leans back in the tilted modes
    private static readonly Vector2 ZoomLimit = new(0.2f, 4f);
    private const float DragThresholdPx = 7f;

    // UI
    private LineEdit _seedEdit;
    private Label _infoLabel;
    private Button _mistButton;
    private Button _renderButton;
    private Button _viewModeButton;
    private Button _realityButton;
    private Button _featherButton;   // Pixolotl's Feather: turn back today (ITEMS.gdd §7.8)
    private Button _fieldsButton;
    private bool _showCityFields;

    // Debug day editor — visible only when DebugManager.Enabled is true.
    private Control _dayEditor;
    private LineEdit _dayEdit;
    private bool _debugWasOn;
    private int _lastDayShown = -1;

    // Day-end summary toast (T30 §5 residual, v0.5.0): shown once on scene load if RunState left a
    // LastDayEndSummary, auto-hides after ToastDuration or on the next click (whichever first).
    private Label _toastLabel;
    private float _toastTimer;
    private const float ToastDuration = 5f;

    // The run's hearts (NODES §2.2, 2026-12-14), top right under the version: the fight HUD's row.
    private LivesHearts _hearts;
    private const float HeartsTop = 28f, HeartsRight = 8f;

    /// <summary>The run's hearts as the map shows them (read-only, for checks): full, and in all.</summary>
    public int HeartsShownFull => _hearts?.Remaining ?? 0;
    public int HeartsShownInAll => _hearts?.Max ?? 0;
    public bool HeartsVisible => _hearts?.Visible == true;
    /// <summary>What the map's toast says while it shows ("" otherwise): read-only, for checks.</summary>
    public string ToastText => _toastLabel != null && _toastLabel.Visible ? _toastLabel.Text : "";

    public override void _Ready()
    {
        _seedEdit = GetNode<LineEdit>("UI/SeedEdit");
        _infoLabel = GetNode<Label>("UI/InfoLabel");
        _font = _infoLabel.GetThemeDefaultFont();
        _mistButton = GetNode<Button>("UI/MistButton");
        _renderButton = GetNode<Button>("UI/RenderButton");
        GetNode<Button>("UI/DiceButton").Pressed += OnDice;
        GetNode<Button>("UI/FinishDayButton").Pressed += OnFinishDay;
        _mistButton.Pressed += OnToggleMist;
        _mistButton.Text = _mist ? "Mist: on" : "Mist: off";
        _renderButton.Pressed += OnToggleRender;
        SettingsStore.EnsureLoaded();
        _seedEdit.TextSubmitted += OnSeedSubmitted;
        GetNode<Label>("UI/VersionLabel").Text = "v" + GameVersion.Current;

        _viewModeButton = GetNode<Button>("UI/ViewModeButton");
        _viewModeButton.Pressed += OnCycleViewMode;
        _realityButton = GetNode<Button>("UI/RealityButton");
        _realityButton.Pressed += OnTwistedReality;
        // Built here, not in Map.tscn: it shows only while a team member holds the Feather,
        // just right of the Bridge of Eidolon button.
        _featherButton = new Button
        {
            Name = "FeatherButton",
            Text = "Pixolotl's Feather: rewind today",
            Position = _realityButton.Position + new Vector2(_realityButton.Size.X + 8f, 0f),
            Size = new Vector2(250f, _realityButton.Size.Y),
            Visible = false,
        };
        _realityButton.GetParent().AddChild(_featherButton);
        _featherButton.Pressed += OnFeatherRewind;
        _fieldsButton = GetNode<Button>("UI/FieldsButton");
        _fieldsButton.Pressed += OnToggleCityFields;
        SetPagesView(OpensOnPages);   // the torn pages (MapControllerPages.cs), built at the first draw
        _renderButton.Text = RenderButtonText();
        UpdateViewModeButton();

        // The seed box, dice, mist, render, view and fields toggles are tools for whoever builds
        // the game: an exported release hides them; the editor's debug build keeps them
        // (audit v0.11.1 #4 — "Dice" started a new run over the current one with no question).
        if (!OS.IsDebugBuild())
            foreach (string tool in new[] { "UI/SeedEdit", "UI/DiceButton", "UI/MistButton", "UI/RenderButton", "UI/ViewModeButton", "UI/FieldsButton" })
                if (GetNodeOrNull<Control>(tool) is { } control) control.Visible = false;

        // Debug day editor — hidden unless debug is on.
        _dayEditor = GetNode<Control>("UI/DayEditor");
        _dayEdit = GetNode<LineEdit>("UI/DayEditor/DayEdit");
        GetNode<Button>("UI/DayEditor/Minus5").Pressed += () => AdjustDay(-5);
        GetNode<Button>("UI/DayEditor/Minus1").Pressed += () => AdjustDay(-1);
        GetNode<Button>("UI/DayEditor/Plus1").Pressed += () => AdjustDay(1);
        GetNode<Button>("UI/DayEditor/Plus5").Pressed += () => AdjustDay(5);
        _dayEdit.TextSubmitted += OnDayTextSubmitted;

        _toastLabel = GetNode<Label>("UI/ToastLabel");
        _toastLabel.Visible = false;
        BuildLandingBanner();
        _hearts = new LivesHearts { Name = "Hearts", Visible = false };
        GetNode<CanvasLayer>("UI").AddChild(_hearts);

        // Null-tolerant boot: if no run is in progress (e.g. F5 straight into Map.tscn), start one
        // so the map stays directly launchable. Otherwise adopt the run RunState already holds.
        var rs = RunState.Instance;
        if (rs == null || rs.Graph == null) rs?.NewRun(DetRandom.NewSeed());
        SyncFromRunState();
        FitZoom();
        ShowLanding();   // a new run's ship is at sea: the map asks where to land (MapControllerLanding.cs)
        _seedEdit.Text = rs?.Seed ?? "";
        UpdateInfo();
        ShowDayEndToastIfAny();
        ShowHeartNoteIfAny();
        QueueRedraw();

        // flow/map.enter: the overworld is up. Variant = the day, tag = the world the token
        // stands in ("VOID" once inside it), position = the token on the map.
        UiCues.Attach(this);
        CueBus.EmitAt(CueOwners.Flow, "map.enter", _current?.Pos ?? Vector2.Zero, variant: rs?.Day ?? 0,
            tag: rs != null && rs.InVoid ? "VOID" : _current?.Zone ?? "");
    }

    /// <summary>A node kind as a cue tag: lower-case, constant strings.</summary>
    private static string KindTag(NodeKind kind) => kind switch
    {
        NodeKind.Combat => "combat",
        NodeKind.Boss => "boss",
        NodeKind.TransportHub => "hub",
        NodeKind.Shelter => "shelter",
        NodeKind.Event => "event",
        NodeKind.River => "river",
        _ => "",
    };

    /// <summary>
    /// Show RunState.LastDayEndSummary as a transient toast, once (cleared immediately so a
    /// re-sync — e.g. Restart — doesn't repeat it). Null-tolerant: no run / no summary = no-op.
    /// </summary>
    private void ShowDayEndToastIfAny()
    {
        var rs = RunState.Instance;
        string msg = rs?.LastDayEndSummary;
        if (string.IsNullOrEmpty(msg)) return;
        _toastLabel.Text = msg;
        _toastLabel.Visible = true;
        _toastTimer = ToastDuration;
        rs.LastDayEndSummary = ""; // shows once
    }

    /// <summary>After a fall the run lived through on a heart (NODES §2.2): what happened, once, on the toast —
    /// a heart lost, how many are left, and where the player woke.</summary>
    private void ShowHeartNoteIfAny()
    {
        var rs = RunState.Instance;
        string note = rs?.LastHeartNote;
        if (string.IsNullOrEmpty(note)) return;
        _toastLabel.Text = _toastLabel.Visible && _toastLabel.Text.Length > 0 ? note + "\n" + _toastLabel.Text : note;
        _toastLabel.Visible = true;
        _toastTimer = ToastDuration * 1.5f;
        rs.LastHeartNote = "";   // shows once
    }

    /// <summary>The run's hearts, top right under the version: the fight HUD's row (a full heart for each left, an
    /// empty one for each lost). Shown in every run on the overworld.</summary>
    private void UpdateHearts()
    {
        if (_hearts == null) return;
        var rs = RunState.Instance;
        _hearts.Visible = rs?.Graph != null && !rs.IsSandbox;
        if (!_hearts.Visible) return;
        _hearts.SetLives(rs.Hearts, rs.HeartsShown);
        float width = GetViewport().GetVisibleRect().Size.X;
        _hearts.Position = new Vector2(width - HeartsRight - _hearts.Size.X, HeartsTop);
    }

    /// <summary>Rebuild the local view caches (_graph, _current, _visited, _revealed) from RunState.</summary>
    private void SyncFromRunState()
    {
        var rs = RunState.Instance;
        if (rs?.Graph == null) return;
        _graph = rs.Graph;
        _render = MapRenderModel.Build(_graph);
        _current = rs.FindNode(rs.CurrentNodeId) ?? _graph.Ship ?? _graph.StartNode;
        _tokenPos = _current.Pos;

        _visited.Clear();
        foreach (var n in _graph.Nodes)
            if (rs.VisitedNodeIds.Contains(n.Id)) _visited.Add(n);

        _revealed.Clear();
        foreach (var n in _visited) AddRevealed(n);
    }

    /// <summary>Zoom so the whole map fits the viewport (Flat mode default) — with room past the coast
    /// for the ship moored off it, in a run that has one.</summary>
    private void FitZoom()
    {
        var vp = GetViewport().GetVisibleRect().Size;
        float beyondCoast = _graph?.Ship != null ? 46f + Fableland.Data.MapGenTable.ShipMooringOffset + 22f : 60f;
        float worldSpan = 2f * (MapGenerator.RimRadius + beyondCoast);
        _zoom = Mathf.Clamp(Mathf.Min(vp.X / worldSpan, vp.Y / worldSpan), ZoomLimit.X, ZoomLimit.Y);
    }

    private void OnCycleViewMode()
    {
        _mode = (ViewMode)(((int)_mode + 1) % 3);
        _pan = Vector2.Zero;
        _playerRotationPivot = false;
        _manualRotation = 0f;
        UpdateViewModeButton();
        QueueRedraw();
    }

    private void UpdateViewModeButton() => _viewModeButton.Text = _mode switch
    {
        ViewMode.Flat => "Cam: flat",
        ViewMode.BossUp => "Cam: boss-up",
        _ => "Cam: heading-up",
    };

    // ---- view projection -------------------------------------------------------
    /// <summary>World point the view is pinned on. A manual right-drag explicitly promotes the
    /// player token to the centre pivot, independent of the selected presentation mode.</summary>
    private Vector2 Focus() => _playerRotationPivot || _mode != ViewMode.Flat ? _tokenPos : MapGenerator.Center;

    /// <summary>World → screen: rotate so the heading points up, foreshorten (tilt), zoom, pin the focus.</summary>
    private Vector2 Project(Vector2 world)
    {
        var v = (world - Focus()).Rotated(-_rot) * _zoom;
        v.Y *= _tilt;
        return _anchor + _pan + v;
    }

    private float Scaled(float s) => s * _zoom;

    /// <summary>Font size that scales with zoom (so labels grow/shrink with the map), min 7px.</summary>
    private int FontSize(int s) => Mathf.Max(7, Mathf.RoundToInt(s * _zoom));

    /// <summary>Screen point the focus is pinned to. Manual rotation always centres the player
    /// so the map turns around the current position exactly as the map-control contract requires.</summary>
    private Vector2 ComputeAnchor()
    {
        var vp = GetViewport().GetVisibleRect().Size;
        return _playerRotationPivot || _mode == ViewMode.Flat ? vp / 2f : new Vector2(vp.X / 2f, vp.Y * 0.72f);
    }

    /// <summary>Desired view rotation so the heading (toward-boss, or last step) points straight up.</summary>
    private float RotTarget()
    {
        if (_mode == ViewMode.Flat) return _manualRotation;
        var h = _mode == ViewMode.BossUp ? MapGenerator.Center - _tokenPos : _lastMoveDir;
        if (h.LengthSquared() < 1e-4f) h = MapGenerator.Center - _tokenPos;
        return (h.LengthSquared() < 1e-4f ? _rotTarget : h.Angle() + Mathf.Pi / 2f) + _manualRotation;
    }

    private void OnToggleRender()
    {
        // pages → atlas → schematic → pages. The game opens on the torn pages
        // (MapControllerPages.cs, v0.13.1); the other two are tools for whoever builds the game.
        if (_pages) { SetPagesView(false); _rendered = true; }
        else if (_rendered) _rendered = false;
        else SetPagesView(true);
        _renderButton.Text = RenderButtonText();
        QueueRedraw();
    }

    private void OnToggleCityFields()
    {
        _showCityFields = !_showCityFields;
        _fieldsButton.Text = _showCityFields ? "Fields: on" : "Fields: off";
        QueueRedraw();
    }

    private void UpdateTwistedRealityButton()
    {
        if (_realityButton == null) return;
        var rs = RunState.Instance;
        string reason = "Unavailable.";
        bool ready = rs != null && _current != null && rs.CanCreateRealityBridge(_current.Id, out reason);
        _realityButton.Disabled = !ready;
        _realityButton.Text = ready ? "Bridge of Eidolon" : "Bridge of Eidolon (locked)";
        _realityButton.TooltipText = ready
            ? "Build a two-leg bridge to an Eidolon Shelter. Spend that shelter's Blessing to cross."
            : reason ?? "Unavailable.";
    }

    /// <summary>Uses held TwistedReality to build a bridge in place. Crossing is intentionally
    /// deferred to the midpoint Eidolon Shelter and consumes that shelter's Blessing.</summary>
    private void OnTwistedReality()
    {
        var rs = RunState.Instance;
        if (rs == null || _current == null) return;
        if (!rs.TryCreateRealityBridge(_current.Id, out MapNode shelter, out string reason))
        {
            ShowMapToast(reason ?? "TwistedReality cannot stabilize here.");
            UpdateTwistedRealityButton();
            return;
        }

        _render = MapRenderModel.Build(_graph); // include the newly persistent violet edge immediately
        ShowMapToast($"Bridge of Eidolon reaches {shelter.Id}. Travel to its shelter to cross.");
        UpdateInfo();
        QueueRedraw();
    }

    private void UpdateFeatherButton()
    {
        if (_featherButton == null) return;
        var rs = RunState.Instance;
        bool held = rs?.TeamHolderOf(RunState.FeatherItemId) != null;
        _featherButton.Visible = held;
        if (!held) return;
        string reason = null;
        bool ready = rs.CanRewindToday(out reason);
        _featherButton.Disabled = !ready;
        _featherButton.TooltipText = ready
            ? "Single use: return to where you stood this morning, with this morning's HP and stamina. The day count and anything won stay. The Feather becomes Pixolotl's Wish."
            : reason ?? "Unavailable.";
    }

    /// <summary>Pixolotl's Feather (ITEMS.gdd §7.8): asked once, then the day turns back.</summary>
    private void OnFeatherRewind()
    {
        var rs = RunState.Instance;
        if (rs == null) return;
        var dlg = new ConfirmationDialog
        {
            Title = "Pixolotl's Feather",
            DialogText = "Turn the day back to this morning?\n\nYou return to where you woke, with this morning's HP and stamina.\n" +
                         "The day count, and anything won, stay as they are. The Feather becomes Pixolotl's Wish.",
        };
        AddChild(dlg);
        dlg.Confirmed += () =>
        {
            dlg.QueueFree();
            if (!rs.TryRewindToday(out string reason))
            {
                ShowMapToast(reason ?? "The Feather will not turn.");
                UpdateInfo();
                return;
            }
            if (!rs.SaveActiveRun(out string saveError))
                GD.PushError($"[MapController] Feather rewind save failed: {saveError}");
            SyncFromRunState();
            ShowMapToast("The Feather turns the day back to this morning. It is Pixolotl's Wish now.");
            UpdateInfo();
            QueueRedraw();
        };
        dlg.Canceled += dlg.QueueFree;
        dlg.PopupCentered();
    }

    private void ShowMapToast(string text)
    {
        if (_toastLabel == null || string.IsNullOrEmpty(text)) return;
        _toastLabel.Text = text;
        _toastLabel.Visible = true;
        _toastTimer = ToastDuration;
    }

    /// <summary>Start a fresh run on this seed (debug dice / seed entry), then re-sync the view.</summary>
    private void Restart(string seed)
    {
        var rs = RunState.Instance;
        rs?.NewRun(seed);
        _drift = -1f;
        _framedForLanding = false;
        _pan = Vector2.Zero;
        SyncFromRunState();
        FitZoom();
        ShowLanding();
        _seedEdit.Text = rs?.Seed ?? "";
        UpdateInfo();
        QueueRedraw();
    }

    private void OnDice() => Restart(DetRandom.NewSeed());
    private void OnSeedSubmitted(string text) => Restart(text);

    /// <summary>
    /// Exploration-mode day ending (replaces the old debug "Rest" button). Confirmation popup,
    /// warning when the current node devours tonight (NODES §7.4), routed through RunState.EndDay
    /// which runs the ordered pipeline and swaps back to the map (or to RunOver on VOID death).
    /// </summary>
    private void OnFinishDay()
    {
        var rs = RunState.Instance;
        if (rs == null) return;
        // No day ends at sea: the run starts when the ship has landed (NODES §11).
        if (rs.AtSea || Drifting)
        {
            ShowMapToast("The ship is still at sea: choose a town ringed in gold to land at.");
            return;
        }
        string text = rs.GroundFallsTonight ? "Finish the Day?\n\n" + RunState.VoidTonightWarning : "Finish the Day?";
        var dlg = new ConfirmationDialog { DialogText = text, Title = "Finish the Day" };
        AddChild(dlg);
        dlg.Confirmed += () => { dlg.QueueFree(); rs.EndDay(); };
        dlg.Canceled += dlg.QueueFree;
        dlg.PopupCentered();
    }

    private void OnToggleMist()
    {
        _mist = !_mist;
        _mistButton.Text = _mist ? "Mist: on" : "Mist: off";
        QueueRedraw();
    }

    /// <summary>Region a node belongs to for mist purposes: its realm abbreviation or XX.</summary>
    private static string Region(MapNode n) => n.WorldIndex == -1 ? "XX" : n.Zone;

    private void AddRevealed(MapNode n) { var r = Region(n); if (r != null) _revealed.Add(r); }

    /// <summary>A combat node whose goal was achieved (RunState truth) — safe to pass through.</summary>
    private bool IsCompleted(MapNode n) => RunState.Instance?.CompletedNodeIds.Contains(n.Id) ?? false;

    /// <summary>Whether a "?" node's event has been resolved (revisits are then inert, NODES §1.3).</summary>
    private bool IsResolvedEvent(MapNode n) => RunState.Instance?.ResolvedEventIds.Contains(n.Id) ?? false;

    /// <summary>
    /// Can a shortest path CONTINUE through this node? Unvisited nodes and unconquered combat
    /// nodes are destination-only — a path may reach them but not cross them (NODES §1.3).
    /// </summary>
    private bool IsPassThrough(MapNode n)
    {
        if (!_visited.Contains(n)) return false;
        if (n.IsCombat && !IsCompleted(n)) return false;
        return true;
    }

    private void UpdateInfo()
    {
        int fights = 0, hubs = 0, shelters = 0, marks = 0;
        foreach (var n in _visited)
        {
            if (n.Kind == NodeKind.Combat || n.Kind == NodeKind.Boss) fights++;
            else if (n.Kind == NodeKind.TransportHub) hubs++;
            else if (n.Kind == NodeKind.Shelter) shelters++;
            else if (n.Kind == NodeKind.Event) marks++;
        }
        // Inside the VOID, time is unknowable — the black hole ate the clock.
        string day = _inVoid ? "???" : _day.ToString();
        string zone6 = Zone6Line();
        int cores = RunState.Instance?.WonderCores ?? 0;
        _infoLabel.Text = $"Day {day}   Stamina {_stamina}/{MaxStamina}   Wonder cores {cores}\n" +
                          $"Traversed {_visited.Count}\n" +
                          $"fights {fights}  hubs {hubs}  shelter {shelters}  ? {marks}" +
                          (zone6.Length > 0 ? "\n" + zone6 : "") +
                          PhantomLine();
        UpdateTwistedRealityButton();
        UpdateFeatherButton();
        UpdateHearts();
    }

    /// <summary>THE VOID's phantoms on the map, and when the next one rises (ITEMS.gdd §7.2).</summary>
    private static string PhantomLine()
    {
        RunState run = RunState.Instance;
        if (run == null || !run.OwnsItem(RunState.VoidItemId)) return "";
        int phantoms = run.Ledger.Phantoms.Count;
        return $"\nVOID phantoms {phantoms} — the next rises in {run.Ledger.PhantomClock} day{(run.Ledger.PhantomClock == 1 ? "" : "s")}";
    }

    /// <summary>Where zone 6 stands (Docs/Zone6.gdd §6) — its gravity, the seals on you, what
    /// Māra has lost — once the run has crossed into it or carries anything from it.</summary>
    private static string Zone6Line()
    {
        RunState run = RunState.Instance;
        Fableland.Run.Zone6State zone6 = run?.Zone6;
        if (zone6?.Variant == null) return "";
        bool reached = run.InVoid || zone6.Nodes.Count > 0 || zone6.PlayerSeals.Count > 0;
        return reached ? zone6.StatusLine() : "";
    }

    /// <summary>Adjust the current day by <paramref name="delta"/> (debug only, clamped to ≥1).
    /// Writes through to <see cref="RunState"/> — the single owner of day truth. Also updates the
    /// InfoLabel and the DayEditor LineEdit so both stay in sync.</summary>
    private void AdjustDay(int delta)
    {
        var rs = RunState.Instance;
        if (rs == null) return;
        rs.Day = Mathf.Max(1, rs.Day + delta);
        _lastDayShown = -1; // force refresh next frame
        UpdateInfo();
        DebugManager.Instance?.LogSystem($"Day → {rs.Day} ({(delta >= 0 ? "+" : "")}{delta})");
    }

    /// <summary>Handle the user typing a day number and pressing Enter in the debug DayEdit.</summary>
    private void OnDayTextSubmitted(string text)
    {
        var rs = RunState.Instance;
        if (rs == null) return;
        if (int.TryParse(text.Trim(), out int val) && val >= 1)
        {
            rs.Day = val;
            _lastDayShown = -1;
            UpdateInfo();
            DebugManager.Instance?.LogSystem($"Day → {rs.Day} (manual)");
        }
        else
        {
            _dayEdit.Text = rs.Day.ToString(); // revert on invalid input
        }
    }

    // ---- movement --------------------------------------------------------------

    /// <summary>Steps from the current node reachable by walking ONLY through already-visited nodes.</summary>
    private Dictionary<MapNode, int> VisitedSteps()
    {
        var dist = new Dictionary<MapNode, int> { [_current] = 0 };
        var q = new Queue<MapNode>();
        q.Enqueue(_current);
        while (q.Count > 0)
        {
            var cur = q.Dequeue();
            // Expand only from the start node or a pass-through-able node: an unconquered combat
            // node is reachable as a DESTINATION but a path cannot continue past it (NODES §1.3).
            if (cur != _current && !IsPassThrough(cur)) continue;
            foreach (var e in _graph.EdgesOf(cur))
            {
                var nxt = e.Other(cur);
                if (nxt.Devoured || !_visited.Contains(nxt)) continue;
                if (cur.WorldIndex == -1 && nxt.WorldIndex != -1) continue; // one-way out of the VOID
                if (dist.ContainsKey(nxt)) continue;
                dist[nxt] = dist[cur] + 1;
                q.Enqueue(nxt);
            }
        }
        return dist;
    }

    /// <summary>Cost to step onto a NEW node u: cheapest visited neighbour's distance + 1, or -1 if unreachable.</summary>
    private int ExploreCost(MapNode u, Dictionary<MapNode, int> vdist)
    {
        if (u.Devoured || _visited.Contains(u)) return -1;
        int best = int.MaxValue;
        foreach (var e in _graph.EdgesOf(u))
        {
            var n = e.Other(u);
            if (n.Devoured || !vdist.TryGetValue(n, out int d)) continue;
            // You must be able to stand at n and step out — you can't launch a new-node entry
            // from an unconquered combat node (reaching it ends there).
            if (n != _current && !IsPassThrough(n)) continue;
            if (n.WorldIndex == -1 && u.WorldIndex != -1) continue; // one-way out of the VOID
            if (d + 1 < best) best = d + 1;
        }
        return best == int.MaxValue ? -1 : best;
    }

    private bool CanRevisit(MapNode n, Dictionary<MapNode, int> vdist)
        => !AtSeaOrDrifting && _visited.Contains(n) && n != _current && vdist.TryGetValue(n, out int c) && c > 0 && c <= _stamina;

    /// <summary>While the ship is at sea the only places to go are where it may land; while it comes in,
    /// nowhere.</summary>
    private bool AtSeaOrDrifting => Drifting || RunState.Instance?.AtSea == true;

    private bool CanExplore(MapNode n, Dictionary<MapNode, int> vdist)
    {
        if (AtSeaOrDrifting) return !Drifting && _graph.IsLandingChoice(n);
        if (_visited.Contains(n)) return false;
        int c = ExploreCost(n, vdist);
        return c > 0 && c <= _stamina;
    }

    /// <summary>
    /// Commit a move to <paramref name="target"/> (Exploration input). Deducts stamina, updates
    /// RunState position, then either triggers the destination's content (unvisited node, combat
    /// re-attempt, shelter, or unresolved "?") via RunState.BeginAdventure — which swaps scene —
    /// or, for an inert visited destination, just repositions the token. Day-ending is NOT here
    /// anymore (NODES decision log: the day ends on the Finish-the-Day button, not on arrival).
    /// </summary>
    private void TryMove(MapNode target, Dictionary<MapNode, int> vdist)
    {
        var rs = RunState.Instance;
        if (rs == null || target == null) return;

        // The ship is at sea (or on its way in): the one thing a click can do is choose its landing.
        if (AtSeaOrDrifting)
        {
            ClickAtSea(target);
            return;
        }

        // A service node is its own destination: clicking the current Transportation Hub or
        // Shelter reopens its menu without moving the token or spending stamina. Other current
        // nodes remain inert so a combat node cannot be re-entered for free.
        if (target == _current)
        {
            if (target.Kind is NodeKind.TransportHub or NodeKind.Shelter)
                rs.BeginAdventure(target.Id);
            return;
        }

        // ---- Debug mode: jump to any non-devoured node (bypasses all checks) ----
        if (DebugManager.Instance?.Enabled == true && !target.Devoured)
        {
            var debugFrom = _current;
            if (target.IsCombat && !IsCompleted(target)) rs.CheckpointBeforeFight(target.Id);
            rs.PreviousNodeId = debugFrom.Id;
            _current = target;
            rs.CurrentNodeId = target.Id;
            _lastMoveDir = target.Pos - debugFrom.Pos;
            CueBus.EmitAt(CueOwners.Flow, "map.travel", target.Pos, size: _lastMoveDir.Length(), direction: _lastMoveDir.Normalized(), tag: KindTag(target.Kind));
            if (!rs.InVoid && target.WorldIndex == -1) rs.EnterVoid();
            bool trig = (!_visited.Contains(target) && target.Kind != NodeKind.River)
                     || (target.IsCombat && !IsCompleted(target))
                     || target.Kind == NodeKind.TransportHub
                     || target.Kind == NodeKind.Shelter
                     || (target.Kind == NodeKind.Event && !IsResolvedEvent(target));
            if (trig) { rs.BeginAdventure(target.Id); return; }
            rs.MarkNodeVisited(target.Id);
            _visited.Add(target);
            AddRevealed(target);
            UpdateInfo();
            QueueRedraw();
            return;
        }

        bool visited = _visited.Contains(target);
        int cost;
        if (visited)
        {
            if (!CanRevisit(target, vdist)) return;
            cost = vdist[target];
        }
        else
        {
            cost = ExploreCost(target, vdist);
            if (cost <= 0 || cost > rs.Stamina) return;
        }

        // A step into a fight: the run is written as it stands now, before the step. A save never holds
        // a fight, so one quit unfinished wakes here, with this stamina, free to try again (NODES §7.5).
        if (target.IsCombat && !IsCompleted(target)) rs.CheckpointBeforeFight(target.Id);

        // Commit movement cost + position (RunState is the owner of truth).
        var fromNode = _current;
        rs.Stamina -= cost;
        rs.PreviousNodeId = fromNode.Id;
        _current = target;
        rs.CurrentNodeId = target.Id;
        _lastMoveDir = target.Pos - fromNode.Pos;   // heading-up mode spins this step to the top

        // flow/map.travel: the token moves. Variant = the stamina it cost, size = the distance on
        // the map, direction = the way it went, tag = what kind of node it arrives at.
        CueBus.EmitAt(CueOwners.Flow, "map.travel", target.Pos, variant: cost, size: _lastMoveDir.Length(),
            direction: _lastMoveDir.Normalized(), tag: KindTag(target.Kind));

        // Crossing the zone-6 singularity devours the whole outer ring at once (one-way in).
        if (!rs.InVoid && target.WorldIndex == -1) rs.EnterVoid();

        // Does the destination trigger Adventure content? (NODES §1.3)
        bool triggers =
            (!visited && target.Kind != NodeKind.River)                  // any brand-new node w/ content
            || (target.IsCombat && !IsCompleted(target))                 // failed combat re-attempt
            || target.Kind == NodeKind.TransportHub                      // hub always opens
            || target.Kind == NodeKind.Shelter                           // one-way VOID shelter always opens
            || (target.Kind == NodeKind.Event && !IsResolvedEvent(target)); // unresolved "?"

        if (triggers)
        {
            rs.BeginAdventure(target.Id); // snapshots + swaps scene (drains all stamina for combat)
            return;
        }

        // Inert destination (conquered combat / resolved "?" / river): just move the token.
        rs.MarkNodeVisited(target.Id); // no-op if already visited (covers the unvisited River hub)
        _visited.Add(target);          // keep the local view cache consistent
        AddRevealed(target);
        UpdateInfo();
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        // Show/hide the debug day editor when debug mode is toggled.
        bool debugOn = DebugManager.Instance?.Enabled == true;
        if (debugOn != _debugWasOn)
        {
            _debugWasOn = debugOn;
            _dayEditor.Visible = debugOn;
            _lastDayShown = -1; // force refresh on toggle
        }
        if (debugOn && _day != _lastDayShown)
        {
            _lastDayShown = _day;
            _dayEdit.Text = _day.ToString();
        }

        _time += (float)delta;
        if (Drifting) TickLanding((float)delta);   // the ship comes in; at its end the scene changes
        else _tokenPos = _tokenPos.Lerp(_current.Pos, Mathf.Min(1f, (float)delta * 12f));
        _rotTarget = RotTarget();
        float k = Mathf.Min(1f, (float)delta * 6f);
        _rot = Mathf.LerpAngle(_rot, _rotTarget, k);
        _tilt = Mathf.Lerp(_tilt, _mode == ViewMode.Flat ? 1f : TiltFactor, k);

        if (_toastLabel != null && _toastLabel.Visible)
        {
            _toastTimer -= (float)delta;
            if (_toastTimer <= 0f) _toastLabel.Visible = false;
        }

        QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("pause"))
        {
            GetViewport().SetInputAsHandled();
            PauseMenu.Open(this, () => RunState.Instance?.SaveAndQuit() ?? false);
            return;
        }

        // The wheel keeps its established zoom behaviour.
        if (@event is InputEventMouseButton wheel && wheel.Pressed &&
            wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            _zoom = Mathf.Clamp(_zoom * (wheel.ButtonIndex == MouseButton.WheelUp ? 1.12f : 1f / 1.12f),
                                ZoomLimit.X, ZoomLimit.Y);
            QueueRedraw();
            return;
        }

        if (@event is InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.Left)
            {
                if (button.Pressed)
                {
                    _leftPointerDown = true;
                    _leftPanning = false;
                    _leftPressPos = button.Position;
                    if (_toastLabel != null && _toastLabel.Visible) _toastLabel.Visible = false;
                }
                else
                {
                    // A left press becomes a node selection only when it never crossed the drag
                    // threshold. This prevents a pan release from accidentally entering combat.
                    if (_leftPointerDown && !_leftPanning) TrySelectAt(button.Position);
                    _leftPointerDown = false;
                    _leftPanning = false;
                }
                return;
            }

            if (button.ButtonIndex == MouseButton.Right)
            {
                _rightRotating = button.Pressed;
                if (button.Pressed)
                {
                    // Re-centre before changing angle: the token is the exact rotation centre.
                    _playerRotationPivot = true;
                    _pan = Vector2.Zero;
                }
                return;
            }
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (_leftPointerDown)
            {
                if (!_leftPanning && motion.Position.DistanceSquaredTo(_leftPressPos) >= DragThresholdPx * DragThresholdPx)
                    _leftPanning = true;
                if (_leftPanning)
                {
                    // Screen-space panning deliberately follows the cursor one-to-one.
                    _pan += motion.Relative;
                    QueueRedraw();
                }
                return;
            }

            if (_rightRotating)
            {
                _playerRotationPivot = true;
                _manualRotation += motion.Relative.X * 0.009f;
                QueueRedraw();
            }
            return;
        }

    }

    /// <summary>Hit-test only on a true left click (not after a drag), in projected screen space.</summary>
    private void TrySelectAt(Vector2 screenPosition)
    {
        MapNode target = null;
        float best = ClickRadius * ClickRadius;
        foreach (var n in _graph.Nodes)
        {
            if (n.Devoured) continue;
            float d = Project(n.Pos).DistanceSquaredTo(screenPosition);
            if (d < best) { best = d; target = n; }
        }
        if (target != null) TryMove(target, VisitedSteps());
    }

    // ---- mist visibility -------------------------------------------------------

    private bool NodeVisible(MapNode n)
    {
        if (!_mist || _visited.Contains(n)) return true;
        string r = Region(n);
        if (r == "XX") return _revealed.Contains("XX");
        if (r != null) return _revealed.Contains(r);
        return false;
    }

    // ---- drawing ---------------------------------------------------------------

    public override void _Draw()
    {
        if (_graph == null) return;
        _anchor = ComputeAnchor();
        var vdist = VisitedSteps();

        if (_pages) { DrawPages(vdist); DrawPhantoms(); return; }
        if (_rendered) { DrawAtlas(vdist); DrawPhantoms(); return; }

        for (int w = 0; w < _graph.Worlds.Count; w++)
            if (!_mist || _revealed.Contains(_graph.Worlds[w].Abbr))
                DrawWedge(w, _graph.Worlds[w].Color);

        DrawCityTerritories();

        if (_render != null)
            foreach (var river in _render.Rivers)
            {
                DrawColoredPolygon(ProjectPoly(river.Polygon), new Color(0.18f, 0.38f, 0.66f));
                DrawPolyline(ProjectPoly(river.LeftBank), new Color(0.70f, 0.84f, 1f, 0.78f), Scaled(1.2f));
                DrawPolyline(ProjectPoly(river.RightBank), new Color(0.70f, 0.84f, 1f, 0.78f), Scaled(1.2f));
            }

        // Zone 6 (the VOID): dark disc containing the lv5 ring, the lake, the river ring.
        bool voidSeen = !_mist || _revealed.Contains("XX");
        DrawCircle(Project(_graph.Center), Scaled(_graph.Zone6Radius), new Color(0.02f, 0.02f, 0.04f));
        if (voidSeen)
        {
            DrawArc(Project(_graph.Center), Scaled(_graph.Zone6Radius), 0, Mathf.Tau, 64, new Color(0.30f, 0.28f, 0.45f, 0.35f), 1.5f);
            DrawCircle(Project(_graph.Center), Scaled(_graph.LakeRadius), new Color(0.04f, 0.03f, 0.07f));
            DrawArc(Project(_graph.Center), Scaled(_graph.RiverRadius), 0, Mathf.Tau, 48, new Color(0.25f, 0.35f, 0.65f, 0.9f), 3f);
        }

        // Edges — drawn if one endpoint is visible (so bridge edges out of a revealed world show).
        foreach (var e in _graph.Edges)
        {
            if (!e.Visible || e.A.Devoured || e.B.Devoured) continue;
            if (_mist && !NodeVisible(e.A) && !NodeVisible(e.B)) continue;
            Color colour = e.Kind == MapEdgeKind.RealityBridge
                ? new Color(0.78f, 0.38f, 1f, 0.95f)
                : new Color(0.55f, 0.55f, 0.55f, 0.75f);
            DrawRoute(e.Route, colour, Scaled(e.Kind == MapEdgeKind.RealityBridge ? 3.5f : 1.5f));
        }

        // Nodes.
        foreach (var n in _graph.Nodes)
        {
            if (n.Devoured) continue;
            bool vis = NodeVisible(n);
            bool explore = CanExplore(n, vdist);
            if (!vis)
            {
                if (explore) DrawFrontier(n); // fogged but you can step into it
                continue;
            }
            DrawNode(n, _visited.Contains(n), explore || CanRevisit(n, vdist));
        }

        DrawToken(Project(_tokenPos));
        DrawPhantoms();
    }

    /// <summary>
    /// THE VOID's phantoms (ITEMS.gdd §7.2), drawn wherever they stand — fog or not: they see
    /// what you see, and you see them coming. TODO(art): a phantom figure for the atlas and the
    /// pages; the placeholder is a hooded shape with two pale eyes and a slow pulse.
    /// </summary>
    private void DrawPhantoms()
    {
        RunState run = RunState.Instance;
        if (run?.Ledger == null || run.Ledger.Phantoms.Count == 0) return;
        float r = Scaled(7f);
        float pulse = 0.55f + 0.25f * Mathf.Sin(_time * 3f);
        foreach (string id in run.Ledger.Phantoms)
        {
            MapNode node = run.FindNode(id);
            if (node == null) continue;
            Vector2 p = Project(node.Pos) + new Vector2(Scaled(10f), -Scaled(10f));
            DrawCircle(p, r * 1.7f, new Color(0.35f, 0.10f, 0.55f, 0.25f * pulse));
            DrawCircle(p, r, new Color(0.08f, 0.02f, 0.12f, 0.95f));
            DrawColoredPolygon(new[] { p + new Vector2(-r, 0f), p + new Vector2(r, 0f), p + new Vector2(r * 0.8f, r * 1.6f),
                p + new Vector2(0f, r * 1.2f), p + new Vector2(-r * 0.8f, r * 1.6f) }, new Color(0.08f, 0.02f, 0.12f, 0.95f));
            DrawCircle(p + new Vector2(-r * 0.35f, -r * 0.1f), Scaled(1.3f), new Color(0.85f, 0.8f, 1f, pulse + 0.2f));
            DrawCircle(p + new Vector2(r * 0.35f, -r * 0.1f), Scaled(1.3f), new Color(0.85f, 0.8f, 1f, pulse + 0.2f));
        }
    }

    private void DrawWedge(int w, Color color)
    {
        if (_render == null || w < 0 || w >= _render.Landmasses.Count) return;
        var surface = _render.Landmasses[w];
        foreach (var piece in surface.FillPieces)
        {
            var projected = new Vector2[piece.Length];
            for (int p = 0; p < piece.Length; p++) projected[p] = Project(piece[p]);
            DrawColoredPolygon(projected, new Color(color.R, color.G, color.B, 0.12f));
        }
        DrawPolyline(Closed(ProjectPoly(surface.Coast)), new Color(color.R, color.G, color.B, 0.5f), Scaled(1.2f));
    }

    /// <summary>Draw city-owned fields on demand, and always darken a field after its city has
    /// been devoured. The map graph owns the fields; this is presentation only.</summary>
    private void DrawCityTerritories()
    {
        if (_render == null) return;
        foreach (MapRenderModel.CityTerritory territory in _render.CityTerritories)
        {
            MapNode city = territory.City;
            if (_mist && !_revealed.Contains(city.Zone)) continue;
            if (city.Devoured)
            {
                foreach (Vector2[] piece in territory.FillPieces)
                    DrawColoredPolygon(ProjectPoly(piece), new Color(0.05f, 0.03f, 0.08f, 0.68f));
            }
            if (_showCityFields)
            {
                Color line = city.Devoured ? new Color(0.85f, 0.28f, 0.40f, 0.92f)
                    : new Color(1f, 0.94f, 0.62f, 0.44f);
                DrawPolyline(Closed(ProjectPoly(territory.Boundary)), line, Scaled(city.Devoured ? 1.7f : 1f));
            }
        }
    }

    private void DrawFrontier(MapNode n)
    {
        // Unknown node you may explore into: a gold ring around a dim marker.
        var p = Project(n.Pos);
        DrawArc(p, Scaled(NodeRadius + 3f), 0, Mathf.Tau, 20, Gold, 1.5f);
        DrawCircle(p, Scaled(5f), new Color(0.3f, 0.3f, 0.35f, 0.8f));
    }

    private void DrawNode(MapNode n, bool visited, bool reachable)
    {
        var p = Project(n.Pos);
        float r = Scaled(NodeRadius);
        float alpha = 1f;
        if (VoidSchedule.IsFlickering(_graph, n, _day))
            alpha = 0.45f + 0.45f * Mathf.Sin(_time * 8f);

        if (reachable)
            DrawArc(p, r + Scaled(4f), 0, Mathf.Tau, 22, new Color(Gold.R, Gold.G, Gold.B, 0.85f), 1.5f);

        var c = visited ? VisitedGrey : n.Color;
        c.A = alpha;

        switch (n.Kind)
        {
            case NodeKind.Combat:
                DrawCircle(p, r, c);
                DrawArc(p, r, 0, Mathf.Tau, 20, new Color(0, 0, 0, 0.6f * alpha), 1.5f);
                break;
            case NodeKind.Boss:
                DrawDiamond(p, r + Scaled(3f), c);
                break;
            case NodeKind.TransportHub:
                DrawTriangle(p, r + Scaled(1f), c);
                break;
            case NodeKind.Shelter:
                DrawRect(new Rect2(p - new Vector2(r, r), new Vector2(r * 2f, r * 2f)), c);
                break;
            case NodeKind.Event:
                DrawCircle(p, r, c);
                DrawString(_font, p + new Vector2(-4, 5), "?",
                    HorizontalAlignment.Left, -1, 14, new Color(0, 0, 0, alpha));
                break;
            case NodeKind.River: // selectable marker sitting on the river ring
                var rc = visited ? VisitedGrey : new Color(0.30f, 0.45f, 0.85f);
                rc.A = alpha;
                DrawCircle(p, r - Scaled(1f), rc);
                DrawArc(p, r - Scaled(1f), 0, Mathf.Tau, 18, new Color(0.7f, 0.8f, 1f, alpha), 1.5f);
                break;
        }

        if (n.IsCombat)
            DrawString(_font, p + new Vector2(-r, r + 11f), n.Id,
                HorizontalAlignment.Left, -1, 9, new Color(1, 1, 1, 0.7f * alpha));
    }

    /// <summary>Player token — drawn upright in screen space at the projected point.</summary>
    private void DrawToken(Vector2 p)
    {
        float r = Scaled(9f);
        DrawCircle(p, r, new Color(1f, 0.9f, 0.2f));
        DrawArc(p, r, 0, Mathf.Tau, 16, new Color(0, 0, 0, 0.8f), 1.5f);
        DrawCircle(p + new Vector2(-r * 0.33f, -r * 0.22f), Scaled(1.4f), Colors.Black);
        DrawCircle(p + new Vector2(r * 0.33f, -r * 0.22f), Scaled(1.4f), Colors.Black);
        DrawArc(p, Scaled(5f), Mathf.DegToRad(20), Mathf.DegToRad(160), 10, Colors.Black, 1.4f);
    }

    private void DrawDiamond(Vector2 p, float r, Color c)
    {
        var pts = new[] { p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r), p + new Vector2(-r, 0) };
        DrawColoredPolygon(pts, c);
    }

    private void DrawTriangle(Vector2 p, float r, Color c)
    {
        var pts = new[] { p + new Vector2(0, -r), p + new Vector2(r, r * 0.9f), p + new Vector2(-r, r * 0.9f) };
        DrawColoredPolygon(pts, c);
    }
}
