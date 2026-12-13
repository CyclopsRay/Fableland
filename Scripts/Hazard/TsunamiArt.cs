using System.Collections.Generic;
using System.Text.Json;
using Godot;

/// <summary>
/// The tsunami's picture and its measures (<c>hazard_tsunami.wave.json</c>, written by
/// <c>Tools/realm_art/vk_tsunami.py</c>): the painted wave, its face on the picture's left, and the top of its
/// silhouette as shares of the picture (u from the face, v from the crest). The wave draws the picture over its box
/// above the floor and builds its hitbox from <see cref="Top"/>, so the picture's box and the hit envelope are one
/// contract (Gameplay.gdd §A.6.1). Read once, cached; presentation data, not balance.
/// </summary>
public sealed class TsunamiArt
{
    public const string SidecarPath = "res://Assets/Sprites/Tiles/VanillaKingdom/Hazard/hazard_tsunami.wave.json";
    private const string Folder = "res://Assets/Sprites/Tiles/VanillaKingdom/Hazard/";

    private static TsunamiArt _cached;

    public Texture2D Picture { get; private init; }

    /// <summary>The silhouette's top from the face (u 0) to the end of the wash (u 1); v 0 is the crest, 1 the base.</summary>
    public IReadOnlyList<Vector2> Top { get; private init; }

    /// <summary>The crest's front-most point: where the spray leaves.</summary>
    public Vector2 Lip { get; private init; }

    /// <summary>The highest point of the crest.</summary>
    public Vector2 Crest { get; private init; }

    /// <summary>What went wrong reading it, or null.</summary>
    public string Problem { get; private init; }

    /// <summary>The art, read once. Never null: a missing or broken sidecar gives a plain box (Top along v 0) and a
    /// <see cref="Problem"/> the wave reports.</summary>
    public static TsunamiArt Load()
    {
        if (_cached != null) return _cached;
        _cached = Read();
        return _cached;
    }

    private static TsunamiArt Read()
    {
        var box = new List<Vector2> { new(0f, 0f), new(1f, 0f) };
        string text = Godot.FileAccess.FileExists(SidecarPath) ? Godot.FileAccess.GetFileAsString(SidecarPath) : null;
        if (string.IsNullOrEmpty(text))
            return new TsunamiArt { Top = box, Lip = new Vector2(0f, 0.3f), Crest = new Vector2(0.2f, 0f), Problem = $"no sidecar at {SidecarPath}" };
        try
        {
            using JsonDocument doc = JsonDocument.Parse(text);
            JsonElement root = doc.RootElement;
            var top = new List<Vector2>();
            foreach (JsonElement p in root.GetProperty("top").EnumerateArray())
                top.Add(new Vector2(p[0].GetSingle(), p[1].GetSingle()));
            Vector2 Point(string key) { JsonElement e = root.GetProperty(key); return new Vector2(e[0].GetSingle(), e[1].GetSingle()); }
            string picture = root.GetProperty("picture").GetString();
            Texture2D texture = ResourceLoader.Exists(Folder + picture) ? ResourceLoader.Load<Texture2D>(Folder + picture) : null;
            string problem = texture == null ? $"the picture {Folder + picture} does not load" : null;
            if (root.GetProperty("faces").GetString() != "left") problem = "the picture must face left (its face on its left: the game mirrors it for a wave running east)";
            if (top.Count < 2 || top[0].X != 0f || top[^1].X != 1f) problem = "its top must run from u 0 to u 1";
            return new TsunamiArt { Picture = texture, Top = top.Count >= 2 ? top : box, Lip = Point("lip"), Crest = Point("crest"), Problem = problem };
        }
        catch (System.Exception e)
        {
            return new TsunamiArt { Top = box, Lip = new Vector2(0f, 0.3f), Crest = new Vector2(0.2f, 0f), Problem = $"{SidecarPath}: {e.Message}" };
        }
    }
}
