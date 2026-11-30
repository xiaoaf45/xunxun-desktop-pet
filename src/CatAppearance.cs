using System;
using System.Windows;
using System.Windows.Media;

namespace XunXun;

sealed class CatAppearance() : PetAppearance("ginger-cat", "橘猫")
{
    private const string Ink = "#43293A";
    private const string Fur = "#FFC078";
    private const string Shade = "#E88953";
    private const string Stripe = "#BC5E41";
    private const string Cream = "#FFF1D7";
    private const string Pink = "#F49188";

    public override Point RaisedPawOrigin => new(104, 84);

    public override void DrawBody(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        dc.PushTransform(new RotateTransform(pose.TailAngle, 35, 87));
        draw.Shape(dc, "M43,90 C23,98 10,86 12,72 C13,65 8,62 8,57 C9,47 22,49 27,60 C33,72 25,78 35,81 L43,80 Z",
            Fur, Ink, 2.5);
        draw.Shape(dc, "M13,60 Q20,65 27,63 M14,71 Q20,75 28,73 M17,83 Q25,85 31,80", null, Stripe, 2.8);
        dc.Pop();

        draw.Oval(dc, 51 + pose.Stride, 99 - Math.Max(0, pose.Wiggle) * 8, 12, 7, Shade, Ink, 2.4);
        draw.Oval(dc, 85 - pose.Stride + pose.Kick * 18, 99 - pose.Kick * 8 + Math.Min(0, pose.Wiggle) * 8, 13, 7, Cream, Ink, 2.4);
        draw.Shape(dc, "M38,75 C38,63 54,58 73,59 C91,59 108,68 108,84 C108,96 95,103 73,103 C50,103 34,95 38,75 Z",
            Fur, Ink, 2.5);
        draw.Shape(dc, "M56,89 C64,82 83,82 92,90 Q96,97 86,100 Q72,104 60,100 Q53,97 56,89 Z", Cream);

        dc.PushTransform(new RotateTransform(pose.Wiggle * 14, 46, 47));
        draw.Shape(dc, "M38,51 L35,23 Q34,16 41,20 L64,38 Z", Fur, Ink, 2.6);
        draw.Shape(dc, "M41,40 L40,27 Q40,24 43,26 L55,37 Z", Pink);
        dc.Pop();
        dc.PushTransform(new RotateTransform(-pose.Wiggle * 14, 96, 47));
        draw.Shape(dc, "M83,39 L104,19 Q110,16 111,23 L109,51 Z", Fur, Ink, 2.6);
        draw.Shape(dc, "M94,37 L104,26 Q107,24 106,28 L105,43 Z", Pink);
        dc.Pop();
        draw.Shape(dc, "M31,60 C31,44 47,34 72,34 C98,34 116,46 116,65 C116,83 97,91 74,91 C48,91 31,81 31,60 Z", Fur, Ink, 2.7);
        draw.Shape(dc, "M33,64 C40,66 47,74 59,75 C64,65 81,65 88,75 C99,75 108,68 114,65 C112,82 94,89 74,89 C52,89 37,81 33,64 Z", Cream);
        draw.Shape(dc, "M63,38 L66,47 M74,36 L74,46 M85,38 L82,47 M35,56 L43,58 M37,62 L44,64 M112,55 L104,58 M111,62 L104,65",
            null, Stripe, 2.6);
        draw.Shape(dc, "M43,72 L29,69 M44,77 L31,80 M102,72 L118,69 M101,77 L115,80", null, Ink, 1.5);
        DrawFace(dc, draw, pose);
    }

    private static void DrawFace(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        if (pose.Blink || pose.Expression == PetExpression.Asleep)
            draw.Shape(dc, "M51,58 Q57,64 63,58 M85,58 Q91,64 97,58", null, Ink, 2.3);
        else if (pose.Expression is PetExpression.Happy or PetExpression.Chewing)
            draw.Shape(dc, "M51,60 Q57,51 64,60 M84,60 Q91,51 98,60", null, Ink, 2.5);
        else
        {
            double height = pose.Expression == PetExpression.Startled ? 7.4 : 5.9;
            Eye(dc, draw, 57 + pose.Gaze.X, 58 + pose.Gaze.Y, height);
            Eye(dc, draw, 91 + pose.Gaze.X, 58 + pose.Gaze.Y, height);
        }
        draw.Oval(dc, 48, 68, pose.Blush ? 6 : 4.1, 2.5, Pink);
        draw.Oval(dc, 100, 68, pose.Blush ? 6 : 4.1, 2.5, Pink);
        draw.Shape(dc, "M70,68 Q74,66 78,68 Q78,71 74,73 Q70,71 70,68 Z", "#8A4B56");
        if (pose.Expression is PetExpression.Chewing or PetExpression.Startled)
            draw.Oval(dc, 74, 77, 3.7, 2.4 + pose.MouthMotion * 2.4, Ink);
        else if (pose.Expression == PetExpression.Sniffing)
            draw.Oval(dc, 74 + pose.Gaze.X * 0.6, 76 + pose.MouthMotion, 2.2, 1.5, Ink);
        else
            draw.Shape(dc, "M67,74 Q70,79 74,74 Q78,79 81,74", null, Ink, 1.7);
    }

    private static void Eye(DrawingContext dc, PetDrawing draw, double x, double y, double height)
    {
        draw.Oval(dc, x, y, 4.5, height, Ink);
        draw.Oval(dc, x - 1.2, y - 2, 1.45, 1.65, Cream);
    }

    public override void DrawPaw(DrawingContext dc, PetDrawing draw)
    {
        draw.Shape(dc, "M-9,10 C-13,5 -11,-6 -7,-9 Q-4,-11 -1,-8 Q2,-13 6,-9 Q10,-10 12,-5 C16,3 12,13 6,14 Q-3,17 -9,10 Z",
            Cream, Ink, 2);
        draw.Oval(dc, 1, 6, 4.2, 3.1, Pink);
        draw.Oval(dc, -4, -2, 1.5, 1.6, Pink);
        draw.Oval(dc, 0.5, -4, 1.5, 1.6, Pink);
        draw.Oval(dc, 5, -2, 1.5, 1.6, Pink);
    }
}
