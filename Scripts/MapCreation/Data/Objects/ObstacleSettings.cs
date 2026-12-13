namespace Fableland.MapCreation.Data;

using System.Collections.Generic;
using System.Text.Json;
using Fableland.Data;

/// <summary>
/// The settings a haunted vine's copy carries (KingdomOfHorror.gdd §5.2, §7.2): direction, length,
/// thickness, speed, grown — its props, over its kind's behaviour (<c>hauntedVine</c>). The editor's
/// ⚙ writes them (<see cref="Apply"/>), with the greybox geometry the editor draws (its body at full
/// length); the runtime reads the props. Limits are the vine's family's (<see cref="HauntedVineFamily"/>:
/// four numeric files; the length decides which plant a copy is, §5.2a).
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

    /// <summary>Length and thickness inside what the vine's family allows (§5.2a): any length from
    /// the bush's least to the great vine's most; the length decides which plant the copy is.</summary>
    public static ObstacleSpec Clamp(ObstacleSpec spec) => HauntedVineFamily.Clamp(spec);

    /// <summary>The plant a copy with these settings is in play.</summary>
    public static VinePlant PlantOf(ObstacleSpec spec) => HauntedVineFamily.For(Clamp(spec).LengthM);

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
