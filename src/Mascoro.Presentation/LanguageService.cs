using System.Globalization;
using Mascoro.Application.Settings;

namespace Mascoro.Presentation;

/// <summary>Phase 16: Sprache der Oberfläche wählen. Die Wahl gilt sofort (<see cref="Localization.Changed"/>).</summary>
public interface ILanguageService
{
    AppLanguage Selected { get; }

    void Apply(AppLanguage language);
}

/// <summary>Speichert die Wahl in den Geräte-Einstellungen (neben dem Stil) und wendet sie an — beim Start und bei jedem Wechsel.</summary>
public sealed class LanguageService : ILanguageService
{
    private readonly IAppSettingsStore _store;
    private readonly CultureInfo _system;

    /// <param name="system">Sprache des Betriebssystems — entscheidet bei „Automatisch“.</param>
    public LanguageService(IAppSettingsStore store, CultureInfo system)
    {
        _store = store;
        _system = system;
        Selected = store.Load().Language;
        Localization.Apply(AppLanguages.Resolve(Selected, _system));
    }

    public AppLanguage Selected { get; private set; }

    public void Apply(AppLanguage language)
    {
        Selected = language;
        _store.Save(_store.Load() with { Language = language });
        Localization.Apply(AppLanguages.Resolve(language, _system));
    }
}

/// <summary>Ohne Geräte-Einstellungen (Tests, Container-Prüfung): wechselt die Sprache, merkt sie sich aber nicht.</summary>
public sealed class MemoryLanguageService : ILanguageService
{
    public AppLanguage Selected { get; private set; } = AppLanguage.Automatic;

    public void Apply(AppLanguage language)
    {
        Selected = language;
        Localization.Apply(AppLanguages.Resolve(language, CultureInfo.GetCultureInfo("de-DE")));
    }
}

/// <summary>Eine wählbare Sprache. Sprachen heißen in ihrer eigenen Sprache („Deutsch“, „English“), damit jeder seine findet.</summary>
public sealed record LanguageChoice(AppLanguage Language, string Title);
