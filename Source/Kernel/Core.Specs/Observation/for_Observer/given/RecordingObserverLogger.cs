// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// Records what an observer logs, and can be told to fail on the messages it is asked to.
/// </summary>
public sealed class RecordingObserverLogger : ILogger<Observer>
{
    readonly ConcurrentQueue<(LogLevel Level, string Message)> _entries = new();
    readonly ConcurrentQueue<(LogLevel Level, string? EventName, IReadOnlyDictionary<string, object?> Fields)> _structured = new();

    /// <summary>
    /// Gets or sets a predicate on the formatted message. When it returns true for a message, logging it throws.
    /// </summary>
    public Func<string, bool> ThrowWhen { get; set; } = _ => false;

    /// <summary>
    /// Gets the information messages that were logged.
    /// </summary>
    public IEnumerable<string> Information => _entries.Where(_ => _.Level == LogLevel.Information).Select(_ => _.Message);

    /// <summary>
    /// Gets all recorded entries.
    /// </summary>
    public IEnumerable<(LogLevel Level, string Message)> Entries => _entries;

    /// <summary>
    /// Gets the debug messages that were logged.
    /// </summary>
    public IEnumerable<string> Debugs => _entries.Where(_ => _.Level == LogLevel.Debug).Select(_ => _.Message);

    /// <summary>
    /// Gets the warnings that were logged.
    /// </summary>
    public IEnumerable<string> Warnings => _entries.Where(_ => _.Level == LogLevel.Warning).Select(_ => _.Message);

    /// <summary>
    /// Gets the warnings that were logged about suspected skipped events.
    /// </summary>
    public IEnumerable<string> SuspectedSkipWarnings => Warnings.Where(_ => _.Contains("may have skipped", StringComparison.Ordinal));

    /// <summary>
    /// Gets the structured fields of the information events with the given name.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <returns>The recorded fields.</returns>
    public IEnumerable<IReadOnlyDictionary<string, object?>> StructuredInformation(string eventName) =>
        StructuredEntries(LogLevel.Information, eventName);

    /// <summary>
    /// Gets the structured fields of the debug events with the given name.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <returns>The recorded fields.</returns>
    public IEnumerable<IReadOnlyDictionary<string, object?>> StructuredDebug(string eventName) =>
        StructuredEntries(LogLevel.Debug, eventName);

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var message = formatter(state, exception);
        if (ThrowWhen(message))
        {
            throw new InvalidOperationException("The logger failed");
        }

        _entries.Enqueue((logLevel, message));
        if (logLevel is LogLevel.Information or LogLevel.Debug && state is IEnumerable<KeyValuePair<string, object?>> fields)
        {
            _structured.Enqueue((logLevel, eventId.Name, fields.ToDictionary(_ => _.Key, _ => _.Value)));
        }
    }

    IEnumerable<IReadOnlyDictionary<string, object?>> StructuredEntries(LogLevel level, string eventName) =>
        _structured.Where(_ => _.Level == level && _.EventName == eventName).Select(_ => _.Fields);
}
