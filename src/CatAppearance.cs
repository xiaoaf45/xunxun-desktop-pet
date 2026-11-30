using System;
using System.Windows;
using System.Windows.Media;

namespace XunXun;

sealed class CatAppearance() : PetAppearance("ginger-cat", "橘猫")
{
    private const string Ink = "#492236";
    private const string Fur = "#FFA554";
    private const string Shade = "#E7844A";
    private const string Stripe = "#C85C2B";
    private const string Cream = "#FFDFB4";
    private const string Pink = "#FFA07D";
    private const string Nose = "#D24B6A";
    private const string EyeColor = "#472326";

    public override Point RaisedPawOrigin => new(108, 82);
    public override Vector PawPad => new(1, 4);

    public override void DrawBody(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        double curl = pose.SleepCurl * pose.SleepCurl * (3 - 2 * pose.SleepCurl);
        if (curl < 1)
        {
            dc.PushOpacity(1 - curl);
            DrawSeated(dc, draw, pose);
            dc.Pop();
        }
        if (curl > 0)
        {
            dc.PushOpacity(curl);
            DrawCurled(dc, draw, pose);
            dc.Pop();
        }
    }

    private static void DrawSeated(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        dc.PushTransform(new RotateTransform(pose.TailAngle, 42, 90));
        draw.Shape(dc, "M51,91 C34,92 27,87 29,78 C30,74 35,71 32,66 C29,60 21,59 16,65 C8,75 13,92 23,99 Q34,108 48,101 Z",
            Fur, Ink, 2.6);
        draw.Shape(dc, "M15,70 Q23,67 31,74 L29,79 Q21,75 14,79 Z M18,88 Q24,82 30,84 L34,90 Q26,90 23,94 Z",
            Stripe);
        dc.Pop();

        draw.Shape(dc, "M42,83 C44,72 57,65 76,65 C91,65 101,75 103,87 C106,101 97,106 77,107 C62,108 46,106 40,99 Q36,93 42,83 Z",
            Fur, Ink, 2.8);
        draw.Shape(dc, "M40,95 C51,101 66,102 79,100 Q90,99 96,96 C93,104 83,106 72,106 C56,106 42,103 40,95 Z",
            Shade);
        draw.Shape(dc, "M45,82 Q51,85 56,90 Q61,95 55,95 Q48,94 42,89 Z M52,75 Q58,79 62,83 Q65,88 59,87 Q53,85 49,81 Z",
            Stripe);
        draw.Shape(dc, "M68,88 C69,79 78,74 86,76 C96,78 97,86 93,95 Q88,104 77,104 Q80,97 68,88 Z", Cream);
        DrawFoot(dc, draw, 91 - pose.Stride + pose.Kick * 17, 101 - pose.Kick * 9 + Math.Min(0, pose.Wiggle) * 8, 0.87);
        DrawFoot(dc, draw, 73 + pose.Stride, 102 - Math.Max(0, pose.Wiggle) * 8, 1);
        DrawHead(dc, draw, pose);
    }

    private static void DrawCurled(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        draw.Shape(dc, "M51,93 C48,77 65,59 86,57 C104,55 121,65 123,81 C127,100 112,109 87,109 C68,109 54,104 51,93 Z",
            Fur, Ink, 2.8);
        draw.Shape(dc, "M94,59 C106,65 103,78 97,76 Q93,74 87,58 Z M111,64 Q120,71 115,77 Q113,80 103,61 Z",
            Stripe);
        dc.PushTransform(new TranslateTransform(4, 26));
        dc.PushTransform(new ScaleTransform(0.79, 0.79));
        DrawHead(dc, draw, pose with { Expression = PetExpression.Asleep, Wiggle = 0 });
        dc.Pop();
        dc.Pop();

        DrawFoot(dc, draw, 52, 102, 0.91);
        DrawFoot(dc, draw, 72, 103, 0.87);
        draw.Shape(dc, "M115,84 C120,85 124,91 122,98 C120,106 110,110 97,110 C86,110 79,106 80,100 C82,93 88,91 96,96 Q107,100 115,84 Z",
            Fur, Ink, 2.5);
        draw.Shape(dc, "M96,97 Q100,102 97,109 L90,108 Q94,104 90,95 Z M112,91 Q117,93 120,98 L117,104 Q113,98 106,98 Z",
            Stripe);
    }

    private static void DrawHead(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        dc.PushTransform(new RotateTransform(pose.Wiggle * 13, 41, 37));
        draw.Shape(dc, "M32,46 C25,38 21,23 25,17 C30,10 48,17 58,26 L53,37 Z", Cream, Ink, 2.7);
        draw.Shape(dc, "M31,33 C28,26 27,21 31,21 Q40,19 50,29 L37,40 Z", Pink);
        dc.Pop();
        dc.PushTransform(new RotateTransform(-pose.Wiggle * 13, 97, 35));
        draw.Shape(dc, "M78,24 C85,14 94,5 100,8 C108,10 112,24 111,37 L100,33 Z", Fur, Ink, 2.7);
        draw.Shape(dc, "M90,24 Q97,12 101,15 Q107,19 106,31 Z", Pink);
        dc.Pop();

        draw.Shape(dc, "M32,51 C30,36 43,25 61,20 C77,14 96,17 107,29 C113,35 116,41 117,49 "
            + "C125,51 126,58 120,63 C125,68 119,74 112,74 C106,83 93,87 76,87 "
            + "C63,88 53,85 47,81 C40,84 33,80 34,75 C27,74 26,66 31,61 Q32,60 34,59 Z",
            Fur, Ink, 2.8);
        draw.Shape(dc, "M45,28 Q50,25 56,23 Q63,28 67,36 C68,40 66,42 63,40 Q54,32 45,28 Z "
            + "M62,21 Q68,20 72,19 Q78,24 81,33 C82,37 78,39 76,36 Q70,27 62,21 Z "
            + "M78,19 Q83,18 88,19 Q94,24 95,30 C96,34 91,35 90,32 Q85,24 78,19 Z", Stripe);
        draw.Shape(dc, "M35,60 C41,53 53,51 64,57 C72,49 87,45 97,49 C104,45 112,45 117,50 "
            + "C123,53 123,58 118,62 C122,67 118,72 111,73 C105,81 93,85 76,86 "
            + "C62,87 53,83 47,80 C39,82 34,79 36,74 C29,73 29,65 35,60 Z", Cream);
        DrawFace(dc, draw, pose);
    }

    private static void DrawFace(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        if (pose.Blink || pose.Expression == PetExpression.Asleep)
            draw.Shape(dc, "M52,57 Q61,64 69,54 M86,49 Q94,55 100,46", null, EyeColor, 3.2);
        else if (pose.Expression is PetExpression.Happy or PetExpression.Chewing)
            draw.Shape(dc, "M52,56 Q59,45 69,54 M85,49 Q91,38 100,47", null, EyeColor, 3.3);
        else
        {
            double height = pose.Expression == PetExpression.Startled ? 2 : 0;
            Eye(dc, draw, 61 + pose.Gaze.X * 0.60, 53 + pose.Gaze.Y, 8.6, 9.1 + height);
            Eye(dc, draw, 93 + pose.Gaze.X * 0.66, 46 + pose.Gaze.Y, 7.1, 8.6 + height);
        }

        draw.Oval(dc, 48, 68, pose.Blush ? 7.6 : 6, 4.1, Pink);
        draw.Oval(dc, 107, 59, pose.Blush ? 6.8 : 5.5, 3.7, Pink);
        draw.Shape(dc, "M79,58 C79,55 86,53 89,55 Q91,57 87,62 Q85,64 81,61 Z", Nose);
        if (pose.Expression is PetExpression.Chewing or PetExpression.Startled)
            draw.Oval(dc, 85, 68, 3.9, 2.3 + pose.MouthMotion * 2.4, EyeColor);
        else if (pose.Expression == PetExpression.Sniffing)
            draw.Oval(dc, 84 + pose.Gaze.X * 0.5, 67 + pose.MouthMotion, 2.2, 1.8, EyeColor);
        else
            draw.Shape(dc, "M75,66 Q80,72 85,62 Q92,67 95,61", null, EyeColor, 2.4);
    }

    private static void Eye(DrawingContext dc, PetDrawing draw, double x, double y, double width, double height)
    {
        draw.Oval(dc, x, y, width, height, EyeColor);
        draw.Oval(dc, x + 1.7, y - 3.2, 2.4, 2.4, "#FFF8EF");
    }

    private static void DrawFoot(DrawingContext dc, PetDrawing draw, double x, double y, double scale)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new ScaleTransform(scale, scale));
        draw.Shape(dc, "M-10,2 C-11,-3 -5,-7 0,-7 C6,-7 11,-3 11,1 Q11,7 4,8 L-4,8 Q-9,7 -10,2 Z",
            Cream, Ink, 2);
        draw.Shape(dc, "M2,7 Q4,5 3,3 M7,6 Q9,4 8,2", null, Ink, 1.1);
        dc.Pop();
        dc.Pop();
    }

    public override void DrawRaisedForeleg(DrawingContext dc, PetDrawing draw, Point paw)
    {
        var shoulder = new Point(96, 87);
        var reach = paw - shoulder;
        dc.PushTransform(new TranslateTransform(shoulder.X, shoulder.Y));
        dc.PushTransform(new RotateTransform(Math.Atan2(reach.Y, reach.X) * 180 / Math.PI));
        dc.PushTransform(new ScaleTransform(reach.Length / 32, 1));
        draw.Shape(dc, "M-7,-5 C4,-9 16,-7 30,-8 L36,-1 L32,7 C21,8 8,10 -3,8 Q-10,5 -7,-5 Z", Fur, Ink, 2.4);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    public override void DrawPaw(DrawingContext dc, PetDrawing draw)
    {
        draw.Shape(dc, "M-9,9 C-14,5 -12,-3 -9,-7 C-6,-12 1,-13 6,-10 C12,-8 15,-3 14,3 C13,11 5,15 -2,13 Q-6,12 -9,9 Z",
            Cream, Ink, 2.3);
        draw.Oval(dc, 1, 4, 4.6, 3.4, Pink);
        draw.Oval(dc, -5.5, -2.5, 1.8, 2.1, Pink);
        draw.Oval(dc, -0.7, -5.6, 1.8, 2.1, Pink);
        draw.Oval(dc, 4.6, -4.9, 1.8, 2.1, Pink);
        draw.Oval(dc, 8.1, -1.7, 1.7, 2, Pink);
    }
}
