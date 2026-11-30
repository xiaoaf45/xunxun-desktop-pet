using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace XunXun;

static class PetTheme
{
    private static readonly object PanelMarker = new();

    public static Window CreateWindow(Window owner, string title, string heading, string? description,
        FrameworkElement body, Button primary, Button? secondary = null, double width = 466, string accent = "#C5B6FF")
    {
        var area = WorkArea(owner);
        var parent = owner.Owner ?? owner;
        var dialog = new Window
        {
            Owner = parent, Title = title, Icon = owner.Icon, Tag = PanelMarker,
            Width = Math.Min(width, area.Width - 24), MaxHeight = area.Height - 24,
            SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = area.Left + 12, Top = area.Top + 12, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent,
            ShowInTaskbar = false, Topmost = owner.Topmost, FontFamily = owner.FontFamily, UseLayoutRounding = true
        };
        TextOptions.SetTextFormattingMode(dialog, TextFormattingMode.Display);
        var textBox = new Style(typeof(TextBox));
        textBox.Setters.Add(new Setter(Control.BackgroundProperty, PetWindow.ColorBrush("#171424")));
        textBox.Setters.Add(new Setter(Control.ForegroundProperty, PetWindow.ColorBrush("#F4F1FD")));
        textBox.Setters.Add(new Setter(Control.BorderBrushProperty, PetWindow.ColorBrush("#605570")));
        textBox.Setters.Add(new Setter(TextBox.CaretBrushProperty, PetWindow.ColorBrush("#F4F1FD")));
        dialog.Resources.Add(typeof(TextBox), textBox);

        var header = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(19, 16, 19, 14) };
        var close = PetWindow.Action("×", false);
        close.VerticalAlignment = VerticalAlignment.Top;
        close.ToolTip = "关闭窗口";
        AutomationProperties.SetName(close, "关闭窗口");
        close.Click += (_, _) => dialog.Close();
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var icon = new Border
        {
            Background = PetWindow.ColorBrush("#342C4B"), BorderBrush = PetWindow.ColorBrush(accent),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            Width = 43, Height = 43, Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new Image { Source = owner.Icon, Width = 29, Height = 29 }
        };
        DockPanel.SetDock(icon, Dock.Left);
        header.Children.Add(icon);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        var headingText = PetWindow.Label(heading, 20, "#FBF8FF", true);
        headingText.TextWrapping = TextWrapping.Wrap;
        titles.Children.Add(headingText);
        if (description is not null)
        {
            var descriptionText = PetWindow.Label(description, 12, "#CCC6DD");
            descriptionText.TextWrapping = TextWrapping.Wrap;
            descriptionText.Margin = new Thickness(0, 3, 0, 0);
            titles.Children.Add(descriptionText);
        }
        header.Children.Add(titles);
        header.MouseLeftButtonDown += (_, args) => { if (args.LeftButton == MouseButtonState.Pressed) dialog.DragMove(); };

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        if (secondary is not null)
        {
            secondary.Margin = new Thickness(0, 0, 8, 0);
            secondary.Padding = new Thickness(13, 7, 13, 7);
            actions.Children.Add(secondary);
        }
        primary.Padding = new Thickness(15, 7, 15, 7);
        actions.Children.Add(primary);
        var footer = new Border
        {
            Child = actions, Padding = new Thickness(19, 10, 19, 12),
            BorderBrush = PetWindow.ColorBrush("#403850"), BorderThickness = new Thickness(0, 1, 0, 0)
        };

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition());
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(header);
        var scroll = new ScrollViewer
        {
            Content = body, Margin = new Thickness(19, 0, 19, 13),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Grid.SetRow(scroll, 1);
        layout.Children.Add(scroll);
        Grid.SetRow(footer, 2);
        layout.Children.Add(footer);
        dialog.Content = new Border
        {
            Child = layout, CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1),
            BorderBrush = PetWindow.ColorBrush("#51465F"), Background = PetWindow.ColorBrush("#211D32")
        };
        dialog.KeyDown += (_, args) =>
        {
            if (args.Key != Key.Escape) return;
            args.Handled = true;
            dialog.Close();
        };
        dialog.Loaded += (_, _) => Position(dialog, area);
        return dialog;
    }

    public static Border Tile(UIElement child) => new()
    {
        Child = child, Background = PetWindow.ColorBrush("#2C253F"), BorderBrush = PetWindow.ColorBrush("#413752"),
        CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1),
        Padding = new Thickness(11, 9, 11, 9), Margin = new Thickness(0, 0, 0, 7)
    };

    private static Rect WorkArea(Window owner)
    {
        if (owner is PetWindow pet) return pet.ReminderWorkArea();
        if (PresentationSource.FromVisual(owner) is null) return SystemParameters.WorkArea;
        var center = owner.PointToScreen(new Point(owner.ActualWidth / 2, owner.ActualHeight / 2));
        var work = Forms.Screen.FromPoint(new System.Drawing.Point((int)center.X, (int)center.Y)).WorkingArea;
        var origin = new Vector(owner.Left, owner.Top);
        return new Rect(owner.PointFromScreen(new Point(work.Left, work.Top)) + origin,
            owner.PointFromScreen(new Point(work.Right, work.Bottom)) + origin);
    }

    private static void Position(Window dialog, Rect area)
    {
        var occupied = Application.Current.Windows.OfType<Window>().Where(window => window != dialog
            && window.IsVisible && window.Tag == PanelMarker)
            .Select(window => new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight));
        var point = PanelPosition(area, dialog.RenderSize, occupied);
        dialog.Left = point.X;
        dialog.Top = point.Y;
    }

    internal static Point PanelPosition(Rect area, Size size, IEnumerable<Rect> windows)
    {
        const double gap = 12;
        var neighbors = windows.Where(area.IntersectsWith).ToArray();
        var x = area.Left + Math.Max(gap, (area.Width - size.Width - 540) / 2);
        var y = area.Top + Math.Max(gap, (area.Height - size.Height) / 2);
        double right = Math.Max(area.Left + gap, area.Right - size.Width - gap);
        double bottom = Math.Max(area.Top + gap, area.Bottom - size.Height - gap);
        var xs = neighbors.SelectMany(window => new[] { window.Right + gap, window.Left - gap - size.Width })
            .Concat([x, area.Left + gap, right]);
        var ys = neighbors.SelectMany(window => new[] { window.Bottom + gap, window.Top - gap - size.Height })
            .Concat([y, area.Top + gap, bottom]);
        var positions = from left in xs where left >= area.Left + gap && left <= right
            from top in ys where top >= area.Top + gap && top <= bottom
            let bounds = new Rect(new Point(left, top), size)
            where neighbors.All(window => !bounds.IntersectsWith(window))
            orderby Math.Abs(left - x) + Math.Abs(top - y) * 1.3
            select new Point(left, top);
        return positions.FirstOrDefault(new Point(
            Math.Clamp(x + neighbors.Length * 26, area.Left + gap, right),
            Math.Clamp(y + neighbors.Length * 26, area.Top + gap, bottom)));
    }
}
