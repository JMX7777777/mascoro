using System.Text;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// Sammelt extrahierten Text und bricht ab, sobald die Zeichengrenze überschritten wird —
/// schon während des Lesens, damit eine präparierte Datei nicht erst den Speicher füllt.
/// Trenner (<see cref="NewLine"/>, <see cref="BlankLine"/>) werden erst geschrieben, wenn danach
/// noch Inhalt folgt — so entstehen keine leeren Zeilen am Anfang oder Ende.
/// </summary>
internal sealed class TextCollector
{
    private readonly StringBuilder _builder = new();
    private readonly int _maxCharacters;
    private string _pendingSeparator = string.Empty;

    public TextCollector(int maxCharacters) => _maxCharacters = maxCharacters;

    public void Append(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return;

        var separator = _builder.Length > 0 ? _pendingSeparator : string.Empty;
        _pendingSeparator = string.Empty;
        if (_builder.Length + (long)separator.Length + text.Length > _maxCharacters)
            throw new DocumentProcessingException($"Der Text der Datei ist zu lang (mehr als {_maxCharacters:N0} Zeichen).");

        _builder.Append(separator).Append(text);
    }

    public void Append(char c) => Append(c.ToString());

    /// <summary>Nächster Inhalt beginnt in einer neuen Zeile.</summary>
    public void NewLine()
    {
        // Ersetzt einen offenen Tabulator (Zeilenende nach der letzten Zelle), nicht aber eine Leerzeile.
        if (_pendingSeparator != "\n\n")
            _pendingSeparator = "\n";
    }

    /// <summary>Nächster Inhalt beginnt nach einer Leerzeile (Absätze, Seiten, Tabellenblätter).</summary>
    public void BlankLine() => _pendingSeparator = "\n\n";

    /// <summary>Nächste Zelle derselben Zeile (Tabulator).</summary>
    public void Tab()
    {
        if (_pendingSeparator.Length == 0)
            _pendingSeparator = "\t";
    }

    public override string ToString() => _builder.ToString();
}
