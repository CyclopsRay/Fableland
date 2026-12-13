using System;
using System.Collections.Generic;

namespace Fableland.Data;

/// <summary>
/// Registry for arena event definitions (Gameplay.gdd §A.6): an event's id and the storm its numeric file holds
/// (<see cref="EnvironmentStormNumbers"/>). Adding lava or meteor night means adding a definition, its file and its
/// event behaviour, never extending the tsunami trigger with another switch. Since the tsunami's numbers moved to
/// <c>Hazards/Tsunami.json</c> (T60) this holds no number of its own.
/// </summary>
public static class EnvironmentEventDefs
{
    private static readonly Dictionary<string, Func<EnvironmentStormNumbers>> ById = new(StringComparer.Ordinal)
    {
        ["tsunami"] = () => TsunamiNumbers.Load().Storm,
    };

    public static bool TryGet(string id, out EnvironmentStormNumbers storm)
    {
        storm = id != null && ById.TryGetValue(id, out Func<EnvironmentStormNumbers> read) ? read() : null;
        return storm != null;
    }
}
