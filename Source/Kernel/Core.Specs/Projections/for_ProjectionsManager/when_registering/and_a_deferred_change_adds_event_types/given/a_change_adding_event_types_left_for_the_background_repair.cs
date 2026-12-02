// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering.and_a_deferred_change_adds_event_types.given;

/// <summary>
/// A registered projection whose observer is subscribed with two event types, registered again with a definition
/// that adds two more while the registration has no subscribe budget left. The subscription with the added event
/// types is then owed by the background repair, and the observer still has its subscription with the previous ones.
/// </summary>
public class a_change_adding_event_types_left_for_the_background_repair : for_ProjectionsManager.given.a_projections_manager_grain
{
    protected static readonly EventType[] _previousEventTypes = [new("event-a", 1), new("event-b", 1)];
    protected static readonly EventType[] _currentEventTypes = [.. _previousEventTypes, new("event-c", 1), new("event-d", 1)];

    protected Observation.IObserver _observer;
    protected ProjectionDefinition _existing;
    protected ProjectionDefinition _incoming;
    protected EventTypeSet _subscribedEventTypes = EventTypeSet.From(_previousEventTypes);
    protected int _subscribes;
    bool _spendBudget = true;

    /// <summary>
    /// Gets a value indicating whether the observer takes the event types it is subscribed with.
    /// </summary>
    protected virtual bool ObserverTakesEventTypes => true;

    async Task Establish()
    {
        // The fresh pass an activation schedules subscribes everything. Let it pass first: the manager a changed
        // definition reaches has been running since long before.
        await _silo.TimerRegistry.FireAllAsync();

        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
        _existing = CreateDefinition("the-projection", "the-read-model");
        _incoming = _existing with { IsRewindable = false };
        _state.Projections = [_existing];
        _engineProjection.EventTypes.Returns(_currentEventTypes);

        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(call => ReferenceEquals(call.ArgAt<ProjectionDefinition>(1), _existing)
                ? ProjectionDefinitionCompareResult.Different
                : ProjectionDefinitionCompareResult.Same);

        // The budget is already spent by the time the fan-out of the first registration looks at it.
        _readModelsManager.GetDefinitions().Returns(_ =>
        {
            if (_spendBudget)
            {
                _spendBudget = false;
                _clock.Advance(ProjectionsManager.RegistrationSubscribeBudget + TimeSpan.FromSeconds(1));
            }

            return Task.FromResult(_readModelDefinitions);
        });

        _observer = Substitute.For<Observation.IObserver>();
        _observer.GetState().Returns(new ObserverState());
        _observer.IsSubscribed().Returns(true);
        _observer.IsSubscriptionEstablished().Returns(true);
        _observer.GetEventTypes().Returns(_ => Task.FromResult(_subscribedEventTypes));
        _observer
            .Subscribe<IProjectionObserverSubscriber>(default, default!, default!, default, default, default, default, default)
            .ReturnsForAnyArgs(call => Subscribed(call.ArgAt<EventTypeSet>(1)));
        _observer
            .ReconcileSubscription<IProjectionObserverSubscriber>(default, default!, default!, default, default, default, default, default)
            .ReturnsForAnyArgs(call => Subscribed(call.ArgAt<EventTypeSet>(1)));
        _observersByKey[new ObserverKey(_incoming.Identifier, EventStore, EventStoreNamespaceName.Default, _incoming.EventSequenceId).ToString()] = _observer;
    }

    /// <summary>
    /// Leaves the next registration without subscribe budget, as the first one is.
    /// </summary>
    protected void SpendTheBudgetOfTheNextRegistration() => _spendBudget = true;

    Task Subscribed(EventTypeSet eventTypes)
    {
        _subscribes++;
        if (ObserverTakesEventTypes) _subscribedEventTypes = eventTypes;
        return Task.CompletedTask;
    }
}
