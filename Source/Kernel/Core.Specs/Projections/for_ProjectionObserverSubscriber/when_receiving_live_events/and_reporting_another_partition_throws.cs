// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging;
using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_live_events;

public class and_reporting_another_partition_throws : given.a_subscriber_with_an_open_bulk_window
{
    static readonly Key _otherPartition = (Key)"the-other-partition";
    readonly InvalidOperationException _failure = new("observer unavailable");
    RecordingLogger _logger;

    protected override ILogger<ProjectionObserverSubscriber> CreateLogger() => _logger = new RecordingLogger();

    void Establish()
    {
        _queued.Add((_otherPartition, 7UL));
        _failuresWhenDrained.Add(new SinkFailedPartition(_otherPartition, 7UL) { Reason = "write rejected" });

        // Thrown from the call itself, not through the returned task.
        _observer.PartitionFailed(default!, default!, default!, default!, default).ReturnsForAnyArgs(_ => throw _failure);
    }

    async Task Because() => _result = await Deliver(ObservationOrigin.Live, 10UL);

    [Fact] void should_report_the_delivery_as_handled() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_store_its_own_write() => _stored.ShouldContain((_partition, 10UL));
    [Fact] void should_log_the_failed_report() => _logger.Errors.ShouldContain(_failure);

    class RecordingLogger : ILogger<ProjectionObserverSubscriber>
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
