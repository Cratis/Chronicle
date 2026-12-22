// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// Events 0 through 2 belong to the failed partition and event 3 to a healthy one, appended after routing decided only the
/// failed partition was behind and before the queue delivers live. Nothing else tells the observer about it (Cratis/Chronicle#7007).
/// </summary>
public class when_a_healthy_event_is_appended_before_observing_subscribes_while_a_partition_has_failed : given.an_observer_with_subscription_for_specific_event_type
{
    readonly List<(ulong Sequence, string Partition)> _log = [(0, "failed"), (1, "failed"), (2, "failed")];
    readonly List<(JobId Job, CatchUpObserverRequest Request)> _started = [];
    readonly List<ulong> _readByCatchUps = [];
    bool _appendBeforeSubscribed;
    EventSequenceNumber _cursorBefore;
    EventSequenceNumber _cursorUndelivered;
    EventSequenceNumber _cursorDelivered;

    async Task Establish()
    {
        _eventSequence.GetTailSequenceNumber().Returns(_ => (EventSequenceNumber)_log[^1].Sequence);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>()).Returns(call =>
        {
            var from = call.Arg<EventSequenceNumber>().Value;
            return _log.Exists(_ => _.Sequence >= from) ? (EventSequenceNumber)_log.First(_ => _.Sequence >= from).Sequence : EventSequenceNumber.Unavailable;
        });
        var index = Substitute.For<IObserverKeyIndex>();
        index.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(call =>
            new ObserverKeysForTesting([.. _log.Where(_ => _.Sequence >= call.Arg<EventSequenceNumber>().Value).Select(_ => (Key)_.Partition).Distinct()]));
        var indexes = Substitute.For<IObserverKeyIndexes>();
        indexes.GetFor(Arg.Any<ObserverKey>(), Arg.Any<ObserverReaderScope>()).Returns(index);
        _eventStoreNamespaceStorage.ObserverKeyIndexes.Returns(indexes);
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            var job = JobId.New();
            _started.Add((job, call.Arg<CatchUpObserverRequest>()));
            return Result<JobId, StartJobError>.Success(job);
        });
        _appendedEventsQueues.Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>()).Returns(call =>
        {
            if (_appendBeforeSubscribed) _log.Add((3, "healthy"));
            _appendBeforeSubscribed = false;
            return new AppendedEventsQueueSubscription(call.Arg<ObserverKey>(), 0);
        });

        await _observer.CatchUp();
        await _observer.RegisterCatchingUpPartitions(_started[0].Job, _started[0].Request.OwnershipEpoch, []);
        await _observer.PartitionFailed("failed", 0UL, ["failed"], string.Empty);
        _cursorBefore = _stateStorage.State.NextEventSequenceNumber;
        _appendBeforeSubscribed = true;
    }

    async Task Because()
    {
        await _observer.CaughtUp(_started[0].Job, EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable);
        _cursorUndelivered = _stateStorage.State.NextEventSequenceNumber;

        // The jobs manager is a substitute, so what the new job reads and reports is played here.
        for (var next = 1; next < _started.Count && next < 5; next++)
        {
            var (job, request) = _started[next];
            _readByCatchUps.AddRange(_log.Where(_ => _.Sequence >= request.FromEventSequenceNumber.Value && _.Partition == "healthy").Select(_ => _.Sequence));
            await _observer.RegisterCatchingUpPartitions(job, request.OwnershipEpoch, [(Key)"healthy"]);
            await _observer.CaughtUp(job, 3UL, 3UL);
        }

        _cursorDelivered = _stateStorage.State.NextEventSequenceNumber;
    }

    [Fact] void should_start_from_the_beginning() => _cursorBefore.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_have_appended_the_event() => _log.Count.ShouldEqual(4);
    [Fact] void should_not_pass_the_event_before_it_is_handled() => _cursorUndelivered.ShouldEqual((EventSequenceNumber)3UL);
    [Fact] void should_start_one_new_catch_up() => (_started.Count - 1).ShouldEqual(1);
    [Fact] void should_deliver_the_event_once() => _readByCatchUps.ShouldEqual([3UL]);
    [Fact] void should_move_past_the_event_once_handled() => _cursorDelivered.ShouldEqual((EventSequenceNumber)4UL);
}
