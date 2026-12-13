using Mascoro.Application.Generalization;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Mascoro.Application.Common;
using Mascoro.Application.Learning;
using Mascoro.Application.Packages;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;

namespace Mascoro.Application.Anonymization;

/// <summary>
/// Die vollständige Anonymisierungs-Pipeline (Phase 10):
/// <list type="number">
/// <item>Text holen: Dokument lesen; Bild oder PDF ohne Textebene → Texterkennung.</item>
/// <item>Erkennen: Grundschutz (DSGVO) → Branchenpakete (Gas &amp; Wasser, eingespielte, eigene Begriffe; Phase 15e) → KI — <b>in jedem Modus alles</b> (Entscheidung JMX).</item>
/// <item>Gelernte Werte (Phase 15d) und Nachschwärzen: vom Bediener gewählte Werte überall zusätzlich schützen.</item>
/// <item>Platzhalter setzen (Zuordnungen in den Vault).</item>
/// <item>Angriffstest auf genau den Text, der hinausgehen würde.</item>
/// <item>Restrisiko ≤ Grenze des Modus → freigeben; sonst sperren und die Zuordnungen wieder löschen.</item>
/// </list>
/// Fail-Closed: Jeder Fehler und jeder Abbruch endet ohne Text und ohne Zuordnungen im Vault.
/// Audit-Log: jeder Lauf, jede Sperre, jeder Fehler — nur Zahlen, Muster und Kennungen, nie Inhalte oder Dateinamen.
/// Ohne Audit-Eintrag keine Freigabe.
/// </summary>
public sealed class AnonymizeDocumentUseCase(
    IFileEngine files,
    IOcrEngine ocr,
    IDsgvoEngine dsgvo,
    IDvgwEngine dvgw,
    ISemanticPrivacyEngine semantic,
    IAttackSimulator attacks) : IAnonymizeDocumentUseCase
{
    public async Task<AnonymizationResult> ExecuteAsync(AnonymizationRequest request, IUserSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(session);
        var user = session.User.UserName;
        if (session.User.Role != UserRole.Operator)
        {
            await session.Audit.AppendAsync(AuditEventType.AccessDenied, user, null, $"Aktion=Anonymisieren; Rolle={session.User.Role}", cancellationToken);
            throw new UnauthorizedAccessException("Nur ein Operator darf Dokumente anonymisieren.");
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(request.FilePath);
        var pasted = request.PastedText is not null;
        if (!Enum.IsDefined(request.Mode))
            throw new ArgumentOutOfRangeException(nameof(request), request.Mode, "Unbekannter Sicherheitsmodus.");
        if (request.AdditionalRedactions.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Nachzuschwärzende Werte dürfen nicht leer sein.", nameof(request));

        Guid? documentId = null;
        IReadOnlyList<Token> tokens = [];
        Guid? historyAdded = null;
        try
        {
            var document = pasted ? FromPastedText(request.PastedText!) : await ReadAsync(request.FilePath, cancellationToken);
            documentId = document.Id;

            // Phase 15e: Grundschutz immer; Gas & Wasser nur, wenn das Paket an ist; dann Paket-Einträge und eigene Begriffe.
            var settings = await session.DetectionSettings.LoadAsync(cancellationToken);
            var basic = await dsgvo.DetectEntitiesAsync(document, cancellationToken);
            var branch = settings.IsEnabled(BuiltInPackages.GasWaterRecognizers)
                ? await dvgw.DetectDvgwEntitiesAsync(basic, cancellationToken)
                : basic;
            var detected = await semantic.AnalyzeContextAsync(PackageMatcher.Apply(branch, settings.ActivePackages, english: request.EnglishMarkers), cancellationToken);
            var learned = LearnedTermMatcher.Apply(detected, await session.LearnedTerms.ListAsync(cancellationToken));
            var (withRedactions, redacted) = Redact(learned.Document, request.AdditionalRedactions);

            // Phase 19: vergröbern — Streng/Höchste Stufe von selbst, Normal nur, was der Benutzer angehakt hat (Rest = Vorschlag).
            var places = await semantic.AssessRisksAsync(withRedactions, cancellationToken);
            var candidates = Generalizer.Find(withRedactions, places, request.Mode, request.EnglishMarkers).Select(c => c.Candidate).DistinctBy(c => c.Original).ToList();
            var automatic = request.Mode != ProcessingMode.Standard;
            var chosen = candidates.Where(c => automatic || request.Generalize.Contains(c.Original, StringComparer.Ordinal)).ToList();
            var generalizable = candidates.Except(chosen).ToList();
            var generalized = Generalizer.Apply(withRedactions, chosen);

            var (anonymized, created) = await session.Tokens.TokenizeAsync(request.EnglishMarkers ? InEnglish(generalized) : generalized, cancellationToken);
            tokens = created;

            var risk = await attacks.SimulateAsync(anonymized, cancellationToken);
            await session.Audit.AppendAsync(AuditEventType.AttackSimulatorRun, user, document.Id,
                Describe($"Muster={attacks.AttackPatternCount}; Restrisiko={risk.Value:P2}; Befunde={PatternIds(risk)}"), cancellationToken);

            if (!risk.IsAcceptableForMode(request.Mode.GetAnonymizationThreshold()))
            {
                await RemoveAsync(session, tokens);
                tokens = [];
                await session.Audit.AppendAsync(AuditEventType.RiskThresholdExceeded, user, document.Id,
                    Describe($"Modus={request.Mode}; Restrisiko={risk.Value:P2}; Grenze={1 - request.Mode.GetAnonymizationThreshold():P0}; Befunde={PatternIds(risk)}"),
                    CancellationToken.None);
                var findings = Suggestions(anonymized.RawText, risk, created);
                return new AnonymizationBlocked(document.Id, risk, anonymized.RawText, findings.Select(f => f.Value).ToList()) { Findings = findings, Generalizable = generalizable };
            }

            // Phase 15d: freigegeben → Treffer auffrischen, zusätzlich Markiertes merken (nur hinzufügen, nie bei Sperre).
            await session.LearnedTerms.TouchAsync(learned.Hits, cancellationToken);
            var learnedCount = await session.LearnedTerms.AddAsync(request.AdditionalRedactions, EntityType.Unknown, cancellationToken);
            if (learnedCount > 0)
                await session.Audit.AppendAsync(AuditEventType.TermLearned, user, null, Describe($"Anzahl={learnedCount}"), cancellationToken);

            // Erst in den Verlauf, dann der Nachweis; scheitert der Nachweis, wird der Verlaufseintrag zurückgenommen.
            await session.History.AddAsync(document.Id, user, request.Mode, created.Count, risk.Value, anonymized.RawText, cancellationToken);
            historyAdded = document.Id;
            await session.Audit.AppendAsync(AuditEventType.DocumentProcessed, user, document.Id,
                Describe($"Modus={request.Mode}; Format={(pasted ? "eingefügt" : Path.GetExtension(request.FilePath).ToLowerInvariant())}; Platzhalter={created.Count}; Nachgeschwärzt={redacted}; Vergröbert={chosen.Count}; Restrisiko={risk.Value:P2}; Befunde={PatternIds(risk)}; Dokumenthash=sha256:{Hash(document.RawText)}"),
                cancellationToken);
            return new AnonymizationReleased(document.Id, risk, anonymized.RawText, created.Count)
            {
                Originals = await OriginalsAsync(session, created, cancellationToken),
                LearnedCount = learnedCount,
                Generalizable = generalizable,
            };
        }
        catch (Exception ex)
        {
            if (historyAdded is { } added)
                await session.History.RemoveAsync(added, CancellationToken.None);
            await RemoveAsync(session, tokens);
            await TryLogRejectionAsync(session, user, documentId, ex);
            throw;
        }
    }

    // ── Schritte ─────────────────────────────────────────────────────────────────────────────────────────

    private async Task<Document> ReadAsync(string path, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(path);
        Document document;
        if (files.SupportedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            document = await files.ExtractTextAsync(path, cancellationToken);
            if (string.IsNullOrWhiteSpace(document.RawText) && ocr.CanProcess(path))
                document = new Document(document.Id, path, await ocr.ExtractTextFromImageAsync(path, cancellationToken), []);
        }
        else if (ocr.CanProcess(path))
        {
            document = new Document(Guid.CreateVersion7(), path, await ocr.ExtractTextFromImageAsync(path, cancellationToken), []);
        }
        else
        {
            throw new DocumentProcessingException($"Dateiformat '{extension.ToLowerInvariant()}' wird nicht unterstützt.");
        }

        document = new Document(document.Id, document.FilePath, WithoutInvisibleCharacters(document.RawText), document.Entities);
        if (string.IsNullOrWhiteSpace(document.RawText))
            throw new DocumentProcessingException("Im Dokument wurde kein Text gefunden.");
        return document;
    }

    /// <summary>
    /// Phase 14: Unsichtbare Steuerzeichen (Unicode-Kategorie „Format“: weiches Trennzeichen, Null-Breite-Zeichen, Richtungs-Umkehr,
    /// Byte-Order-Mark …) tragen in Fachtexten keine Bedeutung. Sie könnten aber den Menschen anderes sehen lassen, als die KI liest
    /// (Trojan Source), und Werte vor der Erkennung tarnen. Darum fliegen sie vor jedem weiteren Schritt raus.
    /// </summary>
    internal static string WithoutInvisibleCharacters(string text)
    {
        if (!text.Any(IsInvisible))
            return text;
        var builder = new System.Text.StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (!IsInvisible(c))
                builder.Append(c);
        }
        return builder.ToString();
    }

    private static bool IsInvisible(char c) => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format;

    /// <summary>
    /// Jedes Vorkommen jedes Werts wird zusätzlich geschützt — auch innerhalb längerer Wörter („Hellwegstraße“).
    /// Was eine Fundstelle (auch nur teilweise) berührt, bleibt deren Sache: bestehende Fundstellen werden nie zerschnitten.
    /// </summary>
    private static (Document Document, int Added) Redact(Document document, IReadOnlyList<string> values)
    {
        if (values.Count == 0)
            return (document, 0);

        var text = document.RawText;
        var entities = document.Entities.ToList();
        var added = 0;
        foreach (var value in values.Distinct(StringComparer.Ordinal).OrderByDescending(v => v.Length))
        {
            for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + 1, StringComparison.Ordinal))
            {
                var end = i + value.Length;
                if (entities.Any(e => i < e.EndIndex && e.StartIndex < end))
                    continue;
                entities.Add(new Entity(EntityType.Unknown, i, end, value));
                added++;
            }
        }
        return (new Document(document.Id, document.FilePath, text, entities.OrderBy(e => e.StartIndex).ToList()), added);
    }

    /// <summary>Fundstellen des Angriffs als Vorschläge — ohne solche, die Platzhalter berühren (z. B. „ganzer Text“).</summary>
    /// <summary>Phase 15c: eingefügter Text — gleiche Bereinigung und Prüfung wie bei Dateien, aber nichts auf der Platte.</summary>
    private static Document FromPastedText(string text)
    {
        var document = new Document(Guid.CreateVersion7(), AnonymizationRequest.PastedTextName, WithoutInvisibleCharacters(text), []);
        if (string.IsNullOrWhiteSpace(document.RawText))
            throw new DocumentProcessingException("Im Dokument wurde kein Text gefunden.");
        return document;
    }

    /// <summary>Phase 15c: Platzhalter → Original für den Prüfen-Schritt (nur der Operator darf den Tresor lesen).</summary>
    private static async Task<IReadOnlyDictionary<string, string>> OriginalsAsync(IUserSession session, IReadOnlyList<Token> tokens, CancellationToken cancellationToken)
    {
        var originals = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var value in tokens.Select(t => t.Value).Distinct(StringComparer.Ordinal))
        {
            if (await session.Vault.RetrieveTokenAsync(value, cancellationToken) is { } entry)
                originals[value] = entry.OriginalValue;
        }
        return originals;
    }

    private static IReadOnlyList<BlockedFinding> Suggestions(string anonymized, RiskScore risk, IReadOnlyList<Token> tokens)
    {
        var placeholders = new List<(int Start, int End)>();
        foreach (var token in tokens.Select(t => t.Value).Distinct(StringComparer.Ordinal))
        {
            for (var i = anonymized.IndexOf(token, StringComparison.Ordinal); i >= 0; i = anonymized.IndexOf(token, i + token.Length, StringComparison.Ordinal))
                placeholders.Add((i, i + token.Length));
        }

        return risk.Locations
            .Where(l => l.EndIndex <= anonymized.Length && !placeholders.Any(p => l.StartIndex < p.End && p.Start < l.EndIndex))
            .Select(l => new BlockedFinding(anonymized[l.StartIndex..l.EndIndex].Trim(), l.PatternId))
            .Where(f => f.Value.Length > 0)
            .DistinctBy(f => f.Value, StringComparer.Ordinal)
            .ToList();
    }

    // ── Aufräumen + Audit ────────────────────────────────────────────────────────────────────────────────

    /// <summary>Ohne Freigabe bleibt keine Zuordnung im Vault — auch kein Code (Phase 15b). Läuft auch nach einem Abbruch vollständig.</summary>
    private static async Task RemoveAsync(IUserSession session, IReadOnlyList<Token> tokens)
    {
        foreach (var document in tokens.Select(t => t.DocumentId).Distinct())
            await session.Vault.DeleteDocumentAsync(document, CancellationToken.None);
    }

    /// <summary>
    /// Ablehnung protokollieren: nur der Fehlertyp, nie die Meldung. Scheitert auch das, gewinnt der ursprüngliche Fehler
    /// (er wird ohnehin weitergeworfen; es gibt keinen Text).
    /// </summary>
    private static async Task TryLogRejectionAsync(IUserSession session, string userId, Guid? documentId, Exception ex)
    {
        var reason = ex is OperationCanceledException ? "Grund=abgebrochen" : $"Grund=Fehler; Fehler={ex.GetType().Name}";
        try
        {
            await session.Audit.AppendAsync(AuditEventType.DocumentRejected, userId, documentId, reason, CancellationToken.None);
        }
        catch (Exception logFailure) when (logFailure is MascoroException or IOException or InvalidOperationException)
        {
            // bewusst geschluckt — siehe Doku oben
        }
    }

    private static string PatternIds(RiskScore risk) =>
        risk.Locations.Count == 0 ? "-" : string.Join(",", risk.Locations.Select(l => l.PatternId).Distinct(StringComparer.Ordinal));

    /// <summary>Phase 16: feste Bezeichnungen englisch; Paket-Bezeichnungen (<see cref="Entity.Label"/> gesetzt) bleiben, wie das Paket sie nennt.</summary>
    private static Document InEnglish(Document document) => new(document.Id, document.FilePath, document.RawText,
        document.Entities.Select(e => e.Label is null ? e with { Label = PlaceholderFormat.Label(e.Type, english: true) } : e).ToList());

    private static string Describe(FormattableString details) => details.ToString(CultureInfo.GetCultureInfo("de-DE"));

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
