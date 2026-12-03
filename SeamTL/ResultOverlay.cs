using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;

namespace SeamTL;

/// <summary>
/// Transparent window placed exactly over the selected region. Each recognized paragraph is covered
/// by a box that matches the original background colour and contains the translated text, with the
/// font shrunk until the translation fits.
/// </summary>
public class ResultOverlay : Window
{
    private static readonly FontFamily Font = new("Segoe UI");
    private bool _closed;
    private readonly DateTime _shownAt = DateTime.Now;

    public ResultOverlay(Drawing.Bitmap original, Drawing.Rectangle location,
        IReadOnlyList<TextBlockInfo> blocks, IReadOnlyList<string> translations, bool rightToLeft)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;

        double scale = Native.DpiScale();
        Left = location.X / scale;
        Top = location.Y / scale;
        Width = location.Width / scale;
        Height = location.Height / scale;

        var flow = rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var bounds = new Drawing.Rectangle(0, 0, original.Width, original.Height);
        var canvas = new Canvas();

        for (int i = 0; i < blocks.Count && i < translations.Count; i++)
        {
            string text = translations[i];
            if (string.IsNullOrWhiteSpace(text)) continue;

            // Slightly enlarge the box so it fully covers the original glyphs
            var box = Drawing.Rectangle.Inflate(blocks[i].Box, 3, 3);
            box.Intersect(bounds);
            if (box.Width < 4 || box.Height < 4) continue;

            double x = box.X / scale, y = box.Y / scale;
            double w = box.Width / scale, h = box.Height / scale;

            var (bgBrush, bg) = BuildBackground(original, box);
            bool darkText = Luminance(bg) > 140;
            Color fg = darkText ? Color.FromRgb(20, 20, 20) : Colors.White;
            Color halo = darkText ? Colors.White : Colors.Black;

            double lineHeight = h / Math.Max(1, blocks[i].LineCount);
            double size = FitFontSize(text, w - 4, h - 2, Math.Max(9, lineHeight * 0.8), flow, scale);

            var border = new Border
            {
                Width = w,
                Height = h,
                Background = bgBrush,
                ClipToBounds = true,
                Padding = new Thickness(2, 1, 2, 1),
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = Font,
                    FontSize = size,
                    Foreground = new SolidColorBrush(fg),
                    TextWrapping = TextWrapping.Wrap,
                    FlowDirection = flow,
                    Effect = new DropShadowEffect { Color = halo, BlurRadius = 3, ShadowDepth = 0, Opacity = 0.7 },
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Canvas.SetLeft(border, x);
            Canvas.SetTop(border, y);
            canvas.Children.Add(border);
        }

        Content = canvas;

        Loaded += (_, _) => Activate();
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

    /// <summary>Largest font size (down to 7) whose wrapped text still fits in w x h.</summary>
    private static double FitFontSize(string text, double w, double h, double start, FlowDirection flow, double pixelsPerDip)
    {
        var typeface = new Typeface(Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        for (double size = Math.Min(start, 48); size >= 7; size -= 0.5)
        {
            var ft = new FormattedText(text, CultureInfo.CurrentUICulture, flow, typeface, size, Brushes.Black, pixelsPerDip)
            {
                MaxTextWidth = Math.Max(1, w)
            };
            if (ft.Height <= h) return size;
        }
        return 7;
    }

    /// <summary>
    /// Fill for a text box. Flat backgrounds get a solid colour. For gradients and photos the fill is
    /// interpolated from the pixels just outside the box on all four sides, so it blends in without
    /// containing any of the original text.
    /// </summary>
    private static (Brush Brush, Color Average) BuildBackground(Drawing.Bitmap bmp, Drawing.Rectangle box)
    {
        Color dominant = DominantColor(bmp, box);
        int cols = Math.Clamp(box.Width / 4, 2, 64);
        int rows = Math.Clamp(box.Height / 4, 2, 48);

        var top = new (double R, double G, double B)[cols];
        var bottom = new (double R, double G, double B)[cols];
        var left = new (double R, double G, double B)[rows];
        var right = new (double R, double G, double B)[rows];

        for (int gx = 0; gx < cols; gx++)
        {
            int x0 = box.Left + gx * box.Width / cols;
            int x1 = Math.Max(x0, box.Left + (gx + 1) * box.Width / cols - 1);
            top[gx] = RingAverage(bmp, x0, x1, box.Top - 2, box.Top - 1);
            bottom[gx] = RingAverage(bmp, x0, x1, box.Bottom, box.Bottom + 1);
        }
        for (int gy = 0; gy < rows; gy++)
        {
            int y0 = box.Top + gy * box.Height / rows;
            int y1 = Math.Max(y0, box.Top + (gy + 1) * box.Height / rows - 1);
            left[gy] = RingAverage(bmp, box.Left - 2, box.Left - 1, y0, y1);
            right[gy] = RingAverage(bmp, box.Right, box.Right + 1, y0, y1);
        }

        // If the surroundings are close to the dominant colour, the background is flat: use a solid fill.
        double deviation = 0;
        int count = 0;
        foreach (var c in top.Concat(bottom).Concat(left).Concat(right))
        {
            deviation += (Math.Abs(c.R - dominant.R) + Math.Abs(c.G - dominant.G) + Math.Abs(c.B - dominant.B)) / 3;
            count++;
        }
        if (deviation / count < 20) return (new SolidColorBrush(dominant), dominant);

        // Otherwise blend the four edges: near the left/right edges trust the horizontal blend,
        // near the top/bottom edges trust the vertical blend.
        int stride = cols * 3;
        var pixels = new byte[rows * stride];
        double sr = 0, sg = 0, sb = 0;

        for (int gy = 0; gy < rows; gy++)
        {
            double v = (gy + 0.5) / rows;
            double dv = Math.Min(v, 1 - v);
            for (int gx = 0; gx < cols; gx++)
            {
                double u = (gx + 0.5) / cols;
                double dh = Math.Min(u, 1 - u);
                double wh = dv / (dh + dv + 1e-6);
                double wv = 1 - wh;

                var l = left[gy]; var r = right[gy]; var t = top[gx]; var b = bottom[gx];
                double R = wh * (l.R * (1 - u) + r.R * u) + wv * (t.R * (1 - v) + b.R * v);
                double G = wh * (l.G * (1 - u) + r.G * u) + wv * (t.G * (1 - v) + b.G * v);
                double B = wh * (l.B * (1 - u) + r.B * u) + wv * (t.B * (1 - v) + b.B * v);

                int o = gy * stride + gx * 3;
                pixels[o] = (byte)B; pixels[o + 1] = (byte)G; pixels[o + 2] = (byte)R;
                sr += R; sg += G; sb += B;
            }
        }

        var source = BitmapSource.Create(cols, rows, 96, 96, PixelFormats.Bgr24, null, pixels, stride);
        source.Freeze();
        var brush = new ImageBrush(source) { Stretch = Stretch.Fill };
        brush.Freeze();

        int n = cols * rows;
        return (brush, Color.FromRgb((byte)(sr / n), (byte)(sg / n), (byte)(sb / n)));
    }

    /// <summary>Average colour of a small pixel range (coordinates are clamped to the image).</summary>
    private static (double R, double G, double B) RingAverage(Drawing.Bitmap bmp, int x0, int x1, int y0, int y1)
    {
        double r = 0, g = 0, b = 0;
        int n = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var c = bmp.GetPixel(Math.Clamp(x, 0, bmp.Width - 1), Math.Clamp(y, 0, bmp.Height - 1));
                r += c.R; g += c.G; b += c.B; n++;
            }
        return n == 0 ? (255, 255, 255) : (r / n, g / n, b / n);
    }

    private static double Luminance(Color c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;

    /// <summary>Most common colour inside the box (almost always the background behind the text).</summary>
    private static Color DominantColor(Drawing.Bitmap bmp, Drawing.Rectangle r)
    {
        r.Intersect(new Drawing.Rectangle(0, 0, bmp.Width, bmp.Height));
        if (r.Width <= 0 || r.Height <= 0) return Colors.White;

        int step = Math.Max(1, (int)Math.Sqrt((double)r.Width * r.Height / 3000));
        var buckets = new Dictionary<int, Bucket>();

        for (int y = r.Top; y < r.Bottom; y += step)
            for (int x = r.Left; x < r.Right; x += step)
            {
                var c = bmp.GetPixel(x, y);
                int key = ((c.R >> 4) << 8) | ((c.G >> 4) << 4) | (c.B >> 4);
                if (!buckets.TryGetValue(key, out var b)) buckets[key] = b = new Bucket();
                b.Count++; b.R += c.R; b.G += c.G; b.B += c.B;
            }

        var best = buckets.Values.OrderByDescending(b => b.Count).First();
        return Color.FromRgb((byte)(best.R / best.Count), (byte)(best.G / best.Count), (byte)(best.B / best.Count));
    }

    private class Bucket { public int Count; public long R, G, B; }
}
