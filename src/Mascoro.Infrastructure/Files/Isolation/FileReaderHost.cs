using Mascoro.Core.Exceptions;
using Mascoro.Infrastructure.Ocr;

namespace Mascoro.Infrastructure.Files.Isolation;

/// <summary>
/// Der abgeschottete Datei-Leser (Phase 18): läuft in einem eigenen, kurzlebigen Prozess, liest genau einen Auftrag von der
/// Standard-Eingabe und schreibt genau eine Antwort auf die Standard-Ausgabe. Er kennt weder Pfad noch Dateinamen und
/// schreibt nichts auf die Platte. Stürzt er an einer präparierten Datei ab, endet nur dieser Prozess.
/// </summary>
public static class FileReaderHost
{
    /// <summary>Startargument, mit dem Mascoro als Leser statt mit Oberfläche startet.</summary>
    public const string Argument = "--mascoro-file-reader";

    /// <summary>Meldung für Fehler, deren eigener Text Pfad oder Inhalt enthalten könnte.</summary>
    internal const string Unreadable = "Die Datei konnte nicht gelesen werden.";

    /// <summary>Beantwortet einen Auftrag über Standard-Ein-/Ausgabe (Einstieg des Leser-Prozesses).</summary>
    public static int RunOnConsole() => RunOnConsole(testFormats: null);

    internal static int RunOnConsole(IReadOnlyDictionary<string, Func<byte[], string>>? testFormats)
    {
        // Die Antwort gehört allein dem Leser: Was eine Bibliothek sonst auf die Konsole schreibt, darf sie nicht verfälschen.
        var output = Console.OpenStandardOutput();
        Console.SetOut(TextWriter.Null);
        return Run(Console.OpenStandardInput(), output, testFormats);
    }

    /// <summary>Beantwortet einen Auftrag. Rückgabe 0 = beantwortet, 2 = Auftrag unlesbar (keine Antwort).</summary>
    public static int Run(Stream input, Stream output) => Run(input, output, testFormats: null);

    /// <param name="testFormats">Nur für Tests: zusätzliche Formate (Endung → Leser), die Abstürze und Hänger nachstellen.</param>
    internal static int Run(Stream input, Stream output, IReadOnlyDictionary<string, Func<byte[], string>>? testFormats)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        ReaderRequest request;
        try
        {
            request = ReaderProtocol.ReadRequest(input);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return 2;
        }

        ReaderResponse response;
        try
        {
            response = Handle(request, testFormats);
        }
        catch (DocumentProcessingException ex)
        {
            response = new FailureResult(ex.Message);
        }
#pragma warning disable CA1031 // Jeder andere Fehler wird zur festen Meldung — sein Text könnte Pfad oder Inhalt enthalten.
        catch (Exception)
#pragma warning restore CA1031
        {
            response = new FailureResult(Unreadable);
        }

        ReaderProtocol.WriteResponse(output, response);
        output.Flush();
        return 0;
    }

    private static ReaderResponse Handle(ReaderRequest request, IReadOnlyDictionary<string, Func<byte[], string>>? testFormats)
    {
        if (testFormats is not null && testFormats.TryGetValue(request.Extension, out var testFormat))
            return new TextResult(testFormat(request.Content));

        return request.Job switch
        {
            ReaderJob.Text => new TextResult(new FileEngine(request.Files).ExtractText(request.Extension, request.Content, CancellationToken.None)),
            ReaderJob.ScanImages => new ImagesResult(PdfScanImages.Read(request.Content, request.Ocr, CancellationToken.None)),
            _ => throw new InvalidDataException("Unbekannter Auftrag."),
        };
    }
}
