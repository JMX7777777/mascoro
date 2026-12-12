using System.Globalization;
using Mascoro.Presentation;
using Avalonia.Data.Converters;
using FluentIcons.Common;

namespace Mascoro.UI;

/// <summary>
/// Ordnet jedem Bereich ein Symbol aus der mitgelieferten Symbolschrift zu (FluentIcons, MIT).
/// Mitgeliefert statt Systemschrift, damit die Navigation auf Windows, macOS und Linux gleich aussieht.
/// </summary>
public sealed class SectionIconConverter : IValueConverter
{
    public static SectionIconConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        AppSection.Protect => Symbol.ShieldCheckmark,
        AppSection.Retrieve => Symbol.ArrowUndo,
        AppSection.History => Symbol.History,
        AppSection.Settings => Symbol.Settings,
        AppSection.Accounts => Symbol.People,
        AppSection.Audit => Symbol.DocumentBulletList,
        AppSection.Backup => Symbol.ArrowCounterclockwise,
        _ => null,
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
