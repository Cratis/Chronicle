// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy.given;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up.given;

/// <summary>
/// One walk catches up every partition. One partition has failed at event 5, so the walk leaves it to its retry.
/// </summary>
public class a_failing_partition_during_a_catch_up_walk : an_observer_with_a_page_subscriber
{
    protected const string Partition = "recovering";
    protected readonly List<AppendedEvent> _log = [];
    protected readonly List<(JobId Job, CatchUpObserverRequest Request)> _walks = [];
    protected readonly List<CatchUpObserverPartitionRequest> _partitionCatchUps = [];
    protected readonly List<ulong> _deliveredToPartition = [];
    protected IEnumerable<Key> _skippedByWalk = [];
    protected bool _walkAccepted;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [event_type] };
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 5UL, LastHandledEventSequenceNumber = 4UL };
        Append(5UL, Partition);
        Append(7UL, Partition);

        _eventSequence.GetTailSequenceNumber().Returns(_ => Tail);
        _eventSequenceStorage.GetTailSequenceNumber().Returns(_ => Tail);
        _eventSequence
            .GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(call =>
            {
                var from = call.Arg<EventSequenceNumber>();
                var source = call.ArgAt<EventSourceId?>(2);
                var next = _log.Find(_ => _.Context.SequenceNumber >= from && (source is null || _.Context.EventSourceId == source));
                return Result<EventSequenceNumber, GetSequenceNumberError>.Success(next?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable);
            });
        _eventSequenceStorage
            .GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), null, Arg.Any<IEnumerable<EventType>>(), null, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var from = call.ArgAt<EventSequenceNumber>(0);
                var through = call.ArgAt<EventSequenceNumber>(1);
                return Task.FromResult<IEventCursor>(new ListEventCursor(
                    _log.Where(_ => _.Context.SequenceNumber >= from && _.Context.SequenceNumber <= through).ToArray()));
            });
        _pageSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var events = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _deliveredToPartition.AddRange(events.Where(_ => _.Context.EventSourceId.Value == Partition).Select(_ => _.Context.SequenceNumber.Value));
                return ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber);
            });
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult<IImmutableList<JobState>>(
            _walks.Select(walk => new JobState { Id = walk.Job, Status = JobStatus.Running, Request = walk.Request }).ToImmutableList()));
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            var job = JobId.New();
            _walks.Add((job, call.Arg<CatchUpObserverRequest>()));
            return Result<JobId, StartJobError>.Success(job);
        });
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>()).Returns(call =>
        {
            _partitionCatchUps.Add(call.Arg<CatchUpObserverPartitionRequest>());
            return Result<JobId, StartJobError>.Success(JobId.New());
        });

        await _observer.PartitionFailed((Key)Partition, 5UL, ["Failed"], "Stack");
    }

    EventSequenceNumber Tail => _log[^1].Context.SequenceNumber;

    protected void Append(ulong sequenceNumber, string partition)
    {
        var appended = EventAt(sequenceNumber);
        _log.Add(appended with { Context = appended.Context with { EventSourceId = partition } });
    }

    /// <summary>
    /// Starts a catch-up job and reads the keys it must leave out.
    /// </summary>
    /// <param name="walkingEveryPartition">Whether the job walks the sequence or registers one step per eligible partition.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task StartWalk(bool walkingEveryPartition = true)
    {
        await _observer.CatchUp();
        var (job, request) = _walks[^1];
        var registered = walkingEveryPartition ? Array.Empty<Key>() : [(Key)"other"];
        if (walkingEveryPartition)
        {
            _walkAccepted = await _observer.RegisterCatchingUpPartitions(job, request.OwnershipEpoch, registered, true, preparingSteps: true);
            _skippedByWalk = await _observer.GetFailedPartitionKeys();
        }
        else
        {
            _skippedByWalk = await _observer.GetFailedPartitionKeys();
            _walkAccepted = await _observer.RegisterCatchingUpPartitions(job, request.OwnershipEpoch, registered, false, preparingSteps: true);
        }
    }

    /// <summary>
    /// The retry handled events 5 and 7 and reports it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected Task RetrySucceeds() => _observer.FailedPartitionRecovered((Key)Partition, 7UL, 7UL);

    /// <summary>
    /// The walk read through event 12 and reports it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected Task ConcludeWalk() => _observer.CaughtUp(_walks[0].Job, 12UL, 12UL);

    protected bool IsHandledOrOwned(ulong sequenceNumber) =>
        _deliveredToPartition.Contains(sequenceNumber) ||
        _partitionCatchUps.Exists(_ => _.Key == (Key)Partition && _.FromSequenceNumber <= sequenceNumber) ||
        _walks.Skip(1).Any(_ => _.Request.FromEventSequenceNumber <= sequenceNumber) ||
        _failedPartitionsStorage.State.Partitions.Any(_ => _.Partition == (Key)Partition);
}
