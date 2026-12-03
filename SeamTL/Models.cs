using System.Runtime.InteropServices;
using System.Windows;
using Drawing = System.Drawing;

namespace SeamTL;

/// <summary>One paragraph of recognized text and where it sits inside the captured image (original pixel coordinates).</summary>
public record TextBlockInfo(string Text, Drawing.Rectangle Box, float Confidence, int LineCount);

/// <summary>Everything the OCR engine found in an image.</summary>
public record RecognizedText(IReadOnlyList<TextBlockInfo> Blocks);

/// <summary>Result of a translation attempt. Failures are reported here, not thrown.</summary>
public record TranslationResult(bool Success, IReadOnlyList<string> Texts, string? DetectedLanguage, string? Error)
{
    public string Text => string.Join("\n", Texts);
}

/// <summary>User preferences, saved as JSON in %LocalAppData%\SeamTL\settings.json</summary>
public class Settings
{
    public string TargetLanguage { get; set; } = "en";
    public string ServiceUrl { get; set; } = "http://localhost:5000";
    public string RegionHotkey { get; set; } = "Ctrl+Alt+T";
    public string ClipboardHotkey { get; set; } = "Ctrl+Alt+C";

    /// <summary>"overlay" (default) draws the translation over the original text; "popup" shows a small window.</summary>
    public string DisplayMode { get; set; } = "overlay";

    /// <summary>"auto" to detect the writing system, or a Tesseract code such as "eng", "jpn", "chi_sim".</summary>
    public string OcrLanguage { get; set; } = "auto";

    /// <summary>Also load English alongside the chosen OCR language (helps with mixed text).</summary>
    public bool AlsoEnglish { get; set; } = true;

    /// <summary>Start hidden in the system tray instead of showing the window.</summary>
    public bool StartMinimized { get; set; } = false;
}

/// <summary>Small set of Win32 calls used by the app.</summary>
internal static class Native
{
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public const uint SWP_SHOWWINDOW = 0x0040;

    // Virtual-screen metrics (cover all monitors), in physical pixels
    public const int SM_XVIRTUALSCREEN = 76, SM_YVIRTUALSCREEN = 77, SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79;

    /// <summary>Physical pixels per WPF device-independent unit on the primary monitor.</summary>
    public static double DpiScale() => GetSystemMetrics(0) / SystemParameters.PrimaryScreenWidth;
}
