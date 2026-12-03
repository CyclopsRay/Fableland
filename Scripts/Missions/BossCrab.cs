using Godot;
using Fableland.Data;

namespace Fableland.Missions;

/// <summary>
/// Placeholder boss (S3): the crab, enlarged — HP ×8, twice the size, and beefier contact. Real
/// boss kits (FOES §8) are TBD; this keeps the LV4/LV6 fight structurally real (boss HP bar,
/// timer, victory/permadeath) until then. Still a CrabFoe, so at level 4+ it keeps Soft Shell /
/// Jump / spawn-on-death from its base (adds flavor to the placeholder).
///
/// <b>The look is the crab's own, at <see cref="SizeScale"/></b> (the owner, 2026-11-28: "just
/// enlarge the crab for now. BOSS look is not a priority"). <c>BossCrab.tscn</c> is written by
/// <c>Tools/foe_art/build_foes.py</c> from the crab's entry — the same sheet, the same clips, the
/// same body — and this class scales the whole node, so the picture, the collision box, the
/// reach of its bite and the circle a blow must touch all grow by the one factor.
/// </summary>
public partial class BossCrab : CrabFoe
{
    /// <summary>Its file (<c>Bosses/BossCrab.json</c>, basedOn the crab's): the base plays its body —
    /// the crab's, with its own contact knockback and stun — and the crab reads its sight interval.</summary>
    protected override string NumbersPath => BossCrabNumbers.Path;
    protected override CrabNumbers ReadNumbers() => Balance.Load<BossCrabNumbers>(NumbersPath);
    private BossCrabBlock Boss => ((BossCrabNumbers)N).Boss;

    /// <summary>How many crabs tall and wide the boss is. One number: sprite, collision
    /// (<see cref="Node2D.Scale"/>), <c>ContactRange</c> and <c>HitRadius</c>.</summary>
    public float SizeScale => Boss.SizeMult;

    public override string FeedbackId => "boss_crab";

    protected override void InitFoe()
    {
        base.InitFoe();
        BaseHP *= Boss.HpMult;     // boss bulk (applied before Init scales by foe level)
        ContactRange *= SizeScale; // its hit shape: the crab's reach, enlarged with it
        HitRadius *= SizeScale;    // its hurt shape: the crab's circle, enlarged with it
    }

    public override void _Ready()
    {
        base._Ready();
        Scale = new Vector2(SizeScale, SizeScale);   // the picture and the collision box together
    }
}
