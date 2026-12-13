using Godot;
using Fableland.Map;
using Fableland.Map.Pages;

/// <summary>
/// The run map's view: the island as torn storybook pages (`Docs/Art/OverworldStyle.md`,
/// `MapGDD.md` §11a) — the owner's pick for the overworld, OW-B, and the view the map opens on
/// since v0.13.1. The View button (a tool: release builds hide it) cycles
/// pages → atlas → schematic.
///
/// The pages are drawn by a child, <see cref="OverworldPageView"/>, not by this node's
/// <c>_Draw</c> (which renders behind its children). This partial only feeds it: the same
/// projection every other view uses, expressed as one transform, and the same run state
/// (mist, visited, reachable, devoured). Input, hit-testing and movement are exactly the other
/// views'. The one thing it keeps beyond the scene is the island's model (<see cref="IslandModel"/>).
/// </summary>
public partial class MapController : Node2D
{
    /// <summary>The map opens on the torn pages (the owner's pick, OW-B; v0.13.1).</summary>
    private const bool OpensOnPages = true;

    private bool _pages;                       // true while the pages view is the one shown
    private OverworldPageView _pagesView;
    private System.Collections.Generic.Dictionary<MapNode, int> _pagesSteps;
    private int _pagesStamp = -1;              // signature of the run state the view last showed
    private Viewport.Msaa _msaaBeforePages;

    // The island's model, kept between map scenes. Building it takes about a quarter of a second
    // (OverworldStyle.md §8), and the map scene is made anew every time a fight, a shelter or an
    // event hands back to it, while a scene swap has 200 ms (T40 §1). A model only reads the
    // graph and a view never writes to it, so one model serves every return to the map; it is
    // built again only for another graph (a new run, a loaded save) or one whose nodes and edges
    // changed (a bridge of Eidolon built or broken) — exactly when a new scene used to see a
    // different island.
    private static PageModel _islandModel;
    private static int _islandShape;

    /// <summary>The island's model as it was last cut (read-only, for checks): the same object for as long
    /// as nothing made the island be cut again.</summary>
    public static PageModel IslandModelCut => _islandModel;

    /// <summary>The island this map's pages view shows (read-only, for checks); null until it has drawn.</summary>
    public PageModel IslandShown => _pagesView?.Model;

    private static PageModel IslandModel(MapGraph graph)
    {
        int shape = ShapeOf(graph);
        if (_islandModel == null || _islandModel.Graph != graph || _islandShape != shape)
        {
            _islandModel = PageModel.Build(graph);
            _islandShape = shape;
        }
        return _islandModel;
    }

    /// <summary>Which nodes and edges the graph holds (by identity, in order): what a model
    /// was cut from. Day-to-day state — devoured, visited, mist — is not part of it, and neither is the
    /// ship a run starts on or its lane ashore: no page is cut for them (the view draws them from the
    /// graph as it stands), so the ship's landing never cuts the island again.</summary>
    private static int ShapeOf(MapGraph graph)
    {
        var hash = new System.HashCode();
        foreach (MapNode node in graph.Nodes)
            if (!node.IsShip) hash.Add(node);
        foreach (MapEdge edge in graph.Edges)
            if (edge.Kind != MapEdgeKind.SeaLane) hash.Add(edge);
        return hash.ToHashCode();
    }

    private string RenderButtonText() => _pages ? "View: pages" : _rendered ? "View: atlas" : "View: schematic";

    /// <summary>Switch the pages view on or off: build it the first time, and give torn
    /// edges the anti-aliasing they need only while they are on screen.</summary>
    private void SetPagesView(bool on)
    {
        if (on == _pages) return;
        _pages = on;
        if (on)
        {
            _msaaBeforePages = GetViewport().Msaa2D;
            GetViewport().Msaa2D = Viewport.Msaa.Msaa4X;
            if (_pagesView == null)
            {
                _pagesView = new OverworldPageView { Name = "PagesView" };
                AddChild(_pagesView);
                MoveChild(_pagesView, 0);
                _pagesView.LabelFont = _font;
                _pagesView.RegionRevealed = region => !_mist || _revealed.Contains(region);
                _pagesView.NodeVisible = NodeVisible;
                _pagesView.NodeVisited = node => _visited.Contains(node);
                _pagesView.NodeReachable = node => _pagesSteps != null && (CanExplore(node, _pagesSteps) || CanRevisit(node, _pagesSteps));
                _pagesView.NodeFrontier = node => _pagesSteps != null && CanExplore(node, _pagesSteps);
            }
            _pagesStamp = -1;
        }
        else
        {
            GetViewport().Msaa2D = _msaaBeforePages;
        }
        if (_pagesView != null) _pagesView.Visible = on;
    }

    public override void _ExitTree()
    {
        if (_pages) GetViewport().Msaa2D = _msaaBeforePages;
    }

    /// <summary>Called from <c>_Draw</c> in place of the atlas: hand the child this frame's
    /// projection and, when the run state changed, let it rebuild what depends on it.</summary>
    private void DrawPages(System.Collections.Generic.Dictionary<MapNode, int> steps)
    {
        if (_pagesView == null || _graph == null) return;
        _pagesSteps = steps;
        if (_pagesView.Model?.Graph != _graph)
        {
            _pagesView.Build(IslandModel(_graph));
            _pagesStamp = -1;
        }

        // The projection is affine (rotate, foreshorten, zoom, pin), so it is one transform.
        Vector2 origin = Project(Vector2.Zero);
        var view = new Transform2D(Project(Vector2.Right) - origin, Project(Vector2.Down) - origin, origin);
        _pagesView.SetView(view, _zoom);
        // Aboard the ship the ship itself says where the player is: no tack is stuck in it.
        _pagesView.Aboard = _current?.IsShip == true;
        _pagesView.Token = _pagesView.Aboard ? null : _tokenPos;
        // The ship's landing (MapControllerLanding.cs): its towns' rings beat while it waits, it is
        // drawn where its drift has brought it, and its lane ashore grows once it is in.
        _pagesView.PulseReachable = LandingMode;
        _pagesView.ShipAt = Drifting ? _tokenPos : null;
        _pagesView.SetLaneShare(LaneShare);

        // Day ends, realms entered, bridges built, the VOID crossed: all rare. Detect them by a
        // cheap signature rather than hooking every place the run can change.
        int devoured = 0;
        foreach (MapNode node in _graph.Nodes)
            if (node.Devoured) devoured++;
        int stamp = System.HashCode.Combine(_mist, _day, devoured, _visited.Count, _revealed.Count, _graph.Edges.Count, _graph.Nodes.Count, _current);
        if (stamp != _pagesStamp)
        {
            _pagesStamp = stamp;
            _pagesView.Mist = _mist;
            _pagesView.Day = _day;
            _pagesView.RefreshState();
        }
        _pagesView.Animate(_time);
    }
}
