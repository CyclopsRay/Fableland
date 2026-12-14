using System;
using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>Defines how a protagonist's universal basic-attack magazine behaves.
/// Gameplay.gdd §A.2.1 owns the contract; this table owns its tunable values.</summary>
public enum AmmoRespawnMode { Full, Empty }

public sealed class CharacterAmmoDef
{
    public string CharacterId { get; init; }
    public int Capacity { get; init; }
    public int ReloadSize { get; init; }
    public float ReloadDelaySec { get; init; }
    public bool RepeatReloadWhileMissing { get; init; }
    public float BaseAttackIntervalSec { get; init; }
    public AmmoRespawnMode RespawnMode { get; init; }
}

/// <summary>One protagonist's numeric file (T60 §2): the id the game uses, the kit class that
/// plays it, the file under <c>Data/Balance/</c>, and the type it reads through. A kit session
/// that gives its kit its own type changes <see cref="NumbersType"/> here.</summary>
public sealed record ProtagonistNumbersRow(string Id, string KitClass, string NumbersPath, Type NumbersType);

/// <summary>Read-only protagonist balance registry. Keep this pure C# so its values
/// remain headless-testable. Every protagonist's numbers live in its file under
/// <c>Data/Balance/Protagonists/</c> (T60, v0.16); this names the files.</summary>
public static class CharacterTable
{
    /// <summary>Every protagonist's file, in the roster's order.</summary>
    public static readonly IReadOnlyList<ProtagonistNumbersRow> Protagonists = new ProtagonistNumbersRow[]
    {
        new("Pomegraknight", "Pomegraknight", PomegraknightNumbers.Path, typeof(PomegraknightNumbers)),
        new("PumpKing", "PumpKing", PumpKingNumbers.Path, typeof(PumpKingNumbers)),
        new("Cleopastar", "Cleopastar", CleopastarNumbers.Path, typeof(CleopastarNumbers)),
        new("Pixolotl", "Pixolotl", PixolotlNumbers.Path, typeof(PixolotlNumbers)),
        new("Sifu Pangda", "SifuPangda", SifuPangdaNumbers.Path, typeof(SifuPangdaNumbers)),
    };

    /// <summary>The row of a protagonist id ("Sifu Pangda"), or null.</summary>
    public static ProtagonistNumbersRow RowOf(string id)
    {
        foreach (ProtagonistNumbersRow row in Protagonists) if (row.Id == id) return row;
        return null;
    }

    /// <summary>The row a kit class plays ("SifuPangda"), or null: what a fighter reads by default.</summary>
    public static ProtagonistNumbersRow RowOfKit(string kitClass)
    {
        foreach (ProtagonistNumbersRow row in Protagonists) if (row.KitClass == kitClass) return row;
        return null;
    }

    /// <summary>The row whose file this is, or null.</summary>
    public static ProtagonistNumbersRow RowOfPath(string numbersPath)
    {
        foreach (ProtagonistNumbersRow row in Protagonists) if (row.NumbersPath == numbersPath) return row;
        return null;
    }

    /// <summary>A protagonist's ORIGINAL max HP: its kind's own <c>body.hp</c>, before anything a run
    /// adds (a fire spirit heals a share of this, whatever the fighter has grown to: NODES §5.5). For
    /// code with no body at hand; a fighter with no file of its own has the shared fighter's.</summary>
    public static float BaseHpOf(string protagonistId) =>
        Balance.Section<BodyNumbers>(RowOf(protagonistId)?.NumbersPath ?? SharedFighterNumbers.Path, "body").Hp;

    /// <summary>Whether this protagonist's kit winds the field's tape back. A party with one
    /// records the field from the fight's first tick (<c>RewindTimeline</c>; Pixolotl.gdd, Shift).</summary>
    public static bool WindsTheTape(string protagonistId) => protagonistId == "Pixolotl";

    /// <summary>A protagonist's magazine, from its file's <c>magazine</c>: for code with no body
    /// at hand (a benched protagonist's reload). A body reads its own through its instance.</summary>
    public static bool TryGetAmmo(string characterId, out CharacterAmmoDef def)
    {
        ProtagonistNumbersRow row = RowOf(characterId);
        def = row != null && Balance.HasSection(row.NumbersPath, "magazine")
            ? Balance.Section<MagazineNumbers>(row.NumbersPath, "magazine").ToAmmoDef(characterId)
            : null;
        return def != null;
    }
}
