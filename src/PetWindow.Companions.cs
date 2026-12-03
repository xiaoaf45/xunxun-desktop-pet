using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Forms = System.Windows.Forms;
using Pixel = System.Drawing.Point;

namespace XunXun;

sealed partial class PetWindow
{
    private LoungeSession? lounge;
    private bool loungeChasing;
    private BoxGame? boxes;
    private Task<Rect[]>? pendingBoxStart;
    private double boxesStarted;
    private const double GameLeft = 121, GameTop = 116;

    internal bool IsLounging => lounge is not null;
    internal BoxGame? Boxes => boxes;

    internal void ToggleLounge(double now)
    {
        if (lounge is not null) { LeaveLounge(now); return; }
        EnterLounge(now);
    }

    private void EnterLounge(double now)
    {
        if (dragging || pet.IsMouseCaptured) return;
        EndBoxes();
        bool alreadyAsleep = pet.Activity == Play.Nap && pet.PlayTime >= 1.3;
        StopCompanionMotion(now);
        double duration = pet.Appearance.LoungeSettleSeconds;
        lounge = new LoungeSession(alreadyAsleep ? now - duration : now, duration);
        lounge.Advance(now, 0, default, false, false);
        pet.Lounge = lounge.Pose;
        UpdatePlayLabels();
        pet.InvalidateVisual();
    }

    internal void FinishDrop(Pixel drop, double now)
    {
        var paw = pet.PointToScreen(new Point(pet.FacingLeft ? 55 : 81, 104));
        if (!IsLounging && !DropEdge.At(drop) && !DropEdge.At(new Pixel((int)paw.X, (int)paw.Y))) return;
        // Shift inward once if released at a monitor edge, then leave the window stationary.
        var work = DesktopRect(Forms.Screen.FromPoint(drop).WorkingArea);
        var bounds = ReminderPetBounds();
        Left += Math.Clamp(bounds.Left, work.Left, Math.Max(work.Left, work.Right - bounds.Width)) - bounds.Left;
        Top += Math.Clamp(bounds.Top, work.Top, Math.Max(work.Top, work.Bottom - bounds.Height)) - bounds.Top;
        EnterLounge(now);
    }

    private bool AdvanceLounge(Pixel cursor, double now, double frame)
    {
        if (lounge is null || loungeChasing) return false;
        var pointer = DesktopPoint(new Point(cursor.X, cursor.Y));
        var face = pet.TranslatePoint(new Point(pet.FacingLeft ? 58 : 78, 77), this);
        face.Offset(Left, Top);
        var pointerScreen = Forms.Screen.FromPoint(cursor);
        var anchor = ScreenAnchor;
        var screen = Forms.Screen.FromPoint(new Pixel((int)anchor.X, (int)anchor.Y));
        bool reachable = screen.DeviceName == pointerScreen.DeviceName || DesktopRoam.FindCrossing(face,
            DesktopRect(screen.Bounds), DesktopRect(pointerScreen.Bounds),
            WalkBounds(DesktopRect(screen.WorkingArea)), WalkBounds(DesktopRect(pointerScreen.WorkingArea))) != null;
        bool playing = dragging || pet.IsMouseCaptured || pet.Activity != Play.None || pet.ContextMenu?.IsOpen == true;
        bool pursue = lounge.Advance(now, frame, pointer - face, playing, reachable && pointerScreen.WorkingArea.Contains(cursor)
            && !playing && !pet.HoldingNotice && !pet.IsMouseOver && !playTray.IsMouseOver);
        pet.Lounge = lounge.Pose;
        if (!pursue) return true;
        loungeChasing = true;
        pet.Lounge = null;
        roam.BeginPursuit(pointer, now);
        return false;
    }

    private void RestAfterChase(double now)
    {
        StopCompanionMotion(now, stopActivity: false);
        loungeChasing = false;
        lounge = new LoungeSession(now, pet.Appearance.LoungeSettleSeconds);
        pet.Lounge = lounge.Pose;
    }

    private void LeaveLounge(double now)
    {
        if (lounge is null) return;
        lounge = null;
        loungeChasing = false;
        pet.Lounge = null;
        roam.Reset(now);
        UpdatePlayLabels();
        pet.InvalidateVisual();
    }

    private void StopCompanionMotion(double now, bool stopActivity = true)
    {
        HideChaseToy();
        ReleaseHighFivePointer();
        catPace.Stop();
        catPointer.Reset();
        roam.Reset(now);
        pet.AdvanceWalk(default);
        if (stopActivity)
        {
            pet.Activity = Play.None;
            napButton.Content = "小睡";
        }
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
        LeaveLounge(now);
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
