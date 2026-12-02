using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace XunXun;

sealed class PetDrawing
{
    private readonly Dictionary<string, Geometry> paths = new();
    private readonly Dictionary<string, Brush> brushes = new();
    private readonly Dictionary<(string, double), Pen> pens = new();

    private Brush Paint(string color)
    {
        if (brushes.TryGetValue(color, out var brush)) return brush;
        brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brushes[color] = brush;
    }

    private Pen Stroke(string color, double width)
    {
        if (pens.TryGetValue((color, width), out var pen)) return pen;
        pen = new Pen(Paint(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pens[(color, width)] = pen;
    }

    public void Shape(DrawingContext dc, string data, string? fill, string? line = null, double width = 1)
    {
        if (!paths.TryGetValue(data, out var path))
        {
            path = Geometry.Parse(data);
            path.Freeze();
            paths.Add(data, path);
        }
        dc.DrawGeometry(fill is null ? null : Paint(fill), line is null ? null : Stroke(line, width), path);
    }

    public void Oval(DrawingContext dc, double x, double y, double rx, double ry,
        string fill, string? line = null, double width = 1) =>
        dc.DrawEllipse(Paint(fill), line is null ? null : Stroke(line, width), new Point(x, y), rx, ry);

    public void Quad(DrawingContext dc, Point a, Point b, Point c, Point d, string fill, string? outline = null)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(a, true, true);
            path.LineTo(b, true, false);
            path.LineTo(c, true, false);
            path.LineTo(d, true, false);
        }
        dc.DrawGeometry(Paint(fill), outline is null ? null : Stroke(outline, 1), shape);
    }

}
