using Mascoro.Core.Domain;

namespace Mascoro.Infrastructure.Detection.Dsgvo;

/// <summary>
/// Tabellen und CSV (Trennzeichen ; Tabulator |): Steht über einer Spalte „Name“, „Telefon“, „Straße“ …,
/// gelten die Zellen darunter als entsprechende Angabe — auch ohne Anrede oder Vornamenliste
/// („Name;Vorname\nWiegand;Corinna“). Die Tabelle endet an einer Leerzeile oder wenn die Spaltenzahl nicht mehr passt.
/// </summary>
internal sealed class TableRecognizer : Recognizer
{
    private static readonly char[] Delimiters = [';', '\t', '|'];

    private static readonly (string Header, EntityType Type)[] Columns =
    [
        ("name", EntityType.Person), ("vorname", EntityType.Person), ("nachname", EntityType.Person),
        ("familienname", EntityType.Person), ("prüfer", EntityType.Person), ("monteur", EntityType.Person),
        ("techniker", EntityType.Person), ("mitarbeiter", EntityType.Person), ("ansprechpartner", EntityType.Person),
        ("kunde", EntityType.Person), ("kundin", EntityType.Person), ("bearbeiter", EntityType.Person),
        ("verantwortlich", EntityType.Person), ("eigentümer", EntityType.Person), ("mieter", EntityType.Person),
        ("ableser", EntityType.Person), ("fahrer", EntityType.Person), ("teilnehmer", EntityType.Person),
        ("unterschrift", EntityType.Person), ("melder", EntityType.Person), ("sachverständiger", EntityType.Person),
        ("telefon", EntityType.Phone), ("tel", EntityType.Phone), ("tel.", EntityType.Phone), ("mobil", EntityType.Phone),
        ("handy", EntityType.Phone), ("fax", EntityType.Phone), ("rufnummer", EntityType.Phone),
        ("straße", EntityType.Address), ("strasse", EntityType.Address), ("str.", EntityType.Address),
        ("anschrift", EntityType.Address), ("adresse", EntityType.Address), ("ort", EntityType.Address),
        ("wohnort", EntityType.Address), ("plz", EntityType.Address), ("hausnummer", EntityType.Address),
        ("e-mail", EntityType.Email), ("email", EntityType.Email), ("mail", EntityType.Email),
        ("geburtsdatum", EntityType.DateOfBirth), ("geb.-datum", EntityType.DateOfBirth), ("geboren", EntityType.DateOfBirth),
        ("iban", EntityType.Iban), ("kundennummer", EntityType.CustomerNumber), ("kd.-nr.", EntityType.CustomerNumber),
        ("vertragskonto", EntityType.CustomerNumber), ("zählpunkt", EntityType.CustomerNumber),
        ("zählernummer", EntityType.AssetSerial), ("steuer-id", EntityType.TaxId),
    ];

    public override IEnumerable<Candidate> Find(string text, CancellationToken cancellationToken)
    {
        var lines = Lines(text);
        for (var l = 0; l < lines.Count; l++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (start, length) = lines[l];
            var line = text.Substring(start, length);
            var delimiter = Delimiters.FirstOrDefault(line.Contains);
            if (delimiter == default)
                continue;

            var headers = Split(text, start, length, delimiter);
            var types = headers.Select(h => TypeOf(text.Substring(h.Start, h.Length))).ToList();
            if (types.All(t => t is null))
                continue;

            // Folgezeilen mit gleicher Spaltenzahl
            var row = l + 1;
            for (; row < lines.Count; row++)
            {
                var cells = Split(text, lines[row].Start, lines[row].Length, delimiter);
                if (lines[row].Length == 0 || cells.Count != headers.Count)
                    break;

                for (var c = 0; c < cells.Count; c++)
                {
                    if (types[c] is { } type && cells[c].Length > 0)
                        yield return new Candidate(type, cells[c].Start, cells[c].Start + cells[c].Length, 2);
                }
            }
            l = row - 1;
        }
    }

    private static EntityType? TypeOf(string header)
    {
        var h = header.Trim().TrimEnd(':').ToLowerInvariant();
        foreach (var (name, type) in Columns)
        {
            if (h == name || h.StartsWith(name + " ", StringComparison.Ordinal) || h.StartsWith(name + "/", StringComparison.Ordinal))
                return type;
        }
        return null;
    }

    private static List<(int Start, int Length)> Lines(string text)
    {
        var lines = new List<(int, int)>();
        var start = 0;
        for (var i = 0; i <= text.Length; i++)
        {
            if (i == text.Length || text[i] == '\n')
            {
                var end = i > start && text[i - 1] == '\r' ? i - 1 : i;
                lines.Add((start, end - start));
                start = i + 1;
            }
        }
        return lines;
    }

    /// <summary>Zellen einer Zeile, jeweils ohne umgebende Leerzeichen und Anführungszeichen.</summary>
    private static List<(int Start, int Length)> Split(string text, int start, int length, char delimiter)
    {
        var cells = new List<(int, int)>();
        var cellStart = start;
        for (var i = start; i <= start + length; i++)
        {
            if (i == start + length || text[i] == delimiter)
            {
                var s = cellStart;
                var e = i;
                while (s < e && (char.IsWhiteSpace(text[s]) || text[s] == '"'))
                    s++;
                while (e > s && (char.IsWhiteSpace(text[e - 1]) || text[e - 1] == '"'))
                    e--;
                cells.Add((s, e - s));
                cellStart = i + 1;
            }
        }
        return cells;
    }
}
