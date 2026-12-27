// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed.given;

/// <summary>
/// Event 2 of the partition is held back before the partition fails at event 0. Event 3 is delivered live and the first lap has
/// concluded, so what is left is the failed partition's own recovery.
/// </summary>
public class a_held_back_event_above_the_failed_position : a_healthy_event_delivered_live_after_the_first_lap
{
    /// <summary>
    /// Where the catch-ups of the failed partition start reading.
    /// </summary>
    protected readonly List<ulong> _partitionCatchUps = [];

    protected override bool HeldBackFloorIsReached => true;

    protected override Task BeforePartitionFails() => HandleLive("failed", 2UL);

    protected override Task OfferLive() => Task.CompletedTask;

    async Task Establish()
    {
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>()).Returns(call =>
        {
            var request = call.Arg<CatchUpObserverPartitionRequest>();
            if (request.Key == (Key)"failed") _partitionCatchUps.Add(request.FromSequenceNumber.Value);
            return Result<JobId, StartJobError>.Success(JobId.New());
        });
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>()).Returns(call =>
        {
            var from = call.Arg<EventSequenceNumber>().Value;
            var partition = call.Arg<EventSourceId?>()?.Value;
            return _log.Exists(_ => _.Sequence >= from && (partition is null || _.Partition == partition))
                ? Result<EventSequenceNumber, GetSequenceNumberError>.Success(_log.First(_ => _.Sequence >= from && (partition is null || _.Partition == partition)).Sequence)
                : Result<EventSequenceNumber, GetSequenceNumberError>.Failed(GetSequenceNumberError.NotFound);
        });
        _live = true;
        _log.Add((3, "healthy"));
        await HandleLive("healthy", 3UL);
        await ConcludeFirstLap();
        await RunStartedCatchUps();
    }
}
