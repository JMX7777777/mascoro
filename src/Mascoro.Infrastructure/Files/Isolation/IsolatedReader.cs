using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Mascoro.Core.Exceptions;

namespace Mascoro.Infrastructure.Files.Isolation;

/// <summary>
/// Startet für jeden Auftrag einen eigenen, kurzlebigen Leser-Prozess (Phase 18) und überwacht ihn: Zeitlimit,
/// Speichergrenze, Größengrenze der Antwort. Stürzt der Leser ab, hängt er oder antwortet er Unsinn, wird er beendet und
/// es gibt eine <see cref="DocumentProcessingException"/> — nie Teiltext und nie ein Rückfall auf das Lesen im
/// Hauptprogramm (Fail-Closed). Die Fehlerausgabe des Lesers wird verworfen, nie protokolliert (könnte Inhalt enthalten).
/// </summary>
public sealed class IsolatedReader
{
    /// <summary>Meldung, wenn der Leser abstürzt oder Unverständliches antwortet.</summary>
    public const string Stopped = "Die Datei konnte nicht gelesen werden – das Lesen wurde abgebrochen, um Mascoro zu schützen.";

    /// <summary>Meldung, wenn der Leser das Zeitlimit überschreitet.</summary>
    public const string TooSlow = "Die Datei konnte nicht rechtzeitig gelesen werden.";

    /// <summary>Längere Meldungen des Lesers werden nicht übernommen (eine Alltagsmeldung ist kurz).</summary>
    private const int MaxMessageLength = 300;

    private readonly ReaderCommand _command;
    private readonly ReaderLimits _limits;

    public IsolatedReader(ReaderCommand command, ReaderLimits? limits = null)
    {
        _command = command ?? throw new ArgumentNullException(nameof(command));
        _limits = limits ?? new ReaderLimits();
    }

    /// <summary>Nur für Tests: Prozess-Id des zuletzt gestarteten Lesers.</summary>
    internal int? LastProcessId { get; private set; }

    /// <summary>Führt einen Auftrag aus. <see cref="FailureResult"/> wird zur <see cref="DocumentProcessingException"/>.</summary>
    internal async Task<ReaderResponse> RunAsync(ReaderRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        using var process = new Process { StartInfo = StartInfo() };
        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            throw new DocumentProcessingException(Stopped);
        }
        LastProcessId = process.Id;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_limits.Timeout);

        var drain = process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
        var send = SendAsync(process.StandardInput.BaseStream, request, timeout.Token);
        var receive = Task.Run(() => ReaderProtocol.ReadResponse(process.StandardOutput.BaseStream, _limits.MaxResponseBytes), CancellationToken.None);

        ReaderResponse response;
        try
        {
            response = await receive.WaitAsync(timeout.Token).ConfigureAwait(false);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            if (process.ExitCode != 0)
                throw new DocumentProcessingException(Stopped);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw new DocumentProcessingException(TooSlow);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            throw new DocumentProcessingException(Stopped);
        }
        finally
        {
            Stop(process);
            await Observe(send, receive, drain).ConfigureAwait(false);
        }

        return response is FailureResult failure
            ? throw new DocumentProcessingException(IsEverydayMessage(failure.Message) ? failure.Message : Stopped)
            : response;
    }

    private ProcessStartInfo StartInfo()
    {
        var start = new ProcessStartInfo(_command.FileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in _command.Arguments)
            start.ArgumentList.Add(argument);
        start.Environment["DOTNET_GCHeapHardLimit"] = "0x" + _limits.MemoryLimitBytes.ToString("X", CultureInfo.InvariantCulture);
        return start;
    }

    private static async Task SendAsync(Stream input, ReaderRequest request, CancellationToken cancellationToken)
    {
        await using (input.ConfigureAwait(false))
        {
            var buffer = new MemoryStream();
            ReaderProtocol.WriteRequest(buffer, request);
            buffer.Position = 0;
            await buffer.CopyToAsync(input, cancellationToken).ConfigureAwait(false);
        }
    }

    private static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // schon beendet
        }
    }

    /// <summary>Nebenaufgaben enden mit dem Prozess; ihre Fehler (abgebrochene Leitungen) sind schon als Ergebnis behandelt.</summary>
    private static async Task Observe(params Task[] tasks)
    {
        foreach (var task in tasks)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
#pragma warning disable CA1031 // bewusst: Fehler der Nebenaufgaben ändern das Ergebnis nicht mehr
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }
    }

    private static bool IsEverydayMessage(string message) =>
        message.Length is > 0 and <= MaxMessageLength && !message.Any(char.IsControl);
}
