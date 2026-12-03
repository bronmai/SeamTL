using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace SeamTL;

/// <summary>Talks to a LibreTranslate server. Failures come back inside the result, never as exceptions.</summary>
public class TranslationComponent
{
    private readonly SettingsManager _settings;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly Dictionary<string, TranslationResult> _cache = new();

    public TranslationComponent(SettingsManager settings) => _settings = settings;

    private string BaseUrl => _settings.Current.ServiceUrl.TrimEnd('/');

    /// <summary>Asks the server which languages it has installed. Returns null if it can't be reached.</summary>
    public async Task<List<KeyValuePair<string, string>>?> GetLanguagesAsync()
    {
        try
        {
            string json = await _http.GetStringAsync($"{BaseUrl}/languages");
            using var doc = JsonDocument.Parse(json);

            var list = new List<KeyValuePair<string, string>>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                string? code = item.GetProperty("code").GetString();
                string? name = item.GetProperty("name").GetString();
                if (!string.IsNullOrEmpty(code)) list.Add(new(name ?? code, code));
            }
            return list.OrderBy(l => l.Key).ToList();
        }
        catch
        {
            return null;
        }
    }

    public Task<TranslationResult> TranslateAsync(string text, string source, string target) =>
        TranslateManyAsync(new[] { text }, source, target);

    /// <summary>Translates several texts in one request. The results come back in the same order.</summary>
    public async Task<TranslationResult> TranslateManyAsync(IReadOnlyList<string> texts, string source, string target)
    {
        string baseUrl = BaseUrl;
        string key = $"{baseUrl}|{source}|{target}|{string.Join('\u0001', texts)}";
        if (_cache.TryGetValue(key, out var cached)) return cached;

        try
        {
            object q = texts.Count == 1 ? texts[0] : texts;
            var payload = new { q, source, target, format = "text" };

            using var response = await _http.PostAsJsonAsync($"{baseUrl}/translate", payload);
            string body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                return Fail($"The translation service returned an error ({(int)response.StatusCode}): {ExtractError(body)}");

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            var translated = root.GetProperty("translatedText");
            var outputs = translated.ValueKind == JsonValueKind.Array
                ? translated.EnumerateArray().Select(e => e.GetString() ?? "").ToList()
                : new List<string> { translated.GetString() ?? "" };

            if (outputs.Count != texts.Count)
                return Fail("The translation service returned an unexpected number of results.");

            string? detected = null;
            if (root.TryGetProperty("detectedLanguage", out var d))
            {
                if (d.ValueKind == JsonValueKind.Array && d.GetArrayLength() > 0) d = d[0];
                if (d.ValueKind == JsonValueKind.Object && d.TryGetProperty("language", out var lang))
                    detected = lang.GetString();
            }

            var result = new TranslationResult(true, outputs, detected, null);
            if (_cache.Count > 100) _cache.Clear(); // keep the cache small
            _cache[key] = result;
            return result;
        }
        catch (TaskCanceledException)
        {
            return Fail("The translation service took too long to respond.");
        }
        catch (HttpRequestException)
        {
            return Fail($"Could not reach the translation service at {baseUrl}. Is LibreTranslate running?");
        }
        catch (Exception ex)
        {
            return Fail($"Translation failed: {ex.Message}");
        }
    }

    private static TranslationResult Fail(string error) => new(false, Array.Empty<string>(), null, error);

    private static string ExtractError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var e)) return e.GetString() ?? body;
        }
        catch { }
        return body.Length > 200 ? body[..200] : body;
    }
}
