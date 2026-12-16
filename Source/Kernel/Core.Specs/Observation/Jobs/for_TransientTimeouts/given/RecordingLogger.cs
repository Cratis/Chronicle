// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs.for_TransientTimeouts.given;

/// <summary>
/// A recording <see cref="ILogger"/> test double that captures the level, the rendered message and the exception of
/// everything it was asked to log.
/// </summary>
public sealed class RecordingLogger : ILogger
{
    readonly List<(LogLevel Level, string Message, Exception? Exception)> _entries = [];

    /// <summary>
    /// Gets the entries captured, in the order they were logged.
    /// </summary>
    public IReadOnlyList<(LogLevel Level, string Message, Exception? Exception)> Entries => _entries;

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        _entries.Add((logLevel, formatter(state, exception), exception));
}
