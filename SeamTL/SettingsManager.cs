using System.IO;
using System.Text.Json;

namespace SeamTL;

/// <summary>Reads and writes user preferences and notifies listeners when they change.</summary>
public class SettingsManager
{
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SeamTL");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public Settings Current { get; private set; } = new();
    public event Action? Changed;

    public SettingsManager() => Load();

    private void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch
        {
            Current = new Settings(); // corrupt file -> fall back to defaults
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Saving is best-effort; the in-memory copy still works for this session.
        }
        Changed?.Invoke();
    }
}
