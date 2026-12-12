using Mascoro.Core.Domain;
using Mascoro.Core.Engines;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Detection;
using Microsoft.ML.OnnxRuntime;

namespace Mascoro.Infrastructure.Semantic;

/// <summary>
/// KI-Erkennung (Phase 8): ein lokales Erkennungsmodell (mehrsprachiges BERT, ≈ 180 MB, CPU, offline) findet Namen,
/// die keine Regel findet — ohne „Herr“/„Kunde:“ davor und nicht im Namensverzeichnis. Ergänzt die Regeln der
/// DSGVO-/DVGW-Engine; deren Fundstellen bleiben erhalten (eine längere, umschließende Fundstelle ersetzt eine kürzere).
/// Fail-Closed: fehlt das Modell oder wurde es verändert, wird abgebrochen statt ohne KI weiterzumachen.
/// Das Modell wird beim ersten Aufruf geprüft und geladen, danach wiederverwendet (threadsicher).
/// </summary>
public sealed class SemanticPrivacyEngine : ISemanticPrivacyEngine, IDisposable
{
    private readonly SemanticOptions _options;
    private readonly string _directory;
    private readonly Lock _gate = new();
    private OnnxTokenClassifier? _classifier;
    private NerTagger? _tagger;
    private bool _disposed;
    private int _active;   // laufende Rechnungen — die native Sitzung wird erst nach der letzten freigegeben

    public SemanticPrivacyEngine(SemanticOptions? options = null)
    {
        _options = options ?? new SemanticOptions();
        _directory = _options.ModelDirectory
            ?? NerModelFiles.Locate(NerModelFiles.BundledDirectory(AppContext.BaseDirectory), NerModelFiles.DefaultDirectory(), NerModelFiles.Manifest);
    }

    /// <summary>Sind die Modelldateien vorhanden? (Geprüft wird ihr Inhalt erst beim Laden.)</summary>
    public bool IsAvailable => NerModelFiles.IsPresent(_directory, NerModelFiles.Manifest);

    public string ModelVersion => NerModelFiles.Version;

    public Task<Document> AnalyzeContextAsync(Document document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(async () =>
        {
            var tagger = Acquire();
            try
            {
                return await DetectionPipeline.RunAsync(document, [new NerRecognizer(tagger, _options)], cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Release();
            }
        }, cancellationToken);
    }

    public Task<IReadOnlyList<PrivacyRisk>> AssessRisksAsync(Document document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() =>
        {
            try
            {
                var tagger = Acquire();
                try
                {
                    return SemanticRiskAnalyzer.Analyze(document, tagger, cancellationToken);
                }
                finally
                {
                    Release();
                }
            }
            catch (OnnxRuntimeException)
            {
                throw new AnonymizationPipelineException("Die KI-Risikoanalyse ist fehlgeschlagen.");
            }
        }, cancellationToken);
    }

    /// <summary>Lädt das Modell bei Bedarf und meldet eine laufende Rechnung an — zu jedem Aufruf gehört genau ein <see cref="Release"/>.</summary>
    private NerTagger Acquire()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var tagger = _tagger ?? Load();
            _active++;
            return tagger;
        }
    }

    private void Release()
    {
        lock (_gate)
        {
            _active--;
            if (_disposed && _active == 0)
                FreeModel();
        }
    }

    /// <summary>Nur unter _gate aufrufen (aus <see cref="Acquire"/>).</summary>
    private NerTagger Load()
    {
        NerModelFiles.Verify(_directory, NerModelFiles.Manifest);
        try
        {
            var tokenizer = WordPieceTokenizer.Load(Path.Combine(_directory, NerModelFiles.VocabularyFile));
            _classifier = new OnnxTokenClassifier(Path.Combine(_directory, NerModelFiles.ModelFile));
            return _tagger = new NerTagger(tokenizer, _classifier);
        }
        catch (Exception e) when (e is OnnxRuntimeException or InvalidDataException or IOException)
        {
            throw new AnonymizationPipelineException("Das KI-Erkennungsmodell konnte nicht geladen werden.");
        }
    }

    /// <summary>Neue Rechnungen werden sofort abgelehnt; die native Sitzung wird freigegeben, sobald keine mehr läuft
    /// (sonst gibt sie Speicher frei, den eine laufende Rechnung noch benutzt → Absturz des ganzen Prozesses).</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            if (_active == 0)
                FreeModel();
        }
    }

    private void FreeModel()
    {
        _classifier?.Dispose();
        _classifier = null;
        _tagger = null;
    }

    /// <summary>Übersetzt Modell-Fundstellen in Kandidaten der gemeinsamen Erkennungs-Pipeline.</summary>
    private sealed class NerRecognizer(NerTagger tagger, SemanticOptions options) : Recognizer
    {
        public override IEnumerable<Candidate> Find(string text, CancellationToken cancellationToken)
        {
            IReadOnlyList<NerSpan> spans;
            try
            {
                spans = tagger.Find(text, Math.Min(options.PersonThreshold, options.SingleWordPersonThreshold), cancellationToken);
            }
            catch (OnnxRuntimeException)
            {
                // Ohne InnerException: Fehlermeldungen dürfen keinen Dokumenttext tragen.
                throw new AnonymizationPipelineException("Die KI-Erkennung ist fehlgeschlagen.");
            }

            foreach (var span in spans.Where(s => s.Kind == NerKind.Person))
            {
                if (PersonSpanFilter.Refine(text, span, options.SingleWordPersonThreshold, options.PersonThreshold) is { } refined)
                    yield return new Candidate(EntityType.Person, refined.Start, refined.End);
            }
        }
    }
}
