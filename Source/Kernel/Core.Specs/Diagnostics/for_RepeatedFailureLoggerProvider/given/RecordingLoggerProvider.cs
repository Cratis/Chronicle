// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Diagnostics.for_RepeatedFailureLoggerProvider.given;

public sealed class RecordingLoggerProvider : ILoggerProvider
{
    readonly ConcurrentQueue<(string Category, LogLevel Level, string Message, Exception? Exception, IReadOnlyDictionary<string, object?> Properties)> _entries = new();

    public IReadOnlyList<(string Category, LogLevel Level, string Message, Exception? Exception)> Entries =>
        [.. _entries.Select(entry => (entry.Category, entry.Level, entry.Message, entry.Exception))];

    public IEnumerable<(LogLevel Level, IReadOnlyDictionary<string, object?> Properties)> StructuredEntriesFor(string category) =>
        _entries.Where(entry => entry.Category == category).Select(entry => (entry.Level, entry.Properties));

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, this);

    public void Dispose()
    {
    }

    sealed class Logger(string category, RecordingLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var properties = new Dictionary<string, object?>();
            if (state is IReadOnlyList<KeyValuePair<string, object?>> values)
            {
                foreach (var (name, value) in values)
                {
                    properties[name] = value;
                }
            }

            provider._entries.Enqueue((category, logLevel, formatter(state, exception), exception, properties));
        }
    }
}
