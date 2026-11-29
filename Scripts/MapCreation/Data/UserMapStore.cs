namespace Fableland.MapCreation.Data;

using System.IO;

/// <summary>
/// Where a player's own maps are kept under <c>user://</c>, and why there are two folders.
///
/// <c>user://</c> is one folder shared by every checkout of the game on a machine, and the
/// map grid changed from 2 m to 1 m cells (format 3, <see cref="MapGridUpgrade"/>). A build
/// from before the change would read a format-3 file as 2 m cells, and saving it there would
/// write those numbers back as format 2. So this build keeps what it saves in a folder of
/// its own, <see cref="Folder"/>, and only READS the older one: a map made before the change
/// is shown and played as it was (upgraded in memory), and the first save here writes this
/// build's copy, which from then on is the one this build uses. The older file is left as
/// it is for the older build.
///
/// A map's file is <c>&lt;id&gt;.json</c> in either folder; the id is what makes the copy in
/// <see cref="Folder"/> stand in for the one in <see cref="OlderFolder"/>. Pure C#: callers
/// pass the absolute path of <c>user://</c>.
/// </summary>
public static class UserMapStore
{
    /// <summary>This build's maps: format 3, the 1 m grid.</summary>
    public const string Folder = "maps_1m";

    /// <summary>Maps saved by a build on the 2 m grid (formats 1 and 2). Read, never written.</summary>
    public const string OlderFolder = "maps";

    public static string FolderIn(string userRoot) => Path.Combine(userRoot ?? "", Folder);

    public static string OlderFolderIn(string userRoot) => Path.Combine(userRoot ?? "", OlderFolder);

    /// <summary>Where the map with this id is saved — always this build's folder.</summary>
    public static string SavePath(string userRoot, string id) => Path.Combine(FolderIn(userRoot), id + ".json");

    /// <summary>The file to open for this id: this build's copy if it has one, else the older
    /// build's, else null.</summary>
    public static string Find(string userRoot, string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        string current = SavePath(userRoot, id);
        if (File.Exists(current)) return current;
        string older = Path.Combine(OlderFolderIn(userRoot), id + ".json");
        return File.Exists(older) ? older : null;
    }
}
