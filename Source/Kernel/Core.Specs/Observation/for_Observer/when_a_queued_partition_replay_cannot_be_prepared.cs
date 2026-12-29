// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// The follow-up has to take over the partition before a storage failure leaves it without a running replay.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_queued_partition_replay_cannot_be_prepared : given.an_observer_with_its_jobs
{
    /// <summary>
    /// A replay, a refused replay and a catch-up can each hand the partition over to an explicitly requested replay.
    /// </summary>
    /// <param name="predecessor">The work holding the partition when the replay is requested.</param>
    /// <returns>Awaitable task.</returns>
    [Theory]
    [InlineData("replay")]
    [InlineData("refused replay")]
    [InlineData("catch-up")]
    public async Task should_start_the_queued_replay_later_and_deliver_the_held_event_once(string predecessor)
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor, EventTypes = [EventType.Unknown] };
        AllowReplay();
        EventSequenceNumber through = 9UL;
        EventSequenceNumber live = 10UL;
        _events.Append(through.Value, partition.Value.ToString()!);
        ObserverHasMovedTo(live.Value);

        var afterCatchUp = predecessor == "catch-up";
        ulong? epoch = null;
        if (afterCatchUp)
        {
            _stateStorage.State.CatchingUpPartitions.Add(partition);
        }
        else
        {
            await _observer.ReplayPartitionTo(partition, through);
            epoch = StartedRequests<ReplayObserverPartitionRequest>().Single().OwnershipEpoch;
        }

        await _observer.ReplayPartitionTo(partition, through);
        _jobsManager.ClearReceivedCalls();
        _observerHandledCountsStorage.GetFor(_observerId, partition).Returns(
            _ => Task.FromException<IReadOnlyDictionary<EventTypeId, EventCount>>(new InvalidOperationException("count storage unavailable")),
            _ => Task.FromResult<IReadOnlyDictionary<EventTypeId, EventCount>>(new Dictionary<EventTypeId, EventCount>()));

        switch (predecessor)
        {
            case "catch-up":
                await _observer.PartitionCaughtUp(partition, through, through);
                break;
            case "refused replay":
                await _observer.ReleaseRefusedPartitionReplay(partition, live, epoch);
                break;
            default:
                await _observer.PartitionReplayed(partition, through, through, [], epoch);
                break;
        }

        StartedRequests<ReplayObserverPartitionRequest>().ShouldBeEmpty();
        await _observer.Handle(partition, [_events.Append(live.Value, partition.Value.ToString()!)]);
        _receivedByHealthyClient.ShouldBeEmpty();

        await _observer.RunWatchdogAsync();
        var started = StartedRequests<ReplayObserverPartitionRequest>().Single();
        started.ToSequenceNumber.ShouldEqual(through);
        started.HeldBackFrom.ShouldEqual(live);
        _jobsManager.ClearReceivedCalls();

        await _observer.PartitionReplayed(partition, through, through, [], started.OwnershipEpoch);
        await RunStartedCatchUps();
        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { live });
    }
}
