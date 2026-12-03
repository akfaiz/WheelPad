using System.Globalization;

namespace WheelPad;

/// <summary>
/// The language of the window. English is in the code, inside T. Other languages are found by the English text.
/// Safe to call from any thread.
/// </summary>
public static class Lang
{
    static volatile IReadOnlyDictionary<string, string>? _texts; // null = English

    /// <summary>Comes on the thread that called Use.</summary>
    public static event Action? Changed;

    /// <summary>One of AppSettings.Languages. System follows the language of Windows.</summary>
    public static void Use(string language) => Use(language, CultureInfo.CurrentUICulture);

    public static void Use(string language, CultureInfo windows)
    {
        bool indonesian = language == "Indonesian" || (language == "System" && windows.TwoLetterISOLanguageName == "id");
        _texts = indonesian ? IndonesianTexts.All : null;
        Changed?.Invoke();
    }

    /// <summary>Write the text right here, with no quotes inside { }, so the tests can find it.</summary>
    public static string T(FormattableString text) => string.Format(CultureInfo.CurrentCulture, Find(text.Format), text.GetArguments());

    /// <summary>For a text with nothing to fill in. Stays English if there is no other.</summary>
    public static string Find(string english) => _texts is { } t && t.TryGetValue(english, out var s) ? s : english;
}
