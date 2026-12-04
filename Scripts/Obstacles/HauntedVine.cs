namespace Fableland.Obstacles;

using Godot;
using Fableland.Data;
using Fableland.Map;

/// <summary>
/// The haunted vine (KingdomOfHorror.gdd §5.2): the map sets its root, direction, length (2–12 m),
/// thickness (1–3 m), speed (slow, medium, fast) and whether it is grown; it grows along its
/// direction until it meets solid ground or its full length. Its pumpkins grow on its body. Its
/// look until the art lands (§11): a thick thorny stem in dark green with hot magenta thorns, drawn
/// by code.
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

    // ── Its look (code, until the lead's art lands) ──────────────────────────────────────
    private static readonly Color Stem = new("#1E4A2A");
    private static readonly Color StemLight = new("#2F6E3E");
    private static readonly Color StemDark = new("#0D2214");
    private static readonly Color Thorn = new("#FF2EB8");
    private static readonly Color StumpFace = new("#7FA05A");

    public override void _Draw()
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
