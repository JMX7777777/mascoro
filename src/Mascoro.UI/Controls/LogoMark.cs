using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mascoro.UI.Controls;

/// <summary>
/// Phase 15c: das Mascoro-Logo — eine Stellwand mit drei Flügeln (Zickzack), in der Akzentfarbe des Stils. Der mittlere Flügel
/// ist heller, so wirkt die Wand gefaltet. Auch Quelle der App-Symbole (<see cref="Theming.AppIcons"/>).
/// </summary>
public sealed class LogoMark : Control
{
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<LogoMark, IBrush?>(nameof(Foreground));

    /// <summary>Flügel im 64×64-Raster mit gewölbter Oberkante und Füßen: links steigend, Mitte fallend, rechts steigend.</summary>
    private static readonly Geometry Outer = Geometry.Parse(
        "M6,21 Q13,4 22,15 L22,51 L6,55 Z M10,54 L13,53.3 L13,60 L10,60 Z M16,52.5 L19,51.8 L19,60 L16,60 Z " +
        "M42,21 Q49,4 58,15 L58,51 L42,55 Z M46,54 L49,53.3 L49,60 L46,60 Z M52,52.5 L55,51.8 L55,60 L52,60 Z");
    private static readonly Geometry Middle = Geometry.Parse(
        "M25,15 Q34,4 39,21 L39,55 L25,51 Z M28,51.8 L31,52.5 L31,60 L28,60 Z M33,53.3 L36,54 L36,60 L33,60 Z");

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
            context.DrawGeometry(brush, null, Outer);
            using (context.PushOpacity(0.6))
                context.DrawGeometry(brush, null, Middle);
        }
    }
}
