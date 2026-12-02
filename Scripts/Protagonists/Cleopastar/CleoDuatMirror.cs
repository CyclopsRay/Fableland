using Godot;
using Fableland.Realms;

/// <summary>
/// What a rider sees inside the Duat (Docs/Cleopastar.gdd v3.2, Q). Round 3, the owner: "there is a
/// camera tracing the main project position in the main realm. But its size in the blackhole is
/// resized to 30 % of the full screen. Its outliner is repeating the edge of the view with a delay
/// of 0.1 s, that has 21 (42 in total in both sides) stripes, enlarging the view to 40 %. So when the
/// player is moving, the background view is updating too, but the edge also change. Then pave
/// densely the whole screen."
///
/// Presentation only, for the local player and only while they ride this Duat:
/// - **The view:** a camera on the battlefield on the rider's way-out point
///   (<see cref="RealmInstance.ToMain"/>), seeing what a fighter's camera sees there (a full
///   screen of battlefield at the view's zoom), drawn at <see cref="ViewShare"/> of the screen. Its
///   sky and far layers are hidden while the player is in a realm (`RealmView`), so its empty space
///   is the void, black.
/// - **The stripes:** round the view, <see cref="Stripes"/> stripes on each side grow it to
///   <see cref="UnitShare"/> of the screen. Stripe k (1 innermost … 21 outermost) shows the view's
///   edge as it was k × <see cref="StripeDelay"/> s ago, its edge pixels drawn outward — so when the
///   rider moves, the view updates at once and the edge ripples outward over 2.1 s.
/// - **The paving:** that unit, tiled over the whole screen with no gaps, every tile the same view;
///   the middle tile on the screen's centre, so the rider stands over their own way-out point.
///
/// Cost: the view is rendered at its drawn size (30 % of the screen), and only its edges are kept —
/// its four edge lines read back at 10 Hz into a ring of 21 (one small texture), never 21 frames.
/// The quad's shader reads at most two textures a pixel.
/// </summary>
public partial class CleoDuatMirror : Node2D
{
    /// <summary>Above the space's backdrop (−200), under everything that moves in it.</summary>
    public const int Z = -150;
    /// <summary>The owner's numbers: the view at 30 % of the screen, grown to 40 % by 21 stripes a
    /// side, each the edge as it was 0.1 s further back.</summary>
    public const float ViewShare = 0.30f;
    public const float UnitShare = 0.40f;
    public const int Stripes = 21;
    public const float StripeDelay = 0.1f;

    private RealmInstance _realm;
    private SubViewport _viewport;
    private Camera2D _camera;
    private Sprite2D _picture;
    private ShaderMaterial _material;

    // The ring of past edges: one row per 0.1 s, each row the view's top, bottom, left and right
    // edge lines laid end to end (2W + 2H pixels).
    private byte[] _ring;
    private Image _ringImage;
    private ImageTexture _ringTexture;
    private int _ringWidth;
    private int _head = -1;
    private float _clock;
    private Vector2I _viewPixels;

    private static Shader _shader;

    public bool Showing => _picture != null && _picture.Visible;
    /// <summary>How many past edges the ring holds now (checks read it).</summary>
    public int EdgesKept { get; private set; }

    public void Init(RealmInstance realm)
    {
        _realm = realm;
        ZIndex = Z;
        ZAsRelative = false;
        _viewport = new SubViewport
        {
            Name = "Battlefield",
            Size = new Vector2I(64, 36),
            TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            World2D = GetViewport().World2D,
        };
        AddChild(_viewport);
        _camera = new Camera2D { Name = "Camera", Enabled = true };
        _viewport.AddChild(_camera);
        _shader ??= new Shader { Code = Code };
        _material = new ShaderMaterial { Shader = _shader };
        _material.SetShaderParameter("view_share", ViewShare);
        _material.SetShaderParameter("unit_share", UnitShare);
        _material.SetShaderParameter("stripes", Stripes);
        _picture = new Sprite2D { Name = "Paving", Texture = _viewport.GetTexture(), Material = _material, Visible = false };
        AddChild(_picture);
    }

    public override void _Process(double delta)
    {
        CharacterController player = CharacterController.LocalPlayer;
        bool riding = _realm != null && _realm.IsOpen && player != null && IsInstanceValid(player) && _realm.Holds(player);
        Camera2D eye = riding ? player.GetNodeOrNull<Camera2D>("Camera2D") : null;
        if (eye == null || !eye.IsInsideTree())
        {
            if (_picture.Visible) _picture.Visible = false;
            _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            _head = -1;                                 // a new ride starts a new ring
            return;
        }

        // The view: drawn at 30 % of the screen, so rendered at that size, its camera on the
        // rider's way-out point at the fighter's zoom scaled to fit — a fighter's screen of battlefield.
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        var pixels = new Vector2I(Mathf.Max(8, Mathf.RoundToInt(screen.X * ViewShare)), Mathf.Max(8, Mathf.RoundToInt(screen.Y * ViewShare)));
        if (pixels != _viewPixels)
        {
            _viewPixels = pixels;
            _viewport.Size = pixels;
            _head = -1;
        }
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        _camera.Zoom = eye.Zoom * ViewShare;
        _camera.GlobalPosition = _realm.ToMain(player.GlobalPosition);

        // The paving covers the rider's screen: the quad sits on the screen's centre in the void.
        Vector2 zoom = eye.Zoom;
        Vector2 world = new(screen.X / Mathf.Max(zoom.X, 0.001f), screen.Y / Mathf.Max(zoom.Y, 0.001f));
        _picture.GlobalPosition = eye.GetScreenCenterPosition();
        _picture.Scale = new Vector2(world.X / pixels.X, world.Y / pixels.Y);
        _picture.Visible = true;
        _material.SetShaderParameter("screen_px", screen);

        _clock += (float)delta;
        if (_head < 0 || _clock >= StripeDelay)
        {
            _clock = _head < 0 ? 0f : Mathf.Min(_clock - StripeDelay, StripeDelay);
            KeepEdges();
        }
    }

    /// <summary>Reads the view's last frame back and keeps its four edge lines as the ring's newest
    /// row. On the first, every row is that edge (the stripes start still).</summary>
    private void KeepEdges()
    {
        Image frame = _viewport.GetTexture()?.GetImage();
        if (frame == null || frame.IsEmpty()) return;
        if (frame.GetFormat() != Image.Format.Rgba8) frame.Convert(Image.Format.Rgba8);
        int w = frame.GetWidth(), h = frame.GetHeight();
        byte[] data = frame.GetData();
        int width = 2 * w + 2 * h;
        bool fresh = _head < 0 || _ring == null || _ringWidth != width;
        if (fresh)
        {
            _ringWidth = width;
            _ring = new byte[width * Stripes * 4];
            _head = 0;
        }
        else _head = (_head + 1) % Stripes;

        int row = _head * width * 4;
        void Put(int at, int x, int y)
        {
            int from = (y * w + x) * 4, to = row + at * 4;
            _ring[to] = data[from];
            _ring[to + 1] = data[from + 1];
            _ring[to + 2] = data[from + 2];
            _ring[to + 3] = data[from + 3];
        }
        for (int x = 0; x < w; x++) { Put(x, x, 0); Put(w + x, x, h - 1); }
        for (int y = 0; y < h; y++) { Put(2 * w + y, 0, y); Put(2 * w + h + y, w - 1, y); }
        if (fresh)
            for (int r = 1; r < Stripes; r++) System.Array.Copy(_ring, 0, _ring, r * width * 4, width * 4);
        EdgesKept = fresh ? Stripes : Mathf.Min(Stripes, EdgesKept + 1);

        _ringImage = Image.CreateFromData(width, Stripes, false, Image.Format.Rgba8, _ring);
        if (_ringTexture == null || fresh) _ringTexture = ImageTexture.CreateFromImage(_ringImage);
        else _ringTexture.Update(_ringImage);
        _material.SetShaderParameter("edges", _ringTexture);
        _material.SetShaderParameter("view_px", new Vector2(w, h));
        _material.SetShaderParameter("head", _head);
    }

    // The paving. A fragment's place in its unit (the units tile the screen from its centre): inside
    // the view, the live view; outside it, in stripe k = how many stripe widths it lies past the
    // view's edge (the larger of across and down), the edge pixel nearest it — clamped — from the
    // ring's row k − 1 back. A corner takes the view's corner pixel. The empty sky is the void.
    private const string Code = @"shader_type canvas_item;
uniform vec2 screen_px = vec2(1152.0, 648.0);
uniform float view_share = 0.3;
uniform float unit_share = 0.4;
uniform int stripes = 21;
uniform vec2 view_px = vec2(346.0, 194.0);
uniform int head = 0;
uniform sampler2D edges : filter_nearest, repeat_disable;

vec3 onVoid(vec4 c) { return c.rgb * c.a; }

void fragment() {
    vec2 p = UV * screen_px;
    vec2 unit = screen_px * unit_share;
    vec2 view = screen_px * view_share;
    vec2 q = mod(p - screen_px * 0.5 + unit * 0.5, unit) - unit * 0.5;
    vec2 half_view = view * 0.5;
    vec2 over = abs(q) - half_view;
    vec2 uv = clamp((q + half_view) / view, vec2(0.0), vec2(1.0));
    if (over.x <= 0.0 && over.y <= 0.0) {
        COLOR = vec4(onVoid(texture(TEXTURE, uv)), 1.0);
    } else {
        vec2 stripe_px = (unit - view) * 0.5 / float(stripes);
        float k = max(over.x / stripe_px.x, over.y / stripe_px.y);
        int stripe = clamp(int(ceil(k)), 1, stripes);
        int ring_row = (head - (stripe - 1) + stripes * 4) % stripes;
        float w = view_px.x, h = view_px.y;
        float along;
        if (over.y > 0.0 && (over.x <= 0.0 || over.y / stripe_px.y >= over.x / stripe_px.x)) {
            // Above or below the view (and the corners nearer those sides): the top or bottom edge.
            along = (q.y < 0.0 ? 0.0 : w) + clamp(floor(uv.x * w), 0.0, w - 1.0);
        } else {
            // Left or right of it: the left or right edge.
            along = 2.0 * w + (q.x < 0.0 ? 0.0 : h) + clamp(floor(uv.y * h), 0.0, h - 1.0);
        }
        vec2 at = vec2((along + 0.5) / (2.0 * w + 2.0 * h), (float(ring_row) + 0.5) / float(stripes));
        COLOR = vec4(onVoid(texture(edges, at)), 1.0);
    }
}
";
}
