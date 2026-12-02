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
            var partialFrame = new System.Drawing.Rectangle(-850, 12, 1530, 710);
            var secondary = new System.Drawing.Rectangle(-1280, 0, 1280, 900);
            Assert(WindowPerch.Place(partialFrame, secondary, 1, 1.5, -20, 84, out var innerPoint, out bool inner)
                && inner && innerPoint.X <= secondary.Right - 96 && innerPoint.Y >= 12 + 32 + 126,
                "The 150% monitor did not have enough room for the pet or caption");
            using var host = new Forms.Form
            {
                Text = "XunXun ledge fixture",
                Width = 550,
                Height = 260,
                StartPosition = Forms.FormStartPosition.Manual,
                ShowInTaskbar = false,
                TopMost = true
            };
            host.Location = new Pixel(work.Left + 90, work.Top + 190);
            host.Show();
            host.BringToFront();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Pixel Drop() => new(host.Left + host.Width / 2, host.Top + 4);
            Assert(!owner.AttachAt(new Pixel(host.Left + 100, host.Top + 120), 0), "Window body accepted as a ledge");
            Assert(owner.AttachAt(Drop(), 0), "Could not mount a native captioned window");
            Assert(pet.PerchTime is >= 0 and < .1, "Climb did not start");
            void Tick(double t) => owner.AdvanceMotion(Forms.Cursor.Position, t, 1 / 30d);
            owner.Topmost = false; owner.Topmost = true;
            foreach (var screen in screens)
            {
                owner.ResizePet(screen.Primary ? 1 : .5, 1);
                var area = screen.WorkingArea;
                host.SetBounds(area.Left + 70, area.Top + 180, Math.Min(590, area.Width - 110), 250);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                for (int i = 0; i < 4; i++) { Tick(1.5 + i * .04); await Dispatcher.Yield(DispatcherPriority.Render); }
                Assert(owner.IsPerched, "Lost the selected host during movement");
                var paw = pet.PointToScreen(pet.LedgeContact(pet.PerchTime!.Value));
                Assert(Math.Abs(paw.Y - host.Top) < 10 && paw.X > host.Left && paw.X < host.Right - 100,
                    $"Paw missed native ledge: {paw}, {host.Bounds}");
                var captionButton = new Pixel(host.Right - 25, host.Top + 16);
                Assert(WindowsNative.GetAncestor(WindowFromPoint(captionButton), 2) == host.Handle,
                    "Pet intercepted the native caption button");
            }
            var leave = pet.ContextMenu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "离开窗沿"));
            leave.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert(!owner.IsPerched && owner.AttachAt(Drop(), 2), "Manual detach or reattach failed");
            host.Top = Forms.Screen.FromHandle(host.Handle).WorkingArea.Top;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Tick(2);
            Assert(pet.PointToScreen(new Point(68, 10)).Y >= host.Top - 3, "Perched pet clipped by top of display");
            host.WindowState = Forms.FormWindowState.Minimized;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Tick(2.1);
            Assert(!owner.IsPerched && pet.PerchTime is null, "Minimized host left the pet attached");
            host.WindowState = Forms.FormWindowState.Normal;
            host.Top = work.Top + 150;
            host.BringToFront();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert(owner.AttachAt(Drop(), 2.2), "Could not remount");
            host.Close();
            Tick(2.3);
            Assert(!owner.IsPerched, "Closed window left a stale ledge");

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
                $"PASS: native ledge acquisition, follow/resize across {screens.Length} display(s), top edge, minimize and close; box placement, wrong/right guess, exit, timeout and reminder interruption.");
        }
        finally { owner.Close(); }
    }

    private static void RenderPoses(string directory)
    {
        var sprites = TabbyMotion.Assets.Value;
        for (int frame = 0; frame < 18; frame++)
        {
            double phase = frame / 17d;
            var pad = sprites.LedgePad(phase);
            var pixel = new byte[4];
            sprites.Frame("Climb", phase).CopyPixels(new Int32Rect((int)(pad.X * 2),
                (int)(pad.Y * 2) - 1, 1, 1), pixel, 4, 0);
            Assert(pixel[3] >= 128, "The climbing paw detached from the ledge");
        }
        var gallery = new DrawingVisual();
        using (var dc = gallery.RenderOpen())
        {
            var pet = new PetArt();
            pet.Measure(new Size(136, 122)); pet.Arrange(new Rect(0, 0, 136, 122));
            for (int i = 0; i < 24; i++)
            {
                pet.PerchTime = i / 16d;
                pet.InvalidateVisual(); pet.UpdateLayout();
                var image = new RenderTargetBitmap(272, 244, 192, 192, PixelFormats.Pbgra32);
                image.Render(pet);
                dc.DrawImage(image, new Rect(i % 6 * 272, i / 6 * 244, 272, 244));
            }
        }
        Save(gallery, 6 * 272, 4 * 244, "ledge.png");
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
