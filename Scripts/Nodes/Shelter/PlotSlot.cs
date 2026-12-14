using System;
using Godot;
using Fableland.Run;

namespace Fableland.Shelter;

/// <summary>
/// One plot of a plantation as its slot shows it (ITEMS.gdd §4.3; NODES §5.0): what was sown, how many
/// days it still needs and how many it needs in all. The view of a <see cref="PlotState"/>: the station
/// in the room and the plantation's panel draw the same slot from it.
/// </summary>
public readonly record struct PlotView(string DefId, int DaysLeft, int DaysTotal)
{
    public bool Empty => string.IsNullOrEmpty(DefId);
    public bool Ripe => !Empty && DaysLeft <= 0;

    /// <summary>How far along: 0 just sown, 1 ripe.</summary>
    public float Growth => Empty ? 0f : DaysTotal <= 0 ? 1f : Math.Clamp(1f - (float)DaysLeft / DaysTotal, 0f, 1f);

    /// <summary>The days it has grown so far.</summary>
    public int DaysGrown => Empty ? 0 : Math.Clamp(DaysTotal - DaysLeft, 0, Math.Max(0, DaysTotal));

    public static PlotView Of(PlotState plot) =>
        plot == null || plot.Empty ? default
        : new PlotView(plot.DefId, Math.Max(0, plot.DaysLeft),
            ItemLedger.Harvests.TryGetValue(plot.DefId, out (int Days, string Fruit, int Count) harvest) ? harvest.Days : Math.Max(1, plot.DaysLeft));

    public static PlotView[] Of(PlotState[] plots)
    {
        var views = new PlotView[plots?.Length ?? 0];
        for (int i = 0; i < views.Length; i++) views[i] = Of(plots[i]);
        return views;
    }

    /// <summary>That many empty slots: a plantation with no run to read.</summary>
    public static PlotView[] Bare(int count) => new PlotView[Math.Max(0, count)];
}

/// <summary>
/// Draws a plantation's slot (NODES §5.0; the owner, 2026-12-14: "Plantation visual needs to change to
/// real slots, horizontally aligned"): a framed box with earth in its foot. Empty, it shows a hollow in
/// the earth and the dashed outline of a seed with a plus in it: a place to put one. Planted, it shows
/// what grows, as tall as it has come, and a row of pips, one for each day it needs, filled for each day
/// it has had. Ripe, the plant bears its fruit and the slot glows. One painter for the station in the
/// room and for the panel, so the two can never disagree; every size is a share of the box, so it draws
/// in the room's metres and in the panel's pixels alike. TODO(art): the frame and the three crops.
/// </summary>
public static class PlotSlotPainter
{
    private static readonly Color Wood = new(0.45f, 0.30f, 0.18f);
    private static readonly Color DarkWood = new(0.28f, 0.18f, 0.11f);
    private static readonly Color Earth = new(0.36f, 0.24f, 0.14f);
    private static readonly Color EarthLight = new(0.47f, 0.33f, 0.20f);
    private static readonly Color Hollow = new(0.13f, 0.09f, 0.06f);
    private static readonly Color Chalk = new(0.93f, 0.88f, 0.70f);
    private static readonly Color Gold = new(1f, 0.86f, 0.45f);

    /// <summary>How a crop is drawn: its leaf, its fruit, and whether it is a mushroom (a stalk and caps)
    /// or a plant (a stem, leaves and fruit).</summary>
    private readonly record struct Crop(Color Leaf, Color Fruit, bool Mushroom, bool Feathery);

    private static Crop CropOf(string defId) => defId switch
    {
        "rotten_mushroom" => new Crop(new Color(0.86f, 0.82f, 0.72f), new Color(0.66f, 0.36f, 0.74f), true, false),
        "pixolotls_wish" => new Crop(new Color(0.32f, 0.64f, 0.58f), new Color(0.98f, 0.64f, 0.78f), false, true),
        "pome_seed" => new Crop(new Color(0.35f, 0.62f, 0.25f), new Color(0.86f, 0.20f, 0.22f), false, false),
        _ => new Crop(new Color(0.35f, 0.62f, 0.25f), new Color(0.95f, 0.78f, 0.30f), false, false),
    };

    /// <summary>The slot's inside: the box without its frame.</summary>
    public static Rect2 Inside(Rect2 box) => box.Grow(-box.Size.X * 0.07f);

    /// <summary>The earth in the slot's foot.</summary>
    public static Rect2 EarthOf(Rect2 box)
    {
        Rect2 inside = Inside(box);
        float height = inside.Size.Y * 0.24f;
        return new Rect2(inside.Position.X, inside.End.Y - height, inside.Size.X, height);
    }

    /// <summary>Draws the slot in <paramref name="box"/>. <paramref name="stroke"/> is a thin line's width in
    /// the caller's space; <paramref name="time"/> moves a ripe slot's glow (0 holds it still).</summary>
    public static void Draw(CanvasItem on, Rect2 box, PlotView plot, float stroke, float time = 0f)
    {
        Rect2 inside = Inside(box);
        Rect2 earth = EarthOf(box);
        float unit = box.Size.X;

        // The frame: a box of planks, a darker board behind.
        on.DrawRect(box, plot.Empty ? DarkWood : Wood);
        on.DrawRect(inside, plot.Ripe ? new Color(0.27f, 0.22f, 0.11f) : plot.Empty ? new Color(0.15f, 0.12f, 0.10f) : new Color(0.19f, 0.18f, 0.14f));
        if (plot.Ripe)
        {
            float breath = 0.75f + 0.25f * Mathf.Sin(time * 2.4f);
            on.DrawCircle(new Vector2(inside.GetCenter().X, earth.Position.Y - inside.Size.Y * 0.36f), unit * 0.36f, new Color(Gold, 0.20f * breath));
        }

        // The earth, with a lighter crust.
        on.DrawRect(earth, Earth);
        on.DrawRect(new Rect2(earth.Position, new Vector2(earth.Size.X, earth.Size.Y * 0.22f)), EarthLight);

        Vector2 foot = new(inside.GetCenter().X, earth.Position.Y + earth.Size.Y * 0.12f);
        float room = earth.Position.Y - inside.Position.Y;     // the air above the earth
        if (plot.Empty) DrawEmpty(on, foot, inside, room, unit, stroke);
        else DrawCrop(on, CropOf(plot.DefId), foot, room, unit, plot.Growth, plot.Ripe, stroke);

        DrawPips(on, earth, plot, unit, stroke);
        on.DrawRect(box, plot.Ripe ? Gold : plot.Empty ? new Color(Chalk, 0.55f) : DarkWood, false, stroke);
    }

    /// <summary>A place to put a seed: a hollow in the earth, and over it the dashed outline of a seed with
    /// a plus in it.</summary>
    private static void DrawEmpty(CanvasItem on, Vector2 foot, Rect2 inside, float room, float unit, float stroke)
    {
        DrawEllipse(on, foot, unit * 0.17f, unit * 0.05f, Hollow);
        var middle = new Vector2(foot.X, inside.Position.Y + room * 0.50f);
        float wide = unit * 0.17f, tall = unit * 0.23f;
        const int dashes = 12;
        for (int i = 0; i < dashes; i++)
        {
            float from = Mathf.Tau * i / dashes, to = from + Mathf.Tau / dashes * 0.58f;
            on.DrawLine(SeedPoint(middle, wide, tall, from), SeedPoint(middle, wide, tall, to), new Color(Chalk, 0.9f), stroke);
        }
        float arm = unit * 0.07f;
        on.DrawLine(middle - new Vector2(arm, 0f), middle + new Vector2(arm, 0f), Chalk, stroke * 1.25f);
        on.DrawLine(middle - new Vector2(0f, arm), middle + new Vector2(0f, arm), Chalk, stroke * 1.25f);
    }

    /// <summary>A point on a seed's outline: an egg, pointed at its top.</summary>
    private static Vector2 SeedPoint(Vector2 middle, float wide, float tall, float angle)
    {
        float up = -Mathf.Cos(angle);                       // 1 at the top, −1 at the foot
        float pinch = 1f - 0.35f * Mathf.Max(0f, up);       // narrower toward the tip
        return middle + new Vector2(Mathf.Sin(angle) * wide * pinch, -up * tall);
    }

    private static void DrawCrop(CanvasItem on, Crop crop, Vector2 foot, float room, float unit, float growth, bool ripe, float stroke)
    {
        // Just sown, a shoot already shows; ripe, it fills the slot's air.
        float height = room * Mathf.Lerp(0.22f, 0.80f, growth);
        var top = foot - new Vector2(0f, height);
        if (crop.Mushroom)
        {
            // A stalk and a cap; ripe, two more beside it.
            float cap = unit * Mathf.Lerp(0.09f, 0.21f, growth);
            DrawMushroom(on, crop, foot, height, cap);
            if (ripe)
            {
                DrawMushroom(on, crop, foot + new Vector2(-unit * 0.24f, 0f), height * 0.58f, cap * 0.68f);
                DrawMushroom(on, crop, foot + new Vector2(unit * 0.25f, 0f), height * 0.70f, cap * 0.76f);
            }
            return;
        }

        on.DrawLine(foot, top, crop.Leaf.Darkened(0.15f), Mathf.Max(stroke * 1.5f, unit * 0.035f));
        // Leaves in pairs up the stem: one pair to start with, three when it is grown.
        int pairs = 1 + Mathf.FloorToInt(growth * 2.01f);
        for (int i = 0; i < pairs; i++)
        {
            float at = (i + 1f) / (pairs + 0.6f);
            Vector2 joint = foot.Lerp(top, at);
            float reach = unit * Mathf.Lerp(0.20f, 0.11f, at) * Mathf.Lerp(0.6f, 1f, growth);
            foreach (float side in new[] { -1f, 1f })
                DrawLeaf(on, joint, new Vector2(side * reach, -reach * (crop.Feathery ? 0.9f : 0.45f)), crop.Leaf, crop.Feathery);
        }
        if (!ripe)
        {
            on.DrawCircle(top, unit * 0.035f, crop.Leaf.Lightened(0.25f));     // the bud
            return;
        }
        // Its fruit: at the top, and one on each side under it.
        float fruit = unit * 0.085f;
        foreach (Vector2 at in new[] { top, top + new Vector2(-unit * 0.15f, unit * 0.13f), top + new Vector2(unit * 0.16f, unit * 0.11f) })
        {
            if (crop.Feathery)
            {
                DrawLeaf(on, at + new Vector2(0f, fruit), new Vector2(unit * 0.03f, -fruit * 3.0f), crop.Fruit, true);
                continue;
            }
            on.DrawCircle(at, fruit, crop.Fruit);
            on.DrawCircle(at - new Vector2(fruit * 0.3f, fruit * 0.3f), fruit * 0.28f, crop.Fruit.Lightened(0.45f));
        }
    }

    private static void DrawMushroom(CanvasItem on, Crop crop, Vector2 foot, float height, float cap)
    {
        var top = foot - new Vector2(0f, height);
        on.DrawLine(foot, top, crop.Leaf, cap * 0.55f);
        // The cap: a dome, flat underneath.
        const int steps = 10;
        var dome = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float angle = Mathf.Pi * i / steps;
            dome[i] = top + new Vector2(-Mathf.Cos(angle) * cap, -Mathf.Sin(angle) * cap * 0.85f);
        }
        on.DrawColoredPolygon(dome, crop.Fruit);
        on.DrawCircle(top + new Vector2(-cap * 0.35f, -cap * 0.42f), cap * 0.14f, crop.Fruit.Lightened(0.55f));
        on.DrawCircle(top + new Vector2(cap * 0.30f, -cap * 0.30f), cap * 0.10f, crop.Fruit.Lightened(0.55f));
    }

    /// <summary>A leaf from a joint to a tip: a lens (broad) or a blade (a feather's).</summary>
    private static void DrawLeaf(CanvasItem on, Vector2 joint, Vector2 reach, Color colour, bool blade)
    {
        Vector2 tip = joint + reach;
        Vector2 across = reach.Orthogonal().Normalized() * reach.Length() * (blade ? 0.16f : 0.30f);
        Vector2 middle = joint.Lerp(tip, 0.5f);
        on.DrawColoredPolygon(new[] { joint, middle + across, tip, middle - across }, colour);
    }

    /// <summary>One pip for each day the crop needs, across the earth's foot: filled for each day it has
    /// had, gold once it is ripe. More than eight days share eight pips.</summary>
    private static void DrawPips(CanvasItem on, Rect2 earth, PlotView plot, float unit, float stroke)
    {
        if (plot.Empty || plot.DaysTotal <= 0) return;
        int pips = Math.Min(plot.DaysTotal, 8);
        int filled = plot.Ripe ? pips : Mathf.FloorToInt(plot.Growth * pips + 0.001f);
        float gap = earth.Size.X / (pips + 1f);
        float y = earth.Position.Y + earth.Size.Y * 0.66f;
        float radius = Mathf.Min(unit * 0.035f, gap * 0.32f);
        for (int i = 0; i < pips; i++)
        {
            var at = new Vector2(earth.Position.X + gap * (i + 1), y);
            on.DrawCircle(at, radius, Hollow);
            if (i < filled) on.DrawCircle(at, radius * 0.72f, plot.Ripe ? Gold : new Color(0.56f, 0.82f, 0.40f));
            else on.DrawArc(at, radius * 0.72f, 0f, Mathf.Tau, 12, new Color(Chalk, 0.5f), Mathf.Max(1f, stroke * 0.5f));
        }
    }

    private static void DrawEllipse(CanvasItem on, Vector2 middle, float wide, float tall, Color colour)
    {
        const int steps = 16;
        var points = new Vector2[steps];
        for (int i = 0; i < steps; i++)
        {
            float angle = Mathf.Tau * i / steps;
            points[i] = middle + new Vector2(Mathf.Cos(angle) * wide, Mathf.Sin(angle) * tall);
        }
        on.DrawColoredPolygon(points, colour);
    }
}

/// <summary>A plantation's slot in a panel: the painter's slot, at whatever size its row gives it.</summary>
public partial class PlotSlotView : Control
{
    private PlotView _plot;
    private float _time;

    /// <summary>What it shows now.</summary>
    public PlotView Plot
    {
        get => _plot;
        set
        {
            _plot = value;
            SetProcess(value.Ripe);     // only a ripe slot moves (its glow)
            QueueRedraw();
        }
    }

    public PlotSlotView()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetProcess(false);
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw() => PlotSlotPainter.Draw(this, new Rect2(Vector2.Zero, Size), _plot, 2f, _time);
}
