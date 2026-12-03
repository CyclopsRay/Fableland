using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>What Pixolotl's Shift winds back with her (Pixolotl.gdd, Shift; the owner,
/// 2026-12-02: "everything related to her"). The one switch for it is
/// <c>skill1.shiftScope</c> in her file (<see cref="PixoShift.ShiftScope"/>).</summary>
public enum RewindScope
{
    /// <summary>Her and her own bubbles.</summary>
    Own,
    /// <summary>Her and every shot of her side: her bubbles, and what another protagonist
    /// fired before the Tab that brought her in.</summary>
    Side,
    /// <summary>Everything on the field's tape: foes, bosses and the other side's shots too
    /// (v0.15.6 — now her ultimate's work).</summary>
    Field,
}

/// <summary>
/// <c>Protagonists/Pixolotl.json</c>: Pixolotl's whole kit (<c>Docs/Pixolotl.gdd</c> v1.7),
/// formerly <c>PixolotlDef</c> (<c>CharacterTable.Pixolotl</c>). Read through her instance
/// (<c>Pixolotl.N</c>); not sealed, so a boss's type can extend it. <see cref="File"/> is for
/// code with no Pixolotl at hand — the arena starting the field's tape, a check — never for her
/// kit's own behaviour (T60 §4).
/// </summary>
public class PixolotlNumbers : FighterNumbers
{
    public const string Path = "Protagonists/Pixolotl";

    /// <summary>Tiempo de Papel Picado — the field's tape and her garland — and her floating fall.</summary>
    public required PixoPassive Passive { get; init; }
    /// <summary>Branquias: a fan of bubbles (the bubble itself is <see cref="PixoShots.Bubble"/>).</summary>
    public required PixoBa Ba { get; init; }
    /// <summary>RANIBOBER (Shift): she winds the tape back for herself and what is hers, held.</summary>
    public required PixoShift Skill1 { get; init; }
    /// <summary>Sobrecarga (E): her own clock runs fast for a few frames of her tape.</summary>
    public required PixoOvercharge Skill2 { get; init; }
    /// <summary>Camino de Cempasúchil: a bubble that winds back what it catches.</summary>
    public required PixoUlt Ult { get; init; }
    /// <summary>Burbuja de Llegada: the bubble she lands in on a Tab.</summary>
    public required PixoArrival Arrival { get; init; }
    public required PixoShots Shots { get; init; }
    public required PixoStatuses Statuses { get; init; }

    /// <summary>Her file, for code with no Pixolotl at hand (the loader caches it).</summary>
    public static PixolotlNumbers File => Balance.Load<PixolotlNumbers>(Path);

    public override IEnumerable<string> Validate()
    {
        foreach (string problem in base.Validate()) yield return problem;
        if (Passive.Tape.LengthSec <= 0f) yield return "passive.tape.lengthSec must be above 0 (the tape keeps that much of the field)";
        if (Passive.Tape.FrameIntervalSec <= 0f) yield return "passive.tape.frameIntervalSec must be above 0 (a flag is hung every so often)";
        if (Ba.AnglesDeg == null || Ba.AnglesDeg.Length == 0) yield return "ba.anglesDeg must name at least one bubble";
        if (Ba.LiveVolleys < 1) yield return $"ba.liveVolleys {Ba.LiveVolleys} must be at least 1";
        if (Skill1.MinTapeSec > Passive.Tape.LengthSec) yield return "skill1.minTapeSec must fit inside passive.tape.lengthSec";
        if (Skill1.RateStartMult <= 0f || Skill1.RateMaxMult < Skill1.RateStartMult)
            yield return "skill1: the tape must roll (rateStartMult above 0) and not slow down (rateMaxMult at least rateStartMult)";
        if (Skill2.LocalTimeMult <= 0f) yield return "skill2.localTimeMult must be above 0";
        if (Skill2.FrameLimit < 1) yield return $"skill2.frameLimit {Skill2.FrameLimit} must be at least 1";
        if (Ult.RadiusM <= 0f || Ult.CastSec <= 0f) yield return "ult: radiusM and castSec must be above 0";
        if (Ult.WaveSec > Ult.CastSec) yield return "ult.waveSec must fall inside the cast";
        if (Ult.RewindSec > Passive.Tape.LengthSec) yield return "ult.rewindSec cannot be longer than passive.tape.lengthSec: the tape keeps no more";
        if (Arrival.BubbleSec <= 0f) yield return "arrival.bubbleSec must be above 0";
        if (Shots.Bubble.LifetimeSec <= 0f) yield return "shots.bubble.lifetimeSec must be above 0";
        if (Shots.Bubble.BrakeSec <= 0f) yield return "shots.bubble.brakeSec must be above 0 (its braking divides by it)";
    }
}

public sealed class PixoPassive
{
    public required PixoTape Tape { get; init; }
    public required PixoFloat Float { get; init; }
}

/// <summary>The field's tape (<c>RewindTimeline</c>): everything that travels in a fight with
/// her in the party is recorded, and her passive shows her own stretch of it as a garland.</summary>
public sealed class PixoTape
{
    /// <summary>How much of the field's tape is kept: as far back as her Shift can wind.</summary>
    public required float LengthSec { get; init; }
    /// <summary>A flag is hung on her garland every so much of her own time — a "frame" of her tape.</summary>
    public required float FrameIntervalSec { get; init; }
}

/// <summary>Her floating identity (Pixolotl.gdd, Movement).</summary>
public sealed class PixoFloat
{
    /// <summary>The share of gravity she feels while she falls in the open (Down cancels it).</summary>
    public required float FallGravityMult { get; init; }
    /// <summary>The hover her sprite rides above her feet, and its bob: drawn only — her body
    /// never leaves its place.</summary>
    public required float HoverHeightM { get; init; }
    public required float HoverBobM { get; init; }
    public required float HoverBobsPerSec { get; init; }
}

public sealed class PixoBa
{
    /// <summary>One bubble per angle, measured from straight ahead (0°) over her head to straight behind (180°).</summary>
    public required float[] AnglesDeg { get; init; }
    /// <summary>How many volleys of bubbles can be alive at once: her pool holds that many
    /// (the live cap, three volleys of six).</summary>
    public required int LiveVolleys { get; init; }
}

public sealed class PixoShift
{
    /// <summary>In her own (local) time, from the moment the tape starts to roll.</summary>
    public required float CooldownSec { get; init; }
    /// <summary>What Shift winds back with her: THE switch (<see cref="RewindScope"/>).</summary>
    public required RewindScope ShiftScope { get; init; }
    /// <summary>The plant before the tape rolls; letting go inside it cancels for free.</summary>
    public required float CatchSec { get; init; }
    /// <summary>Shift needs at least this much tape behind her.</summary>
    public required float MinTapeSec { get; init; }
    /// <summary>Tape seconds per second: off the catch, at speed, and how long between.</summary>
    public required float RateStartMult { get; init; }
    public required float RateMaxMult { get; init; }
    public required float RampSec { get; init; }
    /// <summary>The share she gets back of the HP she had lost between the point she arrives
    /// at and the moment the tape started to roll.</summary>
    public required float HealShare { get; init; }
    /// <summary>The share of a blow the tape takes off while it has her (v0.15 round 3: she is
    /// not invincible while she winds back).</summary>
    public required float DamageReductionShare { get; init; }
    /// <summary>After her arrival: vulnerable and input-locked.</summary>
    public required float RecoverySec { get; init; }
    public required PixoShiftArrive Arrive { get; init; }
}

/// <summary>Where the tape stops: what stands in the square round her is hit, and trapped for
/// <see cref="PixoStatuses.Trap"/>.</summary>
public sealed class PixoShiftArrive
{
    /// <summary>Half the side of the square, centred on her.</summary>
    public required float HalfSideM { get; init; }
    public required float Damage { get; init; }
}

public sealed class PixoOvercharge
{
    public required float CooldownSec { get; init; }
    /// <summary>Her local time rate while it runs.</summary>
    public required float LocalTimeMult { get; init; }
    /// <summary>It ends after this many frames of her tape …</summary>
    public required int FrameLimit { get; init; }
    /// <summary>… or after this long in real time, whichever comes first.</summary>
    public required float MaxRealSec { get; init; }
}

/// <summary>The owner's design (2026-12-02): a bubble grows from her to <see cref="RadiusM"/>
/// over <see cref="CastSec"/>; what it catches is hit and held, then wound back
/// <see cref="RewindSec"/>.</summary>
public sealed class PixoUlt
{
    public required float RadiusM { get; init; }
    public required float CastSec { get; init; }
    /// <summary>The first wave, from her to the radius: the telegraph.</summary>
    public required float WaveSec { get; init; }
    public required float CatchDamage { get; init; }
    /// <summary>How long the caught are held still before the tape rolls (the tape's hold, not a stun timer).</summary>
    public required float CatchStunSec { get; init; }
    public required float RewindSec { get; init; }
    /// <summary>The share of the HP she lost over those seconds that she gets back.</summary>
    public required float HealShare { get; init; }
    /// <summary>Whether the bubble also takes her own side's things — her bubbles, a
    /// team-mate's shots, a loose DD. False: they are "herself", and play on.</summary>
    public required bool TakesHerSide { get; init; }
}

/// <summary>The Tab arrival (the owner, 2026-12-02 and -03): a bubble that soaks a share of every
/// blow, from <see cref="SoakStartShare"/> down to nothing over <see cref="BubbleSec"/>, takes
/// the first crowd control aimed at her and bursts, and bursts at the end of its time.</summary>
public sealed class PixoArrival
{
    public required float BubbleSec { get; init; }
    public required float BubbleDiameterM { get; init; }
    /// <summary>The share of damage it soaks as it forms (0.75 = she takes a quarter).</summary>
    public required float SoakStartShare { get; init; }
    /// <summary>A stun this long or longer is crowd control; a shorter one is a hit's flinch.</summary>
    public required float CcStunSec { get; init; }
    /// <summary>What its burst deals to every foe it touches: a bubble's damage.</summary>
    public required float PopDamage { get; init; }
}

public sealed class PixoShots
{
    public required PixoBubble Bubble { get; init; }
}

/// <summary>One bubble of her volley: it flies straight, brakes, then rises until its life is
/// over. Three circles (the owner, v0.15: "detection range to foes should be big, but detection
/// for grounds should be smaller; bullets should go through the platforms").</summary>
public sealed class PixoBubble
{
    public required float Damage { get; init; }
    public required float SpeedMps { get; init; }
    /// <summary>It flies straight this long …</summary>
    public required float DirectionalSec { get; init; }
    /// <summary>… brakes over this long …</summary>
    public required float BrakeSec { get; init; }
    /// <summary>… and then rises at this speed.</summary>
    public required float RiseSpeedMps { get; init; }
    /// <summary>How big it is drawn.</summary>
    public required float VisualDiameterM { get; init; }
    /// <summary>The circle that touches a foe.</summary>
    public required float FoeDiameterM { get; init; }
    /// <summary>The circle that touches Ground (never a Platform): its core.</summary>
    public required float TerrainDiameterM { get; init; }
    public required float LifetimeSec { get; init; }
}

public sealed class PixoStatuses
{
    /// <summary>Trapped: what her Shift's arrival lays on whoever stands in its square.</summary>
    public required PixoTrap Trap { get; init; }
}

public sealed class PixoTrap
{
    public required float DurationSec { get; init; }
}
