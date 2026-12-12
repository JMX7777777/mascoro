using Mascoro.Application.Settings;

namespace Mascoro.Presentation.Theming;

/// <summary>Phase 15c: wendet einen Stil sofort auf die ganze Oberfläche an und speichert die Wahl.</summary>
public interface IThemeService
{
    AppStyle Selected { get; }

    void Apply(AppStyle style);
}
