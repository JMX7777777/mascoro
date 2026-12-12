using System.Globalization;
using System.Runtime.CompilerServices;
using Mascoro.Application.Settings;

namespace Mascoro.Presentation;

/// <summary>
/// Phase 16: Sprache der Oberfläche. Alle Bildschirmtexte lesen <see cref="UiText"/>; dessen Kultur wird hier ausdrücklich gesetzt —
/// nie zufällig über die Systemsprache (GitHub-Rechner laufen auf en-US). Bis zur Wahl gilt Deutsch.
/// </summary>
public static class Localization
{
    public static CultureInfo Current { get; private set; } = AppLanguages.German;

    /// <summary>Meldet einen Sprachwechsel — die Oberfläche baut daraufhin ihre Fenster neu auf.</summary>
    public static event EventHandler? Changed;

    public static void Apply(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        Current = culture;
        UiText.Culture = culture;
        Changed?.Invoke(null, EventArgs.Empty);
    }

#pragma warning disable CA2255 // Absicht: Deutsch muss gelten, bevor irgendein Text gelesen wird — auch in Tests und vor der App-Initialisierung.
    [ModuleInitializer]
    internal static void StartInGerman() => UiText.Culture = AppLanguages.German;
#pragma warning restore CA2255
}
