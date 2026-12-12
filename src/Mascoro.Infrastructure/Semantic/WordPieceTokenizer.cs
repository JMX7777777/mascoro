using System.Globalization;
using System.Text;

namespace Mascoro.Infrastructure.Semantic;

/// <summary>Ein Stück Text, wie es das Modell sieht: Vokabel-Nummer + Position im <b>Originaltext</b>.</summary>
/// <param name="IsContinuation">Fortsetzung eines Worts („##…“) — gehört zum vorherigen Stück.</param>
internal readonly record struct WordPiece(int Id, int Start, int End, bool IsContinuation);

/// <summary>
/// BERT-WordPiece-Zerlegung (groß/klein bleibt erhalten, Akzente bleiben erhalten) — Nachbau des Hugging-Face-Zerlegers,
/// per Referenztest auf exakte Übereinstimmung geprüft. Eigener Code statt Bibliothek: Positionen müssen exakt auf den
/// Originaltext zeigen, sonst würden falsche Textstellen ersetzt.
/// Ablauf: Steuerzeichen entfernen → an Leerraum und Satzzeichen trennen (chinesische/japanische Schriftzeichen einzeln)
/// → jedes Wort gierig in die längsten bekannten Stücke zerlegen; gelingt das nicht, ist das ganze Wort „unbekannt“.
/// </summary>
internal sealed class WordPieceTokenizer
{
    /// <summary>Längere „Wörter“ werden nicht zerlegt (wie im Original) — Schutz vor quadratischem Aufwand.</summary>
    private const int MaxCharactersPerWord = 100;
    private const string ContinuationPrefix = "##";

    private readonly Dictionary<string, int> _vocabulary;

    private WordPieceTokenizer(Dictionary<string, int> vocabulary)
    {
        _vocabulary = vocabulary;
        PadId = Require("[PAD]");
        UnknownId = Require("[UNK]");
        ClsId = Require("[CLS]");
        SepId = Require("[SEP]");
    }

    public int PadId { get; }
    public int UnknownId { get; }
    public int ClsId { get; }
    public int SepId { get; }

    public static WordPieceTokenizer Load(string vocabularyPath) =>
        FromVocabulary(File.ReadLines(vocabularyPath, Encoding.UTF8));

    /// <summary>Eine Vokabel je Zeile, Zeilennummer = Vokabel-Nummer.</summary>
    public static WordPieceTokenizer FromVocabulary(IEnumerable<string> lines)
    {
        var vocabulary = new Dictionary<string, int>(StringComparer.Ordinal);
        var id = 0;
        foreach (var line in lines)
            vocabulary.TryAdd(line.TrimEnd('\r'), id++);
        return new WordPieceTokenizer(vocabulary);
    }

    public IReadOnlyList<WordPiece> Tokenize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = new List<WordPiece>();
        var word = new StringBuilder();
        var starts = new List<int>();   // je Zeichen in „word“: Start im Original
        var ends = new List<int>();

        void Flush()
        {
            if (word.Length > 0)
                AddWord(word.ToString(), starts, ends, result);
            word.Clear();
            starts.Clear();
            ends.Clear();
        }

        for (var i = 0; i < text.Length;)
        {
            var rune = Rune.GetRuneAt(text, i);
            var start = i;
            i += rune.Utf16SequenceLength;

            if (IsRemoved(rune))
                continue;
            if (IsWhitespace(rune))
            {
                Flush();
                continue;
            }

            if (IsPunctuation(rune) || IsChineseCharacter(rune))
            {
                Flush();
                Append(rune, start, i);
                Flush();
                continue;
            }
            Append(rune, start, i);
        }
        Flush();
        return result;

        void Append(Rune rune, int start, int end)
        {
            Span<char> buffer = stackalloc char[2];
            var length = rune.EncodeToUtf16(buffer);
            for (var k = 0; k < length; k++)
            {
                word.Append(buffer[k]);
                starts.Add(start);
                ends.Add(end);
            }
        }
    }

    private void AddWord(string word, List<int> starts, List<int> ends, List<WordPiece> result)
    {
        var wordStart = starts[0];
        var wordEnd = ends[^1];
        if (word.EnumerateRunes().Count() > MaxCharactersPerWord)
        {
            result.Add(new WordPiece(UnknownId, wordStart, wordEnd, false));
            return;
        }

        var pieces = new List<WordPiece>();
        for (var position = 0; position < word.Length;)
        {
            var found = -1;
            var end = word.Length;
            for (; end > position; end--)
            {
                if (end < word.Length && char.IsLowSurrogate(word[end]))
                    continue;   // nie mitten in einem Emoji/Sonderzeichen trennen
                var candidate = position == 0 ? word[position..end] : ContinuationPrefix + word[position..end];
                if (_vocabulary.TryGetValue(candidate, out found))
                    break;
                found = -1;
            }

            if (found < 0)
            {
                result.Add(new WordPiece(UnknownId, wordStart, wordEnd, false));
                return;
            }
            pieces.Add(new WordPiece(found, starts[position], ends[end - 1], position > 0));
            position = end;
        }
        result.AddRange(pieces);
    }

    private int Require(string token) => _vocabulary.TryGetValue(token, out var id)
        ? id
        : throw new InvalidDataException($"Das Vokabular des Erkennungsmodells ist unvollständig (es fehlt {token}).");

    // ── Zeichenklassen wie im Original-Zerleger (BertNormalizer / BertPreTokenizer) ──

    private static bool IsRemoved(Rune rune) =>
        rune.Value is 0 or 0xFFFD || (!IsWhitespace(rune) && Rune.GetUnicodeCategory(rune) is
            UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.OtherNotAssigned or UnicodeCategory.PrivateUse);

    private static bool IsWhitespace(Rune rune) =>
        rune.Value is ' ' or '\t' or '\n' or '\r' || Rune.GetUnicodeCategory(rune) == UnicodeCategory.SpaceSeparator;

    private static bool IsPunctuation(Rune rune)
    {
        var c = rune.Value;
        if (c is >= 33 and <= 47 or >= 58 and <= 64 or >= 91 and <= 96 or >= 123 and <= 126)
            return true;
        return Rune.GetUnicodeCategory(rune) is UnicodeCategory.ConnectorPunctuation or UnicodeCategory.DashPunctuation
            or UnicodeCategory.OpenPunctuation or UnicodeCategory.ClosePunctuation or UnicodeCategory.InitialQuotePunctuation
            or UnicodeCategory.FinalQuotePunctuation or UnicodeCategory.OtherPunctuation;
    }

    private static bool IsChineseCharacter(Rune rune) => rune.Value is
        >= 0x4E00 and <= 0x9FFF or >= 0x3400 and <= 0x4DBF or >= 0x20000 and <= 0x2A6DF or >= 0x2A700 and <= 0x2B73F
        or >= 0x2B740 and <= 0x2B81F or >= 0x2B820 and <= 0x2CEAF or >= 0xF900 and <= 0xFAFF or >= 0x2F800 and <= 0x2FA1F;
}
