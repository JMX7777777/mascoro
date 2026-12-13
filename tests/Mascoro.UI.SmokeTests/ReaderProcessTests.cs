using System.Diagnostics;
using System.Text;
using Mascoro.Infrastructure.Files.Isolation;
using FluentAssertions;
using Xunit.Abstractions;

namespace Mascoro.UI.SmokeTests;

/// <summary>
/// Phase 18: Die echte, gebaute App antwortet mit <see cref="FileReaderHost.Argument"/> als abgeschotteter Datei-Leser —
/// ohne Fenster. Braucht keinen Bildschirm und läuft darum auch in den Release-Läufen auf Windows, macOS und Linux.
/// </summary>
[Trait("Category", "Reader")]
public sealed class ReaderProcessTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _outputDir = Path.Combine(Path.GetTempPath(), "mascoro-reader-app", Guid.NewGuid().ToString("N"));
    private readonly string _documents = Directory.CreateTempSubdirectory("mascoro-reader-docs-").FullName;

    public void Dispose()
    {
        foreach (var dir in new[] { _outputDir, _documents })
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public async Task Built_app_reads_a_file_as_its_own_reader()
    {
        var app = await AppBuild.BuildAsync(_outputDir);
        var document = Path.Combine(_documents, "brief.txt");
        await File.WriteAllTextAsync(document, "Hallo aus dem Leser", Encoding.UTF8);
        var engine = new IsolatedFileEngine(new IsolatedReader(
            new ReaderCommand(app, [FileReaderHost.Argument]), new ReaderLimits { Timeout = TimeSpan.FromSeconds(30) }));

        await engine.ExtractTextAsync(document); // erster Start (Dateien kalt)
        var watch = Stopwatch.StartNew();
        var result = await engine.ExtractTextAsync(document);
        watch.Stop();

        result.RawText.Should().Be("Hallo aus dem Leser");
        output.WriteLine($"Mehrkosten je Datei (Start des Lesers): {watch.Elapsed.TotalMilliseconds:F0} ms");
    }
}
