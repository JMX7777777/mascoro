using Microsoft.Extensions.Logging;

namespace Mascoro.Infrastructure.Logging;

/// <summary>
/// Thread-sicherer Logging-Wrapper der automatisch alle Log-Nachrichten
/// durch <see cref="LogSanitizer"/> schleust, bevor sie ausgegeben werden.
/// Verhindert unbeabsichtigte PII-Leckage in Log-Dateien, Event-Logs, SIEM.
/// </summary>
/// <typeparam name="T">Der Typ, für den geloggt wird (wird als LogCategory verwendet).</typeparam>
public sealed class SecureLogger<T> : ILogger<T>
{
    private readonly ILogger<T> _innerLogger;

    public SecureLogger(ILogger<T> innerLogger)
    {
        _innerLogger = innerLogger ?? throw new ArgumentNullException(nameof(innerLogger));
    }

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        => _innerLogger.BeginScope(state);

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
        => _innerLogger.IsEnabled(logLevel);

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!_innerLogger.IsEnabled(logLevel))
            return;

        // Originalformatierung abrufen und dann bereinigen
        var originalMessage = formatter(state, exception);
        var sanitizedMessage = LogSanitizer.Sanitize(originalMessage);

        // Exception-Message ebenfalls bereinigen (kann PII enthalten)
        Exception? sanitizedEx = exception is not null
            ? new Exception(LogSanitizer.Sanitize(exception.Message))
            : null;

        _innerLogger.Log(
            logLevel,
            eventId,
            state,
            sanitizedEx,
            (_, _) => sanitizedMessage);
    }
}
