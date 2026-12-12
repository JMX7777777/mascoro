using System.Text;

namespace Mascoro.Infrastructure.Tests.Ocr;

/// <summary>Künstliche Scans mit bekanntem Text (erzeugt von Fixtures/generate_fixtures.py).</summary>
internal static class OcrFixtures
{
    public static readonly string[] Images =
    [
        "pruefprotokoll_300dpi.png", "kundenbrief_scan.jpg", "stoerungsmeldung_schreibmaschine.png",
        "formular.bmp", "wartungsbericht_2seiten.tif",
    ];

    public static string Path(string file) => System.IO.Path.Combine(AppContext.BaseDirectory, "Ocr", "Fixtures", file);

    public static string ExpectedText(string imageFile) =>
        File.ReadAllText(Path(System.IO.Path.ChangeExtension(imageFile, ".txt")), Encoding.UTF8);

    /// <summary>
    /// Zeichengenauigkeit = 1 − (Levenshtein-Abstand / Länge des Originals). Leerraum zählt als ein Leerzeichen,
    /// weil Zeilenumbrüche und Leerzeilen für die Anonymisierung keine Rolle spielen.
    /// </summary>
    public static double CharacterAccuracy(string expected, string actual)
    {
        var a = Normalize(expected);
        var b = Normalize(actual);
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
            previous[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (previous, current) = (current, previous);
        }
        return Math.Max(0, 1.0 - (double)previous[b.Length] / a.Length);
    }

    private static string Normalize(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
