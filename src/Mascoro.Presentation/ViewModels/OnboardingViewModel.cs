using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Schritte der Einführung beim ersten Start (Phase 15c; „Branche“ seit 15e).</summary>
public enum OnboardingStep
{
    Welcome,
    Appearance,
    Industry,
    Accounts,
}

/// <summary>Ein Punkt der Fortschrittsanzeige.</summary>
public sealed record OnboardingDot(bool IsCurrent);

/// <summary>
/// Einführung beim ersten Start: Willkommen → Aussehen (wechselt sofort) → Branche (Pakete, 15e) → Konten anlegen (die bisherige Ersteinrichtung).
/// „Aus Sicherung wiederherstellen“ bleibt in jedem Schritt erreichbar.
/// </summary>
public sealed partial class OnboardingViewModel : ObservableObject
{
    private readonly AppearanceViewModel _appearance;

    public OnboardingViewModel(AppearanceViewModel appearance, SetUpViewModel setUp)
    {
        _appearance = appearance;
        SetUp = setUp;
    }

    public IReadOnlyList<OnboardingStep> Steps { get; } = [OnboardingStep.Welcome, OnboardingStep.Appearance, OnboardingStep.Industry, OnboardingStep.Accounts];

    public SetUpViewModel SetUp { get; }

    /// <summary>Aussehen und Sprache — die Sprache lässt sich schon auf der Willkommensseite wählen (Phase 16).</summary>
    public AppearanceViewModel Appearance => _appearance;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Current), nameof(CurrentPage), nameof(Dots), nameof(IsWelcome), nameof(Title))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand), nameof(BackCommand))]
    private int _currentIndex;

    public OnboardingStep Current => Steps[CurrentIndex];

    public bool IsWelcome => Current == OnboardingStep.Welcome;

    /// <summary>Überschrift des Schritts.</summary>
    public string Title => Current switch
    {
        OnboardingStep.Appearance => UiText.Onboarding_AppearanceTitle,
        OnboardingStep.Industry => UiText.Onboarding_IndustryTitle,
        OnboardingStep.Accounts => UiText.Onboarding_AccountsTitle,
        _ => UiText.Onboarding_WelcomeTitle,
    };

    /// <summary>Was im Schritt zu sehen ist (Willkommen zeigt die Einführung selbst).</summary>
    public object CurrentPage => Current switch
    {
        OnboardingStep.Appearance => _appearance,
        OnboardingStep.Industry => SetUp.Industry,
        OnboardingStep.Accounts => SetUp,
        _ => this,
    };

    public IReadOnlyList<OnboardingDot> Dots => Steps.Select((_, i) => new OnboardingDot(i == CurrentIndex)).ToList();

    private bool CanGoNext() => CurrentIndex < Steps.Count - 1;

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next() => CurrentIndex++;

    private bool CanGoBack() => CurrentIndex > 0;

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back() => CurrentIndex--;

    [RelayCommand]
    private void OpenRestore() => SetUp.OpenRestoreCommand.Execute(null);
}
