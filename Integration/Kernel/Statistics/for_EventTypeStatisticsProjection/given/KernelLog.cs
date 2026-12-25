// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;

namespace Cratis.Chronicle.Kernel.Integration.Statistics.for_EventTypeStatisticsProjection.given;

/// <summary>
/// Keeps what the kernel logs about observers and jobs, and every warning and error, for the failure output.
/// </summary>
public sealed class KernelLog : ILoggerProvider
{
    const int Capacity = 400;

    readonly ConcurrentQueue<string> _entries = new();

    /// <summary>
    /// Gets the latest entries, oldest first.
    /// </summary>
    public IEnumerable<string> Entries => [.. _entries];

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName) => new Capture(_entries, categoryName);

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    sealed class Capture(ConcurrentQueue<string> entries, string category) : ILogger
    {
        readonly LogLevel _lowest =
            category.Contains(".Observation", StringComparison.Ordinal) || category.Contains(".Jobs", StringComparison.Ordinal)
                ? LogLevel.Debug
                : LogLevel.Warning;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= _lowest;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            entries.Enqueue($"{TimeProvider.System.GetUtcNow():HH:mm:ss.fff} {logLevel} {category}: {formatter(state, exception)} {exception}".TrimEnd());
            while (entries.Count > Capacity)
            {
                entries.TryDequeue(out _);
            }
        }
    }
}
