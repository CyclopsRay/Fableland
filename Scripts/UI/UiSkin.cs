using System;
using System.Collections.Generic;
using Godot;

namespace Fableland.UI;

/// <summary>
/// Where the HUD's pictures come from (Docs/HUD.gdd §5; the owner, 2026-12-12: "in the future we want to
/// use different styles of heart in different realms, so make this part, all the UI, read the realm's
/// specific UI icons first, if doesn't exist then use the current default"). Every HUD picture has a
/// name (<c>heart_full</c>, <c>boss_bar_hp</c> …). A fight looks for it in its realm's folder, then in
/// the folder of its world's main realm, then in the default set:
/// <code>
///   res://Assets/Sprites/UI/Realms/&lt;realm&gt;/&lt;name&gt;.png | .svg | .webp   (the map's realm: vk, hc, ln …)
///   res://Assets/Sprites/UI/Realms/&lt;main&gt;/&lt;name&gt;…                        (its world's main realm: kh for hc)
///   res://Assets/Sprites/UI/&lt;name&gt;.svg | .png | .webp                     (the default)
/// </code>
/// So a realm that draws its own hearts adds two files, and keeps every other default. Realm ids are the
/// tile sets' (<c>TileSets</c>), lower case, the same keys its art folders use.
/// </summary>
public sealed class UiSkin
{
    public const string Root = "res://Assets/Sprites/UI";
    public const string RealmsFolder = Root + "/Realms";
    public static readonly string[] Extensions = { ".png", ".svg", ".webp" };

    /// <summary>The default set: no realm draws anything.</summary>
    public static readonly UiSkin Default = new(null, null);

    private readonly Dictionary<string, string> _paths = new();
    private static readonly Dictionary<string, Texture2D> Textures = new();

    /// <param name="realm">The fight's realm (its map's tile set), or null.</param>
    /// <param name="mainRealm">The main realm of the fight's world, or null; looked in after <paramref name="realm"/>.</param>
    public UiSkin(string realm, string mainRealm)
    {
        Realm = Clean(realm);
        MainRealm = Clean(mainRealm);
        var folders = new List<string>();
        if (Realm != null) folders.Add(RealmsFolder + "/" + Realm);
        if (MainRealm != null && MainRealm != Realm) folders.Add(RealmsFolder + "/" + MainRealm);
        folders.Add(Root);
        Folders = folders;
    }

    public string Realm { get; }
    public string MainRealm { get; }

    /// <summary>The folders a picture is looked for in, most particular first; the default set last.</summary>
    public IReadOnlyList<string> Folders { get; }

    /// <summary>The file this skin draws <paramref name="name"/> from, or null when not even the default
    /// set has it.</summary>
    public string PathOf(string name)
    {
        if (_paths.TryGetValue(name, out string known)) return known;
        string path = Resolve(name, Folders, file => ResourceLoader.Exists(file));
        _paths[name] = path;
        return path;
    }

    /// <summary>The picture itself (loaded once for every skin), or null.</summary>
    public Texture2D Texture(string name)
    {
        string path = PathOf(name);
        if (path == null) return null;
        if (Textures.TryGetValue(path, out Texture2D cached) && GodotObject.IsInstanceValid(cached)) return cached;
        var texture = ResourceLoader.Load<Texture2D>(path);
        if (texture != null) Textures[path] = texture;
        return texture;
    }

    /// <summary>The rule itself, with the file test handed in (a check asks it of files that do not
    /// exist): the first folder, in order, that has the name under any extension.</summary>
    public static string Resolve(string name, IReadOnlyList<string> folders, Func<string, bool> exists)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        foreach (string folder in folders)
            foreach (string extension in Extensions)
            {
                string path = folder + "/" + name + extension;
                if (exists(path)) return path;
            }
        return null;
    }

    private static string Clean(string id) =>
        string.IsNullOrWhiteSpace(id) ? null : id.Trim().ToLowerInvariant();
}
