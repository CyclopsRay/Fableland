using Godot;

/// <summary>
/// Reads a text file from the project (<c>res://</c>) whole: the one door the Data layer's
/// loaders read through (<c>Fableland.Data.Balance</c>, T60 §4), so they touch no node types.
/// </summary>
public static class ResText
{
    /// <summary>The file's text, or null when there is no such file.</summary>
    public static string Read(string path) => FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path) : null;
}
