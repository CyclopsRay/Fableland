namespace Fableland.MapCreation.Data;

using System.Collections.Generic;
using System.Text.Json;
using Fableland.Data;

/// <summary>
/// The settings a haunted vine's copy carries (KingdomOfHorror.gdd §5.2, §7.2): direction, length,
/// thickness, speed, grown — its props, over its kind's behaviour (<c>hauntedVine</c>). The editor's
/// ⚙ writes them (<see cref="Apply"/>), with the greybox geometry the editor draws (its body at full
/// length); the runtime reads the props. Limits are the vine's numeric file's.
/// </summary>
public static class ObstacleSettings
{
    /// <summary>The behaviour whose copies have settings.</summary>
    public const string VineBehaviour = "hauntedVine";

    /// <summary>Does a copy of this kind carry settings (a ⚙ in the library)?</summary>
    public static bool Has(ObjectKind kind) => DefOf(kind) != null;

    /// <summary>The kind's own settings: what a new copy has before its ⚙.</summary>
    public static ObstacleSpec Defaults(ObjectKind kind)
    {
        BehaviourDef def = DefOf(kind);
        return ObstacleSpec.FromProps(key => Read(def, key), new ObstacleSpec());
    }

    /// <summary>A copy's settings: its props over its kind's.</summary>
    public static ObstacleSpec Of(PlacedObject o, ObjectKind kind) =>
        ObstacleSpec.FromProps(key => o?.Prop(key), Defaults(kind));

    /// <summary>Gives a copy these settings, clamped to the vine's limits, and the shape the editor draws.</summary>
    public static void Apply(PlacedObject o, ObstacleSpec spec)
    {
        if (o == null || spec == null) return;
        spec = Clamp(spec);
        o.Props ??= new Dictionary<string, string>();
        foreach (KeyValuePair<string, string> pair in spec.ToProps()) o.Props[pair.Key] = pair.Value;
        o.Geometry = RuleResolver.ObstacleGeometry(spec);
    }

    /// <summary>Length and thickness inside the vine's file's limits.</summary>
    public static ObstacleSpec Clamp(ObstacleSpec spec)
    {
        HauntedVineNumbers n = Limits;
        return spec with
        {
            LengthM = System.Math.Clamp(spec.LengthM, n.Body.MinLengthM, n.Body.MaxLengthM),
            ThicknessM = System.Math.Clamp(spec.ThicknessM, n.Body.MinThicknessM, n.Body.MaxThicknessM),
        };
    }

    public static HauntedVineNumbers Limits => Balance.Load<HauntedVineNumbers>(HauntedVineNumbers.Path);

    private static BehaviourDef DefOf(ObjectKind kind)
    {
        if (kind?.Behaviours == null) return null;
        foreach (BehaviourDef b in kind.Behaviours)
            if (b?.Type == VineBehaviour) return b;
        return null;
    }

    private static string Read(BehaviourDef def, string key)
    {
        if (def?.Params == null || !def.Params.TryGetValue(key, out JsonElement value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }
}
