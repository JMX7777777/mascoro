using System.IO.Compression;
using System.Xml;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// Vorprüfung für Office-Dateien (DOCX/XLSX = ZIP-Archive mit XML), bevor sie geladen werden:
/// <list type="bullet">
/// <item>Angegebene entpackte Größe und Anzahl der Bestandteile — Schutz vor „ZIP-Bomben“ (threat-model.md D-02).
/// Lügt ein Archiv bei den Größen, bricht der .NET-ZIP-Leser beim Entpacken selbst ab.</item>
/// <item>Verschachtelungstiefe jedes XML-Teils (ohne Rekursion gemessen) — extrem tiefes XML würde beim Laden
/// einen Stapelüberlauf auslösen, der den ganzen Prozess sofort beendet (nicht abfangbar).</item>
/// <item>DTDs sind verboten (Schutz vor „Billion Laughs“ und externen Entitäten).</item>
/// </list>
/// </summary>
internal static class ZipGuard
{
    private const int MaxEntries = 10_000;

    /// <summary>Großzügig für echte Dokumente (verschachtelte Tabellen, Textfelder), weit unter der Stapelgrenze.</summary>
    internal const int MaxXmlDepth = 256;

    public static void EnsureWithinLimits(string filePath, FileEngineOptions options)
    {
        using var zip = ZipFile.OpenRead(filePath);
        EnsureWithinLimits(zip, options);
    }

    public static void EnsureWithinLimits(byte[] content, FileEngineOptions options)
    {
        using var zip = new ZipArchive(new MemoryStream(content, writable: false), ZipArchiveMode.Read);
        EnsureWithinLimits(zip, options);
    }

    private static void EnsureWithinLimits(ZipArchive zip, FileEngineOptions options)
    {
        if (zip.Entries.Count > MaxEntries)
            throw new DocumentProcessingException($"Die Datei enthält zu viele Bestandteile (über {MaxEntries:N0}).");

        long total = 0;
        foreach (var entry in zip.Entries)
        {
            total += entry.Length;
            if (total > options.MaxUncompressedBytes)
                throw new DocumentProcessingException(
                    $"Die Datei ist entpackt zu groß (über {options.MaxUncompressedBytes / 1024:N0} KiB) — möglicherweise eine ZIP-Bombe.");
        }

        foreach (var entry in zip.Entries.Where(IsXml))
            EnsureShallowXml(entry);
    }

    private static bool IsXml(ZipArchiveEntry entry) =>
        entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
        || entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)
        || entry.FullName.EndsWith(".vml", StringComparison.OrdinalIgnoreCase);

    private static void EnsureShallowXml(ZipArchiveEntry entry)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreWhitespace = true,
        };
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, settings);
        while (reader.Read())
        {
            if (reader.Depth > MaxXmlDepth)
                throw new DocumentProcessingException(
                    $"Die Datei ist zu tief verschachtelt (über {MaxXmlDepth} Ebenen) — möglicherweise präpariert.");
        }
    }
}
