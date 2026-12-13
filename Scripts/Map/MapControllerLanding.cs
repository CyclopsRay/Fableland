using Godot;
using Fableland.Map;
using Fableland.Run;

/// <summary>
/// The ship's landing (NODES.gdd §11; the owner, 2026-12-13): a new run opens on the map with the ship
/// at sea off its home realm and every town of the realm's lowest level ringed in gold. The player
/// clicks one; the ship drifts in to its mooring by that town, a lane is drawn from it to the town —
/// the new node attached to the map — and the ship's room opens: the run starts from the ship.
///
/// The landing is the run's (<see cref="RunState.TryLandAt"/>): committed and saved at the click. What
/// is here is the view of it — the banner, the framing, the drift — so a run quit mid-drift simply
/// wakes moored. While the ship is at sea nothing else on the map answers.
/// </summary>
public partial class MapController : Node2D
{
    /// <summary>The ship's way in, the lane being drawn, and a beat aboard before its room opens.</summary>
    public const float DriftSeconds = 1.8f, AttachSeconds = 0.55f, AboardSeconds = 0.4f;

    private Control _landingBanner;
    private Label _landingTitle, _landingLine;
    private float _drift = -1f;                 // seconds since the landing was chosen; < 0: none running
    private Vector2 _driftFrom, _driftTo;
    private bool _framedForLanding;

    /// <summary>The ship is at sea: the map asks where to land (read-only, for checks).</summary>
    public bool LandingMode => RunState.Instance?.AtSea == true && !Drifting;

    /// <summary>The ship is on its way in to the mooring just chosen.</summary>
    public bool Drifting => _drift >= 0f;

    /// <summary>Where a node is on the screen now — for a check or a tool that clicks it as a player does.</summary>
    public Vector2 ScreenOf(MapNode node)
    {
        _anchor = ComputeAnchor();   // what _Draw does every frame; a headless run may not have drawn yet
        return Project(node.Pos);
    }

    /// <summary>Where the player's marker is drawn now (world): the token, or the ship on its way in.</summary>
    public Vector2 TokenPosition => _tokenPos;

    /// <summary>What the banner says while it shows ("" otherwise).</summary>
    public string LandingBannerText => _landingBanner != null && _landingBanner.Visible ? _landingTitle.Text : "";

    private void BuildLandingBanner()
    {
        var ui = GetNode<CanvasLayer>("UI");
        var box = new VBoxContainer { Name = "LandingBanner", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        box.OffsetTop = 26f;
        box.AddThemeConstantOverride("separation", 2);
        _landingTitle = BannerLabel(30, new Color(1f, 0.93f, 0.72f));
        _landingLine = BannerLabel(17, new Color(0.95f, 0.93f, 0.88f));
        box.AddChild(_landingTitle);
        box.AddChild(_landingLine);
        ui.AddChild(box);
        _landingBanner = box;
    }

    private static Label BannerLabel(int size, Color colour)
    {
        var label = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour);
        label.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.04f, 0.06f, 0.92f));
        label.AddThemeConstantOverride("outline_size", 7);
        return label;
    }

    /// <summary>Show the landing as it stands: the banner while the ship is at sea or coming in, and
    /// the view turned to the home realm the first time.</summary>
    private void ShowLanding()
    {
        RunState run = RunState.Instance;
        bool atSea = run?.AtSea == true;
        if (_landingBanner != null)
        {
            _landingBanner.Visible = atSea || Drifting;
            if (atSea)
            {
                _landingTitle.Text = "Choose where to land";
                _landingLine.Text = $"A story about {run.StoryRow.Word}. Any town ringed in gold will do: the ship moors beside it.";
            }
            else if (Drifting)
            {
                _landingTitle.Text = "Landfall";
                _landingLine.Text = "The ship comes in to its mooring.";
            }
        }
        if (atSea && !_framedForLanding) FrameHomeRealm();
    }

    /// <summary>Turn the flat view to the home realm and the ship off its coast, clear of the buttons on
    /// the left. The wheel and the drag still work afterwards.</summary>
    private void FrameHomeRealm()
    {
        if (_graph?.Ship == null || _graph.Landmasses.Count == 0) return;
        _framedForLanding = true;
        Rect2 bounds = _graph.Landmasses[_graph.Ship.WorldIndex].Bounds.Expand(_graph.ShipAtSea()).Grow(46f);
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        const float buttons = 200f, banner = 104f, foot = 26f;
        var room = new Vector2(screen.X - buttons - 40f, screen.Y - banner - foot);
        _mode = ViewMode.Flat;
        _manualRotation = 0f;
        _rot = _rotTarget = 0f;
        _tilt = 1f;
        _playerRotationPivot = false;
        _zoom = Mathf.Clamp(Mathf.Min(room.X / bounds.Size.X, room.Y / bounds.Size.Y), ZoomLimit.X, ZoomLimit.Y);
        var middle = new Vector2(buttons + 20f + room.X * 0.5f, banner + room.Y * 0.5f);
        _pan = middle - screen * 0.5f - (bounds.GetCenter() - MapGenerator.Center) * _zoom;
        UpdateViewModeButton();
    }

    /// <summary>A click while the ship is at sea: a ringed town starts the landing, anything else waits.</summary>
    private void ClickAtSea(MapNode target)
    {
        RunState run = RunState.Instance;
        if (run == null || Drifting || _graph?.Ship == null) return;
        if (!_graph.IsLandingChoice(target))
        {
            ShowMapToast("The ship is still at sea: choose a town ringed in gold to land at.");
            return;
        }
        Vector2 from = _graph.Ship.Pos;
        if (!run.TryLandAt(target.Id, out string reason))
        {
            ShowMapToast(reason ?? "The ship cannot land there.");
            return;
        }
        _driftFrom = from;
        _driftTo = _graph.Ship.Pos;
        _drift = 0f;
        _current = _graph.Ship;
        _render = MapRenderModel.Build(_graph);   // the atlas draws the new lane too
        // flow/map.travel: the ship moves. Size = how far it drifts, tag = it arrives at a shelter.
        Vector2 way = _driftTo - _driftFrom;
        CueBus.EmitAt(CueOwners.Flow, "map.travel", _driftTo, size: way.Length(), direction: way.Normalized(), tag: KindTag(NodeKind.Shelter));
        ShowLanding();
        UpdateInfo();
        QueueRedraw();
    }

    /// <summary>Where the ship is drawn now on its way in: eased, with a drifter's sway that dies out as
    /// it reaches its mooring.</summary>
    private Vector2 DriftPoint()
    {
        float t = Mathf.Clamp(_drift / DriftSeconds, 0f, 1f);
        float eased = t * t * (3f - 2f * t);
        Vector2 way = _driftTo - _driftFrom;
        Vector2 across = way.LengthSquared() > 1e-4f ? way.Normalized().Orthogonal() : Vector2.Right;
        return _driftFrom.Lerp(_driftTo, eased) + across * (Mathf.Sin(_drift * 3.4f) * 5f * (1f - eased));
    }

    /// <summary>How much of the lane from the ship to its town is drawn (0 while it drifts, then growing).</summary>
    private float LaneShare => !Drifting ? 1f : Mathf.Clamp((_drift - DriftSeconds) / AttachSeconds, 0f, 1f);

    /// <summary>Advance the drift; when the ship is in and the lane drawn, the ship's room opens — the
    /// run starts from the ship.</summary>
    private void TickLanding(float delta)
    {
        if (!Drifting) return;
        _drift += delta;
        _tokenPos = DriftPoint();
        if (_drift < DriftSeconds + AttachSeconds + AboardSeconds) return;
        _drift = -1f;
        _tokenPos = _current.Pos;
        ShowLanding();
        RunState run = RunState.Instance;
        if (run?.Ship != null) run.BeginAdventure(run.Ship.Id);
    }
}
