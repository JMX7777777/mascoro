using System.Text;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Files.Extraction;

/// <summary>
/// RTF — eigener Leser (keine Fremdbibliothek mit unklarer Lizenz). Arbeitet ohne Rekursion mit eigenem
/// Stapel und begrenzter Verschachtelungstiefe: präparierte Dateien können keinen Stapelüberlauf auslösen.
/// Nicht zum Text gehören: Schrift-/Farb-/Formatvorlagen, Dokumentinfo (Autor …), Bilder, Feldbefehle,
/// Kommentare, gelöschter Text der Änderungsverfolgung und alle mit \* markierten Zusatzbereiche.
/// </summary>
internal sealed class RtfTextExtractor : ITextExtractor
{
    internal const int MaxDepth = 512;

    /// <summary>Gruppen, deren Inhalt kein Dokumenttext ist.</summary>
    private static readonly HashSet<string> SkippedDestinations = new(StringComparer.Ordinal)
    {
        "fonttbl", "colortbl", "stylesheet", "info", "pict", "object", "objdata", "fldinst", "themedata",
        "colorschememapping", "latentstyles", "datastore", "xmlnstbl", "listtable", "listoverridetable",
        "rsidtbl", "generator", "filetbl", "revtbl", "annotation", "atnauthor", "atnid", "atndate",
        "atrfstart", "atrfend", "bkmkstart", "bkmkend", "pgdsctbl", "mmathPr", "userprops", "docvar",
    };

    public string FormatName => "RTF";

    public IReadOnlyList<string> Extensions { get; } = [".rtf"];

    public void Extract(string filePath, TextCollector text, FileEngineOptions options, CancellationToken cancellationToken)
    {
        // RTF ist 7-Bit-ASCII; Sonderzeichen stehen als \'hh bzw. \uN im Text.
        var rtf = Encoding.Latin1.GetString(File.ReadAllBytes(filePath));
        new Parser(rtf, text, cancellationToken).Run();
    }

    private struct GroupState
    {
        public bool Skip;
        public bool Deleted;
        public int UnicodeSkipCount;
    }

    private sealed class Parser(string rtf, TextCollector output, CancellationToken cancellationToken)
    {
        private readonly Stack<GroupState> _stack = new();
        private readonly StringBuilder _pending = new();
        private readonly List<byte> _hexBytes = [];
        private GroupState _state = new() { UnicodeSkipCount = 1 };
        private Encoding _codepage = CodePages.Windows1252;
        private int _fallbackToSkip;
        private int _pos;

        public void Run()
        {
            if (!rtf.StartsWith(@"{\rtf", StringComparison.Ordinal))
                throw new InvalidDataException("Keine RTF-Datei.");

            var finished = false;
            while (_pos < rtf.Length && !finished)
            {
                if ((_pos & 0xFFFF) == 0)
                    cancellationToken.ThrowIfCancellationRequested();

                var c = rtf[_pos++];
                switch (c)
                {
                    case '{':
                        FlushHex();
                        if (_stack.Count >= MaxDepth)
                            throw new DocumentProcessingException($"Die RTF-Datei ist zu tief verschachtelt (über {MaxDepth} Ebenen).");
                        _stack.Push(_state);
                        break;
                    case '}':
                        FlushHex();
                        if (_stack.Count == 0)
                            throw new InvalidDataException("Unausgeglichene Klammern.");
                        _state = _stack.Pop();
                        finished = _stack.Count == 0;
                        break;
                    case '\\':
                        ControlSequence();
                        break;
                    case '\r' or '\n':
                        break;
                    default:
                        FlushHex();
                        Literal(c);
                        break;
                }
            }

            if (!finished)
                throw new InvalidDataException("RTF-Datei ist unvollständig (fehlende schließende Klammer).");
            FlushHex();
            FlushText();
        }

        private void ControlSequence()
        {
            if (_pos >= rtf.Length)
                throw new InvalidDataException("RTF endet mitten in einem Steuerbefehl.");

            var c = rtf[_pos];
            if (!char.IsAsciiLetter(c))
            {
                _pos++;
                if (c == '\'')
                {
                    HexEscape();
                    return;
                }
                FlushHex();
                switch (c)
                {
                    case '\\' or '{' or '}': Literal(c); break;
                    case '~': Literal(' '); break;
                    case '_': Literal('-'); break;
                    case '*': _state.Skip = true; break;
                    case '\r' or '\n': Break(newParagraph: true); break;
                }
                return;
            }

            FlushHex();
            var start = _pos;
            while (_pos < rtf.Length && char.IsAsciiLetter(rtf[_pos]) && _pos - start < 32)
                _pos++;
            var word = rtf[start.._pos];

            int? parameter = null;
            var paramStart = _pos;
            if (_pos < rtf.Length && (rtf[_pos] == '-' || char.IsAsciiDigit(rtf[_pos])))
            {
                _pos++;
                while (_pos < rtf.Length && char.IsAsciiDigit(rtf[_pos]) && _pos - paramStart < 11)
                    _pos++;
                parameter = int.TryParse(rtf.AsSpan(paramStart, _pos - paramStart), out var p) ? p : 0;
            }
            if (_pos < rtf.Length && rtf[_pos] == ' ')
                _pos++;

            ControlWord(word, parameter);
        }

        private void ControlWord(string word, int? parameter)
        {
            if (SkippedDestinations.Contains(word))
            {
                _state.Skip = true;
                return;
            }

            switch (word)
            {
                case "par" or "line" or "row": Break(newParagraph: true); break;
                case "sect" or "page": Break(newParagraph: true); break;
                case "tab" or "cell": Literal('\t'); break;
                case "emdash": Literal('—'); break;
                case "endash": Literal('–'); break;
                case "bullet": Literal('•'); break;
                case "lquote": Literal('‘'); break;
                case "rquote": Literal('’'); break;
                case "ldblquote": Literal('“'); break;
                case "rdblquote": Literal('”'); break;
                case "uc": _state.UnicodeSkipCount = Math.Clamp(parameter ?? 1, 0, 10); break;
                case "deleted": _state.Deleted = parameter != 0; break;
                case "plain": _state.Deleted = false; break;
                case "ansicpg" when parameter is > 0:
                    _codepage = CodePages.TryGet(parameter.Value) ?? _codepage;
                    break;
                case "u" when parameter is not null:
                    var code = parameter.Value < 0 ? parameter.Value + 65536 : parameter.Value;
                    Literal((char)code);
                    _fallbackToSkip = _state.UnicodeSkipCount;
                    break;
            }
        }

        private void HexEscape()
        {
            if (_pos + 2 > rtf.Length || !byte.TryParse(rtf.AsSpan(_pos, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
                throw new InvalidDataException("Ungültige Hex-Angabe in RTF.");
            _pos += 2;

            if (_fallbackToSkip > 0)
            {
                _fallbackToSkip--;
                return;
            }
            if (!_state.Skip && !_state.Deleted)
                _hexBytes.Add(b);
        }

        /// <summary>Mehrere \'hh hintereinander gemeinsam dekodieren (Mehrbyte-Codepages wie Japanisch).</summary>
        private void FlushHex()
        {
            if (_hexBytes.Count == 0)
                return;
            _pending.Append(_codepage.GetString(_hexBytes.ToArray()));
            _hexBytes.Clear();
        }

        private void Literal(char c)
        {
            if (_fallbackToSkip > 0)
            {
                _fallbackToSkip--;
                return;
            }
            if (!_state.Skip && !_state.Deleted)
                _pending.Append(c);
        }

        private void Break(bool newParagraph)
        {
            if (_state.Skip || _state.Deleted)
                return;
            FlushText();
            if (newParagraph)
                output.NewLine();
        }

        private void FlushText()
        {
            if (_pending.Length == 0)
                return;
            output.Append(_pending.ToString());
            _pending.Clear();
        }
    }
}
