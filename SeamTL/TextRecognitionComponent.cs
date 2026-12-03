using Tesseract;
using Drawing = System.Drawing;
using Imaging = System.Drawing.Imaging;
using Drawing2D = System.Drawing.Drawing2D;

namespace SeamTL;

/// <summary>
/// Reads text from an image with Tesseract. Returns one block per paragraph, with its position
/// (needed for overlay mode). Supports a fixed language or "auto", which tries several writing
/// systems in parallel and keeps whichever reads the text most confidently.
/// </summary>
public class TextRecognitionComponent : IDisposable
{
    /// <summary>
    /// Models tried in Auto mode. "script/Latin" reads every Latin-alphabet language (English, Spanish,
    /// French, German...). Add more codes here (e.g. "chi_tra", "ell", "heb", "hin", "tha") to cover more
    /// writing systems; each one adds a little processing time.
    /// </summary>
    public static readonly string[] AutoCandidates = { "script/Latin", "jpn", "chi_sim", "kor", "rus", "ara" };

    private readonly Dictionary<string, TesseractEngine> _engines = new();

    private record OcrRun(List<TextBlockInfo> Blocks, double Score);

    /// <param name="languages">Tesseract codes joined with '+', e.g. "jpn+eng".</param>
    public RecognizedText Recognize(Drawing.Bitmap image, string languages)
    {
        var (png, factor) = PreparePng(image);
        var run = RunOcr(GetEngine(languages), png, factor);
        if (run.Blocks.Count == 0) SaveDebug(image, png);
        return new RecognizedText(run.Blocks);
    }

    /// <summary>Runs every candidate model at the same time and returns the most confident result.</summary>
    public RecognizedText RecognizeAuto(Drawing.Bitmap image, IReadOnlyList<string> candidates)
    {
        var (png, factor) = PreparePng(image);

        // Create the engines one by one (initialisation), then recognise in parallel
        var engines = candidates.Select(GetEngine).ToList();
        var runs = Task.WhenAll(engines.Select(e => Task.Run(() => RunOcr(e, png, factor)))).GetAwaiter().GetResult();

        var best = runs.OrderByDescending(r => r.Score).First();
        if (best.Blocks.Count == 0) SaveDebug(image, png);
        return new RecognizedText(best.Blocks);
    }

    private static OcrRun RunOcr(TesseractEngine engine, byte[] png, int factor)
    {
        using var pix = Pix.LoadFromMemory(png);
        using var page = engine.Process(pix, PageSegMode.Auto);

        var blocks = new List<TextBlockInfo>();
        if (string.IsNullOrWhiteSpace(page.GetText())) return new OcrRun(blocks, 0);

        using var iter = page.GetIterator();
        iter.Begin();
        do
        {
            if (!iter.TryGetBoundingBox(PageIteratorLevel.Para, out var r)) continue;

            string raw = iter.GetText(PageIteratorLevel.Para)?.Trim() ?? "";
            float confidence = iter.GetConfidence(PageIteratorLevel.Para);

            // Drop empty results and low-confidence noise (icons, borders, textures...)
            if (raw.Length == 0 || (confidence > 0 && confidence < 25) || !raw.Any(char.IsLetterOrDigit)) continue;

            int lines = Math.Max(1, raw.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
            string text = string.Join(" ", raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

            // Convert back to the coordinates of the original (non-upscaled) capture
            var box = new Drawing.Rectangle(r.X1 / factor, r.Y1 / factor, r.Width / factor, r.Height / factor);
            blocks.Add(new TextBlockInfo(text, box, confidence, lines));
        }
        while (iter.Next(PageIteratorLevel.Para));

        // Score used to compare models: confidence matters most, amount of text breaks ties.
        // A model for the wrong writing system tends to produce low-confidence junk.
        double conf = page.GetMeanConfidence(); // 0..1
        int letters = blocks.Sum(b => b.Text.Count(char.IsLetterOrDigit));
        return new OcrRun(blocks, conf * conf * Math.Log(1 + letters));
    }

    private TesseractEngine GetEngine(string languages)
    {
        if (!_engines.TryGetValue(languages, out var engine))
        {
            engine = new TesseractEngine(TessdataManager.Folder, languages, EngineMode.LstmOnly);
            _engines[languages] = engine;
        }
        return engine;
    }

    private static (byte[] Png, int Factor) PreparePng(Drawing.Bitmap image)
    {
        int factor = ChooseScale(image);
        using var prepared = Prepare(image, factor);
        using var ms = new MemoryStream();
        prepared.Save(ms, Imaging.ImageFormat.Png);
        return (ms.ToArray(), factor);
    }

    /// <summary>Saves the last capture and the image Tesseract received, to help diagnose "no text found".</summary>
    private static void SaveDebug(Drawing.Bitmap original, byte[] preparedPng)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SeamTL", "debug");
            Directory.CreateDirectory(dir);
            original.Save(Path.Combine(dir, "last_capture.png"), Imaging.ImageFormat.Png);
            File.WriteAllBytes(Path.Combine(dir, "last_prepared.png"), preparedPng);
        }
        catch { }
    }

    // Screen text is low resolution (~96 DPI) while Tesseract works best around 300 DPI,
    // so small selections get enlarged before recognition.
    private static int ChooseScale(Drawing.Bitmap src)
    {
        int factor = src.Height < 150 ? 3 : src.Height < 400 ? 2 : 1;
        while (factor > 1 && (long)src.Width * factor * src.Height * factor > 25_000_000) factor--;
        return factor;
    }

    /// <summary>Grayscale + enlarge, and invert light-on-dark text (Tesseract prefers dark text on light).</summary>
    private static Drawing.Bitmap Prepare(Drawing.Bitmap src, int factor)
    {
        bool invert = AverageLuminance(src) < 110;
        float m = invert ? -1f : 1f;
        float o = invert ? 1f : 0f;

        var matrix = new Imaging.ColorMatrix(new[]
        {
            new[] { 0.299f * m, 0.299f * m, 0.299f * m, 0f, 0f },
            new[] { 0.587f * m, 0.587f * m, 0.587f * m, 0f, 0f },
            new[] { 0.114f * m, 0.114f * m, 0.114f * m, 0f, 0f },
            new[] { 0f, 0f, 0f, 1f, 0f },
            new[] { o, o, o, 0f, 1f },
        });

        var dst = new Drawing.Bitmap(src.Width * factor, src.Height * factor, Imaging.PixelFormat.Format32bppArgb);
        using var g = Drawing.Graphics.FromImage(dst);
        g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighQuality;
        using var attrs = new Imaging.ImageAttributes();
        attrs.SetColorMatrix(matrix);
        g.DrawImage(src, new Drawing.Rectangle(0, 0, dst.Width, dst.Height),
            0, 0, src.Width, src.Height, Drawing.GraphicsUnit.Pixel, attrs);
        return dst;
    }

    private static double AverageLuminance(Drawing.Bitmap src)
    {
        using var small = new Drawing.Bitmap(8, 8);
        using (var g = Drawing.Graphics.FromImage(small))
        {
            g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBilinear;
            g.DrawImage(src, 0, 0, 8, 8);
        }

        double sum = 0;
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                var c = small.GetPixel(x, y);
                sum += 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
            }
        return sum / 64;
    }

    public void Dispose()
    {
        foreach (var engine in _engines.Values) engine.Dispose();
        _engines.Clear();
    }
}
