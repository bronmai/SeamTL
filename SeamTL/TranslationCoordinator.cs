using System.Windows;
using Drawing = System.Drawing;

namespace SeamTL;

/// <summary>Runs the translation workflow start to finish and decides what to do when a step fails.</summary>
public class TranslationCoordinator
{
    private readonly SettingsManager _settings;
    private readonly TextRecognitionComponent _ocr = new();
    private readonly TranslationComponent _translator;
    private bool _busy;

    public TranslationCoordinator(SettingsManager settings)
    {
        _settings = settings;
        _translator = new TranslationComponent(settings);
    }

    /// <summary>Languages the LibreTranslate server offers (null if it can't be reached).</summary>
    public Task<List<KeyValuePair<string, string>>?> GetTargetLanguagesAsync() => _translator.GetLanguagesAsync();

    /// <summary>Select a screen region -> capture -> OCR -> translate -> overlay or popup.</summary>
    public async Task TranslateRegionAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            using var screenshot = CaptureComponent.CaptureVirtualScreen(out var bounds);

            var selector = new RegionSelector(screenshot, bounds);
            selector.ShowDialog();
            if (selector.Selection is not Drawing.Rectangle sel) return; // cancelled

            using var crop = screenshot.Clone(sel, screenshot.PixelFormat);
            var location = new Drawing.Rectangle(bounds.X + sel.X, bounds.Y + sel.Y, sel.Width, sel.Height);

            var s = _settings.Current;
            RecognizedText recognized;
            string languageSpec;
            if (s.OcrLanguage == "auto")
            {
                // Try several writing systems at once and keep whichever reads the text most confidently
                var available = await TessdataManager.EnsureAvailableAsync(TextRecognitionComponent.AutoCandidates);
                if (available.Count == 0)
                    throw new InvalidOperationException("Could not download any OCR language data for auto-detect. Check your internet connection.");
                languageSpec = "auto (" + string.Join(", ", available) + ")";
                recognized = await Task.Run(() => _ocr.RecognizeAuto(crop, available));
            }
            else
            {
                var ocrLanguages = new List<string> { s.OcrLanguage };
                if (s.AlsoEnglish && s.OcrLanguage != "eng") ocrLanguages.Add("eng");
                await TessdataManager.EnsureAsync(ocrLanguages);
                languageSpec = string.Join("+", ocrLanguages);
                // OCR is CPU-heavy, so keep it off the UI thread
                recognized = await Task.Run(() => _ocr.Recognize(crop, languageSpec));
            }
            if (recognized.Blocks.Count == 0)
            {
                ShowError("No text was found in the selected area.\n\nOCR language used: " + languageSpec +
                          "\nThe image the OCR engine saw is saved in:\n%LocalAppData%\\SeamTL\\debug");
                return;
            }

            var result = await _translator.TranslateManyAsync(
                recognized.Blocks.Select(b => b.Text).ToList(), "auto", s.TargetLanguage);
            if (!result.Success)
            {
                ShowError(result.Error ?? "Translation failed.");
                return;
            }

            if (s.DisplayMode == "popup")
                new ResultPopup(result.Text, location).Show();
            else
                new ResultOverlay(crop, location, recognized.Blocks, result.Texts, Languages.IsRtl(s.TargetLanguage)).Show();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Read the clipboard -> translate -> popup near the mouse cursor (there is no original text to overlay).</summary>
    public async Task TranslateClipboardAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            string text = ReadClipboardText();
            if (string.IsNullOrWhiteSpace(text))
            {
                ShowError("The clipboard does not contain any text.");
                return;
            }

            var result = await _translator.TranslateAsync(text, "auto", _settings.Current.TargetLanguage);
            if (!result.Success)
            {
                ShowError(result.Error ?? "Translation failed.");
                return;
            }

            Native.GetCursorPos(out var p);
            new ResultPopup(result.Text, new Drawing.Rectangle(p.X, p.Y, 1, 1)).Show();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    private static string ReadClipboardText()
    {
        // The clipboard can be briefly locked by other programs, so retry a few times.
        for (int i = 0; i < 5; i++)
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
            catch (System.Runtime.InteropServices.COMException) { Thread.Sleep(50); }
        }
        return "";
    }

    private static void ShowError(string message) =>
        MessageBox.Show(message, "SeamTL", MessageBoxButton.OK, MessageBoxImage.Warning);
}
