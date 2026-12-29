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

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// Events 0 through 2 belong to the failed partition and event 3 to a healthy one, appended after routing decided only the
/// failed partition was behind and before the queue delivers live. Nothing else tells the observer about it (Cratis/Chronicle#7007).
/// </summary>
public class a_healthy_event_appended_before_observing_subscribes : an_observer_with_subscription_for_specific_event_type
{
    protected readonly List<(ulong Sequence, string Partition)> _log = [(0, "failed"), (1, "failed"), (2, "failed")];
    protected readonly List<(JobId Job, CatchUpObserverRequest Request)> _started = [];
    protected readonly List<ulong> _readByCatchUps = [];

    /// <summary>
    /// How many lookups of the waiting partitions fail once the event is appended.
    /// </summary>
    protected int _failingLookups;
    protected int _failedLookups;

    /// <summary>
    /// How many lookups of the next event the event sequence answers with a storage error once the event is appended.
    /// </summary>
    protected int _storageErrors;
    protected int _reportedStorageErrors;
    protected int _subscribed;
    protected EventSequenceNumber _cursorBefore;
    bool _appendBeforeSubscribed;

    async Task Establish()
    {
        _eventSequence.GetTailSequenceNumber().Returns(_ => (EventSequenceNumber)_log[^1].Sequence);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>()).Returns(call =>
        {
            if (_log.Count > 3 && _storageErrors > 0)
            {
                _storageErrors--;
                _reportedStorageErrors++;
                return Result<EventSequenceNumber, GetSequenceNumberError>.Failed(GetSequenceNumberError.StorageError);
            }

            var from = call.Arg<EventSequenceNumber>().Value;
            return Result<EventSequenceNumber, GetSequenceNumberError>.Success(
                _log.Exists(_ => _.Sequence >= from) ? (EventSequenceNumber)_log.First(_ => _.Sequence >= from).Sequence : EventSequenceNumber.Unavailable);
        });
        var index = Substitute.For<IObserverKeyIndex>();
        index.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(call =>
        {
            if (_log.Count > 3 && _failingLookups > 0)
            {
                _failingLookups--;
                _failedLookups++;
                throw new KeyIndexUnavailable();
            }

            return new ObserverKeysForTesting([.. _log.Where(_ => _.Sequence >= call.Arg<EventSequenceNumber>().Value).Select(_ => (Key)_.Partition).Distinct()]);
        });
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
            _subscribed++;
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

    protected Task ConcludeFirstCatchUp() => _observer.CaughtUp(_started[0].Job, EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable);

    /// <summary>
    /// Plays what the jobs started since read and report, as the jobs manager is a substitute.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task RunStartedCatchUps()
    {
        for (var next = 1; next < _started.Count && next < 5; next++)
        {
            var (job, request) = _started[next];
            _readByCatchUps.AddRange(_log.Where(_ => _.Sequence >= request.FromEventSequenceNumber.Value && _.Partition == "healthy").Select(_ => _.Sequence));
            await _observer.RegisterCatchingUpPartitions(job, request.OwnershipEpoch, [(Key)"healthy"]);
            await _observer.CaughtUp(job, 3UL, 3UL);
        }
    }

    sealed class KeyIndexUnavailable() : Exception("The key index is unavailable.");
}
