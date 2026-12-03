using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Pixel = System.Drawing.Point;

namespace XunXun;

static class CompanionSelfTest
{
    internal static async Task Check(string directory)
    {
        var owner = new PetWindow(preview: true) { Topmost = true };
        owner.Show();
        try
        {
            var pet = ((Canvas)owner.Surface).Children.OfType<PetArt>().Single();
            var screens = Forms.Screen.AllScreens;
            var work = Forms.Screen.PrimaryScreen!.WorkingArea;
            using var host = new Forms.Form
            {
                Text = "XunXun fullscreen fixture",
                FormBorderStyle = Forms.FormBorderStyle.None,
                WindowState = Forms.FormWindowState.Maximized,
                ShowInTaskbar = false
            };
            host.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            owner.PlaceAnchor(new Point(work.Left + work.Width / 2, work.Top + work.Height / 2), 0);
            var toggle = ((Canvas)owner.Surface).Children.OfType<Border>().Select(b => b.Child).OfType<StackPanel>()
                .SelectMany(panel => panel.Children.OfType<Button>()).Single(b => Equals(b.Content, "趴下"));
            Assert(!pet.ContextMenu.Items.OfType<MenuItem>().Any(m => Equals(m.Header, "趴下陪我")),
                "Lounge still appears as a duplicate context menu command");
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(owner.IsLounging && Equals(toggle.Content, "起来"), "Lounge button did not enter the resting mode");
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            host.WindowState = Forms.FormWindowState.Normal;
            host.FormBorderStyle = Forms.FormBorderStyle.Sizable;
            host.TopMost = true;
            host.SetBounds(work.Left + 100, work.Top + 150, 540, 280);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var middle = new Pixel(host.Left + host.Width / 2, host.Top + host.Height / 2);
            owner.PlaceAnchor(new Point(middle.X, middle.Y), 0);
            owner.FinishDrop(middle, 0);
            Assert(!owner.IsLounging, "A drop in the middle of a window started lounge");
            foreach (var edge in new[] {new Pixel(host.Left+3,middle.Y),new Pixel(host.Right-4,middle.Y),
                new Pixel(middle.X,host.Top+4),new Pixel(middle.X,host.Bottom-4)})
            {
                owner.FinishDrop(edge, 0);
                Assert(owner.IsLounging && pet.Lounge is { Settle: 0 }, $"Dropping at {edge} on fixture {host.Bounds} did not start lowering (edge match {DropEdge.At(edge)})");
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            host.WindowState = Forms.FormWindowState.Maximized;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            owner.FinishDrop(new Pixel(work.Right - 1, work.Top + 1), 0);
            Assert(owner.IsLounging, "Dropping on a maximized edge did not work");
            void Pointer(double x, double y, double t)
            {
                var pixel = owner.PointToScreen(new Point(288 + x, 219 + y));
                owner.AdvanceMotion(new Pixel((int)pixel.X, (int)pixel.Y), t, 1 / 30d);
            }
            void Tick(double t) => owner.AdvanceMotion(Forms.Cursor.Position, t, 1 / 30d);
            double visit = 0;
            foreach (var screen in screens)
            {
                if (visit > 0) { owner.ToggleLounge(visit); owner.ToggleLounge(visit); }
                var area = screen.WorkingArea;
                owner.PlaceAnchor(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2), 0);
                var fixedAnchor = owner.ScreenAnchor;
                owner.ResizePet(screen.Primary ? 1 : .5, 1);
                bool sawGroom = false;
                for (int i = 0; i < 1500; i++)
                {
                    var t = visit + 1 + i / 30d;
                    Pointer(260, 50, t);
                    sawGroom |= pet.Lounge is { Lick: > .75 };
                    Assert(owner.ScreenAnchor == fixedAnchor && !pet.Walking && pet.Lounge.HasValue,
                        "Quiet lounging moved or flipped into walking");
                }
                Assert(sawGroom, "No occasional grooming stroke");
                for (int i = 0; i < 14; i++) Pointer(-45, -35, visit + 53 + i / 30d);
                var eyesLeft = pet.Lounge!.Value.Gaze;
                for (int i = 0; i < 14; i++) Pointer(45, 35, visit + 54 + i / 30d);
                Assert(eyesLeft.X < -.35 && eyesLeft.Y < -.2 && pet.Lounge!.Value.Gaze.X > .35 &&
                    pet.Lounge.Value.Gaze.Y > .2 && owner.ScreenAnchor == fixedAnchor, "Eyes did not track within the fixed pose");
                Assert(pet.ClickAction(new Point(81, 76), .7) == Play.Pat, "Prone face was not pettable");
                for (int i = 0; i < 60; i++) Pointer(125 + i * .5, 0, visit + 54.5 + i / 30d);
                Assert(pet.Walking && pet.Lounge is null && owner.IsLounging && owner.ScreenAnchor != fixedAnchor,
                    "Pet did not get up and pursue the retreating pointer");
                Pointer(38, 0, visit + 56.55);
                visit += 60;
                Assert(!pet.Walking && pet.Lounge.HasValue && owner.IsLounging, "Pet failed to settle after chasing");
            }
            // A visible popup has its own lifetime; it may not replace or freeze the resting pet.
            owner.FinishDrop(new Pixel(work.Left + 1, work.Top + 60), visit);
            var reminder = owner.TryShowReminder("卧姿提醒", new ReminderView("#FFC395", () => { }));
            owner.PlayReminder(Play.Newspaper);
            double duration = pet.Appearance.LoungeSettleSeconds;
            Tick(visit + duration / 3);
            Assert(reminder?.Window.IsVisible == true && pet.HoldingNotice && pet.Lounge.HasValue
                && pet.Activity == Play.None, "The reminder replaced the lounge activity");
            var t1 = pet.Lounge!.Value.Settle;
            Tick(visit + 2 * duration / 3);
            Assert(t1 > 0 && pet.Lounge.Value.Settle > t1 && pet.Lounge.Value.Settle < 1,
                "Reminder interrupted the stand-to-curl transition");
            Tick(visit + duration + 1 / 60d);
            Assert(pet.Lounge is { Settle: 1 } && owner.IsLounging, "The lowering pose missed its scheduled contact");
            reminder!.Close();
            host.Close();
            owner.SetAppearance(PetAppearances.Default);
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!owner.IsLounging && pet.Lounge is null, "Manual resume failed");

            RenderPoses(directory);
            var virtualWork = new Rect(-1240, 15, 1100, 610);
            var occupied = new Rect(-970, 190, 220, 140);
            var site = BoxGame.FindSpace(virtualWork, occupied.TopLeft, [occupied]);
            Assert(!site.IsEmpty && virtualWork.Contains(site) && !occupied.IntersectsWith(site), "Boxes overlap icons");
            Assert(BoxGame.FindSpace(virtualWork, virtualWork.TopLeft, [virtualWork]).IsEmpty, "No-space fallback failed");

            owner.PlaceAnchor(new Point(work.Left + work.Width / 2, work.Top + work.Height / 2), 3);
            Assert(owner.BeginBoxes(3), "Could not start boxes");
            var game = owner.Boxes!;
            int hidden = game.GuestPosition.X > 110 ? 1 : 0;
            static void Click(BoxGame round, int index) => round.Children.OfType<Button>().ElementAt(index)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Tick(6);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var between = game.PointToScreen(new Point(115, 82));
            var gapHit = WindowFromPoint(new Pixel((int)between.X, (int)between.Y));
            Assert(WindowsNative.GetAncestor(gapHit, 2) != new WindowInteropHelper(owner).Handle,
                "The transparent gap between cartons intercepted desktop clicks");
            Click(game, 1 - hidden);
            Assert(owner.Boxes == game && pet.Visibility != Visibility.Visible, "Wrong guess ended the game");
            Tick(7);
            Click(game, hidden);
            Tick(9);
            Assert(owner.Boxes is null && pet.Visibility == Visibility.Visible, "Win did not restore pet");
            Assert(owner.BeginBoxes(10), "Second round failed");
            Click(owner.Boxes!, 2);
            Assert(owner.Boxes is null && pet.Visibility == Visibility.Visible, "Exit left box controls");
            var start = pet.ContextMenu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "躲猫猫"));
            start.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            for (int tick = 0; tick < 100 && owner.Boxes is null; tick++) await Task.Delay(35);
            Assert(owner.Boxes is not null, "Menu did not open the game after checking the desktop");
            Click(owner.Boxes!, 2);
            Assert(owner.BeginBoxes(12), "Third round failed");
            Tick(27.1); Tick(29);
            Assert(owner.Boxes is null, "Timed-out round leaked its board");
            Assert(owner.BeginBoxes(30), "Fourth round failed");
            ReminderPopup? popup = null;
            var view = new ReminderView("#FFA678", () => popup?.Close());
            popup = owner.TryShowReminder("companion test", view);
            Tick(31);
            Assert(popup is not null && owner.Boxes is null && pet.HoldingNotice && pet.Visibility == Visibility.Visible,
                "Reminder failed to interrupt the round");
            popup!.Close();
            File.WriteAllText(Path.Combine(directory, "companions.txt"),
                $"PASS: maximized host, fixed sleeping silhouette on {screens.Length} display(s), gaze, grooming, approach, pursuit and settling; box placement, wrong/right guess, exit, timeout and reminder interruption.");
        }
        finally { owner.Close(); }
    }

    private static void RenderPoses(string directory)
    {
        var cat = PetAppearances.Default;
        var lowering = new LoungeSession(0, cat.LoungeSettleSeconds);
        var visibleFrames = new HashSet<BitmapSource>();
        for (int tick = 0; tick <= 32; tick++)
        {
            double time = tick / 30d;
            lowering.Advance(time, 1 / 30d, default, false, false);
            Assert((lowering.Pose.Settle >= 1) == (time >= 1.05), "Unexpected curl duration");
            visibleFrames.Add(TabbyMotion.Assets.Value.Frame("Settle", lowering.Pose.Settle));
        }
        Assert(visibleFrames.Count == 16, "Desktop playback skipped or repeated a selected curl pose");

        var portrait = new DrawingVisual();
        using (var context = portrait.RenderOpen())
            LoungeArt.Draw(context, new LoungePose(default, 1, 0, 0, 1), false, false);
        var neutral = new RenderTargetBitmap(272, 244, 192, 192, PixelFormats.Pbgra32);
        neutral.Render(portrait);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(neutral));
        using (var file = File.Create(Path.Combine(directory, "lounge-neutral.png"))) encoder.Save(file);

        var gallery = new DrawingVisual();
        using (var dc = gallery.RenderOpen())
        {
            var pet = new PetArt();
            var rest = new LoungeSession(0, pet.Appearance.LoungeSettleSeconds);
            byte[]? still = null;
            var pixels = new byte[272 * 244 * 4];
            pet.Measure(new Size(136, 122)); pet.Arrange(new Rect(0, 0, 136, 122));
            // The last moving frame and the closed, petted resting frame must
            // coincide, including after mirroring the pet to face the other way.
            foreach (bool left in new[] { false, true })
            {
                byte[]? contact = null;
                foreach (double settle in new[] { .999, 1.0 })
                {
                    var pose = new LoungePose(default, 0, 0, 0, settle);
                    var visual = new DrawingVisual();
                    using (var context = visual.RenderOpen()) LoungeArt.Draw(context, pose, left, contact != null);
                    var sample = new RenderTargetBitmap(272, 244, 192, 192, PixelFormats.Pbgra32);
                    sample.Render(visual);
                    sample.CopyPixels(pixels, 272 * 4, 0);
                    contact ??= (byte[])pixels.Clone();
                    Assert(contact.AsSpan().SequenceEqual(pixels), "A paw, tail or face changed at the end of lowering");
                }
            }
            for (int i = 0; i < 108; i++)
            {
                double t = i / 9d;
                var offset = new Vector(65 * Math.Sin(t * 1.3), 46 * Math.Cos(t * 1.3));
                rest.Advance(t, 1 / 9d, offset, false, false);
                pet.Lounge = rest.Pose;
                pet.InvalidateVisual(); pet.UpdateLayout();
                var image = new RenderTargetBitmap(272, 244, 192, 192, PixelFormats.Pbgra32);
                image.Render(pet);
                image.CopyPixels(pixels, 272 * 4, 0);
                if (rest.Pose.Settle >= 1) still ??= (byte[])pixels.Clone();
                for (int y = 0; still != null && y < 244; y++)
                {
                    int row = y * 272 * 4;
                    int left = y is >= 116 and < 214 ? 112 * 4 : 272 * 4;
                    int right = left == 272 * 4 ? left : 206 * 4;
                    Assert(pixels.AsSpan(row, left).SequenceEqual(still.AsSpan(row, left)) &&
                        pixels.AsSpan(row + right, 272 * 4 - right).SequenceEqual(still.AsSpan(row + right, 272 * 4 - right)),
                        "A body or tail pixel shifted during the resting expression");
                }
                if (i is 10 or 56)
                {
                    pet.HoldingNotice = true;
                    pet.InvalidateVisual(); pet.UpdateLayout();
                    var held = new RenderTargetBitmap(272, 244, 192, 192, PixelFormats.Pbgra32);
                    held.Render(pet);
                    byte[] withPopup = new byte[pixels.Length];
                    held.CopyPixels(withPopup, 272 * 4, 0);
                    Assert(pixels.AsSpan().SequenceEqual(withPopup), "Balloon or upright body replaced the resting art");
                    pet.HoldingNotice = false;
                }
                dc.DrawImage(image, new Rect(i % 12 * 272, i / 12 * 244, 272, 244));
            }
        }
        Save(gallery, 12 * 272, 9 * 244, "lounge.png");
        var board = new BoxGame(PetAppearances.Default, 0, () => { });
        board.Measure(new Size(board.Width, board.Height));
        board.Arrange(new Rect(0, 0, board.Width, board.Height));
        var movie = new DrawingVisual();
        using (var dc = movie.RenderOpen())
        {
            for (int i = 0; i < 64; i++)
            {
                board.Advance(i / 9d);
                if (i == 28) board.Guess(1);
                if (i == 49) board.Guess(0);
                board.UpdateLayout();
                var image = new RenderTargetBitmap(348, 204, 144, 144, PixelFormats.Pbgra32);
                image.Render(board);
                dc.DrawImage(image, new Rect(i % 8 * 348, i / 8 * 204, 348, 204));
            }
        }
        Save(movie, 8 * 348, 8 * 204, "box-game.png");
        void Save(Visual v, int w, int h, string name)
        {
            var image = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            image.Render(v);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image));
            using var file = File.Create(Path.Combine(directory, name)); png.Save(file);
        }
    }

    private static void Assert(bool passed, string failure)
    {
        if (!passed) throw new InvalidOperationException(failure);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Pixel pixel);
}
