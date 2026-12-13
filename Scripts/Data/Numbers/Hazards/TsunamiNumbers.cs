using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// <c>Hazards/Tsunami.json</c>: the tsunami (Gameplay.gdd §A.6.1, MapObjects.gdd §9) — the wave
/// (<c>TsunamiHazard</c>), what a map's event or a trigger tile takes when it names nothing (<c>MapEventRunner</c>,
/// <c>TsunamiCourse</c>), and the storm around it (<c>ArenaEnvironmentController</c>). Its picture and its silhouette
/// belong to the art (<c>hazard_tsunami.wave.json</c>): only its length here is a size; its height is the map's safe
/// line. Metres and seconds; the users convert with <c>Units.Px</c>.
/// </summary>
public sealed class TsunamiNumbers : BalanceFile, IValidated
{
    public const string Path = "Hazards/Tsunami";

    /// <summary>The file, read through the loader's cache.</summary>
    public static TsunamiNumbers Load() => Balance.Load<TsunamiNumbers>(Path);

    public required TsunamiWaveNumbers Wave { get; init; }
    public required TsunamiEventNumbers Event { get; init; }
    public required EnvironmentStormNumbers Storm { get; init; }

    public IEnumerable<string> Validate()
    {
        if (Wave.LengthM <= 0f) yield return $"wave.lengthM {Wave.LengthM} must be above 0";
        if (Wave.SpeedMps <= 0f) yield return $"wave.speedMps {Wave.SpeedMps} must be above 0: a wave that does not move is never freed";
        if (Wave.StartBeyondM < 0f || Wave.FreeBeyondM < 0f) yield return "wave.startBeyondM and wave.freeBeyondM cannot be under 0: it starts and ends out of the map";
        if (Wave.ShoveM < 0f) yield return $"wave.shoveM {Wave.ShoveM} cannot be under 0";
        if (Wave.ShoveRiseDeg < -45f || Wave.ShoveRiseDeg > 45f) yield return $"wave.shoveRiseDeg {Wave.ShoveRiseDeg} must be within 45 degrees of the run";
        if (Event.SafeAboveM <= 0f) yield return $"event.safeAboveM {Event.SafeAboveM} must be above 0: the wave's top is above the floor";
        foreach (string problem in Storm.Validate()) yield return problem;
    }
}

/// <summary>The wave itself (Gameplay.gdd §A.6.1).</summary>
public sealed class TsunamiWaveNumbers
{
    /// <summary>Its length along its run, from its face to the end of its wash.</summary>
    public required float LengthM { get; init; }
    public required float SpeedMps { get; init; }
    /// <summary>Its face starts this far beyond the edge it comes from.</summary>
    public required float StartBeyondM { get; init; }
    /// <summary>It is freed once the end of its wash is this far beyond the far edge.</summary>
    public required float FreeBeyondM { get; init; }
    /// <summary>The share of a body's max HP its hit takes.</summary>
    public required float DamageShare { get; init; }
    /// <summary>How long a body it hits has no control (fixed, not scaled by the damage).</summary>
    public required float NoControlSec { get; init; }
    /// <summary>How far its shove carries a body before the body's own knockback friction stops it.</summary>
    public required float ShoveM { get; init; }
    /// <summary>How far above the run the shove points.</summary>
    public required float ShoveRiseDeg { get; init; }
}

/// <summary>What a tsunami takes when nothing names it (a map event without the key, a trigger tile).</summary>
public sealed class TsunamiEventNumbers
{
    /// <summary>The safe line above the main floor: the wave's top.</summary>
    public required float SafeAboveM { get; init; }
    /// <summary>A map event's quiet time after its wave is freed, before its calm or linger count starts again.</summary>
    public required float CooldownSec { get; init; }
}

/// <summary>
/// The storm around an arena event (Gameplay.gdd §A.6): warning, sweep, recovery, cooldown, run by
/// <c>ArenaEnvironmentController</c>. Colours stay hex strings so this domain data has no Godot type; the controller
/// makes Godot colours at its presentation edge.
/// </summary>
public sealed class EnvironmentStormNumbers : IValidated
{
    public required float WarningSec { get; init; }
    /// <summary>The rumble's ramp, counted from the warning's start (it may go on ramping after the wave has come).</summary>
    public required float ShakeRampSec { get; init; }
    public required float RestoreSec { get; init; }
    /// <summary>After the restore, how long before any trigger can start it again.</summary>
    public required float CooldownSec { get; init; }
    /// <summary>The push every fighter and foe gets along the wave's run, each pulse, while the wave crosses.</summary>
    public required float WindPulseMps { get; init; }
    public required float WindPulseIntervalSec { get; init; }
    /// <summary>The camera's sustained rumble at full (ShakeCamera2D trauma, 0–1).</summary>
    public required float ShakeTrauma { get; init; }
    public required string SkyColor { get; init; }
    public required string WorldTint { get; init; }
    public required float WindVisualShare { get; init; }
    public required float GustMinSec { get; init; }
    public required float GustMaxSec { get; init; }
    public required float GustSec { get; init; }
    public required float GustVisualShare { get; init; }

    public IEnumerable<string> Validate()
    {
        if (WarningSec <= 0f) yield return $"storm.warningSec {WarningSec} must be above 0: the warning is the player's time to climb";
        if (WindPulseIntervalSec <= 0f) yield return $"storm.windPulseIntervalSec {WindPulseIntervalSec} must be above 0";
        if (ShakeTrauma > 1f) yield return $"storm.shakeTrauma {ShakeTrauma} must be at most 1";
        if (GustMaxSec < GustMinSec) yield return $"storm.gustMaxSec {GustMaxSec} cannot be under gustMinSec {GustMinSec}";
        foreach ((string name, string colour) in new[] { ("skyColor", SkyColor), ("worldTint", WorldTint) })
            if (!IsHex(colour)) yield return $"storm.{name} '{colour}' must be #RRGGBB";
    }

    private static bool IsHex(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length != 7 || text[0] != '#') return false;
        for (int i = 1; i < text.Length; i++)
            if (!System.Uri.IsHexDigit(text[i])) return false;
        return true;
    }
}
