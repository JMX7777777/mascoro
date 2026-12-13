using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mascoro.UI.Controls;

/// <summary>
/// Das Mascoro-Logo — eine Augenmaske (seit 1.2.1; vorher eine Stellwand aus der Zeit als „Paravent“), einfarbig in der
/// Akzentfarbe des Stils, die Augen sind durchsichtig. Auch Quelle der App-Symbole (<see cref="Theming.AppIcons"/>).
/// </summary>
public sealed class LogoMark : Control
{
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<LogoMark, IBrush?>(nameof(Foreground));

    /// <summary>Maske im 64×64-Raster: Außenform mit Nasenbogen, zwei Augen (7 × 4,5) als Löcher über die Füllregel EvenOdd.</summary>
    private static readonly Geometry Mask = Geometry.Parse(
        "F0 M4,28 C4,19 14,17 22,19 C27,20 29,23 32,23 C35,23 37,20 42,19 C50,17 60,19 60,28 " +
        "C60,39 50,47 42,45 C37,44 35,39 32,39 C29,39 27,44 22,45 C14,47 4,39 4,28 Z " +
        "M12,30 A7,4.5 0 1 0 26,30 A7,4.5 0 1 0 12,30 Z M38,30 A7,4.5 0 1 0 52,30 A7,4.5 0 1 0 38,30 Z");

    static LogoMark() => AffectsRender<LogoMark>(ForegroundProperty);

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Foreground is { } brush)
            Draw(context, Math.Min(Bounds.Width, Bounds.Height), brush);
    }

    /// <summary>Zeichnet das Logo in ein Quadrat der Kantenlänge <paramref name="size"/>.</summary>
    public static void Draw(DrawingContext context, double size, IBrush brush)
    {
        ArgumentNullException.ThrowIfNull(context);
        using (context.PushTransform(Matrix.CreateScale(size / 64, size / 64)))
        {
            context.DrawGeometry(brush, null, Mask);
        }
    }
}
