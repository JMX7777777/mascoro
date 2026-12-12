using FluentAssertions;
using Mascoro.Application.Settings;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 15c — Einführung beim ersten Start: Willkommen → Aussehen → Konten anlegen (Branche folgt mit den Paketen in 15e).</summary>
public sealed class OnboardingViewModelTests
{
    private readonly FakeTheme _theme = new();
    private int _restoreOpened;

    private OnboardingViewModel Onboarding() =>
        new(new AppearanceViewModel(_theme), new SetUpViewModel(new FakeAuth(), () => { }, () => _restoreOpened++));

    [Fact]
    public void Starts_with_welcome_and_walks_forward_and_back()
    {
        var onboarding = Onboarding();
        onboarding.Steps.Should().Equal(OnboardingStep.Welcome, OnboardingStep.Appearance, OnboardingStep.Industry, OnboardingStep.Accounts);
        onboarding.CurrentIndex.Should().Be(0);
        onboarding.BackCommand.CanExecute(null).Should().BeFalse();
        onboarding.CurrentPage.Should().BeSameAs(onboarding);

        onboarding.NextCommand.Execute(null);
        onboarding.Current.Should().Be(OnboardingStep.Appearance);
        onboarding.CurrentPage.Should().BeOfType<AppearanceViewModel>();
        onboarding.Title.Should().Be("Wie soll Mascoro aussehen?");

        onboarding.NextCommand.Execute(null);
        onboarding.Current.Should().Be(OnboardingStep.Industry);
        onboarding.NextCommand.Execute(null);
        onboarding.Current.Should().Be(OnboardingStep.Accounts);
        onboarding.CurrentPage.Should().BeSameAs(onboarding.SetUp);
        onboarding.NextCommand.CanExecute(null).Should().BeFalse("im letzten Schritt geht es mit „Konten anlegen“ weiter");

        onboarding.BackCommand.Execute(null);
        onboarding.BackCommand.Execute(null);
        onboarding.Current.Should().Be(OnboardingStep.Appearance);
        onboarding.CurrentIndex.Should().Be(1);
    }

    [Fact]
    public void Style_chosen_in_onboarding_is_applied_at_once()
    {
        var onboarding = Onboarding();
        onboarding.NextCommand.Execute(null);

        var appearance = (AppearanceViewModel)onboarding.CurrentPage;
        appearance.Selected = appearance.Choices.Single(c => c.Style == AppStyle.Dark);

        _theme.Applied.Should().Equal(AppStyle.Dark);
    }

    [Fact]
    public void Restore_link_is_reachable_from_every_step()
    {
        var onboarding = Onboarding();
        foreach (var _ in onboarding.Steps)
        {
            onboarding.OpenRestoreCommand.CanExecute(null).Should().BeTrue();
            if (onboarding.NextCommand.CanExecute(null))
                onboarding.NextCommand.Execute(null);
        }

        onboarding.OpenRestoreCommand.Execute(null);
        _restoreOpened.Should().Be(1);
    }

    [Fact]
    public void Progress_dots_mark_the_current_step()
    {
        var onboarding = Onboarding();
        onboarding.NextCommand.Execute(null);

        onboarding.Dots.Select(d => d.IsCurrent).Should().Equal(false, true, false, false);
    }
}
