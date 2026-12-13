namespace Fableland.Obstacles;

using System.Collections.Generic;
using Godot;
using Fableland.Data;
using Fableland.Map;

/// <summary>
/// The haunted vine (KingdomOfHorror.gdd §5.2): the map sets its root, direction, length, thickness
/// (1–3 m), speed (slow, medium, fast) and whether it is grown; it grows along its direction until it
/// meets solid ground or its full length. Its pumpkins grow on its body.
///
/// It is one of a family of four by height (§5.2a, <see cref="HauntedVineFamily"/>): the bush, the
/// briar, this vine and the great vine, each its own plant with its own numbers and its own pictures.
/// A map's length decides which one a vine is (<see cref="HauntedVines.For"/>); this class is the
/// middle one and the body of them all, and its three subclasses only name their plant
/// (<see cref="Plant"/>).
///
/// Its look is painted (<see cref="ObstacleArt"/>): a sprout, a young plant and a grown one, and the
/// growth between them. Each plant is drawn only over its own span of lengths, so its picture is
/// sized by its length and widened or slimmed a little toward its thickness, and never mirrored.
/// </summary>
public partial class HauntedVine : HauntedObstacle
{
    /// <summary>Which plant of the family this body is: its numeric file and its pictures.</summary>
    public virtual VinePlant Plant => HauntedVineFamily.Vine;

    protected override string NumbersPath => Plant.NumbersPath;
    protected override HauntedVineNumbers LoadNumbers() => Balance.Load<HauntedVineNumbers>(NumbersPath);

    protected override float FullLengthPx => Units.Px(Mathf.Clamp(Spec.LengthM, N.Body.MinLengthM, N.Body.MaxLengthM));
    protected override float BodyThicknessPx => Units.Px(Mathf.Clamp(Spec.ThicknessM, N.Body.MinThicknessM, N.Body.MaxThicknessM));
    protected override bool StartsGrown => Spec.Grown;

    protected override float BaseGrowSpeedPx => Units.Px(Spec.Speed switch
    {
        GrowthSpeed.Slow => N.Growth.SlowMps,
        GrowthSpeed.Fast => N.Growth.FastMps,
        _ => N.Growth.MediumMps,
    });

    /// <summary>Somewhere along its grown body, nearer the tip than the root.</summary>
    protected override Vector2 PumpkinSpot(DetRandom rng)
    {
        float along = GrownPx * (0.35f + 0.65f * (float)rng.NextDouble());
        float across = ThicknessPx * 0.5f * ((float)rng.NextDouble() - 0.5f);
        Vector2 step = StepVector;
        return GlobalPosition + step * along + new Vector2(-step.Y, step.X) * across;
    }

    // ── Its look ─────────────────────────────────────────────────────────────────────────
    /// <summary>Its plant's pictures, or null before their import (it is then drawn plain).</summary>
    public ObstacleArt Art => ObstacleArt.For(Plant.Id, Plant.ArtStem);

    /// <summary>The plant that stands beside it when its body is too thick for one (a gate's vine,
    /// 3 m): the next smaller of its family, so the two are different plants and neither is the
    /// other turned over. The smallest stands beside another of its own.</summary>
    public VinePlant Companion
    {
        get
        {
            VinePlant before = null;
            foreach (VinePlant plant in HauntedVineFamily.Plants)
            {
                if (plant.Id == Plant.Id) break;
                before = plant;
            }
            return before ?? Plant;
        }
    }

    // Cut down and resting: its sprout, gone dull.
    private static readonly Color Resting = new(0.5f, 0.45f, 0.56f);
    // How far a picture may be slimmed or widened to meet the body's thickness. Each plant is drawn
    // only over its own span of lengths (until the family one vine met every length, 0.6 to 1.6), so
    // a quarter either way is enough: a 1 m body is its own thickness near the middle of each span.
    private const float SlimmestAcross = 0.75f;
    private const float WidestAcross = 1.35f;
    // A body thicker than this many of its picture's own stem is two plants side by side, each
    // taking this share of the thickness, this far (of the thickness) either side of the middle.
    private const float TwoPlantsFrom = 2.1f;
    private const float PairShare = 0.58f;
    private const float PairApart = 0.24f;
    // The second of a pair is a little behind the first as they grow, and when it is the same plant
    // (the smallest has no smaller one) a little smaller.
    private const float PairLag = 0.93f;
    private const float TwinSize = 0.86f;

    /// <summary>One plant of its picture: which plant, how far to the side of its root (px, across
    /// its growth), the length it is sized for and the thickness its stem meets (px), and how much
    /// of that length has grown.</summary>
    public readonly record struct PlantLook(VinePlant Plant, float AsidePx, float LookPx, float ThicknessPx, float Share);

    /// <summary>The length its picture is sized for, px: as far as this growth can go (a vine under a
    /// ceiling is a whole small plant, never a cropped tall one); at rest, what it reached.</summary>
    public float LookPx
    {
        get
        {
            float look = Stage switch
            {
                Phase.Standing => GrownPx,
                Phase.Growing => Mathf.Max(ReachPx, GrownPx),
                _ => ReachPx > 0f ? ReachPx : FullPx,
            };
            return Mathf.Max(look, Units.Px(1f));
        }
    }

    /// <summary>What it is drawn as now: one plant, or two side by side when its body is too thick
    /// for one at its full length — itself, and before it (drawn first, so behind) its
    /// <see cref="Companion"/>. No plant is ever drawn mirrored (the owner, 2026-12-13: "不要用一个翻来覆去的做").</summary>
    public IReadOnlyList<PlantLook> Looks()
    {
        float look = LookPx;
        float share = GrownPx / look;
        ObstacleArt art = Art;
        bool pair = art != null && FullPx > 0f && ThicknessPx / (art.ColumnShare * FullPx) > TwoPlantsFrom;
        if (!pair) return new[] { new PlantLook(Plant, 0f, look, ThicknessPx, share) };
        VinePlant companion = Companion;
        bool twin = companion.Id == Plant.Id;
        return new[]
        {
            new PlantLook(companion, ThicknessPx * PairApart, look * (twin ? TwinSize : 1f), ThicknessPx * PairShare, share * PairLag),
            new PlantLook(Plant, -ThicknessPx * PairApart, look, ThicknessPx * PairShare, share),
        };
    }

    /// <summary>What of a plant's pictures is on show at <paramref name="share"/> of its growth: a
    /// still (0 its sprout, 2 the grown plant; <c>Frame</c> −1) or a frame of the growth (<c>Still</c> −1).</summary>
    public (int Still, int Frame) Shown(ObstacleArt art, float share)
    {
        if (Stage == Phase.Standing || (Stage == Phase.Waiting && StartsGrown)) return (2, -1);
        if (Stage == Phase.Growing && share > art.Share[0] + 0.004f) return (-1, art.FrameFor(share));
        return (0, -1);                                          // a sprout: waiting, just begun, or cut down
    }

    public override void _Draw()
    {
        if (Art == null)
        {
            DrawPlain();
            return;
        }
        float turn = StepVector.Angle() + Mathf.Pi * 0.5f;       // painted growing up
        Color tint = Stage == Phase.Stump ? Resting : FlashModulate;
        foreach (PlantLook look in Looks())
        {
            ObstacleArt art = ObstacleArt.For(look.Plant.Id, look.Plant.ArtStem) ?? Art;
            float across = Mathf.Clamp(look.ThicknessPx / (art.ColumnShare * look.LookPx), SlimmestAcross, WidestAcross);
            DrawSetTransform(new Vector2(look.AsidePx, 0f).Rotated(turn), turn, Vector2.One);
            (int still, int frame) = Shown(art, look.Share);
            if (frame >= 0) art.DrawFrame(this, frame, look.LookPx, across, tint);
            else
            {
                art.DrawStill(this, still, look.LookPx, across, tint);
                if (still == 2 && SettleNow > 0f) art.DrawFrame(this, art.Frames - 1, look.LookPx, across, new Color(tint, SettleNow));
            }
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    // ── Its plain look: the shape code draws when the art is not in the project ──────────
    private static readonly Color Stem = new("#1E4A2A");
    private static readonly Color StemLight = new("#2F6E3E");
    private static readonly Color StemDark = new("#0D2214");
    private static readonly Color Thorn = new("#FF2EB8");
    private static readonly Color StumpFace = new("#7FA05A");

    private void DrawPlain()
    {
        float t = ThicknessPx;
        Vector2 step = StepVector;
        var side = new Vector2(-step.Y, step.X);
        if (Stage == Phase.Stump || (Stage == Phase.Waiting && !StartsGrown) || GrownPx < Units.Px(0.15f))
        {
            // A stump (or a sprout not yet up): a short stub with its cut face.
            float stub = Mathf.Min(Units.Px(0.35f), t * 0.4f);
            Rect2 box = LocalBox(stub);
            DrawRect(box, Stage == Phase.Stump ? StemDark : Stem);
            DrawLine(step * stub + side * t * 0.45f, step * stub - side * t * 0.45f, Stage == Phase.Stump ? StumpFace : Thorn, Units.ViewPx(2f));
            return;
        }
        float length = Stage == Phase.Waiting ? FullPx : GrownPx;
        // Its tip is part of its length: it never pokes into the rock it stopped on.
        float tip = Mathf.Min(Mathf.Min(t * 0.6f, Units.Px(0.8f)), length * 0.3f);
        float stem = length - tip;
        Rect2 body = LocalBox(stem);
        DrawRect(body, Stem);
        // A lighter stripe down its middle, and a dark edge.
        Rect2 stripe = body;
        if (step.X == 0f) stripe = new Rect2(stripe.Position.X + t * 0.3f, stripe.Position.Y, t * 0.18f, stripe.Size.Y);
        else stripe = new Rect2(stripe.Position.X, stripe.Position.Y + t * 0.3f, stripe.Size.X, t * 0.18f);
        DrawRect(stripe, StemLight);
        DrawRect(body, StemDark, false, Units.ViewPx(2f));

        // Thorns out of both sides, staggered, every ~0.35 m.
        float gap = Units.Px(0.7f);
        float spike = Mathf.Min(Units.Px(0.45f), t * 0.4f + Units.Px(0.1f));
        int n = 0;
        for (float a = gap * 0.5f; a < stem - Units.Px(0.2f); a += gap * 0.5f, n++)
        {
            float s = n % 2 == 0 ? 1f : -1f;
            Vector2 baseMid = step * a + side * s * t * 0.5f;
            Vector2 point = baseMid + side * s * spike + step * spike * 0.35f;
            DrawColoredPolygon(new[] { baseMid - step * spike * 0.35f, baseMid + step * spike * 0.35f, point }, Thorn);
        }
        // Its tip: a point the way it grows, with a magenta bud.
        Vector2 neck = step * stem;
        DrawColoredPolygon(new[] { neck + side * t * 0.5f, neck - side * t * 0.5f, step * length }, Stem);
        DrawCircle(neck + step * tip * 0.35f, Mathf.Max(Units.ViewPx(2f), t * 0.08f), Thorn);

        if (FlashNow.A > 0f) DrawRect(LocalBox(length), FlashNow);
    }
}
