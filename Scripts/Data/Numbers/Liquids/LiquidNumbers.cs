using System;
using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Liquids/&lt;Id&gt;.json</c>: a liquid (Liquids.gdd). One liquid has two states: moving, it is a stream of
/// gameplay particles (<see cref="Sim"/>) that does <see cref="Flood"/> to a body it touches; at rest in a
/// basin it is a pool, a soft volume as deep as its level (<see cref="Still"/>). <see cref="Look"/> is how it is
/// drawn. Every liquid reads through this one class: a second liquid is a second file, not code.
/// </summary>
public sealed class LiquidNumbers : BalanceFile, IValidated
{
    public const string Folder = "Liquids/";
    public const string LavaId = "Lava";
    public const string WaterId = "Water";
    public const string SwampId = "Swamp";
    public const string AcidId = "Acid";

    /// <summary>The numeric file of the liquid <paramref name="id"/> under <c>Data/Balance/</c>.</summary>
    public static string PathOf(string id) => Folder + id;

    public required LiquidSimNumbers Sim { get; init; }
    public required LiquidFloodNumbers Flood { get; init; }
    public required LiquidStillNumbers Still { get; init; }
    public required LiquidLookNumbers Look { get; init; }

    public IEnumerable<string> Validate()
    {
        if (Sim.GravityMult <= 0f || Sim.FallMps <= 0f) yield return "sim: it must fall (gravityMult and fallMps above 0)";
        if (Sim.ParticleRadiusM <= 0f || Sim.ParticleRadiusM > 0.5f) yield return $"sim.particleRadiusM {Sim.ParticleRadiusM} must be above 0 and at most half a cell";
        if (Sim.NeighbourRadiusM <= Sim.ParticleRadiusM * 2f) yield return "sim.neighbourRadiusM must be more than a particle's width";
        if (Sim.ParticleAreaM2 < 0.005f || Sim.ParticleAreaM2 > 0.5f) yield return $"sim.particleAreaM2 {Sim.ParticleAreaM2} must be 0.005 to 0.5";
        else if (MathF.Sqrt(Sim.ParticleAreaM2) > Sim.NeighbourRadiusM * 0.8f)
            yield return $"sim.particleAreaM2 {Sim.ParticleAreaM2}: its particles rest √area apart, which must be well inside neighbourRadiusM {Sim.NeighbourRadiusM}";
        if (Sim.RunMps <= 0f) yield return "sim.runMps must be above 0: a spill must reach the next pool";
        if (Sim.SettleSec <= 0f || Sim.LifeSec <= Sim.SettleSec) yield return "sim: settleSec above 0 and lifeSec above it";
        if (Flood.FullParticles < 1) yield return "flood.fullParticles must be 1 or more";
        if (Flood.TickSec <= 0f || Still.TickSec <= 0f) yield return "flood.tickSec and still.tickSec must be above 0";
        if (Flood.FireStack < 0f || Flood.ToxicStack < 0f || Still.FireStack < 0f || Still.ToxicStack < 0f || Flood.Damage < 0f || Still.Damage < 0f)
            yield return "flood and still: stacks and damage are 0 or more";
        if (Still.DrainM2PerSec < 0f) yield return "still.drainM2PerSec is 0 (it stays) or more";
        if ((1f - Still.StagnationShare) * Still.DragMult < Still.GravityShare)
            yield return "still: the pool cannot hold its sink — (1 − stagnationShare) × dragMult must be at least gravityShare (TileDef's rule)";
        if (Look.BlobRadiusM <= 0f) yield return "look.blobRadiusM must be above 0";
        if (Look.FlatShare <= 0f || Look.FlatShare > 1f) yield return $"look.flatShare {Look.FlatShare} must be above 0 and at most 1";
        if (Look.SkinM <= 0f) yield return "look.skinM must be above 0";
        if (Look.GlowM > 4f) yield return $"look.glowM {Look.GlowM}: a liquid's light reaches at most 4 m (the glow pass samples that far)";
        foreach ((string name, float share) in new[] { ("clearShare", Look.ClearShare), ("causticShare", Look.CausticShare), ("bubbleShare", Look.BubbleShare) })
            if (share < 0f || share > 1f) yield return $"look.{name} {share} must be 0 to 1";
        if (Look.SurfWaveM < 0f || Look.SurfWaveM > 0.5f) yield return $"look.surfWaveM {Look.SurfWaveM} must be 0 to 0.5: a pool's waves stay under half a metre";
        if (Look.SurfWaveLenM <= 0f) yield return "look.surfWaveLenM must be above 0";
        if (Look.RippleM < 0f || Look.RippleM > 1f) yield return $"look.rippleM {Look.RippleM} must be 0 to 1";
        foreach (string colour in new[] { Look.Color, Look.EdgeColor, Look.HotColor, Look.CoreColor, Look.DeepColor, Look.GlowColor, Look.CrustColor })
            if (!IsColour(colour)) yield return $"look: '{colour}' is not a colour (#RRGGBB)";
    }

    private static bool IsColour(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length != 7 || text[0] != '#') return false;
        for (int i = 1; i < 7; i++)
            if (!System.Uri.IsHexDigit(text[i])) return false;
        return true;
    }
}

/// <summary>How one particle of a moving stream moves (Liquids.gdd §3).</summary>
public sealed class LiquidSimNumbers
{
    /// <summary>Share of the game's gravity it falls with.</summary>
    public required float GravityMult { get; init; }
    /// <summary>The fastest it falls.</summary>
    public required float FallMps { get; init; }
    /// <summary>The owner's 凝滞力: how quickly neighbours share one speed, and a run along a floor takes its speed.</summary>
    public required float ViscosityPerSec { get; init; }
    /// <summary>How fast a spill runs along a floor toward the next pool.</summary>
    public required float RunMps { get; init; }
    /// <summary>A particle's body: what meets the ground and a body.</summary>
    public required float ParticleRadiusM { get; init; }
    /// <summary>How far a particle feels its neighbours.</summary>
    public required float NeighbourRadiusM { get; init; }
    /// <summary>How strongly sparse neighbours pull together (0 none).</summary>
    public required float CohesionShare { get; init; }
    /// <summary>The liquid one particle carries (m²): a source sends its flow over this many particles a second.</summary>
    public required float ParticleAreaM2 { get; init; }
    /// <summary>The scatter of a particle's speed as it leaves its source.</summary>
    public required float SpreadMps { get; init; }
    /// <summary>A particle at rest outside every pool this long gives its share to the nearest pool.</summary>
    public required float SettleSec { get; init; }
    /// <summary>The longest a particle lives before it does so.</summary>
    public required float LifeSec { get; init; }
}

/// <summary>A moving stream on a body, in proportion to its particles on the body (Liquids.gdd §4).</summary>
public sealed class LiquidFloodNumbers
{
    /// <summary>Particles on a body that make the whole effect.</summary>
    public required int FullParticles { get; init; }
    public required float TickSec { get; init; }
    public required float FireStack { get; init; }
    /// <summary>Toxic stacks a full stream gives a tick (acid; 0 for a liquid that does not poison).</summary>
    public required float ToxicStack { get; init; }
    public required float Damage { get; init; }
    /// <summary>Share of the particles' speed a body is carried along at.</summary>
    public required float CarryShare { get; init; }
    public required float CarryMaxMps { get; init; }
}

/// <summary>A pool at rest: a soft volume as deep as its level, and what it does to a body in it (Liquids.gdd §5).</summary>
public sealed class LiquidStillNumbers
{
    /// <summary><c>SoftVolume.StagnationIndex</c>: the share of its top speed a body keeps inside.</summary>
    public required float StagnationShare { get; init; }
    /// <summary><c>SoftVolume.GravityScale</c>: the share of gravity a body keeps inside.</summary>
    public required float GravityShare { get; init; }
    /// <summary><c>SoftVolume.SinkSpeed</c>.</summary>
    public required float SinkMps { get; init; }
    /// <summary><c>SoftVolume.Drag</c>.</summary>
    public required float DragMult { get; init; }
    public required float TickSec { get; init; }
    public required float FireStack { get; init; }
    /// <summary>Toxic stacks a body in the pool takes a tick (acid; 0 for a liquid that does not poison).</summary>
    public required float ToxicStack { get; init; }
    public required float Damage { get; init; }
    /// <summary>What the pools lose a second while no source of the liquid pours (square metres of the yard's section).
    /// 0: the liquid stays where it lies (water). A pool a map starts wet keeps that much whatever this is.</summary>
    public required float DrainM2PerSec { get; init; }
}

/// <summary>How a liquid is drawn (Liquids.gdd §6). Presentation only.</summary>
public sealed class LiquidLookNumbers
{
    /// <summary>A stream's body.</summary>
    public required string Color { get; init; }
    /// <summary>A stream's rim.</summary>
    public required string EdgeColor { get; init; }
    /// <summary>Hot: a stream toward its heart, a pool's skin.</summary>
    public required string HotColor { get; init; }
    /// <summary>The heart of a thick stream, and a pool's surface line.</summary>
    public required string CoreColor { get; init; }
    /// <summary>A pool's depth.</summary>
    public required string DeepColor { get; init; }
    /// <summary>The light it casts, and its fringe.</summary>
    public required string GlowColor { get; init; }
    /// <summary>Cooled plates drifting on a pool.</summary>
    public required string CrustColor { get; init; }
    public required float BlobRadiusM { get; init; }
    public required float TrailSec { get; init; }
    /// <summary>How tall a sheet running along a floor is drawn, as a share of a falling particle's blob.</summary>
    public required float FlatShare { get; init; }
    public required float ThresholdShare { get; init; }
    public required float EdgeShare { get; init; }
    public required float FringeShare { get; init; }
    public required float GlossShare { get; init; }
    public required float GlowShare { get; init; }
    /// <summary>How far its light reaches.</summary>
    public required float GlowM { get; init; }
    /// <summary>How deep a pool's hot skin is.</summary>
    public required float SkinM { get; init; }
    /// <summary>How strongly a stream is streaked along its fall and a pool across.</summary>
    public required float StreakShare { get; init; }
    public required float CrustShare { get; init; }
    public required float FlowMps { get; init; }
    public required float WaveM { get; init; }
    /// <summary>How far one sees through it (0 lava: not at all; water most). A pool is clearest under its surface.</summary>
    public required float ClearShare { get; init; }
    /// <summary>The net of light that plays under a pool's surface (water; 0 none).</summary>
    public required float CausticShare { get; init; }
    /// <summary>How much of a pool's bed sends up bubbles (acid; 0 none).</summary>
    public required float BubbleShare { get; init; }
    /// <summary>A pool's surface waves: their height, their length and how fast they run (0 height: a flat surface).</summary>
    public required float SurfWaveM { get; init; }
    public required float SurfWaveLenM { get; init; }
    public required float SurfWaveMps { get; init; }
    /// <summary>The height of the ring a body or a stream sends over a pool's surface where it breaks it (0 none).</summary>
    public required float RippleM { get; init; }
}
