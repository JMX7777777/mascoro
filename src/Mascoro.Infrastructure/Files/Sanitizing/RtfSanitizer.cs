using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files.Extraction;

namespace Mascoro.Infrastructure.Files.Sanitizing;

/// <summary>
/// RTF: entfernt Dokumentinfo (\info: Autor, Bearbeiter, Zeiten), Erzeuger-Programm, Revisions-Autorentabelle,
/// Kommentare, Dokumentvariablen sowie Revisions-IDs (\rsid…) und Revisionsmarken (\revauth…, \revdttm…).
/// Dateien mit gelöschtem Text der Änderungsverfolgung (\deleted) werden abgelehnt — der gelöschte Text
/// stünde sonst weiter in der Datei (Fail-Closed; Änderungen bitte vorher in der Textverarbeitung annehmen).
/// Arbeitet ohne Rekursion; Steuerzeichen-Maskierungen (\\, \{, \') werden korrekt berücksichtigt.
/// </summary>
internal sealed class RtfSanitizer : IFormatSanitizer
{
    private static readonly Dictionary<string, string> RemovedGroups = new(StringComparer.Ordinal)
    {
        ["info"] = "rtf:info",
        ["generator"] = "rtf:generator",
        ["revtbl"] = "rtf:revision-table",
        ["rsidtbl"] = "rtf:revision-ids",
        ["userprops"] = "rtf:document-variables",
        ["docvar"] = "rtf:document-variables",
        ["atnid"] = "rtf:comments",
        ["atnauthor"] = "rtf:comments",
        ["atndate"] = "rtf:comments",
        ["atnicn"] = "rtf:comments",
        ["atnparent"] = "rtf:comments",
        ["atnref"] = "rtf:comments",
        ["atntime"] = "rtf:comments",
        ["annotation"] = "rtf:comments",
        ["atrfstart"] = "rtf:comments",
        ["atrfend"] = "rtf:comments",
    };

    private static readonly Dictionary<string, string> RemovedWords = new(StringComparer.Ordinal)
    {
        ["rsid"] = "rtf:revision-ids", ["rsidroot"] = "rtf:revision-ids", ["insrsid"] = "rtf:revision-ids",
        ["charrsid"] = "rtf:revision-ids", ["pararsid"] = "rtf:revision-ids", ["sectrsid"] = "rtf:revision-ids",
        ["tblrsid"] = "rtf:revision-ids", ["delrsid"] = "rtf:revision-ids", ["styrsid"] = "rtf:revision-ids",
        ["revauth"] = "rtf:revision-marks", ["revauthdel"] = "rtf:revision-marks", ["revdttm"] = "rtf:revision-marks",
        ["revdttmdel"] = "rtf:revision-marks", ["crauth"] = "rtf:revision-marks", ["crdate"] = "rtf:revision-marks",
        ["chatn"] = "rtf:comments",
    };

    public string FormatName => "RTF";

    public IReadOnlyList<string> Extensions { get; } = [".rtf"];

    public void Sanitize(string workingCopy, ISet<string> removed, FileEngineOptions options, CancellationToken cancellationToken)
    {
        var rtf = Encoding.Latin1.GetString(File.ReadAllBytes(workingCopy));
        if (!rtf.StartsWith(@"{\rtf", StringComparison.Ordinal))
            throw new InvalidDataException("Keine RTF-Datei.");

        var output = new StringBuilder(rtf.Length);
        // Endete das zuletzt kopierte Steuerwort ohne Leerzeichen (z. B. "\pard\insrsid1 Text"), braucht es nach
        // dem Entfernen des Folgeworts ein Trennzeichen — sonst verschmilzt es mit dem Text ("\pardText").
        var needsDelimiter = false;
        var depth = 0;
        var pos = 0;
        while (pos < rtf.Length)
        {
            if ((pos & 0xFFFF) == 0)
                cancellationToken.ThrowIfCancellationRequested();

            var c = rtf[pos];
            if (!(c == '\\' && pos + 1 < rtf.Length && char.IsAsciiLetter(rtf[pos + 1])))
                needsDelimiter = false;
            if (c == '{')
            {
                if (GroupKeyword(rtf, pos) is { } keyword && RemovedGroups.TryGetValue(keyword, out var key))
                {
                    removed.Add(key);
                    pos = EndOfGroup(rtf, pos);
                    continue;
                }
                if (++depth > RtfTextExtractor.MaxDepth)
                    throw new DocumentProcessingException($"Die RTF-Datei ist zu tief verschachtelt (über {RtfTextExtractor.MaxDepth} Ebenen).");
                output.Append(c);
                pos++;
            }
            else if (c == '}')
            {
                depth--;
                output.Append(c);
                pos++;
            }
            else if (c == '\\' && pos + 1 < rtf.Length && char.IsAsciiLetter(rtf[pos + 1]))
            {
                var end = EndOfControlWord(rtf, pos, out var word, out var parameter);
                if (word == "deleted" && parameter != "0")
                    throw new DocumentProcessingException(
                        "Die RTF-Datei enthält gelöschten Text der Änderungsverfolgung. Bitte die Änderungen zuerst annehmen.");
                if (RemovedWords.TryGetValue(word, out var wordKey))
                {
                    removed.Add(wordKey);
                    if (needsDelimiter && end < rtf.Length && rtf[end] != '\\' && rtf[end] != '{' && rtf[end] != '}')
                    {
                        output.Append(' ');
                        needsDelimiter = false;
                    }
                }
                else
                {
                    output.Append(rtf, pos, end - pos);
                    needsDelimiter = rtf[end - 1] != ' ';
                }
                pos = end;
                continue;
            }
            else if (c == '\\')
            {
                // Steuerzeichen: \' hat zwei Hex-Ziffern, alle anderen genau ein Zeichen.
                var length = pos + 1 < rtf.Length && rtf[pos + 1] == '\'' ? 4 : 2;
                length = Math.Min(length, rtf.Length - pos);
                output.Append(rtf, pos, length);
                pos += length;
            }
            else
            {
                output.Append(c);
                pos++;
            }
        }

        if (depth != 0)
            throw new InvalidDataException("RTF-Datei ist unvollständig (unausgeglichene Klammern).");

        File.WriteAllBytes(workingCopy, Encoding.Latin1.GetBytes(output.ToString()));
    }

    /// <summary>Erstes Steuerwort einer Gruppe, auch hinter \* (z. B. „{\*\generator …}“ → „generator“).</summary>
    private static string? GroupKeyword(string rtf, int open)
    {
        var pos = open + 1;
        if (rtf.AsSpan(pos).StartsWith(@"\*"))
            pos += 2;
        while (pos < rtf.Length && rtf[pos] is ' ' or '\r' or '\n')
            pos++;
        if (pos + 1 >= rtf.Length || rtf[pos] != '\\' || !char.IsAsciiLetter(rtf[pos + 1]))
            return null;
        EndOfControlWord(rtf, pos, out var word, out _);
        return word;
    }

    private static int EndOfControlWord(string rtf, int backslash, out string word, out string parameter)
    {
        var pos = backslash + 1;
        var start = pos;
        while (pos < rtf.Length && char.IsAsciiLetter(rtf[pos]) && pos - start < 32)
            pos++;
        word = rtf[start..pos];

        var paramStart = pos;
        if (pos < rtf.Length && (rtf[pos] == '-' || char.IsAsciiDigit(rtf[pos])))
        {
            pos++;
            while (pos < rtf.Length && char.IsAsciiDigit(rtf[pos]) && pos - paramStart < 11)
                pos++;
        }
        parameter = rtf[paramStart..pos];

        if (pos < rtf.Length && rtf[pos] == ' ')
            pos++;
        return pos;
    }

    /// <summary>Position direkt hinter der schließenden Klammer der Gruppe (ohne Rekursion).</summary>
    private static int EndOfGroup(string rtf, int open)
    {
        var depth = 0;
        for (var pos = open; pos < rtf.Length; pos++)
        {
            switch (rtf[pos])
            {
                case '\\':
                    pos += pos + 1 < rtf.Length && rtf[pos + 1] == '\'' ? 3 : 1;
                    break;
                case '{':
                    depth++;
                    break;
                case '}':
                    if (--depth == 0)
                        return pos + 1;
                    break;
            }
        }
        throw new InvalidDataException("RTF-Datei ist unvollständig (fehlende schließende Klammer).");
    }
}
