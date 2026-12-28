using System;
using Microsoft.Extensions.Logging;

namespace SkyCD.Logging.Logger;

internal sealed class RedactingLogger(ILogger inner) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return inner.BeginScope(DiagnosticSecretMasker.Sanitize(state.ToString()));
    }

    public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
        {
            return;
        }

        var message = formatter(state, exception);
        if (exception is not null)
        {
            message = string.IsNullOrEmpty(message) ? exception.ToString() : message + Environment.NewLine + exception;
        }

        var safeEventId = eventId.Name is null
            ? eventId
            : new EventId(eventId.Id, DiagnosticSecretMasker.Sanitize(eventId.Name));
        var safeMessage = DiagnosticSecretMasker.Sanitize(message);

        // A provider can inspect state and exceptions without invoking the formatter.
        inner.Log(logLevel, safeEventId, safeMessage, null, static (text, _) => text);
    }
}
