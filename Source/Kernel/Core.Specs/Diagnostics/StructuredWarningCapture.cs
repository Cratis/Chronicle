// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Diagnostics;

internal sealed class StructuredWarningCapture<T> : ILogger<T>
{
    internal List<(EventId Event, Dictionary<string, object> Fields, string Message)> Warnings { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel) && state is IEnumerable<KeyValuePair<string, object>> fields)
        {
            Warnings.Add((eventId, fields.ToDictionary(field => field.Key, field => field.Value), formatter(state, exception)));
        }
    }
}
