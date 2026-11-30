using System;
using System.Windows;
using System.Windows.Media;

namespace XunXun;

sealed class CourierAppearance() : VectorPetAppearance("courier", "星际兔")
{
    private const string Ink = "#282744";
    private const string Cream = "#FFF4D9";
    private const string Shadow = "#D7C8BE";
    private const string Mint = "#8FF2D0";
    private const string Peach = "#FFAA78";
    private const string Purple = "#B8A6FC";

    public override void DrawBody(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        dc.PushTransform(new RotateTransform(pose.TailAngle, 35, 84));
        draw.Shape(dc, "M40,82 C24,89 12,81 14,72 C15,65 24,68 29,71 L43,73 Z", Purple, Ink, 2.4);
        dc.Pop();
        draw.Oval(dc, 51 + pose.Stride, 99 - Math.Max(0, pose.Wiggle) * 8, 13, 7, Shadow, Ink, 2.4);
        draw.Oval(dc, 85 - pose.Stride + pose.Kick * 18, 99 - pose.Kick * 8 + Math.Min(0, pose.Wiggle) * 8, 14, 7, Cream, Ink, 2.4);
        draw.Shape(dc, "M36,71 C37,58 52,49 71,49 C98,49 111,66 108,84 C106,100 90,103 65,102 C44,102 32,91 36,71 Z", Cream, Ink, 2.6);
        draw.Shape(dc, "M36,78 C46,91 84,98 105,89 C101,98 86,102 65,101 C48,101 36,93 36,78 Z", Shadow);
        dc.PushTransform(new RotateTransform(pose.Wiggle * 15, 48, 47));
        draw.Shape(dc, "M44,54 C34,45 27,18 34,11 C41,4 53,19 60,37 L61,53 Z", Cream, Ink, 2.5);
        draw.Shape(dc, "M44,44 C39,35 34,20 36,17 C41,13 48,26 51,37 Z", Peach);
        dc.Pop();
        dc.PushTransform(new RotateTransform(-pose.Wiggle * 17, 83, 47));
        draw.Shape(dc, "M73,46 C77,30 89,7 98,11 C108,15 101,38 91,50 Z", Cream, Ink, 2.5);
        draw.Shape(dc, "M83,40 C89,24 96,16 99,17 C101,21 97,34 91,41 Z", Peach);
        dc.Pop();
        draw.Shape(dc, "M35,59 C39,42 55,34 76,35 C99,36 113,49 115,65 C117,83 101,93 76,93 C49,93 31,81 35,59 Z", Cream, Ink, 2.8);
        draw.Shape(dc, "M47,57 C54,47 66,44 80,45 C97,46 107,53 108,66 C110,78 96,85 76,84 C58,84 45,77 45,67 C45,64 46,60 47,57 Z", Ink);
        draw.Shape(dc, "M52,58 C58,50 71,48 84,50", null, "#565779", 1.7);
        draw.Oval(dc, 105, 80, 4, 2, Peach);
        draw.Oval(dc, 40, 76, 3, 2, Peach);
        DrawFace(dc, draw, pose);
    }

    private static void DrawFace(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        switch (pose.Blink ? PetExpression.Asleep : pose.Expression)
        {
            case PetExpression.Startled:
                draw.Oval(dc, 63, 66, 4.5, 6.5, Mint);
                draw.Oval(dc, 91, 66, 4.5, 6.5, Mint);
                break;
            case PetExpression.Asleep:
                draw.Shape(dc, "M58,66 Q63,72 68,66 M85,66 Q90,72 95,66", null, Mint, 2.5);
                break;
            case PetExpression.Happy or PetExpression.Chewing:
                draw.Shape(dc, "M58,67 Q63,58 69,67 M85,67 Q91,58 96,67", null, Mint, 2.8);
                break;
            default:
                draw.Oval(dc, 63 + pose.Gaze.X, 66 + pose.Gaze.Y, 3.5, 5, Mint);
                draw.Oval(dc, 91 + pose.Gaze.X, 66 + pose.Gaze.Y, 3.5, 5, Mint);
                break;
        }
        switch (pose.Expression)
        {
            case PetExpression.Startled:
                draw.Oval(dc, 77, 75, 3.1, 2.5 + pose.MouthMotion * 1.8, Mint);
                break;
            case PetExpression.Chewing:
                draw.Oval(dc, 77, 74, 3.6, 2 + pose.MouthMotion * 3, Mint);
                break;
            case PetExpression.Sniffing:
                draw.Oval(dc, 77 + pose.Gaze.X * 0.7, 74 + pose.MouthMotion, 2.6, 1.8, Mint);
                break;
            default:
                draw.Shape(dc, "M73,74 Q77,78 82,74", null, Mint, 1.8);
                break;
        }
        if (pose.Blush)
        {
            draw.Oval(dc, 56, 75, 3.5, 1.8, Peach);
            draw.Oval(dc, 96, 75, 3.5, 1.8, Peach);
        }
    }

    public override void DrawPaw(DrawingContext dc, PetDrawing draw)
    {
        draw.Shape(dc, "M-8,12 C-14,5 -13,-6 -7,-8 C-6,-14 -1,-13 1,-9 C6,-13 11,-9 11,-3 C16,2 14,11 7,14 Q0,18 -8,12 Z", Cream, Ink, 2);
        draw.Oval(dc, 1, 6, 4.4, 3.5, Peach);
    }
}
