using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Mascoro.UI;

/// <summary>Phase 15c: Paletten-Farbe (<c>#RRGGBB</c>) → Pinsel, für die Vorschau-Kacheln der Stile.</summary>
public sealed class HexBrushConverter : IValueConverter
{
    public static HexBrushConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string hex && Color.TryParse(hex, out var color) ? new SolidColorBrush(color) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Rundung als Zahl → <see cref="Avalonia.CornerRadius"/> (höchstens halbe Kachelhöhe sieht „ganz rund“ aus).</summary>
public sealed class RadiusConverter : IValueConverter
{
    public static RadiusConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double radius ? new Avalonia.CornerRadius(Math.Min(radius, 48)) : new Avalonia.CornerRadius(0);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
