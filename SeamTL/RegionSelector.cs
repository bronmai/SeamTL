using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;
using Shapes = System.Windows.Shapes;

namespace SeamTL;

/// <summary>
/// Full-screen dimmed overlay. Shows a frozen screenshot so the user can drag a rectangle over it.
/// Selection is in screenshot pixel coordinates (null if cancelled).
/// </summary>
public class RegionSelector : Window
{
    private readonly Drawing.Bitmap _shot;
    private readonly Drawing.Rectangle _bounds;
    private readonly Shapes.Path _dim = new() { Fill = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) };
    private readonly Shapes.Rectangle _box = new()
    {
        Stroke = Brushes.DeepSkyBlue,
        StrokeThickness = 2,
        Visibility = Visibility.Collapsed
    };
    private Point _start;
    private bool _dragging;

    public Drawing.Rectangle? Selection { get; private set; }

    public RegionSelector(Drawing.Bitmap screenshot, Drawing.Rectangle bounds)
    {
        _shot = screenshot;
        _bounds = bounds;

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Cursor = Cursors.Cross;
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.Manual;

        double scale = Native.DpiScale();
        Left = bounds.X / scale;
        Top = bounds.Y / scale;
        Width = bounds.Width / scale;
        Height = bounds.Height / scale;

        var canvas = new Canvas();
        canvas.Children.Add(_box);

        var grid = new Grid();
        grid.Children.Add(new Image { Source = ToSource(screenshot), Stretch = Stretch.Fill });
        grid.Children.Add(_dim);
        grid.Children.Add(canvas);
        Content = grid;

        SizeChanged += (_, _) => UpdateDim(null);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Place the window exactly over the virtual screen in physical pixels.
        Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST,
            _bounds.X, _bounds.Y, _bounds.Width, _bounds.Height, Native.SWP_SHOWWINDOW);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        Activate();
        Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Selection = null;
            Close();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _start = e.GetPosition(this);
        _dragging = true;
        _box.Visibility = Visibility.Visible;
        CaptureMouse();
        UpdateSelection(_start);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging) UpdateSelection(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        ReleaseMouseCapture();

        var r = new Rect(_start, e.GetPosition(this));
        double sx = _shot.Width / ActualWidth;
        double sy = _shot.Height / ActualHeight;

        int x = Math.Max(0, (int)(r.X * sx));
        int y = Math.Max(0, (int)(r.Y * sy));
        int w = Math.Min(_shot.Width - x, (int)(r.Width * sx));
        int h = Math.Min(_shot.Height - y, (int)(r.Height * sy));

        // Ignore accidental tiny clicks
        Selection = (w >= 5 && h >= 5) ? new Drawing.Rectangle(x, y, w, h) : null;
        Close();
    }

    private void UpdateSelection(Point current)
    {
        var r = new Rect(_start, current);
        Canvas.SetLeft(_box, r.X);
        Canvas.SetTop(_box, r.Y);
        _box.Width = r.Width;
        _box.Height = r.Height;
        UpdateDim(r);
    }

    private void UpdateDim(Rect? hole)
    {
        var full = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight));
        _dim.Data = hole is Rect h
            ? new CombinedGeometry(GeometryCombineMode.Exclude, full, new RectangleGeometry(h))
            : full;
    }

    private static BitmapSource ToSource(Drawing.Bitmap bmp)
    {
        using var ms = new MemoryStream();
        bmp.Save(ms, Drawing.Imaging.ImageFormat.Bmp);
        ms.Position = 0;
        var img = new BitmapImage();
        img.BeginInit();
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.StreamSource = ms;
        img.EndInit();
        img.Freeze();
        return img;
    }
}
