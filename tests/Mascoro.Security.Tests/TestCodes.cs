using Mascoro.Core.Domain;

namespace Mascoro.Security.Tests;

/// <summary>Eindeutige Platzhalter-Codes für Tests — fortlaufend statt zufällig, damit kein Test durch einen Zufallstreffer wackelt.</summary>
internal static class TestCodes
{
    private static int _next;

    public static string Next()
    {
        var n = Interlocked.Increment(ref _next);
        return string.Create(PlaceholderFormat.CodeLength, n, static (span, value) =>
        {
            for (var i = span.Length - 1; i >= 0; i--, value /= PlaceholderFormat.CodeAlphabet.Length)
                span[i] = PlaceholderFormat.CodeAlphabet[value % PlaceholderFormat.CodeAlphabet.Length];
        });
    }

    /// <summary>Gültiger Platzhalter mit eigenem Code.</summary>
    public static string Placeholder(EntityType type = EntityType.Person) => PlaceholderFormat.Create(PlaceholderFormat.Label(type), 1, Next());
}
