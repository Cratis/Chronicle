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

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed.given;

/// <summary>
/// Events 0 through 2 belong to the failed partition and event 3 to a healthy one. Event 3 is appended once the observer has
/// subscribed to its queue after the first catch-up lap, so the queue delivers it (Cratis/Chronicle#7199).
/// </summary>
public class a_healthy_event_delivered_live_after_the_first_lap : for_Observer.given.an_observer_with_subscription_for_specific_event_type
{
    protected readonly List<(ulong Sequence, string Partition)> _log = [(0, "failed"), (1, "failed"), (2, "failed")];
    protected readonly List<(JobId Job, CatchUpObserverRequest Request)> _started = [];

    /// <summary>
    /// Every delivery of the healthy partition's events, live and by catch-ups.
    /// </summary>
    protected readonly List<ulong> _delivered = [];
    protected bool _live;
    bool _concluding;
    bool _offered;

    async Task Establish()
    {
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(call =>
        {
            var sequences = call.Arg<IEnumerable<AppendedEvent>>().Select(_ => _.Context.SequenceNumber.Value).ToArray();
            _delivered.AddRange(sequences);
            return ObserverSubscriberResult.Ok(sequences[^1]);
        });
        _eventSequence.GetTailSequenceNumber().Returns(async _ =>
        {
            if (_live && !_offered)
            {
                _offered = true;
                await OfferLive();
            }

            return (EventSequenceNumber)_log[^1].Sequence;
        });
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>()).Returns(call =>
        {
            var from = call.Arg<EventSequenceNumber>().Value;
            return _log.Exists(_ => _.Sequence >= from)
                ? Result<EventSequenceNumber, GetSequenceNumberError>.Success(_log.First(_ => _.Sequence >= from).Sequence)
                : Result<EventSequenceNumber, GetSequenceNumberError>.Failed(GetSequenceNumberError.NotFound);
        });
        var index = Substitute.For<IObserverKeyIndex>();
        index.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(call =>
            new ObserverKeysForTesting([.. _log.Where(_ => _.Sequence >= call.Arg<EventSequenceNumber>().Value).Select(_ => (Key)_.Partition).Distinct()]));
        var indexes = Substitute.For<IObserverKeyIndexes>();
        indexes.GetFor(Arg.Any<ObserverKey>(), Arg.Any<ObserverReaderScope>()).Returns(index);
        _eventStoreNamespaceStorage.ObserverKeyIndexes.Returns(indexes);
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(async call =>
        {
            var job = JobId.New();
            _started.Add((job, call.Arg<CatchUpObserverRequest>()));
            await CatchUpStarted();
            return Result<JobId, StartJobError>.Success(job);
        });
        _appendedEventsQueues.Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>()).Returns(call =>
        {
            if (_concluding && !_live)
            {
                _log.Add((3, "healthy"));
                _live = true;
            }

            return new AppendedEventsQueueSubscription(call.Arg<ObserverKey>(), 0);
        });

        await _observer.CatchUp();
        await BeforePartitionFails();
        await _observer.RegisterCatchingUpPartitions(_started[0].Job, _started[0].Request.OwnershipEpoch, []);
        await _observer.PartitionFailed("failed", FailedAt, ["failed"], string.Empty);
    }

    /// <summary>
    /// Offers event 3 to the observer the way its queue does; runs while the observer looks for missed events.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected virtual Task OfferLive() => HandleLive("healthy", 3UL);

    /// <summary>
    /// Gets the position the partition fails at, which is where its retry starts.
    /// </summary>
    protected virtual EventSequenceNumber FailedAt => 0UL;

    protected virtual Task BeforePartitionFails() => Task.CompletedTask;

    protected virtual Task CatchUpStarted() => Task.CompletedTask;

    protected Task HandleLive(string partition, ulong sequence) =>
        _observer.Handle(partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, sequence)]);

    protected Task ConcludeFirstLap()
    {
        _concluding = true;
        return _observer.CaughtUp(_started[0].Job, EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable);
    }

    /// <summary>
    /// Plays what the catch-ups started since read and deliver, as the jobs manager is a substitute.
    /// </summary>
    /// <param name="first">The first of the started catch-ups to play.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task RunStartedCatchUps(int first = 1)
    {
        for (var next = first; next < _started.Count && next < first + 4; next++)
        {
            var (job, request) = _started[next];
            _delivered.AddRange(_log.Where(_ => _.Sequence >= request.FromEventSequenceNumber.Value && _.Partition == "healthy").Select(_ => _.Sequence));
            await _observer.RegisterCatchingUpPartitions(job, request.OwnershipEpoch, [(Key)"healthy"]);
            await _observer.CaughtUp(job, _log[^1].Sequence, _log[^1].Sequence);
        }
    }
}
