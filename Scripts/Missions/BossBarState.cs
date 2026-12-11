namespace Fableland.Missions;

/// <summary>
/// What the boss bar shows (Docs/HUD.gdd §3): the boss a mission is fought against, read by GameManager
/// every frame and pushed to the HUD (missions never touch the HUD).
/// </summary>
/// <param name="Alive">Still standing; a fallen boss shows an empty bar and its down face, then fades.</param>
/// <param name="Hp">Its HP now.</param>
/// <param name="MaxHp">Its maximum HP.</param>
/// <param name="Shield">Shield on top of its HP (BOSS PumpKing's shell), drawn past the HP.</param>
/// <param name="LockShare">Māra's lock: the share of the bar under gold (Mara.gdd §7.2); 0 for none.</param>
/// <param name="FaceId">Whose faces it wears (a protagonist id: a boss in a hero's body wears the hero's
/// six); null or empty for the generic mood faces.</param>
/// <param name="HeldItemDefId">The item it holds, shown in the circle over its face; null for none.</param>
/// <param name="Caption">A word under the bar for the whole fight (the realm Māra's wheel holds); "" for none.</param>
public readonly record struct BossBarState(
    bool Alive,
    float Hp,
    float MaxHp,
    float Shield,
    float LockShare,
    string FaceId,
    string HeldItemDefId,
    string Caption);
