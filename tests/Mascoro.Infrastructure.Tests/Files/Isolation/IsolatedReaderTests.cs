using System.Diagnostics;
using System.Text;
using Mascoro.Core.Exceptions;
using Mascoro.FileReader.TestHost;
using Mascoro.Infrastructure.Files;
using Mascoro.Infrastructure.Files.Isolation;
using Mascoro.Infrastructure.Ocr;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Files.Isolation;

/// <summary>
/// Phase 18: Der Leser läuft in einem eigenen Prozess. Was immer dort passiert — Absturz, Stapelüberlauf, Hängen,
/// Speicherhunger, Unsinn —, der aufrufende Prozess läuft weiter und bekommt eine Alltagsmeldung (Fail-Closed).
/// Die Testformate stellt <c>Mascoro.FileReader.TestHost</c> bereit.
/// </summary>
public sealed class IsolatedReaderTests
{
    private static readonly ReaderLimits TestLimits = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
        MemoryLimitBytes = 256L * 1024 * 1024,
    };

    private static IsolatedReader Reader(ReaderLimits? limits = null) => new(TestReader.Command, limits ?? TestLimits);

    private static ReaderRequest Request(string extension, byte[] content) =>
        new(ReaderJob.Text, extension, content, new FileEngineOptions(), new OcrOptions());

    private static ReaderRequest Text(string extension, string text) => Request(extension, Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task Text_is_read_in_another_process()
    {
        var reader = Reader();

        var response = await reader.RunAsync(Text(".txt", "Hallo"), default);

        response.Should().Be(new TextResult("Hallo"));
        reader.LastProcessId.Should().NotBe(Environment.ProcessId);
    }

    [Theory]
    [InlineData(".crash")]
    [InlineData(".overflow")]
    [InlineData(".garbage")]
    public async Task Broken_reader_is_reported_as_unreadable(string extension)
    {
        var act = () => Reader().RunAsync(Text(extension, "x"), default);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).WithMessage(IsolatedReader.Stopped);
    }

    [Fact]
    public async Task Hanging_reader_is_stopped_after_the_time_limit()
    {
        var watch = Stopwatch.StartNew();

        var act = () => Reader(new ReaderLimits { Timeout = TimeSpan.FromSeconds(2) }).RunAsync(Text(".hang", "x"), default);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).WithMessage("*nicht rechtzeitig*");
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Memory_hungry_reader_is_stopped()
    {
        var before = Process.GetCurrentProcess().WorkingSet64;

        var act = () => Reader().RunAsync(Text(".hog", "x"), default);

        await act.Should().ThrowAsync<DocumentProcessingException>();
        (Process.GetCurrentProcess().WorkingSet64 - before).Should().BeLessThan(100L * 1024 * 1024);
    }

    [Fact]
    public async Task Reader_process_runs_with_the_memory_limit()
    {
        var response = await Reader().RunAsync(Text(".limit", "x"), default);

        long.Parse(response.Should().BeOfType<TextResult>().Which.Text, System.Globalization.CultureInfo.InvariantCulture)
            .Should().BeLessThanOrEqualTo(TestLimits.MemoryLimitBytes);
    }

    [Fact]
    public async Task Noisy_reader_still_answers()
    {
        (await Reader().RunAsync(Text(".noisy", "x"), default)).Should().Be(new TextResult("ok"));
    }

    [Fact]
    public async Task Large_text_survives_the_round_trip()
    {
        var text = string.Concat(Enumerable.Repeat("Zeile mit Umlauten äöü und Ziffern 0123456789\n", 400_000));

        var response = await Reader().RunAsync(Text(".txt", text), default);

        response.Should().BeOfType<TextResult>().Which.Text.Should().Be(text);
    }

    [Fact]
    public async Task Cancelling_stops_the_reader_process()
    {
        var reader = Reader();
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

        var act = () => reader.RunAsync(Text(".hang", "x"), cancel.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        reader.LastProcessId.Should().NotBeNull();
        Running(reader.LastProcessId!.Value).Should().BeFalse("der abgebrochene Leser darf nicht weiterlaufen");
    }

    [Fact]
    public async Task Two_files_can_be_read_at_the_same_time()
    {
        var reader = Reader();

        var both = await Task.WhenAll(reader.RunAsync(Text(".txt", "eins"), default), reader.RunAsync(Text(".txt", "zwei"), default));

        both.Should().Equal(new TextResult("eins"), new TextResult("zwei"));
    }

    [Fact]
    public async Task Everyday_failure_message_is_passed_on()
    {
        var act = () => Reader().RunAsync(Text(".docx", "kein Word-Dokument"), default);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).Which.Message.Should().Contain("DOCX");
    }

    [Theory]
    [InlineData(".longmessage")]
    [InlineData(".controlmessage")]
    public async Task Unusual_failure_messages_are_replaced(string extension)
    {
        // Eine Alltagsmeldung ist kurz und einzeilig — alles andere könnte Inhalt der Datei transportieren.
        var act = () => Reader().RunAsync(Text(extension, "x"), default);

        (await act.Should().ThrowAsync<DocumentProcessingException>()).WithMessage(IsolatedReader.Stopped);
    }

    [Fact]
    public async Task Stray_console_output_does_not_spoil_the_answer()
    {
        // Schreibt eine Fremdbibliothek im Leser etwas auf die Konsole, darf das die Antwort nicht verfälschen.
        (await Reader().RunAsync(Text(".chatty", "x"), default)).Should().Be(new TextResult("ok"));
    }

    [Fact]
    public void The_path_is_never_passed_to_the_reader()
    {
        ReaderCommand.ForCurrentProcess().Arguments.Should().Equal(FileReaderHost.Argument);
    }

    [Fact]
    public void Limits_must_be_positive()
    {
        FluentActions.Invoking(() => new ReaderLimits { Timeout = TimeSpan.Zero }).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ReaderLimits { MemoryLimitBytes = 0 }).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new ReaderLimits { MaxResponseBytes = -1 }).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Default_limits_are_two_minutes_one_gibibyte_and_512_mebibytes()
    {
        var limits = new ReaderLimits();

        limits.Timeout.Should().Be(TimeSpan.FromMinutes(2));
        limits.MemoryLimitBytes.Should().Be(1024L * 1024 * 1024);
        limits.MaxResponseBytes.Should().Be(512L * 1024 * 1024);
    }

    private static bool Running(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
