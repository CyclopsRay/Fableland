namespace Fableland.Obstacles;

using Godot;
using Fableland.Data;
using Fableland.Map;

/// <summary>
/// The haunted vine (KingdomOfHorror.gdd §5.2): the map sets its root, direction, length (2–12 m),
/// thickness (1–3 m), speed (slow, medium, fast) and whether it is grown; it grows along its
/// direction until it meets solid ground or its full length. Its pumpkins grow on its body. Its
/// look is painted (<see cref="ObstacleArt"/>): a sprout, a young vine and a grown one, and the
/// growth between them. A map sets a vine's length and thickness freely and the painted vine has
/// one shape, so its picture is sized by its length and widened or slimmed toward its thickness.
/// </summary>
public partial class HauntedVine : HauntedObstacle
{
    protected override string NumbersPath => HauntedVineNumbers.Path;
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
    private static ObstacleArt Art => ObstacleArt.For("HauntedVine", "vine");
    // Cut down and resting: its sprout, gone dull.
    private static readonly Color Resting = new(0.5f, 0.45f, 0.56f);
    // How far its picture may be slimmed or widened to meet the body's thickness; wider than
    // that and it is two stems side by side, the second the first turned over. The settled look's
    // vine (v0.17.23) is stouter for its height than the first one (its stem is 0.19 of its height
    // across, not 0.14), so a 1 m vine is slimmed further to stay inside its body.
    private const float SlimmestAcross = 0.6f;
    private const float WidestAcross = 1.6f;
    private const float TwoStemsFrom = 2.1f;

    public override void _Draw()
    {
        ObstacleArt art = Art;
        if (art == null)
        {
            DrawPlain();
            return;
        }
        // The length its picture is sized for: as far as this growth can go; at rest, what it reached.
        float look = Stage switch
        {
            Phase.Standing => GrownPx,
            Phase.Growing => Mathf.Max(ReachPx, GrownPx),
            _ => ReachPx > 0f ? ReachPx : FullPx,
        };
        look = Mathf.Max(look, Units.Px(1f));
        float want = ThicknessPx / (art.ColumnShare * look);
        int stems = want > TwoStemsFrom ? 2 : 1;
        float across = Mathf.Clamp(stems > 1 ? want * 0.58f : want, SlimmestAcross, WidestAcross);
        float apart = stems > 1 ? ThicknessPx * 0.24f : 0f;
        float turn = StepVector.Angle() + Mathf.Pi * 0.5f;       // painted growing up
        bool grownAtStart = Stage == Phase.Waiting && StartsGrown;
        float share = look > 0f ? GrownPx / look : 0f;
        Color tint = Stage == Phase.Stump ? Resting : FlashModulate;

        for (int i = 0; i < stems; i++)
        {
            float side = stems > 1 ? (i == 0 ? -1f : 1f) : 0f;
            // One vine in two is turned over, so a row of them is not one picture repeated.
            bool over = stems > 1 ? i == 1 : (Mathf.PosMod(Mathf.RoundToInt(GlobalPosition.X / Units.Px(1f)), 2) == 1);
            DrawSetTransform(new Vector2(side * apart, 0f).Rotated(turn), turn, new Vector2(over ? -1f : 1f, 1f));
            float lag = i == 1 ? 0.93f : 1f;                     // the second stem a little behind the first
            if (Stage == Phase.Standing || grownAtStart)
            {
                art.DrawStill(this, 2, look, across, tint);
                if (SettleNow > 0f) art.DrawFrame(this, art.Frames - 1, look, across, new Color(tint, SettleNow));
            }
            else if (Stage == Phase.Growing && share * lag > art.Share[0] + 0.004f)
                art.DrawFrame(this, art.FrameFor(share * lag), look, across, tint);
            else
                art.DrawStill(this, 0, look, across, tint);      // a sprout: waiting, just begun, or cut down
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
