using System.Collections.ObjectModel;
using System.Globalization;
using Mascoro.Application.Packages;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Presentation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mascoro.Presentation;

/// <summary>Ein wählbares Paket in der Einführung (Schritt „Branche“).</summary>
public sealed partial class IndustryChoice(string id, string name, string description) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public string Description { get; } = description;

    [ObservableProperty] private bool _isSelected;
}

/// <summary>Einführung, Schritt „Branche“ (Phase 15e): mitgelieferte Pakete, nichts vorausgewählt — der Grundschutz gilt ohnehin.</summary>
public sealed class IndustryViewModel
{
    public IReadOnlyList<IndustryChoice> Choices { get; } =
        BuiltInPackages.All.Select(p => new IndustryChoice(p.Id, PackageTexts.Name(p), PackageTexts.Description(p))).ToList();

    public IReadOnlyCollection<string> SelectedIds => Choices.Where(c => c.IsSelected).Select(c => c.Id).ToList();
}

/// <summary>Beschreibungen der mitgelieferten Pakete in Alltagssprache (eingespielte Pakete bringen ihre eigene mit).</summary>
internal static class PackageTexts
{
    /// <summary>Phase 16: Namen der mitgelieferten Pakete in der Sprache der Oberfläche (eingespielte Pakete heißen, wie sie heißen).</summary>
    public static string Name(DetectionPackage package) => package.Id switch
    {
        BuiltInPackages.GasWaterId => UiText.Package_GasWater_Name,
        "kanzlei" => UiText.Package_LawFirm_Name,
        "praxis" => UiText.Package_Practice_Name,
        _ => package.Name,
    };

    public static string Description(DetectionPackage package) => package.Id switch
    {
        BuiltInPackages.GasWaterId => UiText.Package_GasWater_Description,
        "kanzlei" => UiText.Package_LawFirm_Description,
        "praxis" => UiText.Package_Practice_Description,
        _ => package.Description,
    };
}

/// <summary>Eine Zeile der Liste „Branchenpakete“.</summary>
public sealed partial class PackageRow(string id, string name, string description, string version) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public string Description { get; } = description;
    public string Version { get; } = version;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(State))] private bool _isEnabled;

    public string State => IsEnabled ? UiText.Packages_On : UiText.Packages_Off;
}

/// <summary>
/// Einstellungen → Branchenpakete (Phase 15e): Admin und Bearbeiter sehen alle Pakete; nur der Admin schaltet und spielt Pakete ein.
/// </summary>
public sealed partial class PackagesViewModel(IUserSession session, IDetectionSettingsUseCase useCase, IFileDialogService files)
    : ObservableObject, ILoadablePage
{
    public ObservableCollection<PackageRow> Packages { get; } = [];

    public bool CanEdit { get; } = session.User.Role == UserRole.Admin;

    [ObservableProperty] private string? _message;
    [ObservableProperty] private string? _error;

    [RelayCommand]
    private Task LoadAsync()
    {
        Error = null;
        return RunAsync(ReloadAsync);
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task ToggleAsync(PackageRow? row)
    {
        if (row is null)
            return Task.CompletedTask;
        Message = Error = null;
        return RunAsync(async () =>
        {
            await useCase.SetPackageEnabledAsync(session, row.Id, !row.IsEnabled);
            await ReloadAsync();
        });
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task ImportAsync()
    {
        Message = Error = null;
        return RunAsync(async () =>
        {
            if (await files.OpenPackageAsync() is not { } json)
                return;
            var package = await useCase.ImportAsync(session, json);
            Message = string.Format(CultureInfo.CurrentCulture, UiText.Packages_Imported, package.Name);
            await ReloadAsync();
        });
    }

    private async Task ReloadAsync()
    {
        var settings = await useCase.GetAsync(session);
        Packages.Clear();
        foreach (var package in settings.AllPackages)
            Packages.Add(new PackageRow(package.Id, PackageTexts.Name(package), PackageTexts.Description(package), package.Version) { IsEnabled = settings.EnabledPackages.Contains(package.Id) });
    }

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
#pragma warning disable CA1031 // Jeder Fehler wird als sichere Meldung gezeigt (UserMessages), nie mit Inhalten.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Error = UserMessages.For(ex);
        }
    }
}
