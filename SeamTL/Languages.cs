namespace SeamTL;

/// <summary>
/// Language lists. Entries are (Name, Code) pairs so they can be bound straight to a ComboBox
/// (DisplayMemberPath = "Key", SelectedValuePath = "Value").
/// </summary>
public static class Languages
{
    /// <summary>Languages Tesseract can read, using Tesseract's own language codes.</summary>
    public static readonly List<KeyValuePair<string, string>> Ocr = new()
    {
        new("Afrikaans", "afr"), new("Albanian", "sqi"), new("Amharic", "amh"), new("Arabic", "ara"),
        new("Armenian", "hye"), new("Assamese", "asm"), new("Azerbaijani", "aze"), new("Basque", "eus"),
        new("Belarusian", "bel"), new("Bengali", "ben"), new("Bosnian", "bos"), new("Bulgarian", "bul"),
        new("Burmese", "mya"), new("Catalan", "cat"), new("Cebuano", "ceb"),
        new("Chinese (Simplified)", "chi_sim"), new("Chinese (Traditional)", "chi_tra"),
        new("Croatian", "hrv"), new("Czech", "ces"), new("Danish", "dan"), new("Dutch", "nld"),
        new("English", "eng"), new("Esperanto", "epo"), new("Estonian", "est"), new("Finnish", "fin"),
        new("French", "fra"), new("Galician", "glg"), new("Georgian", "kat"), new("German", "deu"),
        new("Greek", "ell"), new("Gujarati", "guj"), new("Haitian Creole", "hat"), new("Hebrew", "heb"),
        new("Hindi", "hin"), new("Hungarian", "hun"), new("Icelandic", "isl"), new("Indonesian", "ind"),
        new("Irish", "gle"), new("Italian", "ita"), new("Japanese", "jpn"), new("Javanese", "jav"),
        new("Kannada", "kan"), new("Kazakh", "kaz"), new("Khmer", "khm"), new("Korean", "kor"),
        new("Kyrgyz", "kir"), new("Lao", "lao"), new("Latin", "lat"), new("Latvian", "lav"),
        new("Lithuanian", "lit"), new("Macedonian", "mkd"), new("Malay", "msa"), new("Malayalam", "mal"),
        new("Maltese", "mlt"), new("Marathi", "mar"), new("Mongolian", "mon"), new("Nepali", "nep"),
        new("Norwegian", "nor"), new("Odia", "ori"), new("Pashto", "pus"), new("Persian", "fas"),
        new("Polish", "pol"), new("Portuguese", "por"), new("Punjabi", "pan"), new("Romanian", "ron"),
        new("Russian", "rus"), new("Serbian", "srp"), new("Sinhala", "sin"), new("Slovak", "slk"),
        new("Slovenian", "slv"), new("Spanish", "spa"), new("Swahili", "swa"), new("Swedish", "swe"),
        new("Tagalog", "tgl"), new("Tajik", "tgk"), new("Tamil", "tam"), new("Telugu", "tel"),
        new("Thai", "tha"), new("Tibetan", "bod"), new("Turkish", "tur"), new("Ukrainian", "ukr"),
        new("Urdu", "urd"), new("Uzbek", "uzb"), new("Vietnamese", "vie"), new("Welsh", "cym"),
        new("Yiddish", "yid"), new("Yoruba", "yor"),
    };

    /// <summary>
    /// Only used if the LibreTranslate server can't be reached. Normally the target list is
    /// loaded from the server, so every language it has installed is available.
    /// </summary>
    public static readonly List<KeyValuePair<string, string>> FallbackTargets = new()
    {
        new("Arabic", "ar"), new("Chinese", "zh"), new("English", "en"), new("French", "fr"),
        new("German", "de"), new("Hindi", "hi"), new("Italian", "it"), new("Japanese", "ja"),
        new("Korean", "ko"), new("Portuguese", "pt"), new("Russian", "ru"), new("Spanish", "es"),
    };

    private static readonly HashSet<string> Rtl = new() { "ar", "he", "fa", "ur", "ps", "yi", "dv", "ug" };

    /// <summary>True for right-to-left target languages (Arabic, Hebrew, ...).</summary>
    public static bool IsRtl(string code) => Rtl.Contains(code.Split('-', '_')[0].ToLowerInvariant());
}
