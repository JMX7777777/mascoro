using Mascoro.Core.Domain;
using Mascoro.Core.Engines;

namespace Mascoro.Security.Tests.Attacks;

/// <summary>Test-Engines: melden genau die vorgegebenen Werte (Position wird im Text gesucht) und merken sich die Eingabe.</summary>
internal sealed class FakeEngines : IDsgvoEngine, IDvgwEngine, ISemanticPrivacyEngine
{
    public List<(EntityType Type, string Value)> Rules { get; } = [];
    public List<string> AiPersons { get; } = [];
    public List<(PrivacyRiskKind Kind, string Value)> Risks { get; } = [];
    public Exception? Failure { get; set; }
    public List<Document> Seen { get; } = [];
    public List<Document> SemanticSeen { get; } = [];

    public string ModelVersion => "fake";

    public Task<Document> DetectEntitiesAsync(Document document, CancellationToken cancellationToken = default) =>
        Task.FromResult(Add(document, Rules.Where(r => !IsDvgw(r.Type))));

    public Task<Document> DetectDvgwEntitiesAsync(Document document, CancellationToken cancellationToken = default) =>
        Task.FromResult(Add(document, Rules.Where(r => IsDvgw(r.Type))));

    public string ActiveRulesetVersion => "fake";

    public Task<Document> AnalyzeContextAsync(Document document, CancellationToken cancellationToken = default)
    {
        if (Failure is not null)
            throw Failure;
        SemanticSeen.Add(document);
        return Task.FromResult(Add(document, AiPersons.Select(p => (EntityType.Person, p))));
    }

    public Task<IReadOnlyList<PrivacyRisk>> AssessRisksAsync(Document document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Seen.Add(document);
        SemanticSeen.Add(document);
        IReadOnlyList<PrivacyRisk> risks = Risks.Select(r =>
        {
            var start = document.RawText.IndexOf(r.Value, StringComparison.Ordinal);
            return new PrivacyRisk(r.Kind, start, start + r.Value.Length, "Hinweis");
        }).ToList();
        return Task.FromResult(risks);
    }

    private Document Add(Document document, IEnumerable<(EntityType Type, string Value)> found)
    {
        Seen.Add(document);
        var entities = document.Entities.ToList();
        foreach (var (type, value) in found)
        {
            var start = document.RawText.IndexOf(value, StringComparison.Ordinal);
            if (start >= 0)
                entities.Add(new Entity(type, start, start + value.Length, value));
        }
        return new Document(document.Id, document.FilePath, document.RawText, entities);
    }

    private static bool IsDvgw(EntityType type) => (int)type is >= 100 and < 999;
}
