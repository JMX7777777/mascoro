using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Ocr;

/// <summary>
/// Startet Tesseract als eigenen Prozess. Vorteil: Ein Absturz durch ein präpariertes Bild trifft nur diesen Prozess,
/// nicht die App. Argumente werden einzeln übergeben (keine Shell, keine Einschleusung); Text kommt über stdout,
/// es entsteht keine Ausgabedatei. Bei Zeitüberschreitung oder Abbruch wird der Prozess samt Kindprozessen beendet.
/// </summary>
internal static class TesseractRunner
{
    /// <summary>Aufruf zusammenstellen: Argumente einzeln, Sprachdaten neben einem mitgelieferten Tesseract ausdrücklich (Phase 15f).</summary>
    internal static ProcessStartInfo CreateStartInfo(string executable, string imagePath, OcrOptions options)
    {
        var start = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        if (TesseractLocator.TessdataFor(start.FileName, options.TessdataDirectory, Directory.Exists) is { } tessdata)
        {
            start.ArgumentList.Add("--tessdata-dir");
            start.ArgumentList.Add(tessdata);
        }
        start.ArgumentList.Add(imagePath);
        start.ArgumentList.Add("stdout");
        start.ArgumentList.Add("-l");
        start.ArgumentList.Add(options.Language);
        return start;
    }

    /// <param name="started">Nur für Tests: erhält die Prozess-ID nach dem Start.</param>
    public static async Task<string> RunAsync(
        string executable, string imagePath, OcrOptions options, int pages, CancellationToken cancellationToken, Action<int>? started = null)
    {
        var start = CreateStartInfo(executable, imagePath, options);

        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
        }
        catch (Win32Exception)
        {
            throw new DocumentProcessingException("Texterkennung nicht möglich: Tesseract konnte nicht gestartet werden.");
        }
        started?.Invoke(process.Id);

        // Beide Kanäle sofort lesen, sonst blockiert Tesseract bei vollem Puffer.
        var stdout = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(options.PageTimeout * Math.Max(1, pages));
        try
        {
            await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Stop(process);
            cancellationToken.ThrowIfCancellationRequested();
            throw new DocumentProcessingException("Die Texterkennung hat das Zeitlimit überschritten und wurde abgebrochen.");
        }

        var text = await stdout.ConfigureAwait(false);
        _ = await stderr.ConfigureAwait(false); // Fehlertext bewusst verworfen: kann Pfade enthalten.
        if (process.ExitCode != 0)
            throw new DocumentProcessingException($"Die Texterkennung ist fehlgeschlagen (Tesseract-Fehlercode {process.ExitCode}).");
        return text;
    }

    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(5000);
        }
        catch (InvalidOperationException)
        {
            // bereits beendet
        }
        catch (Win32Exception)
        {
            // Beenden verweigert/fehlgeschlagen — der Prozess endet spätestens mit seiner Arbeit
        }
    }
}
