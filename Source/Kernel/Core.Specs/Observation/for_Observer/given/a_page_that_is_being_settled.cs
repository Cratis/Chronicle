// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// A live page over several partitions that is interrupted before all of the partitions have been settled.
/// </summary>
public class a_page_that_is_being_settled : an_observer_with_its_jobs
{
    protected readonly controlled_observer_state_storage _writes = new() { ReadStateAfterBeforeWrite = true };
    protected IObserverPartitionPageSubscriber _pageSubscriber;
    protected Exception? _pageFailure;
    ObserverState? _storedAtTheStop;

    public a_page_that_is_being_settled() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _writes : null!;

    protected override ObserverState PersistedObserverState => _storedAtTheStop ?? base.PersistedObserverState;

    async Task Establish()
    {
        _pageSubscriber = Substitute.For<IObserverPartitionPageSubscriber>();
        _silo.AddProbe(_ => _pageSubscriber);
        _observer.SetSubscription(subscription with { SubscriberType = typeof(IObserverPartitionPageSubscriber) });
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, LastHandledEventSequenceNumber = 9UL };
        await _stateStorage.WriteStateAsync();
    }

    protected AppendedEvent Append(ulong sequenceNumber, Key key) => _events.Append(sequenceNumber, key.Value.ToString()!);

    /// <summary>
    /// Delivers the page and starts the observer again from the last state it stored before the stop.
    /// </summary>
    /// <param name="page">The page to deliver.</param>
    /// <param name="isBeforeTheStop">Whether the server still runs when a state is stored.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task DeliverAndRestart(IReadOnlyList<ObserverPartitionBatch> page, Func<ObserverState, bool> isBeforeTheStop)
    {
        _writes.BeforeWrite = () =>
        {
            var snapshot = ObserverStateGrainStorageProvider.AsStored(_writes.State);
            if (isBeforeTheStop(snapshot))
            {
                _storedAtTheStop = snapshot with { InFlightPartitions = snapshot.InFlightPartitions.ToHashSet() };
            }

            return Task.CompletedTask;
        };
        await _observer.HandlePage(page);

        // What the page did after the stop was never stored.
        _failedPartitionsStorage.State = new FailedPartitions();
        await Crash();
        _jobsManager.ClearReceivedCalls();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<CatchingUpInFlight>();
        await RunStartedCatchUps();
    }

    /// <summary>
    /// Delivers the page while one write of the state fails, and catches the observer up the way the queue does when a page fails.
    /// </summary>
    /// <param name="page">The page to deliver.</param>
    /// <param name="isTheFailingWrite">Whether storing a state fails. Only the first write it accepts fails.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task DeliverWithFailingWriteAndCatchUp(IReadOnlyList<ObserverPartitionBatch> page, Func<ObserverState, bool> isTheFailingWrite)
    {
        _writes.BeforeWrite = () =>
        {
            if (!isTheFailingWrite(_writes.State)) return Task.CompletedTask;
            _writes.BeforeWrite = () => Task.CompletedTask;
            return Task.FromException(new IOException("The state could not be stored"));
        };
        _pageFailure = await Catch.Exception(() => _observer.HandlePage(page));
        _jobsManager.ClearReceivedCalls();
        _observer.SetSubscription(subscription);
        await _observer.CatchUp();
        await RunStartedCatchUps();
    }
}
