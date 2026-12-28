// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>
/// The partition gets an event after the end of the catch-up while it is failed, and live delivery of another partition moves the
/// observer past it. The client is gone when the retry reports, so the recovery starts no catch-up for the partition.
/// </summary>
public class and_live_delivery_passed_its_event_after_the_end_of_the_catch_up : given.a_failing_partition_during_a_catch_up_walk
{
    static readonly ConnectedClient _client = new() { ConnectionId = "connection", Version = "1.0.0" };
    EventSequenceNumber _cursorBeforeTheConclusion;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Owner = ObserverOwner.Client };
        _observer.SetSubscription(subscription with { Arguments = _client });
        Append(8UL, "other");
        await StartWalk(walkingEveryPartition: false);
        Append(15UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);
        Append(20UL, "unrelated");
        await _observer.Handle((Key)"unrelated", [_log[^1]]);
        _observer.SetSubscription(subscription);
        await _observer.FailedPartitionRecovered((Key)Partition, 7UL, 14UL);
        _cursorBeforeTheConclusion = _stateStorage.State.NextEventSequenceNumber;
    }

    Task Because() => _observer.CaughtUp(_walks[0].Job, 8UL, 8UL);

    [Fact] void should_have_moved_past_the_event_before_the_conclusion() => _cursorBeforeTheConclusion.ShouldEqual((EventSequenceNumber)21UL);
    [Fact] void should_handle_or_own_the_event() => IsHandledOrOwned(15UL).ShouldBeTrue();
    [Fact] void should_read_the_partition_from_where_its_retry_ended() =>
        (_failedPartitionsStorage.State.Partitions.FirstOrDefault(_ => _.Partition == (Key)Partition)?.EffectiveRetryStart ?? EventSequenceNumber.Unavailable).ShouldEqual((EventSequenceNumber)15UL);
}
