using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using FluentAssertions;
using Mascoro.Presentation;
using Mascoro.UI.Controls;

namespace Mascoro.UI.Tests;

/// <summary>Phase 15c — Markierungen sind abgesetzt; der Tooltip zeigt das Original, ohne Original gibt es keinen.</summary>
public sealed class MarkedTextBlockTests
{
    private static List<Border> Marks(MarkedTextBlock block) =>
        block.Inlines!.OfType<InlineUIContainer>().Select(c => (Border)c.Child).ToList();

    [AvaloniaFact]
    public void Mark_tooltip_shows_the_original()
    {
        var block = new MarkedTextBlock
        {
            Segments = [new("Prüfer ", null, null), new("[Person 1 · K7Q2]", "Person 1", "Petra Wennekamp"), new(".", null, null)],
        };
        var window = new Window { Content = block };
        window.Show();

        var mark = Marks(block).Single();
        ((TextBlock)mark.Child!).Text.Should().Be("Person 1", "die Markierung zeigt die lesbare Bezeichnung, nicht den Code");
        ToolTip.GetTip(mark).Should().Be("Petra Wennekamp");
        block.Inlines!.OfType<Run>().Select(r => r.Text).Should().Equal("Prüfer ", ".");
    }

    [AvaloniaFact]
    public void Marks_without_original_have_no_tooltip_and_clearing_removes_everything()
    {
        var block = new MarkedTextBlock { Segments = [new("[Person 1 · K7Q2]", "Person 1", null)] };

        ToolTip.GetTip(Marks(block).Single()).Should().BeNull();

        block.Segments = [];
        block.Inlines!.Should().BeEmpty("nach „Neues Dokument“ bleibt kein Original im Fenster");
    }

    [AvaloniaFact]
    public void Real_values_show_their_mark_as_tooltip_and_use_the_success_colour()
    {
        // Zurückholen, rechte Seite: der echte Wert steht im Text, beim Überfahren sieht man, welche Markierung er war.
        var block = new MarkedTextBlock { RealValues = true, Segments = [new("Petra Wollny", "Person 1", "Petra Wollny")] };
        var window = new Window { Content = block };
        window.Show();

        var mark = Marks(block).Single();
        ((TextBlock)mark.Child!).Text.Should().Be("Petra Wollny");
        ToolTip.GetTip(mark).Should().Be("Person 1");
        mark.Background.Should().Be(window.FindResource("MascoroSuccessBackgroundBrush"));
    }
}
