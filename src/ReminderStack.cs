using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace XunXun;

sealed class ReminderView
{
    private readonly Ellipse dot = new() { Width = 7, Height = 7, Margin = new Thickness(0, 0, 7, 0) };

    public Border Frame { get; }
    public TextBlock Category { get; } = PetWindow.Label("", 11, "#DAD1EE", true);
    public TextBlock Heading { get; } = PetWindow.Label("", 17, "#FBF8FF", true);
    public TextBlock Detail { get; } = PetWindow.Label("", 12, "#CCC6DD");
    public TextBlock Countdown { get; } = PetWindow.Label("", 11, "#BAB2CB");
    public StackPanel Actions { get; } = new() { Orientation = Orientation.Horizontal };

    public ReminderView(string accent, Action? dismiss = null, bool wrap = false, bool hasDetail = true)
    {
        var header = new DockPanel();
        if (dismiss is not null)
        {
            var close = PetWindow.Action("×", false);
            close.ToolTip = "收起这条提醒";
            System.Windows.Automation.AutomationProperties.SetName(close, "收起这条提醒");
            close.Margin = new Thickness(8, 0, 0, 0);
            close.Click += (_, _) => dismiss();
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
        }
        Countdown.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(Countdown, Dock.Right);
        header.Children.Add(Countdown);
        DockPanel.SetDock(dot, Dock.Left);
        header.Children.Add(dot);
        Category.VerticalAlignment = VerticalAlignment.Center;
        Category.TextTrimming = TextTrimming.CharacterEllipsis;
        header.Children.Add(Category);

        var body = new StackPanel();
        body.Children.Add(header);
        Heading.Margin = new Thickness(0, 7, 0, 2);
        Heading.TextTrimming = TextTrimming.CharacterEllipsis;
        body.Children.Add(Heading);
        Detail.TextTrimming = TextTrimming.CharacterEllipsis;
        Detail.TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
        Detail.MaxHeight = 91;
        if (hasDetail) body.Children.Add(Detail);
        Actions.Margin = new Thickness(0, 9, 0, 0);
        body.Children.Add(Actions);
        Frame = new Border
        {
            Width = 328, Padding = new Thickness(13, 10, 13, 11), CornerRadius = new CornerRadius(14),
            Background = PetWindow.ColorBrush("#211D32"), BorderBrush = PetWindow.ColorBrush("#4E465F"),
            BorderThickness = new Thickness(1), Child = body
        };
        SetAccent(accent);
    }

    public void SetAccent(string color) => Category.Foreground = dot.Fill = PetWindow.ColorBrush(color);
}

sealed class ReminderPopup(Window window, Size size, TextBlock countdown, Action? expired)
{
    public Window Window { get; } = window;
    public Size Size { get; } = size;
    private long openedAt;
    private int remaining;
    public bool IsClosed { get; set; }

    public void Restart()
    {
        openedAt = Stopwatch.GetTimestamp();
        SetCountdown(PetWindow.NoticeDurationSeconds);
    }

    public void Tick(long now)
    {
        int seconds = PetWindow.NoticeDurationSeconds - (int)Stopwatch.GetElapsedTime(openedAt, now).TotalSeconds;
        if (seconds <= 0)
        {
            expired?.Invoke();
            Close();
        }
        else SetCountdown(seconds);
    }

    private void SetCountdown(int seconds)
    {
        if (remaining == seconds) return;
        remaining = seconds;
        countdown.Text = $"{seconds} 秒";
    }

    public void Close()
    {
        if (!IsClosed) Window.Close();
    }
}

sealed class ReminderStack(PetWindow owner) : IDisposable
{
    internal const int Capacity = 5;
    private const double Inset = 12;
    private const double Gap = 8;
    private readonly List<ReminderPopup> visible = [];
    private Rect display;
    private bool disposed;

    public bool HasSpace => !disposed && visible.Count < Capacity;
    public event Action? SpaceAvailable;

    public ReminderPopup? TryShow(string title, ReminderView view, Action? expired)
    {
        if (!HasSpace) return null;
        if (visible.Count == 0) display = owner.ReminderWorkArea();
        var frame = view.Frame;
        frame.Width = Math.Min(frame.Width, Math.Max(1, display.Width - 2 * Inset));
        TextElement.SetFontFamily(frame, owner.FontFamily);
        TextOptions.SetTextFormattingMode(frame, TextFormattingMode.Display);
        frame.UseLayoutRounding = true;
        view.Countdown.Text = $"{PetWindow.NoticeDurationSeconds} 秒";
        frame.Measure(new Size(frame.Width, double.PositiveInfinity));
        var size = new Size(frame.Width, Math.Ceiling(frame.DesiredSize.Height));
        if (!TryLayout(display, visible.Select(popup => popup.Size).Append(size).ToArray(), out var slots)) return null;

        var window = new Window
        {
            Owner = owner, Title = title, Icon = owner.Icon, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent,
            Width = size.Width, Height = size.Height, ShowInTaskbar = false, ShowActivated = false,
            Topmost = owner.Topmost, FontFamily = owner.FontFamily, UseLayoutRounding = true, Content = frame
        };
        var popup = new ReminderPopup(window, size, view.Countdown, expired);
        window.Closed += (_, _) =>
        {
            popup.IsClosed = true;
            visible.Remove(popup);
            if (disposed) return;
            TryLayout(display, visible.Select(item => item.Size).ToArray(), out var remaining);
            Move(remaining);
            SpaceAvailable?.Invoke();
        };
        visible.Add(popup);
        Move(slots);
        popup.Restart();
        window.Show();
        return popup;
    }

    public void Tick(long now)
    {
        if (visible.Count == 0) return;
        foreach (var popup in visible.ToArray())
            if (popup.Window.IsVisible) popup.Tick(now);
    }

    internal static bool TryLayout(Rect display, IReadOnlyList<Size> sizes, out Rect[] slots)
    {
        slots = new Rect[sizes.Count];
        double top = display.Top + Inset, bottom = display.Bottom - Inset;
        double right = display.Right - Inset, left = display.Left + Inset;
        double y = top, columnWidth = 0;
        for (int i = 0; i < sizes.Count; i++)
        {
            var size = sizes[i];
            if (y > top && y + size.Height > bottom)
            {
                right -= columnWidth + Gap;
                y = top;
                columnWidth = 0;
            }
            if (y + size.Height > bottom || right - size.Width < left) return false;
            slots[i] = new Rect(right - size.Width, y, size.Width, size.Height);
            y += size.Height + Gap;
            columnWidth = Math.Max(columnWidth, size.Width);
        }
        return true;
    }

    private void Move(IReadOnlyList<Rect> slots)
    {
        for (int i = 0; i < visible.Count; i++)
        {
            visible[i].Window.Left = slots[i].Left;
            visible[i].Window.Top = slots[i].Top;
        }
    }

    public void Dispose()
    {
        disposed = true;
        foreach (var popup in visible.ToArray()) popup.Close();
    }
}
