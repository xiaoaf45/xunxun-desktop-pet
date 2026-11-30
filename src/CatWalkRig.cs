using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XunXun;

static class CatWalkRig
{
    private static readonly Rect Canvas = new(0, 0, PetArt.CanvasWidth, 122);
    private static readonly Geometry Torso = Shape("M-2,-2 H138 V82 H95 Q90,84 83,84 L66,85 Q57,88 50,87 Q42,84 34,84 H-2 Z");
    private static readonly Geometry NearHind = Shape("M31,74 Q43,70 53,75 L55,86 L44,94 L43,108 H22 V93 L26,85 Z");
    private static readonly Geometry NearFore = Shape("M60,67 Q73,65 84,72 L83,83 L79,95 L85,99 V109 H64 L61,95 L59,82 Z");
    private static readonly Geometry FarHind = Shape("M47,81 L61,82 L60,94 L64,100 L63,104 H45 L44,95 Z");
    private static readonly Geometry FarFore = Shape("M83,79 L96,78 L96,90 L100,96 L108,99 V106 H85 L81,93 Z");

    public static void Draw(DrawingContext dc, BitmapSource art, PetScene state)
    {
        double blend = state.GaitAmount;
        double body = .72 * Math.Sin(state.WalkDistance / CatGait.Stride * Math.Tau * 2) * blend;
        Limb(dc, art, FarHind, CatGait.FootAt(state.WalkDistance, CatLeg.FarHind), 103, body, state);
        Limb(dc, art, FarFore, CatGait.FootAt(state.WalkDistance, CatLeg.FarFore), 105, body, state);
        Limb(dc, art, NearHind, CatGait.FootAt(state.WalkDistance, CatLeg.NearHind), 105, body, state);
        Limb(dc, art, NearFore, CatGait.FootAt(state.WalkDistance, CatLeg.NearFore), 107, body, state);
        dc.PushTransform(new TranslateTransform(0, body));
        dc.PushClip(Torso);
        dc.DrawImage(art, Canvas);
        dc.Pop();
        dc.Pop();
    }

    private static void Limb(DrawingContext dc, BitmapSource art, Geometry clip, CatFoot foot, double ground,
        double body, PetScene state)
    {
        // Flex only below the shoulder and hip. The upper pose covers the attachment seam.
        const double socket = 81;
        double length = ground - socket;
        double shear = foot.Forward * state.GaitAmount * state.HorizontalTravel / length;
        double shorten = (foot.Lift * state.GaitAmount + body) / length;
        var transform = new Matrix(1, 0, shear, 1 - shorten, -shear * socket, body + shorten * socket);
        dc.PushTransform(new MatrixTransform(transform));
        dc.PushClip(clip);
        dc.DrawImage(art, Canvas);
        dc.Pop();
        dc.Pop();
    }

    private static Geometry Shape(string path)
    {
        var shape = Geometry.Parse(path);
        shape.Freeze();
        return shape;
    }
}
