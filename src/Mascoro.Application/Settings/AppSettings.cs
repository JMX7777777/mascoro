using System.Globalization;

namespace Mascoro.Application.Settings;

/// <summary>Phase 15c: wählbarer Stil der Oberfläche. <see cref="Automatic"/> folgt dem Betriebssystem (hell → Hell, dunkel → Dunkel).</summary>
public enum AppStyle
{
    Automatic,
    Light,
    Dark,
    Warm,
}

/// <summary>Phase 16: Sprache der Oberfläche. <see cref="Automatic"/> folgt der Systemsprache (Deutsch → Deutsch, sonst Englisch).</summary>
public enum AppLanguage
{
    Automatic,
    German,
    English,
}

/// <summary>Geräte-Einstellungen (nicht vertraulich, schon vor der Anmeldung gebraucht).</summary>
public sealed record AppSettings(AppStyle Style = AppStyle.Automatic, AppLanguage Language = AppLanguage.Automatic);

/// <summary>Phase 16: übersetzt die Wahl in die Kultur der Oberfläche — nur „de“ oder „en“.</summary>
public static class AppLanguages
{
    public static CultureInfo German { get; } = CultureInfo.GetCultureInfo("de");

    public static CultureInfo English { get; } = CultureInfo.GetCultureInfo("en");

    public static CultureInfo Resolve(AppLanguage choice, CultureInfo system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return choice switch
        {
            AppLanguage.German => German,
            AppLanguage.English => English,
            _ => system.TwoLetterISOLanguageName == "de" ? German : English,
        };
    }
}

/// <summary>
/// Speichert die <see cref="AppSettings"/> pro Benutzerkonto des Betriebssystems. Nie ein Absturz: <see cref="Load"/> liefert bei
/// fehlender oder kaputter Datei die Standardwerte, <see cref="Save"/> verschluckt Schreibfehler (die Wahl gilt dann nur bis zum Beenden).
/// </summary>
public interface IAppSettingsStore
{
    AppSettings Load();

    void Save(AppSettings settings);
}
