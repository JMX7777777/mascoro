using Mascoro.Infrastructure.Semantic;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Semantic;

/// <summary>Nachfilter für Personen-Fundstellen des Modells: typische Fehlgriffe abfangen, Ränder säubern.</summary>
public sealed class PersonSpanFilterTests
{
    private static string? Refine(string text, string spanText, float score)
    {
        var start = text.IndexOf(spanText, StringComparison.Ordinal);
        var refined = PersonSpanFilter.Refine(text, new NerSpan(NerKind.Person, start, start + spanText.Length, score),
            singleWordThreshold: 0.95f, multiWordThreshold: 0.70f);
        return refined is { } r ? text[r.Start..r.End] : null;
    }

    [Theory]
    [InlineData("gez. M. Hoffmann", "gez")]            // Abkürzung, klein geschrieben
    [InlineData("Anwesend: Hr. Pfeiffer", "Hr")]       // Anrede-Kürzel
    [InlineData("Prüfer R. Kleinschmidt", "R")]        // Initiale allein identifiziert niemanden
    [InlineData("Gauß-Krüger-System", "Gauß")]         // Teil eines Bindestrich-Begriffs
    [InlineData("Das Venturi-Rohr", "Venturi")]
    public void Typical_misreadings_are_dropped(string text, string span)
    {
        Refine(text, span, 0.99f).Should().BeNull();
    }

    [Theory]
    [InlineData("Hr. Pfeiffer", ". Pfeiffer", "Pfeiffer")]
    [InlineData("Hallo Markus,", "Hallo Markus", "Markus")]
    [InlineData("Liebe Grüße, Magdalena", "Grüße, Magdalena", "Magdalena")]
    [InlineData("Frau Dr. Ulrike Sandmann (Recht)", "Dr. Ulrike Sandmann (", "Dr. Ulrike Sandmann")]
    public void Edges_are_trimmed_to_the_name(string text, string span, string expected)
    {
        Refine(text, span, 0.99f).Should().Be(expected);
    }

    [Theory]
    [InlineData("Rohrbruch vor Hausnummer 8.", "Rohrbruch", 0.92f, null)]   // ein Wort: hohe Sicherheit nötig
    [InlineData("Bitte Lisa fragen.", "Lisa", 0.99f, "Lisa")]
    [InlineData("Von Anna Brazek.", "Anna Brazek", 0.75f, "Anna Brazek")]   // zwei Wörter: geringere Schwelle
    [InlineData("Von Anna Brazek.", "Anna Brazek", 0.65f, null)]
    public void Single_words_need_more_certainty_than_full_names(string text, string span, float score, string? expected)
    {
        Refine(text, span, score).Should().Be(expected);
    }

    [Theory]
    [InlineData("Der Druck wird in Pascal angegeben.", "Pascal", null)]
    [InlineData("Widerstand von 12 Ohm gemessen", "Ohm", null)]
    [InlineData("Anschlussleistung 230 Volt", "Volt", null)]
    [InlineData("Bitte Rückruf an Pascal.", "Pascal", "Pascal")]   // Vorname bleibt geschützt
    [InlineData("Kunde Weber ruft an.", "Weber", "Weber")]
    public void Unit_names_after_a_number_or_in_are_not_people(string text, string span, string? expected)
    {
        Refine(text, span, 0.99f).Should().Be(expected);
    }

    [Fact]
    public void Double_names_and_genitive_stay_complete()
    {
        Refine("Gutachten Christina Albrecht-Kühn liegt vor", "Christina Albrecht-Kühn", 0.99f).Should().Be("Christina Albrecht-Kühn");
        Refine("Fotos von Mustafa Erdems Hausanschluss", "Mustafa Erdems", 0.99f).Should().Be("Mustafa Erdems");
    }
}
