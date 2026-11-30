using System;
using System.Windows;
using System.Windows.Media;

namespace XunXun;

sealed class CatAppearance() : PetAppearance("ginger-cat", "橘猫")
{
    private const string Ink = "#563535";
    private const string Fur = "#FFB26F";
    private const string Shade = "#EA8E57";
    private const string Stripe = "#D47743";
    private const string Cream = "#FFEAD1";
    private const string Pink = "#F6A18B";
    private const string Nose = "#B56A70";
    private const string EyeColor = "#513335";

    public override Point RaisedPawOrigin => new(108, 82);
    public override Vector PawPad => new(1, 4);
    public override bool HasGroundedWalk => true;

    public override void DrawBody(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        if (pose.Walk is { } walk)
        {
            DrawOnAllFours(dc, draw, pose, walk);
            return;
        }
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

    private static void DrawOnAllFours(DrawingContext dc, PetDrawing draw, PetPose pose, PetWalk walk)
    {
        double bodyBob = Math.Cos(walk.Distance / CatGait.CycleDistance * Math.Tau * 2) * 1.15 * walk.Blend;
        dc.PushTransform(new TranslateTransform(0, bodyBob));
        dc.PushTransform(new RotateTransform(pose.TailAngle * 0.7, 38, 65));
        draw.Shape(dc, "M40,60 C30,65 21,58 22,52 C23,44 29,42 26,35 C23,29 15,30 12,35 C4,47 8,62 20,69 C26,73 34,74 41,69 Z",
            Fur, Ink, 2.6);
        draw.Shape(dc, "M10,40 Q17,37 25,40 L23,45 Q16,43 10,46 Z M13,58 Q19,54 22,56 Q24,59 26,60 Q18,60 17,63 Z",
            Stripe);
        dc.Pop();
        dc.Pop();

        DrawLeg(dc, draw, walk, CatLeg.FarHind, new Point(42, 73 + bodyBob), new Point(35, 100), pose);
        DrawLeg(dc, draw, walk, CatLeg.FarFore, new Point(93, 70 + bodyBob), new Point(97, 100), pose);
        DrawLeg(dc, draw, walk, CatLeg.NearHind, new Point(47, 76 + bodyBob), new Point(44, 106), pose);
        DrawLeg(dc, draw, walk, CatLeg.NearFore, new Point(92, 73 + bodyBob), new Point(88, 106), pose);

        dc.PushTransform(new TranslateTransform(0, bodyBob));
        draw.Shape(dc, "M34,68 C32,54 41,48 55,50 C67,52 77,53 87,49 C95,46 103,53 103,66 C103,80 91,86 78,86 "
            + "C66,85 57,83 48,86 C41,88 35,81 34,68 Z", Fur, Ink, 2.7);
        draw.Shape(dc, "M47,81 C50,72 58,70 67,72 Q82,76 96,75 C91,83 82,84 77,84 C65,83 58,81 51,84 Q48,85 47,81 Z", Cream);
        draw.Shape(dc, "M38,57 Q44,53 49,53 Q55,58 56,62 Q55,66 51,63 Q44,58 38,57 Z "
            + "M52,51 Q57,51 62,53 Q66,57 67,61 Q66,65 62,62 Q58,55 52,51 Z", Stripe);
        DrawProfileHead(dc, draw, pose);
        dc.Pop();
    }

    private static void DrawLeg(DrawingContext dc, PetDrawing draw, PetWalk walk, CatLeg leg, Point root, Point rest, PetPose pose)
    {
        var step = CatGait.Step(walk.Distance, leg);
        bool hind = leg is CatLeg.NearHind or CatLeg.FarHind;
        bool far = leg is CatLeg.FarHind or CatLeg.FarFore;
        double kick = leg == CatLeg.NearFore ? pose.Kick : 0;
        double shake = far ? -pose.Wiggle : pose.Wiggle;
        double x = rest.X + step.Offset * walk.Blend + kick * 14 + shake * 3;
        double y = rest.Y - step.Lift * walk.Blend - kick * 10 - Math.Max(0, shake) * 6;
        var joint = new Point((root.X + x) / 2 + (hind ? 5 : -3), (root.Y + y) / 2);
        var ankle = new Point(x, y - 4);
        string legColor = far ? Shade : Fur;
        string padColor = far ? "#EAB88D" : Cream;
        draw.Line(dc, root, joint, Ink, hind ? 12 : 10.5);
        draw.Line(dc, joint, ankle, Ink, 8.8);
        draw.Line(dc, root, joint, legColor, hind ? 8.9 : 7.4);
        draw.Line(dc, joint, ankle, legColor, 5.7);
        draw.Oval(dc, x + 1.5, y - 3, 5.7, 3.25, padColor, Ink, 1.6);
    }

    private static void DrawProfileHead(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        draw.Shape(dc, "M99,37 C99,32 103,22 107,22 C112,23 116,32 115,42 Z", Shade, Ink, 2.5);
        draw.Shape(dc, "M78,47 C74,40 71,27 76,25 C81,22 92,30 95,35 Z", Fur, Ink, 2.5);
        draw.Shape(dc, "M78,37 Q76,27 80,29 Q88,31 90,36 L83,41 Z", Pink);
        draw.Shape(dc, "M73,54 C73,42 82,34 94,33 C108,32 118,40 121,48 C122,53 127,54 131,57 "
            + "Q135,61 130,65 C131,70 125,73 120,73 C115,79 104,81 93,78 C81,75 73,66 73,54 Z",
            Fur, Ink, 2.6);
        draw.Shape(dc, "M81,45 C77,48 77,52 80,51 Q84,48 89,46 Q87,41 81,45 Z "
            + "M91,34 Q96,34 100,35 Q104,40 101,42 Q97,38 91,34 Z", Stripe);
        draw.Shape(dc, "M83,63 C93,58 103,62 113,56 Q121,53 130,58 Q133,60 129,65 "
            + "Q130,70 119,72 C114,78 104,80 94,77 Q85,74 83,63 Z", Cream);

        if (pose.Blink)
            draw.Shape(dc, "M99,53 Q106,59 112,52", null, EyeColor, 2.6);
        else
            Eye(dc, draw, 106 + pose.Gaze.X * 0.4, 51 + pose.Gaze.Y * 0.55, 6.9, 8.3);
        draw.Oval(dc, 98, 63, 4.8, 2.6, Pink);
        draw.Shape(dc, "M125,56 Q128,55 131,58 Q132,60 128,61 Q125,61 125,56 Z", Nose);
        if (pose.Expression is PetExpression.Sniffing or PetExpression.Startled)
            draw.Oval(dc, 125, 66, 1.9, 1.2 + Math.Abs(pose.MouthMotion) * 0.95, EyeColor);
        else
            draw.Shape(dc, "M119,66 Q124,69 128,63", null, EyeColor, 1.8);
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

        draw.Shape(dc, "M31,53 C29,37 41,25 59,20 C78,14 99,18 110,31 C117,39 120,47 120,57 "
            + "C123,68 113,79 102,83 C92,88 77,90 63,86 C50,85 37,79 31,69 C28,64 28,58 31,53 Z",
            Fur, Ink, 2.6);
        draw.Shape(dc, "M46,28 Q51,25 56,23 Q62,28 64,33 Q66,37 63,37 Q54,31 46,28 Z "
            + "M63,21 L71,19 Q76,23 79,29 C81,34 77,36 75,33 Q70,25 63,21 Z "
            + "M79,19 Q84,18 88,19 Q94,23 94,28 Q93,32 90,30 Q85,22 79,19 Z", Stripe);
        draw.Shape(dc, "M34,60 C41,54 53,55 64,61 C73,52 86,50 96,55 C104,50 113,50 118,55 "
            + "C122,65 113,76 101,81 C90,86 77,88 63,85 C49,82 38,76 33,68 Q30,63 34,60 Z", Cream);
        DrawFace(dc, draw, pose);
    }

    private static void DrawFace(DrawingContext dc, PetDrawing draw, PetPose pose)
    {
        if (pose.Blink || pose.Expression == PetExpression.Asleep)
            draw.Shape(dc, "M49,55 Q58,64 67,55 M85,49 Q94,57 101,49", null, EyeColor, 2.9);
        else if (pose.Expression is PetExpression.Happy or PetExpression.Chewing)
            draw.Shape(dc, "M49,56 Q57,45 67,56 M84,51 Q92,40 101,50", null, EyeColor, 3);
        else
        {
            double height = pose.Expression == PetExpression.Startled ? 2 : 0;
            Eye(dc, draw, 58 + pose.Gaze.X * 0.60, 53 + pose.Gaze.Y, 8.7, 9.5 + height);
            Eye(dc, draw, 93 + pose.Gaze.X * 0.66, 48 + pose.Gaze.Y, 7.3, 8.8 + height);
        }

        draw.Oval(dc, 46, 69, pose.Blush ? 6.7 : 5, 3.4, Pink);
        draw.Oval(dc, 107, 63, pose.Blush ? 6.2 : 4.5, 3.2, Pink);
        draw.Shape(dc, "M77,61 Q82,56 86,59 Q89,61 84,65 Q82,67 78,64 Z", Nose);
        if (pose.Expression is PetExpression.Chewing or PetExpression.Startled)
            draw.Oval(dc, 85, 68, 3.9, 2.3 + pose.MouthMotion * 2.4, EyeColor);
        else if (pose.Expression == PetExpression.Sniffing)
            draw.Oval(dc, 84 + pose.Gaze.X * 0.5, 67 + pose.MouthMotion, 2.2, 1.8, EyeColor);
        else
            draw.Shape(dc, "M74,68 Q79,73 83,65 Q88,70 92,65", null, EyeColor, 2.1);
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
