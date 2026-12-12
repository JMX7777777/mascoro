using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// Vorprüfung für PDFs, bevor PdfPig/PDFsharp sie verarbeiten. Beide Bibliotheken lesen verschachtelte
/// Strukturen rekursiv — extrem tiefe Verschachtelung ([[[[…]]]] oder &lt;&lt;&lt;&lt;…&gt;&gt;&gt;&gt;) löst einen
/// Stapelüberlauf aus, der den ganzen Prozess sofort beendet (nicht abfangbar).
/// Geprüft werden (ohne Rekursion): die Dateistruktur selbst, unkomprimierte und FlateDecode-komprimierte
/// Text-Streams (Seiteninhalte, Objekt-Streams, Formulare, CMaps). Dabei wird die entpackte Gesamtgröße
/// begrenzt (Schutz vor „Kompressionsbomben“).
/// Nicht prüfbar (Restrisiko, siehe Phasenbericht): Binär-Streams (Bilder, Schriften), seltene Filter
/// (LZW/ASCII85/…), sowie Verschachtelung über Objektverweise (z. B. extrem tiefe Seitenbäume).
/// </summary>
internal static partial class PdfStructureGuard
{
    internal const int MaxDepth = 256;

    public static void EnsureSafe(byte[] pdf, FileEngineOptions options)
    {
        var budget = options.MaxUncompressedBytes;
        Scan(pdf, options, ref budget, allowStreams: true);
    }

    private static void Scan(ReadOnlySpan<byte> data, FileEngineOptions options, ref long budget, bool allowStreams)
    {
        var depth = 0;
        var dictionaryStarts = new Stack<int>();
        var lastDictionary = (Start: -1, End: -1);

        for (var i = 0; i < data.Length; i++)
        {
            switch (data[i])
            {
                case (byte)'%':
                    while (i + 1 < data.Length && data[i + 1] is not ((byte)'\r' or (byte)'\n'))
                        i++;
                    break;
                case (byte)'(':
                    i = EndOfLiteralString(data, i);
                    break;
                case (byte)'<' when i + 1 < data.Length && data[i + 1] == (byte)'<':
                    Enter(ref depth);
                    dictionaryStarts.Push(i);
                    i++;
                    break;
                case (byte)'<':
                    while (i + 1 < data.Length && data[i + 1] != (byte)'>')
                        i++;
                    i++;
                    break;
                case (byte)'>' when i + 1 < data.Length && data[i + 1] == (byte)'>':
                    depth = Math.Max(0, depth - 1);
                    if (dictionaryStarts.Count > 0)
                        lastDictionary = (dictionaryStarts.Pop(), i + 2);
                    i++;
                    break;
                case (byte)'[':
                    Enter(ref depth);
                    break;
                case (byte)']':
                    depth = Math.Max(0, depth - 1);
                    break;
                case (byte)'s' when allowStreams && IsStreamKeyword(data, i):
                    var dictionary = lastDictionary.End is > 0 && lastDictionary.End <= i
                        ? Encoding.Latin1.GetString(data[lastDictionary.Start..lastDictionary.End])
                        : string.Empty;
                    i = CheckStream(data, i, dictionary, options, ref budget);
                    break;
            }
        }
    }

    private static void Enter(ref int depth)
    {
        if (++depth > MaxDepth)
            throw new DocumentProcessingException(
                $"Die PDF-Datei ist zu tief verschachtelt (über {MaxDepth} Ebenen) — möglicherweise präpariert.");
    }

    private static int EndOfLiteralString(ReadOnlySpan<byte> data, int open)
    {
        var nesting = 0;
        for (var i = open; i < data.Length; i++)
        {
            switch (data[i])
            {
                case (byte)'\\':
                    i++;
                    break;
                case (byte)'(':
                    nesting++;
                    break;
                case (byte)')':
                    if (--nesting == 0)
                        return i;
                    break;
            }
        }
        return data.Length;
    }

    private static bool IsStreamKeyword(ReadOnlySpan<byte> data, int i) =>
        data[i..].StartsWith("stream"u8)
        && (i == 0 || data[i - 1] is (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t' or (byte)'>')
        && i + 6 < data.Length && data[i + 6] is (byte)'\r' or (byte)'\n';

    /// <summary>Prüft den Inhalt eines Streams (falls Text) und liefert die Position hinter „endstream“.</summary>
    private static int CheckStream(ReadOnlySpan<byte> data, int keyword, string dictionary, FileEngineOptions options, ref long budget)
    {
        var start = keyword + 6;
        if (start < data.Length && data[start] == (byte)'\r')
            start++;
        if (start < data.Length && data[start] == (byte)'\n')
            start++;

        var endOffset = data[start..].IndexOf("endstream"u8);
        var end = endOffset < 0 ? data.Length : start + endOffset;
        var content = data[start..end];

        if (!IsBinary(dictionary))
        {
            var filters = Filters().Matches(dictionary).Select(m => m.Groups[1].Value).ToList();
            if (filters.Count == 0)
                Scan(content, options, ref budget, allowStreams: false);
            else if (filters is ["FlateDecode" or "Fl"] && !dictionary.Contains("/Predictor", StringComparison.Ordinal))
                Scan(Inflate(content, ref budget, options), options, ref budget, allowStreams: false);
            // Andere Filter: nicht prüfbar → Restrisiko (dokumentiert).
        }

        return endOffset < 0 ? data.Length : end + "endstream".Length - 1;
    }

    private static bool IsBinary(string dictionary) => BinaryStream().IsMatch(dictionary);

    private static byte[] Inflate(ReadOnlySpan<byte> compressed, ref long budget, FileEngineOptions options)
    {
        try
        {
            using var input = new ZLibStream(new MemoryStream(compressed.ToArray()), CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = input.Read(buffer)) > 0)
            {
                budget -= read;
                if (budget < 0)
                    throw new DocumentProcessingException(
                        $"Die PDF-Datei ist entpackt zu groß (über {options.MaxUncompressedBytes / 1024:N0} KiB) — möglicherweise eine Kompressionsbombe.");
                output.Write(buffer, 0, read);
            }
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            // Beschädigter Stream: Die Bibliotheken entscheiden selbst (Fehler → Fail-Closed in der FileEngine).
            return [];
        }
    }

    // Filter-Namen im Stream-Wörterbuch: "/Filter /FlateDecode" oder "/Filter [/A85 /FlateDecode]".
    [GeneratedRegex(@"(?<=/Filter\s*(?:\[[^\]]*)?)/(\w+)")]
    private static partial Regex Filters();

    // Binäre Streams (Bilder, Schriften, eingebettete Dateien, ICC-Profile, Funktionen, Querverweise) — nicht als Text prüfbar.
    [GeneratedRegex(@"/Subtype\s*/(Image|Type1C|CIDFontType0C|OpenType|XML)\b|/Length[123]\b|/Type\s*/(EmbeddedFile|XRef|Metadata)\b|/FunctionType\b|/N\s+\d")]
    private static partial Regex BinaryStream();
}
