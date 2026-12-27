// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>
/// The catch-up leaves the partition out because it has failed. Its retry read only the failed event, so an event of it before the
/// end of the catch-up is left. An event of another partition is stored after that end.
/// </summary>
public class and_the_catch_up_ends_at_a_fixed_event : Cratis.Chronicle.Observation.for_Observer.given.an_observer_that_runs_its_catch_ups
{
    static readonly EventSequenceNumber _failed = 5UL;
    static readonly EventSequenceNumber _skipped = 7UL;
    static readonly EventSequenceNumber _afterTheEnd = 10UL;

    EventSequenceNumber[] _receivedByCatchUp;

    async Task Establish()
    {
        _events.Append(_failed.Value, partition.Value.ToString()!);
        await PartitionHasFailedAt(_failed.Value);
        _events.Append(_skipped.Value, partition.Value.ToString()!);
        _events.Append(8, other_partition.Value.ToString()!);
        await _observer.CatchUp();
        await PrepareStartedCatchUp();
        _events.Append(_afterTheEnd.Value, other_partition.Value.ToString()!);
    }

    async Task Because()
    {
        await _observer.FailedPartitionRecovered(partition, _failed, _failed);
        await RunStepOf(other_partition);
        _receivedByCatchUp = [.. _receivedByHealthyClient];
        await Conclude();
        foreach (var request in StartedRequests<CatchUpObserverPartitionRequest>())
        {
            await RunPartitionStep(new(request.ObserverKey, request.ObserverType, request.Key, request.FromSequenceNumber, EventSequenceNumber.Max, EventObservationState.None, request.EventTypes));
        }

        await LetTheObserverSettle();
    }

    [Fact] void should_end_the_catch_up_before_the_later_event() => _receivedByCatchUp.ShouldContainOnly([(EventSequenceNumber)8UL]);
    [Fact] void should_deliver_the_skipped_event_once() => TimesReceived(_skipped).ShouldEqual(1);
    [Fact] void should_deliver_the_later_event_once() => TimesReceived(_afterTheEnd).ShouldEqual(1);
}
