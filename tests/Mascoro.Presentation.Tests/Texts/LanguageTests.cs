using System.Globalization;
using FluentAssertions;
using Mascoro.Application.Settings;

namespace Mascoro.Presentation.Tests.Texts;

/// <summary>Phase 16 — Umschalten ändert die Sprache für alle (statisch). Darum nie parallel zu anderen Tests.</summary>
[CollectionDefinition(nameof(LanguageCollection), DisableParallelization = true)]
public sealed class LanguageCollection;

[Collection(nameof(LanguageCollection))]
public sealed class LanguageTests : IDisposable
{
    public void Dispose() => Localization.Apply(AppLanguages.German);

    [Fact]
    public void Switching_changes_every_screen_text_at_once()
    {
        Localization.Apply(AppLanguages.English);
        UiText.Nav_Protect.Should().Be("Protect");
        UserMessages.RoleTitle(Mascoro.Core.Domain.UserRole.Operator).Should().Be("Editor");

        Localization.Apply(AppLanguages.German);
        UiText.Nav_Protect.Should().Be("Schützen");
        UserMessages.RoleTitle(Mascoro.Core.Domain.UserRole.Operator).Should().Be("Bearbeiter");
    }

    [Fact]
    public void Texts_do_not_depend_on_the_language_of_the_computer()
    {
        // GitHub-Rechner laufen auf en-US — die Oberfläche muss trotzdem die gewählte Sprache sprechen.
        var before = CultureInfo.CurrentUICulture;
        try
        {
            Localization.Apply(AppLanguages.German);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            UiText.Nav_Protect.Should().Be("Schützen");
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    [Fact]
    public void Current_language_is_reported()
    {
        Localization.Apply(AppLanguages.English);
        Localization.Current.Should().Be(AppLanguages.English);
        Localization.Apply(AppLanguages.German);
        Localization.Current.Should().Be(AppLanguages.German);
    }

    [Fact]
    public void Numbers_and_dates_follow_the_language()
    {
        var moment = new DateTimeOffset(2026, 12, 12, 14, 30, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 12, 14, 30, 0)));

        Localization.Apply(AppLanguages.German);
        UserMessages.Percent(0.125).Should().Be("12,5 %");
        UserMessages.Date(moment).Should().Be("12.12.2026 14:30");

        Localization.Apply(AppLanguages.English);
        UserMessages.Percent(0.125).Should().Be("12.5 %");
        UserMessages.Date(moment).Should().Be("12 Dec 2026 14:30");
    }
}
