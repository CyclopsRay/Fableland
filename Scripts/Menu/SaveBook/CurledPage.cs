using System;
using System.Collections.Generic;
using Godot;

namespace Fableland.Menu;

/// <summary>
/// One page of the open book, measured on <c>SB-A-CLEAN</c> in the book's pixels (1376 × 768):
/// its top and bottom edges from left to right, straight sides between them. The paper bends
/// down into the gutter — both edges dip there — so a line written across the page follows the
/// same curl (the owner's brief 10: "make sure it is curved as the page roll"), and the writing
/// crowds a little toward the gutter, where the paper turns away from the eye.
/// </summary>
public sealed class PageShape
{
    private readonly Vector2[] _top;
    private readonly Vector2[] _bottom;
    private readonly float[] _topLength;
    private readonly float[] _bottomLength;

    /// <summary>True for the right page: its left edge is the gutter.</summary>
    public bool GutterOnLeft { get; }

    /// <summary>What part of the page is written on, in the page's own (u, v): u across, v down.</summary>
    public Rect2 Writing { get; }

    /// <summary>How much the writing crowds toward the gutter (0: evenly spread).</summary>
    public const float Curl = 0.26f;

    public PageShape(Vector2[] top, Vector2[] bottom, bool gutterOnLeft, Rect2 writing)
    {
        _top = top;
        _bottom = bottom;
        _topLength = Lengths(top);
        _bottomLength = Lengths(bottom);
        GutterOnLeft = gutterOnLeft;
        Writing = writing;
    }

    // SB-A-CLEAN, measured on a 20 px grid (2026-11-30).
    public static readonly PageShape Left = new(
        new Vector2[] { new(291, 137), new(400, 136), new(500, 137), new(560, 140), new(610, 145), new(645, 155), new(675, 172), new(686, 179) },
        new Vector2[] { new(221, 617), new(300, 620), new(400, 612), new(450, 607), new(560, 602), new(610, 609), new(650, 620), new(680, 637), new(697, 655) },
        gutterOnLeft: false, writing: new Rect2(0.08f, 0.055f, 0.80f, 0.885f));

    public static readonly PageShape Right = new(
        new Vector2[] { new(712, 172), new(735, 158), new(760, 149), new(800, 146), new(900, 148), new(1000, 153), new(1060, 157), new(1122, 160) },
        new Vector2[] { new(704, 655), new(730, 636), new(760, 625), new(810, 612), new(855, 607), new(900, 610), new(1000, 627), new(1050, 632), new(1100, 640), new(1150, 645), new(1190, 645), new(1210, 635), new(1220, 613) },
        gutterOnLeft: true, writing: new Rect2(0.12f, 0.055f, 0.80f, 0.885f));

    /// <summary>A point of the page: u across (0 at its left edge), v down.</summary>
    public Vector2 At(float u, float v) => Along(_top, _topLength, u).Lerp(Along(_bottom, _bottomLength, u), v);

    /// <summary>Where a point of the writing (x, y in 0…1 across the written area, as laid out
    /// flat) lands on the page.</summary>
    public Vector2 Written(float x, float y)
    {
        float rolled = GutterOnLeft ? x - Curl * x * (1f - x) : x + Curl * x * (1f - x);
        return At(Writing.Position.X + rolled * Writing.Size.X, Writing.Position.Y + y * Writing.Size.Y);
    }

    /// <summary>The page's outline (its top edge, then its bottom edge back).</summary>
    public Vector2[] Outline()
    {
        var points = new List<Vector2>(_top);
        for (int i = _bottom.Length - 1; i >= 0; i--) points.Add(_bottom[i]);
        return points.ToArray();
    }

    public bool Contains(Vector2 point) => Geometry2D.IsPointInPolygon(point, Outline());

    private static float[] Lengths(Vector2[] line)
    {
        var lengths = new float[line.Length];
        for (int i = 1; i < line.Length; i++) lengths[i] = lengths[i - 1] + line[i].DistanceTo(line[i - 1]);
        return lengths;
    }

    private static Vector2 Along(Vector2[] line, float[] lengths, float t)
    {
        float target = Math.Clamp(t, 0f, 1f) * lengths[^1];
        for (int i = 1; i < line.Length; i++)
            if (target <= lengths[i] || i == line.Length - 1)
            {
                float span = lengths[i] - lengths[i - 1];
                float f = span > 0f ? (target - lengths[i - 1]) / span : 0f;
                return line[i - 1].Lerp(line[i], Math.Clamp(f, 0f, 1f));
            }
        return line[^1];
    }
}

/// <summary>
/// Draws what is written on a page — a flat picture, the page's own <see cref="SubViewport"/>
/// — bent onto the page by a grid of triangles placed with <see cref="PageShape.Written"/>.
/// It sits at the stage's origin, so its local coordinates are the book's pixels, which is what
/// the page-light shader reads (Endless darkness relights the ink with the paper).
/// </summary>
public partial class CurledPage : Control
{
    private const int Columns = 28;
    private const int Rows = 20;

    private PageShape _shape;
    private Texture2D _writing;
    private Vector2[] _points;
    private Vector2[] _uvs;
    private Color[] _colours;
    private int[] _indices;

    public PageShape Shape => _shape;

    public void Setup(PageShape shape, Texture2D writing)
    {
        _shape = shape;
        _writing = writing;
        MouseFilter = MouseFilterEnum.Ignore;
        BuildMesh();
        QueueRedraw();
    }

    private void BuildMesh()
    {
        int count = (Columns + 1) * (Rows + 1);
        _points = new Vector2[count];
        _uvs = new Vector2[count];
        _colours = new Color[count];
        for (int row = 0; row <= Rows; row++)
            for (int column = 0; column <= Columns; column++)
            {
                int i = row * (Columns + 1) + column;
                float x = column / (float)Columns, y = row / (float)Rows;
                _points[i] = _shape.Written(x, y);
                _uvs[i] = new Vector2(x, y);
                _colours[i] = Colors.White;
            }
        var indices = new List<int>(Columns * Rows * 6);
        for (int row = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
            {
                int a = row * (Columns + 1) + column, b = a + 1, c = a + Columns + 1, d = c + 1;
                indices.AddRange(new[] { a, b, d, a, d, c });
            }
        _indices = indices.ToArray();
    }

    public override void _Draw()
    {
        if (_writing == null || _points == null) return;
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), _indices, _points, _colours, _uvs,
            null, null, _writing.GetRid());
    }
}
