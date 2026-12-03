using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SeamTL;

public partial class MainWindow : Window
{
    private readonly SettingsManager _settings = new();
    private readonly TranslationCoordinator _coordinator;
    private readonly HotkeyManager _hotkeys;
    private bool _loading = true;
    private string _lastUrl;
    private System.Windows.Forms.NotifyIcon? _tray;
    private bool _trayHintShown;

    public MainWindow()
    {
        InitializeComponent();

        _coordinator = new TranslationCoordinator(_settings);
        _hotkeys = new HotkeyManager(this);

        var s = _settings.Current;
        _lastUrl = s.ServiceUrl;

        // Target languages start with a basic list and are replaced by the server's full list once loaded
        LanguageBox.DisplayMemberPath = "Key";
        LanguageBox.SelectedValuePath = "Value";
        LanguageBox.ItemsSource = Languages.FallbackTargets;
        LanguageBox.SelectedValue = s.TargetLanguage;

        OcrBox.DisplayMemberPath = "Key";
        OcrBox.SelectedValuePath = "Value";
        OcrBox.ItemsSource = new[] { new KeyValuePair<string, string>("Auto-detect", "auto") }.Concat(Languages.Ocr).ToList();
        OcrBox.SelectedValue = s.OcrLanguage;

        AlsoEnglishBox.IsChecked = s.AlsoEnglish;
        StartMinimizedBox.IsChecked = s.StartMinimized;
        AlsoEnglishBox.IsEnabled = s.OcrLanguage != "auto";

        // Start hidden in the tray: keep the window invisible until Loaded hides it
        if (s.StartMinimized)
        {
            Opacity = 0;
            ShowInTaskbar = false;
        }
        DisplayBox.SelectedValue = s.DisplayMode;
        UrlBox.Text = s.ServiceUrl;
        RegionKeyBox.Text = s.RegionHotkey;
        ClipboardKeyBox.Text = s.ClipboardHotkey;

        _loading = false;
        RegisterHotkeys();
        CreateTrayIcon();

        Loaded += async (_, _) =>
        {
            if (s.StartMinimized) Hide();
            await RefreshTargetLanguagesAsync();
        };
    }

    /// <summary>Loads every language the LibreTranslate server has installed into the "Translate into" list.</summary>
    private async Task RefreshTargetLanguagesAsync()
    {
        var list = await _coordinator.GetTargetLanguagesAsync();
        bool fromServer = list is { Count: > 0 };
        var items = fromServer ? list! : Languages.FallbackTargets;

        _loading = true;
        LanguageBox.ItemsSource = items;
        LanguageBox.SelectedValue = _settings.Current.TargetLanguage;
        if (LanguageBox.SelectedIndex < 0)
        {
            int en = items.FindIndex(l => l.Value == "en");
            LanguageBox.SelectedIndex = en >= 0 ? en : 0;
        }
        _settings.Current.TargetLanguage = LanguageBox.SelectedValue as string ?? "en";
        _loading = false;

        if (!fromServer)
            StatusText.Text += "  (Could not load languages from LibreTranslate - showing a basic list. Is it running?)";
    }

    private void RegisterHotkeys()
    {
        _hotkeys.UnregisterAll();
        var s = _settings.Current;

        bool regionOk = _hotkeys.Register("region translation", s.RegionHotkey, () => _ = TranslateRegionAsync(), out _);
        bool clipboardOk = _hotkeys.Register("clipboard translation", s.ClipboardHotkey, () => _ = _coordinator.TranslateClipboardAsync(), out _);

        // A shortcut that can't be registered (invalid, or taken by another program) is shown in red
        MarkValid(RegionKeyBox, regionOk);
        MarkValid(ClipboardKeyBox, clipboardOk);

        StatusText.Text = regionOk && clipboardOk
            ? $"Ready. Region: {s.RegionHotkey}   Clipboard: {s.ClipboardHotkey}"
            : "A shortcut in red is invalid or already used by another program. Choose a different one.";
    }

    private static void MarkValid(TextBox box, bool ok)
    {
        if (ok) box.ClearValue(Control.ForegroundProperty);
        else box.Foreground = Brushes.Red;
    }

    // While a shortcut box has focus, release the global shortcuts so that pressing the
    // current combination reaches the box instead of triggering a translation.
    private void Hotkey_GotFocus(object sender, KeyboardFocusChangedEventArgs e) => _hotkeys.UnregisterAll();

    // Leaving the box saves and registers the new shortcut straight away (no restart needed).
    private void Hotkey_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => Setting_Changed(sender, e);

    private void Hotkey_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        if (mods == ModifierKeys.None) return; // let Tab, Esc, etc. work normally

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Ignore the modifier keys on their own; wait for the actual key
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin or Key.None or Key.DeadCharProcessed or Key.ImeProcessed)
            return;

        var parts = new List<string>();
        if (mods.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (mods.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (mods.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (mods.HasFlag(ModifierKeys.Windows)) parts.Add("Win");

        string name = key.ToString();
        if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) name = name[1].ToString(); // D5 -> 5
        parts.Add(name);

        ((TextBox)sender).Text = string.Join("+", parts);
        Setting_Changed(sender, e); // save + register right now, so a conflict turns red immediately
        Keyboard.ClearFocus();      // then leave the box
    }

    /// <summary>
    /// Hides the settings window first so it isn't in the screenshot. It is NOT shown again afterwards:
    /// re-showing it would steal focus and instantly dismiss the result. Reopen it from the tray icon.
    /// </summary>
    private async Task TranslateRegionAsync()
    {
        if (IsVisible)
        {
            Hide();
            await Task.Delay(300);
        }
        await _coordinator.TranslateRegionAsync();
    }

    private void Setting_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;

        var s = _settings.Current;
        s.TargetLanguage = LanguageBox.SelectedValue as string ?? s.TargetLanguage;
        s.OcrLanguage = OcrBox.SelectedValue as string ?? s.OcrLanguage;
        AlsoEnglishBox.IsEnabled = s.OcrLanguage != "auto";
        s.AlsoEnglish = AlsoEnglishBox.IsChecked == true;
        s.StartMinimized = StartMinimizedBox.IsChecked == true;
        s.DisplayMode = DisplayBox.SelectedValue as string ?? "overlay";
        s.ServiceUrl = UrlBox.Text.Trim();
        s.RegionHotkey = RegionKeyBox.Text.Trim();
        s.ClipboardHotkey = ClipboardKeyBox.Text.Trim();
        _settings.Save();
        RegisterHotkeys();

        // New server address -> reload its language list
        if (s.ServiceUrl != _lastUrl)
        {
            _lastUrl = s.ServiceUrl;
            _ = RefreshTargetLanguagesAsync();
        }
    }

    private void Region_Click(object sender, RoutedEventArgs e) => _ = TranslateRegionAsync();
    private void Clipboard_Click(object sender, RoutedEventArgs e) => _ = _coordinator.TranslateClipboardAsync();
    private void Exit_Click(object sender, RoutedEventArgs e) => ExitApp();

    private void CreateTrayIcon()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Open settings", null, (_, _) => ShowSettings());
        menu.Items.Add("Translate region", null, (_, _) => _ = TranslateRegionAsync());
        menu.Items.Add("Translate clipboard", null, (_, _) => _ = _coordinator.TranslateClipboardAsync());
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());

        _tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "SeamTL",
            ContextMenuStrip = menu,
            Visible = true
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Left) ToggleSettings();
        };
    }

    private void ToggleSettings()
    {
        if (IsVisible && WindowState != WindowState.Minimized) Hide();
        else ShowSettings();
    }

    private void ShowSettings()
    {
        Opacity = 1;
        ShowInTaskbar = true;
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApp()
    {
        Close();
    }

    // The X button quits the app (default behaviour). Minimizing sends the window to the tray instead.
    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState != WindowState.Minimized) return;

        Hide();
        if (!_trayHintShown)
        {
            _trayHintShown = true;
            _tray?.ShowBalloonTip(2500, "SeamTL", "Minimized to the system tray. Click the tray icon to reopen.",
                System.Windows.Forms.ToolTipIcon.Info);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_tray != null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }
        _hotkeys.Dispose();
        base.OnClosed(e);
    }
}
