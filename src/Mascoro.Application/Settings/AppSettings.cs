namespace Mascoro.Application.Settings;

/// <summary>Phase 15c: wählbarer Stil der Oberfläche. <see cref="Automatic"/> folgt dem Betriebssystem (hell → Hell, dunkel → Dunkel).</summary>
public enum AppStyle
{
    Automatic,
    Light,
    Dark,
    Warm,
}

/// <summary>Geräte-Einstellungen (nicht vertraulich, schon vor der Anmeldung gebraucht).</summary>
public sealed record AppSettings(AppStyle Style = AppStyle.Automatic);

/// <summary>
/// Speichert die <see cref="AppSettings"/> pro Benutzerkonto des Betriebssystems. Nie ein Absturz: <see cref="Load"/> liefert bei
/// fehlender oder kaputter Datei die Standardwerte, <see cref="Save"/> verschluckt Schreibfehler (die Wahl gilt dann nur bis zum Beenden).
/// </summary>
public interface IAppSettingsStore
{
    AppSettings Load();

    void Save(AppSettings settings);
}
