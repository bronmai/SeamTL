using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Drawing = System.Drawing;

namespace SeamTL;

/// <summary>Small borderless window showing the translated text near the original region.</summary>
public class ResultPopup : Window
{
    private bool _closed;
    private readonly DateTime _shownAt = DateTime.Now;

    public ResultPopup(string text, Drawing.Rectangle location)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;

        double scale = Native.DpiScale();
        Left = location.Left / scale;
        Top = location.Bottom / scale + 8;

        Content = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(32, 32, 32)),
            BorderBrush = Brushes.Gray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8, 12, 8),
            Child = new TextBlock
            {
                Text = text,
                Foreground = Brushes.White,
                FontSize = 16,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 480
            }
        };

        Loaded += (_, _) =>
        {
            // Keep the popup on screen (primary monitor work area)
            var wa = SystemParameters.WorkArea;
            if (Left + ActualWidth > wa.Right) Left = wa.Right - ActualWidth;
            if (Left < wa.Left) Left = wa.Left;
            if (Top + ActualHeight > wa.Bottom) Top = Math.Max(wa.Top, location.Top / scale - ActualHeight - 8);
            Activate();
        };

        MouseDown += (_, _) => SafeClose();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) SafeClose(); };
        Deactivated += (_, _) => { if ((DateTime.Now - _shownAt).TotalMilliseconds > 800) SafeClose(); };
    }

    private void SafeClose()
    {
        if (_closed) return;
        _closed = true;
        Close();
    }
}
