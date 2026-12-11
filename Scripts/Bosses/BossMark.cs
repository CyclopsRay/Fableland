namespace Fableland.Bosses;

using Godot;

/// <summary>
/// NOTE(art): placeholder. The mark a boss in a hero's body wears until its boss art exists: a small triangle
/// in danger red over its head, the one BOSS PumpKing has worn since v0.10.11. A run begun in a realm as its
/// own hero meets that hero's mirror at the capital, two of one fighter on one field, and a fighter must read
/// first (RealmStyleBible §2.6). BOSS Pomegraknight wore it from v0.19.0; since v0.19.3 every hero's boss
/// draws it from here.
/// </summary>
public static class BossMark
{
    /// <summary>The mark's top this far over the head, whatever the boss's size.</summary>
    public const float GapM = 1.2f;

    /// <summary>Draws the mark from inside <paramref name="body"/>'s own <c>_Draw</c>. The body's space is
    /// scaled by its size (<paramref name="bodyScale"/>); that is undone here, so the mark keeps its size on
    /// screen and its gap over the head. <paramref name="headM"/> is the head's height over the body's
    /// origin before it is scaled: 1 m for a 2 m hero whose origin is its centre.</summary>
    public static void Draw(CanvasItem body, float bodyScale, float headM = 1f)
    {
        float s = Mathf.Max(0.01f, bodyScale);
        float top = -Units.Px(headM) - Units.Px(GapM) / s;
        Vector2[] mark = { new(-Units.ViewPx(9f) / s, top), new(Units.ViewPx(9f) / s, top), new(0f, top + Units.ViewPx(14f) / s) };
        body.DrawColoredPolygon(mark, new Color("#D8323A"));
        body.DrawPolyline(new[] { mark[0], mark[1], mark[2], mark[0] }, new Color("#FFF1A8"), 1.5f / s, antialiased: true);
    }
}
