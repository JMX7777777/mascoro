using System.Text.RegularExpressions;
using Mascoro.Application.Common;
using Mascoro.Application.Repositories;
using Mascoro.Application.Sessions;
using Mascoro.Core.Domain;
using Mascoro.Core.Engines;

namespace Mascoro.Core.Tests.Application;

/// <summary>Test-Bausteine für die Pipeline: jede Engine ist einfach, sichtbar und einzeln störbar.</summary>
internal sealed partial class PipelineFakes : IFileEngine, IOcrEngine, IDsgvoEngine, IDvgwEngine, ISemanticPrivacyEngine, IAttackSimulator,
    ITokenEngine, IVaultRepository, IAuditRepository, IHistoryRepository, IUserSession
{
    // ── Sitzung ─────────────────────────────────────────────────────────────────────────────────────────
    public CurrentUser User { get; set; } = new("operator-1", UserRole.Operator);
    public int FailedAttemptsSinceLastSignIn => 0;
    public ITokenEngine Tokens => this;
    public IVaultRepository Vault => this;
    IAuditRepository IUserSession.Audit => this;
    public IHistoryRepository History => this;
    public Learning.FakeLearnedTerms Learned { get; } = new();
    public ILearnedTermsRepository LearnedTerms => Learned;
    public Packages.FakeDetectionSettings Detection { get; } = new();
    public IDetectionSettingsRepository DetectionSettings => Detection;
    public IAccountAdministration Accounts => throw new NotSupportedException();
    public void Dispose() { }

    public Dictionary<string, string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Scans { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Persons { get; } = [];
    public List<string> Stations { get; } = [];
    public List<string> AiPersons { get; } = [];
    /// <summary>Phase 19: Orte, die das „Modell“ meldet (Risikoart Ort), sofern nicht schon geschützt.</summary>
    public List<string> Places { get; } = [];
    /// <summary>Organisationen, die das Modell meldet (Phase 20).</summary>
    public List<string> Organisations { get; } = [];
    /// <summary>Wie das echte Modell manchmal: nur das erste Vorkommen eines Ortes wird erkannt.</summary>
    public bool OnlyFirstPlace { get; set; }

    /// <summary>Werte, die der Angriff findet, falls sie im anonymisierten Text noch stehen (Muster, Gewicht).</summary>
    public List<(string Value, string Pattern, double Weight)> Attackable { get; } = [];
    public bool CombinationRisk { get; set; }

    public List<string> Calls { get; } = [];
    public List<Document> SemanticInput { get; } = [];
    public List<string> StoredTokens { get; } = [];
    public List<string> DeletedTokens { get; } = [];
    public List<AuditEntry> Audit { get; } = [];

    public string? FailAt { get; set; }
    public bool FailAuditOn(AuditEventType type) => FailingAudit.Contains(type);
    public HashSet<AuditEventType> FailingAudit { get; } = [];
    public CancellationTokenSource? CancelAt { get; set; }
    public string? CancelStep { get; set; }

    private void Step(string name, CancellationToken ct)
    {
        Calls.Add(name);
        if (CancelStep == name)
            CancelAt?.Cancel();
        ct.ThrowIfCancellationRequested();
        if (FailAt == name)
            throw new Core.Exceptions.AnonymizationPipelineException($"{name} ausgefallen");
    }

    // ── Datei + OCR ─────────────────────────────────────────────────────────────────────────────────────
    public IReadOnlyList<string> SupportedExtensions => [".txt", ".docx", ".pdf"];

    public Task<Document> ExtractTextAsync(string filePath, CancellationToken cancellationToken = default)
    {
        Step("file", cancellationToken);
        return Task.FromResult(new Document(Guid.CreateVersion7(), filePath, Files[filePath], []));
    }

    public bool CanProcess(string filePath) => Path.GetExtension(filePath) is ".png" or ".pdf";

    public Task<string> ExtractTextFromImageAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        Step("ocr", cancellationToken);
        return Task.FromResult(Scans[imagePath]);
    }

    // ── Erkennung ───────────────────────────────────────────────────────────────────────────────────────
    public Task<Document> DetectEntitiesAsync(Document document, CancellationToken cancellationToken = default)
    {
        Step("dsgvo", cancellationToken);
        return Task.FromResult(Mark(document, Persons, EntityType.Person));
    }

    public Task<Document> DetectDvgwEntitiesAsync(Document document, CancellationToken cancellationToken = default)
    {
        Step("dvgw", cancellationToken);
        return Task.FromResult(Mark(document, Stations, EntityType.StationId));
    }

    public string ActiveRulesetVersion => "test";
    public string ModelVersion => "test";

    public Task<Document> AnalyzeContextAsync(Document document, CancellationToken cancellationToken = default)
    {
        Step("semantic", cancellationToken);
        SemanticInput.Add(document);
        return Task.FromResult(Mark(document, AiPersons, EntityType.Person));
    }

    public Task<IReadOnlyList<PrivacyRisk>> AssessRisksAsync(Document document, CancellationToken cancellationToken = default)
    {
        var risks = new List<PrivacyRisk>();
        foreach (var organisation in Organisations)
            for (var i = document.RawText.IndexOf(organisation, StringComparison.Ordinal); i >= 0;
                 i = document.RawText.IndexOf(organisation, i + organisation.Length, StringComparison.Ordinal))
                if (!document.Entities.Any(e => i < e.EndIndex && e.StartIndex < i + organisation.Length))
                    risks.Add(new PrivacyRisk(PrivacyRiskKind.Organisation, i, i + organisation.Length, "Organisation"));
        foreach (var place in Places)
        {
            for (var i = document.RawText.IndexOf(place, StringComparison.Ordinal); i >= 0;
                 i = document.RawText.IndexOf(place, i + place.Length, StringComparison.Ordinal))
            {
                if (!document.Entities.Any(e => i < e.EndIndex && e.StartIndex < i + place.Length))
                    risks.Add(new PrivacyRisk(PrivacyRiskKind.Location, i, i + place.Length, "Ort"));
                if (OnlyFirstPlace)
                    break;
            }
        }
        return Task.FromResult<IReadOnlyList<PrivacyRisk>>(risks);
    }

    private static Document Mark(Document document, IEnumerable<string> values, EntityType type)
    {
        var entities = document.Entities.ToList();
        foreach (var value in values)
        {
            for (var i = document.RawText.IndexOf(value, StringComparison.Ordinal); i >= 0;
                 i = document.RawText.IndexOf(value, i + value.Length, StringComparison.Ordinal))
            {
                if (!entities.Any(e => i < e.EndIndex && e.StartIndex < i + value.Length))
                    entities.Add(new Entity(type, i, i + value.Length, value));
            }
        }
        return new Document(document.Id, document.FilePath, document.RawText, entities.OrderBy(e => e.StartIndex).ToList());
    }

    // ── Angriff ─────────────────────────────────────────────────────────────────────────────────────────
    public int AttackPatternCount => 27;

    public Task<RiskScore> SimulateAsync(Document anonymizedDocument, CancellationToken cancellationToken = default)
    {
        Step("attack", cancellationToken);
        var text = anonymizedDocument.RawText;
        var hits = Attackable
            .Select(a => (a, Index: text.IndexOf(a.Value, StringComparison.Ordinal)))
            .Where(x => x.Index >= 0)
            .Select(x => (x.a.Pattern, x.a.Weight, Start: x.Index, End: x.Index + x.a.Value.Length))
            .ToList();
        if (CombinationRisk)
            hits.Add(("KX-05", 0.15, 0, text.Length));
        var value = 1 - hits.Aggregate(1.0, (keep, h) => keep * (1 - h.Weight));
        return Task.FromResult(new RiskScore(Math.Round(value, 4), hits.Select(h => $"{h.Pattern} [I-01] Befund (Zeichen {h.Start}–{h.End})").ToList())
        {
            Locations = hits.Select(h => new RiskLocation(h.Pattern, h.Start, h.End)).ToList(),
        });
    }

    // ── Platzhalter + Vault ─────────────────────────────────────────────────────────────────────────────
    public Task<(Document AnonymizedDocument, IReadOnlyList<Token> Tokens)> TokenizeAsync(Document document, CancellationToken cancellationToken = default)
    {
        Step("tokenize", cancellationToken);
        var text = document.RawText;
        var tokens = new List<Token>();
        var code = PlaceholderFormat.NewCode();
        var byValue = new Dictionary<(EntityType, string), Token>();
        var numbers = new Dictionary<string, int>();
        foreach (var e in document.Entities.OrderBy(e => e.StartIndex))
        {
            if (byValue.ContainsKey((e.Type, e.OriginalValue)))
                continue;
            var label = e.Label ?? PlaceholderFormat.Label(e.Type);
            var number = numbers[label] = numbers.GetValueOrDefault(label) + 1;
            var token = new Token(PlaceholderFormat.Create(label, number, code), document.Id, e.Type);
            byValue[(e.Type, e.OriginalValue)] = token;
            tokens.Add(token);
            Originals[token.Value] = (token, e.OriginalValue);
        }
        foreach (var e in document.Entities.OrderByDescending(e => e.StartIndex))
            text = text[..e.StartIndex] + byValue[(e.Type, e.OriginalValue)].Value + text[e.EndIndex..];
        StoredTokens.AddRange(tokens.Select(t => t.Value));
        return Task.FromResult<(Document, IReadOnlyList<Token>)>((new Document(document.Id, document.FilePath, text, []), tokens));
    }

    public Dictionary<string, (Token Token, string Original)> Originals { get; } = [];
    public List<Guid> DetokenizedFor { get; } = [];
    /// <summary>Phase 15c: wie die echte Engine einen Fehler mit Art und Ausschnitt werfen.</summary>
    public Core.Exceptions.TokenVerificationException? NextDetokenizeError { get; set; }

    public Task<string> DetokenizeAsync(string anonymizedText, Guid documentId, UserRole requesterRole, CancellationToken cancellationToken = default)
    {
        Step("detokenize", cancellationToken);
        if (requesterRole != UserRole.Operator)
            throw new UnauthorizedAccessException("nur Operator");
        DetokenizedFor.Add(documentId);
        if (NextDetokenizeError is { } error)
            throw error;
        var text = PlaceholderFormat.Canonical.Replace(anonymizedText, m =>
            Originals.TryGetValue(m.Value, out var entry) && entry.Token.DocumentId == documentId
                ? entry.Original
                : throw new Core.Exceptions.TokenVerificationException("Unbekannter Platzhalter"));
        // Wie die echte Engine: übrig gebliebene Platzhalter-Reste brechen ab (vereinfacht: Trennpunkt oder „[Bezeichnung N]“).
        if (text.Contains('·', StringComparison.Ordinal) || Codeless().IsMatch(text))
            throw new Core.Exceptions.TokenVerificationException("Beschädigter Platzhalter");
        return Task.FromResult(text);
    }

    /// <summary>Wie die echte Reparatur, nur einfacher: gespeicherte Platzhalter in anderer Schreibweise werden ersetzt.</summary>
    public Task<PlaceholderRepair> RepairPlaceholdersAsync(string text, Guid? documentId = null, CancellationToken cancellationToken = default)
    {
        Step("repair", cancellationToken);
        var repaired = 0;
        if (documentId is { } id)
        {
            text = Codeless().Replace(text, m =>
            {
                var token = Originals.Values.Select(e => e.Token).FirstOrDefault(t => t.DocumentId == id && t.Value.StartsWith(m.Value[..^1] + " · ", StringComparison.Ordinal));
                if (token is null)
                    return m.Value;
                repaired++;
                return token.Value;
            });
        }
        var codesMissing = documentId is null && Codeless().IsMatch(text);
        foreach (var token in Originals.Keys)
        {
            text = Regex.Replace(text, Regex.Escape(token), m =>
            {
                if (m.Value == token)
                    return m.Value;
                repaired++;
                return token;
            }, RegexOptions.IgnoreCase);
        }
        return Task.FromResult(new PlaceholderRepair(text, repaired, codesMissing));
    }

    public Task<string?> FindDocumentCodeAsync(Guid documentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Originals.Values.Where(e => e.Token.DocumentId == documentId)
            .Select(e => PlaceholderFormat.TryParse(e.Token.Value, out _, out _, out var code) ? code : null).FirstOrDefault());

    public Task DeleteTokenAsync(string tokenValue, CancellationToken cancellationToken = default)
    {
        DeletedTokens.Add(tokenValue);
        return Task.CompletedTask;
    }

    public Task StoreTokenAsync(Token token, string originalValue, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task StoreTokensAsync(IReadOnlyList<(Token Token, string OriginalValue)> entries, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<(Token Token, string OriginalValue)?> RetrieveTokenAsync(string tokenValue, CancellationToken cancellationToken = default) =>
        Task.FromResult<(Token, string)?>(Originals.TryGetValue(tokenValue, out var e) ? (e.Token, e.Original) : null);
    public Task<bool> VerifyIntegrityAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
    public List<Guid> DeletedDocuments { get; } = [];
    public Task<bool> IsDocumentCodeTakenAsync(string code, CancellationToken cancellationToken = default) =>
        Task.FromResult(Originals.Keys.Any(k => k.EndsWith($" · {code}]", StringComparison.Ordinal)));
    public List<string> FindDocumentCalls { get; } = [];
    public Task<Guid?> FindDocumentByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        FindDocumentCalls.Add(code);
        return Task.FromResult(Originals.Values.Where(e => e.Token.Value.EndsWith($" · {code}]", StringComparison.Ordinal))
            .Select(e => (Guid?)e.Token.DocumentId).FirstOrDefault());
    }

    [GeneratedRegex(@"\[\p{L}[\p{L}-]* [1-9][0-9]*\]")]
    private static partial Regex Codeless();
    public Task DeleteDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        DeletedDocuments.Add(documentId);
        foreach (var key in Originals.Where(e => e.Value.Token.DocumentId == documentId).Select(e => e.Key).ToList())
            Originals.Remove(key);
        return Task.CompletedTask;
    }
    public Task<long> GetTokenCountAsync(CancellationToken cancellationToken = default) => Task.FromResult((long)StoredTokens.Count);

    // ── Audit ───────────────────────────────────────────────────────────────────────────────────────────
    public Task<AuditEntry> AppendAsync(AuditEventType eventType, string userId, Guid? documentId, string details, CancellationToken cancellationToken = default)
    {
        if (FailingAudit.Contains(eventType))
            throw new Core.Exceptions.VaultException("Audit-Speicher nicht beschreibbar");
        var entry = new AuditEntry(Guid.CreateVersion7(), Now ?? DateTimeOffset.UtcNow, eventType, userId, documentId, details, Audit.LastOrDefault()?.Hash,
            $"{Audit.Count:x64}");
        Audit.Add(entry);
        return Task.FromResult(entry);
    }

    public Task<IReadOnlyList<AuditEntry>> GetEntriesForDocumentAsync(Guid documentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AuditEntry>>(Audit.Where(a => a.DocumentId == documentId).ToList());

    public Task<IReadOnlyList<AuditEntry>> GetEntriesForPeriodAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AuditEntry>>(Audit.Where(a => a.Timestamp >= from && a.Timestamp <= to).ToList());

    /// <summary>Zeit für neue Audit-Einträge (<c>null</c> = jetzt).</summary>
    public DateTimeOffset? Now { get; set; }
    public bool ChainIntact { get; set; } = true;

    public Task<bool> VerifyChainIntegrityAsync(CancellationToken cancellationToken = default) => Task.FromResult(ChainIntact);

    // ── Verlauf ─────────────────────────────────────────────────────────────────────────────────────────
    public List<(Guid Id, string User, ProcessingMode Mode, int Count, double Risk, string Text)> HistoryEntries { get; } = [];
    public Dictionary<Guid, DateTimeOffset> HistoryReleased { get; } = [];
    public int RetentionDays { get; set; } = HistoryRetention.DefaultDays;
    public bool FailHistory { get; set; }

    public Task AddAsync(Guid documentId, string userName, ProcessingMode mode, int placeholderCount, double risk, string anonymizedText,
        CancellationToken cancellationToken = default)
    {
        if (FailHistory)
            throw new Core.Exceptions.VaultException("Verlauf nicht beschreibbar");
        HistoryEntries.Add((documentId, userName, mode, placeholderCount, risk, anonymizedText));
        HistoryReleased[documentId] = Now ?? DateTimeOffset.UtcNow;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<HistoryEntry>> ListAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<string> GetTextAsync(Guid documentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task RemoveAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        HistoryEntries.RemoveAll(h => h.Id == documentId);
        return Task.CompletedTask;
    }

    public Task<int> GetRetentionDaysAsync(CancellationToken cancellationToken = default) => Task.FromResult(RetentionDays);

    public Task SetRetentionDaysAsync(int days, CancellationToken cancellationToken = default)
    {
        if (!HistoryRetention.IsValid(days))
            throw new ArgumentOutOfRangeException(nameof(days));
        RetentionDays = days;
        return Task.CompletedTask;
    }

    /// <summary>Stichtage, mit denen gelöscht wurde.</summary>
    public List<DateTimeOffset> Cutoffs { get; } = [];

    public Task<int> RemoveReleasedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
    {
        Cutoffs.Add(cutoff);
        return Task.FromResult(HistoryEntries.RemoveAll(h => HistoryReleased[h.Id] < cutoff));
    }
}
