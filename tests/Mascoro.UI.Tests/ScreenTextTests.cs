using System.Text.RegularExpressions;
using FluentAssertions;

namespace Mascoro.UI.Tests;

/// <summary>
/// Phase 15c — alle Bildschirmtexte stehen in <c>UiText.resx</c> (eine Stelle für Sprache und Wortwahl). In den Ansichten
/// stehen Texte nur als <c>{x:Static …}</c> oder <c>{Binding …}</c>; erlaubt sind reine Ziffern und Satzzeichen („1“, „·“).
/// </summary>
public sealed partial class ScreenTextTests
{
    [GeneratedRegex("""\b(Text|Content|PlaceholderText|ToolTip\.Tip|Title|Header|Watermark)="(?<value>[^"]*)" """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex TextAttribute();

    [Fact]
    public void Views_contain_no_fixed_text()
    {
        var ui = Path.Combine(ThemeServiceTests.RepositoryRoot(), "src", "Mascoro.UI");
        var offenders = Directory.GetFiles(ui, "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => File.ReadAllLines(f).Select((line, i) => (File: f, Line: i + 1, Text: line)))
            .SelectMany(x => TextAttribute().Matches(x.Text).Select(m => (x.File, x.Line, Value: m.Groups["value"].Value)))
            .Where(x => !x.Value.StartsWith('{') && x.Value.Any(char.IsLetter))
            .Select(x => $"{Path.GetFileName(x.File)}:{x.Line}: „{x.Value}“")
            .ToList();

        offenders.Should().BeEmpty("Texte gehören nach UiText.resx");
    }
}
