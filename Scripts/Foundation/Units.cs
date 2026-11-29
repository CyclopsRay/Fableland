using Godot;

/// <summary>
/// The project's standard physical model. Everything is derived from three fixed
/// facts so numbers stay consistent across characters:
///
///   • A player, with no other indication, is 2 m tall.
///   • Jump height is always 8 m.
///   • A ground jump takes 1 s (0.5 s up, 0.5 s down).
///
/// From t_apex = 0.5 s and h = 8 m:  h = ½·g·t²  ⇒  g = 2h/t² = 64 m/s²
/// and launch speed v0 = g·t = 32 m/s.
///
/// At 64 px/m that is g = 4096 px/s² and v0 = 2048 px/s.
///
/// THE WORLD IS 64 PIXELS PER METRE; THE VIEW SHOWS IT AT 32. Art is drawn at
/// 64 px per metre and sits 1:1 on the world's pixel grid. The camera rests at
/// <see cref="ViewZoom"/> (0.5), so the 1152 × 648 design view still spans 36 m × 20.25 m —
/// what it showed when the world itself was 32 px/m — and the HUD and menus, which live on
/// canvas layers and never see the camera, keep their size. On a window twice the design
/// size the world's pixels land one to one on the screen's.
///
/// Three kinds of pixel number exist, and only the first two belong in world code:
///   • a physical size — write metres: <see cref="Px"/>;
///   • a size meant for the eye (a line's width, a shake, a world label), which must look
///     the same whatever the world's density — write design pixels: <see cref="ViewPx"/>;
///   • a HUD or menu size — a plain number, on a canvas layer.
/// </summary>
public static class Units
{
    public const float PixelsPerMeter = 64f;

    /// <summary>How many design-view pixels a metre takes on screen with the camera at rest
    /// (the HUD's and the menus' scale). The world was drawn at this density before the 64 px/m change.</summary>
    public const float ViewPixelsPerMeter = 32f;

    /// <summary>The world camera's rest zoom: 0.5. Every camera that shows the world starts
    /// from it (<c>ShakeCamera2D</c> applies it itself); a zoom effect multiplies it.</summary>
    public const float ViewZoom = ViewPixelsPerMeter / PixelsPerMeter;

    /// <summary>World pixels per design-view pixel: 2.</summary>
    public const float WorldPerViewPixel = PixelsPerMeter / ViewPixelsPerMeter;

    /// <summary><see cref="ViewZoom"/> as a <c>Camera2D.Zoom</c>.</summary>
    public static Vector2 ViewZoomVector => new(ViewZoom, ViewZoom);

    /// <summary>Design-view pixels → world pixels: a size chosen for how it looks on screen
    /// (an outline, a shake, a label's offset), not for what it measures in the world.</summary>
    public static float ViewPx(float designPixels) => designPixels * WorldPerViewPixel;

    /// <summary>The stretch of world a viewport shows through a camera at rest zoom, in world
    /// pixels: its size divided by the zoom. Use it wherever world code needs "one screen".</summary>
    public static Vector2 ViewSize(Vector2 viewportSize) => viewportSize / ViewZoom;

    public const float GravityMps2 = 64f;   // 2·8 / 0.5²
    public const float JumpSpeedMps = 32f;  // g · t_apex

    public const float Gravity = GravityMps2 * PixelsPerMeter;    // 4096 px/s²
    public const float JumpSpeed = JumpSpeedMps * PixelsPerMeter; // 2048 px/s

    public const float PlayerHeightM = 2f;
    public const float PlayerHeightPx = PlayerHeightM * PixelsPerMeter; // 128 px

    // Default gain-no (hitstun) window per point of damage, when a skill doesn't
    // specify its own: stun_seconds = StunPerDamage · damage.
    public const float StunPerDamage = 0.005f;

    /// <summary>Meters → pixels.</summary>
    public static float Px(float meters) => meters * PixelsPerMeter;

    /// <summary>
    /// How far below its feet a walking body looks for the floor it just left
    /// (<c>CharacterBody2D.FloorSnapLength</c>). Godot's default is 1 px, and a body
    /// crossing a 1:2 slope downhill at 10 m/s drops 0.083 m per tick: without a longer
    /// reach it leaves the floor every tick — a stutter of tiny falls, and an animation that
    /// flickers between walk and jump. 0.375 m (24 px) holds the steepest authored slope
    /// (1:2) up to 45 m/s, knockback included, and is well under half a metre, so no ledge
    /// is "snapped" down. A jump is unaffected: snapping never applies to a body moving upward.
    /// </summary>
    public const float FloorSnapPx = 0.375f * PixelsPerMeter;

    // Collision layer numbers (1-based, matching the project's layer names).
    public const int LayerPlayer = 1;
    public const int LayerFoes = 2;
    public const int LayerGround = 3;
    public const int LayerPlatform = 4;
    public const int LayerProjectile = 5;
    public const int LayerHazard = 6;
}
