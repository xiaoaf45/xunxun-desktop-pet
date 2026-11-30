using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XunXun;

static class CatWalkRig
{
    private sealed record LegLayer(CatLeg Slot, Geometry Shin, Geometry Paw, Point Ankle, double Length);

    private static readonly Rect Canvas = new(0, 0, PetArt.CanvasWidth, 122);
    private static readonly Geometry Torso = Shape("M-2,-2 H138 V75 H97 C95,80 92,83.5 87,84 "
        + "C82,84.5 80,85.2 76,85.4 C71,85.7 67,85.4 62,86.2 C55,88.3 51,88.8 45,86.8 "
        + "C41,85.2 37,85 34,84 H-2 Z");
    private static readonly Brush TorsoEdge = Feather();
    private static readonly Pen FarForeJoint = JointPen();
    private static readonly LegLayer[] Layers =
    [
        new(CatLeg.FarHind,
            Shape("M47.5,80 Q54,80 59.5,84 L59,93.5 L61,98.5 Q56,101 48,100 L46,94 Z"),
            Shape("M47.5,96 Q52,93.8 59,95.7 Q63.7,97.7 63.7,101 L62,104 H46 L45.7,100 Z"),
            new(54, 97), 20),
        new(CatLeg.FarFore,
            Shape("M89.3,85 Q92,82.8 95.4,82.5 L96,89 L100.3,98.2 Q97,101 89.7,100 L86,93 L84.8,88.5 Q87,86 89.3,85 Z"),
            Shape("M87.6,97.1 Q92.7,93.7 98.8,95.6 Q104.7,97.5 105.5,101 L105.2,107 H87 L85.3,101 Z"),
            new(94, 98), 23),
        new(CatLeg.NearHind,
            Shape("M35.5,73.5 Q44,70.8 49.2,76.5 L50,84 Q43,89 39.7,94 L39.5,100.4 Q32,102 24.7,100.3 L24.7,92 L29.2,84.5 Z"),
            Shape("M24,96.8 Q29,93.6 36,96 Q41,97.8 41.8,101.8 L41.2,106.5 H22.3 V100 Z"),
            new(32, 98), 26),
        new(CatLeg.NearFore,
            Shape("M63.1,71 Q70,68 77.1,71.2 Q80,75 79.2,82.2 L78.6,97.8 Q74,101 65.4,100.1 L62.3,92 L61.4,82 Z"),
            Shape("M64.8,99 Q70,95.4 77.4,96.9 Q83.7,97.3 84.7,102 L84.5,109 H64.1 L63.8,103 Z"),
            new(73.5, 99), 27)
    ];

    public static void Draw(DrawingContext dc, BitmapSource art, PetScene state)
    {
        double blend = state.GaitAmount;
        if (blend <= 0)
        {
            dc.DrawImage(art, Canvas);
            return;
        }

        double body = .72 * Math.Sin(state.WalkDistance / CatGait.Stride * Math.Tau * 2) * blend;
        foreach (var layer in Layers)
            DrawLeg(dc, art, layer, state, body);
        dc.PushTransform(new TranslateTransform(0, body));
        dc.PushClip(Torso);
        dc.PushOpacityMask(TorsoEdge);
        dc.DrawImage(art, Canvas);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private static void DrawLeg(DrawingContext dc, BitmapSource art, LegLayer layer, PetScene state, double body)
    {
        var foot = CatGait.FootAt(state.WalkDistance, layer.Slot);
        var offset = new Vector(foot.Forward * state.GaitAmount * state.HorizontalTravel, -foot.Lift * state.GaitAmount);
        var rotation = ShinRotation(layer.Ankle, layer.Length, offset.X);
        if (layer.Slot == CatLeg.FarFore)
        {
            // The unmarked shoulder is behind the chest and the textured part of the shin.
            var shoulder = new Point(91, 79.4 + body);
            var join = rotation.Transform(new Point(92, 88)) + offset;
            dc.DrawLine(FarForeJoint, shoulder, join);
        }
        // The shin pivots at the ankle, and the paw moves independently with its original proportions.
        dc.PushTransform(new TranslateTransform(offset.X, offset.Y));
        dc.PushTransform(new MatrixTransform(rotation));
        dc.PushClip(layer.Shin);
        dc.DrawImage(art, Canvas);
        dc.Pop();
        dc.Pop();
        dc.PushClip(layer.Paw);
        dc.DrawImage(art, Canvas);
        dc.Pop();
        dc.Pop();
    }

    internal static Matrix ShinRotation(Point ankle, double length, double travel)
    {
        var matrix = Matrix.Identity;
        double angle = -Math.Atan2(travel, length) * 180 / Math.PI;
        matrix.RotateAt(angle, ankle.X, ankle.Y);
        return matrix;
    }

    private static Pen JointPen()
    {
        var color = new LinearGradientBrush(Color.FromRgb(204, 142, 88), Color.FromRgb(222, 116, 43), 72);
        var pen = new Pen(color, 7.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    }

    private static Brush Feather()
    {
        var alpha = new LinearGradientBrush(Colors.White, Colors.Transparent, new Point(0, 84.1), new Point(0, 88.5))
        {
            MappingMode = BrushMappingMode.Absolute
        };
        alpha.Freeze();
        return alpha;
    }

    private static Geometry Shape(string path)
    {
        var shape = Geometry.Parse(path);
        shape.Freeze();
        return shape;
    }
}
