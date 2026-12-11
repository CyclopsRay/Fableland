using Godot;

namespace Fableland.UI;

/// <summary>
/// The lives left, as a row of hearts in the top-left corner (Docs/HUD.gdd §4; the owner, 2026-12-12): a
/// full heart for each life left, an empty one for each lost. The hearts are pictures of the realm's skin
/// (<c>heart_full</c>, <c>heart_empty</c>, <see cref="UiSkin"/>); these are the default.
/// </summary>
public partial class LivesHearts : Control
{
    public const float HeartW = 24f, HeartH = 22f, Gap = 4f;

    private Texture2D _full, _empty;
    private UiSkin _skin = UiSkin.Default;

    /// <summary>Lives left, and the most there were.</summary>
    public int Remaining { get; private set; }
    public int Max { get; private set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ApplySkin(_skin);
    }

    public void ApplySkin(UiSkin skin)
    {
        _skin = skin ?? UiSkin.Default;
        _full = _skin.Texture("heart_full");
        _empty = _skin.Texture("heart_empty");
        QueueRedraw();
    }

    public void SetLives(int remaining, int max)
    {
        Max = Mathf.Max(0, max);
        Remaining = Mathf.Clamp(remaining, 0, Max);
        Size = new Vector2(Max > 0 ? Max * HeartW + (Max - 1) * Gap : 0f, HeartH);
        QueueRedraw();
    }

    /// <summary>The picture each heart is drawn from (checks): full or empty.</summary>
    public string HeartPath(bool full) => _skin.PathOf(full ? "heart_full" : "heart_empty");

    public override void _Draw()
    {
        for (int i = 0; i < Max; i++)
        {
            Texture2D heart = i < Remaining ? _full : _empty;
            if (heart != null) DrawTextureRect(heart, new Rect2(i * (HeartW + Gap), 0f, HeartW, HeartH), false);
        }
    }
}
