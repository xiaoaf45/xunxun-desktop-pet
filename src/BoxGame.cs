using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace XunXun;

sealed class BoxGame : Canvas
{
    internal const double BoardWidth = 232, BoardHeight = 136;
    private readonly Button[] buttons = new Button[2];
    private readonly Carton[] cartons = new Carton[2];
    private readonly TextBlock prompt;
    private readonly Action exit;
    private readonly int hiding;
    private double age;
    private double? wrongAt, revealAt;
    private bool won;

    internal BoxGame(PetAppearance appearance, int hiding, Action exit)
    {
        this.hiding = hiding;
        this.exit = exit;
        Width = BoardWidth;
        Height = BoardHeight;
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        var template = new ControlTemplate(typeof(Button)) { VisualTree = presenter };
        var guest = new PetArt { Appearance = appearance };
        for (int i = 0; i < 2; i++)
        {
            int index = i;
            cartons[i] = new Carton(this, guest, i) { Width = 105, Height = 103 };
            var button = buttons[i] = new Button { Content = cartons[i], Template = template, Cursor = Cursors.Hand };
            AutomationProperties.SetName(button, i == 0 ? "打开蜂蜜色纸箱" : "打开薄荷色纸箱");
            button.Click += (_, _) => Guess(index);
            Children.Add(button);
        }
        prompt = PetWindow.Label("看好啦…", 12, "#FFF5E3", true);
        var caption = new Border
        {
            Child = prompt,
            Background = PetWindow.ColorBrush("#EE363048"),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(9, 4, 9, 4),
            IsHitTestVisible = false
        };
        SetLeft(caption, 6); SetTop(caption, 106); Children.Add(caption);
        var quit = PetWindow.Action("退出", false);
        quit.Click += (_, _) => exit();
        SetRight(quit, 6); SetTop(quit, 106); Children.Add(quit);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; exit(); } };
        Advance(0);
    }

    internal Point GuestPosition => new(GetLeft(buttons[hiding]) + 52, 70);

    internal void Guess(int index)
    {
        if (age < 2.45 || revealAt.HasValue || wrongAt is { } last && age - last < .85) return;
        if (index == hiding) { won = true; revealAt = age; prompt.Text = "找到我啦！"; }
        else { wrongAt = age; prompt.Text = "另一只箱子动了…"; }
        Redraw();
    }

    internal void Advance(double elapsed)
    {
        age = elapsed;
        if (!revealAt.HasValue && age >= 15) { revealAt = age; prompt.Text = "我躲在这里！"; }
        if (revealAt is { } at && age >= at + 1.65) { exit(); return; }
        double swap = Ease((age - 1.45) / .95);
        for (int i = 0; i < 2; i++)
        {
            double pos = i == 0 ? swap : 1 - swap;
            SetLeft(buttons[i], 4 + 118 * pos);
            SetTop(buttons[i], (i == 0 ? -5 : 3) * Math.Sin(swap * Math.PI));
        }
        if (age >= 2.45 && wrongAt is null && revealAt is null) prompt.Text = "猜猜我在哪？";
        Redraw();
    }

    private void Redraw() { foreach (var box in cartons) box.InvalidateVisual(); }

    internal static Rect FindSpace(Rect work, Point preferred, IReadOnlyList<Rect> icons)
    {
        double left = work.Left + 5, right = work.Right - BoardWidth - 5;
        double top = work.Top + 5, bottom = work.Bottom - BoardHeight - 5;
        if (right < left || bottom < top) return Rect.Empty;
        var origin = new Point(Math.Clamp(preferred.X, left, right), Math.Clamp(preferred.Y, top, bottom));
        Rect area = new(origin, new Size(BoardWidth, BoardHeight));
        if (!icons.Any(area.IntersectsWith)) return area;
        double best = double.PositiveInfinity;
        Rect result = Rect.Empty;
        // Edges of obstacles and the work area include narrow free spaces a coarse grid misses.
        var xs = icons.SelectMany(r => new[] { r.Left - BoardWidth - 2, r.Right + 2 }).Append(left).Append(right).Append(origin.X)
            .Where(v => v >= left && v <= right).Distinct().ToArray();
        var ys = icons.SelectMany(r => new[] { r.Top - BoardHeight - 2, r.Bottom + 2 }).Append(top).Append(bottom).Append(origin.Y)
            .Where(v => v >= top && v <= bottom).Distinct().ToArray();
        foreach (double x in xs)
            foreach (double y in ys)
            {
                var p = new Point(x, y);
                double distance = (p - origin).LengthSquared;
                if (distance >= best) continue;
                var choice = new Rect(p, area.Size);
                if (icons.Any(choice.IntersectsWith)) continue;
                best = distance; result = choice;
            }
        return result;
    }

    private static double Ease(double v) { v = Math.Clamp(v, 0, 1); return v * v * (3 - 2 * v); }

    private sealed class Carton(BoxGame game, PetArt guest, int index) : FrameworkElement
    {
        private readonly PetDrawing draw = new();
        protected override void OnRender(DrawingContext dc)
        {
            double t = game.age;
            bool occupied = index == game.hiding;
            double wrong = game.wrongAt is { } w ? t - w : -1;
            double reveal = game.revealAt is { } r ? Ease((t - r) / .48) : 0;
            double enter = occupied ? 1 - Ease((t - .30) / .87) : 0;
            double hint = occupied && t > 2.75 && game.revealAt is null
                ? Math.Pow(Math.Max(0, Math.Sin((t - 2.75) * 2.6)), 5) : 0;
            double miss = wrong >= 0 && wrong < 1.15 ? Math.Sin(wrong / 1.15 * Math.PI) : 0;
            double opening = Math.Max(Math.Max(enter, occupied ? Math.Max(reveal, .72 * miss) : miss), hint * .35);
            const string ink = "#88543B";
            draw.Oval(dc, 53, 96, 43, 3.8, "#362B2330");
            draw.Shape(dc, "M9,62 L33,52 L95,58 L76,69 Z", "#9F6A46", ink, 1);
            // The back flap lifts behind the ears; the front flap folds out toward the player.
            Point back = new(21 + 21 * opening, 56 - 21 * opening);
            draw.Quad(dc, new(32, 52), new(95, 58), back + new Vector(64, 6), back, "#EBC397", ink);
            if (occupied)
            {
                dc.PushClip(new RectangleGeometry(new Rect(3, 0, 99, 69)));
                if (miss > 0 && game.revealAt is null)
                {
                    dc.PushTransform(new TranslateTransform(67, 64 - 22 * miss));
                    if (guest.Appearance is CatAppearance)
                    {
                        draw.Shape(dc, "M0,17 C4,4 12,5 14,-6 C15,-13 22,-12 22,-5 C23,8 10,14 10,21 Z", "#E79043", ink, 1);
                        draw.Shape(dc, "M14,-5 C15,-14 23,-13 22,-4 L21,0 Q17,0 14,-3 Z", "#FAD6A4");
                    }
                    else draw.Oval(dc, 8, 0, 7, 7, "#EDDFEE", ink, 1);
                    dc.Pop();
                }
                double rise = Math.Max(enter, reveal);
                if (rise > 0 || hint > 0)
                {
                    dc.PushTransform(new TranslateTransform(4, 64 - 68 * rise - 14 * hint - 7 * Math.Sin(Math.PI * enter)));
                    dc.PushTransform(new ScaleTransform(.72, .72));
                    double tap = game.won && reveal > .6 ? .6 + .4 * Math.Sin((t - game.revealAt!.Value) * 9) : 0;
                    guest.DrawBoxGuest(dc, t, tap, enter > 0);
                    dc.Pop(); dc.Pop();
                }
                dc.Pop();
            }
            draw.Shape(dc, "M9,61 L75,66 L75,97 L12,92 Z", "#E4B586", ink, 1.35);
            draw.Shape(dc, "M75,66 L95,58 L92,89 L75,97 Z", "#C49469", ink, 1.35);
            draw.Shape(dc, "M34,64 L46,65 L46,78 L43,76 L40,78 L35,76 Z", index == 0 ? "#EDD299" : "#A9D4C1");
            draw.Shape(dc, "M18,84 L29,85 M18,87 L25,88", null, "#A67A54", 1.3);
            Point lip = new(21 - 16 * opening, 56 + 18 * opening);
            draw.Quad(dc, new(9, 61), new(75, 66), lip + new Vector(64, 6), lip, "#EED0A4", ink);
            draw.Quad(dc, new(35, 63), new(46, 64), lip + new Vector(37, 3), lip + new Vector(26, 2),
                index == 0 ? "#EDD299" : "#A9D4C1");
        }
    }
}
