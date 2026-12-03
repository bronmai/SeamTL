using System.IO;
using System.Net.Http;
namespace SeamTL;

/// <summary>
/// Tesseract needs a ".traineddata" file for each language. Instead of bundling 100+ of them,
/// this downloads the one you pick the first time it's needed and keeps it in %LocalAppData%\SeamTL\tessdata.
/// You can also drop .traineddata files into that folder by hand (works fully offline).
/// </summary>
public static class TessdataManager
{
    // "tessdata_fast" = small and quick. Change "tessdata_fast" to "tessdata_best" for slightly higher
    // accuracy (bigger files, slower). Delete the files in the folder below after switching.
    private const string BaseUrl = "https://github.com/tesseract-ocr/tessdata_fast/raw/main/";

    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SeamTL", "tessdata");

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };

    /// <summary>Downloads whatever is missing and returns the codes that are available (skips ones that fail).</summary>
    public static async Task<List<string>> EnsureAvailableAsync(IEnumerable<string> languageCodes)
    {
        var available = new List<string>();
        foreach (var code in languageCodes)
        {
            try
            {
                await EnsureAsync(new[] { code });
                available.Add(code);
            }
            catch (InvalidOperationException) { }
        }
        return available;
    }

    public static async Task EnsureAsync(IEnumerable<string> languageCodes)
    {
        Directory.CreateDirectory(Folder);

        foreach (var code in languageCodes.Distinct())
        {
            string target = Path.Combine(Folder, code + ".traineddata");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!); // e.g. the "script" subfolder
            if (File.Exists(target)) continue;

            string temp = target + ".download";
            try
            {
                using var response = await Http.GetAsync(BaseUrl + code + ".traineddata", HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                await using (var net = await response.Content.ReadAsStreamAsync())
                await using (var file = File.Create(temp))
                    await net.CopyToAsync(file);

                File.Move(temp, target, overwrite: true);
            }
            catch (Exception)
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                throw new InvalidOperationException(
                    $"Could not download the OCR language data for '{code}'.\n\n" +
                    "Check your internet connection, or download " + code + ".traineddata from " +
                    "github.com/tesseract-ocr/tessdata_fast and put it in:\n" + Folder);
            }
        }
    }
}