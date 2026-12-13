using Godot;

namespace Fableland.Data;

/// <summary>
/// NOTE(art): placeholder. How a BOSS is told from the hero whose body and face it wears (the owner,
/// 2026-12-13: "The BOSS's mugshot should be flipped to face left, and covered in a darker palette. Its
/// color also should be darker. We'll apply a 着色器 later but just do so for now"). Until that shader and
/// the bosses' own art exist: one shade, multiplied over the face on the boss bar and over the body on the
/// field, and the face turned to look left — at the player's portrait, which looks right.
///
/// How it looks, not how it plays (T60 §1): a constant beside its two readers, the boss bar
/// (<c>Fableland.UI.BossBar</c>) and the boss's set-up (<c>Fableland.Bosses.BossSetup</c>).
/// </summary>
public static class BossLook
{
    /// <summary>The darker palette: a cold dusk, dark enough to read as "the other one" beside the hero and
    /// light enough to keep the body's own colours apart.</summary>
    public static readonly Color Shade = new(0.56f, 0.50f, 0.66f);

    /// <summary>A boss's face looks left.</summary>
    public const bool FaceLooksLeft = true;

    /// <summary>A tint with the boss's shade laid over it (a face's HP tint, a body's own).</summary>
    public static Color Over(Color tint) => new(tint.R * Shade.R, tint.G * Shade.G, tint.B * Shade.B, tint.A);

    /// <summary>Whether a boss's BODY wears the shade: a realm's boss, which is a hero's own body on the
    /// other side. Zone 6's bosses have looks of their own, on maps the VOID has already darkened.</summary>
    public static bool ShadesBody(BossDef def) => def != null && def.Role == BossRole.Realm;
}
