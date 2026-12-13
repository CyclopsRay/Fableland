namespace Fableland.MapCreation.Runtime;

using System.Text.Json;
using Godot;
using Fableland.Data;
using Fableland.Map;
using Fableland.Obstacles;

/// <summary>What the fight tells the map it builds (KingdomOfHorror.gdd §5.1): the foe level its
/// obstacles have, and a stream of its own for them (T00 rule 5). The arena hands one over; a
/// build without one (the editor's Play, a check) plays level 1 on a stream named by each object.</summary>
public sealed record MapFight(int FoeLevel, DetRandom Rng);

/// <summary>
/// `hauntedVine` and `hauntedTree` (KingdomOfHorror.gdd §5, §7.2) — the object is an obstacle: the
/// behaviour lays a haunted vine or a <see cref="HauntedTree"/> at its pivot (the root),
/// with the copy's settings (its props over the kind's: direction, lengthM, thicknessM, speed, grown),
/// the fight's foe level and a stream named by the object. It grows on the map's clock, so it waits
/// for the arena's countdown (the clock starts then). A copy attached to a parent does not ride it.
///
/// A vine is the plant of its family that its LENGTH makes it (§5.2a, <see cref="HauntedVines.For"/>):
/// the bush, the briar, the vine or the great vine, whichever of the four kinds the copy was placed
/// as. The kinds are the library's four starting lengths, nothing more.
/// </summary>
public static class HauntedBehaviour
{
    public static Node Vine(MapBehaviourContext ctx) => Lay(ctx, HauntedVines.For(SpecOf(ctx)));

    public static Node Tree(MapBehaviourContext ctx) => Lay(ctx, new HauntedTree());

    /// <summary>The copy's settings: each prop of its own, else the kind's.</summary>
    public static ObstacleSpec SpecOf(MapBehaviourContext ctx) => ObstacleSpec.FromProps(key => Read(ctx, key), new ObstacleSpec());

    private static Node Lay(MapBehaviourContext ctx, HauntedObstacle obstacle)
    {
        obstacle.Name = ctx.Object.Id + "_" + ctx.Def.Type;
        obstacle.Position = new Vector2(ctx.Object.X, ctx.Object.Y);
        obstacle.Configure(SpecOf(ctx), ctx.Fight?.FoeLevel ?? 1,
            ctx.Fight?.Rng?.Sub("obstacle:" + ctx.Object.Id) ?? new DetRandom("obstacle:" + ctx.Object.Id));
        MapObjectMotion clock = ctx.Motion;
        if (clock != null) obstacle.FightOpen = () => GodotObject.IsInstanceValid(clock) && clock.Running;
        return obstacle;
    }

    private static string Read(MapBehaviourContext ctx, string key)
    {
        string own = ctx.Object.Prop(key);
        if (own != null) return own;
        if (ctx.Def.Params == null || !ctx.Def.Params.TryGetValue(key, out JsonElement value)) return null;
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
