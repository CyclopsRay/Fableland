using System.Collections.Generic;
using Fableland.Data;
using Fableland.Debug;
using Fableland.Items;
using Fableland.Missions;
using Godot;

namespace Fableland.UI;

/// <summary>
/// The boss bar, top middle (Docs/HUD.gdd §3; the owner's sketch, 2026-12-12). The boss's face sits in the
/// middle and changes with its HP at the protagonists' thresholds (<see cref="Mugshots.Portrait"/>), turned to
/// look left and under a darker palette (<see cref="BossLook"/>: the owner, 2026-12-13); the
/// item it holds sits in a circle over its face, an empty circle showing the pale picture; its HP grows out
/// of the face to both ends and shrinks back to it (<see cref="HpGauge"/>). Its numbers show only in debug
/// mode. A blow leaves its mark: the HP just lost stands pale, then drains; the bar shakes, the face
/// flinches, and sparks fly from both ends of what is left. A fallen boss keeps its down face a moment,
/// then the bar fades. Every picture comes from the realm's skin (<see cref="UiSkin"/>): this is the default.
/// </summary>
public partial class BossBar : Control
{
    // Layout, in the HUD's pixels: the bar's fill is 560 × 20 and the face sits on its middle.
    public const float Width = 600f, Height = 150f, FillWidth = 560f;
    private static readonly Rect2 FillRect = new(20f, 63f, FillWidth, 20f);
    private static readonly Vector2 TrackMargin = new(20f, 6f);
    private static readonly Vector2 FaceCentre = new(300f, 73f);
    private const float FaceRingSize = 84f, FaceSize = 70f;
    private static readonly Vector2 ItemCentre = new(300f, 27f);
    private const float ItemRingSize = 30f, ItemSize = 22f;

    // The blow (tuned by eye on the VK 4-1, Docs/HUD.gdd §3.2).
    public const float ShakeSec = 0.3f;
    public const float FlinchSec = 0.2f;
    private const float SparkGravity = 420f;
    /// <summary>A fallen boss's bar holds this long, then fades over <see cref="FadeSec"/>.</summary>
    public const float HoldDownSec = 1.2f, FadeSec = 0.6f;

    private Control _body;
    private HpGauge _gauge;
    private TextureRect _faceRing, _face, _itemRing, _item;
    private Label _caption, _numbers;
    private Control _sparkLayer;
    private UiSkin _skin = UiSkin.Default;

    private string _faceId;
    private HpBand _band = HpBand.Full;
    private string _facePath;
    private Color _faceTint = Colors.White;
    private string _itemDefId;
    private string _itemPath;
    private bool _alive, _shown;
    private float _gone;
    private float _shake, _shakeAmp, _flinch;
    private readonly RandomNumberGenerator _rng = new();
    private readonly List<Spark> _sparks = new();

    private struct Spark
    {
        public Vector2 Position, Velocity;
        public float Age, Life, Size;
        public Color Colour;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(Width, Height);
        _body = new Control { Name = "Body", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(Width, Height) };
        AddChild(_body);

        _gauge = new HpGauge { Name = "Gauge", Position = FillRect.Position, Size = FillRect.Size };
        _body.AddChild(_gauge);
        _gauge.Configure(HpGauge.GaugeShape.Bar, "boss_bar", FaceRingSize / FillRect.Size.X, TrackMargin);
        _gauge.Struck += OnStruck;

        _faceRing = Picture("FaceRing", FaceCentre, FaceRingSize);
        _face = Picture("Face", FaceCentre, FaceSize);
        _face.PivotOffset = new Vector2(FaceSize, FaceSize) / 2f;
        _face.FlipH = BossLook.FaceLooksLeft;   // a boss looks left, at the player's portrait
        Mugshots.Smooth(_face);
        _itemRing = Picture("ItemRing", ItemCentre, ItemRingSize);
        _item = Picture("Item", ItemCentre, ItemSize);
        Mugshots.Smooth(_item);

        _caption = Caption("Caption", 118f, new Color(1f, 0.92f, 0.7f));
        _numbers = Caption("Numbers", 134f, Colors.White);

        _sparkLayer = new Control { Name = "Sparks", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(Width, Height) };
        _sparkLayer.Draw += DrawSparks;
        _body.AddChild(_sparkLayer);

        ApplySkin(_skin);
        Visible = false;
    }

    /// <summary>Takes every picture from <paramref name="skin"/> (the realm's, falling back to the default).</summary>
    public void ApplySkin(UiSkin skin)
    {
        _skin = skin ?? UiSkin.Default;
        if (_gauge == null) return;
        _gauge.ApplySkin(_skin);
        _faceRing.Texture = _skin.Texture("boss_face_ring");
        _itemRing.Texture = _skin.Texture("boss_item_ring");
        _itemPath = null;
        ShowItem(_itemDefId);
    }

    /// <summary>The boss now; null hides the bar at once (no boss in this fight).</summary>
    public void Show(BossBarState? state)
    {
        if (_gauge == null) return;
        if (state is not { } s)
        {
            Visible = _shown = false;
            return;
        }

        if (!_shown || s.FaceId != _faceId)
        {
            // A new boss (or the first frame of one): its first values are not a blow.
            _shown = true;
            _faceId = s.FaceId;
            _gauge.Reset();
            _gone = 0f;
            _facePath = null;
            Modulate = Colors.White;
            Visible = true;
        }
        _alive = s.Alive;
        float hp = s.Alive ? s.Hp : 0f;
        _gauge.SetValues(hp, s.MaxHp, s.Alive ? s.Shield : 0f, 0f);
        _gauge.SetLock(s.Alive ? s.LockShare : 0f);

        HpBand band = MugshotTable.BandOf(hp, s.MaxHp);
        if (band != _band || _facePath == null)
        {
            _band = band;
            (string path, Color tint) = Mugshots.Portrait(_faceId, band);
            tint = BossLook.Over(tint);             // the boss's darker palette, over its HP tint
            _facePath = path;
            _face.Texture = Mugshots.Load(path);
            _face.SelfModulate = tint;
            _faceTint = tint;
        }
        ShowItem(s.HeldItemDefId);

        _caption.Text = s.Caption ?? "";
        _caption.Visible = _caption.Text.Length > 0;
        bool debug = DebugManager.Instance is { Enabled: true };
        _numbers.Visible = debug;
        if (debug)
        {
            string shield = s.Alive && s.Shield > 0.5f ? $"  +{Mathf.CeilToInt(s.Shield)}" : "";
            _numbers.Text = $"{Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(s.MaxHp)}{shield}";
        }
    }

    public override void _Process(double delta)
    {
        if (!_shown) return;
        float dt = (float)delta;

        // The blow: the bar shakes, the face flinches (brightens red and swells), sparks fall.
        Vector2 offset = Vector2.Zero;
        if (_shake > 0f)
        {
            _shake = Mathf.Max(0f, _shake - dt);
            float k = _shake / ShakeSec;
            offset = new Vector2(_rng.RandfRange(-1f, 1f), _rng.RandfRange(-0.6f, 0.6f)) * _shakeAmp * k;
        }
        _body.Position = offset.Round();
        if (_flinch > 0f)
        {
            _flinch = Mathf.Max(0f, _flinch - dt);
            float k = _flinch / FlinchSec;
            _face.Scale = Vector2.One * (1f + 0.14f * k);
            _face.SelfModulate = _faceTint.Lerp(new Color(1.9f, 0.55f, 0.5f), k);
        }
        else if (_face.Scale != Vector2.One)
        {
            _face.Scale = Vector2.One;
            _face.SelfModulate = _faceTint;
        }

        if (_sparks.Count > 0)
        {
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                Spark p = _sparks[i];
                p.Age += dt;
                if (p.Age >= p.Life) { _sparks.RemoveAt(i); continue; }
                p.Velocity.Y += SparkGravity * dt;
                p.Position += p.Velocity * dt;
                _sparks[i] = p;
            }
            _sparkLayer.QueueRedraw();
        }

        // A fallen boss: its down face a moment, then the bar fades away.
        if (!_alive)
        {
            _gone += dt;
            float fade = Mathf.Clamp((_gone - HoldDownSec) / FadeSec, 0f, 1f);
            Modulate = new Color(1f, 1f, 1f, 1f - fade);
            if (fade >= 1f) Visible = false;
        }
    }

    // ── Read-only, for checks ───────────────────────────────────────────────────────────────

    public bool Shown => Visible && _shown;
    public HpGauge Gauge => _gauge;
    public HpBand Band => _band;
    public string FacePath => _facePath;
    public Color FaceTint => _faceTint;
    public bool FaceFlipped => _face.FlipH;
    public string ItemPath => _itemPath;
    public bool NumbersShown => _numbers.Visible;
    public string NumbersText => _numbers.Text;
    public string CaptionText => _caption.Visible ? _caption.Text : "";
    public bool Shaking => _shake > 0f;
    public bool Flinching => _flinch > 0f;
    public int SparkCount => _sparks.Count;
    /// <summary>Where the last blow's sparks were born, across the bar (its left and right).</summary>
    public IReadOnlyList<float> SparksBorn => _sparksBorn;
    private readonly List<float> _sparksBorn = new();
    public float Alpha => Modulate.A;
    /// <summary>Where the face's ring and the item's ring are, in the HUD's pixels (layout checks).</summary>
    public Rect2 FaceRect => new(GlobalPosition + FaceCentre - Vector2.One * FaceRingSize / 2f, Vector2.One * FaceRingSize);
    public Rect2 ItemRect => new(GlobalPosition + ItemCentre - Vector2.One * ItemRingSize / 2f, Vector2.One * ItemRingSize);
    public Rect2 BarRect => new(GlobalPosition + FillRect.Position - TrackMargin, FillRect.Size + 2f * TrackMargin);

    // ── Inside ──────────────────────────────────────────────────────────────────────────────

    /// <summary>A blow of <paramref name="share"/> of its maximum: a harder one shakes harder and throws more sparks.</summary>
    private void OnStruck(float share)
    {
        _shake = ShakeSec;
        _shakeAmp = Mathf.Clamp(4f + 90f * share, 4f, 12f);
        _flinch = FlinchSec;
        int perSide = Mathf.Clamp(4 + Mathf.RoundToInt(share * 150f), 4, 14);
        float half = _gauge.HpShare * FillRect.Size.X / 2f;
        float centreX = FillRect.Position.X + FillRect.Size.X / 2f, y = FillRect.Position.Y + FillRect.Size.Y / 2f;
        _sparksBorn.Clear();
        foreach (float side in new[] { -1f, 1f })
        {
            var at = new Vector2(centreX + side * half, y);
            _sparksBorn.Add(at.X);
            for (int i = 0; i < perSide; i++)
            {
                float speed = _rng.RandfRange(70f, 200f);
                float angle = _rng.RandfRange(-0.9f, 0.5f);           // mostly outward and up
                _sparks.Add(new Spark
                {
                    Position = at + new Vector2(0f, _rng.RandfRange(-FillRect.Size.Y / 2f, FillRect.Size.Y / 2f)),
                    Velocity = new Vector2(side * Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    Life = _rng.RandfRange(0.35f, 0.65f),
                    Size = _rng.RandfRange(2.5f, 4.5f),
                    Colour = _rng.Randf() < 0.5f ? new Color(1f, 0.97f, 0.75f) : new Color(1f, 0.55f, 0.15f),
                });
            }
        }
    }

    private void DrawSparks()
    {
        foreach (Spark p in _sparks)
        {
            float k = 1f - p.Age / p.Life;
            Color c = p.Colour;
            c.A = k;
            Vector2 tail = p.Velocity.Normalized() * p.Size * 2.2f;
            // A dark edge under each, so a spark reads on the pale chip and on a bright map alike.
            _sparkLayer.DrawLine(p.Position - tail, p.Position, new Color(0.15f, 0.05f, 0f, 0.6f * k), p.Size + 2f, antialiased: true);
            _sparkLayer.DrawLine(p.Position - tail, p.Position, c, p.Size, antialiased: true);
        }
    }

    /// <summary>The item in the circle over the face: its own icon, or the skin's pale picture when it holds
    /// none — the circle is always there (the owner, 2026-12-12).</summary>
    private void ShowItem(string defId)
    {
        string path = !string.IsNullOrWhiteSpace(defId) && ItemCatalog.TryGet(defId, out ItemDef def) ? def.IconPath : null;
        path ??= _skin.PathOf("item_empty");
        _itemDefId = defId;
        if (path == _itemPath) return;
        _itemPath = path;
        _item.Texture = path == _skin.PathOf("item_empty") ? _skin.Texture("item_empty") : Mugshots.Load(path);
    }

    private TextureRect Picture(string name, Vector2 centre, float size)
    {
        var picture = new TextureRect
        {
            Name = name,
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = centre - Vector2.One * size / 2f,
            Size = Vector2.One * size,
        };
        _body.AddChild(picture);
        return picture;
    }

    private Label Caption(string name, float top, Color colour)
    {
        var label = new Label
        {
            Name = name,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(0f, top),
            Size = new Vector2(Width, 16f),
            Visible = false,
        };
        label.AddThemeFontSizeOverride("font_size", 13);
        label.AddThemeColorOverride("font_color", colour);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 4);
        _body.AddChild(label);
        return label;
    }
}
