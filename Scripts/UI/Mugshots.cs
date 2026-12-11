using System.Collections.Generic;
using Fableland.Data;
using Godot;

namespace Fableland.UI;

/// <summary>
/// Finds and loads a fighter's faces (<see cref="MugshotTable"/> names them). Every place that
/// shows a mugshot asks here, so that a fighter with a set, one with a single old face and one
/// with nothing all resolve by the same rule.
/// </summary>
public static class Mugshots
{
    private static readonly Dictionary<string, Texture2D> Cache = new();

    /// <summary>True when the fighter has its own face for every band.</summary>
    public static bool HasSet(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        foreach (HpBand band in MugshotTable.Bands)
            if (!ResourceLoader.Exists(MugshotTable.FacePath(id, band))) return false;
        return true;
    }

    /// <summary>The fighter's own face for a band, or null when it has no set.</summary>
    public static string FacePath(string id, HpBand band)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        string path = MugshotTable.FacePath(id, band);
        return ResourceLoader.Exists(path) ? path : null;
    }

    /// <summary>The fighter's one old face, or null.</summary>
    public static string SingleFacePath(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        string path = MugshotTable.SingleFacePath(id);
        return ResourceLoader.Exists(path) ? path : null;
    }

    /// <summary>The face that stands for the fighter where no HP is shown, or null.</summary>
    public static string IdentityPath(string id) => FacePath(id, MugshotTable.Identity) ?? SingleFacePath(id);

    /// <summary>The face a portrait shows for a fighter in an HP band, and its tint: its own face for the band
    /// when it has a set; else its one old face, flushing red as HP falls and grey when it is down; else
    /// the generic mood face for the band. The player's portrait and the boss's bar both ask here, so a
    /// boss's face changes at the same thresholds as a protagonist's (<see cref="MugshotTable.BandOf"/>).</summary>
    public static (string Path, Color Tint) Portrait(string id, HpBand band)
    {
        string own = FacePath(id, band);
        string single = own == null ? SingleFacePath(id) : null;
        string path = own ?? single ?? MugshotTable.GenericPath(band);
        Color tint = single == null ? Colors.White : band switch
        {
            HpBand.Dead => new Color(0.35f, 0.35f, 0.38f),
            HpBand.Critical => new Color(1f, 0.45f, 0.45f),
            HpBand.Low => new Color(1f, 0.72f, 0.72f),
            _ => Colors.White,
        };
        return (path, tint);
    }

    /// <summary>A face as a texture, with mipmaps, loaded once. Null for a null or missing path.
    /// Mipmaps are built here because a face is painted at 256 px and drawn at 84 px in the
    /// portrait and 36 px in the Switch slot, and import settings do not travel with the
    /// repository (KNOWLEDGE v0.11.4); the node showing it must filter with mipmaps
    /// (<see cref="Smooth"/>). Headless there is no image to read, and the plain texture
    /// is returned.</summary>
    public static Texture2D Load(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (Cache.TryGetValue(path, out Texture2D cached) && GodotObject.IsInstanceValid(cached)) return cached;
        if (!ResourceLoader.Exists(path)) return null;
        var texture = ResourceLoader.Load<Texture2D>(path);
        if (texture == null) return null;
        Texture2D result = texture;
        Image image = texture.GetImage();
        if (image != null && !image.IsEmpty() && (!image.IsCompressed() || image.Decompress() == Error.Ok)
            && (image.HasMipmaps() || image.GenerateMipmaps() == Error.Ok))
            result = ImageTexture.CreateFromImage(image);
        Cache[path] = result;
        return result;
    }

    /// <summary>Make a node that shows a face shrink it cleanly.</summary>
    public static void Smooth(CanvasItem item)
    {
        if (item != null) item.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
    }
}
