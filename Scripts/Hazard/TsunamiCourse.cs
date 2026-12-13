using Godot;
using Fableland.Data;

/// <summary>
/// Where one tsunami runs (Gameplay.gdd §A.6.1, MapObjects.gdd §9): the way it travels, the stretch it crosses (it
/// starts beyond one edge and is freed beyond the other), the floor its picture stands on, its top (the safe line)
/// and how far down it reaches (the map's bottom edge, so a swimmer in the sea is under it too). World pixels. Pure
/// data: whoever builds a trigger gives it one — the map's event (<c>MapEventRunner</c>), a trigger tile
/// (<c>TsunamiTriggers</c>), the legacy arena (<c>GameManager</c>) — and the wave obeys it.
///
/// It is one moving region with one anchor (its face's foot): the Loong's Palace ride (Realms.gdd §14) would anchor
/// a weather realm to it as it is.
/// </summary>
public readonly record struct TsunamiCourse(float Direction, float LeftX, float RightX, float FloorY, float SafeY, float BottomY)
{
    /// <summary>The event's word for the side it comes from: <c>east</c> (it runs west) or <c>west</c> (it runs east).</summary>
    public const string East = "east", West = "west";

    /// <summary>+1 runs east (it comes from the west), −1 runs west (from the east): the event's <c>From</c>. Anything
    /// else is the east, the side every map had before the word was read.</summary>
    public static float DirectionFrom(string from) =>
        string.Equals(from?.Trim(), West, System.StringComparison.OrdinalIgnoreCase) ? 1f : -1f;

    /// <summary>A course across [<paramref name="leftX"/>, <paramref name="rightX"/>] from the side named, its picture on
    /// <paramref name="floorY"/>, its top <paramref name="safeAboveM"/> above it (the file's default when null) and its
    /// reach down to <paramref name="bottomY"/> (at least the floor).</summary>
    public static TsunamiCourse From(string from, float leftX, float rightX, float floorY, float? safeAboveM, float bottomY)
    {
        float safe = safeAboveM is > 0f ? safeAboveM.Value : TsunamiNumbers.Load().Event.SafeAboveM;
        return new TsunamiCourse(DirectionFrom(from), leftX, rightX, floorY, floorY - Units.Px(safe), Mathf.Max(bottomY, floorY));
    }

    /// <summary>How tall it is above its floor (px).</summary>
    public float Height => FloorY - SafeY;

    /// <summary>How far it reaches under its floor (px).</summary>
    public float Depth => BottomY - FloorY;

    /// <summary>The edge it comes from.</summary>
    public float EntryX => Direction < 0f ? RightX : LeftX;

    /// <summary>The edge it leaves by.</summary>
    public float ExitX => Direction < 0f ? LeftX : RightX;

    public bool IsValid => RightX > LeftX && FloorY > SafeY && BottomY >= FloorY && Direction != 0f;
}
