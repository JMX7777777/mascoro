using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Mascoro.Application.Settings;
using Mascoro.Presentation.Theming;

namespace Mascoro.UI.Theming;

/// <summary>
/// Phase 15c: schreibt die Farben der gewählten Palette als Pinsel in die App-Ressourcen (<c>Mascoro{Name}Brush</c>) und setzt die
/// Theme-Variante (Hell = Light, Dunkel = Dark, Warm = eigene Variante auf Basis von Light). Ansichten nutzen nur
/// <c>DynamicResource</c>, darum wechselt alles sofort. Bei „Automatisch“ folgt die Palette dem System, auch wenn es umschaltet.
/// </summary>
public sealed class ThemeService : IThemeService
{
    public static ThemeVariant WarmVariant { get; } = new("Warm", ThemeVariant.Light);

    private readonly IAppSettingsStore _store;
    private readonly Avalonia.Application _app;

    public ThemeService(IAppSettingsStore store, Avalonia.Application app)
    {
        _store = store;
        _app = app;
        Selected = store.Load().Style;
        _app.ActualThemeVariantChanged += (_, _) =>
        {
            if (Selected == AppStyle.Automatic)
                WriteResources();
        };
        Show();
    }

    public AppStyle Selected { get; private set; }

    public void Apply(AppStyle style)
    {
        Selected = style;
        Show();
        _store.Save(_store.Load() with { Style = style });
    }

    private void Show()
    {
        _app.RequestedThemeVariant = Selected switch
        {
            AppStyle.Light => ThemeVariant.Light,
            AppStyle.Dark => ThemeVariant.Dark,
            AppStyle.Warm => WarmVariant,
            _ => ThemeVariant.Default,
        };
        WriteResources();
    }

    private void WriteResources() => Write(_app, Palettes.For(Selected, _app.ActualThemeVariant == ThemeVariant.Dark));

    /// <summary>Schreibt eine Palette in die App-Ressourcen (auch als Grundausstattung, bevor ein Stil geladen ist).</summary>
    public static void Write(Avalonia.Application app, Palette palette)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(palette);
        var resources = app.Resources;
        foreach (var (name, value) in palette.Colors)
            resources[$"Mascoro{name}Brush"] = new SolidColorBrush(Color.Parse(value));
        resources["MascoroCardRadius"] = new CornerRadius(palette.CardRadius);
        resources["MascoroButtonRadius"] = new CornerRadius(palette.ButtonRadius);

        // FluentTheme-Akzent (Auswahl, Fokus, Akzent-Knöpfe) auf die Palette lenken.
        var accent = Color.Parse(palette.Accent);
        foreach (var key in new[] { "SystemAccentColor", "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3",
                                    "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3" })
            resources[key] = accent;
        var onAccent = new SolidColorBrush(Color.Parse(palette.OnAccent));
        foreach (var key in new[] { "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed" })
            resources[key] = onAccent;
    }
}
