// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_observer_that_is_unreachable;

public class and_the_discard_notice_always_fails : given.an_unreachable_observer
{
    const string WarningName = "DiscardedLiveDeliveriesNotNotified";
    TimeSpan[] _delays;
    IReadOnlyDictionary<string, object?>[] _warnings;

    void Establish() => _observer.LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>())
        .Returns(_ => Task.FromException(new TimeoutException("the observer did not answer")));

    async Task Because()
    {
        await _queue.SpillMatchingToCatchup([_firstEvent]);
        _delays = [await _clock.AdvanceNextDelay(), await _clock.AdvanceNextDelay(), await _clock.AdvanceNextDelay()];
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!_recordedLogs.StructuredMessages(LogLevel.Warning, WarningName).Any())
        {
            await Task.Delay(10, limit.Token);
        }

        _warnings = [.. _recordedLogs.StructuredMessages(LogLevel.Warning, WarningName)];
    }

    [Fact] void should_wait_longer_before_each_attempt() => _delays.ShouldEqual([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)]);
    [Fact] void should_give_up_after_the_last_attempt() => _observer.Received(4).LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>());
    [Fact] void should_warn_once() => _warnings.Length.ShouldEqual(1);
    [Fact] void should_name_the_observer() => _warnings[0]["ObserverKey"].ShouldEqual(_observerKey);
    [Fact] void should_name_the_partition() => _warnings[0]["Partition"].ShouldEqual((Key)"first");
    [Fact] void should_name_the_event() => _warnings[0]["SequenceNumber"].ShouldEqual((EventSequenceNumber)0UL);
}
