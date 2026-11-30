namespace Fableland.MapCreation.Runtime;

using Godot;

/// <summary>
/// MapObjects.gdd §6 — an area that hides whoever's centre is inside it: a `screen` collider (a
/// column, laundry, a gazebo post — hidden from every foe) or a soft collider tagged `skyCover` (a
/// tree's crown — hidden from foes that look down from the air, the gulls). A hidden body fails a
/// foe's sight check (`BaseFoe`): it is not seen, so a foe that loses it goes through its usual
/// misses and gives up. Damage still lands — hiding is not invulnerability.
/// </summary>
public partial class MapHidingZone : Node2D
{
    public const string Group = "map_hiding_zone";

    /// <summary>The zone's outline in its own frame (posed by the motion if its object moves).</summary>
    public Vector2[] Polygon = System.Array.Empty<Vector2>();

    /// <summary>True for sky cover: it hides only from foes that see from the air.</summary>
    public bool SkyOnly;

    public override void _EnterTree() => AddToGroup(Group);

    public bool Contains(Vector2 world) =>
        Polygon.Length >= 3 && Geometry2D.IsPointInPolygon(GlobalTransform.AffineInverse() * world, Polygon);
}

/// <summary>The question a foe's sight check asks (MapObjects.gdd §6).</summary>
public static class MapHiding
{
    /// <summary>Is a body whose centre is at <paramref name="centre"/> hidden from a foe? Screens
    /// hide from every foe; sky cover only when <paramref name="skyCoverHides"/> (a gull).</summary>
    public static bool IsHidden(SceneTree tree, Vector2 centre, bool skyCoverHides)
    {
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup(MapHidingZone.Group))
        {
            if (node is not MapHidingZone zone || !GodotObject.IsInstanceValid(zone)) continue;
            if (zone.SkyOnly && !skyCoverHides) continue;
            if (zone.Contains(centre)) return true;
        }
        return false;
    }
}
