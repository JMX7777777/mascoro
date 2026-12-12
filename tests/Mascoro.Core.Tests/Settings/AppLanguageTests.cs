using System.Globalization;
using FluentAssertions;
using Mascoro.Application.Settings;

namespace Mascoro.Core.Tests.Settings;

/// <summary>Phase 16 — welche Sprache die Oberfläche spricht.</summary>
public sealed class AppLanguageTests
{
    [Theory]
    [InlineData("de-DE", "de")]
    [InlineData("de-AT", "de")]
    [InlineData("de-CH", "de")]
    [InlineData("en-US", "en")]
    [InlineData("fr-FR", "en")]   // wer kein Deutsch spricht, liest eher Englisch
    [InlineData("", "en")]        // unbekannte Systemsprache
    public void Automatic_follows_the_system_language(string system, string expected) =>
        AppLanguages.Resolve(AppLanguage.Automatic, CultureInfo.GetCultureInfo(system)).Name.Should().Be(expected);

    [Theory]
    [InlineData(AppLanguage.German, "en-US", "de")]
    [InlineData(AppLanguage.English, "de-DE", "en")]
    public void Explicit_choice_wins_over_the_system(AppLanguage choice, string system, string expected) =>
        AppLanguages.Resolve(choice, CultureInfo.GetCultureInfo(system)).Name.Should().Be(expected);

    [Fact]
    public void Undefined_value_falls_back_to_automatic() =>
        AppLanguages.Resolve((AppLanguage)42, CultureInfo.GetCultureInfo("de-DE")).Name.Should().Be("de");
}
