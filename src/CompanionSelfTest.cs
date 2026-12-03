using System;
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
            var toggle = pet.ContextMenu.Items.OfType<MenuItem>().Single(i => Equals(i.Header, "趴下陪我"));
            toggle.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert(owner.IsLounging, "Could not enter lounge over maximized host");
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
            host.Close();
            owner.SetAppearance(PetAppearances.Default);
            toggle.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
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
        var gallery = new DrawingVisual();
        using (var dc = gallery.RenderOpen())
        {
            var pet = new PetArt();
            var rest = new LoungeSession(0);
            byte[]? still = null;
            var pixels = new byte[272 * 244 * 4];
            pet.Measure(new Size(136, 122)); pet.Arrange(new Rect(0, 0, 136, 122));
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
                still ??= (byte[])pixels.Clone();
                for (int y = 0; y < 244; y++)
                {
                    int row = y * 272 * 4;
                    int left = y is >= 105 and < 208 ? 106 * 4 : 272 * 4;
                    int right = left == 272 * 4 ? left : 212 * 4;
                    Assert(pixels.AsSpan(row, left).SequenceEqual(still.AsSpan(row, left)) &&
                        pixels.AsSpan(row + right, 272 * 4 - right).SequenceEqual(still.AsSpan(row + right, 272 * 4 - right)),
                        "A body or tail pixel shifted during the resting expression");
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
