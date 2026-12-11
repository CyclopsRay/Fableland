using System;
using Godot;

namespace Fableland.UI;

/// <summary>
/// A health gauge of stacked fills (Docs/HUD.gdd §2–3): HP, then shield and temporary HP beyond it (the
/// order they are lost in, outermost first), and a chip under them all — the HP just lost, left standing a
/// moment in a pale colour, then drained back to what remains: the hit's mark. The player's gauge is a
/// ring round the portrait, filled clockwise from six o'clock; the boss's is a bar that grows out of its
/// face to both ends and shrinks back to it.
///
/// Every layer is a picture of the skin — <c>&lt;prefix&gt;_track</c>, <c>_chip</c>, <c>_temp</c>, <c>_shield</c>,
/// <c>_hp</c>, <c>_lock</c>, <c>_frame</c> — revealed by the engine's own fill, so a realm can redraw any of them
/// (<see cref="UiSkin"/>). A fill picture is drawn at its own size: it must be the gauge's size.
/// </summary>
public partial class HpGauge : Control
{
    public enum GaugeShape { Ring, Bar }

    /// <summary>How long a chip stands before it drains; then it eases back, never slower than this share
    /// of the maximum a second.</summary>
    public const float ChipHoldSec = 0.45f;
    public const float ChipDrainPerSec = 0.35f;
    private const float ChipEase = 5f;
    /// <summary>The HP fill brightens this long when struck.</summary>
    public const float FlashSec = 0.15f;
    /// <summary>A ring is ticked every this many HP (every 25, as the old block bar was), coarser when that
    /// would be more than <see cref="MaxTicks"/> ticks.</summary>
    public const float TickHp = 25f;
    private const int MaxTicks = 32;

    private GaugeShape _shape;
    private string _prefix = "hp_ring";
    private float _hiddenMiddle;
    private Vector2 _trackMargin;
    private TextureRect _track, _frame;
    private TextureProgressBar _chip, _temp, _shield, _hp, _lock;
    private Control _marks;

    private float _cur, _max = 1f, _shieldHp, _tempHp, _lockShare;
    private float _chipTotal, _chipHold, _flash;
    private bool _primed;

    /// <summary>Raised when what the gauge shows falls: the share of the maximum lost in that one change.</summary>
    public event Action<float> Struck;

    /// <summary>Builds the layers once. <paramref name="hiddenMiddle"/> is the share of a bar its face
    /// covers — fills start past it, so the last HP still shows; <paramref name="trackMargin"/> how far the
    /// track and frame pictures reach past the fill on each side.</summary>
    public void Configure(GaugeShape shape, string prefix, float hiddenMiddle = 0f, Vector2 trackMargin = default)
    {
        _shape = shape;
        _prefix = prefix;
        _hiddenMiddle = Mathf.Clamp(hiddenMiddle, 0f, 0.9f);
        _trackMargin = trackMargin;
        MouseFilter = MouseFilterEnum.Ignore;
        if (_hp != null) return;

        _track = Picture("Track");
        _chip = Fill("Chip");
        _temp = Fill("Temp");
        _shield = Fill("Shield");
        _hp = Fill("Hp");
        _lock = Fill("Lock");
        _frame = Picture("Frame");
        _marks = new Control { Name = "Marks", MouseFilter = MouseFilterEnum.Ignore };
        _marks.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _marks.Draw += DrawMarks;
        AddChild(_marks);
        ApplySkin(UiSkin.Default);
    }

    /// <summary>Takes every layer's picture from <paramref name="skin"/>.</summary>
    public void ApplySkin(UiSkin skin)
    {
        if (_hp == null) return;
        skin ??= UiSkin.Default;
        _track.Texture = skin.Texture(_prefix + "_track");
        _frame.Texture = skin.Texture(_prefix + "_frame");
        _chip.TextureProgress = skin.Texture(_prefix + "_chip");
        _temp.TextureProgress = skin.Texture(_prefix + "_temp");
        _shield.TextureProgress = skin.Texture(_prefix + "_shield");
        _hp.TextureProgress = skin.Texture(_prefix + "_hp");
        _lock.TextureProgress = skin.Texture(_prefix + "_lock");
        LayoutPictures();
    }

    /// <summary>What the gauge shows: HP of <paramref name="max"/>, and shield and temporary HP beyond it.
    /// A fall is a hit: the chip stands where the total was and <see cref="Struck"/> is raised. The first
    /// values a gauge is given are never a hit.</summary>
    public void SetValues(float hp, float max, float shield, float temp)
    {
        float before = Total;
        _cur = Mathf.Max(0f, hp);
        _max = Mathf.Max(1f, max);
        _shieldHp = Mathf.Max(0f, shield);
        _tempHp = Mathf.Max(0f, temp);
        float now = Total;
        bool struck = false;
        if (!_primed)
        {
            _primed = true;
            _chipTotal = now;
        }
        else if (now < before - 0.01f)
        {
            _chipTotal = Mathf.Max(_chipTotal, before);
            _chipHold = ChipHoldSec;
            _flash = FlashSec;
            struck = true;
        }
        if (_chipTotal < now) _chipTotal = now;
        Refresh();
        // After the fills show the blow: a listener reads where the HP now ends (the boss bar's sparks).
        if (struck) Struck?.Invoke((before - now) / _max);
    }

    /// <summary>Gold over the first <paramref name="share"/> of the maximum (Māra's lock, Mara.gdd §7.2),
    /// with a notch where it ends; 0 for none.</summary>
    public void SetLock(float share)
    {
        share = Mathf.Clamp(share, 0f, 1f);
        if (Mathf.IsEqualApprox(share, _lockShare)) return;
        _lockShare = share;
        Refresh();
    }

    /// <summary>Forget the last values: the next ones are a new body's, not a hit.</summary>
    public void Reset()
    {
        _primed = false;
        _chipHold = 0f;
        _flash = 0f;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        float now = Total;
        bool changed = false;
        if (_chipTotal > now)
        {
            if (_chipHold > 0f) _chipHold -= dt;
            else
            {
                float gap = _chipTotal - now;
                float step = Mathf.Max(gap * (1f - Mathf.Exp(-ChipEase * dt)), ChipDrainPerSec * _max * dt);
                _chipTotal = Mathf.Max(now, _chipTotal - step);
            }
            changed = true;
        }
        if (_flash > 0f)
        {
            _flash = Mathf.Max(0f, _flash - dt);
            changed = true;
        }
        if (changed) Refresh();
    }

    // ── Read-only, for checks: what each layer shows, as shares of the gauge (0–1) ─────────────────

    public float HpShare => (float)(_hp?.Value ?? 0d);
    public float ShieldShare => (float)(_shield?.Value ?? 0d);
    public float TempShare => (float)(_temp?.Value ?? 0d);
    public float ChipShare => (float)(_chip?.Value ?? 0d);
    public float LockShare => (float)(_lock?.Value ?? 0d);
    /// <summary>The chip still stands over HP just lost.</summary>
    public bool Chipping => _chipTotal > Total + 0.01f;
    /// <summary>The share of the gauge an amount of HP fills, past the hidden middle.</summary>
    public float ShareOf(float hp) => Shown(hp);
    public int TickCount { get; private set; }
    public string PicturePath(string layer) => layer switch
    {
        "track" => _track?.Texture?.ResourcePath,
        "hp" => _hp?.TextureProgress?.ResourcePath,
        _ => null,
    };

    // ── Inside ──────────────────────────────────────────────────────────────────────────────

    private float Total => _cur + _shieldHp + _tempHp;

    /// <summary>The span everything is drawn against: the maximum, or more while a shield or temporary HP
    /// overfills it. (Not <c>Scale</c>: a Control has one.)</summary>
    private float Span => Mathf.Max(_max, Total);

    /// <summary>A ring's tick spacing: every <see cref="TickHp"/>, doubled until there are few enough.</summary>
    private float TickStep
    {
        get
        {
            float step = TickHp;
            while (Span / step > MaxTicks) step *= 2f;
            return step;
        }
    }

    private float Shown(float hp) =>
        hp <= 0.001f ? 0f : _hiddenMiddle + (1f - _hiddenMiddle) * Mathf.Clamp(hp / Span, 0f, 1f);

    private void Refresh()
    {
        if (_hp == null) return;
        _hp.Value = Shown(_cur);
        _shield.Value = Shown(_cur + _shieldHp);
        _temp.Value = Shown(Total);
        _chip.Value = Shown(_chipTotal);
        _lock.Value = _lockShare > 0f ? Shown(_lockShare * _max) : 0d;
        // A layer that ends where the HP ends is hidden: drawn beneath it, its anti-aliased edge would show
        // as a pale sliver along the HP's.
        _chip.Visible = Chipping;
        _shield.Visible = _shieldHp > 0.01f;
        _temp.Visible = _tempHp > 0.01f;
        _lock.Visible = _lockShare > 0f;
        float glow = _flash > 0f ? 1f + 0.7f * (_flash / FlashSec) : 1f;
        _hp.SelfModulate = new Color(glow, glow, glow);
        TickCount = _shape == GaugeShape.Ring ? Mathf.FloorToInt((Span - 0.01f) / TickStep) : 0;
        _marks.QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized) LayoutPictures();
    }

    private void LayoutPictures()
    {
        if (_track == null) return;
        foreach (TextureRect picture in new[] { _track, _frame })
        {
            picture.Position = -_trackMargin;
            picture.Size = Size + 2f * _trackMargin;
        }
    }

    private TextureRect Picture(string name)
    {
        var picture = new TextureRect
        {
            Name = name,
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        AddChild(picture);
        return picture;
    }

    private TextureProgressBar Fill(string name)
    {
        var fill = new TextureProgressBar
        {
            Name = name,
            MouseFilter = MouseFilterEnum.Ignore,
            MinValue = 0d,
            MaxValue = 1d,
            Step = 0d,          // a Range snaps to whole steps (1 by default): a share would only ever be 0 or 1
            Value = 0d,
        };
        if (_shape == GaugeShape.Ring)
        {
            fill.FillMode = (int)TextureProgressBar.FillModeEnum.Clockwise;
            fill.RadialInitialAngle = 180f;     // six o'clock (0 is twelve, clockwise)
            fill.RadialFillDegrees = 360f;
        }
        else fill.FillMode = (int)TextureProgressBar.FillModeEnum.BilinearLeftAndRight;
        fill.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(fill);
        return fill;
    }

    /// <summary>A ring's ticks every <see cref="TickHp"/>; a bar's lock notches.</summary>
    private void DrawMarks()
    {
        Vector2 size = Size;
        if (_shape == GaugeShape.Ring)
        {
            float step = TickStep;
            int ticks = TickCount;
            Vector2 centre = size / 2f;
            float outer = size.X / 2f, inner = outer - Mathf.Max(6f, size.X * 0.1f);
            var ink = new Color(0.03f, 0.05f, 0.08f, 0.9f);
            for (int i = 1; i <= ticks; i++)
            {
                float turn = 0.5f + i * step / Span;               // from six o'clock, clockwise
                float a = turn * Mathf.Tau;
                var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                _marks.DrawLine(centre + dir * inner, centre + dir * outer, ink, 2f, antialiased: true);
            }
            return;
        }

        if (_lockShare <= 0f) return;
        float half = (float)_lock.Value * size.X / 2f;
        var gold = new Color(1f, 0.86f, 0.36f);
        foreach (float x in new[] { size.X / 2f - half, size.X / 2f + half })
            _marks.DrawRect(new Rect2(x - 1.5f, -4f, 3f, size.Y + 8f), gold);
    }
}
