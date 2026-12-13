using System.Globalization;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// Excel (XLSX): alle Tabellenblätter in Arbeitsmappen-Reihenfolge — auch versteckte (sie können
/// Personendaten enthalten). Pro Blatt: Blattname, dann Zeilen mit Tabulator zwischen den Zellen.
/// Datumszellen werden als Datum ausgegeben (ISO 8601), nicht als Excel-Seriennummer.
/// Zellkommentare gehören nicht zum Text (entfernt der MetaSanitizer).
/// </summary>
internal sealed partial class XlsxTextExtractor : ITextExtractor
{
    public string FormatName => "XLSX";

    public IReadOnlyList<string> Extensions { get; } = [".xlsx"];

    public void Extract(byte[] content, TextCollector text, FileEngineOptions options, CancellationToken cancellationToken)
    {
        ZipGuard.EnsureWithinLimits(content, options);

        using var doc = SpreadsheetDocument.Open(new MemoryStream(content, writable: false), isEditable: false, OpenXmlLimits.Settings(options));
        var workbook = doc.WorkbookPart ?? throw new InvalidDataException("Keine Arbeitsmappe.");
        var sharedStrings = workbook.SharedStringTablePart?.SharedStringTable?
            .Elements<SharedStringItem>().Select(ItemText).ToArray() ?? [];
        var dateStyles = DateStyleIndexes(workbook.WorkbookStylesPart?.Stylesheet);

        foreach (var sheet in workbook.Workbook?.Sheets?.Elements<Sheet>() ?? [])
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (sheet.Id?.Value is not { } id || workbook.GetPartById(id) is not WorksheetPart part)
                continue;

            text.Append(sheet.Name?.Value);
            foreach (var row in part.Worksheet?.Descendants<Row>() ?? [])
            {
                text.NewLine();
                foreach (var cell in row.Elements<Cell>())
                {
                    text.Append(CellText(cell, sharedStrings, dateStyles));
                    text.Tab();
                }
            }
            text.BlankLine();
        }
    }

    private static string ItemText(DocumentFormat.OpenXml.OpenXmlElement item) =>
        string.Concat(item.Descendants<Text>().Where(t => t.Parent is not PhoneticRun).Select(t => t.Text));

    private static string? CellText(Cell cell, string[] sharedStrings, HashSet<uint> dateStyles)
    {
        var raw = cell.CellValue?.Text;
        var type = cell.DataType?.Value;

        if (type == CellValues.InlineString)
            return cell.InlineString is null ? null : ItemText(cell.InlineString);
        if (raw is null)
            return null;
        if (type == CellValues.SharedString)
            return int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var i) && i < sharedStrings.Length
                ? sharedStrings[i]
                : throw new InvalidDataException("Verweis auf nicht vorhandenen Text.");
        if (type == CellValues.Boolean)
            return raw == "1" ? "TRUE" : "FALSE";
        if ((type is null || type == CellValues.Number)
            && cell.StyleIndex?.Value is { } style && dateStyles.Contains(style)
            && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial))
            return FormatDate(serial) ?? raw;
        return raw;
    }

    private static string? FormatDate(double serial)
    {
        if (serial is < 0 or > 2958465) // gültiger Excel-Bereich bis 9999-12-31
            return null;
        var value = DateTime.FromOADate(serial);
        return value.TimeOfDay == TimeSpan.Zero
            ? value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>Indizes der Zellformate, die ein Datum/eine Uhrzeit darstellen (eingebaut oder eigenes Format).</summary>
    private static HashSet<uint> DateStyleIndexes(Stylesheet? styles)
    {
        var result = new HashSet<uint>();
        if (styles?.CellFormats is null)
            return result;

        var customDateFormats = styles.NumberingFormats?.Elements<NumberingFormat>()
            .Where(f => f.NumberFormatId?.Value is not null && IsDateFormatCode(f.FormatCode?.Value))
            .Select(f => f.NumberFormatId!.Value)
            .ToHashSet() ?? [];

        uint index = 0;
        foreach (var format in styles.CellFormats.Elements<CellFormat>())
        {
            var id = format.NumberFormatId?.Value ?? 0;
            if (id is >= 14 and <= 22 or >= 45 and <= 47 || customDateFormats.Contains(id))
                result.Add(index);
            index++;
        }
        return result;
    }

    private static bool IsDateFormatCode(string? code)
    {
        if (string.IsNullOrEmpty(code))
            return false;
        var withoutLiterals = LiteralsAndSections().Replace(code, string.Empty);
        return withoutLiterals.IndexOfAny(['d', 'D', 'y', 'Y', 'h', 'H']) >= 0;
    }

    [GeneratedRegex("\"[^\"]*\"|\\[[^\\]]*\\]|\\\\.")]
    private static partial Regex LiteralsAndSections();
}
