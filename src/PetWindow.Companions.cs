using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Forms = System.Windows.Forms;
using Pixel = System.Drawing.Point;

namespace XunXun;

sealed partial class PetWindow
{
    private WindowPerch? ledge;
    private double attachedAt;
    private BoxGame? boxes;
    private Task<Rect[]>? pendingBoxStart;
    private double boxesStarted;
    private const double GameLeft = 121, GameTop = 116;

    internal bool IsPerched => ledge is not null;
    internal BoxGame? Boxes => boxes;

    internal bool AttachAt(Pixel drop, double now)
    {
        if (reminders.HasVisible || boxes is not null || WindowPerch.At(drop) is not { } chosen)
            return false;
        StopCompanionMotion(now);
        ledge = chosen;
        attachedAt = now;
        playTray.Visibility = Visibility.Collapsed;
        return FollowLedge(now);
    }

    private bool FollowLedge(double now)
    {
        if (ledge is null) return false;
        double elapsed = Math.Max(0, now - attachedAt);
        var pad = pet.LedgeContact(elapsed);
        if (!ledge.TryPosition(112 * petScale.ScaleY, out var goal, out var inner))
        {
            LeaveLedge(now);
            return false;
        }
        pet.PerchTime = elapsed;
        pet.InnerLedge = inner;
        // Convert the screen-space target through the current presentation source.
        // A following tick reconciles rounding if Windows has just changed this window's DPI.
        Point local = PointFromScreen(new Point(goal.X, goal.Y));
        Point paw = pet.TranslatePoint(pad, this);
        Vector shift = local - paw;
        if (Math.Abs(shift.X) > .3) Left += shift.X;
        if (Math.Abs(shift.Y) > .3) Top += shift.Y;
        pet.InvalidateVisual();
        return true;
    }

    private void LeaveLedge(double now)
    {
        if (ledge is null) return;
        pet.PerchTime = null;
        ledge = null;
        roam.Reset(now);
    }

    private void StopCompanionMotion(double now)
    {
        HideChaseToy();
        ReleaseHighFivePointer();
        catPace.Stop();
        catPointer.Reset();
        roam.Reset(now);
        pet.AdvanceWalk(default);
        pet.Activity = Play.None;
        napButton.Content = "小睡";
        pet.Walking = chasingFast = false;
        pet.PointerPose = PointerPose.None;
        pet.RunPhase = -1;
        pet.RoamPose = default;
        runTravel = 0;
    }

    private async void ToggleBoxes()
    {
        if (boxes is not null || pendingBoxStart is not null) { EndBoxes(); return; }
        if (closed || reminders.HasVisible) return;
        // Icons may have moved since the previous roaming tick.
        var read = pendingBoxStart = iconsRead ?? Task.Run(DesktopIcons.Read);
        try
        {
            var latest = await read.WaitAsync(TimeSpan.FromSeconds(3));
            if (pendingBoxStart != read || closed) return;
            iconPixels = latest;
            nextWorkAreaRead = 0;
            nextIconsRead = clock.Elapsed.TotalSeconds + 4;
            BeginBoxes(clock.Elapsed.TotalSeconds);
        }
        catch (Exception ex) when (ex is TimeoutException or System.Runtime.InteropServices.COMException)
        {
            if (pendingBoxStart == read && !closed) BoxMessage("暂时读不到桌面空位，请再试一次");
        }
        finally { if (pendingBoxStart == read) pendingBoxStart = null; }
    }

    private void BoxMessage(string text)
    {
        ReminderPopup? popup = null;
        var view = new ReminderView("#F1C48D", () => popup?.Close(), hasDetail: false);
        view.Category.Text = "躲猫猫";
        view.Heading.Text = text;
        popup = TryShowReminder("躲猫猫", view);
    }

    internal bool BeginBoxes(double now)
    {
        if (closed || reminders.HasVisible || dragging || pet.IsMouseCaptured || boxes is not null) return false;
        var anchor = ScreenAnchor;
        var screen = Forms.Screen.FromPoint(new Pixel((int)anchor.X, (int)anchor.Y));
        UpdateDesktop(now, screen);
        int hidden = Random.Shared.Next(2);
        var game = new BoxGame(pet.Appearance, hidden, EndBoxes);
        var desired = DesktopPoint(anchor) - (Vector)game.GuestPosition;
        var site = BoxGame.FindSpace(workArea, desired, icons);
        if (site.IsEmpty)
        {
            BoxMessage("这一屏放不下纸箱，换块空地试试");
            return false;
        }
        LeaveLedge(now);
        StopCompanionMotion(now);
        pet.Visibility = Visibility.Hidden;
        playTray.Visibility = Visibility.Collapsed;
        Left = site.Left - GameLeft;
        Top = site.Top - GameTop;
        boxes = game;
        boxesStarted = now;
        Canvas.SetLeft(game, GameLeft);
        Canvas.SetTop(game, GameTop);
        ((Canvas)Surface).Children.Add(game);
        return true;
    }

    private void EndBoxes()
    {
        pendingBoxStart = null;
        if (boxes is not { } game) return;
        var guest = game.GuestPosition;
        ((Canvas)Surface).Children.Remove(game);
        boxes = null;
        pet.Visibility = Visibility.Visible;
        if (closed) return;
        Left += GameLeft + guest.X - AnchorX;
        Top += GameTop + guest.Y - AnchorY;
        StopCompanionMotion(clock.Elapsed.TotalSeconds);
        pet.InvalidateVisual();
    }
}
