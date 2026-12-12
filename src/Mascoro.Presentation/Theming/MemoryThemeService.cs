using Mascoro.Application.Settings;

namespace Mascoro.Presentation.Theming;

/// <summary>Ohne Oberfläche (Tests, Container-Prüfung): merkt sich die Wahl nur im Speicher.</summary>
public sealed class MemoryThemeService : IThemeService
{
    public AppStyle Selected { get; private set; } = AppStyle.Automatic;

    public void Apply(AppStyle style) => Selected = style;
}
