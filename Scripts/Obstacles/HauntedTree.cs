namespace Fableland.Obstacles;

using Godot;
using Fableland.Data;
using Fableland.Map;

/// <summary>
/// The haunted tree (KingdomOfHorror.gdd §5.3): the haunted vine with a tree's body. Tall from the
/// start — its trunk (2 m by 8 m, its file's) blocks the way; its crown is only picture — with more
/// health and a longer rest, and cut down it rises again over its file's time. It always stands up
/// from its root; the map's length, thickness, speed and direction are a vine's and it ignores
/// them. Its pumpkins hang in its crown. Its look until the art lands: a trunk with two magenta eyes.
/// </summary>
public partial class HauntedTree : HauntedObstacle
{
    private HauntedTreeNumbers Tree => (HauntedTreeNumbers)N;

    protected override string NumbersPath => HauntedTreeNumbers.Path;
    protected override HauntedVineNumbers LoadNumbers() => Balance.Load<HauntedTreeNumbers>(NumbersPath);

    public override GrowDirection Direction => GrowDirection.Up;
    protected override float FullLengthPx => Units.Px(Tree.Trunk.HeightM);
    protected override float BodyThicknessPx => Units.Px(Tree.Trunk.WidthM);
    protected override bool StartsGrown => true;
    protected override float BaseGrowSpeedPx => FullLengthPx / Tree.Trunk.RiseSec;

    // The crown is picture: how big it is drawn, from the trunk's width.
    private float CrownRadius => ThicknessPx * 0.95f;
    private Vector2 CrownCentre(float height) => new(0f, -height - CrownRadius * 0.35f);

    protected override Vector2 PumpkinSpot(DetRandom rng)
    {
        float a = (float)rng.NextDouble() * Mathf.Tau;
        float r = CrownRadius * 0.7f * Mathf.Sqrt((float)rng.NextDouble());
        return GlobalPosition + CrownCentre(GrownPx) + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * r;
    }

    // ── Its look (code, until the lead's art lands) ──────────────────────────────────────
    private static readonly Color Bark = new("#3B2717");
    private static readonly Color BarkDark = new("#1C120A");
    private static readonly Color Crown = new("#24183A");
    private static readonly Color CrownLight = new("#3A2A5C");
    private static readonly Color Eye = new("#FF2EB8");
    private static readonly Color EyeCore = new("#FFD6F2");

    public override void _Draw()
    {
        float w = ThicknessPx;
        if (Stage == Phase.Stump)
        {
            Rect2 stump = LocalBox(Units.Px(0.5f));
            DrawRect(stump, Bark);
            DrawRect(stump, BarkDark, false, Units.ViewPx(2f));
            DrawLine(new Vector2(-w * 0.4f, -Units.Px(0.5f)), new Vector2(w * 0.4f, -Units.Px(0.5f)), new Color("#C9A46A"), Units.ViewPx(2.5f));
            return;
        }
        float height = Stage == Phase.Waiting ? FullPx : GrownPx;
        if (height < 1f) return;
        float grown = FullPx > 0f ? Mathf.Clamp(height / FullPx, 0f, 1f) : 1f;

        // The crown behind the trunk's top: only picture.
        float r = CrownRadius * Mathf.Lerp(0.3f, 1f, grown);
        Vector2 c = CrownCentre(height);
        DrawCircle(c + new Vector2(-r * 0.55f, r * 0.15f), r * 0.75f, Crown);
        DrawCircle(c + new Vector2(r * 0.55f, r * 0.1f), r * 0.8f, Crown);
        DrawCircle(c + new Vector2(0f, -r * 0.3f), r * 0.85f, CrownLight);

        Rect2 trunk = LocalBox(height);
        DrawRect(trunk, Bark);
        for (int i = 1; i < 4; i++)
        {
            float x = -w * 0.5f + w * i / 4f;
            DrawLine(new Vector2(x, -height * 0.05f), new Vector2(x + w * 0.04f * (i - 2), -height * 0.9f), BarkDark, Units.ViewPx(1.5f));
        }
        DrawRect(trunk, BarkDark, false, Units.ViewPx(2f));

        // Two magenta eyes high on the trunk.
        if (height > Units.Px(1.5f))
        {
            float y = -height + Mathf.Min(Units.Px(1.4f), height * 0.3f);
            foreach (float s in new[] { -1f, 1f })
            {
                var at = new Vector2(s * w * 0.22f, y);
                DrawCircle(at, w * 0.13f, Eye);
                DrawCircle(at + new Vector2(0f, -w * 0.02f), w * 0.05f, EyeCore);
            }
        }
        if (FlashNow.A > 0f) DrawRect(trunk, FlashNow);
    }
}
