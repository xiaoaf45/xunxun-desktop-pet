using System;
using System.Windows;
using System.Windows.Media;

namespace XunXun;

sealed class CatAppearance() : PetAppearance("ginger-cat", "橘猫"), ISpritePetAppearance
{
    private static double Ease(double x)
    {
        x = Math.Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }

    private static double RaisedPaw(double p) => .33 + .67 * Ease(p / .34) * Ease((1 - p) / .28);
    public Point HighFiveContact(double progress) => TabbyMotion.Assets.Value.Paw(RaisedPaw(progress));

    private readonly record struct Pose(string Clip, double Phase = 0, bool Loop = false, double Lift = 0);

    private static Pose Jump(double phase, double height)
    {
        double air = Math.Clamp((phase - .15) / .70, 0, 1);
        return new("Hop", phase, Lift: -height * 4 * air * (1 - air));
    }

    private static Pose SelectPose(PetScene s)
    {
        if (s.Dragging) return new("Drag", s.Time * 2.3, true, -4);
        double p = Math.Clamp(s.PlayTime / s.Activity.Duration(), 0, 1);
        double envelope = Ease(p / .24) * Ease((1 - p) / .22);
        switch (s.Activity)
        {
            case Play.Pat: return new("Pet", p);
            case Play.Rub: return new("Pet", p < .5 ? p * 1.82 : .91 - (p - .5) * 1.82);
            case Play.Fetch: return new("Fetch", p);
            case Play.Dance: return Jump(p * 3 % 1, 13);
            case Play.Nap: return new("Rest", Ease(s.PlayTime / .65));
            case Play.Wake: return p < .5 ? new("Rest", 1 - Ease(p * 2)) : new("Stretch", (p - .5) * 2);
            case Play.Stretch: return new("Stretch", p);
            case Play.HighFive: return new("Paw", RaisedPaw(p));
            case Play.Feed:
            case Play.Drink: return new("Sniff", envelope * (.83 + .17 * Math.Cos(s.PlayTime * 14)));
            case Play.Newspaper: return new("Paw", envelope * .68);
            case Play.Umbrella: return new("Sniff", envelope * .35);
        }
        switch (s.Roam.Trick)
        {
            case RoamTrick.Hop: return Jump(s.Roam.Progress * 2 % 1, 11);
            case RoamTrick.Dribble: return new("Bat", s.Roam.Progress * 2 % 1);
            case RoamTrick.Kick: return new("Kick", s.Roam.Progress);
        }
        if (s.Pointer == PointerPose.Paw) return new("Paw", RaisedPaw(0));
        if (s.Pointer == PointerPose.Sniff) return new("Sniff", .64);
        if (s.Walking || s.GaitAmount > .15)
            return new(s.GaitAmount < .60 || s.HorizontalTravel < .45 ? "ShortWalk" : "Walk",
                s.WalkDistance / TabbyMotion.Assets.Value.Stride, true);
        return new("Stand");
    }

    public void DrawScene(DrawingContext dc, PetDrawing draw, PetScene state)
    {
        var pose = SelectPose(state);
        if (state.FacingLeft) dc.PushTransform(new ScaleTransform(-1, 1, PetArt.CanvasWidth / 2, 0));
        if (!state.Dragging)
            draw.Oval(dc, 67, 108, 34 + pose.Lift * .48, 3.1, "#26262541");
        bool breathing = pose.Clip == "Stand" || (pose.Clip == "Rest" && pose.Phase >= .99);
        if (breathing)
            dc.PushTransform(new ScaleTransform(1, 1 + .005 * Math.Sin(state.Time * 2.6), 67, 108));
        dc.DrawImage(TabbyMotion.Assets.Value.Frame(pose.Clip, pose.Phase, pose.Loop),
            new Rect(0, pose.Lift, PetArt.CanvasWidth, 122));
        if (breathing) dc.Pop();
        if (!state.Dragging) DrawProp(dc, draw, state);
        DrawReaction(dc, draw, state);
        if (state.FacingLeft) dc.Pop();
    }

    private static void DrawProp(DrawingContext dc, PetDrawing draw, PetScene s)
    {
        double p = Math.Clamp(s.PlayTime / s.Activity.Duration(), 0, 1);
        double visible = Ease(p / .15) * Ease((1 - p) / .18);
        dc.PushOpacity(visible);
        switch (s.Activity)
        {
            case Play.Drink:
            case Play.Feed:
                double y = 80 - 20 * visible;
                dc.PushTransform(new TranslateTransform(94, y));
                draw.Shape(dc, "M-8,-2 Q-7,6 -3,7 L4,7 Q8,5 9,-2 Z", "#83BFB8", "#507E7C", .9);
                draw.Oval(dc, .5, -2, 8.5, 2.4, s.Activity == Play.Drink ? "#BFEBF4" : "#BA8255", "#507E7C", .8);
                if (s.Activity == Play.Feed) draw.Oval(dc, 1, -3.5, 2.7, 1.7, "#D69B64");
                dc.Pop();
                break;
            case Play.Newspaper:
                draw.Shape(dc, "M82,76 L105,72 L108,88 L85,92 Z", "#FFF3D9", "#8C775F", 1);
                draw.Shape(dc, "M87,80 L101,77 M88,83 L101,80 M89,87 L98,85", null, "#958677", 1);
                break;
            case Play.Umbrella:
                draw.Shape(dc, "M96,17 L96,78 Q97,82 101,79", null, "#806748", 1.6);
                draw.Shape(dc, "M61,18 Q89,-8 121,18 Q113,14 106,19 Q98,14 90,19 Q81,14 74,19 Q66,16 61,18 Z", "#AFDDD6", "#719E95", 1);
                break;
        }
        dc.Pop();
    }

    private static void DrawReaction(DrawingContext dc, PetDrawing draw, PetScene state)
    {
        if (state.Dragging)
        {
            double drop = Math.Sin(state.Time * 11) * 2;
            dc.PushTransform(new TranslateTransform(108, 27 + drop));
            draw.Shape(dc, "M0,-6 Q7,1 5,6 Q1,10 -3,6 Q-6,3 0,-6 Z", "#8FE5F4", "#4B89B8", 1.25);
            draw.Oval(dc, -.8, 2, 1.25, 2, "#E4FAFF");
            dc.Pop();
            draw.Shape(dc, "M22,26 L16,20 M19,35 L12,34", null, "#FFD18A", 1.8);
            return;
        }
        if (state.Activity is not (Play.Pat or Play.Rub)) return;
        Heart(dc, draw, 29, state.PlayTime - .10, .92);
        Heart(dc, draw, 108, state.PlayTime - .30, .72);
        if (state.Activity == Play.Rub)
            Heart(dc, draw, 35, state.PlayTime - .63, .67);
    }

    private static void Heart(DrawingContext dc, PetDrawing draw, double x, double elapsed, double size)
    {
        double p = elapsed / .65;
        if (p is <= 0 or >= 1) return;
        dc.PushTransform(new TranslateTransform(x, 34 - p * 25));
        dc.PushTransform(new ScaleTransform(size, size));
        dc.PushOpacity(Math.Min(1, Math.Sin(p * Math.PI) * 1.8));
        draw.Shape(dc, "M0,8 C-13,-1 -6,-8 0,-4 C6,-8 13,-1 0,8 Z", "#FF8FAB", "#B74874", 1);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

}
