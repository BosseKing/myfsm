using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace FsmHub.IntegrationTests.Infrastructure;

public sealed record CapturedLog(LogLevel Level, string Category, string Message);

/// <summary>Capture les logs de l'API pour les vérifier dans les tests.</summary>
public sealed class TestLogSink : ILoggerProvider
{
    private readonly ConcurrentQueue<CapturedLog> _logs = new();

    public IReadOnlyCollection<CapturedLog> Entries => _logs.ToArray();

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _logs);

    public void Dispose()
    {
    }

    private sealed class Logger(string category, ConcurrentQueue<CapturedLog> logs) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                logs.Enqueue(new CapturedLog(logLevel, category, formatter(state, exception)));
            }
        }
    }
}
