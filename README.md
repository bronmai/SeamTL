# SeamTL - Seamless Translation

A Windows desktop app that translates text anywhere on your screen without leaving what you are doing.
Press a shortcut, drag a rectangle over foreign text, and the translation appears right on top of the
original (or in a small popup). It can also translate whatever you have copied to the clipboard.

How it works: screen capture -> text recognition (Tesseract OCR) -> translation (LibreTranslate, running
locally) -> overlay or popup. The full design is in [`docs/SOFTWARE_DESIGN_SPECIFICATION.pdf`](docs/SOFTWARE_DESIGN_SPECIFICATION.pdf).

## Features

- Translate any screen region with a global shortcut (default **Ctrl+Alt+T**)
- Translate copied text with a shortcut (default **Ctrl+Alt+C**)
- Overlay mode (translation drawn over the original text) or popup mode
- Auto-detects the language of the text on screen, or choose one of ~90 languages
- Translates into every language your LibreTranslate server has installed
- Runs in the system tray; optional "Start minimized"
- Shortcuts are set by pressing the keys; conflicts are shown in red

## Requirements

- Windows 10 or 11 (64-bit)
- [Visual Studio 2022 Community](https://visualstudio.microsoft.com/vs/community/) with the **.NET desktop development** workload (includes the .NET 8 SDK), or just the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (runs the translation server; see below for a Python alternative)
- Internet access on first use (NuGet packages, OCR language data, LibreTranslate language models)
- Microsoft Visual C++ Redistributable (x64), only if the app reports missing native DLLs

## 1. Start the translation server (LibreTranslate)

1. Install and start **Docker Desktop**.
2. Double-click **`start-libretranslate.bat`** in this folder.

That is the whole setup. The first start downloads the language models and can take several minutes.
The container is configured to restart automatically with Docker Desktop, so you only do this once.
Use `stop-libretranslate.bat` to stop it.

The server is available at `http://localhost:5000`, which is what SeamTL uses by default.

To load fewer languages (faster first start, less disk space), open `docker-compose.yml` and uncomment the
`LT_LOAD_ONLY` lines.

<details>
<summary>Alternative without Docker (Python)</summary>

Requires Python (check the [LibreTranslate docs](https://github.com/LibreTranslate/LibreTranslate) for supported versions):

```
python -m venv lt-env
lt-env\Scripts\activate
pip install libretranslate
libretranslate
```

</details>

## 2. Build and run SeamTL

**Visual Studio**

1. Open `SeamTL\SeamTL.csproj` (File > Open > Project/Solution).
2. Let NuGet restore the packages (needs internet).
3. Press **F5**.

**Command line**

```
dotnet run --project SeamTL
```

**Build a standalone program** (runs on a PC without .NET installed):

```
dotnet publish SeamTL -c Release -r win-x64 --self-contained true
```

The result is in `SeamTL\bin\Release\net8.0-windows\win-x64\publish\` (run `SeamTL.exe`).

## 3. Using SeamTL

1. Press **Ctrl+Alt+T**, drag a rectangle over some text, and release. Press **Esc** to cancel.
2. The translation appears over the original text. Click it or press **Esc** to dismiss.
3. Copy some text and press **Ctrl+Alt+C** to translate it (shown as a popup).

Click the tray icon to open or hide the settings window. Minimize sends the window to the tray; the X button
quits the app.

Settings (saved automatically to `%LocalAppData%\SeamTL\settings.json`):

| Setting | Notes |
|---|---|
| Translate into | List is loaded from the LibreTranslate server |
| Language of the text on screen | **Auto-detect** (default) or a specific language (more accurate) |
| Show results as | Overlay (default) or popup |
| LibreTranslate address | Default `http://localhost:5000` |
| Shortcuts | Click the box and press the new keys; red means invalid or already in use |
| Start minimized | Start hidden in the tray |

The first time a text language is used, its OCR data is downloaded automatically into
`%LocalAppData%\SeamTL\tessdata`. You can also place `.traineddata` files there by hand for offline use.

## Troubleshooting

| Problem | Fix |
|---|---|
| "Could not reach the translation service" | Make sure Docker Desktop is running and `start-libretranslate.bat` has been run. Right after the first start, wait a minute for the models to load. |
| "No text was found" | Select a larger area of clearly printed text. The image the OCR engine saw is saved in `%LocalAppData%\SeamTL\debug`. Choosing the language manually can help. |
| Shortcut text is red | The combination is invalid or used by another program. Pick a different one (Windows-key shortcuts are not supported). |
| Build errors about missing types | Close Visual Studio, delete the `bin` and `obj` folders, reopen, and rebuild. |
| Missing native DLL when running | Install the Microsoft Visual C++ Redistributable (x64). |

## Project structure

| File | Role (see the design document) |
|---|---|
| `TranslationCoordinator.cs` | Translation Coordinator: runs the workflow and handles errors |
| `RegionSelector.cs` | Region Selector: drag-to-select overlay |
| `CaptureComponent.cs` | Capture Component |
| `TextRecognitionComponent.cs` | Text Recognition Component (Tesseract) |
| `TranslationComponent.cs` | Translation Component (LibreTranslate client with cache) |
| `HotkeyManager.cs` | Hotkey Manager |
| `SettingsManager.cs`, `Models.cs` | Settings Manager and data structures |
| `ResultOverlay.cs`, `ResultPopup.cs` | Result Display |
| `MainWindow.xaml(.cs)` | Settings area and tray icon |
| `TessdataManager.cs`, `Languages.cs` | OCR language data download and language lists |

## Known limitations

- Windows only; no handwriting recognition; no offline translation without the local server
- OCR accuracy drops for very small, stylized, or low-contrast text
- Overlay alignment is approximate, especially on busy photo backgrounds (use popup mode if needed)
- Auto-detect covers Latin-alphabet languages, Japanese, Simplified Chinese, Korean, Russian, and Arabic;
  choose other languages manually (or add them to `AutoCandidates` in `TextRecognitionComponent.cs`)
- Multi-monitor setups with different display scaling may be slightly off

## Third-party components

[Tesseract OCR](https://github.com/tesseract-ocr/tesseract) (via the `Tesseract` NuGet package) and
[LibreTranslate](https://github.com/LibreTranslate/LibreTranslate), which runs as a separate local service.
