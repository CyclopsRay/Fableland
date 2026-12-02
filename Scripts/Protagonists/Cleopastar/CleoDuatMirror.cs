using Godot;
using Fableland.Realms;

/// <summary>
/// What a rider sees inside the Duat (Docs/Cleopastar.gdd v3, Q; the owner: "the background is
/// the concatenation of main world views, cut in small windows — like Interstellar's blackhole —
/// so the player inside knows where they will show up; no background, the void black").
///
/// Presentation only, for the local player and only while they ride this Duat. A second camera
/// looks at the battlefield through the Duat's projection: what lies behind any point of the
/// void is the battlefield at that point's way out (<see cref="RealmInstance.ToMain"/>), at half
/// scale. Its picture is laid behind everyone in the void and cut by a shader into a lattice of
/// windows fixed in the Duat, with threads of light in the black between them. The battlefield's
/// sky and far layers are hidden while the player is in a realm (`RealmView`), so the windows
/// show its ground, its bodies and its effects — and the rider's own starlight, under their feet.
/// </summary>
public partial class CleoDuatMirror : Node2D
{
    /// <summary>Above the space's backdrop (−200), under everything that moves in it.</summary>
    public const int Z = -150;
    /// <summary>A window, in the Duat's metres (so 6.4 m of battlefield each), and the black between.</summary>
    public const float CellM = 3.2f;
    public const float GapM = 0.32f;

    private RealmInstance _realm;
    private SubViewport _viewport;
    private Camera2D _camera;
    private Sprite2D _picture;
    private ShaderMaterial _material;
    private float _time;

    private static Shader _shader;

    public bool Showing => _picture != null && _picture.Visible;

    public void Init(RealmInstance realm)
    {
        _realm = realm;
        ZIndex = Z;
        ZAsRelative = false;
        _viewport = new SubViewport
        {
            Name = "Battlefield",
            Size = new Vector2I(64, 64),
            TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            World2D = GetViewport().World2D,
        };
        AddChild(_viewport);
        _camera = new Camera2D { Name = "Camera", Enabled = true };
        _viewport.AddChild(_camera);
        _shader ??= new Shader { Code = Code };
        _material = new ShaderMaterial { Shader = _shader };
        _material.SetShaderParameter("cell", Units.Px(CellM));
        _material.SetShaderParameter("gap", Units.Px(GapM));
        _picture = new Sprite2D { Name = "Windows", Texture = _viewport.GetTexture(), Material = _material, Visible = false };
        AddChild(_picture);
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        CharacterController player = CharacterController.LocalPlayer;
        bool riding = _realm != null && _realm.IsOpen && player != null && IsInstanceValid(player) && _realm.Holds(player);
        Camera2D eye = riding ? player.GetNodeOrNull<Camera2D>("Camera2D") : null;
        if (eye == null || !eye.IsInsideTree())
        {
            if (_picture.Visible) _picture.Visible = false;
            _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            return;
        }

        // The rider's view, and the battlefield behind it: the same picture, the battlefield's
        // camera at the view's way out, zoomed out by the ratio.
        Vector2 seen = GetViewport().GetVisibleRect().Size;
        Vector2I size = new(Mathf.Max(8, Mathf.CeilToInt(seen.X)), Mathf.Max(8, Mathf.CeilToInt(seen.Y)));
        if (_viewport.Size != size) _viewport.Size = size;
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        Vector2 centre = eye.GetScreenCenterPosition();
        Vector2 zoom = eye.Zoom;
        _camera.Zoom = zoom * _realm.Ratio;
        _camera.GlobalPosition = _realm.ToMain(centre);

        Vector2 scale = new(1f / Mathf.Max(zoom.X, 0.001f), 1f / Mathf.Max(zoom.Y, 0.001f));
        _picture.GlobalPosition = centre;
        _picture.Scale = scale;
        _picture.Visible = true;
        Vector2 worldSize = new(size.X * scale.X, size.Y * scale.Y);
        _material.SetShaderParameter("origin", centre - worldSize * 0.5f);
        _material.SetShaderParameter("world_size", worldSize);
        _material.SetShaderParameter("time", _time);
    }

    private const string Code = @"shader_type canvas_item;
uniform vec2 origin;
uniform vec2 world_size = vec2(1.0);
uniform float cell = 204.8;
uniform float gap = 20.48;
uniform float time = 0.0;
uniform vec4 strand : source_color = vec4(0.984, 0.878, 0.541, 1.0);
uniform vec4 teal : source_color = vec4(0.208, 0.702, 0.659, 1.0);

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

void fragment() {
    vec2 w = origin + UV * world_size;
    vec2 g = w / cell;
    vec2 id = floor(g);
    vec2 f = fract(g) * cell;
    float edge = min(min(f.x, cell - f.x), min(f.y, cell - f.y));
    float h = hash(id);
    float half_gap = gap * 0.5;
    if (edge < half_gap) {
        // The black between windows, its threads of light running along the lattice.
        float d = edge / half_gap;
        float thread = (1.0 - d) * (1.0 - d);
        float shimmer = 0.22 + 0.14 * sin(time * 1.7 + h * 6.283 + (id.x - id.y) * 0.9);
        vec3 c = mix(teal.rgb, strand.rgb, 0.5 + 0.5 * sin(time * 0.6 + id.x * 0.7));
        COLOR = vec4(c, thread * shimmer);
    } else {
        // A window: the battlefield there, a little cool and each a little different — rooms
        // of a tesseract — its frame catching the light.
        vec4 world = texture(TEXTURE, UV);
        float lit = 0.74 + 0.26 * h;
        vec3 rgb = world.rgb * vec3(0.88, 0.94, 1.0) * lit;
        float frame = 1.0 - smoothstep(0.0, gap * 0.6, edge - half_gap);
        rgb = mix(rgb, strand.rgb, frame * 0.45);
        COLOR = vec4(rgb, max(world.a, frame * 0.35));
    }
}
";
}
