using Mascoro.Core.Domain;

namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>Erwartete Fundstelle im Testkatalog.</summary>
public sealed record ExpectedEntity(EntityType Type, int Start, int End, string Value);

/// <summary>
/// Testkatalog-Schreibweise: „Prüfer ⟦Person|Hans Müller⟧, Tel. ⟦Phone|0231 12345⟧“.
/// Liefert den reinen Text und die erwarteten Fundstellen (Positionen im reinen Text).
/// </summary>
public sealed class AnnotatedText
{
    private AnnotatedText(string text, IReadOnlyList<ExpectedEntity> expected)
    {
        Text = text;
        Expected = expected;
    }

    public string Text { get; }
    public IReadOnlyList<ExpectedEntity> Expected { get; }

    public static AnnotatedText Parse(string annotated)
    {
        var text = new System.Text.StringBuilder();
        var expected = new List<ExpectedEntity>();
        var i = 0;
        while (i < annotated.Length)
        {
            var open = annotated.IndexOf('⟦', i);
            if (open < 0)
            {
                text.Append(annotated, i, annotated.Length - i);
                break;
            }

            text.Append(annotated, i, open - i);
            var bar = annotated.IndexOf('|', open);
            var close = annotated.IndexOf('⟧', open);
            if (bar < 0 || close < 0 || bar > close)
                throw new FormatException($"Fehlerhafte Markierung ab Position {open}: {annotated}");

            var type = Enum.Parse<EntityType>(annotated[(open + 1)..bar]);
            var value = annotated[(bar + 1)..close];
            expected.Add(new ExpectedEntity(type, text.Length, text.Length + value.Length, value));
            text.Append(value);
            i = close + 1;
        }

        return new AnnotatedText(text.ToString(), expected);
    }

    public override string ToString() => Text;
}
