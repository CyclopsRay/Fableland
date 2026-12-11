namespace Fableland.MapCreation.Runtime;

using Godot;
using Fableland.Liquids;

/// <summary>
/// `spout` — a mouth that pours one of the map's liquids (Liquids.gdd §8.2, v0.20): a spring, a pipe, the head of a
/// fall. Where a lava machine (<see cref="LavaTrapBehaviour"/>) is a trap with a telegraph, a spout only pours: it is
/// how a map has FLOWING water, acid or lava. Its pivot is its mouth; the stream leaves at <c>spoutMps</c>,
/// <c>spoutDeg</c> below the way it faces (90: straight down; a FlipX copy pours the other way), <c>flowM2PerSec</c>
/// of its <c>liquid</c> a second. With <c>onSec</c> and <c>offSec</c> it pours on a clock (a copy's
/// <c>delaySec</c> shifts it); with either at 0 it never stops. It runs on the fight's clock, as the machines do.
/// The kind's behaviour entry holds the defaults; a placed object's props of the same names override them.
/// </summary>
public partial class SpoutBehaviour : Node
{
    public const string Type = "spout";

    private readonly MapBehaviourContext _ctx;
    private int _source = -1;
    private double _time;

    public string Liquid { get; }
    public float FlowM2PerSec { get; }
    public float OnSec { get; }
    public float OffSec { get; }
    public float DelaySec { get; }
    public Vector2 Mouth { get; }
    /// <summary>The stream's velocity as it leaves (px/s).</summary>
    public Vector2 Leaving { get; }
    public bool Pouring { get; private set; }
    public string ObjectId => _ctx.Object.Id;
    public LiquidWorld Liquids => _ctx.Liquids;

    public SpoutBehaviour(MapBehaviourContext ctx)
    {
        _ctx = ctx;
        Name = ctx.Object.Id + "_spout";
        Liquid = (ctx.Text("liquid", Fableland.Data.LiquidNumbers.WaterId) ?? "").Trim();
        FlowM2PerSec = Mathf.Max(0f, ctx.Number("flowM2PerSec", 1.5f));
        OnSec = Mathf.Max(0f, ctx.Number("onSec", 0f));
        OffSec = Mathf.Max(0f, ctx.Number("offSec", 0f));
        DelaySec = Mathf.Max(0f, ctx.Number("delaySec", 0f));
        float side = ctx.Object.FlipX ? -1f : 1f;
        float angle = Mathf.DegToRad(ctx.Number("spoutDeg", 90f));
        Mouth = new Vector2(ctx.Object.X, ctx.Object.Y);
        Leaving = new Vector2(Mathf.Cos(angle) * side, Mathf.Sin(angle)) * Units.Px(Mathf.Max(0f, ctx.Number("spoutMps", 2.5f)));
        if (ctx.Liquids == null)
        {
            GD.PushError($"[{ctx.LogTag}] {ctx.Object.Id}: a spout needs the map's liquids (MapLiquids.SourceBehaviours).");
            return;
        }
        _source = ctx.Liquids.AddSource(Liquid, Mouth, Leaving, FlowM2PerSec);
        if (_source < 0) GD.PushError($"[{ctx.LogTag}] {ctx.Object.Id}: its spout names a liquid with no numeric file ('{Liquid}'), or no flow.");
        else ctx.Liquids.SetSourceOn(_source, false);
    }

    /// <summary>Does it pour at <paramref name="time"/> seconds of the fight's clock?</summary>
    public bool PoursAt(double time)
    {
        if (OnSec <= 0f || OffSec <= 0f) return true;
        double turn = OnSec + OffSec, t = (time - DelaySec) % turn;
        if (t < 0) t += turn;
        return t < OnSec;
    }

    private bool Open => _ctx.Motion == null || (IsInstanceValid(_ctx.Motion) && _ctx.Motion.Running);

    public override void _PhysicsProcess(double delta)
    {
        if (_source < 0 || _ctx.Liquids == null || !IsInstanceValid(_ctx.Liquids)) return;
        if (Open) _time += delta;
        bool pours = Open && PoursAt(_time);
        if (pours == Pouring) return;
        Pouring = pours;
        _ctx.Liquids.SetSourceOn(_source, pours);
    }
}
