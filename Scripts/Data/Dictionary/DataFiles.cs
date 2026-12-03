using System;
using System.Collections.Generic;
using Godot;

namespace Fableland.Data.DictionaryData;

/// <summary>
/// How the dictionary reads <c>res://</c> (Docs/Dictionary.gdd, T60 §5). The reader and the resolver
/// take this seam, never the engine, so they stay plain C#; <see cref="ResDataFiles"/> is the game's
/// side of it. Nothing here ever writes: the dictionary only reads.
/// </summary>
public interface IDataFiles
{
    /// <summary>The whole text of a file, or null when there is none.</summary>
    string ReadText(string resPath);

    /// <summary>The names (not paths) of the files in a folder with the extension, sorted; empty when
    /// the folder does not exist.</summary>
    IReadOnlyList<string> ListFiles(string resFolder, string extension);

    /// <summary>Whether a file or an imported resource (a texture) is at the path.</summary>
    bool Exists(string resPath);
}

/// <summary>The game's files: <c>FileAccess</c> and <c>DirAccess</c> over <c>res://</c>.</summary>
public sealed class ResDataFiles : IDataFiles
{
    public static readonly ResDataFiles Instance = new();

    public string ReadText(string resPath) =>
        FileAccess.FileExists(resPath) ? FileAccess.GetFileAsString(resPath) : null;

    public IReadOnlyList<string> ListFiles(string resFolder, string extension)
    {
        var names = new List<string>();
        if (!DirAccess.DirExistsAbsolute(resFolder)) return names;
        foreach (string name in DirAccess.GetFilesAt(resFolder))
            if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) names.Add(name);
        names.Sort(StringComparer.Ordinal);
        return names;
    }

    // An exported game holds a texture as its import, not the .png: ask the resource loader too.
    public bool Exists(string resPath) =>
        !string.IsNullOrWhiteSpace(resPath) && (FileAccess.FileExists(resPath) || ResourceLoader.Exists(resPath));
}
