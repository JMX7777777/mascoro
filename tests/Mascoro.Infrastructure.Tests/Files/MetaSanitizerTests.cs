using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Files;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Files;

/// <summary>
/// RED: Allgemeines Verhalten des MetaSanitizers — Original bleibt unverändert, nichts wird überschrieben,
/// bei Fehlern bleibt keine (Teil-)Ausgabe zurück (Fail-Closed), gemeldet werden nur Namen, nie Werte.
/// </summary>
public sealed class MetaSanitizerTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly MetaSanitizer _sanitizer = new();

    public void Dispose() => _dir.Dispose();

    private string Txt(string name, string content) => _dir.Write(name, Encoding.UTF8.GetBytes(content));

    [Fact]
    public async Task Text_files_have_no_embedded_metadata_and_are_copied_unchanged()
    {
        var source = Txt("a.txt", "Hallo Welt");

        var removed = await _sanitizer.SanitizeAsync(source, _dir.File("b.txt"));

        removed.Should().BeEmpty();
        File.ReadAllText(_dir.File("b.txt")).Should().Be("Hallo Welt");
    }

    [Fact]
    public async Task Relative_paths_are_rejected()
    {
        var source = Txt("a.txt", "x");

        var act1 = () => _sanitizer.SanitizeAsync("a.txt", _dir.File("b.txt"));
        var act2 = () => _sanitizer.SanitizeAsync(source, "b.txt");

        await act1.Should().ThrowAsync<ArgumentException>();
        await act2.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Output_must_not_be_the_source_file()
    {
        var source = Txt("a.txt", "x");

        var act = () => _sanitizer.SanitizeAsync(source, source);

        await act.Should().ThrowAsync<ArgumentException>();
        File.ReadAllText(source).Should().Be("x");
    }

    [Fact]
    public async Task Output_must_keep_the_file_format()
    {
        var source = Txt("a.txt", "x");

        var act = () => _sanitizer.SanitizeAsync(source, _dir.File("b.csv"));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Existing_output_file_is_never_overwritten()
    {
        var source = Txt("a.txt", "neu");
        var existing = Txt("b.txt", "wichtig");

        var act = () => _sanitizer.SanitizeAsync(source, existing);

        await act.Should().ThrowAsync<DocumentProcessingException>();
        File.ReadAllText(existing).Should().Be("wichtig");
    }

    [Fact]
    public async Task Unsupported_formats_are_rejected()
    {
        var source = Txt("a.exe", "MZ");

        var act = () => _sanitizer.SanitizeAsync(source, _dir.File("b.exe"));

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Fact]
    public async Task Outlook_msg_is_rejected_with_a_hint_to_use_eml()
    {
        var source = _dir.Write("a.msg", [0xD0, 0xCF, 0x11, 0xE0]);

        var act = () => _sanitizer.SanitizeAsync(source, _dir.File("b.msg"));

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain(".eml");
        File.Exists(_dir.File("b.msg")).Should().BeFalse();
    }

    [Fact]
    public async Task Failure_leaves_neither_output_nor_temporary_files_and_reveals_no_name()
    {
        var source = Txt("Max_Mustermann.docx", "kein Word-Dokument");

        var act = () => _sanitizer.SanitizeAsync(source, _dir.File("Max_Mustermann_bereinigt.docx"));

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().NotContain("Mustermann");
        Directory.GetFiles(_dir.Path).Should().ContainSingle().Which.Should().Be(source);
    }

    [Fact]
    public async Task Missing_source_file_is_reported()
    {
        var act = () => _sanitizer.SanitizeAsync(_dir.File("fehlt.txt"), _dir.File("b.txt"));

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Fact]
    public async Task Source_larger_than_the_limit_is_rejected()
    {
        var sanitizer = new MetaSanitizer(new FileEngineOptions { MaxFileSizeBytes = 3 });
        var source = Txt("a.txt", "zu lang");

        var act = () => sanitizer.SanitizeAsync(source, _dir.File("b.txt"));

        await act.Should().ThrowAsync<DocumentProcessingException>();
    }

    [Fact]
    public async Task Cancellation_is_honoured()
    {
        var source = Txt("a.txt", "x");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => _sanitizer.SanitizeAsync(source, _dir.File("b.txt"), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        File.Exists(_dir.File("b.txt")).Should().BeFalse();
    }

    [Fact]
    public async Task Unsanitized_working_copies_never_appear_in_the_output_folder_and_are_cleaned_up()
    {
        // Die Arbeitskopie ist anfangs das unbereinigte Original — im Zielordner (z. B. OneDrive) könnte
        // ein Sync-Programm sie hochladen. Sie gehört in einen privaten Arbeitsordner.
        using var workRoot = new TempDirectory();
        var sanitizer = new MetaSanitizer(new FileEngineOptions(), workRoot.Path);
        var outputDir = Directory.CreateDirectory(_dir.File("ziel")).FullName;
        var source = OfficeFixtures.Docx(_dir.File("quelle.docx"), [OfficeFixtures.Para(OfficeFixtures.Run("Text"))],
            doc => doc.PackageProperties.Creator = "Erika Pruefer");
        var seen = new List<string>();
        using var watcher = new FileSystemWatcher(outputDir) { IncludeSubdirectories = true, EnableRaisingEvents = true };
        watcher.Created += (_, e) => { lock (seen) seen.Add(e.Name ?? ""); };
        watcher.Renamed += (_, e) => { lock (seen) seen.Add(e.OldName ?? ""); };

        await sanitizer.SanitizeAsync(source, Path.Combine(outputDir, "sauber.docx"));
        await Task.Delay(300);

        Directory.GetFileSystemEntries(outputDir).Select(Path.GetFileName).Should().Equal("sauber.docx");
        lock (seen) seen.Should().OnlyContain(n => !n.EndsWith(".tmp.docx", StringComparison.Ordinal),
            "nur bereinigter Inhalt darf in den Zielordner gelangen");
        Directory.GetFileSystemEntries(workRoot.Path).Should().BeEmpty("Arbeitsordner werden immer aufgeräumt");
    }

    [Fact]
    public async Task Working_folder_is_cleaned_up_after_a_failure_too()
    {
        using var workRoot = new TempDirectory();
        var sanitizer = new MetaSanitizer(new FileEngineOptions(), workRoot.Path);
        var source = Txt("kaputt.docx", "kein Word-Dokument");

        var act = () => sanitizer.SanitizeAsync(source, _dir.File("sauber.docx"));

        await act.Should().ThrowAsync<DocumentProcessingException>();
        Directory.GetFileSystemEntries(workRoot.Path).Should().BeEmpty();
    }
}
