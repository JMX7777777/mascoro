using System.Text;
using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;

namespace Mascoro.Security.Tokens;

/// <summary>
/// Ersetzt Fundstellen durch lesbare, dokumentgebundene Platzhalter (<see cref="PlaceholderFormat"/>, <c>[Person 1 · K7Q2]</c>)
/// und wandelt KI-Antworten zurück.
/// <list type="bullet">
/// <item>Gleicher Wert + Typ im selben Dokument → gleicher Platzhalter (die KI erkennt dieselbe Person); Nummern pro Bezeichnung
///       in Reihenfolge des ersten Vorkommens. Jedes Dokument bekommt einen eigenen, im Tresor freien Code → nicht verknüpfbar.</item>
/// <item>Weitere, von der Erkennung übersehene Vorkommen eines erkannten Werts (ganzes Wort, ≥ 4 Zeichen) werden
///       mit ersetzt — der Wert geht sonst an anderer Stelle im Klartext hinaus.</item>
/// <item>Fail-Closed: Jeder Fehler bricht ab; alle Zuordnungen werden in einem Schritt gespeichert (alles oder nichts).</item>
/// <item>Zurückwandeln nur als <see cref="UserRole.Operator"/>; jeder Platzhalter muss genau so im Tresor stehen und zum Dokument
///       gehören (vertauschte Einträge erkennt die Verschlüsselung mit Zusatzdaten). Beschädigte oder unbekannte Platzhalter
///       brechen ab statt still stehen zu bleiben. Es wird nie geraten.</item>
/// </list>
/// </summary>
public sealed class TokenEngine : ITokenEngine
{
    /// <summary>Kürzere Werte („4“, „Kai“) werden nicht im übrigen Text nachgezogen — zu viele Zufallstreffer.</summary>
    public const int MinimumPropagationLength = 4;

    /// <summary>So oft wird ein neuer Code gezogen, wenn er schon vergeben ist (bei 32⁴ ≈ 1 Mio. Codes praktisch nie nötig).</summary>
    internal const int MaximumCodeAttempts = 100;

    private readonly IVaultRepository _vault;
    private readonly Func<string> _newCode;

    public TokenEngine(IVaultRepository vault) : this(vault, PlaceholderFormat.NewCode)
    {
    }

    /// <summary>Für Tests: eigener Code-Erzeuger.</summary>
    internal TokenEngine(IVaultRepository vault, Func<string> newCode)
    {
        _vault = vault ?? throw new ArgumentNullException(nameof(vault));
        _newCode = newCode ?? throw new ArgumentNullException(nameof(newCode));
    }

    public async Task<(Document AnonymizedDocument, IReadOnlyList<Token> Tokens)> TokenizeAsync(
        Document document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();

        var text = document.RawText;
        if (PlaceholderFormat.Canonical.IsMatch(text) || PlaceholderScanner.ContainsPlaceholderLike(text))
            throw new AnonymizationPipelineException(
                "Das Dokument enthält bereits Mascoro-Platzhalter und wird nicht verarbeitet (mögliche Einschleusung).");

        var spans = CollectSpans(text, document.Entities);
        if (spans.Count == 0)
            return (new Document(document.Id, document.FilePath, text, []), []);

        var code = await FreeCodeAsync(cancellationToken);
        var tokens = new Dictionary<(EntityType, string, string), Token>();
        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);   // Phase 15e: Nummer je Bezeichnung
        var entries = new List<(Token Token, string OriginalValue)>();
        foreach (var (_, _, type, label, value) in spans)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (tokens.ContainsKey((type, label, value)))
                continue;

            var number = numbers[label] = numbers.GetValueOrDefault(label) + 1;
            var token = new Token(PlaceholderFormat.Create(label, number, code), document.Id, type);
            tokens.Add((type, label, value), token);
            entries.Add((token, value));
        }

        try
        {
            // Alles oder nichts: Erst wenn jede Zuordnung sicher im Vault liegt, gibt es einen anonymisierten Text.
            await _vault.StoreTokensAsync(entries, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Bewusst ohne InnerException: nur eine feste Meldung, garantiert ohne Originalwerte.
            throw new AnonymizationPipelineException("Tokenisierung fehlgeschlagen — Vorgang abgebrochen, keine Ausgabe.");
        }

        var result = new StringBuilder(text.Length + spans.Count * 24);
        var position = 0;
        foreach (var (start, end, type, label, value) in spans)
        {
            result.Append(text, position, start - position).Append(tokens[(type, label, value)].Value);
            position = end;
        }
        result.Append(text, position, text.Length - position);

        return (new Document(document.Id, document.FilePath, result.ToString(), []), entries.Select(e => e.Token).ToList());
    }

    /// <summary>
    /// Phase 15e: Steht der Code des Dokuments noch außerhalb einer erkannten Markierung im Text, hat die KI eine Markierung so
    /// verändert, dass sie nicht mehr sicher erkannt wird (z. B. eine Paket-Bezeichnung mit „-“ statt „·“). Dann bricht das
    /// Zurückholen ab, statt die Stelle still stehen zu lassen.
    /// </summary>
    private async Task RejectLeftoverCodeAsync(string text, IReadOnlyList<PlaceholderScanner.Candidate> candidates, Guid documentId,
        CancellationToken cancellationToken)
    {
        if (await _vault.FindDocumentCodeAsync(documentId, cancellationToken) is not { } code)
            return;
        for (var at = text.IndexOf(code, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(code, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = at + code.Length;
            if (IsWordChar(text, at - 1) || IsWordChar(text, end) || candidates.Any(c => at < c.End && c.Start < end))
                continue;
            var excerpt = Excerpt(text, Math.Max(0, at - 24), end + 1 <= text.Length ? end + 1 : end);
            throw new TokenVerificationException($"Beschädigter Platzhalter „{excerpt}“ — Rückwandlung abgebrochen.", VerificationFailure.Damaged, excerpt);
        }
    }

    private async Task<string> FreeCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaximumCodeAttempts; attempt++)
        {
            var code = _newCode();
            if (!await _vault.IsDocumentCodeTakenAsync(code, cancellationToken))
                return code;
        }
        throw new AnonymizationPipelineException("Kein freier Platzhalter-Code gefunden — Vorgang abgebrochen, keine Ausgabe.");
    }

    public async Task<PlaceholderRepair> RepairPlaceholdersAsync(string text, Guid? documentId = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        var analysis = PlaceholderScanner.Analyze(text);
        if (analysis.Candidates.Count == 0)
            return new PlaceholderRepair(text, 0);

        // Code für Platzhalter ohne Code: der des gewählten Dokuments, sonst der einzige andere Code in der Antwort. Mehrere → nie raten.
        string? fallback = null;
        if (analysis.Candidates.Any(c => c.Code is null))
        {
            if (documentId is { } id)
                fallback = await _vault.FindDocumentCodeAsync(id, cancellationToken);
            else if (analysis.Candidates.Where(c => c.Code is not null).Select(c => c.Code).Distinct(StringComparer.Ordinal).ToList() is [var only])
                fallback = only;
        }

        var result = new StringBuilder(text.Length);
        int position = 0, repaired = 0;
        var codesMissing = false;
        foreach (var candidate in analysis.Candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (candidate.Code is null && fallback is null)
            {
                codesMissing |= documentId is null;
                continue;
            }

            var canonical = candidate.Canonical(candidate.Code ?? fallback!);
            if (string.CompareOrdinal(text, candidate.Start, canonical, 0, canonical.Length) == 0 && candidate.End - candidate.Start == canonical.Length)
                continue;   // unverändert
            if (await _vault.RetrieveTokenAsync(canonical, cancellationToken) is null)
                continue;   // gibt es nicht: nichts zu reparieren, die Rückwandlung weist ab

            result.Append(text, position, candidate.Start - position).Append(canonical);
            position = candidate.End;
            repaired++;
        }

        if (repaired == 0)
            return new PlaceholderRepair(text, 0, codesMissing);
        result.Append(text, position, text.Length - position);
        return new PlaceholderRepair(result.ToString(), repaired, codesMissing);
    }

    public async Task<string> DetokenizeAsync(
        string anonymizedText, Guid documentId, UserRole requesterRole, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(anonymizedText);
        if (requesterRole != UserRole.Operator)
            throw new UnauthorizedAccessException("Nur die Rolle Operator darf Platzhalter zurückverwandeln.");

        var analysis = PlaceholderScanner.Analyze(anonymizedText);
        if (analysis.Suspicious.FirstOrDefault() is { } suspect)
        {
            var excerpt = Excerpt(anonymizedText, suspect.Start, suspect.End);
            throw new TokenVerificationException($"Unbekannter Platzhalter „{excerpt}“ — Rückwandlung abgebrochen.", VerificationFailure.Damaged, excerpt);
        }

        var originals = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var candidate in analysis.Candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var value = anonymizedText[candidate.Start..candidate.End];
            if (candidate.Code is null || !PlaceholderFormat.TryParse(value, out _, out _, out _))
            {
                var excerpt = Excerpt(anonymizedText, candidate.Start, candidate.End);
                throw new TokenVerificationException($"Beschädigter Platzhalter „{excerpt}“ — Rückwandlung abgebrochen.", VerificationFailure.Damaged, excerpt);
            }
            if (originals.ContainsKey(value))
                continue;

            var (token, original) = await _vault.RetrieveTokenAsync(value, cancellationToken)
                ?? throw new TokenVerificationException($"Unbekannter Platzhalter „{value}“ — Rückwandlung abgebrochen.", VerificationFailure.Unknown, value);
            if (token.DocumentId != documentId)
                throw new TokenVerificationException("Platzhalter gehört zu einem anderen Dokument — Rückwandlung abgebrochen.", VerificationFailure.OtherDocument);
            originals.Add(value, original);
        }

        await RejectLeftoverCodeAsync(anonymizedText, analysis.Candidates, documentId, cancellationToken);
        if (originals.Count == 0)
            return anonymizedText;
        var result = new StringBuilder(anonymizedText.Length);
        var position = 0;
        foreach (var candidate in analysis.Candidates)
        {
            result.Append(anonymizedText, position, candidate.Start - position).Append(originals[anonymizedText[candidate.Start..candidate.End]]);
            position = candidate.End;
        }
        return result.Append(anonymizedText, position, anonymizedText.Length - position).ToString();
    }

    /// <summary>Ausschnitt eines (beschädigten) Platzhalters für die Meldung — KI-Text, enthält keine Originalwerte; höchstens 60 Zeichen.</summary>
    private static string Excerpt(string text, int start, int end)
    {
        var excerpt = text[start..Math.Min(end, start + 60)].ReplaceLineEndings(" ");
        return new string(excerpt.Where(c => !char.IsControl(c)).ToArray());
    }

    /// <summary>
    /// Prüft die Fundstellen (fail-closed) und ergänzt weitere Vorkommen erkannter Werte. Ergebnis sortiert, überlappungsfrei.
    /// </summary>
    private static List<(int Start, int End, EntityType Type, string Label, string Value)> CollectSpans(string text, IReadOnlyList<Entity> entities)
    {
        var covered = new bool[text.Length];
        var spans = new List<(int Start, int End, EntityType Type, string Label, string Value)>();
        foreach (var e in entities)
        {
            if (e.EndIndex > text.Length
                || !text.AsSpan(e.StartIndex, e.EndIndex - e.StartIndex).SequenceEqual(e.OriginalValue)
                || covered.AsSpan(e.StartIndex, e.EndIndex - e.StartIndex).Contains(true))
            {
                throw new AnonymizationPipelineException(
                    "Die Fundstellen passen nicht zum Dokumenttext (Position, Wert oder Überlappung) — Vorgang abgebrochen.");
            }
            covered.AsSpan(e.StartIndex, e.EndIndex - e.StartIndex).Fill(true);
            spans.Add((e.StartIndex, e.EndIndex, e.Type, e.Label ?? PlaceholderFormat.Label(e.Type), e.OriginalValue));
        }

        foreach (var (type, label, value) in spans.Select(s => (s.Type, s.Label, s.Value)).Distinct().ToList())
        {
            if (value.Length < MinimumPropagationLength)
                continue;
            for (var at = text.IndexOf(value, StringComparison.Ordinal); at >= 0; at = text.IndexOf(value, at + 1, StringComparison.Ordinal))
            {
                var end = at + value.Length;
                if (IsWordChar(text, at - 1) || IsWordChar(text, end) || covered.AsSpan(at, value.Length).Contains(true))
                    continue;
                covered.AsSpan(at, value.Length).Fill(true);
                spans.Add((at, end, type, label, value));
            }
        }

        spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        return spans;
    }

    private static bool IsWordChar(string text, int index) =>
        index >= 0 && index < text.Length && char.IsLetterOrDigit(text[index]);
}
