using System.Globalization;
using Avalonia.Data.Converters;
using Mascoro.Core.Domain;
using Mascoro.Presentation;

namespace Mascoro.UI;

/// <summary>Zeigt eine Rolle mit ihrem Alltagsnamen (Admin / Bearbeiter / Nur lesen).</summary>
public sealed class RoleTitleConverter : IValueConverter
{
    public static RoleTitleConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is UserRole role ? RoleTitles.For(role) : value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
