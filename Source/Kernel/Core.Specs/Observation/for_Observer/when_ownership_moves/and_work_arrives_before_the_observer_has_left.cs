// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_work_arrives_before_the_observer_has_left : given.a_live_observer_with_a_delivering_subscriber
{
    readonly given.RecordingObserverLogger _logs = new();
    Exception? _callFailure;

    protected override ILogger<Observer> CreateLogger() => _logs;

    void Establish()
    {
        _subscriber.ClearReceivedCalls();
        _failedPartitionsStorageStats.ResetCounts();
    }

    async Task Because()
    {
        await MoveDefinition();
        _callFailure = await Catch.Exception(async () =>
        {
            await _observer.FailedPartitionPartiallyRecovered("partition", 43UL).WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
            await _observer.Handle("partition", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 44UL)])
                .WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
            await _observer.PartitionFailed("late-partition", 7777UL, ["late failure"], "stack trace")
                .WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        });
    }

    [Fact] void should_finish() => _callFailure.ShouldBeNull();
    [Fact] async Task should_be_unsubscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
    [Fact] void should_not_deliver() => _subscriber.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_not_store_the_late_failure() => _failedPartitionsStorageStats.Writes.ShouldEqual(0);
    [Fact] void should_warn_once_about_the_failure_that_was_not_stored() => _logs.Warnings.Count(warning =>
        warning.Contains("late-partition", StringComparison.Ordinal) &&
        warning.Contains("7777", StringComparison.Ordinal) &&
        warning.Contains(_observerId.ToString(), StringComparison.Ordinal)).ShouldEqual(1);
}
