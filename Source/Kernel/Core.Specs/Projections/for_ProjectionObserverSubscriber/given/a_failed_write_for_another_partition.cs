// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Microsoft.Extensions.Logging;
using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.given;

public class a_failed_write_for_another_partition : a_subscriber_with_an_open_bulk_window
{
    protected static readonly Key _otherPartition = (Key)"the-other-partition";
    protected readonly InvalidOperationException _failure = new("observer unavailable");
    protected RecordingLogger _logger;

    protected override ILogger<ProjectionObserverSubscriber> CreateLogger() => _logger = new RecordingLogger();

    void Establish()
    {
        _queued.Add((_otherPartition, 7UL));
        _failuresWhenDrained.Add(new SinkFailedPartition(_otherPartition, 7UL) { Reason = "write rejected" });
    }

    protected class RecordingLogger : ILogger<ProjectionObserverSubscriber>
    {
        public List<Exception> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error && exception is not null) Errors.Add(exception);
        }
    }
}
