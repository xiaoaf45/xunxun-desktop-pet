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
    public Button CloseButton { get; } = PetWindow.Action("关闭", false);

    public ReminderView(string accent, Action dismiss, bool wrap = false, bool hasDetail = true)
    {
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        CloseButton.ToolTip = "收起这条提醒";
        System.Windows.Automation.AutomationProperties.SetName(CloseButton, "关闭这条提醒");
        CloseButton.Margin = new Thickness(8, 0, 0, 0);
        CloseButton.MinWidth = 52;
        CloseButton.MinHeight = 28;
        CloseButton.Click += (_, _) => dismiss();
        Grid.SetColumn(CloseButton, 3);
        header.Children.Add(CloseButton);
        Countdown.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(Countdown, 2);
        header.Children.Add(Countdown);
        header.Children.Add(dot);
        Grid.SetColumn(Category, 1);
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
    private long? openedAt;
    private int remaining;
    public bool IsClosed { get; set; }

    public void Restart()
    {
        if (openedAt.HasValue) StartCountdown();
    }

    public void StartCountdown()
    {
        openedAt = Stopwatch.GetTimestamp();
        SetCountdown(PetWindow.NoticeDurationSeconds);
    }

    public void Tick(long now)
    {
        if (IsClosed || openedAt is not { } start || now < start) return;
        int seconds = PetWindow.NoticeDurationSeconds - (int)Stopwatch.GetElapsedTime(start, now).TotalSeconds;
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
    private Rect petBounds;
    private bool disposed;

    public bool HasSpace => !disposed && visible.Count < Capacity;
    public bool HasVisible => visible.Count > 0;
    public event Action? SpaceAvailable;

    public ReminderPopup? TryShow(string title, ReminderView view, Action? expired)
    {
        if (!HasSpace) return null;
        var (area, pet) = Placement();
        var frame = view.Frame;
        frame.Width = Math.Min(frame.Width, Math.Max(1, area.Width - 2 * Inset));
        TextElement.SetFontFamily(frame, owner.FontFamily);
        TextOptions.SetTextFormattingMode(frame, TextFormattingMode.Display);
        frame.UseLayoutRounding = true;
        view.Countdown.Text = $"{PetWindow.NoticeDurationSeconds} 秒";
        frame.Measure(new Size(frame.Width, double.PositiveInfinity));
        var size = new Size(frame.Width, Math.Ceiling(frame.DesiredSize.Height));
        if (!TryLayout(area, pet, visible.Select(popup => popup.Size).Append(size).ToArray(), out var slots)) return null;

        var window = new Window
        {
            Owner = owner, Title = title, Icon = owner.Icon, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent,
            Width = size.Width, Height = size.Height, ShowInTaskbar = false, ShowActivated = false,
            Topmost = owner.Topmost, FontFamily = owner.FontFamily, UseLayoutRounding = true, Content = frame
        };
        var popup = new ReminderPopup(window, size, view.Countdown, expired);
        void OnRendered(object? sender, EventArgs args)
        {
            window.ContentRendered -= OnRendered;
            popup.StartCountdown();
        }
        window.ContentRendered += OnRendered;
        window.Closed += (_, _) =>
        {
            popup.IsClosed = true;
            visible.Remove(popup);
            if (disposed) return;
            FollowOwner(force: true);
            SpaceAvailable?.Invoke();
        };
        visible.Add(popup);
        (display, petBounds) = (area, pet);
        Move(slots);
        window.Show();
        return popup;
    }

    public void Tick(long now)
    {
        if (visible.Count == 0) return;
        foreach (var popup in visible.ToArray())
            if (popup.Window.IsVisible) popup.Tick(now);
        FollowOwner();
    }

    private (Rect Area, Rect Pet) Placement() =>
        visible.Any(popup => popup.Window.IsMouseOver) ? (display, petBounds)
            : (owner.ReminderWorkArea(), owner.ReminderPetBounds());

    private void FollowOwner(bool force = false)
    {
        if (visible.Count == 0) return;
        var (area, pet) = Placement();
        if (!force && area == display && pet == petBounds) return;
        if (!TryLayout(area, pet, visible.Select(popup => popup.Size).ToArray(), out var slots)) return;
        (display, petBounds) = (area, pet);
        Move(slots);
    }

    internal static bool TryLayout(Rect display, Rect pet, IReadOnlyList<Size> sizes, out Rect[] slots)
    {
        slots = new Rect[sizes.Count];
        if (sizes.Count == 0) return true;
        double availableHeight = display.Height - 2 * Inset;
        double x = 0, y = 0, columnWidth = 0, height = 0;
        for (int i = 0; i < sizes.Count; i++)
        {
            var size = sizes[i];
            if (size.Height > availableHeight) return false;
            if (y > 0 && y + size.Height > availableHeight)
            {
                x += columnWidth + Gap;
                y = 0;
                columnWidth = 0;
            }
            slots[i] = new Rect(new Point(x, y), size);
            height = Math.Max(height, slots[i].Bottom);
            y += size.Height + Gap;
            columnWidth = Math.Max(columnWidth, size.Width);
        }
        double width = x + columnWidth;
        if (width > display.Width - 2 * Inset) return false;

        double left = display.Left + Inset, right = display.Right - Inset - width;
        double top = display.Top + Inset, bottom = display.Bottom - Inset - height;
        double cx = pet.Left + pet.Width / 2, cy = pet.Top + pet.Height / 2;
        bool toLeft = pet.Right + Gap > right && cx > display.Left + display.Width / 2;
        double side = toLeft ? pet.Left - Gap - width : pet.Right + Gap;
        double down = cy - sizes[0].Height / 2;
        double up = cy + sizes[0].Height / 2 - height;
        bool growUp = Math.Abs(Math.Clamp(up, top, bottom) - up) < Math.Abs(Math.Clamp(down, top, bottom) - down);
        double groupX = Math.Clamp(side, left, right);
        double groupY = Math.Clamp(growUp ? up : down, top, bottom);
        if (side < left || side > right)
        {
            // Tall narrow displays may have room above or below the pet instead.
            if (pet.Top - Gap - height >= top || pet.Bottom + Gap <= bottom)
            {
                growUp = pet.Top - Gap - height >= top;
                groupY = growUp ? pet.Top - Gap - height : pet.Bottom + Gap;
                groupX = Math.Clamp(cx - width / 2, left, right);
            }
        }
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            slots[i] = new Rect(new Point(groupX + (toLeft ? width - slot.Right : slot.Left),
                groupY + (growUp ? height - slot.Bottom : slot.Top)), slot.Size);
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
