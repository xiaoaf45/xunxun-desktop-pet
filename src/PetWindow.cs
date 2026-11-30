using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace XunXun;

sealed class PetWindow : Window
{
    private sealed record TaskCard(ReminderView View, Button Open);
    private sealed class TaskAlert(Notice item)
    {
        public Notice Item { get; set; } = item;
        public DateTime Seen { get; set; } = DateTime.UtcNow;
        public TaskCard? Card { get; set; }
        public ReminderPopup? Popup { get; set; }
    }

    private readonly Dictionary<(string, string, bool), TaskAlert> sessions = [];
    private readonly Dictionary<string, Window> demoWindows = new();
    private readonly PetArt pet = new();
    private readonly string? appearanceFile;
    private readonly DesktopRoam roam = new();
    private readonly CatPace catPace = new();
    private readonly CatPointer catPointer = new();
    private readonly RoamTricks roamTricks = new();
    private readonly ScaleTransform petScale = new(1, 1, 70, 73);
    private const double AnchorX = 288;
    private const double AnchorY = 219;
    internal const int NoticeDurationSeconds = 10;
    private readonly ReminderStack reminders;
    private readonly TaskCard? previewCard;
    private readonly bool preview;
    private readonly Border playTray;
    private readonly Button feedButton;
    private readonly Button danceButton;
    private readonly Button napButton;
    private readonly DispatcherTimer animation;
    private readonly DispatcherTimer firstDemo;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Forms.NotifyIcon? tray;
    private readonly System.Drawing.Icon? trayImage;
    private readonly TaskInbox? inbox;
    private readonly WellnessReminders? wellness;
    private readonly DailyBriefing? briefing;
    private static readonly Uri IconResource = new("pack://application:,,,/Assets/xunxun.ico");
    private TaskAlert? previewAlert;
    private bool quiet;
    private bool closed;
    private Window? launcher;
    private double playingSince;
    private double offerPlayUntil = 4.2;
    private double lastFrame;
    private double lastHover;
    private double lastStroke;
    private double strokeX;
    private int strokeDirection;
    private int strokes;
    private double nextWorkAreaRead;
    private double nextIconsRead;
    private Task<Rect[]>? iconsRead;
    private Rect[] iconPixels = Array.Empty<Rect>();
    private Rect[] icons = Array.Empty<Rect>();
    private DesktopRoam.Display[] displays = [];
    private Rect workArea;
    private Point press;
    private Vector dragOffset;
    private Play pressAction;
    private HighFivePointer? highFivePointer;
    private bool dragging;
    private double pressedSince;
    private readonly CatAttention attention = new();
    private Point? boundGoal;
    private double boundTravel;
    private const double BoundStride = 136 / 5.65 * .828 * 2.35;
    private int demoStage;
    private DateTime cleanupAt;

    public FrameworkElement Surface { get; }
    public Button OpenButton => previewCard!.Open;
    public Notice? Current => previewAlert?.Item;
    internal Play CurrentPlay => pet.Activity;

    public PetWindow(bool preview = false, BriefingClient? briefingClient = null)
    {
        this.preview = preview;
        if (!preview)
        {
            appearanceFile = Path.Combine(HookRegistration.AppDataDirectory, "pet-appearance.json");
            pet.Appearance = PetAppearancePreferences.Load(appearanceFile);
        }
        Width = 364;
        Height = 302;
        Title = "巡巡 · AI 桌宠";
        Icon = BitmapFrame.Create(IconResource);
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = !preview;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        FontFamily = new FontFamily("Microsoft YaHei UI");

        var canvas = new Canvas { Width = Width, Height = Height, Background = Brushes.Transparent };
        Surface = canvas;
        reminders = new ReminderStack(this);
        reminders.SpaceAvailable += () => Dispatcher.InvokeAsync(RefreshTasks);
        if (preview)
        {
            previewCard = CreateTaskCard(() => { if (previewAlert is { } alert) Dismiss(alert); },
                () => { if (previewAlert is { } alert) Jump(alert, previewCard!); });
            Canvas.SetLeft(previewCard.View.Frame, 8);
            Canvas.SetTop(previewCard.View.Frame, 4);
            canvas.Children.Add(previewCard.View.Frame);
        }

        Canvas.SetLeft(pet, 218);
        Canvas.SetTop(pet, 146);
        pet.RenderTransform = petScale;
        canvas.Children.Add(pet);
        var playButtons = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (title, tip, activity) in new[]
        {
            ("喂食", "丢一根胡萝卜", Play.Feed),
            ("抛球", "和巡巡玩接球", Play.Fetch),
            ("跳舞", "让巡巡跳支舞", Play.Dance),
            ("小睡", "小睡或叫醒巡巡", Play.Nap)
        })
        {
            var button = Action(title, false);
            button.FontSize = 11;
            button.Padding = new Thickness(3.5, 4, 3.5, 4);
            button.Margin = new Thickness(1);
            button.ToolTip = tip;
            button.Click += (_, _) => StartPlay(activity);
            playButtons.Children.Add(button);
        }
        feedButton = (Button)playButtons.Children[0];
        danceButton = (Button)playButtons.Children[2];
        napButton = (Button)playButtons.Children[3];
        UpdatePlayLabels();
        playTray = new Border
        {
            Child = playButtons, Padding = new Thickness(3), CornerRadius = new CornerRadius(11),
            Background = ColorBrush("#23233C"), BorderBrush = ColorBrush("#555473"),
            BorderThickness = new Thickness(1), Visibility = preview ? Visibility.Collapsed : Visibility.Visible
        };
        Canvas.SetLeft(playTray, 218);
        Canvas.SetTop(playTray, 263);
        canvas.Children.Add(playTray);
        Content = canvas;

        var menu = new ContextMenu();
        var appearances = new MenuItem { Header = "切换形象" };
        foreach (var appearance in PetAppearances.BuiltIn)
        {
            var choice = new MenuItem { Header = appearance.Name, Tag = appearance, IsCheckable = true };
            choice.Click += (_, _) => { SetAppearance(appearance); choice.IsChecked = true; };
            appearances.Items.Add(choice);
        }
        appearances.SubmenuOpened += (_, _) =>
        {
            foreach (var choice in appearances.Items.OfType<MenuItem>())
                choice.IsChecked = choice.Tag == pet.Appearance;
        };
        menu.Items.Add(appearances);
        AddMenu(menu, "启动 Claude / Codex", OpenLauncher);
        AddMenu(menu, "任务收件箱", OpenInbox);
        AddMenu(menu, "每日简报", () => briefing?.Show());
        AddMenu(menu, "喝水和起身提醒", () => wellness?.ShowSettings());
        AddMenu(menu, "播放提醒演示", StartDemo);
        AddMenu(menu, "设置任务提醒", () => HookRegistration.Offer(this, manual: true));
        var mute = new MenuItem { Header = "免打扰", IsCheckable = true };
        mute.Click += (_, _) => SetQuiet(mute.IsChecked);
        menu.Items.Add(mute);
        menu.Opened += (_, _) => mute.IsChecked = quiet;
        AddMenu(menu, "退出巡巡", () => Application.Current.Shutdown());
        pet.ContextMenu = menu;
        pet.MouseEnter += (_, eventArgs) =>
        {
            lastHover = clock.Elapsed.TotalSeconds;
            strokes = 0;
            strokeDirection = 0;
            strokeX = eventArgs.GetPosition(pet).X;
            RevealPlay();
        };
        pet.MouseLeave += (_, _) => OfferPlayBriefly();
        playTray.MouseEnter += (_, _) => RevealPlay();
        playTray.MouseLeave += (_, _) => OfferPlayBriefly();
        pet.MouseLeftButtonDown += (_, eventArgs) =>
        {
            ReleaseHighFivePointer();
            if (eventArgs.ClickCount == 2)
            {
                eventArgs.Handled = true;
                OpenLauncher();
                return;
            }
            pressedSince = clock.Elapsed.TotalSeconds;
            press = eventArgs.GetPosition(this);
            dragOffset = PointToScreen(press) - PointToScreen(new Point());
            bool highFive = pet.PointerPose == PointerPose.Paw
                && (pet.Appearance is not ISpritePetAppearance
                    || CatPointer.HitsPaw(eventArgs.GetPosition(pet), pet.HighFiveContact(0)));
            pressAction = pet.Activity == Play.Nap ? Play.Wake : highFive ? Play.HighFive : Play.Pat;
            dragging = false;
            pet.CaptureMouse();
            pet.Cursor = PetCursors.Pressed;
        };
        pet.MouseMove += (_, eventArgs) =>
        {
            var position = eventArgs.GetPosition(pet);
            if (eventArgs.LeftButton == MouseButtonState.Released)
            {
                CheckRub(position.X);
                return;
            }
            if (!pet.IsMouseCaptured) return;
            UpdatePickup(clock.Elapsed.TotalSeconds, true, eventArgs.GetPosition(this) - press);
            if (!dragging) return;
            var cursor = Forms.Cursor.Position;
            var windowOrigin = DesktopPoint(new Point(cursor.X, cursor.Y) - dragOffset);
            Left = windowOrigin.X;
            Top = windowOrigin.Y;
        };
        pet.MouseLeftButtonUp += (_, _) =>
        {
            bool pickedUp = pet.IsMouseCaptured;
            bool dragged = dragging;
            pet.ReleaseMouseCapture();
            pet.Cursor = PetCursors.Open;
            if (!pickedUp || dragged) return;
            StartPlay(pressAction);
            if (pressAction == Play.HighFive)
            {
                var cursor = Forms.Cursor.Position;
                highFivePointer = new HighFivePointer(new Point(cursor.X, cursor.Y),
                    pet.PointToScreen(pet.HighFiveContact(0)));
                pet.Cursor = PetCursors.Pressed;
            }
        };
        pet.LostMouseCapture += (_, _) =>
        {
            pet.Cursor = PetCursors.Open;
            if (!dragging) return;
            dragging = false;
            pet.IsBeingDragged = false;
            pet.InvalidateVisual();
            nextWorkAreaRead = 0;
            roam.Reset(clock.Elapsed.TotalSeconds);
        };
        Deactivated += (_, _) => ReleaseHighFivePointer();

        var work = SystemParameters.WorkArea;
        workArea = work;
        Left = work.Right - Width - 26;
        Top = work.Bottom - Height - 13;
        animation = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        animation.Tick += (_, _) => Animate();
        if (!preview) animation.Start();
        firstDemo = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        firstDemo.Tick += (_, _) => { firstDemo.Stop(); DemoTo(1); };
        Closed += (_, _) =>
        {
            closed = true;
            animation.Stop();
            firstDemo.Stop();
            if (tray is not null) { tray.Visible = false; tray.Dispose(); }
            trayImage?.Dispose();
            wellness?.Dispose();
            briefing?.Dispose();
            reminders.Dispose();
        };
        if (!preview)
        {
            inbox = new TaskInbox();
            wellness = new WellnessReminders(this, () => !quiet);
            briefing = new DailyBriefing(this, inbox, () => !quiet, OpenInbox, briefingClient);
            using var stream = Application.GetResourceStream(IconResource).Stream;
            using var image = new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
            trayImage = (System.Drawing.Icon)image.Clone();
            tray = TrayIcon(trayImage);
        }
        RefreshTasks();
    }

    private Forms.NotifyIcon TrayIcon(System.Drawing.Icon image)
    {
        var menu = new Forms.ContextMenuStrip();
        var appearances = new Forms.ToolStripMenuItem("切换形象");
        foreach (var appearance in PetAppearances.BuiltIn)
        {
            var choice = new Forms.ToolStripMenuItem(appearance.Name) { Tag = appearance };
            choice.Click += (_, _) => SetAppearance(appearance);
            appearances.DropDownItems.Add(choice);
        }
        appearances.DropDownOpening += (_, _) =>
        {
            foreach (var choice in appearances.DropDownItems.OfType<Forms.ToolStripMenuItem>())
                choice.Checked = choice.Tag == pet.Appearance;
        };
        menu.Items.Add(appearances);
        menu.Items.Add("启动 Claude / Codex", null, (_, _) => OpenLauncher());
        menu.Items.Add("任务收件箱", null, (_, _) => OpenInbox());
        menu.Items.Add("每日简报", null, (_, _) => briefing?.Show());
        menu.Items.Add("喝水和起身提醒", null, (_, _) => wellness?.ShowSettings());
        menu.Items.Add("播放提醒演示", null, (_, _) => StartDemo());
        menu.Items.Add("设置任务提醒", null, (_, _) => HookRegistration.Offer(this, manual: true));
        var mute = new Forms.ToolStripMenuItem("免打扰") { CheckOnClick = true };
        mute.CheckedChanged += (_, _) => SetQuiet(mute.Checked);
        menu.Opening += (_, _) => mute.Checked = quiet;
        menu.Items.Add(mute);
        menu.Items.Add("退出巡巡", null, (_, _) => Application.Current.Shutdown());
        return new Forms.NotifyIcon
        {
            Icon = image,
            Text = "巡巡 · AI 桌宠",
            ContextMenuStrip = menu,
            Visible = true
        };
    }

    internal void SetAppearance(PetAppearance appearance)
    {
        if (pet.Appearance == appearance) return;
        ReleaseHighFivePointer();
        pet.Appearance = appearance;
        catPace.Stop();
        catPointer.Reset();
        UpdatePlayLabels();
        if (appearanceFile is not null) PetAppearancePreferences.Save(appearanceFile, appearance);
    }

    private void UpdatePlayLabels()
    {
        bool cat = pet.Appearance is CatAppearance;
        feedButton.ToolTip = cat ? "给橘猫一颗零食" : "丢一根胡萝卜";
        danceButton.Content = cat ? "蹦跑" : "跳舞";
        danceButton.ToolTip = cat ? "让橘猫向前蹦跑几步" : "让巡巡跳支舞";
    }

    private void OpenLauncher()
    {
        if (launcher is { IsVisible: true }) launcher.Activate();
        else launcher = HookSetupWindow.Launch(this);
    }

    private void OpenInbox() => inbox?.Show(this);

    public void Receive(Notice item)
    {
        inbox?.Observe(item, DateTimeOffset.UtcNow);
        var key = NoticeKey(item);
        if (item.Mood is Mood.Approval or Mood.Question or Mood.Done)
        {
            if (!sessions.TryGetValue(key, out var alert)) sessions.Add(key, new(item));
            else
            {
                if (alert.Item == item) return;
                alert.Item = item;
                alert.Seen = DateTime.UtcNow;
                if (alert.Card is { } view) BindTask(view, item);
                alert.Popup?.Restart();
            }
        }
        else if (sessions.TryGetValue(key, out var last)
            && (item.Mood == Mood.Interrupted
                || item.Mood == Mood.Ended && last.Item.Mood != Mood.Done
                || item.Mood == Mood.PromptResolved && last.Item.Mood != Mood.Done && last.Item.Tool == item.Tool))
            RemoveTask(last);
        else return;
        RefreshTasks();
    }

    private void RefreshTasks()
    {
        if (closed) return;
        if (previewCard is { } snapshot)
        {
            previewAlert = sessions.Values.MinBy(alert => alert.Seen);
            snapshot.View.Frame.Visibility = quiet || previewAlert is null ? Visibility.Collapsed : Visibility.Visible;
            if (previewAlert is { } alert)
            {
                BindTask(snapshot, alert.Item);
                snapshot.View.Countdown.Text = $"{NoticeDurationSeconds} 秒";
            }
            return;
        }
        if (quiet || !reminders.HasSpace) return;
        foreach (var alert in sessions.Values.Where(alert => alert.Popup is null).OrderBy(alert => alert.Seen))
        {
            if (!reminders.HasSpace) break;
            var view = alert.Card ??= CreateTaskCard(() => Dismiss(alert), () => Jump(alert, alert.Card!));
            BindTask(view, alert.Item);
            alert.Popup = TryShowReminder("任务提醒", view.View, () => Dismiss(alert));
            if (alert.Popup is null) break;
            alert.Popup.Window.Closed += (_, _) =>
            {
                if (!quiet && sessions.GetValueOrDefault(NoticeKey(alert.Item)) == alert)
                    sessions.Remove(NoticeKey(alert.Item));
            };
        }
    }

    private static TaskCard CreateTaskCard(System.Action dismiss, System.Action jump)
    {
        var view = new ReminderView("#FFC395", dismiss);
        var open = Action("回到任务  ↗", true);
        open.Click += (_, _) => jump();
        view.Actions.Children.Add(open);
        return new(view, open);
    }

    private static void BindTask(TaskCard card, Notice item)
    {
        var (tag, title, accent) = item.Mood switch
        {
            Mood.Approval => ("待审批", "有一步需要你确认", "#FFC395"),
            Mood.Question => ("待回答", "有个问题等你回答", "#C5B6FF"),
            _ => ("已完成", "这一轮工作结束了", "#8FE5CD")
        };
        card.View.SetAccent(accent);
        card.View.Category.Text = $"{tag}  ·  {item.Provider}" + (item.Demo ? "  ·  演示" : "");
        card.View.Heading.Text = title;
        card.View.Detail.Text = item.Demo ? item.Mood switch
        {
            Mood.Approval => "组件文档 · 等待确认是否运行检查",
            Mood.Question => "测试工作区 · 请选择要验证的范围",
            _ => "测试工作区 · 可以回去查看结果"
        } : string.IsNullOrEmpty(item.Project) ? "从已接入会话收到的提醒" : item.Project;
        bool t3 = item.Provider == T3Completion.Provider;
        bool linked = item.Demo || TaskTarget.Available(item);
        card.Open.IsEnabled = linked;
        card.Open.Background = ColorBrush(linked ? "#9AE9CE" : "#39304C");
        card.Open.Foreground = ColorBrush(linked ? "#192C27" : "#E9E4F3");
        card.Open.Content = item.Demo ? "回到任务  ↗"
            : t3 && linked ? "回到 T3 Code  ↗" : linked ? "切到任务窗口  ↗" : "未绑定窗口";
    }

    internal bool HasReminderSpace => !quiet && reminders.HasSpace;

    internal ReminderPopup? TryShowReminder(string title, ReminderView view, System.Action? expired = null) =>
        quiet ? null : reminders.TryShow("巡巡 · " + title, view, expired);

    internal Rect ReminderWorkArea()
    {
        if (PresentationSource.FromVisual(this) is null) return SystemParameters.WorkArea;
        var anchor = ScreenAnchor;
        return DesktopRect(Forms.Screen.FromPoint(new System.Drawing.Point((int)anchor.X, (int)anchor.Y)).WorkingArea);
    }

    private void SetQuiet(bool value)
    {
        quiet = value;
        if (quiet)
        {
            foreach (var alert in sessions.Values)
            {
                alert.Popup?.Close();
                alert.Popup = null;
                alert.Card = null;
            }
            wellness?.SuspendPopup();
            briefing?.SuspendPopup();
        }
        RefreshTasks();
        if (tray is not null) tray.Text = quiet ? "巡巡 · 免打扰" : "巡巡 · AI 桌宠";
    }

    internal void UpdatePickup(double elapsed, bool pressed, Vector shift)
    {
        if (dragging || !pressed || !pet.IsMouseCaptured) return;
        bool moved = Math.Abs(shift.X) >= SystemParameters.MinimumHorizontalDragDistance
                  || Math.Abs(shift.Y) >= SystemParameters.MinimumVerticalDragDistance;
        bool held = pet.Appearance is ISpritePetAppearance && elapsed - pressedSince >= .32;
        if (!moved && !held) return;
        dragging = true;
        StartPlay(Play.None);
        pet.IsBeingDragged = true;
        pet.RoamPose = default;
        pet.InvalidateVisual();
    }

    private void Animate()
    {
        double elapsed = clock.Elapsed.TotalSeconds;
        reminders.Tick(Stopwatch.GetTimestamp());
        double frame = Math.Clamp(elapsed - lastFrame, 0, 0.075);
        lastFrame = elapsed;
        pet.Time = elapsed;
        pet.PlayTime = elapsed - playingSince;
        if (pet.Activity != Play.None && pet.PlayTime >= pet.Activity.Duration())
            pet.Activity = Play.None;
        if (elapsed >= offerPlayUntil && pet.Activity == Play.None)
            playTray.Visibility = Visibility.Collapsed;
        UpdatePickup(elapsed, Mouse.LeftButton == MouseButtonState.Pressed, default);
        MoveHighFivePointer();
        AdvanceMotion(Forms.Cursor.Position, elapsed, frame);
        pet.InvalidateVisual();
        if (DateTime.UtcNow < cleanupAt) return;
        cleanupAt = DateTime.UtcNow.AddSeconds(30);
        var expired = sessions.Where(pair => !pair.Value.Item.Demo
            && DateTime.UtcNow - pair.Value.Seen > TimeSpan.FromHours(2))
            .Select(pair => pair.Value).ToArray();
        foreach (var alert in expired) RemoveTask(alert);
        if (expired.Length != 0) RefreshTasks();
    }

    internal Point ScreenAnchor => PointToScreen(new Point(AnchorX, AnchorY));

    internal void PlaceAnchor(Point pixel, double elapsed)
    {
        var next = DesktopPoint(pixel);
        Left = next.X - AnchorX;
        Top = next.Y - AnchorY;
        nextWorkAreaRead = 0;
        roam.Reset(elapsed);
        catPace.Stop();
    }

    internal void AdvanceMotion(System.Drawing.Point cursor, double elapsed, double frame)
    {
        var point = ScreenAnchor;
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)point.X, (int)point.Y));
        UpdateDesktop(elapsed, screen);
        var before = new Point(Left, Top);
        double pointerDistance = UpdatePointerAndWalk(cursor, elapsed, frame, screen);
        pet.AdvanceWalk((new Point(Left, Top) - before) / petScale.ScaleX);
        if (pet.Appearance is ISpritePetAppearance && pet.Activity == Play.None && !dragging)
            pet.PointerPose = catPointer.Pose(elapsed, pointerDistance,
                pet.Walking, pet.IsMouseOver ? elapsed - lastHover : null);
    }

    private void MoveHighFivePointer()
    {
        if (highFivePointer is not { } gesture) return;
        var cursor = Forms.Cursor.Position;
        var current = new Point(cursor.X, cursor.Y);
        if (pet.Activity != Play.HighFive || !IsActive || Mouse.LeftButton != MouseButtonState.Released
            || !gesture.TryFollow(current, pet.PointToScreen(pet.HighFiveContact(pet.PlayTime)),
                pet.PlayTime, out var target))
        {
            ReleaseHighFivePointer();
            return;
        }

        if (target != current)
            Forms.Cursor.Position = new System.Drawing.Point((int)target.X, (int)target.Y);
    }

    private void ReleaseHighFivePointer()
    {
        if (highFivePointer is null) return;
        highFivePointer = null;
        pet.Cursor = PetCursors.Open;
    }

    private void UpdateDesktop(double elapsed, Forms.Screen screen)
    {
        bool refreshed = iconsRead is { IsCompleted: true };
        if (refreshed)
        {
            if (iconsRead!.IsCompletedSuccessfully) iconPixels = iconsRead.Result;
            else _ = iconsRead.Exception;
            iconsRead = null;
        }
        if (elapsed >= nextIconsRead && iconsRead is null)
        {
            nextIconsRead = elapsed + 4;
            iconsRead = Task.Run(DesktopIcons.Read);
        }
        workArea = DesktopRect(screen.WorkingArea);
        if (!refreshed && elapsed < nextWorkAreaRead) return;
        nextWorkAreaRead = elapsed + 1;
        icons = iconPixels.Select(box => new Rect(DesktopPoint(box.TopLeft), DesktopPoint(box.BottomRight))).ToArray();
        displays = Forms.Screen.AllScreens.Select(display => new DesktopRoam.Display(display.DeviceName,
            DesktopRect(display.Bounds), WalkBounds(DesktopRect(display.WorkingArea)))).ToArray();
    }

    private Point DesktopPoint(Point pixel)
    {
        var local = PointFromScreen(pixel);
        return new Point(Left + local.X, Top + local.Y);
    }

    private Rect DesktopRect(System.Drawing.Rectangle pixels) =>
        new(DesktopPoint(new Point(pixels.Left, pixels.Top)), DesktopPoint(new Point(pixels.Right, pixels.Bottom)));

    private static Rect WalkBounds(Rect work) =>
        new(work.Left + Math.Min(65, work.Width / 4), work.Top + Math.Min(71, work.Height / 4),
            Math.Max(1, work.Width - 130), Math.Max(1, work.Height - 155));

    private double UpdatePointerAndWalk(System.Drawing.Point cursor, double elapsed, double frame, Forms.Screen screen)
    {
        var pointer = DesktopPoint(new Point(cursor.X, cursor.Y));
        var position = new Point(Left + AnchorX, Top + AnchorY);
        Vector towardsPointer = pointer - position;
        double pointerDistance = towardsPointer.LengthSquared;
        bool near = pointerDistance < 125 * 125;
        var bounds = WalkBounds(workArea);
        var activeDisplay = new DesktopRoam.Display(screen.DeviceName, DesktopRect(screen.Bounds), bounds);
        var pointerScreen = Forms.Screen.FromPoint(cursor);
        var pointerArea = DesktopRect(pointerScreen.WorkingArea);
        bool sameScreen = screen.Equals(pointerScreen);
        var crossing = sameScreen ? null : DesktopRoam.FindCrossing(position,
            activeDisplay.Frame, DesktopRect(pointerScreen.Bounds), bounds, WalkBounds(pointerArea));
        bool following = roam.TrackPointer(position, pointer,
            pointerArea.Contains(pointer) && (sameScreen || crossing is not null), elapsed);
        pet.LookAt = near || following ? towardsPointer : default;
        pet.PointerPose = PointerPose.None;
        if (pet.Activity == Play.None && !dragging && pet.Appearance is not ISpritePetAppearance)
        {
            if (pet.IsMouseOver && elapsed - lastHover > 1.35)
                pet.PointerPose = PointerPose.Paw;
            else if (near && (!pet.IsMouseOver || elapsed - lastHover > 0.24))
                pet.PointerPose = PointerPose.Sniff;
        }
        pet.Walking = false;

        bool canRoam = pet.Activity == Play.None
            && !pet.IsMouseCaptured && !dragging && !pet.IsMouseOver && !playTray.IsMouseOver;
        pet.RoamPose = roamTricks.Update(elapsed, canRoam && !following);
        bool cat = pet.Appearance is ISpritePetAppearance;
        if (cat)
        {
            // The eyes sit above and slightly ahead of the window anchor.
            var eye = new Vector(pet.FacingLeft ? -12 : 12, -29) * petScale.ScaleX;
            pet.CatLook = attention.Step((towardsPointer - eye) / petScale.ScaleX,
                near || following, elapsed, frame);
        }
        if (cat && !dragging && !pet.IsMouseCaptured
            && (pet.Activity == Play.Dance || pet.RoamPose.Trick == RoamTrick.Hop))
        {
            bool dance = pet.Activity == Play.Dance;
            double progress = dance ? pet.PlayTime / Play.Dance.Duration() : pet.RoamPose.Progress;
            AdvanceBound(position, bounds, progress, dance ? 5 : 3, frame);
            return pointerDistance;
        }
        boundGoal = null;
        pet.BoundPhase = -1;
        bool inPlace = cat && (pet.Activity != Play.None || pet.RoamPose.Trick != RoamTrick.None);
        if (!canRoam || inPlace)
        {
            catPace.Stop();
            // Keep the hit area stable under the cursor during an interaction.
            if (!inPlace && !pet.IsMouseCaptured && !dragging && !pet.IsMouseOver && !playTray.IsMouseOver)
                ResizePet(DesktopRoam.ScaleFor(position, position, icons), frame);
            return pointerDistance;
        }

        var target = roam.Step(position, bounds, elapsed, frame, following ? pointer : null, icons,
            crossing, activeDisplay, displays, cat ? CatPace.Route : null);
        Vector movement = target - position;
        if (cat)
        {
            bool facingLeft = pet.FacingLeft;
            movement = catPace.Step(movement, frame, petScale.ScaleX, ref facingLeft);
            pet.FacingLeft = facingLeft;
        }
        bool moving = movement.LengthSquared >= (cat ? .000001 : .01);
        if (!cat || moving)
            ResizePet(DesktopRoam.ScaleFor(position, position + movement, icons), frame);
        if (!moving) return pointerDistance;
        Left += movement.X;
        Top += movement.Y;
        pet.Walking = true;
        if (!cat && Math.Abs(movement.X) > 0.25) pet.FacingLeft = movement.X < 0;
        return pointerDistance;
    }

    private void AdvanceBound(Point position, Rect bounds, double progress, int strides, double frame)
    {
        if (boundGoal is null)
        {
            int sign = pet.FacingLeft ? -1 : 1;
            double room = sign > 0 ? bounds.Right - position.X : position.X - bounds.Left;
            if (room < strides * BoundStride * petScale.ScaleX) sign = -sign;
            boundGoal = new Point(Math.Clamp(position.X + sign * (strides + 1) * BoundStride, bounds.Left, bounds.Right),
                                  Math.Clamp(position.Y, bounds.Top, bounds.Bottom));
            pet.FacingLeft = boundGoal.Value.X < position.X;
            boundTravel = 0;
            catPace.Stop();
        }
        double desired = Math.Clamp(progress, 0, 1) * strides * BoundStride;
        double step = Math.Clamp(desired - boundTravel, 0, 155 * frame) * petScale.ScaleX;
        var next = DesktopRoam.WanderToward(position, boundGoal.Value, bounds, step, icons);
        var delta = next - position;
        if (delta.LengthSquared > .000001)
        {
            boundTravel += delta.Length / petScale.ScaleX;
            Left += delta.X;
            Top += delta.Y;
            ResizePet(DesktopRoam.ScaleFor(position, next, icons), frame);
        }
        pet.BoundPhase = delta.LengthSquared > .000001 || progress < .03 ? boundTravel / BoundStride : -1;
    }

    private void ResizePet(double target, double frame)
    {
        double change = target - petScale.ScaleX;
        if (Math.Abs(change) < 0.001) return;
        double scale = petScale.ScaleX + Math.Clamp(change, -3.5 * frame, 2.2 * frame);
        petScale.ScaleX = petScale.ScaleY = scale;
        Canvas.SetTop(playTray, 263 - (1 - scale) * 39);
    }

    private void CheckRub(double mouseX)
    {
        double delta = mouseX - strokeX;
        if (Math.Abs(delta) < 13) return;
        strokeX = mouseX;
        double elapsed = clock.Elapsed.TotalSeconds;
        if (elapsed - lastStroke > 0.6) strokes = 0;
        lastStroke = elapsed;
        int direction = Math.Sign(delta);
        if (strokeDirection != direction) strokes++;
        strokeDirection = direction;
        if (strokes < 3 || pet.Activity != Play.None) return;
        strokes = 0;
        StartPlay(Play.Rub);
    }

    private void RevealPlay()
    {
        playTray.Visibility = Visibility.Visible;
        OfferPlayBriefly();
    }

    private void OfferPlayBriefly() => offerPlayUntil = pet.IsMouseOver || playTray.IsMouseOver
        ? double.PositiveInfinity
        : clock.Elapsed.TotalSeconds + 3;

    internal void StartPlay(Play activity)
    {
        ReleaseHighFivePointer();
        boundGoal = null;
        pet.BoundPhase = -1;
        pet.Activity = activity == Play.Nap && pet.Activity == Play.Nap ? Play.Wake : activity;
        pet.PlayTime = 0;
        playingSince = clock.Elapsed.TotalSeconds;
        napButton.Content = pet.Activity == Play.Nap ? "叫醒" : "小睡";
        RevealPlay();
        pet.InvalidateVisual();
    }

    internal void PlayReminder(Play activity)
    {
        if (!dragging) StartPlay(activity);
    }

    public void StartDemo()
    {
        ClearDemoAlerts();
        foreach (var window in demoWindows.Values.ToArray()) window.Close();
        SetQuiet(false);
        demoStage = 0;
        var work = SystemParameters.WorkArea;
        Left = work.Right - Width - 26;
        Top = work.Bottom - Height - 13;
        firstDemo.Stop();
        firstDemo.Start();
    }

    private static (string, string, bool) NoticeKey(Notice item) => (item.Provider, item.Session, item.Demo);

    private void RemoveTask(TaskAlert alert)
    {
        sessions.Remove(NoticeKey(alert.Item));
        alert.Popup?.Close();
    }

    private void Dismiss(TaskAlert alert, bool advanceDemo = true)
    {
        if (sessions.GetValueOrDefault(NoticeKey(alert.Item)) != alert) return;
        RemoveTask(alert);
        if (alert.Item.Demo && advanceDemo) DemoTo(demoStage + 1);
        else RefreshTasks();
    }

    private void ClearDemoAlerts()
    {
        foreach (var alert in sessions.Values.Where(alert => alert.Item.Demo).ToArray()) RemoveTask(alert);
    }

    private void DemoTo(int stage)
    {
        demoStage = stage;
        ClearDemoAlerts();
        switch (stage)
        {
            case 1: Receive(Notice.Sample("Claude Code", Mood.Approval)); break;
            case 2: Receive(Notice.Sample("Codex CLI", Mood.Question)); break;
            case 3: Receive(Notice.Sample("Codex CLI", Mood.Done)); break;
            default: RefreshTasks(); break;
        }
    }

    private void Jump(TaskAlert alert, TaskCard card)
    {
        var item = alert.Item;
        if (!item.Demo)
        {
            if (TaskTarget.TryOpen(item, out var reason)) Dismiss(alert);
            else card.View.Detail.Text = reason;
            return;
        }

        if (demoWindows.TryGetValue(item.Provider, out var old)) old.Close();
        var target = new Window
        {
            Title = $"巡巡演示 · {item.Provider}", Width = 480, Height = 305,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = ColorBrush("#23233C"), FontFamily = FontFamily
        };
        var layout = new StackPanel { Margin = new Thickness(28, 24, 28, 16) };
        layout.Children.Add(Label(item.Provider + "  ·  模拟任务窗口", 13, "#8FF2D0", true));
        var title = Label(card.View.Heading.Text, 26, "#FEF8EC", true);
        title.Margin = new Thickness(0, 14, 0, 6);
        layout.Children.Add(title);
        layout.Children.Add(Label(card.View.Detail.Text, 14, "#CECEE1"));
        var explain = Label("你已从巡巡的提醒切换到这个演示窗口。", 13, "#CECEE1");
        explain.Margin = new Thickness(0, 14, 0, 17);
        layout.Children.Add(explain);
        int stage = demoStage;
        var action = Action(item.Mood == Mood.Done ? "结束演示" : "下一段演示  →", true);
        action.HorizontalAlignment = HorizontalAlignment.Left;
        action.Click += (_, _) =>
        {
            target.Close();
            if (demoStage == stage) DemoTo(stage + 1);
        };
        layout.Children.Add(action);
        target.Content = layout;
        demoWindows[item.Provider] = target;
        target.Closed += (_, _) => demoWindows.Remove(item.Provider);
        target.Show();
        target.Activate();
        Dismiss(alert, advanceDemo: false);
    }

    public IntPtr DemoHandle(string provider) => demoWindows.TryGetValue(provider, out var window)
        ? new WindowInteropHelper(window).Handle : IntPtr.Zero;

    public void PreviewPose(double time, double playTime = 0, PointerPose pointer = PointerPose.None,
        RoamPose performance = default, bool grabbed = false)
    {
        pet.Time = time;
        pet.PlayTime = playTime;
        pet.PointerPose = pointer;
        pet.RoamPose = performance;
        pet.IsBeingDragged = grabbed;
        pet.LookAt = pointer == PointerPose.None ? default : new Vector(56, -22);
        pet.InvalidateVisual();
    }

    private static void AddMenu(ItemsControl menu, string title, System.Action callback)
    {
        var item = new MenuItem { Header = title };
        item.Click += (_, _) => callback();
        menu.Items.Add(item);
    }

    internal static SolidColorBrush ColorBrush(string value) => new((Color)ColorConverter.ConvertFromString(value));

    internal static TextBlock Label(string text, double size, string color, bool bold = false) =>
        new() { Text = text, FontSize = size, Foreground = ColorBrush(color),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };

    internal static Button Action(string title, bool primary)
    {
        return new Button
        {
            Content = title, Foreground = ColorBrush(primary ? "#192C27" : "#E9E4F3"),
            Background = ColorBrush(primary ? "#9AE9CE" : "#39304C"),
            Padding = primary ? new Thickness(12, 6, 12, 6) : new Thickness(8, 4, 8, 4),
            BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent,
            FontSize = 12, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, Template = ButtonTemplate
        };
    }

    private static ControlTemplate ButtonTemplate { get; } = CreateButtonTemplate();

    private static ControlTemplate CreateButtonTemplate()
    {
        var frame = new FrameworkElementFactory(typeof(Border), "Frame");
        frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        frame.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        frame.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        frame.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        frame.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness")
            { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        frame.AppendChild(presenter);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = frame };
        foreach (var (property, opacity) in new[] { (IsMouseOverProperty, 0.86), (Button.IsPressedProperty, 0.7) })
        {
            var trigger = new Trigger { Property = property, Value = true };
            trigger.Setters.Add(new Setter(OpacityProperty, opacity));
            template.Triggers.Add(trigger);
        }
        var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(OpacityProperty, 0.5));
        template.Triggers.Add(disabled);
        var focus = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, ColorBrush("#E4D4FF"), "Frame"));
        template.Triggers.Add(focus);
        return template;
    }
}
