namespace Fableland.Obstacles;

using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

/// <summary>
/// A haunted plant's painted look (KingdomOfHorror.gdd §10; Docs/_handoff/kh-art.md §4): three
/// stills — sprout, young, grown — on one canvas with one root point, and the growth between them,
/// each plant its own (the tree, and the four of the vine's family: §5.2a),
/// one sheet of frames in order with how tall the plant stands in each. The stills are what it
/// rests on (64 px per metre); the frames only carry it from one to the next (Rika's 256 px,
/// drawn enlarged). Everything here is measured by the art's tools
/// (<c>Tools/realm_art/khd_stages.py</c>, <c>khd_growth.py</c>) and read from their two sidecars:
/// nothing about the art is a number in code.
///
/// A plant is drawn from its root, growing up; the caller turns the canvas for the other
/// directions. It is sized by one length: how tall its grown stage stands, world px.
/// </summary>
public sealed class ObstacleArt
{
    public const string Folder = "res://Assets/Sprites/Obstacles/";

    /// <summary>Sprout, young, grown.</summary>
    public Texture2D[] Stills { get; private set; }
    /// <summary>The three stills' files, and the growth's sheet (<c>res://</c> paths): each plant has its own.</summary>
    public string[] StillPaths { get; private set; }
    public string SheetPath { get; private set; }
    /// <summary>How tall the grown stage was drawn for, metres: a plant longer than this would be a
    /// still scaled up (the art's tool draws each for the longest its file allows).</summary>
    public float FullM { get; private set; }
    /// <summary>Each still's height as a share of the grown one.</summary>
    public float[] StillShare { get; private set; }
    private Vector2 _stillRoot;
    private float _stillFullPx;

    public Texture2D Grow { get; private set; }
    public int Frames { get; private set; }
    /// <summary>How tall the plant stands in each frame, as a share of the grown one; never falling.</summary>
    public float[] Share { get; private set; }
    /// <summary>The frame the young stage rests on.</summary>
    public int YoungFrame { get; private set; }
    private int _columns;
    private Vector2 _cell;
    private Vector2 _growRoot;
    private float _growFullPx;

    /// <summary>How thick its stem is, as a share of the grown stage's height.</summary>
    public float ColumnShare { get; private set; }
    /// <summary>How much of the grown stage's height the game's body covers (a tree's trunk reaches
    /// the fork of its crown; the claws above are picture).</summary>
    public float BodyShare { get; private set; }

    private static readonly Dictionary<string, ObstacleArt> Cache = new();

    /// <summary>The look of a plant (<c>HauntedVine</c> / <c>vine</c>), or null when its art is not
    /// in the project (a checkout before its import): the caller then draws its plain shape.</summary>
    public static ObstacleArt For(string plant, string stem)
    {
        if (Cache.TryGetValue(plant, out ObstacleArt found)) return found;
        ObstacleArt art = null;
        try
        {
            art = Load(Folder + plant + "/", stem);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            GD.PushWarning($"ObstacleArt: {plant}'s sidecars do not read ({e.Message}); it is drawn plain");
        }
        Cache[plant] = art;
        return art;
    }

    private static ObstacleArt Load(string dir, string stem)
    {
        string stagesText = ResText.Read(dir + stem + "_stages.json");
        string growText = ResText.Read(dir + stem + "_grow.json");
        if (stagesText == null || growText == null) return null;
        using JsonDocument stages = JsonDocument.Parse(stagesText);
        using JsonDocument grow = JsonDocument.Parse(growText);
        JsonElement s = stages.RootElement, g = grow.RootElement;

        var art = new ObstacleArt
        {
            _stillRoot = Pair(s.GetProperty("root")),
            _stillFullPx = s.GetProperty("full_m").GetSingle() * s.GetProperty("px_per_m").GetSingle(),
            FullM = s.GetProperty("full_m").GetSingle(),
            ColumnShare = s.GetProperty("column_share").GetSingle(),
            BodyShare = s.GetProperty("body_share").GetSingle(),
            Frames = g.GetProperty("frames").GetInt32(),
            _columns = g.GetProperty("columns").GetInt32(),
            _cell = Pair(g.GetProperty("frame")),
            _growRoot = Pair(g.GetProperty("root")),
            _growFullPx = g.GetProperty("full_px").GetSingle(),
            YoungFrame = g.GetProperty("stage_frames").GetProperty("2").GetInt32(),
        };

        var stills = new List<Texture2D>();
        var stillPaths = new List<string>();
        var stillShare = new List<float>();
        foreach (JsonElement stage in s.GetProperty("stages").EnumerateArray())
        {
            string path = dir + stage.GetProperty("still").GetString();
            if (!ResourceLoader.Exists(path)) return null;
            stills.Add(ResourceLoader.Load<Texture2D>(path));
            stillPaths.Add(path);
            stillShare.Add(stage.GetProperty("height_share").GetSingle());
        }
        string sheet = dir + g.GetProperty("sheet").GetString();
        if (stills.Count != 3 || !ResourceLoader.Exists(sheet)) return null;
        art.Stills = stills.ToArray();
        art.StillPaths = stillPaths.ToArray();
        art.SheetPath = sheet;
        art.StillShare = stillShare.ToArray();
        art.Grow = ResourceLoader.Load<Texture2D>(sheet);

        // A frame is found by height, so the heights must never fall: a clip that settles into its
        // end pose sinks a pixel or two (RikaAnimation.md §12).
        var share = new List<float>();
        float top = 0f;
        foreach (JsonElement h in g.GetProperty("height_share").EnumerateArray())
        {
            top = Mathf.Max(top, h.GetSingle());
            share.Add(top);
        }
        if (share.Count != art.Frames || art.Frames < 2 || art._stillFullPx <= 0f || art._growFullPx <= 0f) return null;
        art.Share = share.ToArray();
        art.YoungFrame = Mathf.Clamp(art.YoungFrame, 0, art.Frames - 1);
        return art;
    }

    private static Vector2 Pair(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle());

    /// <summary>The frame in which the plant stands as tall as <paramref name="share"/> of its grown
    /// height (the first that reaches it).</summary>
    public int FrameFor(float share)
    {
        int lo = 0, hi = Frames - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (Share[mid] >= share) hi = mid;
            else lo = mid + 1;
        }
        return lo;
    }

    /// <summary>A still, its root at the canvas's origin: <paramref name="fullPx"/> is how tall the
    /// grown stage stands, <paramref name="across"/> widens or slims it.</summary>
    public void DrawStill(CanvasItem on, int stage, float fullPx, float across, Color modulate)
    {
        Texture2D tex = Stills[Mathf.Clamp(stage, 0, Stills.Length - 1)];
        float k = fullPx / _stillFullPx;
        var scale = new Vector2(k * across, k);
        on.DrawTextureRect(tex, new Rect2(-_stillRoot * scale, tex.GetSize() * scale), false, modulate);
    }

    /// <summary>A frame of the growth, placed and sized as a still is.</summary>
    public void DrawFrame(CanvasItem on, int frame, float fullPx, float across, Color modulate)
    {
        frame = Mathf.Clamp(frame, 0, Frames - 1);
        float k = fullPx / _growFullPx;
        var scale = new Vector2(k * across, k);
        var source = new Rect2(frame % _columns * _cell.X, frame / _columns * _cell.Y, _cell.X, _cell.Y);
        on.DrawTextureRectRegion(Grow, new Rect2(-_growRoot * scale, _cell * scale), source, modulate);
    }
}
