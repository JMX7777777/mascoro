using FluentAssertions;
using Mascoro.Application.Settings;
using Mascoro.Core.Domain;
using Mascoro.Presentation.Tests.Texts;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 16 — Sprache wählen (Willkommen + Einstellungen → Aussehen); der Wechsel gilt sofort.</summary>
[Collection(nameof(LanguageCollection))]
public sealed class LanguageSwitchTests : IDisposable
{
    private readonly FakeAuth _auth = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeTimeProvider _clock = new();
    private readonly FakeSettingsStore _store = new();

    public void Dispose() => Localization.Apply(AppLanguages.German);

    private AppViewModel App(ILanguageService language) => new(_auth, new FakeAnonymize(), new FakeDetokenize(), new FakeAuditLog(), new FakeAuditLog(),
        _dialogs, _dialogs, new ImmediateUiThread(), _clock, new FakeRecovery(), new Mascoro.Application.History.HistoryRetentionUseCase(_clock),
        new FakeTheme(), language);

    [Fact]
    public void Saved_language_is_used_at_start_even_on_a_german_computer()
    {
        _store.Settings = new AppSettings(AppStyle.Dark, AppLanguage.English);

        var language = new LanguageService(_store, System.Globalization.CultureInfo.GetCultureInfo("de-DE"));

        language.Selected.Should().Be(AppLanguage.English);
        Localization.Current.Should().Be(AppLanguages.English);
        UiText.Nav_Protect.Should().Be("Protect");
    }

    [Fact]
    public void Choosing_a_language_saves_it_and_keeps_the_style()
    {
        _store.Settings = new AppSettings(AppStyle.Warm, AppLanguage.Automatic);
        var language = new LanguageService(_store, System.Globalization.CultureInfo.GetCultureInfo("de-DE"));

        language.Apply(AppLanguage.English);

        _store.Settings.Should().Be(new AppSettings(AppStyle.Warm, AppLanguage.English));
        Localization.Current.Should().Be(AppLanguages.English);
    }

    [Fact]
    public void Appearance_offers_the_languages_by_their_own_names()
    {
        var language = new LanguageService(_store, System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
        var appearance = new AppearanceViewModel(new FakeTheme(), language);

        appearance.LanguageChoices.Select(c => c.Language).Should().Equal(AppLanguage.Automatic, AppLanguage.German, AppLanguage.English);
        appearance.LanguageChoices.Skip(1).Select(c => c.Title).Should().Equal("Deutsch", "English");
        appearance.SelectedLanguage.Language.Should().Be(AppLanguage.Automatic);

        appearance.SelectedLanguage = appearance.LanguageChoices.Single(c => c.Language == AppLanguage.English);

        language.Selected.Should().Be(AppLanguage.English);
        UiText.Nav_Protect.Should().Be("Protect");
    }

    [Fact]
    public void Welcome_page_rebuilds_in_the_new_language()
    {
        var language = new LanguageService(_store, System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
        var app = App(language);
        var onboarding = app.Current.Should().BeOfType<OnboardingViewModel>().Subject;
        onboarding.Title.Should().Be("Willkommen bei Mascoro");

        onboarding.Appearance.SelectedLanguage = onboarding.Appearance.LanguageChoices.Single(c => c.Language == AppLanguage.English);

        var rebuilt = app.Current.Should().BeOfType<OnboardingViewModel>().Subject;
        rebuilt.Should().NotBeSameAs(onboarding, "Fenster werden mit den neuen Texten neu aufgebaut");
        rebuilt.Title.Should().Be("Welcome to Mascoro");
        rebuilt.Current.Should().Be(OnboardingStep.Welcome);
        app.Dispose();
    }

    [Fact]
    public async Task Signed_in_user_stays_signed_in_and_lands_in_the_settings()
    {
        _auth.Accounts["op.yilmaz"] = ("Operator#Passwort26", UserRole.Operator);
        var language = new LanguageService(_store, System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
        var app = App(language);
        var signIn = (SignInViewModel)app.Current;
        signIn.UserName = "op.yilmaz";
        signIn.Password = "Operator#Passwort26";
        await signIn.SignInCommand.ExecuteAsync(null);
        var shell = (ShellViewModel)app.Current;

        language.Apply(AppLanguage.English);

        var rebuilt = app.Current.Should().BeOfType<ShellViewModel>().Subject;
        rebuilt.Should().NotBeSameAs(shell);
        rebuilt.User.UserName.Should().Be("op.yilmaz", "die Anmeldung bleibt bestehen");
        rebuilt.SelectedItem.Section.Should().Be(AppSection.Settings);
        rebuilt.NavigationItems.Select(i => i.Title).Should().Contain("Protect").And.Contain("Get back");
        app.Dispose();
    }

    [Fact]
    public void A_closed_window_no_longer_follows_language_changes()
    {
        var language = new LanguageService(_store, System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
        var app = App(language);
        var before = app.Current;
        app.Dispose();

        language.Apply(AppLanguage.English);

        app.Current.Should().BeSameAs(before);
    }
}

internal sealed class FakeSettingsStore : IAppSettingsStore
{
    public AppSettings Settings { get; set; } = new();
    public AppSettings Load() => Settings;
    public void Save(AppSettings settings) => Settings = settings;
}
