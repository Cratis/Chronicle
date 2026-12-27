// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy.given;

/// <summary>
/// A client reactor observer released as dormant while it only accepted events tagged "a". It stands at 100, and the events
/// appended while it was dormant are tagged "b".
/// </summary>
public class a_dormant_filtered_client_observer : a_dormant_client_observer
{
    protected ulong _positionAfterWake;
    protected bool _subscribedAfterWake;
    protected bool _recordedAfterWake;

    /// <summary>
    /// Gets where the catch-up asked for since the observer woke reads from; null when none was asked for.
    /// </summary>
    protected ulong? CatchUpFrom => _jobsManager.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(Choreography.Jobs.IJobsManager.Start))
        .Select(call => call.GetArguments()[0])
        .OfType<CatchUpObserverRequest>()
        .FirstOrDefault()?.FromEventSequenceNumber.Value;

    protected override async Task BeforeGoingDormant()
    {
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _client, filters: new ObserverFilters(["a"]));
        await _silo.TimerRegistry.FireAllAsync();
        await _observer.ReceiveReminder(Observer.AlertReminderName, default);
    }

    protected async Task WakeAndSubscribeClientThatAcceptsB()
    {
        await Wake();
        await FinishWake();
        _positionAfterWake = _stateStorage.State.NextEventSequenceNumber.Value;
        _subscribedAfterWake = await _observer.IsSubscribed();
        _recordedAfterWake = _stateStorage.State.DurableSubscription is not null;
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _client, filters: new ObserverFilters(["b"]));
        await FinishWake();
    }

    static AppendedEvent TaggedB(ulong sequenceNumber) =>
        EventAt(sequenceNumber) with { Context = EventAt(sequenceNumber).Context with { Tags = [new Tag("b")] } };

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 100UL };
        Append(TaggedB(100), TaggedB(101), TaggedB(102), TaggedB(103), TaggedB(104));
    }
}
