using Avalonia.Controls;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using FluentAssertions;
using Mascoro.Application.Settings;
using Mascoro.Presentation.Theming;
using Mascoro.UI.Theming;

namespace Mascoro.UI.Tests;

/// <summary>Phase 15c — Stile wechseln sofort, Warm ist eine eigene Variante, die Wahl wird gespeichert.</summary>
public sealed partial class ThemeServiceTests
{
    private sealed class MemoryStore : IAppSettingsStore
    {
        public AppSettings Settings { get; set; } = new();
        public int Saves { get; private set; }
        public AppSettings Load() => Settings;
        public void Save(AppSettings settings) { Settings = settings; Saves++; }
    }

    private static Color Brush(string key) =>
        ((ISolidColorBrush)Avalonia.Application.Current!.Resources[key]!).Color;

    [AvaloniaFact]
    public void Applying_a_style_changes_the_brushes_at_once()
    {
        var theme = new ThemeService(new MemoryStore(), Avalonia.Application.Current!);

        theme.Apply(AppStyle.Warm);
        Brush("MascoroAccentBrush").Should().Be(Color.Parse(Palettes.Warm.Accent));
        Brush("MascoroBackgroundBrush").Should().Be(Color.Parse(Palettes.Warm.Background));
        Avalonia.Application.Current!.Resources["MascoroCardRadius"].Should().Be(new CornerRadius(Palettes.Warm.CardRadius));

        theme.Apply(AppStyle.Dark);
        Brush("MascoroAccentBrush").Should().Be(Color.Parse(Palettes.Dark.Accent));
        Avalonia.Application.Current.RequestedThemeVariant.Should().Be(ThemeVariant.Dark);
        theme.Selected.Should().Be(AppStyle.Dark);
    }

    [AvaloniaFact]
    public void Buttons_follow_the_palette_radius()
    {
        // Warm hat runde Knöpfe (999), Hell eckigere (Palette.ButtonRadius) — gilt für jeden Knopf der App.
        var button = new Button { Content = "x" };
        var window = new Window { Content = button };
        window.Show();
        var theme = new ThemeService(new MemoryStore(), Avalonia.Application.Current!);
        try
        {
            theme.Apply(AppStyle.Warm);
            button.CornerRadius.Should().Be(new CornerRadius(Palettes.Warm.ButtonRadius));

            theme.Apply(AppStyle.Light);
            button.CornerRadius.Should().Be(new CornerRadius(Palettes.Light.ButtonRadius));
        }
        finally
        {
            theme.Apply(AppStyle.Light);
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Warm_is_its_own_variant_based_on_light()
    {
        new ThemeService(new MemoryStore(), Avalonia.Application.Current!).Apply(AppStyle.Warm);

        var variant = Avalonia.Application.Current!.RequestedThemeVariant!;
        variant.Key.Should().Be("Warm");
        variant.InheritVariant.Should().Be(ThemeVariant.Light);
    }

    [AvaloniaFact]
    public void Applied_style_is_saved_and_restored()
    {
        var store = new MemoryStore { Settings = new AppSettings(AppStyle.Warm) };
        var theme = new ThemeService(store, Avalonia.Application.Current!);

        theme.Selected.Should().Be(AppStyle.Warm, "die gespeicherte Wahl gilt schon beim Start");
        Brush("MascoroAccentBrush").Should().Be(Color.Parse(Palettes.Warm.Accent));

        theme.Apply(AppStyle.Light);
        store.Settings.Style.Should().Be(AppStyle.Light);
        store.Saves.Should().Be(1);
    }

    [AvaloniaFact]
    public void Automatic_uses_the_system_variant()
    {
        new ThemeService(new MemoryStore(), Avalonia.Application.Current!).Apply(AppStyle.Automatic);

        Avalonia.Application.Current!.RequestedThemeVariant.Should().Be(ThemeVariant.Default);
        var expected = Avalonia.Application.Current.ActualThemeVariant == ThemeVariant.Dark ? Palettes.Dark : Palettes.Light;
        Brush("MascoroAccentBrush").Should().Be(Color.Parse(expected.Accent));
    }

    [GeneratedRegex("#[0-9A-Fa-f]{6,8}\b|SystemControl|SystemAccent")]
    private static partial Regex FixedColor();

    [Fact]
    public void Every_view_uses_only_palette_brushes()
    {
        var ui = Path.Combine(RepositoryRoot(), "src", "Mascoro.UI");
        var offenders = Directory.GetFiles(ui, "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Assets{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => File.ReadAllLines(f).Select((line, i) => (f, i, line)))
            .Where(x => FixedColor().IsMatch(x.line))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}: {x.line.Trim()}")
            .ToList();

        offenders.Should().BeEmpty("feste Farben wechseln beim Stil-Wechsel nicht mit");
    }

    internal static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Mascoro.sln")))
                return dir.FullName;
        }
        throw new InvalidOperationException("Mascoro.sln nicht gefunden.");
    }

    [AvaloniaFact]
    public void Choosing_a_style_keeps_the_chosen_language()
    {
        var store = new MemoryStore { Settings = new AppSettings(AppStyle.Light, AppLanguage.English) };

        new ThemeService(store, Avalonia.Application.Current!).Apply(AppStyle.Dark);

        store.Settings.Should().Be(new AppSettings(AppStyle.Dark, AppLanguage.English));
    }
}
