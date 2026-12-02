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
    /// <summary>A window and the strands between, in the Duat's metres (round 2: wider, so the
    /// strands have room): each window shows 6.8 m of battlefield, each gap 2.2 m smeared.</summary>
    public const float CellM = 4.5f;
    public const float GapM = 1.1f;
    /// <summary>Round 2: a clear porthole around the rider — the window they will come out of is
    /// always open, wherever the lattice falls.</summary>
    public const float PortholeM = 1.6f;
    /// <summary>The lattice drifts this fast (m/s, the Duat's metres); the battlefield in it never moves.</summary>
    public static readonly Vector2 DriftMps = new(0.10f, 0.04f);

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
        _material.SetShaderParameter("drift", new Vector2(Units.Px(DriftMps.X), Units.Px(DriftMps.Y)) * _time);
        _material.SetShaderParameter("rider", player.GlobalPosition);
        _material.SetShaderParameter("porthole", Units.Px(PortholeM));
        // The vanishing point wanders a little, as the tesseract turns.
        _material.SetShaderParameter("vp", new Vector2(0.5f + 0.08f * Mathf.Sin(_time * 0.13f), 0.46f + 0.06f * Mathf.Cos(_time * 0.11f)));
    }

    // Round 2 (the owner's reference: the tesseract in Interstellar). Three things, cheapest
    // first, at most three texture reads a pixel: the windows (the battlefield, graded warm toward
    // amber, brown and steel, its frames catching the light); the strands between them (the
    // nearest window's edge smeared outward — a clamp, one read — cut into fine lines of steel and
    // amber, now and then teal, light running along them, darker where corridors cross); and, far
    // behind the strands, the lattice again, smaller toward a wandering vanishing point. A porthole
    // round the rider is always a window.
    private const string Code = @"shader_type canvas_item;
uniform vec2 origin;
uniform vec2 world_size = vec2(1.0);
uniform float cell = 288.0;
uniform float gap = 70.4;
uniform float time = 0.0;
uniform vec2 drift = vec2(0.0);
uniform vec2 rider = vec2(-1e9);
uniform float porthole = 102.4;
uniform vec2 vp = vec2(0.5, 0.46);
uniform vec4 amber : source_color = vec4(0.851, 0.627, 0.357, 1.0);
uniform vec4 brown : source_color = vec4(0.290, 0.188, 0.125, 1.0);
uniform vec4 steel : source_color = vec4(0.541, 0.588, 0.639, 1.0);
uniform vec4 teal : source_color = vec4(0.275, 0.710, 0.753, 1.0);
uniform vec4 room : source_color = vec4(0.120, 0.083, 0.055, 1.0);
uniform vec4 cream : source_color = vec4(1.0, 0.925, 0.760, 1.0);

float hash(float n) { return fract(sin(n * 127.1 + 0.37) * 43758.5453); }

vec3 grade(vec3 c) {
    float l = dot(c, vec3(0.299, 0.587, 0.114));
    vec3 warm = mix(brown.rgb, amber.rgb, smoothstep(0.1, 0.9, l)) * (0.55 + 0.75 * l);
    return mix(c, warm, 0.3);
}

// A window's empty space is a lit room, warm, darker toward its floor.
vec3 seen(vec4 t, float y) { return mix(room.rgb * (1.25 - 0.5 * y), grade(t.rgb), t.a); }

void fragment() {
    vec2 w = origin + UV * world_size;
    vec2 g = (w + drift) / cell;
    vec2 id = floor(g);
    vec2 f = fract(g) * cell;
    float hg = gap * 0.5;
    float dx = max(hg - f.x, f.x - (cell - hg));
    float dy = max(hg - f.y, f.y - (cell - hg));
    float toRider = length(w - rider);
    vec3 c;
    if ((dx <= 0.0 && dy <= 0.0) || toRider < porthole) {
        // A window (or the rider's porthole): the battlefield there, its frame catching the light.
        c = seen(texture(TEXTURE, UV), UV.y);
        float edge = toRider < porthole ? porthole - toRider : min(-dx, -dy);
        c = mix(c, amber.rgb * 1.15, (1.0 - smoothstep(0.0, 6.0, edge)) * 0.6);
    } else {
        // The strands: this cell's window edge smeared outward.
        vec2 fc = clamp(f, vec2(hg + 1.0), vec2(cell - hg - 1.0));
        vec2 uvEdge = clamp((id * cell + fc - drift - origin) / world_size, vec2(0.0), vec2(1.0));
        vec4 et = texture(TEXTURE, uvEdge);
        vec3 e = seen(et, uvEdge.y);
        bool across = dx > dy;
        float lane = floor((across ? w.y : w.x) / 4.0);
        float h = hash(lane + (across ? 0.0 : 71.3) + id.x * 13.0 + id.y * 7.0);
        float along = across ? w.x : w.y;
        float flow = 0.75 + 0.25 * sin(along * 0.015 - time * (0.6 + h) + h * 6.283);
        vec3 tint = h > 0.94 ? teal.rgb : mix(steel.rgb, amber.rgb, smoothstep(0.15, 0.85, h));
        float depth = max(dx, dy) / hg;
        // Each strand carries its own light (a time strand), the smeared edge laid over it.
        vec3 strand = tint * (0.20 + 0.55 * h) + cream.rgb * smoothstep(0.82, 0.97, h) * 0.95;
        c = mix(strand, e * 1.15, 0.30 + 0.35 * et.a) * flow * (1.0 - 0.35 * depth);
        if (dx > 0.0 && dy > 0.0) c *= 0.55;
        // Far behind: the lattice again, at 55 %, toward the vanishing point, and the corridors
        // running there — faint rays converging on it.
        vec2 dv = UV - vp;
        vec2 fuv = vp + dv / 0.6;
        vec2 fw = origin + fuv * world_size + drift * 0.6;
        vec2 fid = floor(fw / cell);
        vec2 ff = fract(fw / cell) * cell;
        float fdx = max(hg - ff.x, ff.x - (cell - hg));
        float fdy = max(hg - ff.y, ff.y - (cell - hg));
        vec3 far;
        if (fdx <= 0.0 && fdy <= 0.0 && fuv.x >= 0.0 && fuv.y >= 0.0 && fuv.x <= 1.0 && fuv.y <= 1.0) {
            // A window of the lattice behind, looking into the same battlefield, smaller.
            far = seen(texture(TEXTURE, fuv), fuv.y) * 0.55;
            far = mix(far, amber.rgb * 0.7, (1.0 - smoothstep(0.0, 4.0, min(-fdx, -fdy))) * 0.5);
        } else {
            // Its own strands, dimmer.
            bool fa = fdx > fdy;
            float fh = hash(floor((fa ? fw.y : fw.x) / 4.0) + (fa ? 13.1 : 57.7) + fid.x * 5.0 + fid.y * 11.0);
            vec3 ftint = fh > 0.94 ? teal.rgb : mix(steel.rgb, amber.rgb, smoothstep(0.15, 0.85, fh));
            far = ftint * (0.12 + 0.30 * fh) * ((fdx > 0.0 && fdy > 0.0) ? 0.5 : 1.0);
        }
        float ray = pow(abs(sin(atan(dv.y, dv.x) * 40.0 + time * 0.04)), 24.0);
        far += mix(steel.rgb, amber.rgb, 0.5) * ray * 0.25;
        c = mix(c, far, 0.15 * depth + 0.6 * depth * depth);
    }
    // Depth: darker toward the vanishing point.
    c *= 1.0 - 0.3 * (1.0 - smoothstep(0.0, 0.65, length(UV - vp)));
    COLOR = vec4(c, 1.0);
}
";
}
