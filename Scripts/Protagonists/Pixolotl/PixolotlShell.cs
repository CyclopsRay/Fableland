using Godot;

/// <summary>
/// A bubble round a body (v0.15, Pixolotl.gdd): her own on a Tab arrival (pink), and the
/// ultimate's seal on a foe (her time cyan). DRAWN ONLY — what the bubble does belongs to whoever
/// made it. It is a child of the body it wraps, so it follows that body and goes with it; its
/// owner frees it (<see cref="Node.QueueFree"/>) when it pops, and raises the pop's cue.
/// Art: Unity's bubble with a see-through middle, cut by Tools/pixolotl/cut_bubbles.py.
/// </summary>
public partial class PixolotlShell : Node2D
{
    private const string PinkPath = "res://Assets/Sprites/Protagonists/Pixolotl/Bubble/pixo_shell.png";
    private const string TimePath = "res://Assets/Sprites/Protagonists/Pixolotl/Bubble/pixo_shell_time.png";
    private const float CloseSeconds = 0.12f;     // it closes round the body this fast
    private const float BreatheHz = 1.6f;
    private const float Breathe = 0.03f;

    private static Texture2D _pink, _time;
    private static bool _looked;

    private Texture2D _texture;
    private Color _fallback;
    private float _diameter;
    private float _age;

    /// <summary>The bubble's diameter, in world pixels.</summary>
    public float Diameter => _diameter;

    /// <summary>Wrap <paramref name="body"/> in a bubble <paramref name="diameter"/> world pixels
    /// across, centred on <paramref name="centre"/> (a global point on the body).</summary>
    public static PixolotlShell Wrap(Node2D body, Vector2 centre, float diameter, bool time)
    {
        if (!_looked)
        {
            _looked = true;
            _pink = ResourceLoader.Exists(PinkPath) ? ResourceLoader.Load<Texture2D>(PinkPath) : null;
            _time = ResourceLoader.Exists(TimePath) ? ResourceLoader.Load<Texture2D>(TimePath) : null;
        }
        var shell = new PixolotlShell
        {
            Name = time ? "PixolotlSeal" : "PixolotlArrival",
            ZIndex = 1,                                 // over the body's own sprite
            _texture = time ? _time : _pink,
            _fallback = time ? new Color(0.45f, 0.95f, 1f, 0.35f) : new Color(1f, 0.56f, 0.81f, 0.35f),
            _diameter = diameter,
        };
        body.AddChild(shell);
        shell.GlobalPosition = centre;
        return shell;
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float closed = Mathf.Min(1f, _age / CloseSeconds);
        float d = _diameter * (0.6f + 0.4f * closed) * (1f + Breathe * Mathf.Sin(_age * Mathf.Tau * BreatheHz));
        var rect = new Rect2(-d * 0.5f, -d * 0.5f, d, d);
        if (_texture != null)
        {
            DrawTextureRect(_texture, rect, false, new Color(1f, 1f, 1f, 0.3f + 0.55f * closed));
            return;
        }
        DrawCircle(Vector2.Zero, d * 0.5f, _fallback);
        DrawArc(Vector2.Zero, d * 0.5f, 0f, Mathf.Tau, 32, new Color(1f, 1f, 1f, 0.8f), Units.ViewPx(2f));
    }
}
